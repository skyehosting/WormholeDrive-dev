using System.Collections.ObjectModel;
using Keen.Game2.Simulation.GameSystems.Progression;
using Keen.Game2.Simulation.GameSystems.Toolbars;
using Keen.Game2.Simulation.GameSystems.Toolbars.Actions;
using Keen.Game2.Simulation.GameSystems.Toolbars.Targets;
using Keen.Game2.Simulation.StreamedUI.Categories;
using Keen.Game2.Simulation.StreamedUI.Terminal.ControlPanel.BlockDetails;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Toolbar;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.Game2.Simulation.GameSystems.Player;
using Keen.VRage.Core.Render;
using Keen.VRage.DCS.Definitions;

namespace WormholeDrive.SelfTest;

/// <summary>
/// What else names a block in a save besides the blocks: a player's hotbar and unlocked blocks, and the hotbar of a seat. Two entries of the G menu can lie
/// on a player's hotbar as well, a block's tile and its kind ("BlockKindDefinition"), and a slot of a seat can switch all blocks of a kind.
/// </summary>
internal static class Mentions
{
    private static readonly ToolbarSelection Slot = new(0, 5), KindSlot = new(0, 6), TileSlot = new(0, 7);

    public static void Leave(Bench on, string block, Placed seat, Placed target)
    {
        EntityCompositeDefinition kind = Kind(block);
        var tile = new BlockListToolbarTile { Blocks = [kind, Kind("ArmorHeavyCube")] };
        tile.LastSelectedBlock = kind;
        (BlockKindDefinition all, BlockGroupDefinition own) = InMenu(block);
        Hotbar(on)[Slot.TileIndex] = tile;
        Hotbar(on)[KindSlot.TileIndex] = new BlockKindToolbarTile { BlockKind = all, LastSelectedBlock = kind, Icon = Picture(block) };
        Hotbar(on)[TileSlot.TileIndex] = new BlockGroupToolbarTile { BlockGroup = own, LastSelectedBlock = kind, Icon = Picture(block) };
        on.World.Get<ProgressionSessionComponent>().OverrideUnlockedBlocks(new List<EntityCompositeDefinition> { kind }, on.Yard.Owner);
        var flip = new DetailModelToggleToolbarAction(typeof(PowerableBlockDetailModel).GetProperty("Enabled")!);
        seat.Get<BlockToolbarServerComponent>().TrySetTile(Slot, target.Block, flip);
        seat.Get<BlockToolbarServerComponent>().TrySetTile(KindSlot, all, flip);
        on.Must(OnSeat<ToolbarActionBlock>(seat, Slot) is { Composite: { } on1 } && on1 == kind, "the seat's hotbar switches the generator");
        on.Must(OnSeat<ToolbarActionTargetKind>(seat, KindSlot)?.Kind == all, "and all generators of its kind");
    }

    public static void Check(Bench on, string block, Placed seat, Entity target)
    {
        EntityCompositeDefinition kind = Kind(block);
        var tile = Hotbar(on)[Slot.TileIndex] as BlockListToolbarTile;
        on.Check(tile?.LastSelectedBlock == kind && tile.Blocks is [{ } first, _] && first == kind, "the player's hotbar has it", tile == null ? "empty" : $"{tile.LastSelectedBlock?.DebugName}, {tile.Blocks.Count} blocks");
        (BlockKindDefinition all, BlockGroupDefinition own) = InMenu(block);
        var (ofKind, ofTile) = (Hotbar(on)[KindSlot.TileIndex] as BlockKindToolbarTile, Hotbar(on)[TileSlot.TileIndex] as BlockGroupToolbarTile);
        on.Check(ofKind?.BlockKind == all && ofKind.LastSelectedBlock == kind, "and its kind", ofKind == null ? "empty" : $"{ofKind.BlockKind?.DebugName}, {ofKind.LastSelectedBlock?.DebugName}");
        on.Check(ofTile?.BlockGroup == own && ofTile.LastSelectedBlock == kind, "and its tile of the G menu", ofTile == null ? "empty" : $"{ofTile.BlockGroup?.DebugName}, {ofTile.LastSelectedBlock?.DebugName}");
        IReadOnlyList<EntityCompositeDefinition> known = on.World.Get<ProgressionSessionComponent>().GetUnlockedBlocks(on.Yard.Owner);
        on.Check(known.Contains(kind), "the player has it unlocked", $"{known.Count} unlocked");
        ToolbarActionBlock? action = OnSeat<ToolbarActionBlock>(seat, Slot);
        on.Check(action is { Valid: true } && action.Composite == kind && action.Block == target, "the seat's hotbar still switches the generator", action == null ? "empty" : $"{action.Composite?.DebugName}, \"{action.Label.RawText}\"");
        ToolbarActionTargetKind? switched = OnSeat<ToolbarActionTargetKind>(seat, KindSlot);
        on.Check(switched is { Valid: true } && switched.Kind == all, "and all generators of its kind", switched == null ? "empty" : $"{switched.Kind?.DebugName}, valid {switched.Valid}");
    }

    private static T? OnSeat<T>(Placed seat, ToolbarSelection slot) where T : class => (seat.Get<BlockToolbarServerComponent>().TryGetTile(slot) as ToolbarActionTile)?.Reference as T;

    private static ObservableCollection<ToolbarTile?> Hotbar(Bench on)
    {
        ToolbarPerPlayerData bars = on.World.Get<InProcessPerPlayerDataSessionComponent>().GetPerPlayerData<ToolbarPerPlayerData>(on.Yard.Owner);
        return bars.ToolbarTiles.Count > 0 ? bars.ToolbarTiles[0] : throw new StopTest("the player has no hotbar");
    }

    private static EntityCompositeDefinition Kind(string block) => BlockBook.Get(block).Prefab.Composition!;

    /// <summary>What a slot shows is saved with it, and a slot whose picture isn't in the content is thrown away.</summary>
    private static ResourceHandle<GUIAsset> Picture(string block) => BlockBook.Get(block).Cube.UIData.Icon;

    /// <summary>The block's kind, and the tile of the menu that holds nothing else.</summary>
    private static (BlockKindDefinition Kind, BlockGroupDefinition Tile) InMenu(string block)
    {
        BlockKindDefinition kind = BlockBook.Get(block).Cube.BlockKind ?? throw new StopTest($"{block} has no kind");
        return (kind, kind.BlockGroups.First(g => g.DebugName.Contains(block)));
    }
}
