using Keen.Game2.Simulation.GameSystems.Discoveries;

namespace WormholeDrive.SelfTest;

/// <summary>For the length of one question: the game takes every place of the world for discovered. Nothing is written into the player's own discoveries.</summary>
internal static class AllKnown
{
    [ThreadStatic]
    public static bool On;

    public static void AfterAsked(ref DiscoveryState __result)
    {
        if (On)
            __result = DiscoveryState.Discovered;
    }
}
