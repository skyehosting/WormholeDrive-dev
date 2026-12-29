using Keen.Game2.Simulation.GameSystems.BlockPlacement;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Drive;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>The drives of earlier versions: they are in no menu any more, but what was built with them goes on working.</summary>
internal static class OldDriveTests
{
    public static IEnumerable<TestCase> All =>
    [
        new([137], "The old small drive still jumps", on => Jumps(on, "WormholeDriveSmall")),
        new([137], "The old large drive still jumps", on => Jumps(on, "WormholeDrive")),
        new([148], "A blueprint with the old small drive is built from its projection in survival", on => FromProjection(on, "WormholeDriveSmall")),
        new([148], "A blueprint with the old large drive is built from its projection in survival", on => FromProjection(on, "WormholeDrive")),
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

    private static IEnumerable<Step> FromProjection(Bench on, string drive)
    {
        Placed old = on.Yard.Found("a ship of an earlier version", drive, on.Place, still: false);
        yield return on.Stands(old);
        WormholeDriveComponent its = old.Get<WormholeDriveComponent>();
        (its.JumpKm, its.Failsafe, its.WormholeScale) = (321, false, 3.5f);
        on.Stage("project its blueprint 60 m further on, and build the drive from it");
        (BuildResultEnum result, Entity? block) = Projected.Weld(on, Projected.Show(on, old.Grid, on.Place + new Vector3D(60, 0, 0)));
        on.Must(result == BuildResultEnum.Success && block != null, "the game lets a player in survival build it", $"{result}");
        yield return on.Wait(0.5);
        CubeBlockComponent made = block!.Get<CubeBlockComponent>();
        on.Check(made.EffectiveBuildProgress < 0.1, "it isn't given for free: it stands as a frame", $"built {100 * made.EffectiveBuildProgress:0} %");
        WormholeDriveComponent works = block.Components.OfType<WormholeDriveComponent>().First();
        on.Check(!works.Working, "the frame doesn't work yet");
        made.ChangeBuildProgress(1);
        yield return on.Until("welded up, it is whole", () => made.EffectiveBuildProgress > 0.99, 5, () => $"built {100 * made.EffectiveBuildProgress:0} %");
        on.Check(works.StoredKj < 1, "and its drive is empty", $"{works.StoredKj / 3600:N1} kWh");
        on.Check(works is { JumpKm: 321, Failsafe: false, WormholeScale: 3.5f }, "and is set as the one it was copied from", $"{works.JumpKm} km, failsafe {(works.Failsafe ? "on" : "off")}, {works.WormholeScale} times the ship");
        yield return on.Until("it gets a name of its own", () => works.GateId.Length > 0 && works.GateId != its.GateId && !works.GateId.Contains(';'), 5, () => works.GateId);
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
