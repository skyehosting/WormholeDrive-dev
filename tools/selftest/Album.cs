using WormholeDrive.Game;

namespace WormholeDrive.SelfTest;

/// <summary>Where the two sides of the game meet: the test leaves the picture it wants here, and the player's screen takes it from here.</summary>
internal static class Album
{
    private static long _seenAt;

    /// <summary>The picture that is wanted now.</summary>
    public static volatile Shot? Wanted;
    /// <summary>The ships that are to be watched now, picture by picture.</summary>
    public static volatile Watch? Watching;

    /// <summary>Whether a player looks on. Without one (a server, or the windowless test world) there are no pictures.</summary>
    public static bool Watched => _seenAt != 0 && System.Diagnostics.Stopwatch.GetElapsedTime(Interlocked.Read(ref _seenAt)).TotalSeconds < 10;

    public static void Look() => Interlocked.Exchange(ref _seenAt, System.Diagnostics.Stopwatch.GetTimestamp());

    /// <summary>The folder with the pictures of this run.</summary>
    public static string Folder { get; } = Path.Combine(PluginPaths.Data, "selftest");
}
