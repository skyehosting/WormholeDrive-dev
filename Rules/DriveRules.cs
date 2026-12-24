namespace WormholeDrive.Rules;

/// <summary>What sets one kind of ship drive apart. Everything not named here is as for the large one. Each newer drive has a record of its own
/// with its numbers, so that what a file leaves out is as the mod has it for that drive.</summary>
public record DriveRules
{
    /// <summary>Its longest jump.</summary>
    public double MaxKm { get; init; }
    /// <summary>The widest ship it can open a wormhole for, as seen from the front, docked craft included.</summary>
    public double MaxShipMetres { get; init; }
    public double ChargeMW { get; init; }
    public double CapacitorMWh { get; init; }
    /// <summary>What a wormhole costs it, and how hot it gets, against what it would be for the large drive.</summary>
    public double PowerFactor { get; init; } = 1;
    public double HeatFactor { get; init; } = 1;

    /// <summary>The rules of a world as they are for this drive.</summary>
    public WormholeConfig In(WormholeConfig world) => world with
    {
        ShipMaxKm = MaxKm, ShipMinKm = Math.Min(world.ShipMinKm, MaxKm), MaxMouthMetres = Math.Max(world.MinMouthMetres, Math.Min(world.MaxMouthMetres, MaxShipMetres * world.MouthScale)),
        ChargeMW = ChargeMW, CapacitorMWh = CapacitorMWh, OpenBaseMWh = world.OpenBaseMWh * PowerFactor, OpenMWhPer1000Km = world.OpenMWhPer1000Km * PowerFactor,
        ShipHoldBaseMW = world.ShipHoldBaseMW * PowerFactor, ShipHoldMWPer1000Km = world.ShipHoldMWPer1000Km * PowerFactor,
        HeatBase = world.HeatBase * HeatFactor, HeatPer1000Km = world.HeatPer1000Km * HeatFactor, HoldHeatPerMW = world.HoldHeatPerMW * HeatFactor,
    };

    /// <summary>See <see cref="DriveRulesExtensions.Sane"/>.</summary>
    internal DriveRules Within(DriveRules made)
    {
        static double Within(double value, double low, double high, double otherwise) => double.IsFinite(value) ? Math.Clamp(value, low, high) : otherwise;
        return this with
        {
            MaxKm = Within(MaxKm, 1, 100_000, made.MaxKm), MaxShipMetres = Within(MaxShipMetres, 2, 5000, made.MaxShipMetres),
            ChargeMW = Within(ChargeMW, 0.1, 10_000, made.ChargeMW), CapacitorMWh = Within(CapacitorMWh, 0, 10_000, made.CapacitorMWh),
            PowerFactor = Within(PowerFactor, 0, 100, made.PowerFactor), HeatFactor = Within(HeatFactor, 0, 100, made.HeatFactor),
        };
    }
}

public static class DriveRulesExtensions
{
    /// <summary>Holds every number inside what the mod can work with.</summary>
    /// <param name="read">As it stands in a file; null if it isn't there.</param>
    /// <param name="made">As the mod has it: what counts where a number is none.</param>
    public static T Sane<T>(this T? read, T made) where T : DriveRules => (T)(read ?? made).Within(made);
}

/// <summary>Wormhole Drive - Performance: small and light.</summary>
public sealed record PerformanceRules : DriveRules
{
    public PerformanceRules() => (MaxKm, MaxShipMetres, ChargeMW, CapacitorMWh, PowerFactor, HeatFactor) = (500, 40, 5, 0.75, 0.6, 1.1);
}

/// <summary>Wormhole Drive - Industrial: for haulers and miners.</summary>
public sealed record IndustrialRules : DriveRules
{
    public IndustrialRules() => (MaxKm, MaxShipMetres, ChargeMW, CapacitorMWh, PowerFactor, HeatFactor) = (1250, 100, 12.5, 2.25, 0.85, 1.03);
}
