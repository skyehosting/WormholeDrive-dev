using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using WormholeDrive.Game.Client;

namespace WormholeDrive.SelfTest;

/// <summary>The warning before the back of a wormhole, as the player has it on their screen. Kept apart, since a server never loads the game's client code.</summary>
internal static class WarningSeen
{
    private static readonly FieldInfo Running = AccessTools.Field(typeof(WormholeClient), "Running"), Warning = AccessTools.Field(typeof(WormholeClient), "_backWarning");

    public static (bool On, double Metres, bool Shown) Now(Session session) =>
        ((ConditionalWeakTable<Session, WormholeClient>)Running.GetValue(null)!).TryGetValue(session, out WormholeClient? ours) && Warning.GetValue(ours) is BackWarning warning ? warning.Now : default;
}
