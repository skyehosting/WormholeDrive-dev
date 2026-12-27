using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.SelfTest;

/// <summary>Several ships through one wormhole, the first with another docked to it: none may stop, come near another or be shifted.</summary>
internal static class ConvoyTests
{
    private const float Fast = 60; // m/s

    public static IEnumerable<TestCase> All =>
    [
        new([212], "A ship follows one with another docked to it", on => Through(on, 1, new(0, 0, 60))),
        new([212], "Six ships in a row through one wormhole", on => Through(on, 5, new(0, 0, 60))),
        new([212], "Ten ships close behind each other through one wormhole", on => Through(on, 9, new(0, 0, 35))),
        new([212], "Ships side by side through one wormhole", on => Through(on, 3, new(12, 0, 35), abreast: true)),
    ];

    /// <param name="apart">How far each is behind the one before it, and to its side.</param>
    /// <param name="abreast">Every second one flies beside the one before it, not behind.</param>
    private static IEnumerable<Step> Through(Bench on, int more, Vector3D apart, bool abreast = false)
    {
        Coupled pair = null!;
        foreach (Step step in Coupled.Build(on, on.Place, heavy: false, made => pair = made))
            yield return step;
        Vector3D ahead = pair.Ship.Forward, aside = Vector3D.Normalize(pair.Ship.Where - pair.Other.Data.GetWorldTransform().Position);
        aside = Vector3D.Normalize(aside - ahead * Vector3D.Dot(aside, ahead));
        var ships = new List<One> { new(pair.Ship) };
        for (int i = 1; i <= more; i++)
        {
            int row = abreast ? (i + 1) / 2 : i;
            Vector3D at = on.Place - ahead * apart.Z * row + (abreast && i % 2 == 0 ? aside * apart.X : Vector3D.Zero);
            foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", at, made => ships.Add(new One(made))))
                yield return step;
        }
        if (abreast)
            pair.Ship.Panel.Drive.WormholeScale = 5; // (room for two)
        foreach (Step step in pair.Ship.Open(1000))
            yield return step;
        pair.Remember();
        double before = Nearest(ships), least = double.PositiveInfinity, start = on.Now;
        using var sent = new SentMoves([.. ships.Select(s => s.Craft.Grid), pair.Other]);
        yield return on.Until("the whole convoy is through", () =>
        {
            foreach (One ship in ships)
                ship.Look(on.Now - start, ahead * Fast);
            least = Math.Min(least, Nearest(ships));
            return ships.All(s => s.Out < on.Now - start - 0.5);
        }, 120, () => string.Join(", ", ships.Select(s => $"{s.In:0.0} to {s.Out:0.0} s")));
        on.Note($"in at {string.Join(" ", ships.Select(s => s.In.ToString("0.0")))} s, out at {string.Join(" ", ships.Select(s => s.Out.ToString("0.0")))} s, {string.Join(" ", ships.Zip(ships.Skip(1)).Select(z => $"{(z.First.Craft.Where - z.Second.Craft.Where).Length():0}"))} m between them then");
        on.Check(ships.All(s => s.Slowest > 0.95 * Fast), "none ever stops or slows down", $"{ships.Min(s => s.Slowest):0.0} m/s at the slowest");
        on.Check(least > Math.Min(before - 1, 30) - 0.5, "none comes near another", $"{least:0.0} m at the nearest, {before:0.0} m as they set out");
        on.Check(ships.All(s => s.Craft.Blocks == s.Whole) && pair.Blocks == pair.Before, "all are whole", string.Join(" ", ships.Select(s => $"{s.Craft.Blocks} of {s.Whole}")));
        pair.Same("once all are out");
        var marks = ships.Select(s => s.Craft.Grid).Append(pair.Other).Select(sent.Marks).ToList();
        on.Check(marks.All(m => m.Count >= 2 && m.All(steps => steps >= KeptMark.Steps)), "players are told of every move for long enough, in and out", string.Join("; ", marks.Select(m => string.Join("+", m))));
        // (Told of one step sooner than of the ship it is docked to, a craft would be shown elsewhere for that step.)
        int late = sent.All.Where(t => t.One == pair.Ship.Grid || t.One == pair.Other).GroupBy(t => t.Time).Count(g => g.Select(t => t.Marked).Distinct().Count() > 1);
        on.Check(late == 0, "of what is docked they are told in the same steps", $"{late} steps in which only one was marked");
    }

    private static double Nearest(IReadOnlyList<One> ships)
    {
        double least = double.PositiveInfinity;
        for (int i = 0; i < ships.Count; i++)
            for (int j = 0; j < i; j++)
                least = Math.Min(least, (ships[i].Craft.Where - ships[j].Craft.Where).Length());
        return least;
    }

    /// <summary>A ship of the convoy: when it went in and came out, and how slow it ever was after it went in.</summary>
    private sealed class One(Craft craft)
    {
        public Craft Craft => craft;
        public int Whole { get; } = craft.Blocks;
        public double In { get; private set; } = double.PositiveInfinity;
        public double Out { get; private set; } = double.PositiveInfinity;
        public double Slowest { get; private set; } = double.PositiveInfinity;

        public void Look(double now, Vector3D course)
        {
            bool inside = craft.Trip != null;
            if (double.IsInfinity(In) && !inside)
            {
                craft.Push(course);
                return;
            }
            In = Math.Min(In, now);
            Slowest = Math.Min(Slowest, craft.Speed);
            if (!inside)
                Out = Math.Min(Out, now);
        }
    }
}
