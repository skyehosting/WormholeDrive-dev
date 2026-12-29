using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Doors;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;

namespace WormholeDrive.SelfTest;

/// <summary>
/// Whether a ship's containers can still be used through their ports after a part of the ship was made anew in flight: the game puts such a
/// part beside its place in a player's own game (SectionPlaces). Without the repair these tests fail, by what <see cref="PortWatch"/> sees.
/// </summary>
internal static class PortTests
{
    private const double Fast = 60; // m/s
    private const string Box = "CargoContainer150";

    public static IEnumerable<TestCase> All =>
    [
        new([], "Ports: a container is hit in flight", Hit),
        new([], "Ports: a container is built on in flight", Built),
        new([], "Ports: a container is built on inside the tunnel, on the way back", BuiltInside),
        new([], "Ports: a ship that is weighed anew in every step goes through a wormhole and back", Weighed),
        new([], "Ports: a door opens in flight", Door),
        new([], "Ports: docked ships are built on in the tunnel, and again outside", Docked),
        new([], "Ports: what stands on a rotor is built on in flight", on => Topped(on, Jointed.Rotor)),
        new([], "Ports: what stands on a piston is built on in flight", on => Topped(on, Jointed.Piston)),
    ];

    /// <summary>A ship turned askew, longer than one part of what it is solid in.</summary>
    private static IEnumerable<Step> Ship(Bench on, Action<Craft> done)
    {
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDrivePerformance", on.Place, made => ship = made))
            yield return step;
        on.Stage("make it longer, and turn it askew");
        Placed last = ship.Battery;
        foreach (Vector3I way in new[] { new Vector3I(0, 1, 0), new Vector3I(0, 0, 1), new Vector3I(0, 0, 1), new Vector3I(0, 0, 1), new Vector3I(0, 0, 1) })
        {
            last = on.Yard.Beside(last, "ArmorHeavyCube", way);
            yield return on.Stands(last);
        }
        yield return on.Wait(1);
        ship.Grid.Data.Teleport(new WorldTransform(ship.Where, Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(0.3f, 0.8f, -0.5f)), 2.1f))));
        yield return on.Wait(3);
        done(ship);
    }

    /// <summary>Puts blocks in a row until one is the first in its 16 m cube of the ship: what it is solid in there is that block alone.</summary>
    private static IEnumerable<Step> Alone(Bench on, Placed from, string block, Vector3I way, Action<Placed> done)
    {
        for (int i = 0; i < 14; i++)
        {
            int parts = PartsOf(from.Grid);
            from = on.Yard.Beside(from, block, way);
            yield return on.Stands(from);
            yield return on.Wait(0.2);
            if (PartsOf(from.Grid) == parts)
                continue;
            done(from);
            yield break;
        }
        on.Must(false, $"a {block} stands alone in its part of the ship");
    }

    private static int PartsOf(Entity ship) => SolidParts.Of(ship)?.Parts ?? 0;

    /// <summary>Breaks a piece off a block: all of what it is solid in is taken out and put back. The block stays.</summary>
    private static void Break(Bench on, Placed box)
    {
        int blocks = Yard.Blocks(box.Grid);
        var corners = from x in new[] { 0.6f, -0.6f, 0 } from y in new[] { -0.6f, 0.6f } from z in new[] { 0.6f, -0.6f, 0 } select new Vector3(x, y, z);
        on.Check(corners.Any(c => box.Get<BreakableBlockComponent>().TryFractureArea(c, 0.4f)), $"a piece of the {box.Kind.Name} breaks");
        on.Check(Yard.Blocks(box.Grid) == blocks, "the block still stands");
    }

    private static IEnumerable<Step> Stop(Bench on, Craft ship, PortWatch watch)
    {
        yield return on.Wait(3);
        on.Stage("it stops");
        ship.Push(0);
        yield return on.Wait(3);
        watch.Judge();
    }

    private static IEnumerable<Step> Hit(Bench on)
    {
        Craft ship = null!;
        Placed box = null!;
        foreach (Step step in Ship(on, made => ship = made))
            yield return step;
        foreach (Step step in Alone(on, ship.Drive, Box, new Vector3I(0, -1, 0), made => box = made))
            yield return step;
        PortWatch watch = PortWatch.Over(on, ship.Grid);
        ship.Push(Fast);
        yield return on.Wait(2);
        on.Stage($"at {Fast} m/s a piece of the container breaks");
        Break(on, box);
        foreach (Step step in Stop(on, ship, watch))
            yield return step;
    }

    private static IEnumerable<Step> Built(Bench on)
    {
        Craft ship = null!;
        foreach (Step step in Ship(on, made => ship = made))
            yield return step;
        PortWatch watch = PortWatch.Over(on, ship.Grid);
        ship.Push(Fast);
        yield return on.Wait(2);
        on.Stage($"at {Fast} m/s a container is built below the drive");
        foreach (Step step in Alone(on, ship.Drive, Box, new Vector3I(0, -1, 0), _ => { }))
            yield return step;
        foreach (Step step in Stop(on, ship, watch))
            yield return step;
    }

    private static IEnumerable<Step> BuiltInside(Bench on)
    {
        Craft ship = null!;
        foreach (Step step in Ship(on, made => ship = made))
            yield return step;
        PortWatch watch = PortWatch.Over(on, ship.Grid);
        foreach (Step step in ship.Open(400))
            yield return step;
        foreach (Step step in ship.FlyThrough())
            yield return step;
        yield return on.Wait(3);
        foreach (Step step in ship.OpenBack())
            yield return step;
        double inside = 0;
        Placed? box = null;
        foreach (Step step in ship.FlyThrough(watch: () =>
        {
            if (ship.Trip == null || (inside += 1 / 60.0) < 3 || box != null)
                return;
            on.Stage("inside, a container is built below the drive");
            box = on.Yard.Beside(ship.Drive, Box, new Vector3I(0, -1, 0));
        }))
            yield return step;
        on.Check(box?.Stands == true, "the container was built on inside");
        foreach (Step step in Stop(on, ship, watch))
            yield return step;
    }

    /// <summary>
    /// The game weighs a ship anew each time it has become a hundredth lighter or heavier. When that falls into the step in which it jumps
    /// the 10,000 km to its lane, or back, all its parts end up beside it (PartsAfterJump). By chance that is rare, so here it is so in every step.
    /// </summary>
    private static IEnumerable<Step> Weighed(Bench on)
    {
        Craft ship = null!;
        foreach (Step step in Ship(on, made => ship = made))
            yield return step;
        PortWatch watch = PortWatch.Over(on, ship.Grid);
        (double held, int often, float weighed) = (0, 0, 0);
        void Load()
        {
            if (held > 0)
                held -= Goods.PutIce(ship.Box, held);
            else
                held = Goods.TakeIce(ship.Box, 1000);
            float now = ship.Grid.Data.Get<RigidBodyMassProperties>().InvMass;
            (often, weighed) = (now == weighed ? often : often + 1, now);
        }
        foreach (Step step in ship.Open(400))
            yield return step;
        foreach (Step step in ship.FlyThrough(watch: Load))
            yield return step;
        yield return on.Wait(3);
        foreach (Step step in ship.OpenBack())
            yield return step;
        foreach (Step step in ship.FlyThrough(watch: Load))
            yield return step;
        on.Check(often > 500, "it was weighed anew all the way", $"{often} times");
        foreach (Step step in Stop(on, ship, watch))
            yield return step;
    }

    private static IEnumerable<Step> Door(Bench on)
    {
        Craft ship = null!;
        Placed door = null!;
        foreach (Step step in Ship(on, made => ship = made))
            yield return step;
        foreach (Step step in Alone(on, ship.Drive, "SlidingDoorNarrow250", new Vector3I(0, -1, 0), made => door = made))
            yield return step;
        PortWatch watch = PortWatch.Over(on, ship.Grid);
        ship.Push(Fast);
        yield return on.Wait(2);
        foreach (bool open in new[] { true, false })
        {
            on.Stage($"at {Fast} m/s the door {(open ? "opens" : "shuts")}");
            door.Get<DoorServerComponent>().ToggleOpenState(open);
            yield return on.Wait(4);
        }
        foreach (Step step in Stop(on, ship, watch))
            yield return step;
    }

    private static IEnumerable<Step> Docked(Bench on)
    {
        Coupled pair = null!;
        foreach (Step step in Coupled.Build(on, on.Place, heavy: false, made => pair = made))
            yield return step;
        PortWatch watch = PortWatch.Over(on, pair.Ship.Grid, pair.Other);
        foreach (Step step in pair.Ship.Open(400))
            yield return step;
        foreach (Step step in pair.Ship.FlyIn())
            yield return step;
        on.Stage("inside, containers are built on the ship");
        foreach (Step step in Alone(on, pair.Ship.Drive, Box, new Vector3I(0, -1, 0), _ => { }))
            yield return step;
        on.Check(pair.Ship.Trip != null, "they are still on their way then");
        yield return on.Until("they come out", () => pair.Ship.Trip == null, 120);
        pair.Ship.Follow();
        yield return on.Wait(1);
        on.Stage("outside, containers are built on the docked craft");
        foreach (Step step in Alone(on, pair.Battery, Box, Off(pair), _ => { }))
            yield return step;
        foreach (Step step in Stop(on, pair.Ship, watch))
            yield return step;
        on.Check(Joints.Docked(pair.Ours), "they are docked still");
    }

    /// <summary>The way of the docked craft's own that leads straight off the ship.</summary>
    private static Vector3I Off(Coupled pair)
    {
        Vector3D off = pair.Theirs.Block.Data.GetWorldTransform().Position - pair.Ours.Block.Data.GetWorldTransform().Position;
        Quaternion turned = pair.Other.Data.GetWorldTransform().Orientation;
        return new[] { new Vector3I(1, 0, 0), new Vector3I(-1, 0, 0), new Vector3I(0, 1, 0), new Vector3I(0, -1, 0), new Vector3I(0, 0, 1), new Vector3I(0, 0, -1) }
            .MaxBy(way => Vector3D.Dot(Vector3.Transform((Vector3)way, turned), off));
    }

    /// <summary>A ship of its own to the game, on the end of a rotor or piston.</summary>
    private static IEnumerable<Step> Topped(Bench on, Jointed joint)
    {
        Craft ship = null!;
        Placed top = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => ship = made))
            yield return step;
        on.Stage($"a {joint.Block} with its top, and a container on that");
        foreach (Step step in joint.On(on, ship.Box, made => top = made))
            yield return step;
        Placed first = on.Yard.Attach(top, Box);
        yield return on.Stands(first);
        yield return on.Wait(1);
        PortWatch watch = PortWatch.Over(on, ship.Grid, top.Grid);
        ship.Push(Fast);
        top.Grid.Data.TryWrite(new RigidBodyData((Vector3)(ship.Forward * Fast), Vector3.Zero));
        yield return on.Wait(2);
        on.Stage($"at {Fast} m/s more containers are built on that");
        foreach (Step step in Alone(on, first, Box, Coupled.Away(top, first), _ => { }))
            yield return step;
        foreach (Step step in Stop(on, ship, watch))
            yield return step;
    }
}
