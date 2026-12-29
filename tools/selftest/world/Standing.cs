using System.Globalization; using System.Text.Json; using System.Text.RegularExpressions;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks; using Keen.Game2.Simulation.WorldObjects.CubeGrids; using Keen.VRage.Core.Game.Components; using Keen.VRage.Core.Game.Data; using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors; using Keen.VRage.DCS.Components; using Keen.VRage.DCS.ObjectBuilders; using Keen.VRage.Library.Definitions; using Keen.VRage.Library.Localization; using Keen.VRage.Library.Mathematics; using Keen.VRage.Library.Utils;

/// One of our blocks as it stands in a world: all that its owner would miss if a save gave it back otherwise. Read off what a save made at this moment would say.
/// Called: its name in the panel, written out. At: where its grid is, by which it is found again. Others: how many other blocks its grid has. Kept: the settings and the state the plugin keeps for it. Ice: what is in its storage; null if it has none, as before 0.14.0.
sealed record Standing(string Name, Guid Block, string Called, int[] At, int[] Cell, float[] Turned, string Colour, float Built, int Others, SortedDictionary<string, string> Kept, double? Ice = null) {
  static readonly JsonSerializerOptions Layout = new() { WriteIndented = true };

  public static List<Standing> Read(string file) => JsonSerializer.Deserialize<List<Standing>>(File.ReadAllText(file));
  public static void Write(string file, List<Standing> all) => File.WriteAllText(file, JsonSerializer.Serialize(all, Layout));

  public static List<Standing> In(Session world) => (from grid in world.GetEntitiesOfType<CubeGridComponent>().ToArray() let blocks = Blocks(grid) from block in blocks where block.Entity.Components.Any(c => c.GetType().Assembly == OurBlocks.Plugin) select Of(world, grid, block, blocks.Count - 1)).OrderBy(s => string.Join(' ', s.At)).ToList();
  /// The blocks themselves, for what a save doesn't say.
  public static IEnumerable<CubeBlockComponent> Ours(Session world) => world.GetEntitiesOfType<CubeGridComponent>().ToArray().SelectMany(Blocks).Where(b => b.Entity.Components.Any(c => c.GetType().Assembly == OurBlocks.Plugin));
  public static Entity GridAt(Session world, int[] at) => world.GetEntitiesOfType<CubeGridComponent>().ToArray().First(g => g.Data.GetWorldTransform().Position is var p && at.SequenceEqual([Whole(p.X), Whole(p.Y), Whole(p.Z)]));
  static List<CubeBlockComponent> Blocks(Entity grid) { var all = new List<CubeBlockComponent>(); foreach (var block in grid.Get<CubeGridComponent>().CubeBlockStorage.GetAllCubeBlocks()) if (block != null) all.Add(block); return all; }

  static Standing Of(Session world, Entity grid, CubeBlockComponent block, int others) {
    var saved = world.EntitySerializer.Serialize(block.Entity); var at = saved.OB<ChildTransformComponent, ChildTransformComponentObjectBuilder>().Transform; var look = saved.OB<CubeBlockComponent, CubeBlockObjectBuilder>(); var place = grid.Data.GetWorldTransform().Position;
    return new(OurBlocks.NameOf(saved.Definition), saved.Definition.Guid, Named(saved.OB<PowerableBlockComponent, PowerableBlockObjectBuilder>().DisplayName), [Whole(place.X), Whole(place.Y), Whole(place.Z)], [Whole(at.Position.X * 4), Whole(at.Position.Y * 4), Whole(at.Position.Z * 4)], [Neat(at.Orientation.X), Neat(at.Orientation.Y), Neat(at.Orientation.Z), Neat(at.Orientation.W)],
      look.Color is { } hsv ? $"{Neat(hsv.Values.X)} {Neat(hsv.Values.Y)} {Neat(hsv.Values.Z)}" : "none", MathF.Round(look.BuildProgress, 3), others, Settings(saved.ObjectBuilders[OurBlocks.PartOf(saved.Definition)]), IceStorages.In(block));
  }
  /// What is saved is the key of a text and the ID of the block's definition, for its size. The player's half of the game writes the size out, and throws when it doesn't know that ID: a brace stays here then.
  static string Named(LocalizableText name) => Regex.Replace(name.EvaluateText(), @"\{BLOCK_SIZE:([0-9a-f-]+)\}", m => Singleton<DefinitionManager>.Instance.TryGetDefinition(Guid.Parse(m.Groups[1].Value), out CubeBlockDefinition cube) ? FormattableString.Invariant($"{cube.DisplaySize} m") : m.Value);
  /// As the version that runs would keep it. Up to 0.13.13 two settings had fields of their own, which stand behind the drive's name since; the partner's name is held against the partner itself (OldWorld).
  public Standing AsNow() => this with { Kept = AsNow(Kept) };
  public static SortedDictionary<string, string> AsNow(SortedDictionary<string, string> kept) {
    if (!OurBlocks.NamesTellAll) return kept;
    var now = new SortedDictionary<string, string>(kept, StringComparer.Ordinal); now["PartnerId"] = now["PartnerId"].Split(';')[0];
    if (now.Remove("NoFailsafe", out string off) && off == "True") now["GateId"] += ";failsafe=off";
    if (now.Remove("WormholeScale", out string size) && size != "0") now["GateId"] += ";size=" + size;
    return now;
  }
  public static SortedDictionary<string, string> Settings(object kept) => new(kept.GetType().GetFields().ToDictionary(f => f.Name, f => Convert.ToString(f.GetValue(kept), CultureInfo.InvariantCulture)), StringComparer.Ordinal);
  static int Whole(double v) => (int)Math.Round(v);
  static float Neat(float v) => MathF.Round(v, 3) + 0f;
}
