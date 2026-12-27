using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.SelfTest;

/// <summary>One picture as the player had it: where each of the ships was drawn (null: it wasn't there), and the player's own body.</summary>
internal readonly record struct Glance(double Time, IReadOnlyList<WorldTransform?> Ships, WorldTransform? Person)
{
    /// <summary>Where something was, as seen from the first of the ships.</summary>
    public (Vector3D At, Quaternion Turned)? Against(WorldTransform? thing)
    {
        if (Ships[0] is not { } first || thing is not { } other)
            return null;
        Quaternion back = Quaternion.Inverse(first.Orientation);
        return (Vector3D.Transform(other.Position - first.Position, back), back * other.Orientation);
    }
}
