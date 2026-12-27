using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Keen.Game2.Client.GameSystems.PlayerControl;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game;
using WormholeDrive.Game.Client;

namespace WormholeDrive.SelfTest;

/// <summary>What the player has on their screen: their own body, and where the plugin has ships drawn. Kept apart, since a server never loads the game's client code.</summary>
internal sealed class OwnScreen(Session session)
{
    private static readonly FieldInfo Running = AccessTools.Field(typeof(WormholeClient), "Running"), Places = AccessTools.Field(typeof(WormholeClient), "_places");

    public Entity? Person => session.Get<ClientPlayersSessionComponent>()?.LocalPlayerController?.GetTopObservableEntity() is { } own && !own.Gone() ? own : null;

    /// <summary>Where something is drawn in this picture: where it is, or where the plugin has it fly on.</summary>
    public WorldTransform? Drawn(Entity one)
    {
        if (((ConditionalWeakTable<Session, WormholeClient>)Running.GetValue(null)!).TryGetValue(session, out WormholeClient? ours) && Places.GetValue(ours) is DrawnPlaces places)
            return places.Of(one, out WorldTransform at) ? at : null;
        return one.Data.TryGet(out WorldTransform itself) ? itself : null;
    }
}
