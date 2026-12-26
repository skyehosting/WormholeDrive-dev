using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Drive;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>
/// What a player sees of it all: each thing is built, put into the state in question, held against the player's own screen and photographed.
/// The numbers say whether it is there; the pictures are for somebody to look at.
/// </summary>
internal static class LookTests
{
    private static readonly ColorHSV Red = new(0, 0.9f, 0.7f, 1), Black = new(0, 0, 0.03f, 1);

    public static IEnumerable<TestCase> All =>
    [
        .. Drives.Ships.Select(d => new TestCase([138, 139, 140, 142, 172], $"How it looks: {Short(d)}", on => ShipDrive(on, d))),
        new([144], "How it looks: two equal drives side by side, one ready and one recharging", SideBySide),
        new([193, 194, 196, 199], "How it looks: the Vessel and the Cage as their gate opens and shuts", Machines),
        new([112, 90, 93, 189], "How it looks: a wormhole from outside, small and very wide", Outside),
        new([95, 150], "How it looks: a ship with much glass goes in", GoesIn),
        new([126, 141], "How it looks: a ride through the tunnel", on => Ride(on, 1000, red: false)),
        new([126], "How it looks: a ride through the red tunnel", on => Ride(on, 100, red: true)),
    ];

    private static string Short(string drive) => drive.Replace("WormholeDrive", "");

    /// <summary>A place to look at a block from: before it or behind it, a little to the side and above, as far off as it is large.</summary>
    private static Vector3D Round(Placed block, double ahead, double side, double above, double far = 1.25)
    {
        (Vector3I min, Vector3I max) = block.Box;
        double size = Math.Max(max.X - min.X, Math.Max(max.Y - min.Y, max.Z - min.Z)) * (double)BlockKind.Cell;
        WorldTransform at = block.Block.Data.GetWorldTransform();
        Vector3D way = ahead * (Vector3D)at.Orientation.GetForward() + side * (Vector3D)at.Orientation.GetRight() + above * (Vector3D)at.Orientation.GetUp();
        return at.Position + Vector3D.Normalize(way) * (size * far + 1);
    }

    /// <summary>How far a block has turned from how it stood, in degrees.</summary>
    private static double Turned(Placed block, Quaternion from) => 2 * Math.Acos(Math.Min(1, Math.Abs(Quaternion.Dot(block.Block.Data.GetWorldTransform().Orientation, from)))) * 180 / Math.PI;

    private static Vector3D Middle(Placed block) => block.Block.Data.GetWorldTransform().Position;

    private static IEnumerable<Step> ShipDrive(Bench on, string drive)
    {
        string name = Short(drive);
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, drive, on.Place, made => ship = made))
            yield return step;
        Placed core = ship.Drive;
        on.Stage("charged: its lights are blue");
        ship.Panel.Drive.JumpKm = 100;
        Goods.Charge(ship.Panel);
        yield return Shows(on, ship.Panel, Lamp.Ready);
        foreach (Step step in on.Look($"{name}-1-ready-front", Round(core, 1, 0.45, 0.3), Middle(core), 4)
            .Concat(on.Look($"{name}-2-ready-straight", Round(core, 1, 0, 0, 0.9), Middle(core)))
            .Concat(on.Look($"{name}-3-ready-back", Round(core, -1, 0.6, 0.45, 1.6), Middle(core)))
            .Concat(on.Look($"{name}-4-ready-100m", Middle(core) + 100 * Vector3D.Normalize(Round(core, 1, 0.45, 0.3) - Middle(core)), Middle(core))))
            yield return step;

        on.Stage("in its pause after a wormhole: its lights are red and fill up");
        Tire(ship.Panel);
        yield return Shows(on, ship.Panel, Lamp.Recharging);
        foreach (Step step in on.Look($"{name}-5-recharging", Round(core, 1, 0.45, 0.3), Middle(core))
            .Concat(on.Look($"{name}-5-recharging-straight", Round(core, 1, 0, 0, 0.9), Middle(core))))
            yield return step;
        ship.Panel.Drive.CooldownLeft = 0;

        on.Stage("switched off: it is dark");
        PowerableBlockComponent power = core.Get<PowerableBlockComponent>();
        power.Enabled = false;
        yield return Shows(on, ship.Panel, Lamp.Off);
        foreach (Step step in on.Look($"{name}-6-off", Round(core, 1, 0.45, 0.3), Middle(core)))
            yield return step;
        foreach (Step step in Goods.Refill(on, ship.Battery))
            yield return step;
        power.Enabled = true;
        yield return on.Until("it runs again", () => ship.Panel.Drive.Working, 10);

        on.Stage("a wormhole open: its lights are orange and it moves");
        ship.Panel.Drive.OpenSeconds = 40;
        foreach (Step step in ship.Open(100)
            .Append(Shows(on, ship.Panel, Lamp.Active))
            .Concat(on.Look($"{name}-7-active", Round(core, 1, 0.45, 0.3), Middle(core)))
            .Concat(on.Look($"{name}-8-active-a-moment-later", Round(core, 1, 0.45, 0.3), Middle(core), 1)))
            yield return step;

        on.Stage("painted red, then black: only the plates change");
        core.Get<CubeBlockComponent>().Color = Red;
        foreach (Step step in on.Look($"{name}-9-painted-red", Round(core, 1, 0.45, 0.3), Middle(core)))
            yield return step;
        core.Get<CubeBlockComponent>().Color = Black;
        foreach (Step step in on.Look($"{name}-10-painted-black", Round(core, 1, 0.45, 0.3), Middle(core)))
            yield return step;
        on.Must(core.Stands, "the drive still stands");
    }

    /// <summary>A picture alone proves nothing: what the lights are told is held against what they should show.</summary>
    private static Step Shows(Bench on, Panel panel, Lamp lamp) =>
        on.Until($"its lights are told to be {lamp switch { Lamp.Ready => "blue", Lamp.Active => "orange", Lamp.Recharging => "red", _ => "dark" }}", () => new Backstage(on.World).LampOf(panel) == lamp, 10, () => $"{new Backstage(on.World).LampOf(panel)}");

    /// <summary>Puts a drive into the middle of its pause after a wormhole: that takes no power away, so its lights stay on.</summary>
    private static void Tire(Panel panel) => panel.Drive.CooldownLeft = 0.6f * (float)Backstage.RulesFor(panel.Drive).CooldownSeconds;

    private static IEnumerable<Step> SideBySide(Bench on)
    {
        Craft full = null!, empty = null!;
        foreach (Step step in Craft.Build(on, "WormholeDrivePerformance", on.Place, made => full = made).Concat(Craft.Build(on, "WormholeDrivePerformance", on.Place + new Vector3D(3, 0, 0), made => empty = made)))
            yield return step;
        (full.Panel.Drive.JumpKm, empty.Panel.Drive.JumpKm) = (100, 400);
        Goods.Charge(full.Panel);
        Goods.Charge(empty.Panel);
        Tire(empty.Panel);
        Vector3D middle = (Middle(full.Drive) + Middle(empty.Drive)) / 2;
        foreach (Step step in on.Look("Two-drives-left-red-400-right-blue-100", middle + 6 * full.Forward + new Vector3D(0, 1, 0), middle, 4))
            yield return step;
        yield return Shows(on, full.Panel, Lamp.Ready);
        yield return Shows(on, empty.Panel, Lamp.Recharging);
    }

    private static IEnumerable<Step> Machines(Bench on)
    {
        GateTests.Pair pair = null!;
        foreach (Step step in GateTests.Linked(on, twoSectors: false, made => pair = made))
            yield return step;
        Placed vessel = pair.Far.Drive, cage = pair.Home.Drive;
        Quaternion stood = vessel.Block.Data.GetWorldTransform().Orientation, stoodToo = cage.Block.Data.GetWorldTransform().Orientation;
        on.Stage("the gate stands open");
        foreach (Step step in on.Look("Vessel-1-open", Round(vessel, 1, 0, 0.1, 1), Middle(vessel), 5)
            .Concat(on.Look("Vessel-2-open-side", Round(vessel, 0.6, -1, 0.3, 1.1), Middle(vessel)))
            .Concat(on.Look("Vessel-3-open-ball-fills-the-screen", Round(vessel, 1, 0, 0, 0.62), Middle(vessel), 4))
            .Concat(on.Look("Vessel-4-the-other-way-to-compare-the-pace", Round(vessel, 1, 0, 0, 1), Middle(vessel) + 500 * (Vector3D)vessel.Block.Data.GetWorldTransform().Orientation.GetForward(), 4)))
            yield return step;
        yield return Shows(on, pair.Far.Panel, Lamp.Active);

        on.Stage("the gate shuts: the plates go back");
        pair.Home.Panel.Drive.Order = DriveOrder.Close;
        yield return on.Until("the gate closes", () => pair.Far.Gate == null, 30);
        foreach (int second in new[] { 1, 2, 3, 4 })
            foreach (Step step in on.Look($"Vessel-5-shuts-{second}", Round(vessel, 1, 0.2, 0.1, 0.95), Middle(vessel), 0.4))
                yield return step;
        yield return on.Wait(12);
        foreach (Step step in on.Look("Vessel-6-shut", Round(vessel, 1, 0, 0.1, 0.95), Middle(vessel))
            .Concat(on.Look("Vessel-7-shut-from-the-side", Round(vessel, 0.6, -1, 0.3, 1), Middle(vessel)))
            .Concat(on.Look("Cage-1-shut", Round(cage, 1, 0.3, 0.2, 1), Middle(cage), 4)))
            yield return step;

        on.Stage("the gate opens again: rods, plates and rings move");
        Goods.Charge(pair.Home.Panel);
        Goods.Charge(pair.Far.Panel);
        yield return on.Until("the panel lets it open again", () => pair.Home.Panel.Drive is { Working: true, CooldownLeft: <= 0 }, 90, () => $"{pair.Home.Panel.Drive.CooldownLeft:0} s of pause left");
        pair.Home.Panel.Drive.Order = DriveOrder.Open;
        yield return on.Until("the gate opens", () => pair.Home.Gate != null, 30, () => pair.Home.Panel.View.Status.ReplaceLineEndings(" / "));
        foreach (int second in new[] { 1, 2, 3, 4, 5 })
            foreach (Step step in on.Look($"Vessel-8-opens-{second}", Round(vessel, 1, 0.2, 0.1, 0.95), Middle(vessel), 0.4))
                yield return step;
        foreach (Step step in on.Look("Cage-2-open", Round(cage, 1, 0.3, 0.2, 1), Middle(cage), 4)
            .Concat(on.Look("Cage-3-open-a-moment-later", Round(cage, 1, 0.3, 0.2, 1), Middle(cage), 0.5))
            .Concat(on.Look("Cage-4-ball-fills-the-screen", Round(cage, 1, 0, 0, 0.62), Middle(cage), 4)))
            yield return step;
        yield return Shows(on, pair.Home.Panel, Lamp.Active);
        on.Must(vessel.Stands && cage.Stands, "both machines still stand");
        on.Check(Turned(vessel, stood) < 1 && Turned(cage, stoodToo) < 1, "neither has turned over", $"{Turned(vessel, stood):0.0} and {Turned(cage, stoodToo):0.0} degrees");
    }

    private static IEnumerable<Step> Outside(Bench on)
    {
        foreach ((string name, string drive, double wide) in new[] { ("Wormhole", "WormholeDriveIndustrial", 2.5), ("Wide-wormhole", "WormholeDriveMilitary", 5.0) })
        {
            Craft ship = null!;
            foreach (Step step in Craft.Build(on, drive, on.Place + (wide > 3 ? new Vector3D(5000, 0, 0) : Vector3D.Zero), made => ship = made))
                yield return step;
            ship.Panel.Drive.OpenSeconds = 90;
            ship.Panel.Drive.WormholeScale = (float)wide;
            ship.Panel.Drive.JumpKm = 200;
            Goods.Charge(ship.Panel);
            yield return on.Wait(1);
            on.Stage($"{name}: press Open wormhole and watch it tear open");
            ship.Panel.Drive.Order = DriveOrder.Open;
            yield return on.Until("the wormhole opens", () => ship.Hole != null, 30, () => ship.Panel.View.Status.ReplaceLineEndings(" / "));
            Mouth mouth = ship.Hole!.Mouths[0];
            Vector3D centre = mouth.Door.Centre, axis = mouth.Door.Axis;
            double radius = mouth.Cycle.Radius;
            Vector3D side = Vector3D.Normalize(Vector3D.Cross(axis, Vector3D.Up));
            Vector3D From(double before, double aside, double above) => centre + radius * (aside * side - before * axis + above * Vector3D.Up);
            foreach (Step step in on.Look($"{name}-1-tears-open", From(3, 0.8, 0.4), centre, 0.5)
                .Concat(on.Look($"{name}-2-a-moment-later", From(3, 0.8, 0.4), centre, 1.5)))
                yield return step;
            yield return on.Until("the opening has torn all the way open", () => mouth.Cycle.Formed(mouth.Age(new Backstage(on.World).Now)), 30);
            foreach (Step step in on.Look($"{name}-3-open-ahead", From(2.6, 0, 0), centre)
                .Concat(on.Look($"{name}-4-open-aslant", From(2.2, 1.6, 0.6), centre))
                .Concat(on.Look($"{name}-5-open-close-up", From(0.8, 0.5, 0), centre))
                .Concat(on.Look($"{name}-6-from-behind", From(-2.6, 0.5, 0.3), centre, around: true))
                .Concat(on.Look($"{name}-7-far-off", From(40, 3, 1), centre, around: true)))
                yield return step;
            on.Check(ship.Hole != null, "it still stands");
            on.Yard.Clear();
            yield return on.Wait(3);
        }
    }

    private static IEnumerable<Step> GoesIn(Bench on)
    {
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => ship = made))
            yield return step;
        foreach (Vector3I side in new[] { new Vector3I(1, 0, 0), new Vector3I(-1, 0, 0) })
            yield return on.Stands(on.Yard.Beside(ship.Drive, "FighterCockpit300", side));
        ship.Panel.Drive.OpenSeconds = 60;
        foreach (Step step in ship.Open(500))
            yield return step;
        Mouth mouth = ship.Hole!.Mouths[0];
        Vector3D aside = Vector3D.Normalize(Vector3D.Cross(mouth.Door.Axis, Vector3D.Up)), from = mouth.Door.Centre - 14 * mouth.Door.Axis + 16 * aside + new Vector3D(0, 5, 0);
        foreach (Step step in on.Look("Goes-in-1-the-place", from, mouth.Door.Centre))
            yield return step;
        on.Stage("it flies in: half of it is through");
        yield return on.Until("its nose is through the opening", () =>
        {
            ship.Push(mouth.Door.Axis * 25);
            return ship.Trip != null || mouth.Door.Depth(ship.Where) > -2;
        }, 90, () => ship.Stands(mouth.Door.Axis));
        foreach (Step step in on.Look("Goes-in-2-half-through", from, mouth.Door.Centre, 0)
            .Concat(on.Look("Goes-in-3-just-in", from, mouth.Door.Centre, 0))
            .Concat(on.Look("Goes-in-4-seen-from-behind", mouth.Door.Centre - 40 * mouth.Door.Axis + new Vector3D(0, 6, 0), mouth.Door.Centre, 0, around: true)))
            yield return step;
        yield return on.Until("it is inside the tunnel", () => ship.Trip != null, 20, () => ship.Stands(mouth.Door.Axis));
        yield return on.Until("it comes out again", () => ship.Trip == null, 120);
        ship.Follow();
    }

    private static IEnumerable<Step> Ride(Bench on, double km, bool red)
    {
        string name = red ? "Red-tunnel" : "Tunnel";
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => ship = made))
            yield return step;
        Placed seat = on.Yard.Beside(ship.Drive, "Cockpit150", new Vector3I(1, 0, 0));
        yield return on.Stands(seat);
        on.Stage("the engineer takes the seat");
        on.Engineer.Sit(seat);
        yield return on.Until("they sit", () => on.Engineer.Sits, 10);
        ship.Panel.Drive.OpenSeconds = 60;
        foreach (Step step in ship.Open(km, backwards: red)
            .Concat(on.Look($"{name}-1-before-it", null, Vector3D.Zero, aboard: true))
            .Concat(ship.FlyIn()))
            yield return step;
        on.Stage("inside: the player's own view, from behind and from ahead");
        yield return on.Wait(1.5);
        foreach (Step step in on.Look($"{name}-2-the-players-own-view", null, Vector3D.Zero, 0.7, aboard: true)
            .Concat(on.Look($"{name}-3-from-behind", new Vector3D(6, 7, 26), new Vector3D(0, 0, -60), 0.7, aboard: true))
            .Concat(on.Look($"{name}-4-from-ahead", new Vector3D(-8, 4, -24), Vector3D.Zero, 0.7, aboard: true))
            .Concat(on.Look($"{name}-5-to-the-side", new Vector3D(0, 5, 4), new Vector3D(60, 0, -10), 0.7, aboard: true))
            .Concat(on.Look($"{name}-6-from-behind-later", new Vector3D(6, 7, 26), new Vector3D(0, 0, -60), 0.7, aboard: true)))
            yield return step;
        yield return on.Until("the ship comes out again", () => ship.Trip == null, 300);
        foreach (int moment in new[] { 1, 2, 3, 4 }) // (what goes by in a second is judged by more than one picture)
            foreach (Step step in on.Look($"{name}-7-out-again-{moment}", null, Vector3D.Zero, 0.4, aboard: true))
                yield return step;
        if (red && !seat.Stands)
            on.Note("The red tunnel tore the cockpit off, and the pilot with it: it is meant to be that rough.");
        else
            on.Check(on.Engineer.Sits, "they still sit in the ship");
        if (on.Engineer.Sits)
            on.Engineer.GetUp();
        yield return on.Until("they get up again", () => !on.Engineer.Sits, 10);
        ship.Follow();
    }
}
