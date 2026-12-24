using System.Reflection; using Keen.Game2.Client.WorldObjects.CubeBlocks.Effects; using Keen.VRage.Core.Game.Definitions; using Keen.VRage.Core.Game.Components; using Keen.VRage.DCS.Components; using Keen.VRage.DCS.ObjectBuilders;
using Keen.VRage.Game.Components.Models; using Keen.VRage.Library.Memory;
/// What moves on a drive, hung on it as the game does when it starts to work (ConditionalSubPartsComponent.SpawnSubParts): how many parts, whether each
/// lies within the block, and whether the plugin knows every one the game doesn't move (Game/Client/BlastBlades.cs).
static class MovingProbe {
  public static void Run() {
    var known = (HashSet<Guid>)AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("WormholeDrive.Game.Client.BlastBlades")).First(t => t != null).GetField("Models", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
    foreach (var drive in OurDrive.All.Where(d => d.Moving > 0)) {
      try { Console.WriteLine(Look(drive, known)); } catch (Exception e) { Console.WriteLine($"FAIL|moving parts of {drive.Name}: {e.GetType().Name} {e.Message}"); }
    }
  }
  static string Look(OurDrive drive, HashSet<Guid> known) {
    drive.Load(out _, out PrefabDefinition client);
    var parts = client.Composition.TryGetDefinition<ConditionalSubPartsComponent, ConditionalSubPartsDefinition>(); var model = client.Composition.TryGetDefinition<ModelComponent, ModelComponentDefinition>();
    using var hung = Keen.VRage.Library.Memory.Buffer.Inline16<EntityObjectBuilder>("MovingProbe"); parts.CollectSubparts(model, hung); int count = 0, ours = 0; var wrong = new List<string>();
    float half = client.Composition.TryGetDefinition<Keen.Game2.Simulation.WorldObjects.CubeBlocks.CubeBlockComponent, Keen.Game2.Simulation.WorldObjects.CubeBlocks.CubeBlockDefinition>().DisplaySize / 2f;
    foreach (var part in hung) {
      count++; var looks = part.Definition<ModelComponent, ModelComponentDefinition>(); var at = part.OBsOfType<ChildTransformComponentObjectBuilder>().First().Transform.Position;
      bool moves = part.Definition.Types.Any(t => t.Name.EndsWith("AnimationComponent"));
      if (known.Contains(looks.Guid)) ours++;
      if (moves == known.Contains(looks.Guid)) wrong.Add($"{looks.DebugName} is moved by {(moves ? "both the game and the plugin" : "nobody")}");
      if (Math.Max(Math.Abs(at.X), Math.Max(Math.Abs(at.Y), Math.Abs(at.Z))) > half) wrong.Add($"{looks.DebugName} hangs outside, at {at}");
    }
    if (count != drive.Moving) wrong.Add($"{count} instead of {drive.Moving}");
    return wrong.Count == 0 ? $"MOVING OK {drive.Name}: {count} parts, {ours} of them moved by the plugin" : $"FAIL|moving parts of {drive.Name}: {string.Join("; ", wrong)}";
  }
}
