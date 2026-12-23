namespace WormholeDrive.Rules;

/// <summary>
/// Watches whether what is docked to a ship in a tunnel still sits where it sat as they went in, and says when it is to be put back.
/// It must never be the cause of a drift itself. So it always measures against the places noted at the entrance, never against its
/// last look, which would add small errors up; it waits until something is off for several looks in a row; and it looks again after
/// each time: if that didn't bring them closer, it does nothing more for the rest of the trip.
/// </summary>
public sealed class DockGuard
{
    /// <summary>Off by less than this is only how exactly the game reckons.</summary>
    public const double Metres = 0.05, Degrees = 0.5;
    /// <summary>Further off than this it isn't drift: something was torn off or flew away. It isn't hauled back.</summary>
    public const double Lost = 25;
    /// <summary>So many looks in a row (one in each step of the world) before it does anything.</summary>
    public const int Patience = 6;
    /// <summary>Seconds after putting back until it judges what came of it.</summary>
    public const double Settling = 0.5;
    public const int Most = 3;

    private int _off;
    private double _judgeAt = double.NaN, _before;

    public int PutBack { get; private set; }
    /// <summary>It has stopped for this trip: putting back didn't help, or was needed too often.</summary>
    public bool GaveUp { get; private set; }
    /// <summary>The furthest anything was off on this trip, in metres.</summary>
    public double Furthest { get; private set; }

    /// <summary>One look.</summary>
    /// <param name="metres">How far the one that is furthest off is from its place.</param>
    /// <returns>Whether all of them are to be put back now.</returns>
    public bool Look(double now, double metres, double degrees)
    {
        if (!double.IsFinite(metres) || !double.IsFinite(degrees))
            return false;
        Furthest = Math.Max(Furthest, metres);
        if (GaveUp)
            return false;
        double off = Math.Max(metres / Metres, degrees / Degrees); // 1 and more: off
        if (!double.IsNaN(_judgeAt))
        {
            if (now < _judgeAt)
                return false;
            _judgeAt = double.NaN;
            if (off > 1 && off > _before / 2)
                return Stop();
        }
        if (off <= 1 || metres > Lost)
        {
            _off = 0;
            return false;
        }
        if (++_off < Patience)
            return false;
        if (PutBack >= Most)
            return Stop();
        (_off, _before, _judgeAt) = (0, off, now + Settling);
        PutBack++;
        return true;
    }

    /// <summary>They were undocked on the way, or can't be put back: nothing more on this trip.</summary>
    public bool Stop()
    {
        GaveUp = true;
        return false;
    }
}
