using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>Ships that fly in as they like, upside down or on their side: none is rolled, and all make the turns of the one tunnel they are in.</summary>
internal static class WayUpTests
{
    private const float Fast = 60;  // m/s
    private const double Ends = 9;  // seconds after going in and before coming out in which each ship's tunnel is still, or again, straight

    public static IEnumerable<TestCase> All =>
    [
        new([214, 215], "Three ships in one tunnel: upright, upside down and on its side", Through),
        new([214, 215], "What a player sees: one ship ahead of theirs in the tunnel, one behind, upside down", Seen),
    ];

    private static IEnumerable<Step> Through(Bench on)
    {
        var ships = new List<One>();
        Vector3D ahead = default;
        foreach ((double rolled, int row) in new[] { (0.0, 0), (180.0, 1), (90.0, 2) })
        {
            foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place - ahead * 60 * row, made => ships.Add(new One(made, rolled))))
                yield return step;
            ahead = ships[0].Craft.Forward;
            ships[^1].Craft.Roll(rolled);
        }
        foreach (Step step in ships[0].Craft.Open(1000))
            yield return step;
        yield return on.Until("all three are through", () =>
        {
            foreach (One ship in ships)
                ship.Look(on.Now, ahead * Fast);
            return ships.All(s => s.Out < on.Now - 0.5);
        }, 120, () => string.Join(", ", ships.Select(s => s.Craft.Trip == null ? "outside" : "inside")));
        foreach (One ship in ships)
        {
            on.Check(ship.TurnedOver < 3, $"the one that flew in rolled by {ship.Rolled:0} degrees comes out as it went in", $"{ship.TurnedOver:0.0} degrees off");
            on.Check(ship.AskedOver < 3, $"and nothing in there rolls it", $"{ship.AskedOver:0.0} degrees asked for");
        }
        double most = ships.Max(s => s.Way.Max(w => w.Turned.Length())) * 180 / Math.PI;
        if (!ships[0].Flew)
        {
            on.Note($"the ships don't turn in the tunnel (TunnelFlight is off): {most:0.0} degrees at most");
            yield break;
        }
        foreach (One ship in ships.Skip(1))
        {
            double off = ship.Off(ships[0]) * 180 / Math.PI;
            on.Check(off < 2.5, $"the one rolled by {ship.Rolled:0} degrees makes the first one's turns, by as much later as it is behind", $"{off:0.0} degrees off at most, of {most:0.0}");
        }
    }

    /// <summary>The same on the player's own screen: how the ships ahead and behind are drawn, seen from the player's own.</summary>
    private static IEnumerable<Step> Seen(Bench on)
    {
        Craft own = null!, ahead = null!, behind = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => own = made))
            yield return step;
        Vector3D way = own.Forward;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place + way * 60, made => ahead = made).Concat(Craft.Build(on, "WormholeDriveIndustrial", on.Place - way * 60, made => behind = made)))
            yield return step;
        behind.Roll(180);
        Placed seat = on.Yard.Beside(own.Drive, "Cockpit150", new Vector3I(1, 0, 0));
        yield return on.Stands(seat);
        on.Engineer.Sit(seat);
        yield return on.Until("the engineer sits in the cockpit", () => on.Engineer.Sits, 10);
        foreach (Step step in ahead.Open(1000))
            yield return step;
        yield return on.Wait(1);
        Craft[] all = [own, ahead, behind];
        string[] names = ["the player's ship", "the ship ahead", "the ship behind"];
        var watch = new Watch([.. all.Select((c, i) => new Built(names[i], c.Grid.Data.GetWorldTransform().Position, Yard.Blocks(c.Grid)))], []);
        using var eyes = new Eyes(on, watch);
        foreach (Step step in eyes.Open(on))
            yield return step;
        bool[] been = new bool[all.Length];
        double allIn = double.NaN;
        bool Fly()
        {
            eyes.Look();
            for (int i = 0; i < all.Length; i++)
                if (all[i].Trip != null)
                    been[i] = true;
                else if (!been[i])
                    all[i].Push(way * Fast);
            if (double.IsNaN(allIn) && all.All(c => c.Trip != null))
                allIn = on.Now;
            return on.Now - allIn > 2;
        }
        yield return on.Until("all three are in the tunnel", Fly, 60);
        int first = watch.Seen.Count;
        foreach (int moment in new[] { 1, 2, 3, 4 }) // (straight, into a bend, in it, and the other way)
            foreach (Step step in on.Look($"Convoy-{moment}-ahead", new Vector3D(5, 6, 22), new Vector3D(0, 0, -60), 0.5, aboard: true).Concat(on.Look($"Convoy-{moment}-behind", new Vector3D(5, 6, -22), new Vector3D(0, 0, 60), 0.5, aboard: true)))
                yield return step with { Ready = () => { eyes.Look(); return step.Ready(); } };
        yield return on.Until("the first is about to come out", () =>
        {
            eyes.Look();
            return ahead.Trip == null || on.Now - allIn > ahead.Trip.Voyage!.Seconds - 8;
        }, 120);
        int last = watch.Seen.Count;
        yield return on.Until("all three are out", () => all.All(c => c.Trip == null), 60);
        yield return on.Wait(2);
        on.Must(watch.Failed == null, "they could be watched", watch.Failed);
        Glance[] seen = [.. watch.Seen.Skip(first).Take(last - first)];
        on.Must(seen.Length > 100, "enough was seen", $"{seen.Length} pictures {eyes.Whose}");
        bool flies = new Backstage(on.World).Settings.TunnelFlight;
        for (int i = 1; i < all.Length; i++)
        {
            (Vector3D At, Quaternion Turned)?[] at = [.. seen.Select(g => g.Against(g.Ships[i]))];
            on.Must(at.All(a => a != null), $"{names[i]} is there in every picture");
            double hop = at.Pairs().Max(p => (p.Next!.Value.At - p.Last!.Value.At).Length()), swing = at.Pairs().Max(p => Turn(p.Last!.Value.Turned, p.Next!.Value.Turned));
            double most = at.Max(a => Angle(Vector3.Transform(Vector3.Forward, a!.Value.Turned), Vector3.Forward)), over = at.Max(a => Angle(Vector3.Transform(Vector3.Up, a!.Value.Turned), i == 2 ? Vector3.Down : Vector3.Up));
            on.Note($"{names[i]}: {at.Min(a => a!.Value.At.Length()):0} to {at.Max(a => a!.Value.At.Length()):0} m away, turned up to {most:0.0} degrees otherwise than the player's, its up {over:0.0} degrees off at most");
            on.Check(hop < 2, $"{names[i]} never jumps", $"{hop:0.00} m from one picture to the next at most");
            on.Check(swing < 3, "nor swings round at once", $"{swing:0.0} degrees at most");
            on.Check(over < 45, i == 2 ? "it stays upside down" : "it stays upright", $"{over:0.0} degrees off at most");
            if (flies)
                on.Check(most > 1, "it goes round the bends at its own place in the tunnel, not at the player's", $"{most:0.0} degrees");
        }
    }

    private static double Angle(Vector3 a, Vector3 b) => Math.Acos(Math.Clamp(Vector3.Dot(a, b), -1, 1)) * 180 / Math.PI;

    private static double Turn(Quaternion a, Quaternion b) => 2 * Math.Acos(Math.Min(1, Math.Abs(Quaternion.Dot(a, b)))) * 180 / Math.PI;

    /// <summary>One of them: how it was turned as it went in, all along the way, and as it came out.</summary>
    private sealed class One(Craft craft, double rolled)
    {
        public Craft Craft => craft;
        public double Rolled => rolled;
        public bool Flew { get; private set; }
        public double Out { get; private set; } = double.PositiveInfinity;
        public double TurnedOver { get; private set; } = double.NaN;
        public double AskedOver { get; private set; }
        /// <summary>At so many radii along the tunnel's way, how it was turned against how it flies straight on.</summary>
        public List<(double Path, Vector3 Turned)> Way { get; } = [];

        private Vector3 _up;
        private double _in = double.NaN;

        public void Look(double now, Vector3D course)
        {
            if (craft.Trip is { } trip)
            {
                if (double.IsNaN(_in))
                    _in = now;
                Flew = trip.Plan != null;
                double t = now - _in;
                Quaternion turned = craft.Grid.Data.GetWorldTransform().Orientation;
                AskedOver = Between(_up, Vector3.Transform(_up, Straighten.Turn(trip.Turned, trip.Straight)));
                if (trip.News is { Begins: { } begins, Seconds: var seconds } && t > Ends && t < seconds - Ends)
                    Way.Add((begins + TunnelRoute.Speed * t, Flying.Turn(trip.Straight, turned)));
            }
            else if (double.IsNaN(_in))
            {
                _up = craft.Up;
                craft.Push(course);
            }
            else if (double.IsInfinity(Out))
                (Out, TurnedOver) = (now, Between(_up, craft.Up));
        }

        /// <summary>How far it is turned otherwise than another was at the same places of the way, at most.</summary>
        public double Off(One other)
        {
            double most = 0;
            foreach ((double path, Vector3 turned) in Way)
            {
                int i = other.Way.FindIndex(w => w.Path >= path);
                if (i > 0)
                    most = Math.Max(most, Math.Min((other.Way[i].Turned - turned).Length(), (other.Way[i - 1].Turned - turned).Length()));
            }
            return most;
        }

        private static double Between(Vector3 a, Vector3 b) => Math.Acos(Math.Clamp(Vector3.Dot(a, b), -1, 1)) * 180 / Math.PI;
    }
}
