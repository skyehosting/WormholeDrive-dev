using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.FloatingObjects;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.SelfTest;

/// <summary>A generator's own storage for ice: what goes in, when nothing does, and what becomes of it with the block.</summary>
internal static class IceStorageTests
{
    private const double Ice = 20_000;

    public static IEnumerable<TestCase> All =>
    [
        new([], "Ice goes out of the container into the generator and melts there", Through),
        new([], "Nothing goes into a generator that has no use for ice", Idle),
        new([], "With hydrogen first the ice stays until that is gone", HydrogenFirst),
        new([], "The oldest generators still melt ice straight out of a container", Oldest),
        new([], "Two generators on one ship each have their own ice", Two),
        new([], "Ice in a generator is lost when it is ground down and drops when it breaks", Taken),
    ];

    /// <summary>A generator with a tube, an empty container and a battery, a station's as well as a ship's.</summary>
    private static IEnumerable<Step> Stand(Bench on, string name, int place, Action<Placed, Placed> done, double ice = Ice)
    {
        Placed drive = on.Yard.Found(name, name, on.Place + new Vector3D(100 * place, 0, 0), still: name.Contains("Station") || name == "WormholeDrive"), box = null!;
        yield return on.Stands(drive);
        foreach (Step step in Larder.Build(on, drive, made => box = made))
            yield return step;
        if (ice > 0)
            on.Note($"{Goods.PutIce(box, ice):N0} ice put into the container of {name}");
        done(drive, box);
    }

    private static IEnumerable<Step> Through(Bench on)
    {
        using var rules = new LentRules(on.World, r => r with { StationCooling = true });
        on.Stage("one of each, with a container of ice behind a tube");
        var stand = new List<(Placed Drive, Placed Box)>();
        foreach (string name in Drives.All)
            foreach (Step step in Stand(on, name, stand.Count, (drive, box) => stand.Add((drive, box))))
                yield return step;
        yield return on.Wait(3);
        on.Check(stand.All(s => Goods.IceInside(s.Drive) == 0), "while they are cold nothing goes into them");
        on.Stage("heat them all up");
        // (As much as the container can stand, up to twice what fits into the storage: that one is filled again and again then.)
        var all = stand.Select(s => new Melting(on, s.Drive, s.Box, 300, Math.Min(2 * Melting.Most(s.Drive), 0.8 * Goods.IceIn(s.Box)) / (300 * new Backstage(on.World).Settings.IcePerDegree))).ToList();
        yield return on.Until("all of them are cold", () => all.Count(one => one.Seen()) == all.Count, 120, () => string.Join(", ", all.Select(a => $"{a.Panel.Drive.Heat.Degrees:0}")));
        foreach (Melting one in all)
            one.Adds(Melting.Most(one.Drive));
        foreach (Melting one in all)
            Goods.PutInside(one.Drive, 500); // (they pulled in what they needed, and no more)
        yield return on.Hope("the panels say how much of it is in the generator", () => all.All(a => a.Panel.Says($"{new Backstage(on.World).IceFor(a.Panel):N0} kg ice ({new Backstage(on.World).IceFor(a.Panel) - Goods.IceIn(a.Box):N0} in the generator)")), 5, () => all[0].Panel.Text);
        double[] left = [.. all.Select(a => a.Ice)];
        yield return on.Wait(3);
        on.Check(all.Select(a => a.Ice).SequenceEqual(left), "and once they are cold nothing moves any more");
    }

    private static IEnumerable<Step> Idle(Bench on)
    {
        Placed drive = null!, box = null!, hall = null!, store = null!;
        foreach (Step step in Stand(on, "WormholeDriveIndustrial", 0, (d, b) => (drive, box) = (d, b)).Concat(Stand(on, "WormholeDriveStationCage", 1, (d, b) => (hall, store) = (d, b))))
            yield return step;
        double had = Goods.IceIn(box), stores = Goods.IceIn(store);
        Panel panel = new(drive);
        bool Untouched() => Goods.IceIn(box) == had && Goods.IceInside(drive) == 0;

        on.Stage("cold");
        yield return on.Wait(3);
        on.Check(Untouched(), "a cold generator pulls nothing in");

        on.Stage("hot, but switched off");
        using (new LentRules(on.World, r => r with { SwitchedOffCools = true }))
        {
            panel.Drive.Block.Enabled = false;
            panel.Drive.Heat = new HeatState(300);
            yield return on.Wait(5);
            on.Check(Untouched() && panel.Drive.Heat.Degrees is > 0 and < 300, "it cools by itself, and pulls nothing in", $"{panel.Drive.Heat.Degrees:0} degrees");
            panel.Drive.Block.Enabled = true;
            panel.Drive.Heat = default;
        }

        on.Stage("hot, in creative");
        on.Engineer.Creative(true);
        panel.Drive.Heat = new HeatState(100);
        yield return on.Until("it is cold again", () => !panel.Drive.Heat.Hot, 60);
        on.Check(Untouched(), "in creative it cools without any ice, and pulls nothing in");
        on.Engineer.Creative(false);

        on.Stage("a server that has stations need no coolant");
        using (new LentRules(on.World, r => r with { StationCooling = false }))
        {
            new Panel(hall).Drive.Heat = new HeatState(300);
            yield return on.Wait(3);
            on.Check(Goods.IceIn(store) == stores && Goods.IceInside(hall) == 0, "a station's generator pulls nothing in there");
        }

        on.Stage("a server that has generators cool with hydrogen only");
        using (new LentRules(on.World, r => r with { Cooling = "hydrogen" }))
        {
            panel.Drive.Heat = new HeatState(300);
            yield return on.Wait(3);
            on.Check(Untouched(), "ice is of no use there, and none is pulled in");
            panel.Drive.Heat = default;
        }

        on.Stage("and in survival, by the usual rules");
        panel.Drive.Heat = new HeatState(300);
        yield return on.Until("it does pull ice in", () => Goods.IceInside(drive) > 0, 5);
    }

    private static IEnumerable<Step> HydrogenFirst(Bench on)
    {
        Placed drive = null!, box = null!;
        foreach (Step step in Stand(on, "WormholeDriveIndustrial", 0, (d, b) => (drive, box) = (d, b)))
            yield return step;
        Placed tank = on.Yard.Attach(box, "HydrogenTank500");
        yield return on.Stands(tank);
        Goods.Fill(tank, 1);
        Panel panel = new(drive);
        yield return on.Until("the panel counts the hydrogen", () => panel.Shows(Goods.Held(tank)), 15, () => panel.Text); // (what is new aboard is only seen after a moment)
        (panel.Drive.Coolant, panel.Drive.BackupCoolant) = (CoolantKind.Hydrogen, true);
        double ice = Goods.IceIn(box), full = Goods.Held(tank);
        // (Loads that don't come out even: a crumb of heat that is left over by rounding must not turn to the ice.)
        foreach (double load in new[] { 1, 1.2345678, 0.3333333 })
        {
            on.Stage($"heat it up, {load} times the coolant");
            panel.Drive.Heat = new HeatState(40, Load: load);
            yield return on.Until("it is cold again", () => !panel.Drive.Heat.Hot, 60);
        }
        on.Check(Goods.Held(tank) < full, "hydrogen was used", $"{full:N0} to {Goods.Held(tank):N0} L");
        on.Check(Goods.IceIn(box) == ice && Goods.IceInside(drive) == 0, "the ice is where it was", $"{Goods.IceIn(box):N0} of {ice:N0} kg, {Goods.IceInside(drive):N0} in the generator");

        on.Stage("the tank runs dry");
        Goods.Fill(tank, 0);
        panel.Drive.Heat = new HeatState(300);
        yield return on.Until("it turns to the ice, and pulls it in", () => Goods.IceInside(drive) > 0, 5, () => panel.Text);
        on.Check(!panel.Drive.Heat.Overloading, "without a word of alarm");
    }

    private static IEnumerable<Step> Oldest(Bench on)
    {
        using var rules = new LentRules(on.World, r => r with { StationCooling = true });
        var stand = new List<(Placed Drive, Placed Box)>();
        foreach (string name in new[] { "WormholeDriveSmall", "WormholeDrive", "WormholeDriveStation" })
        {
            foreach (Step step in Stand(on, name, stand.Count, (drive, box) => stand.Add((drive, box))))
                yield return step;
            on.Check(Goods.Storage(stand[^1].Drive) == null, $"{name} has no storage of its own");
        }
        yield return on.Wait(3); // (until then the server may not have found all of it: a moment without ice makes them hotter)
        on.Stage("heat them all up");
        var all = stand.Select(s => new Melting(on, s.Drive, s.Box)).ToList();
        yield return on.Until("all of them are cold", () => all.Count(one => one.Seen()) == all.Count, 120, () => string.Join(", ", all.Select(a => $"{a.Panel.Drive.Heat.Degrees:0}")));
        foreach (Melting one in all)
            one.Adds(most: 0);
        yield return on.Hope("the panels say nothing of ice in the generator", () => all.All(a => a.Panel.Says("kg ice / ") && !a.Panel.Says("in the generator)")), 5, () => all[0].Panel.Text);
    }

    private static IEnumerable<Step> Two(Bench on)
    {
        using var rules = new LentRules(on.World, r => r with { OneDrivePerShip = false });
        Placed one = null!, box = null!;
        foreach (Step step in Stand(on, "WormholeDriveIndustrial", 0, (d, b) => (one, box) = (d, b)))
            yield return step;
        on.Stage("a second generator behind another tube at the same container");
        Placed tube = on.Yard.Join(box, "ConveyorLeft", "ConveyorStraight250");
        yield return on.Stands(tube);
        Placed two = on.Yard.Join(tube, "", "WormholeDriveIndustrial", "");
        yield return on.Stands(two);
        yield return on.Until("the game joins both to it", () => Yard.Joined(tube, box) && Yard.Joined(tube, two), 5);
        Goods.PutInside(two, 1000);
        var behind = new Backstage(on.World);
        double ice = Goods.IceIn(box);
        on.Check(behind.IceFor(new Panel(one)) == ice && behind.IceFor(new Panel(two)) == ice + 1000, "what is in the one counts for that one alone", $"{behind.IceFor(new Panel(one)):N0} and {behind.IceFor(new Panel(two)):N0} kg");

        on.Stage("the container is empty, and the one without ice gets hot");
        Goods.Leave(Goods.StoreOf(box), 0);
        Panel cold = new(one);
        cold.Drive.Heat = new HeatState(300);
        yield return on.Hope("it finds nothing to cool with", () => cold.Drive.Heat.Overloading, 5);
        on.Check(Goods.IceInside(two) == 1000, "and leaves the other's ice alone", $"{Goods.IceInside(two):N0} kg");

        on.Stage("ice for both, and both hot");
        cold.Drive.Heat = default;
        Goods.PutIce(box, Ice);
        double had = Goods.IceIn(box) + 1000, each = behind.Settings.IcePerDegree;
        Melting first = new(on, one, box), second = new(on, two, box);
        yield return on.Until("both of them are cold", () => first.Seen() & second.Seen(), 120);
        double left = Goods.IceIn(box) + first.Inside + second.Inside, melted = had - left;
        on.Check(first.Fullest > 0 && second.Fullest > 1000, "both have filled up", $"{first.Fullest:N0} and {second.Fullest:N0} kg at most");
        on.Check(melted - 2 * 300 * each is >= 0 and < 60, "together they melted what their heat takes", $"{melted:N0} of {2 * 300 * each:N0} kg");
    }

    private static IEnumerable<Step> Taken(Bench on)
    {
        double Loose() => on.World.GetEntitiesOfType<FloatingObjectComponent>().Select(e => e.Get<FloatingObjectComponent>()).Where(f => f.ItemType == Goods.Ice && (f.Entity.Data.GetWorldTransform().Position - on.Place).Length() < 1000).Sum(f => (double)f.Amount);
        foreach (bool ground in new[] { true, false })
        {
            Placed drive = null!, box = null!;
            foreach (Step step in Stand(on, "WormholeDrivePerformance", ground ? 0 : 1, (d, b) => (drive, box) = (d, b), ice: 0))
                yield return step;
            Goods.PutInside(drive, 1500);
            on.Must(Goods.IceInside(drive) == 1500 && Loose() == 0, "ice is in the generator, and none lies about");
            on.Stage(ground ? "grind it down" : "break it");
            CubeBlockComponent block = drive.Get<CubeBlockComponent>();
            if (ground)
                block.ChangeBuildProgress(-1);
            else
                block.DealDamage(new BlockDamageInfo { AbsoluteDamage = 10 * block.Definition.MaxHealth });
            yield return on.Until("the generator is gone", () => !drive.Stands, 5);
            yield return on.Wait(0.5);
            on.Check(ground ? Loose() == 0 : Loose() == 1500, ground ? "the ice in it is gone, as with the game's own gas generator" : "the ice in it lies about", $"{Loose():N0} kg");
        }
        foreach (Entity piece in on.World.GetEntitiesOfType<FloatingObjectComponent>().Where(e => (e.Data.GetWorldTransform().Position - on.Place).Length() < 1000).ToArray())
            on.World.MarkEntityForClose(piece);
    }
}
