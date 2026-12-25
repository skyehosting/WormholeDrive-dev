using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>What a warhead does to a ship's wormhole, and when that comes back.</summary>
internal static class WarheadTests
{
    public static IEnumerable<TestCase> All =>
    [
        new([181], "A ship's wormhole comes back after a warhead while its drive runs", on => Collapse(on, cut: false)),
        new([181], "After a warhead, a drive without power doesn't build its wormhole again", on => Collapse(on, cut: true)),
    ];

    private static IEnumerable<Step> Collapse(Bench on, bool cut)
    {
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => ship = made))
            yield return step;
        ship.Panel.Drive.OpenSeconds = 60;
        foreach (Step step in ship.Open(200))
            yield return step;
        Wormhole first = ship.Hole!;
        foreach (Step step in Bomb.In(on, first.Mouths[0], spares: 1))
            yield return step;
        yield return on.Until("the wormhole collapses", () => ship.Hole != first, 10);
        on.Must(ship.Drive.Stands, "the ship's drive is still there");
        if (cut)
        {
            on.Stage("cut the drive's power before it comes back");
            ship.Battery.Get<PowerableBlockComponent>().Enabled = false;
        }
        double since = on.Now;
        bool again = false;
        yield return on.Hope(cut ? "it stays gone" : "it opens again by itself", () => (again |= ship.Hole is { } hole && hole != first) || cut && on.Now - since > 25, 40, () => ship.Panel.View.Status.ReplaceLineEndings(" / "));
        if (cut)
            on.Check(!again, "no wormhole came back without power", ship.Panel.View.Status.Split('\n')[^1]);
    }
}
