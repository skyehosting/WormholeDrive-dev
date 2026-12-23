namespace WormholeDrive.Game.Server;

/// <summary>What ended the tunnel under somebody's feet; kept in their trip's note, so it can be told after a restart too.</summary>
internal static class DropWhy
{
    public const string Switch = "switch", Button = "button", Collapse = "collapse";
}

/// <summary>A trip that is let out on its way because its tunnel was ended (<see cref="Dropouts"/>).</summary>
/// <param name="Why">One of <see cref="DropWhy"/>.</param>
/// <param name="Radius">The ball the ship fits in: so much room is kept for it.</param>
/// <param name="Back">How far it can go back along its way, in metres, if it would come out in somebody else.</param>
internal sealed record DropPlan(string Why, double Radius, double Back)
{
    /// <summary>It is its turn: room is being looked for.</summary>
    public bool Looking { get; set; }
    /// <summary>How often it had to go somewhere else than where room was found.</summary>
    public int Moved { get; set; }
}
