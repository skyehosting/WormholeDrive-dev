using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Game.Multiplayer;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Memory;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Constraints.Data;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>A ship and all that is docked or hinged to it, as this player's game has them.</summary>
/// <param name="heard">What the server last said about one of them.</param>
internal sealed class DockedParty(Session session, Entity ship, SharedMotion? shared, Func<Entity, EntityMotionState?> heard)
{
    private const int Alone = 3;             // steps they are bodies of their own, so that each is put where it belongs before they are joined
    private const int Tries = 5;             // in a row; after that something else is wrong, and it is left as it is
    private const double TryAgain = 10;      // s after which they may be tried once more
    private const double Quiet = 5;          // s between two lines in the log about the same
    private const double Leap = 100;         // metres in one step: moved through a wormhole, not flown
    private const int Fine = 60;             // frames all sit right, after which what had to be tried before is forgotten

    private readonly Dictionary<Entity, DockSeat> _seats = [];
    private int _alone, _tries, _held, _fine;
    private bool _apart;
    private Vector3D _was;
    private double _triedAt = double.NegativeInfinity, _toldAt = double.NegativeInfinity;
    private double? _off;

    public Entity Ship => ship;
    /// <summary>They are bodies of their own just now: until they are joined again it must not be forgotten.</summary>
    public bool Apart => _apart;

    /// <summary>Who belongs to it now. Whoever did before keeps the place known.</summary>
    public void Take(IReadOnlyCollection<Entity> docked)
    {
        foreach (Entity gone in _seats.Keys.Where(e => !docked.Contains(e)).ToList())
            _seats.Remove(gone);
        foreach (Entity one in docked)
            _seats.TryAdd(one, new DockSeat());
    }

    /// <summary>After the world's step: does this game have them where the server has them?</summary>
    public void Look(double now)
    {
        if (_apart || _off != null || ship.Gone())
            return;
        double worst = 0;
        foreach ((Entity one, DockSeat seat) in _seats)
            if (!one.Gone() && Seat(one.Data.GetWorldTransform(), ship.Data.GetWorldTransform()) is var sits
                && seat.Look(sits.Position, sits.Orientation) is { } off && Shares(one))
                worst = Math.Max(worst, off);
        if (worst == 0)
        {
            if (++_fine >= Fine)
                _tries = 0;
            return;
        }
        _fine = 0;
        if (now - _triedAt > TryAgain)
            _tries = 0;
        if (shared != null && _tries < Tries)
            _off = worst;
        else if (now - _toldAt > Quiet)
        {
            _toldAt = now;
            Log.Write($"Docked ships: {worst:0.00} m off in this player's game, and they can't be put right.");
        }
    }

    /// <summary>
    /// Before the world's step, once each has been put where the server has it: all of them go together. One that heard of a move before
    /// the others would drag them to and fro over thousands of kilometres, and they would be left metres off for good.
    /// </summary>
    public void Hold(double now)
    {
        if (ship.Gone() || !ship.InWorld(session) || !ship.Data.TryGet(out WorldTransform at))
        {
            Leave();
            return;
        }
        EntityMotionState? told = heard(ship);
        int strayed = 0;
        double furthest = 0;
        foreach ((Entity one, DockSeat seat) in _seats)
        {
            if (one.Gone() || !one.InWorld(session) || !one.Data.TryGet(out WorldTransform its))
                continue;
            if (told is { } lead && heard(one) is { } state && (state.ServerTime == lead.ServerTime || (state.Flags & lead.Flags & MotionStateFlags.Resting) != 0)
                && Seat(state.Transform, lead.Transform) is var sits && sits.Position.Length() < DockShift.Gone * 20)
                seat.Learn(sits.Position, sits.Orientation);
            RelativeTransform goes = Seat(its, at);
            if (!seat.Known || !(_apart || seat.Strays(goes.Position, goes.Orientation)))
                continue;
            if (!_apart)
                (strayed, furthest) = (strayed + 1, Math.Max(furthest, (goes.Position - seat.At).Length()));
            one.Data.Set(new RelativeTransform(seat.At, seat.Turned) * at);
        }
        if (strayed > 0 && _held++ == 0 && now - _toldAt > Quiet)
        {
            _toldAt = now;
            Log.Write($"Docked ships: {strayed} of {_seats.Count} heard of a move at another moment than their ship ({furthest:N0} m off); they go with it.");
        }
        if (strayed == 0)
            _held = 0;
        // (Never in the step in which they are moved a long way: until it is over the world still has them as one body, or in two places.)
        bool leaps = furthest > Leap || (at.Position - _was).Length() > Leap;
        _was = at.Position;
        if (_apart)
            _alone++;
        if (leaps)
            return;
        if (_apart && _alone >= Alone)
            Join();
        else if (!_apart && _off is { } off)
            Part(off, now);
    }

    private void Part(double off, double now)
    {
        (_off, _apart, _alone, _triedAt) = (null, true, 0, now);
        _tries++;
        Log.Write($"Docked ships: {off:0.00} m off in this player's game; they are joined anew.");
        foreach (Entity one in All())
            shared!.Part(one.DEntity);
    }

    private void Join()
    {
        _apart = false;
        foreach (Entity one in All())
            shared!.Join(one.DEntity);
    }

    /// <summary>However this ends, they are never left apart.</summary>
    public void Leave()
    {
        if (_apart)
            Join();
    }

    private IEnumerable<Entity> All() => _seats.Keys.Prepend(ship).Where(e => !e.Gone() && e.InWorld(session) && session.Get<IPhysics>().HasBody(e.DEntity)).ToList();

    /// <summary>One that isn't one body with others (a hinge at work) is put where it belongs every time anyway.</summary>
    private bool Shares(Entity one)
    {
        using Buffer<DEntity> others = default;
        return session.Get<IPhysics>().GetDirectlyConnectedBodies<ISharedMotionConstraint>(one.DEntity, others) && others.Count > 0;
    }

    private static RelativeTransform Seat(WorldTransform one, WorldTransform ship) => (RelativeTransform)WorldTransform.GetRelativeTransform(one, ship);
}
