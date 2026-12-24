namespace WormholeDrive.Rules;

/// <summary>What is seen and heard of a drive with a model of our own.</summary>
/// <param name="Deep">How deep its mirror seems, in radii of the glass: its lights are gone at <see cref="InfinityMirror.Black"/> of that.</param>
/// <param name="OnGlass">The dial with the range it is set to floats in the mirror. If not, the mirror is clear, and the dial is on a panel.</param>
/// <param name="Hum">How loud it hums while it works, and <paramref name="Heard"/> how far away that is heard, in metres.</param>
public sealed record DriveLook(double Deep, bool OnGlass, double Hum, double Heard)
{
    private static readonly DriveLook Performance = new(Deep: 4.55, OnGlass: true, Hum: 0.35, Heard: 30);

    /// <summary>Null for one of the first three, whose models have no such lights.</summary>
    public static DriveLook? Of(DriveSize size) => size switch
    {
        DriveSize.Performance => Performance,
        _ => null,
    };

    /// <summary>How loud it is, by what it does.</summary>
    public double Loud(Lamp lamp) => lamp switch { Lamp.Active => Hum, Lamp.Recharging => 0.45 * Hum, Lamp.Ready => 0.15 * Hum, _ => 0 };
}
