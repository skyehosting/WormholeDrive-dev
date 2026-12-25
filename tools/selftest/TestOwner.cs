using Keen.VRage.Core.Game.Components;
using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.GameSystems.Player;

namespace WormholeDrive.SelfTest;

/// <summary>Whose the test's stations and ships are: the player's, if they are in survival. Else somebody's who is, so that ice, fuel and power really are used up.</summary>
internal static class TestOwner
{
    public static IdentityId In(Session world, out string who)
    {
        var people = world.Get<IdentitiesSessionComponent>();
        var mode = world.Get<IGameMode>();
        if (people.TryGetDefaultPlayerIdentity() is { } player && !mode.IsCreative(player))
        {
            who = "The blocks are the player's, who is in survival.";
            return player;
        }
        IdentityId other = people.AllocateIdentity();
        who = mode.IsCreative(other) ? "This whole world is in creative: nothing is used up in it, so tests of ice, fuel and power will fail here."
            : "The player is in creative: the blocks belong to a made-up engineer in survival.";
        return other;
    }
}
