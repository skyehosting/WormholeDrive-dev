using System.Globalization;
using Keen.Game2.Game.SessionComponents; using Keen.Game2.Simulation.Utils; using Keen.VRage.Core.Game.Data; using Keen.VRage.Core.Game.Systems; using Keen.VRage.Core.Game.Definitions; using Keen.VRage.DCS.ObjectBuilders; using Keen.VRage.Library.Mathematics; using Keen.VRage.Physics.Data;

/// Worlds of older versions (../oldworlds). WORMHOLE_TESTWORLD_OLD=save sets up one of each of our blocks in an empty world, notes how they stand in stands.json and saves it;
/// =shown is the same with two generators more that are only projected, as a player with a newer version leaves them (PartTooMany.cs); they are named in shown.txt.
/// =hold is started with such a world and holds what stands in it against that note: a player's world has to come back like that in every later version. Two stations have a gate open between
/// them that has to open again (OldGate), and blueprints and what a player's game is sent have to be read as well (OldCopies).
sealed class OldWorld(Session session, WorldSessionComponent world, string folder) {
  /// How many ticks the blocks may take to come in after the world has, and how long they have to stand then.
  const int Come = 900, Stand = 300;
  /// What goes on by itself in a block that stands: only looked at as it comes in.
  static readonly HashSet<string> Living = ["StoredKj", "CooldownLeft", "Heat", "HeatClimb", "HeatLoad"];
  readonly string _asked = Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_OLD"), _note = Path.Combine(folder, "stands.json"), _save = Path.Combine(folder, "world.save"), _shown = Path.Combine(folder, "shown.txt");
  readonly OldGate _gate = new(session); int _since = -1; bool _asking;

  public static OldWorld Asked(Session session, WorldSessionComponent world, string folder) => Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_OLD") is { Length: > 0 } ? new(session, world, folder) : null;
  public int Exit { get; private set; } = 1;

  /// True once it is through.
  public bool Done(int tick) { if (tick > 0) _gate.Look(); return _asked is "save" or "shown" ? Save(tick) : Hold(tick); }

  bool Save(int tick) {
    if (tick == 0) { SetUp(); if (_asked == "shown") File.WriteAllLines(_shown, PartTooMany.Show(session)); }
    if (!_asking && tick >= 120 && (_gate.Stood || tick > Come)) {
      var all = Standing.In(session); Standing.Write(_note, all); Console.WriteLine($"STANDS: {all.Count} of {OurBlocks.All.Count + 2} blocks"); _copies = OldCopies.Write(session, folder, all);
      if (!_gate.Stood) Console.WriteLine("FAIL|the gate between the two stations never opened"); File.WriteAllText(_save, "Old world"); _asking = true;
    }
    if (!_asking || File.Exists(_save)) return false;
    List<string> saved = [.. Directory.GetFiles(Path.Combine(folder, "..", "AppData", "SaveGames"), "*", SearchOption.AllDirectories), .. _copies, _note], ours = PrivateThings.In(saved); foreach (string what in ours) Console.WriteLine($"FAIL|private: {what}");
    Exit = File.ReadAllText(_save + "d") == "Success" && ours.Count == 0 ? 0 : 1; return true;
  }

  List<string> _copies = [];

  bool Hold(int tick) {
    var all = Standing.Read(_note); var old = all.Where(o => OurBlocks.IsAsked(o.Name)).ToList();
    if (_since < 0) {
      var now = Standing.In(session); if (now.Count < old.Count && tick < Come) return false;
      if (now.Count > old.Count) Console.WriteLine($"FAIL|{now.Count} generators are there, {old.Count} were to be"); if (now.Count > old.Count | !Same(old, now, all: true)) return true;
      _since = tick;
    }
    if (tick < _since + Stand) return false;
    var end = Standing.In(session); bool good = Same(old, end, all: false) & Linked(old, end); foreach (string what in OldCopies.Wrong(folder, old)) { good = false; Console.WriteLine($"FAIL|{what}"); }
    if (Stores() is { } stores && Projections() is { } shown && good) {
      Exit = 0; Console.WriteLine($"OLD WORLD OK: {old.Count} generators stand as they stood ({string.Join(", ", old.Select(o => o.Name))}), {stores} with one storage each that takes ice{(shown > 0 ? $", {shown} projections were welded" : "")}{(all.Count > old.Count ? $", {all.Count - old.Count} left out that this version doesn't know" : "")}{(_gate.Stood ? ", the gate opened again" : "")}{(Directory.Exists(Path.Combine(folder, "copies")) ? ", blueprints and what a player is sent can be read" : "")}");
    }
    return true;
  }

  /// Whether the gate that was open came back, and its two ends name each other as each of them is saved.
  bool Linked(List<Standing> old, List<Standing> end) {
    var ends = old.Where(o => o.Kept["GateOpen"] == "True").Select(o => end.First(n => n.At.SequenceEqual(o.At)).Kept).ToList(); if (ends.Count == 0) return true;
    bool named = ends.All(one => ends.Any(other => other != one && other["GateId"] == one["PartnerId"])); if (!named) Console.WriteLine($"FAIL|the two ends of the gate don't name each other: {string.Join(" / ", ends.Select(e => $"{e["GateId"]} to {e["PartnerId"]}"))}");
    if (!_gate.Stood) Console.WriteLine("FAIL|the gate that was open didn't open again"); return named && _gate.Stood;
  }

  /// How many were welded; null if one of them wasn't.
  int? Projections() {
    string[] due = File.Exists(_shown) ? File.ReadAllLines(_shown) : []; var wrong = PartTooMany.Wrong(session, due); foreach (string what in wrong) Console.WriteLine($"FAIL|{what}");
    return wrong.Count > 0 ? null : due.Length;
  }

  /// How many have a storage for ice that works; null if one of them doesn't.
  int? Stores() {
    var ours = Standing.Ours(session).ToList(); var wrong = ours.Select(b => (Name: OurBlocks.NameOf(b.Entity.GetComposition()), What: IceStorages.Wrong(b))).Where(b => b.What != null).ToList();
    foreach (var (name, what) in wrong) Console.WriteLine($"FAIL|{name}: {what}");
    return wrong.Count > 0 ? null : ours.Count(b => IceStorages.In(b) != null);
  }

  static bool Same(List<Standing> old, List<Standing> now, bool all) {
    bool good = true; void Bad(string what) { good = false; Console.WriteLine($"FAIL|{what}"); }
    foreach (var was in old.Select(o => o.AsNow())) {
      var here = now.FirstOrDefault(n => n.At.SequenceEqual(was.At))?.AsNow(); if (here == null) { Bad($"{was.Name} is gone from the world"); continue; }
      void Ask(string what, string before, string after) { if (before != after) Bad($"{was.Name}: {what} was {before}, is {after ?? "gone"}"); }
      if (here.Called.Length == 0 || here.Called.Contains('{')) Bad($"{was.Name}: its name in the panel was \"{was.Called}\", is \"{here.Called}\"");
      Ask("its block", OurBlocks.SuccessorOf(was.Block).ToString(), here.Block.ToString()); Ask("its cell", string.Join(' ', was.Cell), string.Join(' ', here.Cell)); Ask("the way it is turned", string.Join(' ', was.Turned), string.Join(' ', here.Turned));
      Ask("its colour", was.Colour, here.Colour); Ask("how far it is built", was.Built.ToString(CultureInfo.InvariantCulture), here.Built.ToString(CultureInfo.InvariantCulture)); Ask("the number of blocks it stands with", was.Others.ToString(), here.Others.ToString());
      if (was.Ice != null && here.Ice == null) Bad($"{was.Name}: its storage for ice is gone"); else if (here.Ice != null) Ask("the ice in it", $"{was.Ice ?? 0:0.###}", $"{here.Ice:0.###}");
      foreach (var (setting, value) in was.Kept) if (all && was.Kept["GateOpen"] == "False" || !Living.Contains(setting)) Ask(setting, value, here.Kept.GetValueOrDefault(setting));
    }
    return good;
  }

  /// One of each, a grid for each: none of them in the middle of its grid or straight ahead, all with settings, a colour and a share built that no new block has,
  /// and with a piece of armour on one of its mount faces, which would come off if that face were gone.
  void SetUp() {
    var blocks = OurBlocks.All.ToList(); if (_asked == "shown") blocks.RemoveAll(b => OurBlocks.NameOf(b.Composition) == PartTooMany.Alone); var turns = Turns().ToArray(); var armour = OurBlocks.Armour; Console.WriteLine($"  the armour: {OurBlocks.NameOf(armour.Composition)}");
    for (int i = 0; i < blocks.Count; i++) {
      var grid = new GridBuilder(session); grid.SetPosition(new Vector3D(150 * i, 0, 0)); grid.SetMotionType(BodyArgs.Motion.Static); grid.SetName("Old generator");
      var block = Drive(blocks[i], kept => Set(kept, i));
      IceStorages.Fill(block, 100 + i);
      var cell = new Vector3I(3 + i, -2, 5); var turn = turns[(5 * i + 7) % turns.Length]; int at = grid.AddBlock(cell, turn, block);
      var face = OurBlocks.CubeOf(blocks[i]).MountPointsGroupsPerDirection.First(d => d.Value.Any()); var beside = (Vector3)face.Value.First().GroupBoundingBox.Min + Base6Directions.GetVector(face.Key);
      grid.AddBlock(cell + Vector3I.Round(Vector3.Transform(beside, turn.GetQuaternion())), IntegerOrientation.Identity, armour);
      grid.SetBlockColor(at, new ColorHSV(i / 16f, .5f, .25f, 1)); grid.SetBuildProgress(at, i % 2 == 0 ? 1 : .9f); grid.BuildOne();
    }
    for (int i = 0; i < 2; i++) { int end = i; OldGate.Station(session, new Vector3D(0, 0, 40_000 * (i + 1)), Drive(OurBlocks.Named(OldGate.Block), kept => Linked(kept, end)), new Faces(OurBlocks.Named(OldGate.Block))); }
  }
  static EntityObjectBuilder Drive(PrefabDefinition of, Func<object, object> set) {
    var block = of.Get(); int part = OurBlocks.PartOf(of.Composition); block.ObjectBuilders[part] = set(block.ObjectBuilders[part] ?? Activator.CreateInstance(OurBlocks.Plugin.GetType("WormholeDrive.Game.Drive.WormholeDriveObjectBuilder", true))); return block;
  }
  /// One end of the gate that stands open. The two are set in different ways, so that neither's name can be made up from the other's.
  static object Linked(object kept, int end) => Fill(kept, new() { ["GateId"] = Name($"old-end-{end}", end == 0, 2.5f + end), ["PartnerId"] = $"old-end-{1 - end}", ["GateOpen"] = true, ["GateMetres"] = 40f, ["StoredKj"] = 3.6e6, ["GateAhead"] = 60f, ["Alarm"] = "Buzzer", ["NoFailsafe"] = end == 0, ["WormholeScale"] = 2.5f + end });
  /// As a drive is saved by the version that runs.
  static string Name(string id, bool noFailsafe, float size) => !OurBlocks.NamesTellAll ? id : id + (noFailsafe ? ";failsafe=off" : "") + FormattableString.Invariant($";size={size}");

  static object Set(object kept, int i) => Fill(kept, new() {
      ["JumpKm"] = 120f + 10 * i, ["GateMetres"] = 30f + i, ["GateId"] = Name($"old-gate-{i}", true, 3), ["PartnerId"] = $"old-gate-{i + 1}", ["StoredKj"] = 3600.0 * (i + 1), ["GateRight"] = 1.5f + i, ["GateUp"] = 2.5f, ["GateAhead"] = -3.5f, ["GateTurn"] = 15f + i,
      ["OpenSeconds"] = 20f + i, ["CloseBehind"] = true, ["Coolant"] = i % 2 == 0 ? "Hydrogen" : "Ice", ["NoBackupCoolant"] = true, ["NoFailsafe"] = true, ["NoLightFlicker"] = true, ["Alarm"] = i % 2 == 0 ? "Red alert" : "Buzzer", ["WormholeScale"] = 3f });
  static object Fill(object kept, Dictionary<string, object> values) {
    foreach (var field in kept.GetType().GetFields()) if (values.TryGetValue(field.Name, out var value)) field.SetValue(kept, value); else Console.WriteLine($"  left as a new block has it: {field.Name}");
    return kept;
  }
  static IEnumerable<IntegerOrientation> Turns() => from f in Enum.GetValues<Base6Directions.Direction>() from u in Enum.GetValues<Base6Directions.Direction>() where Math.Abs(Vector3.Dot(Base6Directions.GetVector(f), Base6Directions.GetVector(u))) < .5f select new IntegerOrientation(f, u);
}
