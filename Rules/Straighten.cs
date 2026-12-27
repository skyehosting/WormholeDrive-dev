using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// How a ship that went in at an angle (a knock on the way in) is brought straight in the tunnel: the side of it that points most nearly the
/// way it travels comes to point exactly that way, by the shortest turn there is. Which side that is has nothing to do with how its
/// grid was first laid down: a cockpit may look along any of the grid's sides. It is never rolled: whoever flew in upside down, or on
/// their side, flies on so and comes out so. What is up is each crew's own, and there is no other in a tunnel.
/// </summary>
public static class Straighten
{
    private static readonly Vector3[] Sides = [Vector3.Forward, Vector3.Backward, Vector3.Left, Vector3.Right, Vector3.Up, Vector3.Down];

    /// <summary>How the ship is to be turned.</summary>
    /// <param name="entered">How its grid was turned as it went in.</param>
    /// <param name="way">The tunnel: its forward is the way of travel.</param>
    public static Quaternion Target(Quaternion entered, Quaternion way)
    {
        Vector3 travel = Vector3.Transform(Vector3.Forward, way);
        Vector3 ahead = Sides.Select(s => Vector3.Transform(s, entered)).MaxBy(s => Vector3.Dot(s, travel));
        return Quaternion.Normalize(Between(ahead, travel) * entered);
    }

    /// <summary>The shortest turn from one direction to another, less than a right angle off.</summary>
    private static Quaternion Between(Vector3 from, Vector3 to)
    {
        Vector3 axis = Vector3.Cross(from, to);
        return Quaternion.Normalize(new Quaternion(axis.X, axis.Y, axis.Z, 1 + Vector3.Dot(from, to)));
    }

    /// <summary>The turn from how it went in to how it ends up.</summary>
    public static Quaternion Turn(Quaternion entered, Quaternion target) => Quaternion.Normalize(target * Quaternion.Inverse(entered));
}
