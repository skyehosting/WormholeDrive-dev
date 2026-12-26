using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game;
using WormholeDrive.Game.Drive;
using WormholeDrive.Game.Server;
using WormholeDrive.Rules;

namespace WormholeDrive.SelfTest;

/// <summary>Two stations with their own drives, linked by a gate that stays open.</summary>
internal static class GateTests
{
    private const double KilojoulesPerKwh = 3600;

    public static IEnumerable<TestCase> All =>
    [
        new([192, 109, 197], "Link a Cage and a Vessel in two sectors, and fly through", LinkAndFly),
        new([125], "Docked ships through a station gate", DockedThrough),
        new([131], "A gate comes back after a warhead", AfterWarhead),
        new([130], "A closing station gate doesn't hurt a ship that is just coming out", ClosingBehind),
    ];

    internal sealed record Pair(Station Home, Station Far)
    {
        public bool Open(Bench on) => Home.Gate is { } gate && gate.Mouths.All(m => m.Cycle.PhaseAt(m.Age(Now(on))) == MouthPhase.Open);
    }

    private static double Now(Bench on) => new Backstage(on.World).Now;

    /// <summary>Two stations in empty space, 300 km apart, or in two sectors next to each other.</summary>
    internal static IEnumerable<Step> Linked(Bench on, bool twoSectors, Action<Pair> done) =>
        Linked(on, twoSectors ? TestPlace.InTwoSectors(on.World, on.Place, 4000) : TestPlace.Near(on.Place), done);

    /// <summary>Builds both stations, has their reactors charge them, links them and waits until the gate stands.</summary>
    /// <param name="ice">In each of them. None: the panel must warn, and a second press goes all the same.</param>
    /// <param name="ready">Called when both stand, before Link is pressed.</param>
    internal static IEnumerable<Step> Linked(Bench on, (Vector3D A, string InA, Vector3D B, string InB) where, Action<Pair> done, double ice = 20_000,
        string first = "WormholeDriveStationCage", string second = "WormholeDriveStationVessel", Action<Pair>? ready = null)
    {
        (Vector3D a, string inA, Vector3D b, string inB) = where;
        on.Note($"{inA} and {inB}, {(a - b).Length() / 1000:N0} km apart");
        Station home = null!, far = null!;
        foreach (Step step in Station.Build(on, first, $"station in {inA}", a, Quaternion.Identity, made => home = made, ice))
            yield return step;
        foreach (Step step in Station.Build(on, second, $"station in {inB}", b, Quaternion.Identity, made => far = made, ice))
            yield return step;

        on.Stage("pick the other station in the panel");
        yield return on.Until("the panel lists the other station", () => home.Panel.View.Destinations.Length > 0, 15, () => string.Join(" | ", home.Panel.View.Destinations.DefaultIfEmpty(home.Panel.Text)));
        home.Panel.Drive.Destination = home.Panel.View.Destinations.FirstOrDefault(d => d.Contains(Yard.Called)) ?? throw new StopTest($"the list has only {string.Join(" | ", home.Panel.View.Destinations)}");
        on.Stage("the reactors charge both drives");
        (double here, double there, double since) = (home.Panel.Drive.StoredKj, far.Panel.Drive.StoredKj, on.Now);
        yield return on.Wait(15);
        (double mine, double theirs) = ((home.Panel.Drive.StoredKj - here) / (on.Now - since) / 1000, (far.Panel.Drive.StoredKj - there) / (on.Now - since) / 1000);
        on.Check(mine > 5 && theirs > 5, "each charges from its own reactors", $"{mine:0} and {theirs:0} MW");
        on.Note("(Waiting for a full charge would take minutes: both are filled now.)");
        Goods.Charge(home.Panel);
        Goods.Charge(far.Panel);
        yield return on.Until("the panel shows enough power for both", () => home.Panel.View.Needs.FirstOrDefault(n => n.Text.StartsWith("Power")) is { Text.Length: > 0, Level: not NeedLevel.Short }, 30, () => home.Panel.Text);

        on.Stage("press Link");
        var pair = new Pair(home, far);
        ready?.Invoke(pair);
        home.Panel.Drive.Order = DriveOrder.Open;
        if (ice <= 0 && Backstage.Cooled(home.Panel))
        {
            yield return on.Until("the panel warns that there isn't enough coolant, and asks to press again", () => home.Panel.Says("NOT ENOUGH COOLANT") && home.Panel.Says("Open again"), 10, () => home.Panel.Text);
            on.Note(home.Panel.View.Status.ReplaceLineEndings(" / "));
            home.Panel.Drive.Order = DriveOrder.Open;
        }
        yield return on.Until("the gate opens", () => home.Gate != null, 20, () => home.Panel.View.Status.ReplaceLineEndings(" / "));
        yield return on.Until("both ends stand open", () => pair.Open(on), 30);
        on.Check(far.Panel.Drive.GateOpen && home.Panel.Drive.GateOpen, "both panels know the gate is open");
        done(pair);
    }

    /// <summary>A place on the bright side, between the station and its opening; whoever stands by looks on from above.</summary>
    internal static Vector3D Before(Bench on, Mouth mouth, double metres = 60)
    {
        on.Engineer.Go(mouth.Door.Centre + new Vector3D(0, 60, 0) - mouth.Door.Axis * 60, mouth.Door.Centre);
        return mouth.Door.Centre - mouth.Door.Axis * metres;
    }

    /// <summary>Where a player stands to see an opening whole: on its bright side, a little above.</summary>
    internal static Vector3D Front(Mouth mouth) => mouth.Door.Centre - mouth.Door.Axis * 60 + new Vector3D(0, 15, 0);

    internal static void Arrived(Bench on, Craft ship, Mouth there)
    {
        double away = (ship.Where - there.Door.Centre).Length();
        on.Check(away < 1000, "it is at the other station", $"{away:N0} m from that opening");
    }

    private static IEnumerable<Step> LinkAndFly(Bench on)
    {
        Pair pair = null!;
        foreach (Step step in Linked(on, twoSectors: true, made => pair = made))
            yield return step;
        double ice = Goods.IceIn(pair.Home.Box) + Goods.IceIn(pair.Far.Box);
        on.Stage("a ship flies through");
        Mouth mouth = pair.Home.Mouth!;
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDrivePerformance", Before(on, mouth), made => ship = made))
            yield return step;
        int blocks = ship.Blocks;
        foreach (Step step in ship.FlyThrough(mouth.Door.Axis))
            yield return step;
        Arrived(on, ship, pair.Far.Mouth!);
        on.Check(ship.Blocks == blocks, "the ship is whole", $"{ship.Blocks} of {blocks} blocks");
        yield return on.Wait(10);
        on.Check(ship.Blocks == blocks, "and still is ten seconds later");

        on.Stage("shut the gate");
        double Left() => Goods.IceIn(pair.Home.Box) + Goods.IceIn(pair.Far.Box);
        if (Backstage.Cooled(pair.Home.Panel))
            yield return on.Hope("the coolant is used", () => Left() < ice, 60, () => $"{ice:N0} to {Left():N0} ice");
        else
            on.Check(Left() == ice, "no coolant is used: this world's settings have station drives need none (StationCooling is false)", $"{ice:N0} to {Left():N0} ice");
        pair.Home.Panel.Drive.Order = DriveOrder.Close;
        yield return on.Until("the gate closes at both ends", () => pair.Home.Gate == null && pair.Far.Gate == null, 30);
        on.Check(!pair.Home.Panel.Drive.GateOpen && !pair.Far.Panel.Drive.GateOpen, "both panels know it is shut");
    }

    private static IEnumerable<Step> DockedThrough(Bench on)
    {
        Pair pair = null!;
        foreach (Step step in Linked(on, twoSectors: false, made => pair = made))
            yield return step;
        Mouth mouth = pair.Home.Mouth!;
        Coupled ships = null!;
        foreach (Step step in Coupled.Build(on, Before(on, mouth), heavy: false, made => ships = made))
            yield return step;
        ships.Remember();
        foreach (Step step in ships.Ship.FlyThrough(mouth.Door.Axis))
            yield return step;
        on.Check((ships.Ship.Where - pair.Far.Mouth!.Door.Centre).Length() < 1000, "they are at the other station");
        ships.Same("as they come out");
        yield return on.Wait(8);
        ships.Same("eight seconds later");
    }

    private static IEnumerable<Step> AfterWarhead(Bench on)
    {
        Pair pair = null!;
        foreach (Step step in Linked(on, twoSectors: false, made => pair = made))
            yield return step;
        Mouth mouth = pair.Home.Mouth!;
        Wormhole first = pair.Home.Gate!;
        foreach (Step step in Bomb.In(on, mouth))
            yield return step;
        yield return on.Until("the gate collapses", () => pair.Home.Gate != first, 15);
        yield return on.Until("the gate builds itself again", () => pair.Home.Gate is { } again && again != first && pair.Open(on), 90, () => pair.Home.Panel.View.Status.ReplaceLineEndings(" / "));
        on.Check(pair.Home.Panel.Drive.Working && pair.Far.Panel.Drive.Working, "both station drives still run");
        var behind = new Backstage(on.World);
        on.Check(behind.KnownAsOpen(pair.Home.Mouth!) && behind.KnownAsOpen(pair.Far.Mouth!), "Known Signatures counts both ends as open again");
    }

    private static IEnumerable<Step> ClosingBehind(Bench on)
    {
        Pair pair = null!;
        foreach (Step step in Linked(on, twoSectors: false, made => pair = made))
            yield return step;
        Mouth mouth = pair.Home.Mouth!;
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDrivePerformance", Before(on, mouth), made => ship = made))
            yield return step;
        int blocks = ship.Blocks;
        foreach (Step step in ship.FlyIn(mouth.Door.Axis))
            yield return step;
        yield return on.Wait(1);
        on.Stage("shut the gate while the ship is on its way");
        pair.Home.Panel.Drive.Order = DriveOrder.Close;
        yield return on.Until("the ship comes out", () => ship.Trip == null, 60);
        ship.Follow();
        yield return on.Until("the gate has closed", () => pair.Home.Gate == null && pair.Far.Gate == null, 40);
        yield return on.Wait(12);
        on.Check(ship.Blocks == blocks, "the ship is whole after it has closed", $"{ship.Blocks} of {blocks} blocks");
        on.Check(pair.Far.Panel.Drive.Working, "the station's drive still runs");
    }
}
