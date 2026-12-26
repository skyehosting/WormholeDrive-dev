using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>The drives of earlier versions: they are in no menu any more, but what was built with them goes on working.</summary>
internal static class OldDriveTests
{
    public static IEnumerable<TestCase> All =>
    [
        new([137], "The old small drive still jumps", on => Jumps(on, "WormholeDriveSmall")),
        new([137], "The old large drive still jumps", on => Jumps(on, "WormholeDrive")),
        new([197], "The old station drive still opens a gate, to a new one", LinksWithNew),
    ];

    private static IEnumerable<Step> Jumps(Bench on, string drive)
    {
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, drive, on.Place, made => ship = made))
            yield return step;
        yield return on.Until("the drive finds the ice", () => new Backstage(on.World).IceFor(ship.Panel) > 0, 5);
        int blocks = ship.Blocks;
        Vector3D start = ship.Where;
        foreach (Step step in ship.Open(200))
            yield return step;
        foreach (Step step in ship.FlyThrough())
            yield return step;
        double km = (ship.Where - start).Length() / 1000;
        on.Check(km is > 195 and < 205, "it comes out 200 km on", $"{km:0.0} km");
        yield return on.Wait(5);
        on.Check(ship.Blocks == blocks, "the ship is whole", $"{ship.Blocks} of {blocks} blocks");
    }

    private static IEnumerable<Step> LinksWithNew(Bench on)
    {
        GateTests.Pair pair = null!;
        foreach (Step step in GateTests.Linked(on, TestPlace.Near(on.Place), made => pair = made, first: "WormholeDriveStation"))
            yield return step;
        Mouth mouth = pair.Home.Mouth!;
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDrivePerformance", GateTests.Before(on, mouth), made => ship = made))
            yield return step;
        foreach (Step step in ship.FlyThrough(mouth.Door.Axis))
            yield return step;
        GateTests.Arrived(on, ship, pair.Far.Mouth!);
    }
}
