using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace WormholeDrive.SelfTest;

/// <summary>A generator that has pulled its ice in is no longer bound to where it came from: a pipe that is cut, a ship that undocks.</summary>
internal static class IceJoinedTests
{
    public static IEnumerable<TestCase> All =>
    [
        new([], "With its pipe cut a generator goes on cooling with the ice in it", Cut),
        new([], "Undocked while it cools it goes on with the ice in it", Undocked),
        new([116], "Ice out of a docked ship on the way through a wormhole", OnTheWay),
    ];

    /// <summary>Has it go on by itself until it has nothing left, and says so then.</summary>
    private static IEnumerable<Step> GoesOn(Bench on, Placed drive, Func<double> beside)
    {
        Panel panel = new(drive);
        double inside = Goods.IceInside(drive), left = beside();
        yield return on.Wait(5);
        on.Check(beside() == left, "nothing goes over any more", $"{left:N0} to {beside():N0} kg");
        on.Check(Goods.IceInside(drive) < inside && !panel.Drive.Heat.Overloading, "it goes on cooling with what it has", $"{inside:N0} to {Goods.IceInside(drive):N0} kg, {panel.Drive.Heat.Degrees:0} degrees");
        yield return on.Hope("the panel counts only that", () => panel.Says($"({new Backstage(on.World).IceFor(panel):N0} in the generator)") && panel.Says($"coolant: {new Backstage(on.World).IceFor(panel):N0} kg ice"), 5, () => panel.Text);
        on.Stage("the last of it melts");
        Goods.Leave(Goods.Storage(drive)!, 100);
        yield return on.Hope("then it isn't cooled any more, and says what it needs", () => panel.Drive.Heat.Overloading && panel.Says("NOT COOLED"), 20, () => panel.Text);
        on.Check(beside() == left, "and still nothing has gone over", $"{left:N0} to {beside():N0} kg");
        panel.Drive.Heat = default;
    }

    private static IEnumerable<Step> Cut(Bench on)
    {
        Placed drive = null!, tube = null!;
        foreach (Step step in PipeTests.DriveWithTube(on, on.Place, (d, t) => (drive, tube) = (d, t)))
            yield return step;
        Placed box = on.Yard.Join(tube, "", "CargoContainer250");
        yield return on.Stands(box);
        Goods.PutIce(box, 20_000);
        on.Stage("heat it up, and take the tube away once it has filled up");
        new Panel(drive).Drive.Heat = new HeatState(900, Load: 3);
        yield return on.Until("ice comes in", () => Goods.IceInside(drive) > 0, 5);
        Goods.Leave(Goods.Storage(drive)!, 3000); // (under half: it would fill up again in the next moment)
        tube.Get<CubeBlockComponent>().ChangeBuildProgress(-1);
        yield return on.Until("the tube is gone", () => !tube.Stands, 5);
        // (Without the tube the container is a grid of its own, and the game has made it anew for that.)
        Entity split = on.World.GetEntitiesOfType<CubeGridComponent>().FirstOrDefault(g => g != drive.Grid && (g.Data.GetWorldTransform().Position - on.Place).Length() < 100) ?? throw new StopTest("the container is gone");
        on.Yard.Adopt(split);
        InventoryComponent store = Yard.Of<InventoryComponent>(split) ?? throw new StopTest("the container is gone");
        on.Must(store.CountItem(Goods.Ice) > 5000, "the container still has most of the ice", $"{store.CountItem(Goods.Ice):N0} kg");
        foreach (Step step in GoesOn(on, drive, () => (double)store.CountItem(Goods.Ice)))
            yield return step;
    }

    private static IEnumerable<Step> Undocked(Bench on)
    {
        Placed drive = null!, tube = null!;
        foreach (Step step in PipeTests.DriveWithTube(on, on.Place, (d, t) => (drive, tube) = (d, t)))
            yield return step;
        on.Stage("a connector behind the tube; another ship with a connector and a container of ice");
        Placed ours = on.Yard.Join(tube, "", "Connector150", "LargeConveyor_Back");
        yield return on.Stands(ours);
        Placed theirs = on.Yard.Found("docked ship", "Connector150", on.Place + new Vector3D(0, 60, 0), still: false);
        yield return on.Stands(theirs);
        Placed box = on.Yard.Join(theirs, "LargeConveyor_Back", "CargoContainer250");
        yield return on.Stands(box);
        Goods.PutIce(box, 20_000);
        foreach (Step step in Joints.Dock(on, ours, theirs))
            yield return step;
        on.Stage("heat it up");
        new Panel(drive).Drive.Heat = new HeatState(900, Load: 3);
        yield return on.Until("ice comes in out of the docked ship", () => Goods.IceInside(drive) > 0, 5);
        yield return on.Wait(3);
        on.Stage("undock");
        Joints.Undock(ours);
        yield return on.Until("the ships undock", () =>
        {
            if (Joints.Docked(ours))
                return false;
            Goods.Leave(Goods.Storage(drive)!, 3000); // (it wants tonnes more in this very moment: they are not to jump over)
            return true;
        }, 5);
        foreach (Step step in GoesOn(on, drive, () => Goods.IceIn(box)))
            yield return step;
    }

    private static IEnumerable<Step> OnTheWay(Bench on)
    {
        Coupled pair = null!;
        foreach (Step step in Coupled.Build(on, on.Place, heavy: false, made => pair = made))
            yield return step;
        on.Stage("all the ice is in the docked ship");
        Goods.Leave(Goods.StoreOf(pair.Ship.Box), 0);
        InventoryComponent store = Yard.Of<InventoryComponent>(pair.Other) ?? throw new StopTest("the docked ship has no container");
        double had = (double)store.AddItem(new ItemStack(Goods.Ice, 20_000));
        on.Must(had > 5000, "it takes the ice", $"{had:N0} kg");
        foreach (Step step in pair.Ship.Open(1000))
            yield return step;
        pair.Remember();
        double worst = 0, fullest = 0;
        foreach (Step step in pair.Ship.FlyThrough(watch: () => (worst, fullest) = (Math.Max(worst, pair.Moved.Metres), Math.Max(fullest, pair.Ship.Ice))))
            yield return step;
        on.Check(fullest > 1000, "ice goes over into the generator on the way", $"{fullest:N0} kg at most");
        on.Check(worst < 0.25, "the docked ship stays in its place meanwhile", $"{100 * worst:0.0} cm at most");
        pair.Same("as they come out");
        yield return on.Until("the generator is cold again", () => !pair.Ship.Panel.Drive.Heat.Hot, 180, () => $"{pair.Ship.Panel.Drive.Heat.Degrees:0} degrees");
        double left = (double)store.CountItem(Goods.Ice) + pair.Ship.Ice;
        on.Check(left < had && Math.Abs(new Backstage(on.World).IceFor(pair.Ship.Panel) - left) < 30, "the panel counts what is left in both", $"{had:N0} to {left:N0} kg: {pair.Ship.Panel.Text}");
        pair.Same("once it is cold");
    }
}
