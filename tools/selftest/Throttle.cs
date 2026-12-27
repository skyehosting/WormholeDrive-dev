using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>A key that is held down at the controls of a ship: the game takes that from a keyboard only, so the plugin is told of it where it asks.</summary>
internal static class Throttle
{
    /// <summary>The ship whose pilot pushes on.</summary>
    public static volatile Entity? Held;

    public static void AfterAsked(Travellers __instance, ref bool __result) => __result |= Held is { } ship && __instance.Members.Contains(ship);
}
