using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.SelfTest;

/// <summary>What happens when a drive is switched off, or its tunnel is shut from the panel.</summary>
internal static class ShutdownTests
{
    public static IEnumerable<TestCase> All =>
    [
        new([103], "Shut down tunnel drops the ship out on the way", on => DroppedOut(on, "Shut down tunnel in the panel", ship => ship.Press(ServerWords.Shutdown))),
        new([103], "The drive's own switch drops the ship out on the way", on => DroppedOut(on, "the drive's switch", ship => Switch(ship, on: false))),
        new([102], "A drive that is switched off doesn't overheat", NoOverheat),
        new([102], "The same drive left on without coolant goes critical", Overheats),
    ];

    private static void Switch(Craft ship, bool on) => ship.Drive.Get<PowerableBlockComponent>().Enabled = on;

    private static IEnumerable<Step> DroppedOut(Bench on, string by, Action<Craft> shut)
    {
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => ship = made))
            yield return step;
        foreach (Step step in ship.Open(1000))
            yield return step;
        Vector3D start = ship.Where;
        int blocks = ship.Blocks;
        foreach (Step step in ship.FlyIn())
            yield return step;
        yield return on.Wait(12);
        on.Must(ship.Trip != null, "it is still on its way after 12 s");
        on.Stage($"press {by}");
        shut(ship);
        double pressed = on.Now;
        yield return on.Until("the ship drops out", () => ship.Trip == null, 20, () => $"{on.Now - pressed:0.0} s after");
        ship.Follow();
        on.Check(on.Now - pressed is > 1 and < 8, "about three seconds later, as set", $"{on.Now - pressed:0.0} s");
        double km = (ship.Where - start).Length() / 1000;
        on.Check(km is > 50 and < 950, "somewhere on the way, neither at the start nor at the end", $"{km:N0} of 1,000 km");
        yield return on.Wait(5);
        on.Check(ship.Blocks == blocks, "the ship is whole", $"{ship.Blocks} of {blocks} blocks");
    }

    /// <summary>A jump with nothing to cool the drive, until its wormhole has closed.</summary>
    private static IEnumerable<Step> HotJump(Bench on, Action<Craft> done)
    {
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => ship = made, ice: 0))
            yield return step;
        foreach (Step step in ship.Open(1000, anyway: true))
            yield return step;
        foreach (Step step in ship.FlyThrough())
            yield return step;
        on.Note($"{ship.Panel.Drive.Heat.Degrees:N0} degrees as it comes out: {ship.Panel.Text}");
        done(ship);
    }

    private static IEnumerable<Step> NoOverheat(Bench on)
    {
        Craft ship = null!;
        foreach (Step step in HotJump(on, made => ship = made))
            yield return step;
        on.Stage("switch the drive off");
        Switch(ship, on: false);
        double hot = ship.Panel.Drive.Heat.Degrees, hottest = hot;
        int blocks = ship.Blocks;
        yield return on.Hope("it cools by itself", () =>
        {
            hottest = Math.Max(hottest, ship.Panel.Drive.Heat.Degrees);
            return ship.Panel.Drive.Heat.Degrees < hot - 50;
        }, 180, () => $"{hot:N0} to {ship.Panel.Drive.Heat.Degrees:N0} degrees");
        on.Check(hottest <= hot + 30, "it doesn't get hotter meanwhile", $"{hottest:N0} at most");
        on.Check(!ship.Panel.Says("NOT COOLED"), "the panel gives no alarm", ship.Panel.Text);
        on.Check(ship.Blocks == blocks, "nothing explodes");
    }

    /// <summary>So that the test above means something: the same jump, and the drive left on.</summary>
    private static IEnumerable<Step> Overheats(Bench on)
    {
        Craft ship = null!;
        foreach (Step step in HotJump(on, made => ship = made))
            yield return step;
        on.Stage("leave the drive on, nobody near");
        on.Engineer.Go(ship.Where + new Vector3D(0, 2000, 0), ship.Where);
        on.Engineer.Safe(false); // (nothing of theirs can be hurt otherwise)
        yield return on.Hope("the panel warns that it isn't cooled", () => !ship.Drive.Stands || ship.Panel.Says("NOT COOLED"), 60, () => !ship.Drive.Stands ? "gone" : ship.Panel.Text);
        yield return on.Hope("it goes critical and blows up", () => ship.Grid.Gone() || !ship.Drive.Stands || ship.Blocks < 4, 240, () => !ship.Drive.Stands ? "the drive is gone" : $"{ship.Panel.Drive.Heat.Degrees:N0} degrees");
    }
}
