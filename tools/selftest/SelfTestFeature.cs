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
        // (On its own: where there is no screen, the tests go on without pictures.)
        _pictures = Feature.Define("Self-test pictures (never in a release)", f =>
        {
            f.Prefix(CameraType, "Update", typeof(SelfTestFeature), nameof(BeforeCamera));
            f.Postfix(CameraType, "Update", typeof(SelfTestFeature), nameof(AfterCamera));
            f.NeedMethod(CameraType, "SetNextTransitionNonSmooth");
        });
    }

    private static Feature? _pictures;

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
            if (!doEntityLifetimeUpdates || !Simulates(__instance)) // (paused: no test may time out meanwhile)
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
