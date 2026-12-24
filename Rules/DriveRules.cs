namespace WormholeDrive.Rules;

/// <summary>What sets one kind of ship drive apart. Everything not named here is as for the large one.</summary>
public sealed record DriveRules
{
    /// <summary>Its longest jump.</summary>
    public double MaxKm { get; init; } = 500;
    /// <summary>The widest ship it can open a wormhole for, as seen from the front, docked craft included.</summary>
    public double MaxShipMetres { get; init; } = 40;
    public double ChargeMW { get; init; } = 5;
    public double CapacitorMWh { get; init; } = 0.75;
    /// <summary>What a wormhole costs it, and how hot it gets, against what it would be for the large drive.</summary>
    public double PowerFactor { get; init; } = 0.6;
    public double HeatFactor { get; init; } = 1.1;

    /// <summary>The rules of a world as they are for this drive.</summary>
    public WormholeConfig In(WormholeConfig world) => world with
    {
        ShipMaxKm = MaxKm, ShipMinKm = Math.Min(world.ShipMinKm, MaxKm), MaxMouthMetres = Math.Max(world.MinMouthMetres, Math.Min(world.MaxMouthMetres, MaxShipMetres * world.MouthScale)),
        ChargeMW = ChargeMW, CapacitorMWh = CapacitorMWh, OpenBaseMWh = world.OpenBaseMWh * PowerFactor, OpenMWhPer1000Km = world.OpenMWhPer1000Km * PowerFactor,
        ShipHoldBaseMW = world.ShipHoldBaseMW * PowerFactor, ShipHoldMWPer1000Km = world.ShipHoldMWPer1000Km * PowerFactor,
        HeatBase = world.HeatBase * HeatFactor, HeatPer1000Km = world.HeatPer1000Km * HeatFactor, HoldHeatPerMW = world.HoldHeatPerMW * HeatFactor,
    };

    /// <summary>Holds every number inside what the mod can work with.</summary>
    /// <param name="made">As the mod has it: what counts where a number is none.</param>
    public DriveRules Sane(DriveRules made)
    {
        static double Within(double value, double low, double high, double otherwise) => double.IsFinite(value) ? Math.Clamp(value, low, high) : otherwise;
        return new DriveRules
        {
            MaxKm = Within(MaxKm, 1, 100_000, made.MaxKm), MaxShipMetres = Within(MaxShipMetres, 2, 5000, made.MaxShipMetres),
            ChargeMW = Within(ChargeMW, 0.1, 10_000, made.ChargeMW), CapacitorMWh = Within(CapacitorMWh, 0, 10_000, made.CapacitorMWh),
            PowerFactor = Within(PowerFactor, 0, 100, made.PowerFactor), HeatFactor = Within(HeatFactor, 0, 100, made.HeatFactor),
        };
    }
}
