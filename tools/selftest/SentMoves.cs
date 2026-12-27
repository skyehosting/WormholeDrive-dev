using System.Reflection;
using HarmonyLib;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.Game.Multiplayer;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Multiplayer.Sessions;
using Keen.VRage.Physics.Data;

namespace WormholeDrive.SelfTest;

/// <summary>Writes down what the server tells players of how some ships move, step by step, while it is there.</summary>
internal sealed class SentMoves : IDisposable
{
    /// <param name="Time">The server's own time, in seconds.</param>
    internal readonly record struct Told(double Time, Entity One, Vector3D At, float Speed, bool Marked);

    private const string Mine = "wormholedrive.selftest.sentmoves";

    private static SentMoves? _now;

    private readonly HashSet<Entity> _of;
    private readonly List<Told> _told = [];
    private readonly Harmony _hook = new(Mine);

    public SentMoves(IEnumerable<Entity> of)
    {
        _of = [.. of];
        MethodInfo says = AccessTools.Method("Keen.Game2.Game.SessionComponents.ServerSessionComponent+ServerToClientDataSynchronizations:SyncMotionState")
            ?? throw new StopTest("the game tells players of moves in another way now");
        _now = this;
        _hook.Patch(says, prefix: new HarmonyMethod(typeof(SentMoves), nameof(Says)));
    }

    public IReadOnlyList<Told> All
    {
        get
        {
            lock (_told)
                return [.. _told];
        }
    }

    /// <summary>For each time it was moved, how many steps in a row one of them was marked as teleported.</summary>
    public IReadOnlyList<int> Marks(Entity one)
    {
        var rows = new List<int>();
        bool was = false;
        foreach (Told t in All.Where(t => t.One == one).OrderBy(t => t.Time))
        {
            if (t.Marked && !was)
                rows.Add(0);
            if (t.Marked)
                rows[^1]++;
            was = t.Marked;
        }
        return rows;
    }

    public void Dispose()
    {
        _hook.UnpatchAll(Mine);
        _now = null;
    }

    private static void Says(Entity entity, in WorldTransform transform, Optional<RigidBodyData> body, OptionalWritable<Teleported> teleported, IDataReplication replication)
    {
        if (_now is not { } to || !to._of.Contains(entity))
            return;
        lock (to._told)
            to._told.Add(new Told(replication.Time.TotalSeconds, entity, transform.Position, body.HasValue ? body.Value.LinearVelocity.Length() : 0, teleported.HasValue && teleported.Value.Value));
    }
}
