using Keen.Game2.Simulation.WorldObjects.CubeBlocks; using Keen.VRage.Core.Game.Definitions; using Keen.VRage.DCS.Definitions; using Keen.VRage.DCS.ObjectBuilders; using Keen.VRage.Library.Definitions; using Keen.VRage.Library.Mathematics; using Keen.VRage.Library.Utils;

/// The mod's own blocks: whatever is a block in the content that is loaded and has a part of the plugin in it. Nothing has to be listed, so it holds for every version.
static class OurBlocks {
  public static readonly System.Reflection.Assembly Plugin = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "WormholeDrive");
  static IEnumerable<PrefabDefinition> Every => Singleton<DefinitionManager>.Instance.GetDefinitionsOfType<PrefabDefinition>().Where(p => p.Composition is { } made && CubeOf(p) != null && !made.DebugName.Contains("Client")).OrderBy(p => NameOf(p.Composition), StringComparer.Ordinal);
  static readonly string[] Only = Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_BLOCKS") is { Length: > 0 } some ? some.Split(',') : null;
  /// With WORMHOLE_TESTWORLD_BLOCKS only those named there are asked for: an older version can't have the blocks that came later, and leaves them out of a world.
  public static bool IsAsked(string name) => Only == null || Only.Contains(name);
  public static List<PrefabDefinition> All { get; } = Every.Where(p => PartOf(p.Composition) >= 0).ToList();
  public static PrefabDefinition Named(string name) => Every.First(p => NameOf(p.Composition) == name);
  /// Whether the version that runs keeps two of a drive's settings behind its name (Rules/SavedName.cs).
  public static bool NamesTellAll { get; } = Plugin.GetType("WormholeDrive.Rules.SavedName") != null;
  /// A piece of armour of a single cell that holds on every side: what a block of ours is given to stand with.
  public static PrefabDefinition Armour => Every.First(p => NameOf(p.Composition).Contains("Armor") && CubeOf(p) is { } cube && cube.OccupiedGridCellsGroups.Count() == 1 && cube.BoundingBox.Min == Vector3I.Zero && cube.BoundingBox.Max == Vector3I.Zero && cube.MountPointsGroupsPerDirection.Count(d => d.Value.Any()) == 6);
  public static CubeBlockDefinition CubeOf(PrefabDefinition block) => block.Composition.TryGetDefinition<CubeBlockComponent, CubeBlockDefinition>();
  /// Which of a block's parts is the plugin's; -1 if it is no block of ours.
  public static int PartOf(EntityCompositeDefinition made) => Array.FindIndex(made.Types.ToArray(), t => t.Assembly == Plugin);
  public static string NameOf(EntityCompositeDefinition made) => made.DebugName.Split('\\', '/')[^1].Replace(".def", "").Replace("_ServerComposition", "").Trim();
  /// The block that stands in for one that was replaced (Rules/BlockSuccessors.cs); the same one if it wasn't, or if this version has no such list.
  public static Guid SuccessorOf(Guid block) => (Guid)(Plugin.GetType("WormholeDrive.Rules.BlockSuccessors")?.GetMethod("Of", [typeof(Guid)])?.Invoke(null, [block]) ?? block);
}
