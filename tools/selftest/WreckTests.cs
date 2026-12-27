using System.Collections;
using System.Reflection;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.GameSystems.ManagedWorldAreas;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using WormholeDrive.Game;

namespace WormholeDrive.SelfTest;

/// <summary>A wreck that belongs to a place of the world, which the game puts away while nobody is near: locked to a ship it has to come along for good.</summary>
internal static class WreckTests
{
    public static IEnumerable<TestCase> All => [new([159], "A wreck of the world's own comes along on the landing gear", OnTheGear)];

    private static IEnumerable<Step> OnTheGear(Bench on)
    {
        ManagedWorldAreaSessionComponent areas = on.World.TryGet<ManagedWorldAreaSessionComponent>() ?? throw new StopTest("this world has no places of its own");
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => ship = made))
            yield return step;
        Placed gear = on.Yard.Attach(ship.Box, "LandingGear100");
        yield return on.Stands(gear);
        var lock_ = gear.Get<MagneticBlockComponent>();

        on.Stage("a wreck 300 m away, which the game takes for one of the world's own");
        Vector3D there = on.Place + new Vector3D(300, 0, 0);
        Placed wreck = on.Yard.Found("wreck", "CargoContainer250", there, still: false);
        yield return on.Stands(wreck);
        for (int i = 0; i < 3; i++)
        {
            wreck = on.Yard.Attach(wreck, "ArmorHeavyCube");
            yield return on.Stands(wreck);
        }
        on.Engineer.Go(there + new Vector3D(0, 40, 0), there);
        yield return on.Wait(2);
        using var place = new WorldPlace(areas, new BoundingBoxD(there - new Vector3D(30), there + new Vector3D(30)));
        yield return on.Wait(1);
        yield return on.Until("the game takes the wreck into one of the world's places", place.TakesIn, 15);
        place.Load(); // (it may have put it away in the same moment: it is brought back as if somebody came near)
        Entity? own = null;
        yield return on.Until("the wreck is there as one of the world's own", () => (own = Wreck(on, there)) != null, 15);
        on.Yard.Adopt(own!);
        int blocks = Yard.Blocks(own!);
        place.Widen(new BoundingBoxD(on.Place - new Vector3D(500), on.Place + new Vector3D(500)));
        yield return on.Wait(1);

        on.Stage("set the landing gear on it and lock");
        WorldTransform foot = gear.InGrid * ship.Grid.Data.GetWorldTransform();
        Vector3D down = -(Vector3D)foot.Orientation.GetUp();
        double step1 = 0;
        yield return on.Until("the landing gear touches the wreck and locks", () =>
        {
            if (lock_.IsLocked)
                return true;
            // (Nearer and nearer to it from below, until the gear says that it could lock on.)
            if (lock_.ReadyToLockEntity == null)
            {
                WorldTransform at = own!.Data.GetWorldTransform();
                Vector3D feet = (gear.InGrid * ship.Grid.Data.GetWorldTransform()).Position;
                BoundingBoxD box = BoundingBoxData.GetWorldAABB(own);
                double reach = Math.Abs(Vector3D.Dot(box.Max - box.Min, down)) / 2;
                step1 += 0.02;
                own.Data.Teleport(new WorldTransform(at.Position + (feet + down * (reach + 3 - step1)) - (box.Min + box.Max) / 2, at.Orientation));
            }
            own!.Data.TryWrite(default(RigidBodyData));
            ship.Grid.Data.TryWrite(default(RigidBodyData));
            if (lock_.ReadyToLockEntity != null)
                lock_.RequestLock();
            return false;
        }, 20, () => $"{3 - step1:0.0} m from it, {(lock_.ReadyToLockEntity == null ? "nothing in reach" : "in reach")}");
        on.Must(lock_.LockedEntity == own, "it holds on to the wreck");
        on.Check(own!.Data.Has<ManagedByWorldAreaTag>(), "which still is one of the world's own");
        yield return on.Wait(2);
        var sat = Joints.Against(ship.Grid, own);
        on.Engineer.Go(ship.Where + new Vector3D(20, 30, 20), ship.Where);
        foreach (Step step in ship.Open(500).Concat(ship.FlyThrough()))
            yield return step;
        foreach (double later in new[] { 1.0, 60 })
        {
            yield return on.Wait(later);
            ship.Follow();
            on.Must(!own.Gone(), $"the wreck is there {later:0} s after the exit");
            (double metres, double degrees) = Joints.Changed(sat, Joints.Against(ship.Grid, own));
            on.Check(lock_.IsLocked && metres < 0.05 && degrees < 0.5, "still locked, where it sat", $"{100 * metres:0.0} cm, {degrees:0.00} degrees");
            on.Check(Yard.Blocks(own) == blocks, "with all its blocks", $"{Yard.Blocks(own)} of {blocks}");
        }
        on.Check(!own.Data.Has<ManagedByWorldAreaTag>(), "the game no longer puts it away with the place it came from");
    }

    private static Entity? Wreck(Bench on, Vector3D there) => on.World.GetEntitiesOfType<CubeGridComponent>()
        .FirstOrDefault(g => !g.Gone() && g.Data.Has<ManagedByWorldAreaTag>() && (g.Data.GetWorldTransform().Position - there).Length() < 60);

    /// <summary>One of the world's places, made for a test, and taken off the map again at its end.</summary>
    private sealed class WorldPlace : IDisposable
    {
        private readonly ManagedWorldAreaSessionComponent _areas;
        private readonly int _number;

        public WorldPlace(ManagedWorldAreaSessionComponent areas, BoundingBoxD box)
        {
            _areas = areas;
            areas.AddArea(box);
            FieldInfo all = typeof(ManagedWorldAreaSessionComponent).GetField("_areas", BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new StopTest("the game keeps the world's places elsewhere now");
            _number = ((IEnumerable)all.GetValue(areas)!).Cast<object>().Where(a => Of<BoundingBoxD>(a, "Bounds") is var its && its.Min == box.Min && its.Max == box.Max).Select(a => Of<int>(a, "PruningIndex")).First();
        }

        private static T Of<T>(object area, string what) => (T)(area.GetType().GetProperty(what)?.GetValue(area) ?? throw new StopTest($"a place of the world has no {what} any more"));

        public bool TakesIn() => _areas.CollectManagedEntities(_number);

        /// <summary>What leaves the box is the game's to let go of: so the box is made wide enough for the landing gear to fetch it.</summary>
        public void Widen(BoundingBoxD box) => _areas.UpdateAreaBounds(_number, box);

        public void Load() => _areas.Load(_number);

        public void Dispose() => _areas.RemoveArea(_number);
    }
}
