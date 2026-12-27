using Keen.Game2.Simulation.GameSystems.Toolbars.Actions;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Toolbar;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Drive;

namespace WormholeDrive.SelfTest;

/// <summary>The drive's own actions, pressed by the game's blocks instead of a player.</summary>
internal static class TimerTests
{
    public static IEnumerable<TestCase> All =>
    [
        new([161], "A timer opens a wormhole", on => Pressed(on, "Timer50", block => block.Get<TimerBlockServerComponent>().Trigger())),
        new([161], "An event controller opens a wormhole", on => Pressed(on, "EventController", block => block.Get<BlockToolbarServerComponent>().ActivateAllActions())),
    ];

    private static IEnumerable<Step> Pressed(Bench on, string block, Action<Placed> trigger)
    {
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => ship = made))
            yield return step;
        on.Stage($"a {block} on the ship, with Open wormhole on its first slot");
        Placed presses = on.Yard.Attach(ship.Battery, block);
        yield return on.Stands(presses);
        yield return on.Wait(1);
        var slots = presses.Get<BlockToolbarServerComponent>();
        System.Reflection.MethodInfo open = BlockToolbarServerComponent.TryGetDetailModelButton(typeof(WormholeDriveDetailModel), nameof(WormholeDriveDetailModel.Open)) ?? throw new StopTest("\"Open wormhole\" isn't an action the game offers");
        on.Check(true, "the game offers \"Open wormhole\" as an action");
        var free = slots.TryGetFreeTile() ?? throw new StopTest("it has no free slot");
        slots.TrySetTile(free, ship.Drive.Block, new DetailModelButtonToolbarAction(open));
        on.Must(slots.TryGetTile(free) is ToolbarActionTile { Action.Valid: true, Reference.Valid: true }, "it sits on the slot", slots.TryGetTile(free)?.ToString());
        ship.Panel.Drive.JumpKm = 200;
        Goods.Charge(ship.Panel);
        yield return on.Wait(1);
        on.Check(ship.Hole == null, "no wormhole is open before");
        on.Stage("press Trigger Now");
        trigger(presses);
        yield return on.Until("a wormhole opens in front of the ship", () => ship.Hole != null, 10, () => ship.Panel.View.Status.ReplaceLineEndings(" / "));
        Vector3D door = ship.Hole!.Mouths[0].Door.Centre - ship.Where;
        on.Check(Vector3D.Dot(Vector3D.Normalize(door), ship.Forward) > 0.98, "straight ahead of it", $"{door.Length():0} m away");
        yield return on.Wait(3);
        on.Check(ship.Hole != null, "and it stays open: the button was pressed once, not twice");
    }
}
