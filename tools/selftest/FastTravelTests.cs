using System.Reflection;
using Keen.Game2.Simulation.GameSystems.FastTravel;
using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game;
using WormholeDrive.Rules;

namespace WormholeDrive.SelfTest;

/// <summary>The game's own fast travel between its stations: refused where a gate stands for the same way, and left alone everywhere else.</summary>
internal static class FastTravelTests
{
    private static readonly MethodInfo Valid = typeof(FastTravelServerSessionComponent).GetMethod("IsValidDestination", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new StopTest("the game asks for its fast travel in another way now");

    public static IEnumerable<TestCase> All => [new([163], "The game's fast travel is refused where a gate stands, and only there", EveryWay)];

    private static IEnumerable<Step> EveryWay(Bench on)
    {
        var behind = new Backstage(on.World);
        if (on.World.GetEntitiesOfType<FastTravelFieldComponent>().Count() < 2)
        {
            on.Note("This world has no stations with fast travel.");
            yield break;
        }
        var travel = on.World.Get<FastTravelServerSessionComponent>();
        if (behind.Settings.StationGateNetwork)
            yield return on.Until("the gates between the stations stand", () => behind.Prebuilt.Count > 0 && ServerRules.Gated != null, 30);
        List<(FastTravelFieldComponent From, FastTravelFieldComponent To)> ways = [.. from a in travel.Fields from b in travel.Fields where a != b && a.Destinations.Contains(b.Name) select (a, b)];
        on.Must(ways.Count > 0, "the game has ways to travel fast", $"{ways.Count} between {travel.Fields.Count()} stations");
        var wrong = new List<string>();
        int gated = 0, free = 0, closed = 0;
        foreach ((FastTravelFieldComponent from, FastTravelFieldComponent to) in ways)
        {
            bool game, ours;
            using (new LentRules(on.World, own => own with { ReplaceFastTravel = false }))
                game = Goes(on, travel, from, to);
            using (new LentRules(on.World, own => own with { ReplaceFastTravel = true }))
                ours = Goes(on, travel, from, to);
            if (!game)
            {
                closed++;
                continue;
            }
            bool stands = ServerRules.Gated == null || ServerRules.Gated.Any(l => l.Joins(from.Name, to.Name));
            (gated, free) = stands ? (gated + 1, free) : (gated, free + 1);
            if (ours == stands)
                wrong.Add($"{from.Name} to {to.Name}: {(stands ? "a gate leads there, but fast travel goes too" : "no gate leads there, and fast travel is refused")}");
            bool map = ServerRules.Gated != null && FastTravelRule.Refused(true, ServerRules.Gated, from.Name, to.Name);
            if (map != stands && ServerRules.Gated != null)
                wrong.Add($"{from.Name} to {to.Name}: the map says something else than the server");
        }
        on.Must(gated + free > 0, "a player who knows every station could take them", $"{closed} the game itself refuses");
        on.Check(wrong.Count == 0, "each is refused where a gate leads the same way, and goes everywhere else", $"{gated} refused, {free} free{(wrong.Count == 0 ? "" : ": " + string.Join("; ", wrong.Take(5)))}");
        if (behind.Settings.StationGateNetwork)
            on.Check(gated > 0, "some of them have a gate");
        on.Note($"no gate leads: {string.Join(", ", ways.Where(w => ServerRules.Gated?.Any(l => l.Joins(w.From.Name, w.To.Name)) == false).Select(w => $"{w.From.Name} to {w.To.Name}").Take(8))}");
        on.Check(behind.Settings.ReplaceFastTravel, "this world's settings have gates replace fast travel (ReplaceFastTravel)");
    }

    /// <summary>What the server says to a ship that is at one of them and wants to the other, for a player who knows them all.</summary>
    private static bool Goes(Bench on, FastTravelServerSessionComponent travel, FastTravelFieldComponent from, FastTravelFieldComponent to)
    {
        WorldTransform at = from.Data.GetWorldTransform();
        var ship = new OrientedBoundingBoxD(new BoundingBoxD(new Vector3D(-1), new Vector3D(1)), at);
        AllKnown.On = true;
        try
        {
            return (bool)Valid.Invoke(travel, [on.Engineer.Identity, ship, to])!;
        }
        finally
        {
            AllKnown.On = false;
        }
    }
}
