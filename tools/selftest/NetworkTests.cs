using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>The gates that stand between NPC stations without anybody's drive.</summary>
internal static class NetworkTests
{
    public static IEnumerable<TestCase> All => [new([162], "Through a gate between two NPC stations, and back", ThereAndBack)];

    private static IEnumerable<Step> ThereAndBack(Bench on)
    {
        var behind = new Backstage(on.World);
        if (!behind.Settings.StationGateNetwork || !TestPlace.Sectors(on.World).Any())
        {
            on.Note(behind.Settings.StationGateNetwork ? "There are no NPC stations in this world." : "This world's settings have no gates between NPC stations (StationGateNetwork is false).");
            yield break;
        }
        yield return on.Until("the world has such gates", () => behind.Prebuilt.Count > 0, 30);
        Wormhole gate = behind.Prebuilt.MinBy(g => g.Kilometres)!;
        on.Note($"{behind.Prebuilt.Count} gates stand; the shortest is {gate.Kilometres:N0} km long");
        foreach ((Mouth from, Mouth to) in new[] { (gate.Mouths[0], gate.Mouths[1]), (gate.Mouths[1], gate.Mouths[0]) })
        {
            Craft ship = null!;
            foreach (Step step in Craft.Build(on, "WormholeDrivePerformance", GateTests.Before(on, from), made => ship = made))
                yield return step;
            int blocks = ship.Blocks;
            foreach (Step step in ship.FlyThrough(from.Door.Axis))
                yield return step;
            GateTests.Arrived(on, ship, to);
            on.Check(ship.Speed > 5, "it flies on", $"{ship.Speed:0} m/s");
            yield return on.Wait(5);
            on.Check(!ship.Grid.Gone() && ship.Blocks == blocks, "the ship is whole", ship.Grid.Gone() ? "gone" : $"{ship.Blocks} of {blocks} blocks");
        }
    }
}
