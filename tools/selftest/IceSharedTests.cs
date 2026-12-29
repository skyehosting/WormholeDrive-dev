using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Drive;
using WormholeDrive.Game.Server;
using WormholeDrive.Rules;

namespace WormholeDrive.SelfTest;

/// <summary>Ice that several live off: a generator pulls in what its own heat still takes, and no more. What is left over stays where the others reach it.</summary>
internal static class IceSharedTests
{
    public static IEnumerable<TestCase> All =>
    [
        new([], "Two hot generators on the same ice both get cold", on => Both(on, "WormholeDriveIndustrial", degrees: 600, load: 1, ice: 9500)),
        new([], "Two hot station generators on the same ice both get cold", on => Both(on, "WormholeDriveStationCage", degrees: 1000, load: 1, ice: 20_000)),
        new([], "A generator takes no more ice than its heat needs", NoMore),
        new([], "A barely warm generator leaves the ice of the ship it is docked to", Visitor),
        new([], "Undocked while its wormhole is open a generator has all the ice it needs", Undocked),
        new([], "The test buttons fill and empty one generator and leave the ice in another", Buttons),
    ];

    /// <summary>There is ice enough for both, but not for one that takes all that fits into it.</summary>
    private static IEnumerable<Step> Both(Bench on, string kind, double degrees, double load, double ice)
    {
        using var rules = new LentRules(on.World, r => r with { OneDrivePerShip = false, StationCooling = true });
        Placed one = null!, two = null!, box = null!;
        foreach (Step step in Twins(on, kind, (a, b, store) => (one, two, box) = (a, b, store)))
            yield return step;
        on.Must(Goods.PutIce(box, ice) == ice, $"{ice:N0} kg of ice go in");
        yield return on.Wait(3);
        on.Stage("heat both up");
        double each = degrees * load * new Backstage(on.World).Settings.IcePerDegree;
        Panel[] both = [new(one), new(two)];
        foreach (Panel panel in both)
            panel.Drive.Heat = new HeatState(degrees, Load: load);
        bool ran = false, whole = true;
        yield return on.Hope("both are cold again", () =>
        {
            whole = one.Stands && two.Stands;
            ran |= whole && both.Any(p => p.Drive.Heat.Overloading || p.Drive.Heat.Tripped);
            return !whole || both.All(p => !p.Drive.Heat.Hot);
        }, 200, () => string.Join(", ", both.Select(p => $"{p.Drive.Heat.Degrees:0} degrees")));
        on.Must(whole, "both still stand");
        on.Check(!ran, "neither of them ran out of ice meanwhile");
        double left = Goods.IceIn(box) + Goods.IceInside(one) + Goods.IceInside(two);
        on.Check(Math.Abs(ice - 2 * each - left) < 60, "and what neither needed is left", $"{left:N0} of {ice:N0} kg, {each:N0} for each");
    }

    private static IEnumerable<Step> Twins(Bench on, string kind, Action<Placed, Placed, Placed> done)
    {
        Placed one = on.Yard.Found(kind, kind, on.Place, still: kind.Contains("Station")), box = null!;
        yield return on.Stands(one);
        foreach (Step step in Larder.Build(on, one, made => box = made))
            yield return step;
        on.Stage("a second generator behind another tube at the same container");
        Placed tube = on.Yard.Join(box, "ConveyorLeft", "ConveyorStraight250");
        yield return on.Stands(tube);
        Placed two = on.Yard.Join(tube, "", kind);
        yield return on.Stands(two);
        yield return on.Until("the game joins both to it", () => Yard.Joined(tube, box) && Yard.Joined(tube, two), 5);
        done(one, two, box);
    }

    /// <summary>The gas generator beside it lives off the same container, as do the thrusters off that.</summary>
    private static IEnumerable<Step> NoMore(Bench on)
    {
        Placed drive = null!, box = null!;
        foreach (Step step in Alone(on, on.Place, 8000, (d, b) => (drive, box) = (d, b)))
            yield return step;
        double needs = 150 * new Backstage(on.World).Settings.IcePerDegree;
        Panel panel = new(drive);
        on.Stage("the heat of a short jump");
        panel.Drive.Heat = new HeatState(150);
        double least = 8000;
        yield return on.Until("it is cold again", () => (least = Math.Min(least, Goods.IceIn(box))) >= 0 && !panel.Drive.Heat.Hot, 60);
        on.Check(least >= 8000 - needs - 30, "at no time was more taken out of the container than that takes", $"{8000 - least:N0} of {needs:N0} kg");
        on.Check(Goods.IceInside(drive) < 30, "and none of it is left lying in the generator", $"{Goods.IceInside(drive):N0} kg");

        on.Stage("somebody has put more than that into the generator by hand");
        Goods.PutInside(drive, 2 * needs);
        double had = Goods.IceIn(box);
        panel.Drive.Heat = new HeatState(150);
        yield return on.Until("it is cold once more", () => !panel.Drive.Heat.Hot, 60);
        on.Check(Goods.IceIn(box) == had && Math.Abs(Goods.IceInside(drive) - needs) < 30, "it melted that, and nothing went out of the container", $"{had:N0} to {Goods.IceIn(box):N0} kg, {Goods.IceInside(drive):N0} left in the generator");
    }

    private static IEnumerable<Step> Alone(Bench on, Vector3D at, double ice, Action<Placed, Placed> done)
    {
        Placed drive = on.Yard.Found("ship with WormholeDriveIndustrial", "WormholeDriveIndustrial", at, still: false), box = null!;
        yield return on.Stands(drive);
        foreach (Step step in Larder.Build(on, drive, made => box = made))
            yield return step;
        on.Must(Goods.PutIce(box, ice) == ice, $"{ice:N0} kg of ice go in");
        yield return on.Wait(3);
        done(drive, box);
    }

    private static IEnumerable<Step> Visitor(Bench on)
    {
        Placed drive = null!, tube = null!;
        foreach (Step step in PipeTests.DriveWithTube(on, on.Place, (d, t) => (drive, tube) = (d, t)))
            yield return step;
        on.Stage("a ship with ice in a container, docked to it");
        Placed ours = on.Yard.Join(tube, "", "Connector150", "LargeConveyor_Back");
        yield return on.Stands(ours);
        Placed theirs = on.Yard.Found("docked ship", "Connector150", on.Place + new Vector3D(0, 60, 0), still: false);
        yield return on.Stands(theirs);
        Placed box = on.Yard.Join(theirs, "LargeConveyor_Back", "CargoContainer250");
        yield return on.Stands(box);
        on.Must(Goods.PutIce(box, 10_000) == 10_000, "10,000 kg of ice go in");
        foreach (Step step in Joints.Dock(on, ours, theirs))
            yield return step;
        yield return on.Wait(3);
        Panel panel = new(drive);
        panel.Drive.Heat = new HeatState(10);
        yield return on.Until("it is cold again", () => !panel.Drive.Heat.Hot, 20);
        on.Check(Goods.IceIn(box) > 9900, "the other ship has the rest of its ice", $"{Goods.IceIn(box):N0} of 10,000 kg");
    }

    /// <summary>What an open wormhole goes on heating is pulled in with the rest: it lasts to the end, also with the ship gone that the ice came from.</summary>
    private static IEnumerable<Step> Undocked(Bench on)
    {
        Coupled pair = null!;
        foreach (Step step in Coupled.Build(on, on.Place, heavy: false, made => pair = made))
            yield return step;
        on.Stage("all the ice is in the docked ship");
        Goods.Leave(Goods.StoreOf(pair.Ship.Box), 0);
        double had = (double)(Yard.Of<InventoryComponent>(pair.Other) ?? throw new StopTest("the docked ship has no container")).AddItem(new ItemStack(Goods.Ice, 20_000));
        on.Must(had > 5000, "it takes the ice", $"{had:N0} kg");
        yield return on.Wait(3);
        foreach (Step step in pair.Ship.Open(200))
            yield return step;
        Panel panel = pair.Ship.Panel;
        yield return on.Wait(1);
        on.Stage("undock with the wormhole still open");
        Joints.Undock(pair.Ours);
        yield return on.Until("they are undocked", () => !Joints.Docked(pair.Ours), 5);
        on.Must(pair.Ship.Hole != null, "the wormhole is still open");
        on.Note($"{panel.Drive.Heat.Degrees:0} degrees, {Goods.IceInside(pair.Ship.Drive):N0} kg in the generator: {panel.Text}");
        bool ran = false;
        yield return on.Until("the wormhole has closed and the generator is cold", () =>
        {
            ran |= panel.Drive.Heat.Overloading;
            return pair.Ship.Hole == null && !panel.Drive.Heat.Hot;
        }, 200, () => $"{panel.Drive.Heat.Degrees:0} degrees, {Goods.IceInside(pair.Ship.Drive):N0} kg");
        on.Check(!ran, "it never ran out of ice");
    }

    private static IEnumerable<Step> Buttons(Bench on)
    {
        using var rules = new LentRules(on.World, r => r with { OneDrivePerShip = false, Debug = true });
        Placed one = null!, two = null!, box = null!;
        foreach (Step step in Twins(on, "WormholeDriveIndustrial", (a, b, store) => (one, two, box) = (a, b, store)))
            yield return step;
        Panel panel = new(one);
        List<InventoryComponent> joined = IceStores.Joined(panel.Drive, Goods.Ice);
        on.Check(joined.Contains(Goods.StoreOf(box)) && !joined.Contains(Goods.Storage(one)!), "its own storage doesn't count as one that is joined to it", $"{joined.Count} are");

        on.Stage("the button that puts ice in");
        panel.Drive.Order = DriveOrder.Ice;
        yield return on.Until("as much as fits is in the generator", () => Goods.IceInside(one) == Melting.Most(one), 5, () => $"{Goods.IceInside(one):N0} kg");
        yield return on.Hope("the panel says so", () => panel.Says($"{Melting.Most(one):N0} kg ice in the generator"), 5, () => panel.Text);
        on.Check(Goods.IceInside(two) == 0, "and none in the other one");

        on.Stage("the button that takes all coolant away");
        Goods.PutInside(two, 1000);
        Goods.PutIce(box, 2000);
        panel.Drive.Order = DriveOrder.Drain;
        yield return on.Until("the generator and the container are empty", () => Goods.IceInside(one) == 0 && Goods.IceIn(box) == 0, 5);
        on.Check(Goods.IceInside(two) == 1000, "the other one has its ice", $"{Goods.IceInside(two):N0} of 1,000 kg");

        on.Stage("hot, and with nothing to cool with");
        panel.Drive.Heat = new HeatState(300);
        yield return on.Hope("the panel says where the ice may be", () => panel.Says("in the generator or in a container joined to it"), 10, () => panel.Text);
        panel.Drive.Heat = default;
    }
}
