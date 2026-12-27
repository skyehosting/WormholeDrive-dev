using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.SelfTest;

/// <summary>A grid as the server has it, for the player's screen to be held against.</summary>
internal readonly record struct Built(string Name, Vector3D At, int Blocks);

/// <summary>
/// A picture a test wants: from where, of what. The test asks for it on the world's side of the game; the player's side sets the camera,
/// waits until all that was built is there as well, takes it, and says here what came of it.
/// </summary>
/// <param name="aboard">The places are meant from the ship the player sits in, and go along with it. Without <paramref name="from"/>: their own view from the seat.</param>
internal sealed class Shot(string name, Vector3D? from, Vector3D at, IReadOnlyList<Built> built, bool aboard, double settles)
{
    public string Name => name;
    public Vector3D? From => from;
    public Vector3D At => at;
    public IReadOnlyList<Built> Built => built;
    public bool Aboard => aboard;
    /// <summary>Seconds from when all is there until the picture is taken: textures come in after the shapes.</summary>
    public double Settles => settles;
    /// <summary>With what is drawn over the world: the HUD, and the plugin's own signs.</summary>
    public bool WithScreen { get; init; }

    /// <summary>What the player doesn't see as the server has it. Empty once all is there; null until anyone looked.</summary>
    public volatile string? Lacks;
    /// <summary>What went wrong with the picture itself.</summary>
    public volatile string? Failed;
    /// <summary>Where the picture is, once it is taken.</summary>
    public volatile string? File;
    /// <summary>Frames a second while it was looked at, and the slowest frame in milliseconds.</summary>
    public volatile string Pace = "";

    public bool Over => File != null || Failed != null;
}
