using WormholeDrive.Rules;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using System.Reflection;
using Keen.Game2.Simulation.StreamedUI.Terminal.ControlPanel.BlockDetails;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.CoreData;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game;
using WormholeDrive.Game.Drive;

namespace WormholeDrive.SelfTest;

/// <summary>What a drive makes of its ship: docked batteries, other drives aboard, building it up, creative.</summary>
internal static class DriveTests
{
    public static IEnumerable<TestCase> All =>
    [
        new([156], "A blueprint of a full, hot drive brings its settings, but no charge and no heat", Blueprint),
        new([140], "A drive switched off and on again runs, also after its battery was flat", OffAndOn),
        new([128], "Batteries of docked ships help, those set to charge only don't", DockedBatteries),
        new([174], "A docked craft's small drive stands by and the ship's own goes on charging", SmallDriveDocked),
        new([175], "Something docks while the wormhole is being opened", DocksMeanwhile),
        new([179], "A half-built drive doesn't work, at about 70 % it does", HalfBuilt),
        new([173], "Pasting settings can't copy a press of a button", PastedPresses),
        new([157], "Creative costs nothing, survival does", Creative),
        new([171], "A Prototech beside its ordinary twin", Twins),
        new([119], "What a rotor and a piston carry stays in place through the tunnel", OnJoints),
    ];

    private static void Set(Placed battery, ContainerMode mode) => battery.Get<ResourceContainerComponent>().Mode = mode;

    private static IEnumerable<Step> DockedBatteries(Bench on)
    {
        Coupled ships = null!;
        foreach (Step step in Coupled.Build(on, on.Place, heavy: false, made => ships = made))
            yield return step;
        on.Stage("empty the ship's own battery and its drive, fill the docked craft's battery");
        Placed theirs = ships.Battery;
        Set(theirs, ContainerMode.Charge);
        Goods.Fill(theirs, 1);
        Goods.Fill(ships.Ship.Battery, 0);
        ships.Ship.Panel.Drive.StoredKj = 0;
        double full = Goods.Held(theirs);
        yield return on.Wait(3);
        on.Check(ships.Ship.Panel.Drive.StoredKj < 1000 && Goods.Held(theirs) > 0.999 * full, "set to charge only, it is left alone", $"{full:N0} to {Goods.Held(theirs):N0}, {ships.Ship.Panel.Text}");
        ships.Ship.Panel.Drive.JumpKm = 50;
        ships.Ship.Panel.Drive.Order = DriveOrder.Open;
        double asked = on.Now;
        bool opened = false;
        yield return on.Hope("nothing opens without power", () => (opened |= ships.Ship.Hole != null) || on.Now - asked > 6, 10);
        on.Check(!opened, "no wormhole opened", ships.Ship.Panel.Text);
        on.Stage("set the docked battery back to automatic, and open");
        Set(theirs, ContainerMode.Auto);
        yield return on.Wait(2);
        on.Check(ships.Ship.Panel.Says("in batteries"), "the panel counts the docked battery", ships.Ship.Panel.Text);
        ships.Ship.Panel.Drive.Order = DriveOrder.Open;
        yield return on.Hope("the wormhole opens", () => ships.Ship.Hole != null, 30, () => ships.Ship.Panel.Text);
        on.Check(Goods.Held(theirs) < full, "the docked battery paid", $"{full:N0} to {Goods.Held(theirs):N0}");
    }

    private static IEnumerable<Step> SmallDriveDocked(Bench on)
    {
        Coupled ships = null!;
        foreach (Step step in Coupled.Build(on, on.Place, heavy: false, made => ships = made, more: "WormholeDrivePerformance"))
            yield return step;
        var small = new Panel(ships.More!);
        Goods.Charge(small);
        ships.Ship.Panel.Drive.StoredKj = 0;
        yield return on.Until("the craft's drive says that it stands by", () => small.Says("Standing by"), 10, () => small.View.Status.ReplaceLineEndings(" / "));
        on.Check(!ships.Ship.Panel.Says("Standing by"), "the ship's own doesn't", ships.Ship.Panel.Text);
        Goods.Fill(ships.Ship.Battery, 1);
        yield return on.Hope("the ship's drive goes on charging", () => ships.Ship.Panel.Drive.StoredKj > 3600, 20, () => $"{ships.Ship.Panel.Drive.StoredKj / 3600:N0} kWh");
    }

    private static IEnumerable<Step> DocksMeanwhile(Bench on)
    {
        Coupled ships = null!;
        foreach (Step step in Coupled.Build(on, on.Place, heavy: false, made => ships = made, wide: 40))
            yield return step;
        Craft ship = ships.Ship;
        Joints.Undock(ships.Ours);
        yield return on.Until("the wide craft undocks", () => !Joints.Docked(ships.Ours), 5);
        ship.Panel.Drive.JumpKm = 200;
        yield return on.Until("the panel shows the ship alone", () => ship.Panel.Says("Jump 200 km"), 10, () => ship.Panel.Text);
        Goods.Charge(ship.Panel);
        on.Stage("press Open wormhole, and dock the wide craft in the same moment");
        bool opened = false, pressed = false;
        foreach (Step step in Joints.Dock(on, ships.Ours, ships.Theirs, waits: 0, meanwhile: () =>
        {
            if (!pressed)
                ship.Panel.Drive.Order = DriveOrder.Open;
            pressed = true;
            opened |= ship.Hole != null && !Joints.Docked(ships.Ours);
        }))
            yield return step;
        if (opened)
        {
            on.Note("(Here the wormhole opened before the two had docked: nothing to plot in empty space. What counts then is that it takes no ship that is too wide.)");
            yield break;
        }
        yield return on.Until("it opens for both, or the panel says that the ship has grown", () => ship.Hole != null || ship.Panel.Says("has grown"), 20, () => ship.Hole != null ? "it opened" : "it says so");
        if (ship.Hole == null)
        {
            on.Stage("open again");
            foreach (Step step in ship.Open(200))
                yield return step;
        }
        WideEnough(on, ship);
    }

    private static void WideEnough(Bench on, Craft ship)
    {
        double wide = 2 * ship.Hole!.Mouths[0].Cycle.Radius, both = WormholeDrive.Game.Server.Travellers.Gather(on.World, ship.Grid).Measure(ship.Hole.Mouths[0].Door.Axis).Width;
        on.Check(wide > both, "it is wide enough for both", $"{wide:0} m for {both:0} m");
    }

    private static IEnumerable<Step> HalfBuilt(Bench on)
    {
        foreach (string name in new[] { "WormholeDrivePerformance", "WormholeDrivePrototechMilitary", "WormholeDriveStationCage" })
        {
            on.Stage($"build a {name} up from its first frame");
            Placed battery = on.Yard.Found($"frame of a {name}", "Battery250", on.Place + new Vector3D(60 * on.Yard.Grids.Count, 0, 0), still: false);
            yield return on.Stands(battery);
            Placed drive = on.Yard.Attach(battery, name);
            yield return on.Stands(drive);
            CubeBlockComponent block = drive.Get<CubeBlockComponent>();
            yield return on.Until("built whole, it works", () => drive.Get<WormholeDriveComponent>().Working, 5);
            block.ChangeBuildProgress(-0.9f);
            yield return on.Until("taken down to its frame, it doesn't", () => !drive.Get<WormholeDriveComponent>().Working, 5, () => $"built {100 * block.EffectiveBuildProgress:0} %");
            double starts = 0;
            yield return on.Until("welded up, it works again", () =>
            {
                if (drive.Get<WormholeDriveComponent>().Working)
                    return true;
                block.ChangeBuildProgress(0.01f);
                starts = block.EffectiveBuildProgress;
                return false;
            }, 10, () => $"from {100 * starts:0} % on");
            on.Check(starts is > 0.55 and < 0.85, "from about 70 % on", $"{100 * starts:0} %");
        }
    }

    /// <summary>By what the game itself goes by when it copies settings from one block to another.</summary>
    private static IEnumerable<Step> PastedPresses(Bench on)
    {
        PropertyInfo[] presses = [.. typeof(WormholeDriveDetailModel).GetProperties().Where(p => p.Name.EndsWith("Presses"))];
        on.Check(presses.Length > 5, "the panel's buttons are counted", $"{presses.Length} of them");
        PropertyInfo[] copied = [.. presses.Where(p => p.GetCustomAttribute<NoCopyPasteAttribute>() == null)];
        on.Check(copied.Length == 0, "none of them goes along with Copy and Paste", string.Join(", ", copied.Select(p => p.Name).DefaultIfEmpty("none")));
        yield break;
    }

    private static IEnumerable<Step> Creative(Bench on)
    {
        foreach (bool creative in new[] { true, false })
        {
            on.Engineer.Creative(creative);
            Craft ship = null!;
            foreach (Step step in Craft.Build(on, "WormholeDrivePerformance", on.Place + new Vector3D(0, creative ? 0 : 1000, 0), made => ship = made, ice: creative ? 0 : 20_000))
                yield return step;
            on.Engineer.Go(ship.Where + new Vector3D(20, 10, 0), ship.Where);
            foreach (Step step in ship.Open(400))
                yield return step;
            Goods.Charge(ship.Panel);
            double charge = ship.Panel.Drive.StoredKj, ice = ship.Ice;
            foreach (Step step in ship.FlyThrough())
                yield return step;
            yield return on.Wait(5);
            if (creative)
            {
                on.Check(ship.Panel.Drive.StoredKj >= 0.999 * charge, "in creative the charge stays full", $"{charge / 3600:N0} to {ship.Panel.Drive.StoredKj / 3600:N0} kWh");
                on.Check(!ship.Panel.Says("NOT COOLED") && ship.Panel.Drive.Heat.Degrees < 500, "no alarm without any ice aboard", $"{ship.Panel.Drive.Heat.Degrees:N0} degrees");
            }
            else
                on.Check(ship.Ice < ice, "in survival it takes ice", $"{ice:N0} to {ship.Ice:N0}");
        }
    }

    private static IEnumerable<Step> Twins(Bench on)
    {
        var took = new List<(double Km, double Wait)>();
        foreach (string name in new[] { "WormholeDrivePerformance", "WormholeDrivePrototechPerformance" })
        {
            Craft ship = null!;
            foreach (Step step in Craft.Build(on, name, on.Place + new Vector3D(0, 1000 * took.Count, 0), made => ship = made))
                yield return step;
            on.Engineer.Go(ship.Where + new Vector3D(20, 10, 0), ship.Where);
            double km = Backstage.RulesFor(ship.Panel.Drive).Drive.MaxKm;
            foreach (Step step in ship.Open(km))
                yield return step;
            Vector3D start = ship.Where;
            foreach (Step step in ship.FlyThrough())
                yield return step;
            double back = on.Now, went = (ship.Where - start).Length() / 1000;
            on.Check(Math.Abs(went - km) < 0.05 * km, "it goes its full distance", $"{went:N0} of {km:N0} km");
            yield return on.Hope("it is ready again", () => ship.Panel.Drive is { CooldownLeft: <= 0, Heat.Hot: false }, 300, () => $"{ship.Panel.Drive.Heat.Degrees:N0} degrees, {on.Now - back:0} s");
            took.Add((km, on.Now - back));
        }
        on.Check(Math.Abs(took[1].Km / took[0].Km - 1.5) < 0.05, "the Prototech goes half as far again", $"{took[0].Km:N0} and {took[1].Km:N0} km");
        on.Check(took[1].Wait < 1.35 * took[0].Wait + 5, "and is ready again after no longer a wait", $"{took[0].Wait:0} and {took[1].Wait:0} s");
    }

    private static IEnumerable<Step> OnJoints(Bench on)
    {
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => ship = made))
            yield return step;
        on.Stage("a rotor on the container, with a block on its head");
        Placed rotor = on.Yard.Join(ship.Box, "ConveyorLeft", "Rotor250", "ConveyorBottom"), head = null!;
        yield return on.Stands(rotor);
        foreach (Step step in Joints.Top(on, rotor, "RotorHead250", made => head = made))
            yield return step;
        Placed arm = on.Yard.Join(head, "", "CargoContainer250");
        yield return on.Stands(arm);
        foreach (Step step in ship.Open(1000))
            yield return step;
        int blocks = ship.Blocks + Yard.Blocks(head.Grid);
        var sat = Joints.Against(ship.Grid, head.Grid);
        double worst = 0;
        foreach (Step step in ship.FlyThrough(watch: () => worst = Math.Max(worst, (Joints.Against(ship.Grid, head.Grid).At - sat.At).Length())))
            yield return step;
        yield return on.Wait(5);
        on.Must(!head.Grid.Gone() && rotor.Stands, "both parts are there");
        on.Check(rotor.Get<ToppedMechanicalBlockComponent>().IsConnected, "the head is on its rotor");
        double off = (Joints.Against(ship.Grid, head.Grid).At - sat.At).Length();
        on.Check(off < 0.05 && worst < 0.25, "it sits on its axis as before", $"{100 * off:0.0} cm off after the trip, {100 * worst:0.0} cm at most on the way");
        int left = ship.Blocks + Yard.Blocks(head.Grid);
        on.Check(left == blocks, "nothing broke off", $"{left} of {blocks} blocks");
    }

    private static IEnumerable<Step> OffAndOn(Bench on)
    {
        foreach (bool flat in new[] { false, true })
        {
            Craft ship = null!;
            foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place + (flat ? new Vector3D(300, 0, 0) : Vector3D.Zero), made => ship = made))
                yield return step;
            PowerableBlockComponent power = ship.Drive.Get<PowerableBlockComponent>();
            Placed other = on.Yard.Attach(ship.Box, "Gyroscope250");
            yield return on.Stands(other);
            string State() => $"on {power.Enabled}, supplied {power.Supplied}, works {ship.Panel.Drive.Working}, the gyroscope beside it is supplied {other.Get<PowerableBlockComponent>().Supplied}, battery {Goods.Held(ship.Battery):N0} kJ, battery on {ship.Battery.Get<PowerableBlockComponent>().Enabled}, supplied {ship.Battery.Get<PowerableBlockComponent>().Supplied}";
            on.Stage(flat ? "the battery goes flat, the drive is switched off" : "the drive is switched off");
            if (flat)
                Goods.Fill(ship.Battery, 0);
            yield return on.Wait(1.5);
            on.Note(State());
            power.Enabled = false;
            yield return on.Wait(1.5);
            on.Check(!ship.Panel.Drive.Working, "it doesn't work while it is off", State());
            on.Stage(flat ? "the battery is full again, the drive is switched on" : "the drive is switched on");
            foreach (Step step in Goods.Refill(on, ship.Battery))
                yield return step;
            power.Enabled = true;
            yield return on.Hope("it runs again", () => ship.Panel.Drive.Working, 10, State);
        }
    }

    private static IEnumerable<Step> Blueprint(Bench on)
    {
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => ship = made))
            yield return step;
        WormholeDriveComponent drive = ship.Panel.Drive;
        on.Stage("charge it, heat it up and set 777 km");
        (drive.JumpKm, drive.OpenSeconds) = (777, 33);
        Goods.Charge(ship.Panel);
        drive.Heat = new HeatState(900, 0, false, 1);
        yield return on.Wait(0.5);
        on.Check(drive.StoredKj > 0 && drive.Heat.Degrees > 100, "the original is full and hot", $"{drive.StoredKj / 3600:N0} kWh, {drive.Heat.Degrees:0} degrees");
        yield return on.Until("and has ice in it", () => Goods.IceInside(ship.Drive) > 0, 5); // (the server looks for new generators once a second)
        Goods.Fill(ship.Battery, 0); // (so that the copy's drive can't fill itself up before anyone looks)
        on.Stage("build its blueprint 150 m further on");
        var copying = on.Yard.Copy(ship.Grid, on.Place + new Vector3D(150, 0, 0));
        yield return on.Until("the copy stands", () => copying.IsCompleted, 10);
        Entity copy = copying.GetAwaiter().GetResult().First(e => e.TryGet<CubeGridComponent>() != null);
        on.Yard.Adopt(copy);
        WormholeDriveComponent? made = null;
        yield return on.Until("it has a drive", () => (made = Yard.Of<WormholeDriveComponent>(copy)) != null, 10);
        on.Check(made!.StoredKj < 0.05 * drive.StoredKj, "the copy's drive is empty", $"{made.StoredKj / 3600:N1} kWh");
        on.Check(made.Heat.Degrees < 100, "the copy's drive is cold", $"{made.Heat.Degrees:0} degrees");
        on.Check(Goods.IceInside(Placed.Of(made.Entity)) == 0 && Goods.Storage(Placed.Of(made.Entity)) != null, "it has its storage for ice, and nothing in it");
        on.Check(Math.Abs(made.JumpKm - 777) < 1 && Math.Abs(made.OpenSeconds - 33) < 1, "the copy has the settings of the original", $"{made.JumpKm:0} km, open for {made.OpenSeconds:0} s");
        on.Check(Yard.Blocks(copy) == ship.Blocks, "the copy has every block", $"{Yard.Blocks(copy)} of {ship.Blocks}");
        yield return on.Wait(0.5);
    }
}
