using System.Collections; using System.Reflection;
using Keen.Game2.Simulation.GameSystems.Discoveries; using Keen.Game2.Simulation.GameSystems.Player;
using Keen.Game2.Simulation.GameSystems.Identities; using Keen.Game2.Simulation.GameSystems.Ownership; using Keen.VRage.Multiplayer; using Keen.VRage.Core.Game.Components; using Keen.VRage.Core.Game.Systems; using Keen.VRage.DCS.Components;

/// The game tells a player of its stations only once they are connected, and nobody is connected here: its own code then fails, and with it the
/// whole world, as the self-test's engineer comes near one of them. So they are told here, the way the game does it for a player who joins.
sealed class Discovered(Session session) {
  const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
  readonly DiscoveriesServerSessionComponent _stations = session.Get<DiscoveriesServerSessionComponent>();
  readonly IPerPlayerData _players = session.Get<IPerPlayerData>();
  static readonly FieldInfo Providers = typeof(DiscoveriesServerSessionComponent).GetField("_providerEntities", Any)!;
  static readonly MethodInfo Tell = typeof(DiscoveriesServerSessionComponent).GetMethod("AddOrUpdateDiscoverableForPlayer", Any)!;

  public void TellAll() {
    foreach (var (who, known) in Unconnected())
      foreach (DictionaryEntry station in (IDictionary)Providers.GetValue(_stations)!)
        if (!Knows(known, (Entity)station.Value!)) Tell.Invoke(_stations, [default(ClientId), known, station.Value, station.Key]);
  }

  bool Connected(IdentityId who) => session.Get<IdentitiesSessionComponent>().TryGetClientFromIdentity(who).HasValue;
  IEnumerable<(IdentityId, DiscoveriesPlayerDataServer)> Unconnected() => _players.GetIdentityIds().Where(who => !Connected(who)).Select(who => (who, _players.GetPerPlayerData<DiscoveriesPlayerDataServer>(who))).ToList();

  static readonly FieldInfo Stations = Field(typeof(DiscoveriesPlayerDataServer), "_discoveries"); // (Not their states: those come back with a save, the stations only as a player joins.)
  static FieldInfo Field(Type type, string name) => type.GetField(name, Any) ?? Field(type.BaseType!, name);
  static bool Knows(DiscoveriesPlayerDataServer player, Entity station) => ((IDictionary)Stations.GetValue(player)!).Contains(station);
}
