using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// An opening that somebody goes through, as their glass is told of it. The shader of that glass (WormholeGlass.hlsl) leaves out,
/// pixel by pixel, what of a window or a visor is out of sight there: what the shroud does for the hull, for the see-through things
/// it can't cover. Told by where it stands in the world, which never changes, so that it has to be told again only as somebody
/// begins or ends to go through, not every frame: telling makes the renderer go over all its materials.
/// </summary>
/// <param name="Stands">Where it stands in the world.</param>
/// <param name="Way">From it to where the ship is hidden.</param>
/// <param name="Radius">In metres.</param>
/// <param name="Open">How far from its middle it is seen through, in metres.</param>
/// <param name="Inside">The eyes are of the ship going through: once past the opening they are in its tunnel, and see all of it.</param>
public readonly record struct GlassCut(Vector3D Stands, Vector3D Way, double Radius, double Open, bool Inside)
{
    /// <summary>As many as the glass can be told of at once (WormholeGlass.hlsl has the same number).</summary>
    public const int Most = 4;

    /// <param name="stage">Of the opening (<see cref="MouthCycle.Stage"/>).</param>
    /// <param name="seed">Which way it gives way (<see cref="MouthCycle.Seed"/>).</param>
    /// <remarks>
    /// It is told as wide as it is, all round, or not open at all: while its edge moves it would have to be told anew every frame. As
    /// it begins to give way there may be a last window in there, which goes a moment before the edge has closed over it.
    /// </remarks>
    public static GlassCut Of(Vector3D stands, Vector3D way, double radius, double stage, int seed, bool inside) =>
        new(stands, Vector3D.Normalize(way), radius, stage == 1 || stage > 1 && MouthCycle.Inscribed(stage, seed) >= 1 ? radius : 0, inside);

    /// <summary>Those to tell of, where there are more than can be told: the nearest to the eye. In the order they came in, so that it takes more than a look round to change them.</summary>
    public static GlassCut[] Told(IReadOnlyList<GlassCut> all, Vector3D eye) => all.Count <= Most ? all.ToArray()
        : Enumerable.Range(0, all.Count).OrderBy(i => (all[i].Stands - eye).LengthSquared()).Take(Most).Order().Select(i => all[i]).ToArray();
}
