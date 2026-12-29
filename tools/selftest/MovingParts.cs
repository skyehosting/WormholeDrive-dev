using Keen.Game2.Client.WorldObjects.CubeBlocks.Effects;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Models;
using Keen.VRage.Core.Game.Definitions;
using Keen.VRage.DCS.Definitions;
using Keen.VRage.DCS.ObjectBuilders;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Multiplayer.Data;

namespace WormholeDrive.SelfTest;

/// <summary>
/// The moving parts a player's game gives a block that stands in the world. No save has them: it makes them anew from the content, each time
/// the block comes into its world (the game's ConditionalSubPartsComponent), so this asks the content the way it does.
/// </summary>
internal static class MovingParts
{
    public static string[] Of(Entity block)
    {
        Guid kind = BlockBook.Get(block.DebugName.Replace("_ServerComposition", "")).Prefab.Composition!.Guid;
        DefinitionManager content = Singleton<DefinitionManager>.Instance;
        if (content.GetDefinitionsOfType<PrefabBindingDefinition>().FirstOrDefault(b => b.ServerComposite == kind) is not { } pair
            || !content.TryGetDefinition(pair.ClientPrefab, out PrefabDefinition? shown) || shown?.Composition is not { } made
            || made.TryGetDefinition<ConditionalSubPartsComponent, ConditionalSubPartsDefinition>() is not { } parts || made.TryGetDefinition<BlockModelComponent, BlockModelComponentDefinition>() is not { } model)
            return [];
        using var all = Keen.VRage.Library.Memory.Buffer.Inline16<EntityObjectBuilder>("Wormhole.SelfTest");
        parts.CollectSubparts(model, all);
        var names = new List<string>();
        foreach (EntityObjectBuilder part in all)
            names.Add(Path.GetFileNameWithoutExtension(part.Definition.DebugName).Replace("_Composite", ""));
        return [.. names];
    }
}
