using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Systems;
using Keen.VRage.Game.Multiplayer;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using WormholeDrive.Game.Client;
using WormholeDrive.Rules;

namespace WormholeDrive.SelfTest;

/// <summary>
/// What a player's own game does with docked ships: it is told each grid's place by itself, a step apart now and then, and puts each
/// there although the two are one body to it. The same is done here, in the server's world.
/// </summary>
internal static class ReplicaTests
{
    public static IEnumerable<TestCase> All =>
    [
        new([208], "Docked ships keep their places in a player's game", on => Told(on, late: false)),
        new([208], "Docked ships that are off already come right in a player's game", on => Told(on, late: true)),
        new([208], "Ships with a rotor are joined anew in a player's game, over and over", Rejoined),
    ];

    /// <param name="late">Watched over only from after each move on: so it is off by then, and has to be put right. Without a rotor then: where its
    /// two halves hear of a move apart and nobody watches over them, the game itself crashes now and then (0xC0000005 in
    /// HkSession.ProcessConstraintsMigrations: seen with this fix switched off).</param>
    private static IEnumerable<Step> Told(Bench on, bool late)
    {
        bool jointed = !late;
        Coupled pair = null!;
        foreach (Step step in Coupled.Build(on, on.Place, heavy: false, made => pair = made))
            yield return step;
        Entity ship = pair.Ship.Grid, other = pair.Other, top = other;
        if (jointed)
            foreach (Step step in Rotor(on, pair, made => top = made))
                yield return step;
        WorldTransform home = ship.Data.GetWorldTransform();
        var sits = (RelativeTransform)WorldTransform.GetRelativeTransform(other.Data.GetWorldTransform(), home);
        var headSits = (RelativeTransform)WorldTransform.GetRelativeTransform(top.Data.GetWorldTransform(), home);
        var headSat = Joints.Against(ship, top);
        Vector3D lane = TransitLanes.PositionOf(36), near = home.Position + new Vector3D(0, 0, 500_000);
        Vector3D fast = new(0, 0, 68.0 / 60);
        (string What, int Ship, int Other, Vector3D To, Vector3D Way)[] tries =
        [
            ("both at once to the lane", 0, 0, lane, Vector3D.Zero),
            ("back home at once", 0, 0, home.Position, Vector3D.Zero),
            ("ship 1 step first to the lane", 0, 1, lane, Vector3D.Zero),
            ("back home at once ", 0, 0, home.Position, Vector3D.Zero),
            ("ship 8 steps first to the lane", 0, 8, lane, Vector3D.Zero),
            ("back home at once  ", 0, 0, home.Position, Vector3D.Zero),
            ("docked one 1 step first to the lane", 1, 0, lane, Vector3D.Zero),
            ("back home at once   ", 0, 0, home.Position, Vector3D.Zero),
            ("docked one 8 steps first, 500 km", 8, 0, near, Vector3D.Zero),
            ("back home at once    ", 0, 0, home.Position, Vector3D.Zero),
            ("moving, both at once", 0, 0, near, fast),
            ("moving home, docked one 7 steps behind", 0, 7, home.Position, fast),
            ("moving, ship 7 steps behind", 7, 0, near, fast),
        ];
        Vector3D shipAt = home.Position, otherAt = home.Position, topAt = home.Position;
        int ticks = 0;
        var heard = new Heard();
        var watch = new DockedTogether(on.World, heard.Of);
        foreach (var t in tries)
        {
            int n = 0;
            yield return on.Until(t.What, () =>
            {
                int k = n++;
                ticks++;
                if (!late || k >= 40)
                    watch.Tick(ship, needed: true, on.Now);
                if (k >= 80)
                    return true;
                if (k >= t.Ship)
                    shipAt = t.To + (k - t.Ship) * t.Way;
                if (k >= t.Other)
                    otherAt = t.To + (k - t.Other) * t.Way;
                int last = (t.Ship + t.Other + 1) / 2; // (the rotor's head hears of it between the two)
                if (k >= last)
                    topAt = t.To + (k - last) * t.Way;
                (int shipSent, int otherSent, int topSent) = (ticks - t.Ship, ticks - t.Other, ticks - last);
                on.World.Scene.MoveToDCS<InboundReplication.Job>().OnCompleted(() =>
                {
                    heard.Hear(ship, new WorldTransform(shipAt, home.Orientation), shipSent);
                    heard.Hear(other, sits * new WorldTransform(otherAt, home.Orientation), otherSent);
                    if (jointed)
                        heard.Hear(top, headSits * new WorldTransform(topAt, home.Orientation), topSent);
                });
                return false;
            }, 10);
            pair.Same("after: " + t.What);
            (double metres, double degrees) = Joints.Changed(headSat, Joints.Against(ship, top));
            if (jointed)
                on.Check(metres < 0.05 && degrees < 0.5, $"the rotor's head sits on it after: {t.What}", $"{100 * metres:0.0} cm, {degrees:0.00} degrees");
            on.Note($"the ship is {(ship.Data.GetWorldTransform().Position - shipAt).Length():0.000} m from where it was put");
        }
    }

    /// <summary>Time and again they are joined in the wrong place, as the game does where they heard of a move apart: each time they have to come right.</summary>
    private static IEnumerable<Step> Rejoined(Bench on)
    {
        Coupled pair = null!;
        foreach (Step step in Coupled.Build(on, on.Place, heavy: false, made => pair = made))
            yield return step;
        Entity ship = pair.Ship.Grid, other = pair.Other, top = other;
        foreach (Step step in Rotor(on, pair, made => top = made))
            yield return step;
        WorldTransform home = ship.Data.GetWorldTransform(), at = home;
        var sits = (RelativeTransform)WorldTransform.GetRelativeTransform(other.Data.GetWorldTransform(), home);
        var headSits = (RelativeTransform)WorldTransform.GetRelativeTransform(top.Data.GetWorldTransform(), home);
        (Vector3D At, Quaternion Turned) sat = Joints.Against(ship, other), headSat = Joints.Against(ship, top);
        var heard = new Heard();
        var watch = new DockedTogether(on.World, heard.Of);
        SharedMotion shared = SharedMotion.Of(on.World)!;
        Entity[] all = [ship, other, top];
        int ticks = 0;
        for (int round = 1; round <= 12; round++)
        {
            int n = 0;
            float by = 0.4f * round;
            at = new WorldTransform(round % 3 == 0 ? TransitLanes.PositionOf(36) : home.Position + new Vector3D(0, 0, 1000 * round), home.Orientation);
            var wrong = new RelativeTransform(sits.Position + new Vector3(0, 0, by), sits.Orientation);
            double most = 0;
            yield return on.Until($"round {round}: joined {by:0.0} m off", () =>
            {
                int k = n++, sent = ticks++;
                most = Math.Max(most, Joints.Changed(sat, Joints.Against(ship, other)).Metres);
                if (k > 12)
                    watch.Tick(ship, needed: true, on.Now);
                if (k >= 90)
                    return true;
                on.World.Scene.MoveToDCS<InboundReplication.Job>().OnCompleted(() =>
                {
                    foreach (Entity one in all)
                        if (k == 5)
                            shared.Part(one.DEntity);
                        else if (k == 8)
                            shared.Join(one.DEntity);
                    heard.Hear(ship, at, sent);
                    heard.Hear(other, (k is >= 5 and <= 8 ? wrong : sits) * at, sent);
                    heard.Hear(top, headSits * at, sent);
                });
                return false;
            }, 10);
            on.Check(most > 0.1, "it was off", $"{most:0.0} m");
            double off = Joints.Changed(sat, Joints.Against(ship, other)).Metres, head = Joints.Changed(headSat, Joints.Against(ship, top)).Metres;
            on.Check(off < 0.05 && head < 0.05, $"both sit where the server has them in round {round}", $"{100 * off:0.0} cm and {100 * head:0.0} cm off");
        }
        on.Check(pair.Blocks == pair.Before, "nothing broke", $"{pair.Blocks} of {pair.Before} blocks");
    }

    private static IEnumerable<Step> Rotor(Bench on, Coupled pair, Action<Entity> done)
    {
        on.Stage("a rotor on the ship too, with its head");
        Placed rotor = on.Yard.Join(pair.Ship.Box, "ConveyorRight", "Rotor250", "ConveyorBottom");
        yield return on.Stands(rotor);
        foreach (Step step in Joints.Top(on, rotor, "RotorHead250", made => done(made.Grid)))
            yield return step;
        yield return on.Wait(2);
        pair.Remember();
    }

    /// <summary>What a player's game gets from the server: where each is, and at which moment of the server's that was.</summary>
    private sealed class Heard
    {
        private readonly Dictionary<Entity, EntityMotionState> _last = [];

        public EntityMotionState? Of(Entity one) => _last.TryGetValue(one, out EntityMotionState state) ? state : null;

        public void Hear(Entity one, WorldTransform at, int sent)
        {
            _last[one] = new EntityMotionState { ServerTime = TimeSpan.FromSeconds(100 + sent / 60.0), Transform = at, Flags = MotionStateFlags.HasBody };
            one.Data.Set(at);
            one.Data.Set(default(RigidBodyData));
        }
    }
}
