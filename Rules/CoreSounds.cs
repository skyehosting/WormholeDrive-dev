namespace WormholeDrive.Rules;

/// <summary>
/// What a station machine sounds like, beside the hum every drive has: tonnes of machinery with a high voltage in it. A gate is summoned and its rotor
/// and spark gap spin up; it runs for as long as the gate is open, a bolt that jumps on it cracks, and it slows down again as the gate shuts. Small
/// gears wind its plates off and on. (Made by tools/sounds/electric.py.)
/// </summary>
public sealed class CoreSounds(Random chance)
{
    public const string Running = "coil", Up = "coil_up", Down = "coil_down", Clamps = "clamps";
    public static readonly IReadOnlyList<string> Zaps = ["zap1", "zap2", "zap3", "zap4", "zap5"];
    /// <summary>Seconds at least from one bolt that is heard to the next: more of them jump than an ear can tell apart.</summary>
    public const double Between = 0.17;

    private Lamp? _lamp;
    private double _cracked = double.NegativeInfinity;

    /// <summary>How loud it buzzes, 0 to 1, when its core works so hard (<see cref="CorePower"/>): hardly while it waits.</summary>
    public static double Loud(double power) => power * power;

    /// <summary>What is played once as it starts or stops working; null while it does neither, and for one that is seen for the first time.</summary>
    public string? Turn(Lamp lamp)
    {
        Lamp? was = _lamp;
        _lamp = lamp;
        return was is not { } before || before == Lamp.Active == (lamp == Lamp.Active) ? null : lamp == Lamp.Active ? Up : Down;
    }

    /// <summary>A bolt has jumped: which crack is played for it, how loud (0 to 1) and how high. Null if the last one was only just now.</summary>
    public (string Name, double Loud, double Pitch)? Crack(double now)
    {
        if (now >= _cracked && now - _cracked < Between)
            return null;
        _cracked = now;
        return (Zaps[chance.Next(Zaps.Count)], 0.3 + 0.7 * Math.Pow(chance.NextDouble(), 2), 0.85 + 0.35 * chance.NextDouble());
    }
}
