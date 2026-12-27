using System.Reflection;

/// What SE2 Online changes in the game's physics and in how a player's half plays what moves, without the rest of it (no network, no Steam): from a
/// copy of its file, for a trial of both together. WORMHOLE_TESTWORLD_ONLINE names which of its parts, WORMHOLE_TESTWORLD_ONLINEDLL the copy.
static class OnlineParts {
  public static void Install() {
    if (Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_ONLINE") is not { Length: > 0 } parts || Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_ONLINEDLL") is not { Length: > 0 } dll) return;
    Assembly patcher = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "0Harmony");
    AppDomain.CurrentDomain.AssemblyResolve += (_, e) => new AssemblyName(e.Name).Name == "0Harmony" ? patcher : null;
    var theirs = Assembly.LoadFrom(dll); object harmony = Activator.CreateInstance(patcher.GetType("HarmonyLib.Harmony", true)!, "testworld.online");
    foreach (string part in parts.Split(',')) {
      try { theirs.GetType("Y51_SE2Online.KeenNetcode." + part, true)!.GetMethod("Install", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!.Invoke(null, [harmony]); Console.WriteLine($"ONLINE: {part} is in"); }
      catch (Exception e) { Console.WriteLine($"ONLINE: {part} is not in: {e.GetBaseException()}".Split('\n')[0]); }
    }
  }
}
