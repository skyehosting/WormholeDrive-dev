using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Where each ship's drive goes next, and where its ship came from. A goal is asked about anew whenever it counts: whether it is still
/// there, and whether whoever picked it may still use the drive.
/// </summary>
internal sealed class DriveGoals(Session session, GoalBook goals, Aims aims, DriveAccess access, Requests requests, Planets planets, Func<WormholeConfig> config)
{
    /// <summary>The place a drive's next wormhole goes to. Null: straight ahead, or to a place that can't be flown to (<see cref="Refusal"/> says so).</summary>
    public FlightGoal? Of(WormholeDriveComponent drive) => Counts(drive) ? aims.Of(drive.GateId).Goal : null;

    /// <summary>Why a drive can't open to the place it is set to. Null: it can, as far as the place goes, or it is set to none.</summary>
    public string? Refusal(WormholeDriveComponent drive)
    {
        if (!Counts(drive) || goals.Picked(drive.GateId) is not { } picked)
            return null;
        if (picked.By.Length > 0 && !MayStill(drive, picked.By, out string who))
            return PlaceTexts.MayNot(who);
        return aims.Of(drive.GateId).Refusal;
    }

    /// <summary>What is picked at a drive, whether it can be flown to or not.</summary>
    public DriveGoal? Picked(WormholeDriveComponent drive) => goals.Picked(drive.GateId);

    /// <summary>What a drive's next jump goes to, for its panel. Null: straight ahead.</summary>
    public string? Line(WormholeDriveComponent drive, NextJump next, double now)
    {
        if (Refusal(drive) is { } refusal)
            return $"Goal: {refusal}";
        if (Of(drive) is not { } goal)
            return null;
        if (TransitLanes.LaneAt(At(drive)) >= 0)
            return $"Goal for the next jump: {goal.Name}.";
        WormholeConfig rules = config().For(drive.Size);
        return PlaceTexts.Goal(goal.Name, next, goal.Where.Kind == GoalKind.Station ? rules.StationArrivalMetres : rules.SignatureArrivalMetres, Above(goal.Where.Middle, rules, now), rules);
    }

    /// <summary>How far above a place one comes out because it lies in a planet's pull, in metres; 0: it doesn't.</summary>
    public double Above(Vector3D place, WormholeConfig rules, double now) =>
        Arrival.Reached(place, Arrival.PullRoom(rules, rules.MinMouthMetres / 2), planets.All(now)) is { } end && (end - place).Length() is > 1 and var up ? up : 0;

    /// <summary>A ship goes into a tunnel here: every drive aboard remembers it.</summary>
    public void Left(Travellers ship, Vector3D here, IEnumerable<WormholeDriveComponent> drives)
    {
        HashSet<Entity> grids = ship.Grids.ToHashSet();
        foreach (WormholeDriveComponent drive in drives.Where(d => !d.Entity.Gone() && grids.Contains(d.Grid.Entity)))
            goals.Left(drive.GateId, here);
    }

    /// <summary>
    /// A ship has come out of its wormhole. If the drive that opened it to a place is aboard, that goal is used up, or a leg nearer.
    /// </summary>
    /// <returns>The drive and what its crew reads; null: this is no such ship.</returns>
    public (WormholeDriveComponent Drive, string Text)? Arrived(Trip trip, IEnumerable<WormholeDriveComponent> drives, double now)
    {
        if (trip.Hole?.Goal is not { } goal)
            return null;
        HashSet<Entity> grids = trip.Group.Grids.ToHashSet();
        if (drives.FirstOrDefault(d => !d.Entity.Gone() && d.GateId == goal.Drive && grids.Contains(d.Grid.Entity)) is not { } drive)
            return null;
        WormholeConfig rules = config().For(drive.Size);
        Vector3D at = At(drive);
        double away = (goal.Where.Middle - at).Length();
        // (One that was out of reach as it was opened ends on the way; one that has come into reach since then ends there.)
        double near = (goal.Where.Kind == GoalKind.Station ? Math.Max(rules.StationArrivalMetres, goal.Where.Zone + 1000) : rules.SignatureArrivalMetres) + Above(goal.Where.Middle, rules, now) + 5000;
        bool leg = goal.Towards && away > near;
        goals.Arrived(drive.GateId, goal.Pick, leg);
        drive.Changed = true;
        if (!leg)
            return (drive, PlaceTexts.Arrived(goal.Name, away, goal.Where.Zone));
        double left = (Arrival.WayTo(at, goal.Where.Middle, Arrival.PullRoom(rules, rules.MinMouthMetres / 2), planets.All(now))?.Distance ?? away) / 1000;
        return (drive, PlaceTexts.Closer(goal.Name, left, rules));
    }

    private bool Counts(WormholeDriveComponent drive) => config().JumpToPlaces && !GateLinks.OnStation(drive);

    /// <summary>Whether whoever picked a goal may still use its drive. They need not be aboard, nor in the game.</summary>
    private bool MayStill(WormholeDriveComponent drive, string player, out string who)
    {
        IdentityId? identity = session.Get<IdentitiesSessionComponent>().GetPlayerIdentityIds().Where(i => ((long)i).ToString(System.Globalization.CultureInfo.InvariantCulture) == player).Select(i => (IdentityId?)i).FirstOrDefault();
        who = identity is { } known ? requests.NameOf(known) ?? "Whoever picked it" : "Whoever picked it";
        return identity is { } asked && access.MayUse(drive, asked);
    }

    private static Vector3D At(WormholeDriveComponent drive) => drive.Entity.Data.GetWorldTransform().Position;
}
