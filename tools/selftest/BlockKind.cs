using System.Text;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.Core.Game.Definitions;
using Keen.VRage.Core.Model;
using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.SelfTest;

/// <summary>One kind of block: the cells it fills (25 cm each), the sides others can hang on, and its conveyor ports.</summary>
internal sealed class BlockKind(string name, PrefabDefinition prefab, CubeBlockDefinition cube, ModelDummy[] ports)
{
    /// <summary>The side of a cell, in metres.</summary>
    public const float Cell = 0.25f;

    public string Name => name;
    public PrefabDefinition Prefab => prefab;
    public CubeBlockDefinition Cube => cube;
    public IReadOnlyList<ModelDummy> Ports => ports;

    public IEnumerable<ModelDummy> PortsLike(string part) => ports.Where(p => p.Name.Contains(part, StringComparison.OrdinalIgnoreCase));

    /// <summary>First and last cell it fills, from its own origin.</summary>
    public (Vector3I Min, Vector3I Max) Box
    {
        get
        {
            Vector3I min = new(int.MaxValue), max = new(int.MinValue);
            foreach (BoundingBoxI box in cube.OccupiedGridCellsGroups)
                (min, max) = (Vector3I.Min(min, box.Min), Vector3I.Max(max, box.Max));
            return (min, max);
        }
    }

    public string Sheet()
    {
        (Vector3I min, Vector3I max) = Box;
        Vector3I size = max - min + Vector3I.One;
        var text = new StringBuilder($"{name}: {size.X * Cell} x {size.Y * Cell} x {size.Z * Cell} m, cells {min} to {max}");
        text.Append("; holds on: ").AppendJoin(' ', cube.MountPointsGroupsPerDirection.Where(d => d.Value.Any()).Select(d => d.Key));
        foreach (ModelDummy port in ports)
        {
            RelativeTransform at = port.Transform.Transform;
            text.Append($"; port {port.Name} {port.Scale.X:0.##} at {at.Position} to {at.Orientation.GetForward()}");
        }
        return text.ToString();
    }
}
