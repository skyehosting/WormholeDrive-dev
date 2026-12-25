using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using WormholeDrive.Game;

namespace WormholeDrive.SelfTest;

/// <summary>What holds ships and parts together: two connectors, or a rotor, hinge or piston with its top.</summary>
internal static class Joints
{
    /// <summary>Brings the other connector's ship before ours, face to face, and docks the two.</summary>
    public static IEnumerable<Step> Dock(Bench on, Placed ours, Placed theirs, double waits = 0.5, Action? meanwhile = null)
    {
        MechanicalBlockComponent here = ours.Get<MechanicalBlockComponent>(), there = theirs.Get<MechanicalBlockComponent>();
        yield return on.Wait(waits);
        WorldTransform face = here.GridSpaceUnitPivot * ours.Grid.Data.GetWorldTransform();
        var meets = new WorldTransform(face.Position, Quaternion.CreateFromForwardUp(-face.Orientation.GetForward(), face.Orientation.GetUp()));
        Matrix pivot = there.GridSpaceUnitPivot;
        void Meet()
        {
            theirs.Grid.Data.Teleport(Matrix.Invert(in pivot) * meets);
            theirs.Grid.Data.TryWrite(default(RigidBodyData));
            ours.Grid.Data.TryWrite(default(RigidBodyData));
        }
        double asked = 0;
        yield return on.Until("the two connectors dock", () =>
        {
            meanwhile?.Invoke();
            if (!here.IsConnected)
                Meet(); // (they are held there until they do: two loose ships push each other away)
            if (!here.IsConnected && on.Now - asked > 0.5)
            {
                asked = on.Now;
                ours.Get<ConnectorComponent>().RequestConnect();
            }
            return here.IsConnected;
        }, 8, () => $"{(pivotOf(there, theirs) - face.Position).Length():0.00} m between them");

        static Vector3D pivotOf(MechanicalBlockComponent block, Placed at) => (block.GridSpaceUnitPivot * at.Grid.Data.GetWorldTransform()).Position;
    }

    public static bool Docked(Placed connector) => connector.Get<MechanicalBlockComponent>().IsConnected;

    public static void Undock(Placed connector) => connector.Get<ConnectorComponent>().RequestDisconnect();

    /// <summary>Has the game put the top on a rotor, hinge or piston, and welds it whole.</summary>
    public static IEnumerable<Step> Top(Bench on, Placed under, string top, Action<Placed> done)
    {
        ToppedMechanicalBlockComponent joint = under.Get<ToppedMechanicalBlockComponent>();
        joint.RequestSpawnTop();
        yield return on.Until($"the {under.Kind.Name} gets its top", () => joint.ConnectedEntity is { } made && !made.Gone() && joint.IsConnected, 8);
        Entity head = joint.ConnectedEntity!, grid = head.Get<CubeBlockComponent>().Grid.Entity;
        on.Yard.Adopt(grid);
        head.Get<CubeBlockComponent>().ChangeBuildProgress(1);
        done(new Placed(BlockBook.Get(top), grid, Vector3I.Zero, IntegerOrientation.Identity));
    }

    /// <summary>How one grid sits against another.</summary>
    public static (Vector3D At, Quaternion Turned) Against(Entity one, Entity other)
    {
        WorldTransform a = one.Data.GetWorldTransform(), b = other.Data.GetWorldTransform();
        Quaternion back = Quaternion.Inverse(a.Orientation);
        return (Vector3D.Transform(b.Position - a.Position, back), back * b.Orientation);
    }

    /// <summary>By how much that has changed: metres and degrees.</summary>
    public static (double Metres, double Degrees) Changed((Vector3D At, Quaternion Turned) before, (Vector3D At, Quaternion Turned) now)
    {
        double turn = Math.Abs(Quaternion.Dot(before.Turned, now.Turned));
        return ((now.At - before.At).Length(), 2 * Math.Acos(Math.Min(1, turn)) * 180 / Math.PI);
    }
}
