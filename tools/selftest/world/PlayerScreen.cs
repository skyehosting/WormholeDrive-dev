using System.Runtime.CompilerServices;
using Keen.Game2.Game.SessionComponents; using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using System.Collections; using System.Reflection; using Keen.VRage.Core; using Keen.VRage.Core.Game.Systems; using Keen.VRage.Core.Game.Data; using Keen.VRage.DCS.Accessors; using Keen.VRage.DCS.Components; using Keen.VRage.Game.Multiplayer; using Keen.VRage.Library.Mathematics;
using Keen.VRage.Multiplayer.Transport.InProcess;

/// Looks, step by step, at how what is docked or hinged lies in the player's half of the game against how it lies on the server.
sealed class PlayerScreen {
  readonly Session _server, _player; readonly IDictionary _link; /* theirs to the server's */ readonly Dictionary<Entity, (double Off, int Since)> _off = new();
  readonly bool _trace = Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_TRACE") is { Length: > 0 }; int _tracing; readonly Dictionary<Entity, Vector3D> _last = new();
  public Session Player => _player;
  /// The ships that something is held to, in the player's half.
  public HashSet<Entity> Ships { get; } = new();
  public PlayerScreen(Session server, Session player) { (_server, _player) = (server, player); 
    var type = typeof(InProcessTransportCoreComponent).Assembly.GetType("Keen.VRage.Multiplayer.Transport.InProcess.InProcessClientPeerTransportSessionComponent")!;
    var link = player.SessionComponents.Components.First(c => c.GetType() == type); _link = (IDictionary)type.GetField("_clientToServerMapping", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(link)!;
  }

  /// Every grid out in the lanes: where the server has it and where the player's half shows it, along the lane.
  void Lanes(int tick) {
    if (tick % 30 != 0 || Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_LANES") is not { Length: > 0 }) return;
    var said = new List<string>();
    foreach (DictionaryEntry pair in _link) if (pair.Key is Entity seen && pair.Value is Entity real && Lives(seen) && Lives(real) && real.TryGet<CubeGridComponent>() != null && real.Data.GetWorldTransform().Position is { Z: > 5e6 } at) said.Add($"{at.Z - 9.99e6:0} ({seen.Data.GetWorldTransform().Position.Z - at.Z:0.00})");
    if (said.Count > 0) Console.WriteLine($"LANE {tick}: " + string.Join("  ", said));
  }

  /// What the plugin did to the player's physics up to 0.13.4 while a ship with others docked rode (DockedReplica.Follow): everything is placed, nothing driven.
  void PlaceAll() {
    const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic; object physics = _player.SessionComponents.Components.First(c => c is Keen.VRage.Physics.IPhysics);
    var field = physics.GetType().GetField("_bodyDrivingSettings", any)!; object copy = field.GetValue(physics)!; var least = copy.GetType().GetField("m_minTeleportDistanceSquared", any)!;
    Console.WriteLine($"DRIVE: placed from {Math.Sqrt((float)least.GetValue(copy)!):0.00} m on, now 0"); least.SetValue(copy, 0f); field.SetValue(physics, copy);
  }

  double _newest; readonly int[] _got = new int[5];
  void Got(Entity seen, int tick) { if (!seen.Data.TryGet<MotionHistory>(out var h)) return; double now = h.Newest.ServerTime.TotalSeconds; int steps = (int)Math.Round((now - _newest) * 60); if (steps is >= 0 and < 5) _got[steps]++; _newest = now; if (tick % 600 == 0) Console.WriteLine($"GOT {tick}: steps of the server's that came in one of the player's: none {_got[0]}, one {_got[1]}, two {_got[2]}, three {_got[3]}"); }

  /// Tells the player's half that something's mass changed, in every step: what the game does whenever a ship's load or blocks change.
  /// WORMHOLE_TESTWORLD_MASS: "ship" (what others are held to), "held" (what is held) or "all".
  void Weigh(Entity seen, bool held) {
    if (Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_MASS") is not { Length: > 0 } whose || whose != "all" && whose != (held ? "held" : "ship")) return;
    if (seen.Data.TryGet(out Keen.VRage.Physics.Data.RigidBodyMassProperties mass)) seen.Data.Set(mass);
  }

  /// The regions each half's physics is split into, whenever they change.
  readonly Dictionary<Session, string> _regions = new();
  void Regions(int tick) {
    foreach (var half in new[] { _server, _player }) {
      using var worlds = new Keen.VRage.Library.Memory.Buffer<Keen.VRage.Physics.IPhysicsWorldManager.WorldInfo>(8, Keen.VRage.Library.Memory.Allocator.Heap, "Regions"); var physics = (Keen.VRage.Physics.IPhysics)half.SessionComponents.Components.First(c => c is Keen.VRage.Physics.IPhysics); physics.WorldManager.GetWorlds(worlds);
      string now = physics.WorldManager.GetType().Name + ":"; foreach (var w in worlds) if (w.Valid) now += $" [{w.Tag}: {w.Center.X / 1000:0} {w.Center.Y / 1000:0} {w.Center.Z / 1000:0} km, {(w.Bounds.Max.X - w.Bounds.Min.X) / 1000:0} km wide]";
      if (_regions.TryGetValue(half, out var was) && was == now) continue; _regions[half] = now; Console.WriteLine($"REGIONS {tick} {(half == _server ? "server" : "player")}: {now}");
    }
  }

  /// WORMHOLE_TESTWORLD_MASS "server": the weight changes a little on the server in every step, and word of it goes to the player's half, as it does in a game.
  int _weighings;
  void WeighThere(params Entity[] these) {
    if (Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_MASS") != "server") return; _weighings++;
    foreach (var real in these) if (real.Data.TryGet(out Keen.VRage.Physics.Data.RigidBodyMassProperties mass)) { mass.Mass *= _weighings / these.Length % 2 == 0 ? 1.0001f : 1 / 1.0001f; real.Data.Set(mass); }
  }

  /// Every grid by itself: the player's half shows it where the server had it one step before. Says where it doesn't.
  readonly Dictionary<Entity, Vector3D> _had = new(); int _astray; readonly Dictionary<Entity, Queue<string>> _way = new(); readonly Dictionary<Entity, int> _tell = new();
  void Alone(int tick) {
    foreach (DictionaryEntry pair in _link) {
      if (pair.Key is not Entity seen || pair.Value is not Entity real || !Lives(seen) || !Lives(real) || real.TryGet<CubeGridComponent>() == null) continue;
      bool known = _had.TryGetValue(real, out var had); double off = known ? (seen.Data.GetWorldTransform().Position - had).Length() : 0; _had[real] = real.Data.GetWorldTransform().Position;
      if (!_way.TryGetValue(real, out var way)) _way[real] = way = new(); way.Enqueue($"WAY {tick}: {seen} server {real.Data.GetWorldTransform().Position.Z:0.000} shown {seen.Data.GetWorldTransform().Position.Z:0.000}; {State(seen)}"); if (way.Count > 4) way.Dequeue();
      if (off > 0.05 && _astray++ < 30) { Console.WriteLine($"ASTRAY {tick}: {seen} is shown {off:0.000} m from where the server had it"); if (off > 1000) { foreach (var l in way) Console.WriteLine(l); _tell[real] = 3; } } else if (_tell.TryGetValue(real, out int n) && n > 0) { _tell[real] = n - 1; Console.WriteLine(way.Last()); }
    }
    if (tick % 600 == 0) Console.WriteLine($"ASTRAY {tick}: {_astray} times in all");
  }

  /// How far each grid turns on the player's screen while it is out in a lane, from how it lay there first.
  readonly Dictionary<Entity, (Quaternion First, double Most, double Roll, double Aside, Vector3D From, int Steps)> _turned = new();
  void Turning(int tick) {
    foreach (DictionaryEntry pair in _link) {
      if (pair.Key is not Entity seen || pair.Value is not Entity real || !Lives(seen) || !Lives(real) || real.TryGet<CubeGridComponent>() == null) continue;
      WorldTransform at = seen.Data.GetWorldTransform(); if (at.Position.Length() < 3e6) { if (_turned.Remove(seen, out var t) && t.Steps > 60) Console.WriteLine($"TURN {tick}: {seen} turned {t.Most:0.0} degrees at most in the lane ({t.Roll:0.0} of it roll), {t.Aside:0.0} m aside, {t.Steps} steps"); continue; }
      if (Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_POSES") is { Length: > 0 }) { var q = at.Orientation; Console.WriteLine(FormattableString.Invariant($"POSE {tick} {seen.ToString()!.Split(' ')[0]} {at.Position.X:0.000} {at.Position.Y:0.000} {at.Position.Z:0.000} {q.X:0.00000} {q.Y:0.00000} {q.Z:0.00000} {q.W:0.00000}")); }
      if (!_turned.TryGetValue(seen, out var its)) its = (at.Orientation, 0, 0, 0, at.Position, 0);
      Quaternion d = Quaternion.Normalize(Quaternion.Inverse(its.First) * at.Orientation); double angle = 2 * Math.Acos(Math.Min(1, Math.Abs((double)d.W))) * 180 / Math.PI, roll = Math.Abs(2 * Math.Asin(Math.Clamp((double)d.Z, -1, 1)) * 180 / Math.PI);
      Vector3D way = at.Position - its.From, ahead = Vector3D.Transform(Vector3D.Forward, its.First); double aside = (way - ahead * Vector3D.Dot(way, ahead)).Length();
      _turned[seen] = its with { Most = Math.Max(its.Most, angle), Roll = Math.Max(its.Roll, roll), Aside = Math.Max(its.Aside, aside), Steps = its.Steps + 1 };
    }
  }

  /// Whoever stands aboard: where the player's half shows them on their ship, against where they stood on the server a step before.
  readonly Dictionary<Entity, (Vector3D Was, double Most, int Off, int Steps)> _aboard = new();
  void Aboard(int tick) {
    var grids = new List<(Entity Seen, Entity Real)>(); var people = new List<(Entity Seen, Entity Real)>();
    foreach (DictionaryEntry pair in _link) if (pair.Key is Entity a && pair.Value is Entity b && Lives(a) && Lives(b) && a.Data.Has<WorldTransform>() && b.Data.Has<WorldTransform>()) {
      if (b.TryGet<CubeGridComponent>() != null) grids.Add((a, b)); else if (b.TryGet<Keen.Game2.Simulation.WorldObjects.Characters.CharacterComponent>() != null) people.Add((a, b)); }
    foreach (var (seen, real) in people) {
      Vector3D On(Entity who, Entity ship) { var at = ship.Data.GetWorldTransform(); return Vector3D.Transform(who.Data.GetWorldTransform().Position - at.Position, Quaternion.Inverse(at.Orientation)); }
      var ship = grids.Where(g => On(real, g.Real).Length() < 60).OrderBy(g => On(real, g.Real).Length()).FirstOrDefault(); if (ship.Seen == null) { continue; }
      Vector3D now = On(real, ship.Real); bool known = _aboard.TryGetValue(real, out var its); double off = known ? Math.Min((On(seen, ship.Seen) - its.Was).Length(), (On(seen, ship.Seen) - now).Length()) : 0;
      if (off > 0.10 && its.Off < 12) Console.WriteLine($"ABOARD {tick}: {seen} is shown {off:0.000} m from where they stand");
      _aboard[real] = (now, Math.Max(its.Most, off), its.Off + (off > 0.10 ? 1 : 0), its.Steps + 1);
    }
    if (tick % 600 == 0) foreach (var (who, its) in _aboard.Where(a => Lives(a.Key))) Console.WriteLine($"ABOARD {tick}: {who} at most {its.Most:0.000} m, {its.Off} of {its.Steps} steps over 0.1 m");
  }

  public void Look(int tick) {
    Regions(tick);
    Count(tick); Turning(tick); if (tick > 300) Aboard(tick); Lanes(tick); if (tick > 300) Alone(tick);
    if (tick == 300 && Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_DRIVE0") is { Length: > 0 }) PlaceAll();
    bool any = false; Ships.Clear();
    foreach (DictionaryEntry pair in _link) { object its = pair.Key, there = pair.Value;
      if (its is not Entity seen || there is not Entity real || !Lives(seen) || !Lives(real)) continue;
      if (!real.Data.TryGet<MotionParent>(out var held) || !seen.Data.Has<WorldTransform>()) continue;
      var parent = Entity.TryGetFromDataEntity(new DEntityContext(_server.Scene, held.Parent)); if (parent == null || Seen(parent) is not { } shown) continue;
      if (!any) { any = true; Got(shown, tick); } Ships.Add(shown);
      WorldTransform at = seen.Data.GetWorldTransform(), on = shown.Data.GetWorldTransform(); Weigh(seen, true); Weigh(shown, false); WeighThere(real, parent);
      var lies = WorldTransform.GetRelativeTransform(real.Data.GetWorldTransform(), parent.Data.GetWorldTransform()); var drawn = WorldTransform.GetRelativeTransform(at, on);
      double off = (lies.Position - drawn.Position).Length(); _off.TryGetValue(real, out var was);
      string line = $"STEP {tick}: ship drawn {on.Position.X:0.000} {on.Position.Y:0.000} {on.Position.Z:0.000} server {parent.Data.GetWorldTransform().Position.Z:0.000}; other drawn {at.Position.Z:0.000} server {real.Data.GetWorldTransform().Position.Z:0.000}; off {off:0.000}; {State(shown)}; {State(seen)}; server epoch {held.Epoch}, body {(real.Data.TryGet<Keen.VRage.Physics.Data.RigidBodyData>(out var rb) ? rb.LinearVelocity.Length() : 0):0.0} m/s";
      if (!_steps.TryGetValue(real, out var few)) _steps[real] = few = new(); few.Enqueue(line); if (few.Count > 3) few.Dequeue();
      if (off > 0.05 && _shownSteps < 40) { _shownSteps++; _after = 2; foreach (var l in few) Console.WriteLine(l); few.Clear(); } else if (_after > 0) { _after--; Console.WriteLine(line); few.Clear(); }
      if (off > 0.05 != was.Off > 0.05 || Math.Abs(off - was.Off) > 0.5) {
        Console.WriteLine($"SCREEN tick {tick}: what is held to {parent} is drawn {off:0.000} m off (was {was.Off:0.000} for {tick - was.Since} steps)");
        _off[real] = (off, tick);
      }
      if (tick % 300 == 0 && Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_BODIES") is { Length: > 0 }) Console.WriteLine($"BODY {tick}: {seen} [{Body(seen)}] server [{Body(real)}] held to {shown} [{Body(shown)}] server [{Body(parent)}]");
      if (!_trace) continue;
      if (_last.TryGetValue(shown, out var last) && (on.Position - last).Length() > 1000) _tracing = tick + 30;
      _last[shown] = on.Position;
      if (tick < _tracing) Console.WriteLine($"TRACE {tick}: ship drawn {on.Position.Z:0.00} server {parent.Data.GetWorldTransform().Position.Z:0.00}; other drawn {at.Position.Z:0.00} server {real.Data.GetWorldTransform().Position.Z:0.00}; off {off:0.000}; {State(shown)}; {State(seen)}");
    }
  }

  readonly Dictionary<Entity, Queue<string>> _steps = new(); int _shownSteps, _after;
  void Count(int tick) {
    if (tick == 0) Console.WriteLine("PARTS " + string.Join(" ", _player.SessionComponents.Components.Select(c => c.GetType().Name.Replace("SessionComponent", ""))));
    if (tick % 300 != 0) return; int linked = 0, held = 0, matched = 0, hist = 0;
    foreach (DictionaryEntry pair in _link) { linked++; if (pair.Value is Entity real && Lives(real) && real.Data.TryGet<MotionParent>(out var h)) { held++; var p = Entity.TryGetFromDataEntity(new DEntityContext(_server.Scene, h.Parent)); if (p != null && Seen(p) != null) matched++; } if (pair.Key is Entity seen && Lives(seen) && seen.Data.Has<MotionHistory>()) hist++; }
    Console.WriteLine($"SEEN tick {tick}: {linked} copied, {hist} that move, {held} held to something, {matched} of them with both ends copied; {(_link.Count > 0 ? _link.Keys.Cast<object>().First().GetType().Name + " " + _link.Values.Cast<object>().First().GetType().Name : "")}");
  }

  /// What kind of body it has, and with whom it shares its motion. (Most of these the game keeps to itself.)
  static string Body(Entity e) => string.Join(" ", new[] { Has(e, "Data.DynamicTag") != null ? "moves" : "still", Has(e, "Data.KinematicTag") != null ? "led" : "", Has(e, "Data.TransformDriven") != null ? "placed" : "",
    Has(e, "Data.ActiveTag") != null ? "awake" : "asleep", Has(e, "Havok.MotionSharing.SharedMotionData") is { } with ? "shares " + with.GetType().GetField("GroupIndex").GetValue(with) : "alone", Has(e, "Havok.BodyProxy") is { } body ? "world " + World(body) : "no body" }.Where(x => x.Length > 0));
  static object Has(Entity e, string what) => typeof(PlayerScreen).GetMethod(nameof(Read), BindingFlags.NonPublic | BindingFlags.Static)!.MakeGenericMethod(typeof(Keen.VRage.Physics.IPhysics).Assembly.GetType("Keen.VRage.Physics." + what, true)!).Invoke(null, [e]);
  static object Read<T>(Entity e) where T : unmanaged => e.Data.TryGet<T>(out var data) ? data : null;
  static unsafe string World(object body) => ((nint)Pointer.Unbox(body.GetType().GetField("World").GetValue(body)) >> 4 & 0xfffff).ToString("x");

  string State(Entity seen) => seen.Data.TryGet<MotionHistory>(out var h) ? $"new {h.Newest.ServerTime.TotalSeconds:0.000} {h.Newest.Flags} epoch {h.Newest.ParentEpoch} before {h.Previous.ServerTime.TotalSeconds:0.000}" + (seen.Data.TryGet<MotionParent>(out var p) ? $" link {p.Epoch}" : "") : "no history";
  Entity Seen(Entity real) { foreach (DictionaryEntry pair in _link) if (ReferenceEquals(pair.Value, real)) return pair.Key as Entity; return null; }
  static bool Lives(Entity e) { try { return e.Data.Has<WorldTransform>(); } catch { return false; } }
}
