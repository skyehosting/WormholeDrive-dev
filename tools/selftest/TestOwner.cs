using Keen.VRage.Core.Game.Components;
using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.GameSystems.Player;

namespace WormholeDrive.SelfTest;

/// <summary>Whose the test's stations and ships are: the player's, unless they have creative for themselves. Else somebody's who is, so that ice, fuel and power really are used up.</summary>
internal static class TestOwner
{
    public static IdentityId In(Session world, out string who)
    {
        var people = world.Get<IdentitiesSessionComponent>();
        var mode = world.Get<GameModeSessionComponent>();
        if (people.TryGetDefaultPlayerIdentity() is { } player && !mode.IsPersonalCreative(player))
        {
            who = "The blocks are the player's.";
            return player;
        }
        who = "The player has creative for themselves: the blocks belong to a made-up engineer in survival.";
        return people.AllocateIdentity();
    }
}
