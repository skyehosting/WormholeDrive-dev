namespace WormholeDrive.Rules;

/// <summary>
/// When a drive that cools with ice fills its own storage again out of the containers joined to it. It does so rarely and then to the brim, not a crumb
/// at a time: what it has pulled in is to last for a while, also after its ship has undocked. (A drive that isn't cooling is never asked: it pulls nothing.)
/// </summary>
public static class IceFill
{
    /// <summary>Seconds between two tries: what is joined to the drive is looked up anew for each, and going through a whole ship for that isn't free.</summary>
    public const double Every = 2;

    private const double Low = 0.5;

    /// <param name="holds">What is in the storage.</param>
    /// <param name="most">What fits into it in all.</param>
    /// <param name="next">What is about to be melted out of it.</param>
    /// <param name="since">Seconds since it was last tried.</param>
    public static bool Due(double holds, double most, double next, double since) => since >= Every && holds < most && (holds < Low * most || holds < next);
}
