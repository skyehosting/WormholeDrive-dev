using System.Reflection;
using Keen.Game2.Simulation.GameSystems.Identities; using Keen.Game2.Simulation.GameSystems.Ownership; using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.VRage.Core.Game.Components; using Keen.VRage.Core.Game.Systems; using Keen.VRage.DCS.Components; using Keen.VRage.Multiplayer;

/// Nobody is connected to this world, so whatever the plugin does for a player at a panel would find none. With WORMHOLE_TESTWORLD_SOMEBODY=1 the
/// self-test's engineer counts as one who plays, for the plugin only. What it sends them is kept here instead of sent.
static class Somebody {
  const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
  const int First = 7701; static int _told; // (each owner of a body is a player of their own: the made-up player of a test as well)

  public static void Install() {
    if (Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_SOMEBODY") != "1") return;
    LateOrder.Put(typeof(IdentitiesSessionComponent).GetMethod("TryGetClientFromEntity", Any), nameof(TryGetClientFromEntity), 2, typeof(Somebody));
    Type news = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("WormholeDrive.Game.Server.ServerNews")).First(t => t != null); LateOrder.Put(news.GetMethod("Send", Any), nameof(Send), 1, typeof(Somebody));
    Console.WriteLine("SOMEBODY: the engineer counts as one who plays");
  }

  static bool Ours() => new System.Diagnostics.StackTrace(2, false).GetFrames().Take(6).Any(f => f.GetMethod()?.DeclaringType?.Assembly.GetName().Name == "WormholeDrive");
  static readonly FieldInfo Known = typeof(IdentitiesSessionComponent).GetField("_clientIds", Any)!;
  static void TryGetClientFromEntity(IdentitiesSessionComponent __instance, Entity entity, ref ClientId? __result) {
    if (__result != null || entity.TryGet<CharacterComponent>() == null || !Ours() || entity.TryGet<OwnershipComponent>()?.Owner is not { } who || who == default) return;
    var known = (System.Collections.IDictionary)Known.GetValue(__instance)!; int n = First; while (known.Contains(new ClientId(n)) && !who.Equals(known[new ClientId(n)])) n++;
    known[new ClientId(n)] = who; __result = new ClientId(n); }
  static bool Send(ClientId __0, string __1) { if (__0.Id < First) return true; if (_told++ < 5) Console.WriteLine($"TOLD: {__1[..Math.Min(200, __1.Length)]}"); return false; }
}
