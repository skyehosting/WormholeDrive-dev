namespace WormholeDrive.Rules;

/// <summary>
/// What a station machine sounds like, beside the hum every drive has. What is in the glass is the loud one of it, the machine round it works quietly:
/// a gate is summoned and it winds up; it hums for as long as the gate is open, and a bolt that jumps on it is a flick of static. A ship that goes
/// through is felt more than heard: a deep wobble that swells and swings with the pressure (<see cref="CorePressure"/>). The screws that move its plates
/// can only just be made out. (Made by tools/sounds/electric.py; how loud each is against the others: tools/sounds/station.md.)
/// </summary>
public sealed class CoreSounds(Random chance)
{
    public const string Running = "coil", Up = "coil_up", Down = "coil_down", Clamps = "clamps", Strain = "strain", Surge = "surge";
    public static readonly IReadOnlyList<string> Zaps = ["zap1", "zap2", "zap3", "zap4", "zap5"];
    public static readonly IReadOnlyList<string> Braces = ["brace1", "brace2", "brace3", "brace4"];
    /// <summary>The pressure at which it is heard to surge, and the one below which it can do so again.</summary>
    public const double Surges = 0.4, Settles = 0.28;
    /// <summary>Seconds at least from one bolt that is heard to the next: more of them jump than an ear can tell apart.</summary>
    public const double Between = 0.17;
    /// <summary>The same for the motors of its plates, when many correct at once.</summary>
    public const double Apart = 0.09;

    private Lamp? _lamp;
    private double _cracked = double.NegativeInfinity, _braced = double.NegativeInfinity;
    private bool _surged;

    /// <summary>How loud it hums, 0 to 1, when its core works so hard (<see cref="CorePower"/>): hardly while it waits.</summary>
    public static double Loud(double power) => power * power;

    /// <summary>How loud the deep wobble of what presses in it is, 0 to 1, and how high: it is pushed up by the pressure.</summary>
    public static (double Loud, double Pitch) Strained(double pressure) => (Math.Pow(Math.Clamp(pressure, 0, 1), 1.4), 0.94 + 0.13 * Math.Clamp(pressure, 0, CorePressure.Most));

    /// <summary>How high it hums: like any motor it slows a little under a load.</summary>
    public static double Sags(double pressure) => 1 - 0.05 * Math.Clamp(pressure, 0, CorePressure.Most);

    /// <summary>True once as the pressure of a ship that goes through comes on.</summary>
    public bool Surged(double pressure)
    {
        bool was = _surged;
        _surged = pressure > (was ? Settles : Surges);
        return _surged && !was;
    }

    /// <summary>The motor of a plate has started: which sound is played for it, how loud and how high. Null if the last one was only just now.</summary>
    public (string Name, double Loud, double Pitch)? Brace(double now)
    {
        if (now >= _braced && now - _braced < Apart)
            return null;
        _braced = now;
        return (Braces[chance.Next(Braces.Count)], 0.6 + 0.4 * chance.NextDouble(), 0.9 + 0.22 * chance.NextDouble());
    }

    /// <summary>What is played once as it starts or stops working; null while it does neither, and for one that is seen for the first time.</summary>
    public string? Turn(Lamp lamp)
    {
        Lamp? was = _lamp;
        _lamp = lamp;
        return was is not { } before || before == Lamp.Active == (lamp == Lamp.Active) ? null : lamp == Lamp.Active ? Up : Down;
    }

    /// <summary>A bolt has jumped: which flick is played for it, how loud (0 to 1) and how high. Null if the last one was only just now.</summary>
    public (string Name, double Loud, double Pitch)? Crack(double now)
    {
        if (now >= _cracked && now - _cracked < Between)
            return null;
        _cracked = now;
        return (Zaps[chance.Next(Zaps.Count)], 0.3 + 0.7 * Math.Pow(chance.NextDouble(), 2), 0.85 + 0.35 * chance.NextDouble());
    }
}
