using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.SelfTest;

/// <summary>
/// What a test wants watched on the player's own screen, picture by picture, and what was seen of it. The test asks on the world's side
/// of the game; the player's side (<see cref="Lookout"/>) looks, and writes it down here.
/// </summary>
/// <param name="ships">The first is the one the others are held against.</param>
/// <param name="spots">Places aboard, each on one of the ships and measured from it, that somebody would point at: a seat, a wall.</param>
internal sealed class Watch(IReadOnlyList<Built> ships, IReadOnlyList<(int Ship, Vector3D At)> spots)
{
    private const double Hop = 100, Over = 0.25; // metres in one picture that can only be a teleport; seconds a speed is measured over

    private readonly List<Glance> _seen = [];

    public IReadOnlyList<Built> Ships => ships;
    public IReadOnlyList<(int Ship, Vector3D At)> Spots => spots;

    /// <summary>What isn't on the screen yet. Null until anybody looked.</summary>
    public volatile string? Lacks;
    /// <summary>What went wrong with looking.</summary>
    public volatile string? Failed;
    /// <summary>Set by the test: point at every spot once.</summary>
    public volatile bool Points;
    /// <summary>For every spot, how far something pointed at it from each side gets. NaN: it meets nothing; negative: something else is in the way.</summary>
    public volatile IReadOnlyList<double[]>? Reached;

    public void Write(in Glance glance)
    {
        lock (_seen)
            _seen.Add(glance);
    }

    public IReadOnlyList<Glance> Seen
    {
        get
        {
            lock (_seen)
                return [.. _seen];
        }
    }

    /// <summary>How far one of the ships was ever drawn from where it sat on the first, and when by more than five centimetres, in seconds after the first picture.</summary>
    public (double Most, IReadOnlyList<double> When) Shifted(int ship) => Shifted(g => g.Ships[ship]);

    /// <summary>The same of the player's own body.</summary>
    public (double Most, IReadOnlyList<double> When) Walked() => Shifted(g => g.Person);

    private (double Most, IReadOnlyList<double> When) Shifted(Func<Glance, WorldTransform?> what)
    {
        IReadOnlyList<Glance> all = Seen;
        if (all.Count == 0 || all[0].Against(what(all[0])) is not { } sat)
            return (double.NaN, []);
        List<double> off = [.. all.Select(g => g.Against(what(g))).Select(now => now is { } at ? Joints.Changed(sat, at).Metres : double.PositiveInfinity)];
        return (off.Max(), [.. all.Zip(off).Where(p => p.Second > 0.05).Select(p => p.First.Time - all[0].Time)]);
    }

    /// <summary>How fast the first of them was seen to fly from a moment on, at the slowest and the fastest: over a quarter of a second each, for single pictures come unevenly.</summary>
    public (double Slowest, double Fastest) Speeds(double from)
    {
        var steps = Seen.Where(g => g.Time >= from && g.Ships[0] != null).Pairs().Select(p => (Seconds: p.Next.Time - p.Last.Time, Metres: (p.Next.Ships[0]!.Value.Position - p.Last.Ships[0]!.Value.Position).Length()))
            .Where(s => s.Metres < Hop).ToList();
        (double slowest, double fastest, double seconds, double metres, int first) = (double.PositiveInfinity, 0, 0, 0, 0);
        foreach ((double time, double way) in steps)
        {
            (seconds, metres) = (seconds + time, metres + way);
            while (seconds - steps[first].Seconds >= Over)
                (seconds, metres, first) = (seconds - steps[first].Seconds, metres - steps[first].Metres, first + 1);
            if (seconds >= Over)
                (slowest, fastest) = (Math.Min(slowest, metres / seconds), Math.Max(fastest, metres / seconds));
        }
        return (slowest, fastest);
    }

    /// <summary>Every picture in which a ship wasn't there, or stood somewhere else at once than in the one before, as the first of them saw it.</summary>
    /// <param name="fastest">Faster than this, in m/s against the first, none of them flies.</param>
    public IReadOnlyList<string> Breaks(int ship, double fastest)
    {
        var breaks = new List<string>();
        IReadOnlyList<Glance> all = Seen;
        foreach ((Glance last, Glance next) in all.Pairs())
        {
            string at = $"{next.Time - all[0].Time:0.00} s";
            if (next.Against(next.Ships[ship]) is not { } now)
                breaks.Add($"{at}: not there");
            else if (last.Against(last.Ships[ship]) is { } was && (now.At - was.At).Length() is var metres && metres > 3 + fastest * (next.Time - last.Time))
                breaks.Add($"{at}: {metres:0} m in one picture");
        }
        return breaks;
    }

    /// <summary>How long the longest pause between two pictures was, in seconds.</summary>
    public double LongestPause => Seen.Pairs().Select(p => p.Next.Time - p.Last.Time).DefaultIfEmpty().Max();
}
