using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Core.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.Scenes;
using Keen.VRage.Game.Multiplayer;
using Keen.VRage.Library.Memory;
using Keen.VRage.Physics;
using SE2Core;
using WormholeDrive.Game.Server;

namespace WormholeDrive.Game.Client;

/// <summary>
/// Keeps ships that are docked or hinged to each other together in this player's game as they go through a wormhole. The server moves
/// them all in one step, but a player's game hears of each by itself (<see cref="DockedParty"/>). Only ever here: nothing is sent, and the
/// server's ships are never touched.
/// </summary>
/// <param name="heard">What the server last said about one; as the game has it, unless told otherwise.</param>
internal sealed class DockedTogether(Session session, Func<Entity, EntityMotionState?>? heard = null)
{
    private const double Every = 0.25; // s between looks for who is docked to whom
    private const double After = 90;   // s it goes on for once no wormhole is about

    private readonly object _gate = new(); // the world's step may run beside the frame
    private List<DockedParty> _parties = [];
    private readonly Func<Entity, EntityMotionState?> _heard = heard ?? (one => one.Data.TryGet(out EntityMotionState state) ? state : null);
    private SharedMotion? _shared;
    private double _lookedAt = double.NegativeInfinity, _neededAt = double.NegativeInfinity, _now;
    private bool _bound, _asked, _failed;
    private int _slot = -1;

    /// <summary>Once a frame.</summary>
    /// <param name="followed">What the player's view goes with: all else is put beside it, never the other way round.</param>
    /// <param name="needed">A wormhole is about, or they are in one.</param>
    public void Tick(Entity? followed, bool needed, double now)
    {
        lock (_gate)
        {
            _now = now;
            if (needed)
                _neededAt = now;
            if (_failed || now - _neededAt > After && _parties.Count == 0)
                return;
            try
            {
                if (now - _lookedAt >= Every || now < _lookedAt)
                {
                    _lookedAt = now;
                    Find(followed, now - _neededAt <= After);
                }
                foreach (DockedParty party in _parties)
                    party.Look(now);
                Ask();
            }
            catch (Exception ex)
            {
                Fail(ex);
            }
        }
    }

    /// <summary>In the world's next step, once every place is set and before anything moves.</summary>
    private void Ask()
    {
        if (_asked || _parties.Count == 0)
            return;
        Scene scene = session.Scene;
        if (_slot < 0)
            _slot = scene.GetSequenceIndicesOf(typeof(Simulation)).Begin;
        _asked = true;
        new Scene.DCSToken(scene, _slot).OnCompleted(() =>
        {
            lock (_gate)
            {
                _asked = false;
                if (_failed || session.IsUnloading || !ReferenceEquals(session.Scene, scene))
                    return;
                try
                {
                    foreach (DockedParty party in _parties)
                        party.Hold(_now);
                }
                catch (Exception ex)
                {
                    Fail(ex);
                }
            }
        });
    }

    private void Fail(Exception ex)
    {
        _failed = true;
        Log.Write($"Docked ships can't be watched over in this game: {ex.Message}");
        try
        {
            _parties.ForEach(p => p.Leave());
        }
        catch (Exception more)
        {
            Log.Write($"Docked ships: {more.Message}");
        }
        _parties = [];
    }

    private void Find(Entity? followed, bool on)
    {
        if (!_bound)
            (_bound, _shared) = (true, SharedMotion.Of(session));
        var found = new List<DockedParty>();
        if (on)
        {
            IPhysics physics = session.Get<IPhysics>();
            Dictionary<DEntity, Entity> grids = session.GetEntitiesOfType<CubeGridComponent>().ToList().Where(g => g.InWorld(session) && physics.HasBody(g.DEntity)).ToDictionary(g => g.DEntity);
            var met = new HashSet<DEntity>();
            foreach (Entity grid in grids.Values)
            {
                if (met.Contains(grid.DEntity) || Travellers.IsStatic(grid))
                    continue;
                List<Entity> all = Connected(physics, grid, grids, met);
                if (all.Count < 2 || all.Any(Travellers.IsStatic)) // (what is docked to a station stays with it)
                    continue;
                DockedParty? known = _parties.FirstOrDefault(p => all.Contains(p.Ship) && (followed == null || p.Ship == followed || !all.Contains(followed)));
                Entity ship = known?.Ship ?? (followed != null && all.Contains(followed) ? followed : all.MaxBy(ShipsAbout.Volume)!);
                known ??= new DockedParty(session, ship, _shared, _heard);
                all.Remove(ship);
                known.Take(all);
                found.Add(known);
            }
        }
        found.AddRange(_parties.Where(p => p.Apart && !found.Contains(p)));
        _parties = found;
    }

    private static List<Entity> Connected(IPhysics physics, Entity from, Dictionary<DEntity, Entity> grids, HashSet<DEntity> met)
    {
        var all = new List<Entity> { from };
        met.Add(from.DEntity);
        for (int i = 0; i < all.Count; i++)
        {
            using Buffer<DEntity> others = default;
            physics.GetDirectlyConnectedBodies(all[i].DEntity, others);
            foreach (DEntity other in others)
                if (grids.TryGetValue(other, out Entity? grid) && met.Add(other))
                    all.Add(grid);
        }
        return all;
    }
}
