namespace WormholeDrive.Rules;

/// <summary>How hard the core of a station machine works, 0 to 1: how large and bright the wormhole in its ball is (DriveCore.hlsli), and how strongly it lights what is round it. It never jumps.</summary>
public sealed class CorePower
{
    /// <summary>At rest, while it charges and cools, and while it holds a gate open.</summary>
    public const double Waiting = 0.12, Recharging = 0.42, Working = 1;
    /// <summary>From nothing to all, in seconds, and back.</summary>
    public const double Rises = 2, Falls = 3.5;

    private double _last = double.NaN;

    public double Now { get; private set; }

    public void Move(Lamp lamp, double seconds)
    {
        double wanted = lamp switch { Lamp.Active => Working, Lamp.Recharging => Recharging, Lamp.Ready => Waiting, _ => 0 };
        double step = Math.Max(0, seconds - _last);
        // (One that is seen for the first time has long been doing what it does.)
        Now = double.IsNaN(_last) ? wanted : Now < wanted ? Math.Min(wanted, Now + step / Rises) : Math.Max(wanted, Now - step / Falls);
        _last = seconds;
    }
}
