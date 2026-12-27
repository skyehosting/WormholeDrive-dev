using System.Reflection;
using Keen.VRage.Core.Game.Systems; using Keen.VRage.Physics;

/// The game leaves open whether ships that move as one get their common motion before or after they are moved to another region of the physics: that
/// hangs on which other jobs a half of the game has. Here it always comes before. WORMHOLE_TESTWORLD_ORDER=late lets it come after, on the player's
/// half ("late-both": on both), as in the real game, where the player's half draws and sounds as well. WORMHOLE_TESTWORLD_SEED=<number> shuffles all
/// that the game leaves open: a player's game has the order of seed 0 for the jobs it happens to have, and one more plugin can change it.
static class LateOrder {
  const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
  static bool _both; static PropertyInfo _shared; static MethodInfo _process;

  public static void Install() {
    if (int.TryParse(Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_SEED"), out _seed)) Shuffle();
    if (Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_ORDER") is not { Length: > 0 } order) return;
    _both = order == "late-both";
    Assembly havok = typeof(IPhysics).Assembly; Type shared = havok.GetType("Keen.VRage.Physics.Havok.MotionSharing.MultiEntitySharedMotionSessionComponent", true);
    _shared = havok.GetType("Keen.VRage.Physics.Havok.HavokSessionComponent", true).GetProperty("SharedMotion", Any); _process = shared.GetMethods(Any).First(m => m.Name == "ProcessSharedMotionTypeChanges" && m.IsStatic);
    Put(_process, nameof(InTurn), 1);
    Put(havok.GetType("Keen.VRage.Physics.Havok.WorldManager.HavokLargeWorldManager", true).GetMethods(Any).First(m => m.Name == "MigrateConstraints" && m.IsStatic), nameof(Moved), 2);
    Console.WriteLine($"ORDER: {order}, {(_shared == null ? "no shared motion found" : "in")}");
  }

  static int _seed;
  static void Shuffle() {
    Put(typeof(Keen.VRage.DCS.Builders.SceneBuilder).GetMethods(Any).First(m => m.Name == "SortJobs" && m.GetParameters().Length > 0), nameof(Seeded), 1); Console.WriteLine($"ORDER: seed {_seed}");
  }
  static void Seeded(ref int seed) => seed = _seed;
  public static void Put(MethodBase on, string name, int slot, Type from = null) {
    Assembly patcher = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "0Harmony"); Type harmony = patcher.GetType("HarmonyLib.Harmony", true);
    MethodInfo patch = harmony.GetMethods().First(m => m.Name == "Patch"); var all = new object[patch.GetParameters().Length]; all[0] = on;
    all[slot] = Activator.CreateInstance(patcher.GetType("HarmonyLib.HarmonyMethod", true), (from ?? typeof(LateOrder)).GetMethod(name, Any)); patch.Invoke(Activator.CreateInstance(harmony, "testworld.order"), all);
  }

  static bool Late(object its) => _both || ((Session)its.GetType().GetProperty("Session", Any).GetValue(its)).Scene.DebugName == "Client";
  [ThreadStatic] static bool _asked;
  static bool InTurn(object session) => _asked || !Late(session);
  static void Moved(object session) { if (_shared.GetValue(session) is not { } its || !Late(its)) return; _asked = true; try { _process.Invoke(null, [its]); } finally { _asked = false; } }
}
