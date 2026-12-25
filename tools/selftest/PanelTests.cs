using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Drive;

namespace WormholeDrive.SelfTest;

/// <summary>What the drive's panel refuses, warns of and takes over.</summary>
internal static class PanelTests
{
    public static IEnumerable<TestCase> All =>
    [
        new([186], "A wide ship with a small drive is told it is a tight fit, and gets through", TightFit),
        new([187], "A ship too wide for its drive is told so and opens nothing", TooWide),
    ];

    /// <summary>A Performance with beams out to both sides, so that the ship is about this wide.</summary>
    private static IEnumerable<Step> Wide(Bench on, double metres, Action<Craft> done)
    {
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDrivePerformance", on.Place, made => ship = made))
            yield return step;
        on.Stage($"build beams to both sides until it is about {metres:0} m wide");
        foreach (Vector3I side in new[] { new Vector3I(1, 0, 0), new Vector3I(-1, 0, 0) })
        {
            Placed last = ship.Drive;
            while (0.25 * Math.Abs(side.X > 0 ? last.Box.Item2.X : last.Box.Item1.X) < metres / 2 - 1.5)
            {
                last = on.Yard.Beside(last, "ArmorHeavyCube", side);
                yield return on.Stands(last);
            }
        }
        yield return on.Wait(1);
        done(ship);
    }

    private static IEnumerable<Step> TightFit(Bench on)
    {
        Craft ship = null!;
        foreach (Step step in Wide(on, 52, made => ship = made))
            yield return step;
        yield return on.Until("the panel says it is a tight fit", () => ship.Panel.Says("a tight fit"), 10, () => ship.Panel.Text);
        int blocks = ship.Blocks;
        foreach (Step step in ship.Open(100))
            yield return step;
        double wide = 2 * ship.Hole!.Mouths[0].Cycle.Radius;
        on.Check(Math.Abs(wide - 100) < 2, "it opens the largest wormhole of this drive", $"{wide:0} m");
        foreach (Step step in ship.FlyThrough())
            yield return step;
        yield return on.Wait(15);
        on.Check(ship.Blocks == blocks, "the ship comes out whole", $"{ship.Blocks} of {blocks} blocks");
    }

    private static IEnumerable<Step> TooWide(Bench on)
    {
        Craft ship = null!;
        foreach (Step step in Wide(on, 80, made => ship = made))
            yield return step;
        yield return on.Until("the panel says it is too wide, and the widest it takes", () => ship.Panel.Says("TOO WIDE") && ship.Panel.Says("ships up to"), 10, () => ship.Panel.Text);
        Goods.Charge(ship.Panel);
        ship.Panel.Drive.Order = DriveOrder.Open;
        double asked = on.Now;
        bool opened = false;
        yield return on.Hope("nothing opens", () => (opened |= ship.Hole != null) || on.Now - asked > 8, 10, () => ship.Panel.View.Status.ReplaceLineEndings(" / "));
        on.Check(!opened, "no wormhole appeared in eight seconds");
    }
}
