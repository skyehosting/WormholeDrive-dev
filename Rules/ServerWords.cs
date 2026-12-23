namespace WormholeDrive.Rules;

/// <summary>What a server says it knows (<see cref="RulesNews.Knows"/>), so that a player's game shows only what works there.</summary>
public static class ServerWords
{
    /// <summary>Shutting a tunnel from the drive's panel.</summary>
    public const string Shutdown = "shutdown";
    /// <summary>Gates on players' stations in those lists.</summary>
    public const string Gates = "gates";
    /// <summary>The request that says who can find a station's gate (its id: <see cref="GateMark.Found"/>).</summary>
    public const string Findable = "findable";
    /// <summary>Each player's list of places, and flying to them.</summary>
    public const string Places = "places";
}
