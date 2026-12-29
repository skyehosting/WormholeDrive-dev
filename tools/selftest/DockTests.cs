using Keen.VRage.Library.Mathematics;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.CoreData;
using Keen.VRage.Physics.Data;
using WormholeDrive.Game;
using WormholeDrive.Game.Server;
using WormholeDrive.Rules;

namespace WormholeDrive.SelfTest;

/// <summary>A ship and what is docked to it, through the tunnel as one.</summary>
internal static class DockTests
{
    public static IEnumerable<TestCase> All =>
    [
        new([116], "A docked ship comes out exactly where it sat", on => Through(on, heavy: false)),
        new([116], "A heavy ship docked to one side comes along and doesn't turn the ship", on => Through(on, heavy: true)),
        new([122], "Undocking inside the tunnel loses neither ship", UndockInside),
        new([122], "Undocking right before the jump into the tunnel and in its step loses neither ship", on => UndockAsTheyJump(on, goingIn: true, moved: false)),
        new([122], "Undocking right after the jump into the tunnel and in its step loses neither ship", on => UndockAsTheyJump(on, goingIn: true, moved: true)),
        new([122], "Undocking right before the jump out of the tunnel and in its step loses neither ship", on => UndockAsTheyJump(on, goingIn: false, moved: false)),
        new([122], "Undocking right after the jump out of the tunnel and in its step loses neither ship", on => UndockAsTheyJump(on, goingIn: false, moved: true)),
        new([125], "Docked ships through the red tunnel", RedTunnel),
        new([123], "Shutting the tunnel with a ship docked drops both out, still docked", ShutWithDocked),
    ];

    /// <summary>The two, with a wormhole open before them.</summary>
    private static IEnumerable<Step> Docked(Bench on, bool heavy, double km, Action<Coupled> done, bool backwards = false)
    {
        Coupled ships = null!;
        foreach (Step step in Coupled.Build(on, on.Place, heavy, made => ships = made))
            yield return step;
        foreach (Step step in ships.Ship.Open(km, backwards: backwards))
            yield return step;
        ships.Remember();
        done(ships);
    }

    private static IEnumerable<Step> Through(Bench on, bool heavy)
    {
        Coupled pair = null!;
        foreach (Step step in Docked(on, heavy, 1000, made => pair = made))
            yield return step;
        Vector3D facing = pair.Ship.Forward;
        foreach (Step step in pair.Ship.FlyIn())
            yield return step;
        double worst = 0, turned = 0, most = pair.Ship.Trip?.Still == false ? 15 + 12 : 15; // (the bends of the tunnel come on top, where ships turn with them)
        yield return on.Until("the ship comes out again", () =>
        {
            worst = Math.Max(worst, pair.Moved.Metres);
            turned = Math.Max(turned, Math.Acos(Math.Clamp(Vector3D.Dot(facing, pair.Ship.Forward), -1, 1)) * 180 / Math.PI);
            return pair.Ship.Trip == null;
        }, 120);
        pair.Ship.Follow();
        on.Check(worst < 0.25, "the docked craft stays in its place on the way", $"{100 * worst:0.0} cm at most");
        on.Check(turned < most, "the ship isn't pulled round on the way", $"{turned:0.0} degrees at most, {most:0} allowed");
        double after = Math.Acos(Math.Clamp(Vector3D.Dot(facing, pair.Ship.Forward), -1, 1)) * 180 / Math.PI;
        on.Check(after < 15, "nor as it comes out", $"{after:0.0} degrees");
        pair.Same("as they come out");
        yield return on.Wait(10);
        pair.Same("ten seconds later");
        on.Stage("undock after the trip and fly apart");
        Joints.Undock(pair.Ours);
        yield return on.Until("they undock", () => !Joints.Docked(pair.Ours), 5);
        double apart = Joints.Against(pair.Ship.Grid, pair.Other).At.Length();
        // (Straight away from each other: ahead, the two would scrape along one another and break.)
        Vector3D off = Vector3D.Normalize(pair.Ours.Block.Data.GetWorldTransform().Position - pair.Theirs.Block.Data.GetWorldTransform().Position);
        yield return on.Hope("they move apart", () =>
        {
            // (5 m/s against the other, not in all: they come out at the speed they went in with, and one that stops is rammed by the other.)
            pair.Ship.Push((pair.Other.Data.TryGet(out RigidBodyData flies) ? (Vector3D)flies.LinearVelocity : Vector3D.Zero) + 5 * off);
            return Joints.Against(pair.Ship.Grid, pair.Other).At.Length() > apart + 10;
        }, 10);
    }

    private static IEnumerable<Step> UndockInside(Bench on)
    {
        Coupled pair = null!;
        foreach (Step step in Docked(on, heavy: false, 1000, made => pair = made))
            yield return step;
        foreach (Step step in pair.Ship.FlyIn())
            yield return step;
        yield return on.Wait(12);
        on.Must(pair.Ship.Trip != null, "they are still on their way after 12 s");
        on.Stage("undock inside the tunnel");
        Joints.Undock(pair.Ours);
        yield return on.Until("they undock", () => !Joints.Docked(pair.Ours), 5);
        foreach (Step step in BothComeOut(on, pair))
            yield return step;
    }

    /// <summary>
    /// The game takes the two apart in the step in which it moves them to another region of its physics. That ended the whole program, and without that the ship
    /// was solid metres beside its place (JoinOnArrival, PartOnArrival). By chance it is rare, a sixtieth of a second, so here it is done on purpose.
    /// </summary>
    private static IEnumerable<Step> UndockAsTheyJump(Bench on, bool goingIn, bool moved)
    {
        Coupled pair = null!;
        foreach (Step step in Docked(on, heavy: false, 400, made => pair = made))
            yield return step;
        PortWatch watch = PortWatch.Over(on, pair.Ship.Grid, pair.Other);
        if (!goingIn)
        {
            foreach (Step step in pair.Ship.FlyIn())
                yield return step;
            yield return on.Wait(3);
        }
        on.Stage($"undock in the step of the jump {(goingIn ? "in" : "out")}, right {(moved ? "after" : "before")} it");
        JumpMoment.Of(pair.Ship.Grid, moved, () => Joints.Undock(pair.Ours));
        if (goingIn)
            foreach (Step step in pair.Ship.FlyIn())
                yield return step;
        yield return on.Until("they jump and undock", () => !Joints.Docked(pair.Ours), 90);
        on.Check(JumpMoment.Came, "in one step");
        foreach (Step step in BothComeOut(on, pair))
            yield return step;
        watch.Judge();
    }

    private static IEnumerable<Step> BothComeOut(Bench on, Coupled pair)
    {
        var behind = new Backstage(on.World);
        yield return on.Until("both come out", () => pair.Ship.Trip == null && behind.TripOf(pair.Other) == null, 90);
        pair.Ship.Follow();
        yield return on.Wait(3);
        on.Must(!pair.Ship.Grid.Gone() && !pair.Other.Gone(), "neither is lost");
        double apart = Joints.Against(pair.Ship.Grid, pair.Other).At.Length();
        on.Check(apart < 5000, "they are near each other", $"{apart:N0} m");
        on.Check(pair.Blocks == pair.Before, "both are whole", $"{pair.Blocks} of {pair.Before} blocks");
        on.Check(TransitLanes.LaneAt(pair.Other.Data.GetWorldTransform().Position) < 0, "the undocked one isn't left in the tunnel's hidden lane");
    }

    private static IEnumerable<Step> ShutWithDocked(Bench on)
    {
        Coupled pair = null!;
        foreach (Step step in Docked(on, heavy: false, 1000, made => pair = made))
            yield return step;
        foreach (Step step in pair.Ship.FlyIn())
            yield return step;
        yield return on.Wait(12);
        on.Must(pair.Ship.Trip != null, "they are still on their way after 12 s");
        on.Stage("press Shut down tunnel");
        pair.Ship.Press(ServerWords.Shutdown);
        yield return on.Until("they drop out", () => pair.Ship.Trip == null, 20);
        pair.Ship.Follow();
        pair.Same("as they drop out");
        yield return on.Wait(5);
        pair.Same("five seconds later");
    }

    /// <summary>The red tunnel damages ships, so blocks may be missing; what is left still has to sit where it sat.</summary>
    private static IEnumerable<Step> RedTunnel(Bench on)
    {
        Coupled pair = null!;
        foreach (Step step in Docked(on, heavy: false, 60, made => pair = made, backwards: true))
            yield return step;
        foreach (Step step in pair.Ship.FlyThrough())
            yield return step;
        yield return on.Wait(5);
        if (pair.Ship.Grid.Gone() || pair.Other.Gone() || !pair.Ours.Stands || !pair.Theirs.Stands || !Joints.Docked(pair.Ours))
        {
            on.Note($"the red tunnel tore them apart: {pair.Blocks} of {pair.Before} blocks are left, so there is nothing to compare");
            yield break;
        }
        (double metres, double degrees) = pair.Moved;
        on.Check(metres < 0.05 && degrees < 0.5, "what is left of the docked ship sits where it sat", $"{100 * metres:0.0} cm, {degrees:0.00} degrees, {pair.Blocks} of {pair.Before} blocks");
    }
}
