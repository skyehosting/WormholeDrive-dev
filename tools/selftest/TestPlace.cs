using Keen.Game2.Simulation.GameSystems.Colonization;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.SelfTest;

/// <summary>Where the tests are held: in empty space high above the plane the planets lie in, well away from each other.</summary>
internal static class TestPlace
{
    private const double Above = 300_000, Apart = 20_000;

    /// <summary>All of the tests take place higher than this.</summary>
    public const double Lowest = Above - 50_000;

    public static Vector3D For(int number) => new(0, Above + number * Apart, 0);

    /// <summary>A place in each of two sectors of the star system that a station link can span. In a world without sectors: two places 400 km apart.</summary>
    public static (Vector3D A, string InA, Vector3D B, string InB) InTwoSectors(Session world, Vector3D near, double mostKm)
    {
        var up = new Vector3D(0, near.Y, 0);
        var sectors = world.GetEntitiesOfType<SectorComponent>().Select(e => e.Get<SectorComponent>()).Where(s => !s.IsHole).ToList();
        var pairs = from a in sectors from b in sectors
            let km = (a.Area.Center - b.Area.Center).Length() / 1000
            where a != b && km > 50 && km < 0.9 * mostKm
            orderby km
            select (a.Area.Center + up, a.Name, b.Area.Center + up, b.Name);
        return pairs.Select(p => (p.Item1, p.Item2, p.Item3, p.Item4)).DefaultIfEmpty((near, "empty space", near + new Vector3D(400_000, 0, 0), "empty space 400 km on")).First();
    }
}
