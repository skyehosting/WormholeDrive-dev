using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Model;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game;

namespace WormholeDrive.SelfTest;

/// <summary>A block that stands: what it is, in which cell of its grid, and which way it is turned.</summary>
internal sealed class Placed(BlockKind kind, Entity grid, Vector3I cell, IntegerOrientation turn)
{
    private Entity? _block;

    public BlockKind Kind => kind;
    public Entity Grid => grid;
    /// <summary>The game puts it up a moment after it was asked to: <see cref="Bench.Stands"/> waits for it.</summary>
    public Entity Block => Find() ?? throw new StopTest($"{kind.Name} isn't there: {Missing()}");
    public bool Stands => Find() != null;
    public Vector3I Cell => cell;
    public IntegerOrientation Turn => turn;
    public RelativeTransform InGrid => new(BlockKind.Cell * (Vector3)cell, turn.GetQuaternion());

    public T Get<T>() where T : class => Block.Components.OfType<T>().FirstOrDefault() ?? throw new StopTest($"{kind.Name} has no {typeof(T).Name}");

    /// <summary>A block that stands already, on a ship the test hasn't built.</summary>
    public static Placed Of(Entity block)
    {
        CubeBlockComponent cube = block.Get<CubeBlockComponent>();
        BlockKind kind = BlockBook.All.Values.FirstOrDefault(k => k.Cube == cube.Definition) ?? throw new StopTest($"{block.DebugName} isn't in the game's list of blocks");
        return new Placed(kind, cube.Grid.Entity, Vector3I.Zero, IntegerOrientation.Identity) { _block = block };
    }

    /// <summary>One of its ports, seen from the grid.</summary>
    public RelativeTransform PortAt(ModelDummy port) => InGrid * port.Transform.Transform;

    /// <summary>The first and the last cell it takes up in its grid.</summary>
    public (Vector3I Min, Vector3I Max) Box => Turned(kind.Box, turn) is var (min, max) ? (cell + min, cell + max) : default;

    public static (Vector3I Min, Vector3I Max) Turned((Vector3I Min, Vector3I Max) box, IntegerOrientation turn)
    {
        Quaternion by = turn.GetQuaternion();
        Vector3 a = Vector3.Transform((Vector3)box.Min, by), b = Vector3.Transform((Vector3)box.Max, by);
        return (Whole(Vector3.Min(a, b)), Whole(Vector3.Max(a, b)));
    }

    private static Vector3I Whole(Vector3 v) => new((int)MathF.Round(v.X), (int)MathF.Round(v.Y), (int)MathF.Round(v.Z));

    /// <summary>What is where it should be.</summary>
    private string Missing()
    {
        if (grid.Gone())
            return "its grid is gone";
        var left = new List<string>();
        foreach (CubeBlockComponent? block in grid.Get<CubeGridComponent>().CubeBlockStorage.GetAllCubeBlocks())
            if (block != null)
                left.Add(block.Entity.DebugName);
        return $"{grid.DebugName} has {left.Count} other blocks ({string.Join(", ", left.Take(12))})";
    }

    private Entity? Find()
    {
        if (_block.Gone())
            _block = null;
        if (_block != null || grid.Gone())
            return _block;
        foreach (BoundingBoxI box in new CubeBlockDefinition.OccupiedGridCellsEnumerator(kind.Cube, InGrid))
            return _block = grid.Get<CubeGridComponent>().GetBlock(box.Min);
        return null;
    }
}
