using HarmonyLib;
using Keen.Game2.Simulation.GameSystems.Player;
using Keen.VRage.DCS.Accessors;
using SE2Core;
using WormholeDrive.Game;

namespace WormholeDrive.SelfTest;

/// <summary>
/// Hooks the self-test into the game. All of it is in tools/selftest and is only compiled in with -p:SelfTest=true: the plugin itself
/// knows nothing of it.
/// </summary>
[FeatureDeclarations]
internal static class SelfTestFeature
{
    private const string CameraType = "Keen.Game2.Client.GameSystems.CameraSystems.CameraComponent";
    public const string ShakeType = "Keen.Game2.Client.GameSystems.CameraSystems.CameraShakeComponent";
    private static Director? _director;

    public static void Declare()
    {
        Feature.Define("Self-test (never in a release)", f =>
        {
            f.Postfix(typeof(Session), "Update", typeof(SelfTestFeature), nameof(AfterSessionUpdate));
            f.Prefix(typeof(Session), "MarkEntityForClose", typeof(SelfTestFeature), nameof(BeforeTaken), [typeof(DEntity), typeof(bool)]);
            f.Prefix(typeof(Session), "MarkEntityForClose", typeof(SelfTestFeature), nameof(BeforeTakenWhole), [typeof(Entity), typeof(bool)]);
            f.Postfix(typeof(GameModeSessionComponent), "Serialize", typeof(InSurvival), nameof(InSurvival.AfterSerialize));
        });
        Feature.Define("Self-test keys (never in a release)", f => f.Postfix(typeof(Game.Server.Travellers), "Thrusting", typeof(Throttle), nameof(Throttle.AfterAsked)));
        Feature.Define("Self-test jumps (never in a release)", f =>
        {
            f.Postfix(typeof(Game.Server.DockedMove), "Queue", typeof(JumpMoment), nameof(JumpMoment.AfterAsked));
            f.Postfix(typeof(Game.Server.DockedMove), "Apply", typeof(JumpMoment), nameof(JumpMoment.AfterMoved));
        });
        Feature.Define("Self-test discoveries (never in a release)", f =>
            f.Postfix(typeof(Keen.Game2.Simulation.GameSystems.Discoveries.DiscoveriesServerSessionComponent), "GetDiscoveryStateFor", typeof(AllKnown), nameof(AllKnown.AfterAsked)));
        Feature.Define("Self-test players (never in a release)", f =>
        {
            Type players = typeof(Keen.Game2.Simulation.GameSystems.Identities.IdentitiesSessionComponent);
            f.Postfix(players, "TryGetClientFromEntity", typeof(MadeUp), nameof(MadeUp.AfterClientOf));
            f.Postfix(players, "GetClientIds", typeof(MadeUp), nameof(MadeUp.AfterClients));
            f.Prefix(players, "GetIdentityFromClient", typeof(MadeUp), nameof(MadeUp.BeforeIdentityOf));
            f.Postfix(players, "GetPlayerIdentityIds", typeof(MadeUp), nameof(MadeUp.AfterPlayers));
            f.Postfix(players, "IsPlayerIdentity", typeof(MadeUp), nameof(MadeUp.AfterIsPlayer));
            f.Postfix(typeof(Game.Server.Factions), "Together", typeof(MadeUp), nameof(MadeUp.AfterTogether));
            f.Prefix(typeof(Game.Server.ServerNews), "Send", typeof(MadeUp), nameof(MadeUp.BeforeSent));
        });
        // (On its own: where there is no screen, the tests go on without pictures.)
        _pictures = Feature.Define("Self-test pictures (never in a release)", f =>
        {
            f.Prefix(CameraType, "Update", typeof(SelfTestFeature), nameof(BeforeCamera));
            f.Postfix(CameraType, "Update", typeof(SelfTestFeature), nameof(AfterCamera));
            f.NeedMethod(CameraType, "SetNextTransitionNonSmooth");
        });
        GaugeFeature = Feature.Define("Self-test gauges (never in a release)", f =>
        {
            f.Postfix(ShakeType, "Shake", typeof(Gauges), nameof(Gauges.AfterShake));
            f.Postfix("WormholeDrive.Game.Client.WormholeClient", "Darken", typeof(Gauges), nameof(Gauges.AfterDarken));
            f.Postfix("WormholeDrive.Game.Client.ScreenEffects", "Bump", typeof(Gauges), nameof(Gauges.AfterBump));
            f.Postfix("WormholeDrive.Game.Client.ShipLights", "Stutter", typeof(Gauges), nameof(Gauges.AfterStutter));
            f.Postfix("WormholeDrive.Game.Client.ShipLights", "Tick", typeof(Gauges), nameof(Gauges.AfterLights));
            f.Postfix(typeof(Rules.Wake), "Of", typeof(Gauges), nameof(Gauges.AfterRings));
            f.Postfix(typeof(Rules.CorePressure), "Move", typeof(Gauges), nameof(Gauges.AfterPressed));
            f.Postfix(typeof(Rules.PlateHold), "Move", typeof(Gauges), nameof(Gauges.AfterPlate));
        });
    }

    private static Feature? _pictures;
    /// <summary>What reads the numbers off a player's picture (<see cref="Gauges"/>).</summary>
    public static Feature? GaugeFeature { get; private set; }

    // (Last both times: the plugin's own view lock has had its say before, and its effects are drawn from the camera's place after.)
    [HarmonyPriority(Priority.Last)]
    public static void BeforeCamera(object __instance) => _pictures!.Run(() => Darkroom.Before(__instance));

    [HarmonyPriority(Priority.Last)]
    public static void AfterCamera(object __instance) => _pictures!.Run(() => Darkroom.After(__instance));

    /// <summary>Notes who takes a ship or station of the tests out of the world, but for the tests themselves.</summary>
    public static void BeforeTaken(Session __instance, DEntity entity)
    {
        if (_director is { } ours && ours.World == __instance) // (the player's side of the game runs on a thread of its own)
            ours.Taken(entity);
    }

    public static void BeforeTakenWhole(Session __instance, Entity entity) => BeforeTaken(__instance, entity.DEntity);

    private static bool Simulates(Session world) => world.ExternalServices.TryGet<Keen.Game2.Simulation.GameSystems.EntityConfigurators.ServerInfoProvider>()?.IsServer == true;

    public static void AfterSessionUpdate(Session __instance, bool doEntityLifetimeUpdates)
    {
        try
        {
            if (!doEntityLifetimeUpdates) // (paused: no test may time out meanwhile)
                return;
            bool server = Simulates(__instance);
            PortWatch.AfterStep(__instance, server);
            if (!server)
                return;
            if (_director?.World != __instance)
                _director = new Director(__instance);
            _director.Tick();
        }
        catch (Exception ex)
        {
            Log.Write($"Self-test: {ex}");
        }
    }
}
