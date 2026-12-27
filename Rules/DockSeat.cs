using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// Where something docked or hinged sits against its ship as the server has it, and whether a player's game has it there too. The place
/// is always the server's newest: nothing is ever added up, so nothing can creep.
/// </summary>
public sealed class DockSeat
{
    /// <summary>Further off than this as both are put in their places, one of them was told of a move before the other.</summary>
    public const double Apart = 0.25, ApartDegrees = 3;
    /// <summary>The same for what moves against its ship, a piston or a rotor at work: a player's game shows that a little late, and that is no fault.</summary>
    public const double ApartAtWork = 25;
    /// <summary>So many frames in a row off by more than <see cref="DockShift"/> allows, before they are joined anew.</summary>
    public const int Patience = 4;
    /// <summary>So many frames after its last movement it counts as at rest.</summary>
    public const int Settles = 30;

    private const double Same = 0.01, SameDegrees = 0.2; // the server's own place moves by more than this: at work, or just undocked

    private Vector3 _rested;
    private Quaternion _restedTurned;
    private int _atWork, _off;

    public bool Known { get; private set; }
    public Vector3 At { get; private set; }
    public Quaternion Turned { get; private set; } = Quaternion.Identity;

    /// <summary>The server says where it sits: once a frame.</summary>
    public void Learn(Vector3 at, Quaternion turned)
    {
        // (Against where it last rested, not where it was a frame ago: so that one that moves slowly is seen to move too.)
        if (!Known || Beyond(Same, SameDegrees, DockShift.Between(_rested, _restedTurned, at, turned)))
            (_rested, _restedTurned, _atWork) = (at, turned, Settles);
        else if (_atWork > 0)
            _atWork--;
        (Known, At, Turned) = (true, at, turned);
    }

    /// <summary>Whether it is about to be put somewhere else than beside its ship.</summary>
    public bool Strays(Vector3 at, Quaternion turned)
    {
        (double metres, double degrees) = DockShift.Between(At, Turned, at, turned);
        return Known && (_atWork > 0 ? !(metres <= ApartAtWork) : Beyond(Apart, ApartDegrees, (metres, degrees)));
    }

    /// <summary>One look a frame at where it is seen.</summary>
    /// <returns>How many metres it is off, if it has been off for so long that it won't come right by itself.</returns>
    public double? Look(Vector3 at, Quaternion turned)
    {
        (double metres, double degrees) = DockShift.Between(At, Turned, at, turned);
        _off = Known && _atWork == 0 && DockShift.Off(metres, degrees) ? _off + 1 : 0;
        if (_off < Patience)
            return null;
        _off = 0;
        return metres;
    }

    /// <summary>(What isn't a number is beyond everything.)</summary>
    private static bool Beyond(double metres, double degrees, (double Metres, double Degrees) off) => !(off.Metres <= metres && off.Degrees <= degrees);
}
