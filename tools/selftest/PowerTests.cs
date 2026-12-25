using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Production.ItemConverters;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Drive;

namespace WormholeDrive.SelfTest;

/// <summary>Where a drive's power comes from, how much it keeps, and that it leaves the rest of the ship its share.</summary>
internal static class PowerTests
{
    private const double KilojoulesPerKwh = 3600;

    public static IEnumerable<TestCase> All =>
    [
        new([170], "A uranium reactor fills the drive, after the rest of the ship", Reactor),
        new([114], "The drive takes what is missing from the batteries", Batteries),
        new([188], "Each drive stores what it says, and no more", Stores),
    ];

    private static IEnumerable<Step> Reactor(Bench on)
    {
        on.Stage("place an Industrial drive with a reactor and a lamp on it");
        Placed drive = on.Yard.Found("reactor", "WormholeDriveIndustrial", on.Place, still: false);
        yield return on.Stands(drive);
        Placed reactor = on.Yard.Attach(drive, "Reactor250");
        yield return on.Stands(reactor);
        Placed gas = on.Yard.Attach(reactor, "O2H2Generator150");
        yield return on.Stands(gas);
        var panel = new Panel(drive);
        yield return on.Wait(3);
        on.Check(panel.Drive.StoredKj == 0, "without fuel nothing comes in", panel.Drive.PowerReading());
        on.Stage("put uranium into the reactor");
        double rods = Goods.Fuel(reactor, 50);
        on.Must(rods > 0, "the reactor takes its fuel", $"{rods:0.##} {Goods.FuelOf(reactor).DebugName.Split('\\')[^1]}");
        yield return on.Until("the reactor burns it", () => reactor.Get<ItemToResourceConverterComponent>().IsProcessingResources, 10);
        yield return on.Until("the drive fills up", () => panel.Drive.StoredKj > 10 * KilojoulesPerKwh, 120, () => $"{panel.Drive.StoredKj / KilojoulesPerKwh:0.0} kWh, {panel.Drive.PowerReading()}");
        on.Check(gas.Get<PowerableBlockComponent>().Supplied, "the rest of the ship keeps its power meanwhile");
        double before = panel.Drive.StoredKj, since = on.Now;
        yield return on.Wait(20);
        on.Note($"charges with {(panel.Drive.StoredKj - before) / (on.Now - since) / 1000:0.00} MW from one reactor; {panel.Text}");
        on.Check(Goods.FuelLeft(reactor) < rods, "the uranium gets less", $"{Goods.FuelLeft(reactor):0.###} of {rods:0.##} left");
    }

    private static IEnumerable<Step> Batteries(Bench on)
    {
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => ship = made))
            yield return step;
        on.Stage("fill the battery, leave the drive empty");
        Goods.Fill(ship.Battery, 1);
        ship.Panel.Drive.StoredKj = 0;
        ship.Panel.Drive.JumpKm = 100;
        yield return on.Until("the panel counts the battery", () => ship.Panel.Says("in batteries"), 10, () => ship.Panel.Text);
        double before = Goods.Held(ship.Battery);
        on.Stage("press Open wormhole");
        ship.Panel.Drive.Order = DriveOrder.Open;
        yield return on.Until("the wormhole opens", () => ship.Hole != null, 30, () => ship.Panel.View.Status.ReplaceLineEndings(" / "));
        double after = Goods.Held(ship.Battery);
        on.Check(after < before, "the battery is lower", $"{before / KilojoulesPerKwh:N0} to {after / KilojoulesPerKwh:N0} kWh");
    }

    private static IEnumerable<Step> Stores(Bench on)
    {
        foreach ((string name, string most) in new[] { ("WormholeDrivePerformance", "800 kWh"), ("WormholeDriveIndustrial", "5.40 MWh"), ("WormholeDriveMilitary", "22.00 MWh") })
        {
            on.Stage($"{name}: does it say {most}?");
            Placed drive = on.Yard.Found(name, name, on.Place + new Vector3D(80 * on.Yard.Grids.Count, 0, 0), still: false);
            yield return on.Stands(drive);
            var panel = new Panel(drive);
            yield return on.Hope($"the panel says {most}", () => panel.Says($"of {most}"), 5, () => panel.View.Status.Split('\n')[0]);
            (panel.Drive.JumpKm, panel.Drive.WormholeScale, panel.Drive.OpenSeconds) = (2000, 5, 120);
            yield return on.Wait(6);
            on.Check(panel.Says($"of {most}"), "it says the same with everything set to the most", panel.View.Status.Split('\n')[0]);
        }
    }
}
