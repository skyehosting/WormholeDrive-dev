using System.Reflection; using System.Runtime.CompilerServices; using System.Runtime.InteropServices; using System.Runtime.Loader;
[assembly: IgnoresAccessChecksTo("VRage.Library")]
[assembly: IgnoresAccessChecksTo("VRage.Core")]
[assembly: IgnoresAccessChecksTo("VRage.Core.Game")]
[assembly: IgnoresAccessChecksTo("Game2.Simulation")]
[assembly: IgnoresAccessChecksTo("Game2.Game")]
[assembly: IgnoresAccessChecksTo("VRage.Multiplayer")]
[assembly: IgnoresAccessChecksTo("VRage.Game")]
[assembly: IgnoresAccessChecksTo("VRage.DCS")]
[assembly: IgnoresAccessChecksTo("VRage.Physics")]
namespace System.Runtime.CompilerServices { [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)] class IgnoresAccessChecksToAttribute : Attribute { public IgnoresAccessChecksToAttribute(string n) { } } }

/// A world of the game with no window, no Steam and no player, in a throwaway data folder: here the self-test is tried before it ever runs in
/// somebody's game. testworld <data folder> <plugin dll> <seconds of game time at most>
static class Entry {
  public const string G = @"C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers2\Game2";
  static int Main(string[] a) {
    Environment.SetEnvironmentVariable("PATH", G + ";" + Environment.GetEnvironmentVariable("PATH"));
    AssemblyLoadContext.Default.Resolving += (c, n) => { var p = Path.Combine(G, n.Name + ".dll"); return File.Exists(p) ? c.LoadFromAssemblyPath(p) : null; };
    AssemblyLoadContext.Default.ResolvingUnmanagedDll += (asm, n) => { foreach (var x in new[] { n, n + ".dll" }) { var p = Path.Combine(G, x); if (File.Exists(p)) return NativeLibrary.Load(p); } return IntPtr.Zero; };
    try { return TestWorld.Run(a); } catch (Exception e) { Console.WriteLine("FATAL " + e); return 99; }
  }
}
