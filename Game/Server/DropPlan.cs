using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Game.Server;

/// <summary>A trip that is let out on its way because its tunnel was ended (<see cref="Dropouts"/>).</summary>
/// <param name="Why">One of <see cref="Rules.DropWhy"/>.</param>
/// <param name="Radius">The ball the ship fits in: so much room is kept for it.</param>
/// <param name="Back">How far it can go back along its way, in metres, if it would come out in somebody else.</param>
/// <param name="From">The tunnel's entrance.</param>
/// <param name="To">Its exit; null for the dark passage, whose end nobody is told.</param>
internal sealed record DropPlan(string Why, double Radius, double Back, Vector3D From, Vector3D? To)
{
    /// <summary>It is its turn: room is being looked for.</summary>
    public bool Looking { get; set; }
    /// <summary>How often it had to go somewhere else than where room was found.</summary>
    public int Moved { get; set; }
}
