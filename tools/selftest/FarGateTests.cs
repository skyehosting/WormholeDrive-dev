using System.Globalization;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>Gates between stations that are far apart: from one end of the star system to the other, out of it, and past a planet.</summary>
internal static class FarGateTests
{
    public static IEnumerable<TestCase> All =>
    [
        new([203, 204], "Link the two sectors that are furthest apart, and fly through", on => Across(on, "Farthest", TestPlace.Furthest(on.World, on.Place))),
        new([203], "Link a sector with a station outside of all sectors, and fly through", on => Across(on, "Outside", TestPlace.Outside(on.World, on.Place))),
        new([203], "A gate leads round the planet between its stations", RoundPlanet),
    ];

    private static IEnumerable<Step> Across(Bench on, string name, (Vector3D A, string InA, Vector3D B, string InB) where)
    {
        double km = (where.A - where.B).Length() / 1000, ice = 0;
        WormholeConfig rules = null!;
        GateTests.Pair pair = null!;
        IEnumerable<Step> linked = GateTests.Linked(on, where, made => pair = made, ready: made =>
        {
            rules = Backstage.RulesFor(made.Home.Panel.Drive);
            ice = Goods.IceIn(made.Home.Box) + Goods.IceIn(made.Far.Box);
            var price = new PowerPrice(rules);
            double hold = price.ToHoldGate(km, 25) / 1000, near = price.ToHoldGate(300, 25) / 1000;
            on.Check(made.Home.Panel.Says(hold.ToString("0.0", CultureInfo.CurrentCulture) + " MW"), "the panel says how much power this distance takes", $"{hold:0.0} MW, and {near:0.0} MW for stations 300 km apart: {made.Home.Panel.Text}");
        });
        foreach (Step step in linked)
            yield return step;
        double opened = on.Now;
        on.Check(pair.Home.Gate!.Kilometres > 0.99 * km, "it is as long as the way between the stations", $"{pair.Home.Gate!.Kilometres:N0} km");

        Mouth mouth = pair.Home.Mouth!;
        foreach (Step step in on.Look($"{name}-1-this-end", GateTests.Front(mouth), mouth.Door.Centre, 4)
                .Concat(on.Look($"{name}-2-the-other-end", GateTests.Front(pair.Far.Mouth!), pair.Far.Mouth!.Door.Centre, 5)))
            yield return step;

        on.Stage("a ship flies through");
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDrivePerformance", GateTests.Before(on, mouth), made => ship = made))
            yield return step;
        Placed seat = on.Yard.Beside(ship.Drive, "Cockpit150", new Vector3I(1, 0, 0));
        yield return on.Stands(seat);
        on.Engineer.Sit(seat);
        yield return on.Until("the pilot sits in it", () => on.Engineer.Sits, 10);
        int blocks = ship.Blocks;
        var watch = new Watch([new Built("the ship", ship.Where, blocks)], []);
        using (var eyes = new Eyes(on, watch))
        {
            foreach (Step step in eyes.Open(on).Concat(ship.FlyThrough(mouth.Door.Axis, watch: eyes.Look)))
                yield return step;
            on.Must(watch.Failed == null, "the ride could be watched to its end", watch.Failed);
            IReadOnlyList<Glance> seen = watch.Seen;
            (double slowest, double fastest) = watch.Speeds(seen[0].Time + (seen[^1].Time - seen[0].Time) * 0.1);
            on.Note($"{seen.Count:N0} pictures {eyes.Whose}, {1000 * watch.LongestPause:0} ms the longest between two");
            on.Check(slowest > 40, "the ride is smooth to the end: the ship is never seen to stop or slow down", $"{slowest:0} to {fastest:0} m/s");
            if (eyes.Played)
                on.Check(watch.LongestPause < 1, "and the picture never stands still", $"{1000 * watch.LongestPause:0} ms at most");
        }
        on.Check(on.Engineer.Sits && on.Engineer.Well, "the pilot sat in it all the way");
        on.Engineer.GetUp();
        yield return on.Until("the pilot gets up", () => !on.Engineer.Sits, 10);
        GateTests.Arrived(on, ship, pair.Far.Mouth!);
        on.Check(Math.Abs(ship.Seconds - rules.TripSeconds(km)) < 15, "it takes as long as the settings say", $"{ship.Seconds:0} s, {rules.TripSeconds(km):0} by the settings");
        yield return on.Wait(3);
        on.Check(ship.Blocks == blocks, "the ship is whole", $"{ship.Blocks} of {blocks} blocks");

        if (Backstage.Cooled(pair.Home.Panel))
        {
            on.Stage("both cores cool down");
            yield return on.Until("the heat of the opening is gone", () => pair.Home.Panel.Drive.Heat.Degrees < 1 && pair.Far.Panel.Drive.Heat.Degrees < 1, 240,
                () => $"{pair.Home.Panel.Drive.Heat.Degrees:N0} and {pair.Far.Panel.Drive.Heat.Degrees:N0} degrees");
            var core = new CoreHeat(rules);
            double Takes(double way) => (core.OpenedGate(way, 25) is var heat ? heat.Degrees * heat.Load : 0) * rules.IcePerDegree;
            double held = (on.Now - opened) * core.HoldingGate(km) * core.GateLoad(km, 25) * rules.IcePerDegree, used = ice - Goods.IceIn(pair.Home.Box) - Goods.IceIn(pair.Far.Box);
            on.Check(Math.Abs(used / (Takes(km) + held) - 1) < 0.1, "the ice this distance takes is used, no more and no less", $"{used:N0} ice of {Takes(km) + held:N0}; opening one 300 km long takes {Takes(300):N0}");
        }
        else
            on.Note("This world's settings have station drives need no coolant (StationCooling is false).");
        on.Check(pair.Home.Gate != null && pair.Open(on), "the gate still stands", pair.Home.Panel.View.Status.ReplaceLineEndings(" / "));
    }

    private static IEnumerable<Step> RoundPlanet(Bench on)
    {
        var behind = new Backstage(on.World);
        if (behind.Planets.Count == 0)
        {
            on.Note("There is no planet in this world, so there is nothing to lead round.");
            yield break;
        }
        PlanetReach planet = behind.Planets.MaxBy(p => p.GravityRadius);
        var up = new Vector3D(0, planet.GravityRadius + 70_000, 0);
        GateTests.Pair pair = null!;
        foreach (Step step in GateTests.Linked(on, (planet.Centre + up, $"space above {planet.Name}", planet.Centre - up, $"space below {planet.Name}"), made => pair = made))
            yield return step;
        Wormhole gate = pair.Home.Gate!;
        on.Check(gate.Round.Count > 0, "its way has a bend", $"{gate.Round.Count}");
        foreach ((Mouth from, Mouth to, string which) in new[] { (gate.Mouths[0], gate.Mouths[1], "there"), (gate.Mouths[1], gate.Mouths[0], "back") })
        {
            WayRound way = gate.Way(from, to);
            double nearest = Enumerable.Range(0, 201).Min(i => (way.At(way.Distance * i / 200) - planet.Centre).Length());
            on.Check(nearest > planet.GravityRadius, $"the way {which} stays out of the planet's gravity", $"{(nearest - planet.GravityRadius) / 1000:0.0} km above it, {way.Distance / 1000:N0} km long");
        }
        on.Stage("a ship flies there, and another one back");
        foreach ((Station start, Station end) in new[] { (pair.Home, pair.Far), (pair.Far, pair.Home) })
        {
            Craft ship = null!;
            Mouth mouth = start.Mouth!;
            foreach (Step step in Craft.Build(on, "WormholeDrivePerformance", GateTests.Before(on, mouth), made => ship = made))
                yield return step;
            int blocks = ship.Blocks;
            foreach (Step step in ship.FlyThrough(mouth.Door.Axis))
                yield return step;
            GateTests.Arrived(on, ship, end.Mouth!);
            yield return on.Wait(3);
            on.Check(ship.Blocks == blocks, "the ship is whole", $"{ship.Blocks} of {blocks} blocks");
        }
    }
}
