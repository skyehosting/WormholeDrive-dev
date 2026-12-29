using System.Collections.Immutable; using System.Reflection;
using Keen.Game2.Game.GameComponents; using Keen.Game2.Game.SessionComponents; using Keen.Game2.Simulation.RuntimeSystems.CoreScenes;
using Keen.VRage.Core; using Keen.VRage.Core.Game.Systems; using Keen.VRage.DCS.Builders; using Keen.VRage.DCS.Components; using Keen.VRage.DCS.Definitions; using Keen.VRage.Library.Definitions; using Keen.VRage.Library.Utils; using Keen.VRage.Core.Game.Definitions; using Keen.VRage.Multiplayer.Data; using Keen.Game2.Simulation.RuntimeSystems.Saves; using Keen.VRage.DCS.ObjectBuilders; using Keen.VRage.Core.Game.Components; using Keen.Game2.Simulation.GameSystems.Player;
using Keen.Game2.Client.GameSystems.PlayerControl; using Keen.Game2.Simulation.GameSystems.Identities; using Keen.Game2.Simulation.GameSystems.Factions; using Keen.VRage.Multiplayer; using Keen.VRage.Multiplayer.ClientServerInfo; using Keen.VRage.Multiplayer.Replications; using Keen.VRage.Multiplayer.Replications.InProcess; using Keen.VRage.Multiplayer.Transport.InProcess;

/// The player's half of a game played alone, joined to the server's half as the game joins them (GameAppComponent.BuildAndRunLocalGame), but blind:
/// what draws, sounds or shows menus is left out of everything that is copied to it. What is left is what the player's game knows of the world:
/// where things are, how they move, and what is fast to what.
static class PlayerSide {
  const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

  /// Whether the server works on a thread of its own beside the player's half, as it does in the game.
  public static bool SideBySide => Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_PLAYER") != "2";
  public static bool Wanted => Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_PLAYER") is { Length: > 0 };

  public static void Join(ref EntityBuilder server) {
    server.WithComponent<InProcessSessionComponentPairingCoreComponent>(); server.WithComponent<InProcessReplicationPairingCoreComponent>(); server.WithComponent<InProcessClientProviderCoreComponent>();
    server.WithComponent<InProcessTransportCoreComponent>(new InProcessTransportCoreComponentObjectBuilder { PeersTickInParallel = SideBySide });
  }

  public static EntityBuilder Build(GameCoreScene scene) {
    EntityBuilder client = scene.Dynamic();
    client.WithComponent<Clock>(); client.WithComponent<ReplicationClientCoreComponent>(); client.WithComponent<PlayerParts>();
    GameWorldBuilder.CreateBaseGame(ref client, isServer: false).SessionBuilderInspector = session => LeaveOut(session);
    return client;
  }

  /// Parts of the player's session that lean on menus, sounds or a screen: with those gone, they cannot be there either.
  static readonly HashSet<string> Out = ["Keen.Game2.Game.SessionComponents.SaveNotificationsSessionComponent"];
  static void LeaveOut(SessionBuilder session) {
    var parts = session.SessionComponents.Components; var keep = parts.Where(c => !Out.Contains(EntityBuilder.ResolveComponent(c).ComponentType.FullName)).ToList();
    Console.WriteLine($"the player's session: {parts.Count} parts, {parts.Count - keep.Count} left out"); parts.Clear(); parts.AddRange(keep);
  }

  /// Everything the server copies to a player is built from these: only what is not for eyes, ears and hands stays in them.
  public static void Blind() {
    var infos = Singleton<DefinitionManager>.Instance; int left = 0, gone = 0;
    var theirs = infos.GetDefinitionsOfType<EntityCompositeDefinition>().Where(c => c.Types.Any(Shows)).ToList();
    var kept = new Dictionary<EntityCompositeDefinition, int[]>(ReferenceEqualityComparer.Instance);
    foreach (var composite in theirs) {
      var keep = kept[composite] = Enumerable.Range(0, composite.Types.Length).Where(i => !Shows(composite.Types[i])).ToArray();
      gone += composite.Types.Length - keep.Length; left += keep.Length;
      Set(composite, "Definitions", keep.Select(i => composite.Definitions[i]).ToImmutableArray()); Set(composite, "Tags", keep.Select(i => composite.Tags[i]).ToImmutableArray());
      Set(composite, "Ids", keep.Select(i => composite.Ids[i]).ToImmutableArray()); Set(composite, "Types", keep.Select(i => composite.Types[i]).ToImmutableArray());
      typeof(EntityCompositeDefinition).GetField("_tagIndex", Any)!.SetValue(composite, null);
      ((System.Collections.IDictionary)typeof(EntityCompositeDefinition).GetField("_componentIndices", Any)!.GetValue(composite)!).Clear();
    }
    var done = new HashSet<EntityObjectBuilder>(ReferenceEqualityComparer.Instance);
    foreach (var prefab in infos.GetDefinitionsOfType<PrefabDefinition>()) Below((EntityObjectBuilder)typeof(PrefabDefinition).GetField("_entity", Any)!.GetValue(prefab)!, kept, done);
    Check("at once");
    Console.WriteLine($"the player's half is blind: {gone} parts left out, {left} kept; {Odd[0]} empty, {Odd[1]} odd");
  }

  /// The list of what is copied to what was made while the world's data loaded, before the parts were left out: it is made again.
  public static void Again(GameCoreScene scene) {
    var copies = scene.Single<Keen.VRage.Multiplayer.Replications.ReplicationCoreComponent>();
    var made = new Keen.VRage.Multiplayer.Replications.InProcess.ReplicationStrategy(Singleton<DefinitionManager>.Instance.GetDefinitionsOfType<PrefabBindingDefinition>().ToImmutableArray(), out var theirs);
    var kind = copies.GetType(); kind.GetProperty("ReplicationStrategy", Any)!.SetValue(copies, made);
    var set = kind.GetProperty("ClientEntityCompositeDefinitions", Any)!; set.SetValue(copies, Activator.CreateInstance(set.PropertyType, theirs));
  }

  public static void Check(string when) {
    int shown = 0, all = 0, bad = 0; var infos = Singleton<DefinitionManager>.Instance;
    foreach (var b in infos.GetDefinitionsOfType<PrefabBindingDefinition>()) {
      if (!infos.TryGetDefinition(b.ClientPrefab, out PrefabDefinition prefab) || !infos.TryGetDefinition(b.ServerComposite, out EntityCompositeDefinition server)) continue;
      var made = prefab.Get(); all++; if (made.Definition.Types.Any(Shows)) bad++;
      for (int i = 0; i < server.Tags.Length; i++) {
        int at = made.Definition.TryGetIndexOf(server.Tags[i].AsSpan(), out _);
        if (at >= made.ObjectBuilders.Count && shown++ < 5) Console.WriteLine($"BAD {when} {prefab.DebugName}: {server.Types[i].Name} at {at} of {made.ObjectBuilders.Count}, composite {made.Definition.Types.Length}");
      }
    }
    Console.WriteLine($"CHECK {when}: {all} pairs, {bad} still with parts to show, {shown} wrong");
  }

  /// An entity as it is written down, and everything that hangs on it.
  static void Below(EntityObjectBuilder entity, Dictionary<EntityCompositeDefinition, int[]> kept, HashSet<EntityObjectBuilder> done) {
    if (entity == null || !done.Add(entity)) return;
    if (entity.Definition != null && kept.TryGetValue(entity.Definition, out var keep)) Shorten(entity, keep);
    if (entity.ObjectBuilders != null) foreach (object part in entity.ObjectBuilders.Values) if (part is HierarchyComponentObjectBuilder { Children: { } below }) foreach (var child in below.Values) Below(child, kept, done);
  }

  /// What each part begins with lies beside it, in the same order.
  static readonly int[] Odd = new int[2];
  static void Shorten(EntityObjectBuilder entity, int[] keep) {
    if (entity.ObjectBuilders is not { Count: > 0 } all) { Odd[0]++; return; }
    int before = all.Count;
    for (int i = all.Count - 1; i >= 0; i--) if (!keep.Contains(i)) all.RemoveAt(i);
    if (all.Count != keep.Length && Odd[1]++ < 3) Console.WriteLine($"ODD {before} -> {all.Count}, wanted {keep.Length}");
  }

  static void Set(EntityCompositeDefinition composite, string name, object value) => typeof(EntityCompositeDefinition).GetProperty(name)!.GetSetMethod(true)!.Invoke(composite, [value]);
  /// These show nothing: a door is solid as this one of its parts says it stands.
  static readonly HashSet<string> Needed = ["DoorClientComponent"];
  static bool Shows(Type part) => !Needed.Contains(part.Name) && part.Assembly.GetName().Name is { } name && (name.EndsWith("Client") || name.StartsWith("VRage.Render") || name.StartsWith("VRage.UI") || name.StartsWith("VRage.Audio"));
}

/// Who the player is, as the game's own player session has it (ClientPlayersCoreComponent).
public sealed partial class PlayerParts : CoreSceneComponent, ISessionConfigurator, IServerDataProvider {
  /// What the player's session begins with is what the server's has at that moment (SessionGameComponent).
  Keen.VRage.Library.Threading.Task IServerDataProvider.PullDataFromServerAsync(SessionBuilder session) {
    SessionComponentsSnapshot.Capture(Scene.GameServer.Get<WorldSessionComponent>().OwnedSession, (_, _) => false, null).Apply(ref session.SessionComponents); return default;
  }

  void ISessionConfigurator.ConfigureSession(SessionBuilder session) {
    Keen.VRage.Voxels.Components.VoxelComponents.InitializeVoxelsSession(session); var parts = session.SessionComponents;
    parts.WithComponent((ComponentType: typeof(ClientPlayersSessionComponent), ObjectBuilder: new IdentitiesSessionObjectBuilder()));
    parts.WithComponent<InProcessPerPlayerDataClientSessionComponent>();
    parts.WithComponent<FactionsSessionComponent>(new FactionsSessionComponentObjectBuilder());
  }
}
