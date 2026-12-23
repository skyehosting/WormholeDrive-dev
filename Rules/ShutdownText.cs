namespace WormholeDrive.Rules;

/// <summary>Who was in a tunnel as it was shut.</summary>
/// <param name="Ships">Dropped out on the way.</param>
/// <param name="Alone">People without a ship who did.</param>
/// <param name="Arriving">So near the end that they come out there.</param>
public readonly record struct ShutCount(int Ships, int Alone, int Arriving = 0)
{
    public bool Nobody => Ships + Alone + Arriving == 0;
}

/// <summary>What everybody reads when a tunnel is shut.</summary>
public static class ShutdownText
{
    public const string Nothing = "There is no tunnel to shut down.";
    public const string NotAllowed = "This server doesn't let a tunnel be shut down.";
    public const string NotThrough = "The tunnel was shut down. Your ship was not through yet and stays here.";
    public const string NotThroughCollapsed = "The wormhole collapsed. Your ship was not through yet and stays here.";
    public const string ClosedOnly = "Closed. Those inside arrive. Only the owner or their faction can drop them out.";

    /// <summary>"3 ships and 1 person".</summary>
    public static string Who(int ships, int alone) => (ships, alone) switch
    {
        (_, 0) => Ships(ships),
        (0, _) => People(alone),
        _ => $"{Ships(ships)} and {People(alone)}",
    };

    private static string Ships(int n) => n == 1 ? "1 ship" : $"{n} ships";
    private static string People(int n) => n == 1 ? "1 person" : $"{n} people";

    /// <summary>What became of those inside, in one sentence.</summary>
    public static string Fate(ShutCount who) =>
        who.Ships + who.Alone > 0 ? $"{Who(who.Ships, who.Alone)} dropped out on the way."
        : who.Arriving > 0 ? "Those inside were all but there, and arrive."
        : "Nobody was inside.";

    /// <summary>For the drive's crew.</summary>
    public static string Crew(Press press, ShutCount who) => $"{(press == Press.Switch ? "The drive was switched off." : "Tunnel shut down.")} {Fate(who)}";

    /// <summary>For the drive's crew, where whoever pressed may only close it.</summary>
    public static string CrewClosed(Press press) => press == Press.Switch ? "The drive was switched off. Its wormhole closes, and those inside arrive." : ClosedOnly;

    /// <summary>For the drive's crew, where nothing was open yet: its way was still being plotted, or it waited to build itself again.</summary>
    public static string CrewCalledOff(Press press) => $"{(press == Press.Switch ? "The drive was switched off." : "Called off.")} Its wormhole doesn't open any more.";

    /// <summary>For the station at a gate's other end.</summary>
    public static string OtherEnd(string station, bool dropped, ShutCount who) => dropped ? $"{station} has shut the gate down. {Fate(who)}" : $"{station} has closed the gate. Those inside arrive.";

    /// <summary>One line of the panel: who is in the tunnel.</summary>
    public static string Inside(bool open, int ships, int alone) =>
        ships + alone == 0 ? open ? "Wormhole open." : "" : open ? $"Wormhole open. {Who(ships, alone)} inside." : $"Its wormhole has closed. {Who(ships, alone)} still on the way.";
}
