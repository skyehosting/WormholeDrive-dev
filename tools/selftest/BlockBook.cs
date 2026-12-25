using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Conveyors;
using Keen.VRage.DCS.Definitions;
using Keen.VRage.DCS.ObjectBuilders;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Models;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Conveyors;
using Keen.VRage.Core.Game.Definitions;
using Keen.VRage.Core.Model;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.SelfTest;

/// <summary>Every block of the game and of ours, by the name of its prefab, as the game's own data describes it.</summary>
internal static class BlockBook
{
    private static readonly Lazy<Dictionary<string, BlockKind>> Kinds = new(Read);

    public static IReadOnlyDictionary<string, BlockKind> All => Kinds.Value;

    public static BlockKind Get(string name) => All.TryGetValue(name, out BlockKind? kind) ? kind : throw new StopTest($"the game has no block \"{name}\"");

    private static Dictionary<string, BlockKind> Read()
    {
        var kinds = new Dictionary<string, BlockKind>(StringComparer.OrdinalIgnoreCase);
        foreach (PrefabDefinition prefab in Singleton<DefinitionManager>.Instance.GetDefinitionsOfType<PrefabDefinition>())
        {
            if (prefab.Composition is not { } made || made.TryGetDefinition<CubeBlockComponent, CubeBlockDefinition>() is not { } cube || made.DebugName.Contains("Client"))
                continue;
            string name = made.DebugName.Split('\\', '/')[^1].Replace(".def", "").Replace("_ServerComposition", "").Trim();
            kinds.TryAdd(name, new BlockKind(name, prefab, cube, Ports(made)));
        }
        return kinds;
    }

    private static ModelDummy[] Ports(Keen.VRage.DCS.Definitions.EntityCompositeDefinition made)
    {
        if (made.TryGetDefinition<BlockModelComponent, BlockModelComponentDefinition>() is not { } model || !made.Has<ConveyorComponent>())
            return [];
        var pipes = Singleton<DefinitionManager>.Instance.GetConfiguration<ConveyorSystemConfiguration>().PipeableDummies;
        return model.Dummies.Where(d => pipes.Contains(d.Type)).ToArray();
    }
}
