using System.Reflection;
using Keen.VRage.Core; using Keen.VRage.Game.Multiplayer; using Keen.VRage.Library.Mathematics;

/// Lets what the server says of one thing's jump reach the player's half some steps after that of the others that jump with it, as it can in a full
/// world, where the place of each is sent for itself. WORMHOLE_TESTWORLD_LATE: "first:2" (the first asked for is 2 steps late) or "others:1".
static unsafe class LateState {
  static bool _first; static int _steps; static readonly Dictionary<nint, int> _held = new(); static readonly Dictionary<TimeSpan, nint> _led = new();

  public static void Install() {
    if (Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_LATE")?.Split(':') is not [var whose, var steps]) return;
    (_first, _steps) = (whose == "first", int.Parse(steps));
    Assembly patcher = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "0Harmony");
    Type harmony = patcher.GetType("HarmonyLib.Harmony", true);
    object prefix = Activator.CreateInstance(patcher.GetType("HarmonyLib.HarmonyMethod", true), typeof(LateState).GetMethod(nameof(Before)));
    MethodInfo patch = harmony.GetMethods().First(m => m.Name == "Patch");
    var all = new object[patch.GetParameters().Length]; all[1] = prefix;
    all[0] = typeof(MotionHistory).Assembly.GetType("Keen.VRage.Game.Multiplayer.MotionStateApplicationSystem", true).GetMethod("RecordMotionState");
    patch.Invoke(Activator.CreateInstance(harmony, "testworld.late"), all); Console.WriteLine($"LATE: {whose} {_steps} steps");
  }

  public static bool Before(in EntityMotionState state, ref MotionHistory history) {
    if (history.Newest.ServerTime == TimeSpan.Zero || Vector3D.Distance(history.Newest.Transform.Position, state.Transform.Position) < 1000) return true;
    fixed (MotionHistory* at = &history) lock (_held) {
      nint it = (nint)at;
      if (!_held.TryGetValue(it, out int n)) {
        bool leads = !_led.ContainsKey(state.ServerTime); if (leads) _led[state.ServerTime] = it;
        if (leads != _first) return true;
      }
      if (n < _steps) { _held[it] = n + 1; Console.WriteLine($"LATE: one of the jumpers waits a step ({n + 1}), flags {state.Flags}"); return false; }
      _held.Remove(it); return true;
    }
  }
}
