using Keen.Game2.Simulation.WorldObjects.Items;
using WormholeDrive.Game.Drive;
using WormholeDrive.Game.Server;
using WormholeDrive.Rules;

namespace WormholeDrive.SelfTest;

/// <summary>
/// A generator that cools with the ice of a container, watched from tick to tick: what goes from there into its own storage, what it melts
/// of that, and what its panel makes of it.
/// </summary>
internal sealed class Melting
{
    private readonly Bench _on;
    private readonly Backstage _behind;
    private readonly double _had, _uses;

    /// <param name="degrees">How hot its core is made. It is under 1,000: nothing is in danger, and it lasts for a minute or so.</param>
    /// <param name="load">How much coolant each degree takes, as a wide and long wormhole has it.</param>
    public Melting(Bench on, Placed drive, Placed box, double degrees = 300, double load = 1)
    {
        (_on, _behind, Drive, Box, Panel) = (on, new Backstage(on.World), drive, box, new Panel(drive));
        (_had, _uses) = (Ice, degrees * load * _behind.Settings.IcePerDegree);
        Panel.Drive.Heat = new HeatState(degrees, Load: load);
    }

    public Placed Drive { get; }
    public Placed Box { get; }
    public Panel Panel { get; }
    public double Inside => Goods.IceInside(Drive);
    public double Ice => Goods.IceIn(Box) + Inside;
    public double Used => _had - Ice;
    public bool Cold => Panel.Drive.Heat.Degrees <= 0;
    /// <summary>The most there ever was in its storage.</summary>
    public double Fullest { get; private set; }
    /// <summary>By how much the panel's figure was off at the worst: what has been taken to melt is in neither of the two for a moment.</summary>
    public double Off { get; private set; }

    /// <summary>Looks again. True once it is cold.</summary>
    public bool Seen()
    {
        Fullest = Math.Max(Fullest, Inside);
        Off = Math.Max(Off, Math.Abs(_behind.IceFor(Panel) - Ice));
        return Cold;
    }

    /// <summary>Holds what became of the ice against what the heat was to take.</summary>
    /// <param name="most">What fits into its storage; as much goes in as the heat takes, and no more.</param>
    public void Adds(double most)
    {
        string name = Drive.Kind.Name;
        double belongs = Math.Min(most, Math.Min(_uses, _had));
        _on.Check(most <= 0 ? Fullest == 0 : Fullest > belongs - Lot && Fullest <= belongs + 1, most <= 0 ? $"{name}: it melts straight out of the container" : $"{name}: ice came into its storage", $"{Fullest:N0} of {Math.Max(0, belongs):N0} kg at most");
        _on.Check(Math.Abs(_had - _uses - _behind.IceFor(Panel)) < 0.1 && Used >= _uses && Used < _uses + Lot, $"{name}: it melted what its heat takes, no more and no less", $"{_uses:N1} kg; the container and the storage have {Used:N1} kg less");
        _on.Check(Off < Lot, $"{name}: its panel never counted any of it twice", $"{Off:N1} kg off at most, taken to melt");
    }

    /// <summary>Kilograms it takes out to melt at a time, at the most with the heat of these tests.</summary>
    private const double Lot = 30;

    public static double Most(Placed drive) => (double)(Goods.Storage(drive)?.Mass.Max ?? 0);
}
