using System.Collections.ObjectModel;
using Keen.Game2.Simulation.GameSystems.Progression;
using Keen.Game2.Simulation.GameSystems.Toolbars;
using Keen.Game2.Simulation.GameSystems.Toolbars.Actions;
using Keen.Game2.Simulation.GameSystems.Toolbars.Targets;
using Keen.Game2.Simulation.StreamedUI.Terminal.ControlPanel.BlockDetails;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Toolbar;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.Game2.Simulation.GameSystems.Player;
using Keen.VRage.DCS.Definitions;

namespace WormholeDrive.SelfTest;

/// <summary>What else names a kind of block in a save besides the blocks: a player's hotbar and unlocked blocks, and the hotbar of a seat.</summary>
internal static class Mentions
{
    private static readonly ToolbarSelection Slot = new(0, 5);

    public static void Leave(Bench on, string block, Placed seat, Placed target)
    {
        EntityCompositeDefinition kind = Kind(block);
        var tile = new BlockListToolbarTile { Blocks = [kind, Kind("ArmorHeavyCube")] };
        tile.LastSelectedBlock = kind;
        Hotbar(on)[Slot.TileIndex] = tile;
        on.World.Get<ProgressionSessionComponent>().OverrideUnlockedBlocks(new List<EntityCompositeDefinition> { kind }, on.Yard.Owner);
        seat.Get<BlockToolbarServerComponent>().TrySetTile(Slot, target.Block, new DetailModelToggleToolbarAction(typeof(PowerableBlockDetailModel).GetProperty("Enabled")!));
        on.Must(OnSeat(seat) is { Composite: { } on1 } && on1 == kind, "the seat's hotbar switches the generator");
    }

    public static void Check(Bench on, string block, Placed seat, Entity target)
    {
        EntityCompositeDefinition kind = Kind(block);
        var tile = Hotbar(on)[Slot.TileIndex] as BlockListToolbarTile;
        on.Check(tile?.LastSelectedBlock == kind && tile.Blocks is [{ } first, _] && first == kind, "the player's hotbar has it", tile == null ? "empty" : $"{tile.LastSelectedBlock?.DebugName}, {tile.Blocks.Count} blocks");
        IReadOnlyList<EntityCompositeDefinition> known = on.World.Get<ProgressionSessionComponent>().GetUnlockedBlocks(on.Yard.Owner);
        on.Check(known.Contains(kind), "the player has it unlocked", $"{known.Count} unlocked");
        ToolbarActionBlock? action = OnSeat(seat);
        on.Check(action is { Valid: true } && action.Composite == kind && action.Block == target, "the seat's hotbar still switches the generator", action == null ? "empty" : $"{action.Composite?.DebugName}, \"{action.Label.RawText}\"");
    }

    private static ToolbarActionBlock? OnSeat(Placed seat) => (seat.Get<BlockToolbarServerComponent>().TryGetTile(Slot) as ToolbarActionTile)?.Reference as ToolbarActionBlock;

    private static ObservableCollection<ToolbarTile?> Hotbar(Bench on)
    {
        ToolbarPerPlayerData bars = on.World.Get<InProcessPerPlayerDataSessionComponent>().GetPerPlayerData<ToolbarPerPlayerData>(on.Yard.Owner);
        return bars.ToolbarTiles.Count > 0 ? bars.ToolbarTiles[0] : throw new StopTest("the player has no hotbar");
    }

    private static EntityCompositeDefinition Kind(string block) => BlockBook.Get(block).Prefab.Composition!;
}
