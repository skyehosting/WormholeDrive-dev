using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Systems;
using Keen.VRage.Game.Multiplayer;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;

namespace WormholeDrive.SelfTest;

/// <summary>
/// What a player's own game makes of docked ships that go through a wormhole: it puts each where it is told, as <see cref="Playback"/>
/// has it, although they are one body to it. Where it shows them half way for a single step, they are shifted for good.
/// The same is done here, in the server's world.
/// </summary>
internal static class ReplicaTests
{
    private const int Before = 40, After = 70; // steps
    private const float Fast = 63;             // m/s

    /// <summary>How the server's steps reach the player's game around the move: how many are one picture ahead, and how long that picture took.</summary>
    private static readonly (string What, int Ahead, double Picture)[] Arrivals =
        [("every step in time", 0, 1 / 60.0), ("two at once", 1, 1 / 60.0), ("three at once", 2, 1 / 60.0), ("a picture of 100 ms", 5, 0.1), ("a picture of 200 ms", 11, 0.2)];

    public static IEnumerable<TestCase> All =>
    [
        new([208], "Docked ships keep their places in a player's game", on => Told(on, null)),
        new([208], "Docked ships with a rotor keep their places in a player's game", on => Told(on, new("Rotor250", "RotorHead250", "ConveyorBottom"))),
        new([208], "Docked ships with a hinge keep their places in a player's game", on => Told(on, new("Hinge250", "HingeHead250"))),
        new([208], "Docked ships with a piston keep their places in a player's game", on => Told(on, new("Piston150", "PistonHead150"))),
        new([208], "A mark that is missed shifts nothing either", Missed),
    ];

    /// <param name="Port">Where the container's tube goes on; none: it is just put on its side.</param>
    private sealed record Jointed(string Block, string Top, string Port = "");

    private static IEnumerable<Step> Told(Bench on, Jointed? joint)
    {
        Coupled pair = null!;
        foreach (Step step in Coupled.Build(on, on.Place, heavy: false, made => pair = made))
            yield return step;
        List<Entity> docked = [pair.Other];
        if (joint != null)
        {
            on.Stage($"a {joint.Block} on the ship too, with its top");
            Placed under = joint.Port == "" ? on.Yard.Attach(pair.Ship.Box, joint.Block) : on.Yard.Join(pair.Ship.Box, "ConveyorRight", joint.Block, joint.Port);
            yield return on.Stands(under);
            foreach (Step step in Joints.Top(on, under, joint.Top, made => docked.Add(made.Grid)))
                yield return step;
            yield return on.Wait(2);
        }
        pair.Remember();
        var there = new Sitting(pair.Ship.Grid, docked);
        bool away = false;
        foreach (var arrival in Arrivals.Concat(Arrivals.Skip(1)))
        {
            foreach (Step step in Moved(on, there, away = !away, arrival, KeptMark.Steps))
                yield return step;
            on.Check(there.Most < 0.01, $"all sit where the server has them: {arrival.What}", $"{100 * there.Most:0.00} cm off at most");
        }
        on.Check(pair.Blocks == pair.Before, "nothing broke", $"{pair.Blocks} of {pair.Before} blocks");
    }

    /// <summary>
    /// Marked for one step only, as the game does it, and missed. Up to 0.13.4 the docked craft sat metres off then; since the two are weighed
    /// where their bodies are (GroupWeight) it doesn't. (Without a joint: with one, the game itself crashes now and then.)
    /// </summary>
    private static IEnumerable<Step> Missed(Bench on)
    {
        Coupled pair = null!;
        foreach (Step step in Coupled.Build(on, on.Place, heavy: false, made => pair = made))
            yield return step;
        var there = new Sitting(pair.Ship.Grid, [pair.Other]);
        foreach (Step step in Moved(on, there, away: true, Arrivals[1], marked: 1))
            yield return step;
        on.Check(there.Most < 0.01, "the docked craft sits where the server has it even so", $"{100 * there.Most:0.00} cm off at most");
    }

    /// <summary>Flies them on, moves them, and flies them on there, all as a player's game would show it.</summary>
    /// <param name="marked">Steps the server marks as a teleport.</param>
    private static IEnumerable<Step> Moved(Bench on, Sitting there, bool away, (string What, int Ahead, double Picture) arrival, int marked)
    {
        Vector3D lane = TransitLanes.PositionOf(36), home = there.Home.Position, from = away ? home : lane, to = away ? lane : home;
        var plays = new Playback(there.Ship);
        int step = 0, heard = -1;
        there.Most = 0;
        yield return on.Until($"they go {(away ? "in" : "out")}: {arrival.What}", () =>
        {
            int now = step++, since = now - Before;
            there.Look();
            if (since >= After)
                return true;
            plays.Advance(since == 0 ? arrival.Picture : 1 / 60.0);
            int newest = since < 0 ? now : now + arrival.Ahead;
            if (newest > heard)
                foreach (Entity one in there.All)
                    plays.Hear(one, Said(one, heard = newest));
            var shown = there.All.Select(one => (One: one, Is: plays.Shown(one))).ToList();
            on.World.Scene.MoveToDCS<InboundReplication.Job>().OnCompleted(() =>
            {
                foreach ((Entity one, EntityMotionState its) in shown)
                {
                    one.Data.Set(its.Transform);
                    one.Data.Set(its.Body);
                }
            });
            return false;
        }, 10);

        EntityMotionState Said(Entity one, int at)
        {
            int since = at - Before;
            var led = new WorldTransform((since < 0 ? from : to) + new Vector3D(0, 0, Fast / 60 * (since < 0 ? at : since)), there.Home.Orientation);
            RelativeTransform? sits = there.PlaceOf(one);
            return new EntityMotionState
            {
                ServerTime = TimeSpan.FromSeconds(100 + at / 60.0), Transform = sits is { } on ? on * led : led, Relative = sits ?? default, ParentEpoch = (ushort)(sits == null ? 0 : 1),
                Body = new RigidBodyData(new Vector3(0, 0, Fast), Vector3.Zero), Flags = MotionStateFlags.HasBody | (since >= 0 && since < marked ? MotionStateFlags.Teleported : 0),
            };
        }
    }

    /// <summary>How all that is docked sits on the ship, and how far off any of it has been.</summary>
    private sealed class Sitting
    {
        private readonly Dictionary<Entity, (RelativeTransform Place, (Vector3D, Quaternion) Sat)> _docked;

        public Sitting(Entity ship, IReadOnlyList<Entity> docked)
        {
            (Ship, Home, All) = (ship, ship.Data.GetWorldTransform(), [ship, .. docked]);
            _docked = docked.ToDictionary(d => d, d => ((RelativeTransform)WorldTransform.GetRelativeTransform(d.Data.GetWorldTransform(), Home), Joints.Against(ship, d)));
        }

        public Entity Ship { get; }
        public WorldTransform Home { get; }
        public IReadOnlyList<Entity> All { get; }
        public double Most { get; set; }

        public RelativeTransform? PlaceOf(Entity one) => _docked.TryGetValue(one, out var its) ? its.Place : null;

        public void Look()
        {
            foreach ((Entity one, var its) in _docked)
                Most = Math.Max(Most, Joints.Changed(its.Sat, Joints.Against(Ship, one)).Metres);
        }
    }
}
