using Keen.Game2.Simulation.WorldObjects.CubeBlocks; using Keen.Game2.Simulation.WorldObjects.Items; using Keen.VRage.DCS.Components; using Keen.VRage.DCS.ObjectBuilders; using Keen.VRage.Library.Definitions; using Keen.VRage.Library.Mathematics; using Keen.VRage.Library.Utils;

/// The storage for ice in a block of ours (tools/content/drives/ice_storage.py), as it stands in a world. Blocks from before 0.14.0 come out of their world without one, and have to have it now.
static class IceStorages {
  static ItemDefinition Ice => Item("6ae64849-8c10-4341-88da-dbe385cbb3bb");
  static ItemDefinition Item(string id) => Singleton<DefinitionManager>.Instance.TryGetDefinition<ItemDefinition>(new Guid(id), out var item) ? item : throw new Exception("the game has no ice under this ID any more");

  /// How much ice is in it; null if the block has none.
  public static double? In(CubeBlockComponent block) => block.Entity.Components.OfType<InventoryComponent>().ToList() is { Count: > 0 } all ? all.Sum(s => (double)s.CountItem(Ice)) : null;

  /// For a world that is set up: some ice in each, so that a later version can be asked for it.
  public static void Fill(EntityObjectBuilder block, double kilograms) { foreach (var storage in block.ObjectBuilders.OfType<InventoryObjectBuilder>()) storage.Items.Add(new() { Definition = Ice, Amount = (FixedPoint)kilograms }); }

  /// What is wrong with it: a block has exactly one or none, and that one takes ice, gives it back and takes nothing else. Leaves in it what was in it.
  public static string Wrong(CubeBlockComponent block) {
    var all = block.Entity.Components.OfType<InventoryComponent>().ToList(); int due = block.Entity.GetComposition().Types.Count(t => t == typeof(InventoryComponent));
    if (all.Count != due || due > 1) return $"it has {all.Count} storages, {due} by its definition"; if (due == 0) return null; // (the three oldest)
    var one = all[0]; double had = (double)one.CountItem(Ice), room = (double)(one.Mass.Max - one.Mass.Current), put = Math.Min(100, room);
    if ((double)one.Mass.Max < 1000) return $"its storage takes only {one.Mass.Max} kg";
    if ((double)one.AddItem(new ItemStack(Ice, (FixedPoint)put)) != put || (double)one.CountItem(Ice) != had + put) return "its storage doesn't take ice";
    if (put > 0 && (double)one.RemoveItemByDef(Ice, (FixedPoint)put).Amount != put || (double)one.CountItem(Ice) != had) return "its storage doesn't give ice back";
    var others = Singleton<DefinitionManager>.Instance.GetDefinitionsOfType<ItemDefinition>().Where(i => i != Ice && i.CanFitInventoryFilter(one)).Select(i => i.DebugName).ToList();
    return others.Count > 0 ? $"its storage takes {string.Join(", ", others.Take(3))} too" : null;
  }
}
