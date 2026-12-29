using HarmonyLib;
using Keen.Game2.Simulation.GameSystems.BlockPlacement;
using Keen.Game2.Simulation.GameSystems.PCU;
using Keen.Game2.Simulation.Utils;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.ObjectBuilders;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using WormholeDrive.Game;
using WormholeDrive.Game.Drive;

namespace WormholeDrive.SelfTest;

/// <summary>
/// Generators that go between a player and a server of which only one has a storage for ice in them: before 0.14.0 there was none. With a part more or
/// fewer than its kind has, the game failed at a block: the player's as it was placed, the server's as it was welded.
/// </summary>
internal static class OtherVersionTests
{
    private static readonly string[] Kinds = ["WormholeDrivePerformance", "WormholeDriveStationCage"];

    public static IEnumerable<TestCase> All =>
    [
        new([], "A generator from a player's older version is whole on this server", on => Kinds.SelectMany((kind, i) => Comes(on, kind, on.Place + new Vector3D(200 * i, 0, 0)))),
        new([], "A generator for an older server goes there without its storage", Goes),
    ];

    private static IEnumerable<Step> Comes(Bench on, string kind, Vector3D at)
    {
        Placed one = on.Yard.Found(kind, kind, at, still: false); // (a projection that stands still is only welded onto something)
        yield return on.Stands(one);
        WormholeDriveComponent drive = one.Get<WormholeDriveComponent>();
        (drive.JumpKm, drive.OpenSeconds) = (123, 44);
        on.Stage($"{kind}, as a game before 0.14.0 sends it");
        EntityBundle sent = Drawn(on, one);
        foreach (EntityObjectBuilder block in Ours(sent))
            Strip(block);
        on.Must(Ours(sent).All(b => b.ObjectBuilders.Count == b.Definition.Ids.Length - 1), "it has one part fewer than here");
        EntityBundle came = Wire.Sent(sent), shown = Wire.Sent(sent);
        on.Must(Ours(came).Count == 1 && Ours(came).All(Whole), "it comes in with all of its parts, in their places", string.Join(", ", Ours(came).Select(b => $"{b.ObjectBuilders.Count} of {b.Definition.Ids.Length}")));
        on.Check(PCUExtensions.GetPCU(came) == PCUExtensions.GetPCU(Drawn(on, one)), "the game counts it as it counts one of ours");

        var spawned = on.Yard.Spawn(came, at + new Vector3D(0, 80, 0));
        yield return on.Until("it is built", () => spawned.IsCompleted, 10);
        Entity grid = spawned.GetAwaiter().GetResult().Single();
        on.Yard.Adopt(grid);
        yield return on.Wait(1);
        Works(on, grid, "built");

        on.Stage("the same as a projection, and welded");
        Entity projection = Projected.Show(on, shown, at + new Vector3D(0, 160, 0));
        yield return on.Wait(1);
        (BuildResultEnum result, Entity? welded) = Projected.Weld(on, projection);
        on.Must(result == BuildResultEnum.Success && welded != null, "a welder gets it built", $"{result}");
        yield return on.Wait(1);
        Works(on, welded!.Get<CubeBlockComponent>().Grid.Entity, "welded");
    }

    private static void Works(Bench on, Entity grid, string how)
    {
        WormholeDriveComponent drive = on.World.GetEntitiesOfType<WormholeDriveComponent>().Select(e => e.Get<WormholeDriveComponent>()).Single(d => d.Grid.Entity == grid);
        on.Check(drive.JumpKm == 123 && drive.OpenSeconds == 44, $"{how}, it has the settings it was sent with", $"{drive.JumpKm} km, {drive.OpenSeconds} s");
        double took = (double)(drive.Entity.TryGet<InventoryComponent>(StoragePart.Tag)?.AddItem(new ItemStack(Goods.Ice, 100)) ?? 0);
        on.Check(took == 100, $"{how}, it has a storage that takes ice", $"{took:N0} of 100 kg");
    }

    private static IEnumerable<Step> Goes(Bench on)
    {
        foreach (string method in new[] { "PlaceStandalone", "PlaceOnGrid", "PlaceOnProjection" })
            on.Check(Harmony.GetPatchInfo(AccessTools.Method(typeof(BlockPlacerNetworkStories), method))?.Prefixes.Any(p => p.PatchMethod.DeclaringType == typeof(OtherVersions)) == true, $"{method} goes by it");
        Placed one = on.Yard.Found(Kinds[0], Kinds[0], on.Place);
        yield return on.Stands(one);
        EntityBundle held = Drawn(on, one);
        int all = Ours(held).Single().ObjectBuilders.Count;
        bool stores = ServerRules.StoresIce;
        try
        {
            ServerRules.StoresIce = true;
            on.Check(ReferenceEquals(OtherVersions.Sent(null, held), held), "to a server of this version it goes as it is");
            ServerRules.StoresIce = false;
            EntityBundle sent = OtherVersions.Sent(null, held);
            EntityObjectBuilder block = Ours(sent).Single();
            on.Check(block.ObjectBuilders.Count == all - 1 && !StoragePart.In(block), "an older one gets it without the storage", $"{block.ObjectBuilders.Count} of {all} parts");
            on.Check(block.ObjectBuilders.Keys.ToArray().SequenceEqual(block.Definition.Ids.Take(all - 1)), "and with all others in their places");
            on.Check(Ours(held).All(Whole), "what the player holds in hand still has it");
        }
        finally
        {
            ServerRules.StoresIce = stores;
        }
    }

    private static EntityBundle Drawn(Bench on, Placed one) =>
        (GridSerializationExtensions.SerializeGridToBundle(one.Grid.Get<CubeGridComponent>(), null, on.World) ?? throw new StopTest("the game can't copy this grid")).Item1;

    private static List<EntityObjectBuilder> Ours(EntityBundle blocks) => [.. blocks.Builders.ToArray().SelectMany(Ours)];

    /// <summary>(The game's own way through a ship fails at a block that has a part too few.)</summary>
    private static IEnumerable<EntityObjectBuilder> Ours(EntityObjectBuilder one)
    {
        object?[] parts = one.ObjectBuilders.Values.ToArray();
        IEnumerable<EntityObjectBuilder> within = parts.OfType<HierarchyComponentObjectBuilder>().SelectMany(h => h.Children.Values.ToArray()).SelectMany(Ours);
        return parts.OfType<WormholeDriveObjectBuilder>().Any() ? within.Prepend(one) : within;
    }

    private static bool Whole(EntityObjectBuilder block) => block.ObjectBuilders.Keys.ToArray().SequenceEqual(block.Definition.Ids) && block.ObjectBuilders.Values.ToArray().OfType<InventoryObjectBuilder>().Count() == 1;

    /// <summary>By the content alone, not by the plugin's own way of doing it.</summary>
    private static void Strip(EntityObjectBuilder block)
    {
        if (!block.Definition.TagIndex.TryGetValue(StringId.Get("WormholeIce"), out int at))
            throw new StopTest("it has no storage by its definition");
        block.ObjectBuilders.RemoveAt(at);
    }
}
