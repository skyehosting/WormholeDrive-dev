using Keen.Game2.Simulation.GameSystems.BlockPlacement;
using Keen.Game2.Simulation.GameSystems.BlockPlacement.Projections;
using Keen.Game2.Simulation.Utils;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.ObjectBuilders;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game;

namespace WormholeDrive.SelfTest;

/// <summary>Blueprints shown as a projection, and built from it as a player's welder does.</summary>
internal static class Projected
{
    /// <summary>Shows the blueprint of a grid as a projection.</summary>
    public static Entity Show(Bench on, Entity grid, Vector3D to)
    {
        return Show(on, (GridSerializationExtensions.SerializeGridToBundle(grid.Get<CubeGridComponent>(), null, on.World) ?? throw new StopTest("the game can't copy this ship")).Item1, to);
    }

    /// <summary>Shows what a blueprint has in it.</summary>
    public static Entity Show(Bench on, EntityBundle bundle, Vector3D to)
    {
        EntityObjectBuilder shown = on.World.Get<GridProjectionsSessionComponent>().PrepareGridProjection(bundle, on.Yard.Owner);
        shown.OB<WorldTransformComponent, WorldTransformComponentObjectBuilder>().Transform = new WorldTransform(to, Quaternion.Identity);
        return on.World.Get<IEntitySpawner>().SpawnEntity(shown);
    }

    /// <summary>Has the game build the first block of a projection, and takes the projection away.</summary>
    public static (BuildResultEnum Result, Entity? Block) Weld(Bench on, Entity projection)
    {
        (BuildResultEnum result, Entity? block) = on.World.Get<GridProjectionsSessionComponent>().TryMaterializeBlock(projection.Get<ProjectionSourceComponent>(), new ProjectionSourceComponent.ChildRef([0, 0]), on.Yard.Owner);
        if (block?.Get<CubeBlockComponent>().Grid.Entity is { } made)
            on.Yard.Adopt(made);
        if (!projection.Gone())
            on.World.MarkEntityForClose(projection);
        return (result, block);
    }
}
