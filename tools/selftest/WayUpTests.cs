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
