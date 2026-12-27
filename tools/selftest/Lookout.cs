using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.GameSystems.Queries;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Queries;
using WormholeDrive.Game;

namespace WormholeDrive.SelfTest;

/// <summary>Writes down where the ships a test wants watched are drawn in every picture, and points at spots aboard as somebody would who wants to sit down.</summary>
/// <param name="person">The player's own body.</param>
/// <param name="drawn">Where something is drawn: the plugin has ships fly on that are somewhere else in truth.</param>
/// <param name="clock">In seconds.</param>
internal sealed class Lookout(Session session, Func<Entity?> person, Func<Entity, WorldTransform?> drawn, Func<double> clock)
{
    private const double Near = 1, Arm = 4; // metres
    private static readonly Vector3D[] Sides = [Vector3D.Right, Vector3D.Left, Vector3D.Up, Vector3D.Down, Vector3D.Forward, Vector3D.Backward];

    private Watch? _watch;
    private Entity[] _ships = [];

    /// <summary>Once a picture, when all in it has its place.</summary>
    public void Look(Watch? wanted)
    {
        if (wanted != _watch)
            (_watch, _ships) = (wanted, []);
        if (_watch is not { Failed: null } watch)
            return;
        try
        {
            if (_ships.Length == 0 && !Find(watch))
                return;
            watch.Write(new Glance(clock(), [.. _ships.Select(Place)], person() is { } body ? Place(body) : null));
            if (!watch.Points)
                return;
            watch.Reached = [.. watch.Spots.Select(s => Point(_ships[s.Ship], s.At))];
            watch.Points = false;
        }
        catch (Exception ex)
        {
            watch.Failed = ex.Message;
            Log.Write($"Self-test: the ships can't be watched: {ex}");
        }
    }

    /// <summary>Finds each where the server says it stands; from then on it is the same one, wherever it goes.</summary>
    private bool Find(Watch watch)
    {
        List<Entity> all = [.. session.GetEntitiesOfType<CubeGridComponent>().Where(e => e.InWorld(session))];
        Entity?[] found = [.. watch.Ships.Select(s => all.Where(e => (e.Data.GetWorldTransform().Position - s.At).Length() < Near && Yard.Blocks(e) == s.Blocks)
            .MinBy(e => (e.Data.GetWorldTransform().Position - s.At).Length()))];
        watch.Lacks = string.Join(", ", watch.Ships.Where((_, i) => found[i] == null).Select(s => s.Name));
        if (watch.Lacks.Length > 0)
            return false;
        _ships = found!;
        return true;
    }

    private WorldTransform? Place(Entity one) => one.Gone() || !one.InWorld(session) ? null : drawn(one);

    /// <summary>From each side towards a spot on a ship, where the ship is drawn: how far one gets. It is the ship itself that has to be met, no more and no less far than ever.</summary>
    private double[] Point(Entity ship, Vector3D spot)
    {
        if (Place(ship) is not { } at)
            return [];
        var physics = session.Get<IPhysics>();
        EntityLayerFilter solid = EntityLayerFilter.CreateExcludingLayers(PassLayers.Configuration, StringId.Get("Characters"), StringId.Get("DeadRagdolls"));
        return [.. Sides.Select(side =>
        {
            Vector3D way = Vector3D.Transform(side, at.Orientation), from = at.Position + Vector3D.Transform(spot, at.Orientation) - way * Arm;
            using var hits = Keen.VRage.Library.Memory.Buffer.Inline1<SweepQueryHit>("Wormhole.SelfTest");
            using RayCastArgs ray = new() { Position = from, Direction = (Vector3)(way * Arm), EntityFilter = solid };
            physics.CastRay(hits, in ray, new CollisionPreset(CollisionPresetType.AllHits));
            (double far, bool own) = (double.NaN, true);
            for (int i = 0; i < hits.Count; i++)
                if (!(hits[i].Fraction * Arm >= far))
                    (far, own) = (hits[i].Fraction * Arm, hits[i].Body == ship.DEntity);
            return own ? far : -far;
        })];
    }
}
