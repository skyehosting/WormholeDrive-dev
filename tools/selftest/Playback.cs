using Keen.VRage.Core.Game.Data;
using Keen.VRage.Game.Multiplayer;
using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.SelfTest;

/// <summary>
/// How a player's game shows a ship and what is docked to it, from what the server tells it: line by line what the game's own
/// MotionStateApplicationSystem and MotionInterpolationSessionComponent do. The world without a window has no player's side to ask.
/// </summary>
internal sealed class Playback(Entity ship)
{
    private struct Heard
    {
        public EntityMotionState Previous, Newest, BlendA, BlendB;
        public double BlendStart, BlendFor, Cadence;
    }

    private readonly Dictionary<Entity, Heard> _heard = [];
    private double _clock, _before, _newest, _since, _frame, _rate = 1, _server = 1, _local = 1;
    private bool _primed;

    /// <summary>A picture later.</summary>
    public void Advance(double seconds)
    {
        if (!_primed)
            return;
        _before = _clock;
        _since += seconds;
        double step = _frame = seconds * _rate, aim = _newest + _since * _rate, off = aim - (_clock + step);
        _clock = Math.Abs(off) > 0.5 ? aim : _clock + step + Math.Clamp(off, -step * 0.1, step * 0.1);
    }

    /// <summary>Of all that came in since the last picture the game looks at the newest only.</summary>
    public void Hear(Entity one, in EntityMotionState state)
    {
        double at = Time(state);
        Observe(at);
        Heard h = _heard.GetValueOrDefault(one);
        double span = _before - Delay(h);
        if (at >= Time(h.Newest) && (state.Flags & MotionStateFlags.Teleported) != 0)
            h = new Heard { Newest = state };
        else if (at > Time(h.Newest))
        {
            if (h.Previous.ServerTime != default && (h.Newest.Flags & MotionStateFlags.Resting) == 0 && span > Time(h.Newest))
            {
                double late = Math.Min(5, span - Time(h.Newest));
                if (h.BlendFor != 0 && h.BlendStart + h.BlendFor - span > late)
                    late = h.BlendStart + h.BlendFor - span;
                (h.BlendA, h.BlendB, h.BlendStart, h.BlendFor) = (h.Previous, h.Newest, span, late);
            }
            h.Cadence = Math.Min(Gap(h.Newest, at), Gap(h.Previous, Time(h.Newest)));
            (h.Previous, h.Newest) = (h.Newest, state);
        }
        else if (state.ServerTime == h.Newest.ServerTime)
            h.Newest = state;
        if (h.BlendFor != 0 && _clock - Delay(h) - h.BlendStart is var done && (done < 0 || done >= h.BlendFor))
            h.BlendFor = 0;
        _heard[one] = h;
    }

    /// <summary>Where it is shown now, and how it moves.</summary>
    public EntityMotionState Shown(Entity one)
    {
        Heard h = _heard[ship];
        double cursor = _clock - Delay(h);
        EntityMotionState led = Between(h.Previous, h.Newest, cursor, out double exact);
        if (h.BlendFor != 0)
            (led, exact) = (Lerp(led, Between(h.BlendA, h.BlendB, cursor, out _), 1 - (cursor - h.BlendStart) / h.BlendFor), 0);
        if (one == ship)
            return led;
        Heard its = _heard[one];
        cursor = _clock - Delay(its);
        EntityMotionState sits = Aboard(its.Previous, its.Newest);
        return its.BlendFor == 0 ? sits : Lerp(sits, Aboard(its.BlendA, its.BlendB), 1 - (cursor - its.BlendStart) / its.BlendFor);

        // (What is docked is told by its place on the ship, and put on the ship as that is shown.)
        EntityMotionState Aboard(in EntityMotionState was, in EntityMotionState now)
        {
            EntityMotionState seen = Between(On(was), On(now), cursor, out double its);
            if (its != 0 && its == exact)
                return its == Time(now) ? now : was;
            seen.Transform = led.Transform * seen.Transform;
            return seen;
        }

        static EntityMotionState On(EntityMotionState state)
        {
            state.Transform = state.Relative;
            return state;
        }
    }

    private void Observe(double at)
    {
        if (!_primed)
            (_newest, _clock, _before, _since, _primed) = (at, at, at, 0, true);
        else if (at > _newest)
        {
            double fade = Math.Exp(-_since);
            (_server, _local) = (_server * fade + at - _newest, _local * fade + _since);
            (_rate, _newest, _since) = (Math.Clamp(_server / _local, 0.05, 2), at, 0);
        }
    }

    private double Delay(in Heard h) => h.Cadence > _frame ? h.Cadence - _frame : 0;

    private static double Time(in EntityMotionState state) => state.ServerTime.TotalSeconds;

    private static double Gap(in EntityMotionState from, double to) =>
        from.ServerTime == default || (from.Flags & MotionStateFlags.Resting) != 0 ? 0 : to - Time(from);

    private static EntityMotionState Between(in EntityMotionState was, in EntityMotionState now, double at, out double exact)
    {
        double from = Time(was), to = Time(now);
        exact = to;
        if (was.ServerTime == default || from >= to)
            return now;
        at = Math.Clamp(at, from, (now.Flags & MotionStateFlags.Resting) != 0 ? to : to + Math.Min(5, 2 * (to - from)));
        if (at == to)
            return now;
        exact = at == from ? from : 0;
        return at == from ? was : Lerp(was, now, (at - from) / (to - from));
    }

    private static EntityMotionState Lerp(in EntityMotionState a, in EntityMotionState b, double share)
    {
        EntityMotionState mixed = b;
        mixed.Transform.Position = Vector3D.Lerp(a.Transform.Position, b.Transform.Position, (float)share);
        mixed.Transform.Orientation = Quaternion.Normalize(Quaternion.Slerp(a.Transform.Orientation, b.Transform.Orientation, (float)share));
        mixed.Body.LinearVelocity = Vector3.Lerp(a.Body.LinearVelocity, b.Body.LinearVelocity, (float)share);
        return mixed;
    }
}
