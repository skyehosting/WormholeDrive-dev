using System.Reflection;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.Physics;
using SE2Core;

namespace WormholeDrive.Game.Client;

/// <summary>
/// Ships docked to each other are one body to the game: how each sits on it is measured as they are joined, and kept from then on. This
/// takes them apart and has the game join them again, by its own means, so that it measures anew.
/// </summary>
internal sealed class SharedMotion
{
    private readonly Action<DEntity, bool> _part;
    private readonly Action<DEntity> _join;

    private SharedMotion(Action<DEntity, bool> part, Action<DEntity> join) => (_part, _join) = (part, join);

    /// <summary>None where the game has none, or has changed since.</summary>
    public static SharedMotion? Of(Session session)
    {
        try
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            IPhysics physics = session.Get<IPhysics>();
            object? Part(string name) => physics.GetType().GetProperty(name, any)?.GetValue(physics);
            if (Part("SharedMotion") is not { } groups || Part("ConstraintManager") is not { } joints)
                throw new MissingMemberException("the game keeps docked ships in another way now");
            return new SharedMotion(
                groups.GetType().GetMethod("RemoveFromGroup", any, [typeof(DEntity), typeof(bool)])!.CreateDelegate<Action<DEntity, bool>>(groups),
                joints.GetType().GetMethod("NotifyBodyMigrated", any, [typeof(DEntity)])!.CreateDelegate<Action<DEntity>>(joints));
        }
        catch (Exception ex)
        {
            Log.Write($"Docked ships can't be joined anew in this game: {ex.Message}");
            return null;
        }
    }

    /// <summary>From the next step of the world on it is a body of its own.</summary>
    public void Part(DEntity grid) => _part(grid, false);

    /// <summary>Joined with all it is still docked to: never with what has undocked meanwhile.</summary>
    public void Join(DEntity grid) => _join(grid);
}
