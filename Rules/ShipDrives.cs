namespace WormholeDrive.Rules;

// The six ship drives as the mod has them. A class is a part to play: Performance is quick and short, Military slow and far, Industrial
// between the two. A Prototech drive plays the part of its class half as far again, and charges and cools half as quickly again, so that
// its longest jump costs about the same wait. Changed here, BalanceTests says whether that still holds.

/// <summary>Wormhole Drive - Performance, and the first small drive: its core is small, runs hot and sheds the heat at once.</summary>
public sealed record PerformanceRules : DriveRules
{
    public PerformanceRules()
    {
        (MaxKm, SecondsPer1000Km, MaxShipMetres) = (500, 15, 40);
        (ChargeMW, CapacitorMWh, PowerFactor, HeatFactor, CoolingPerSecond) = (8, 0.8, 0.5, 1.1, 14);
    }
}

/// <summary>Wormhole Drive - Industrial: for haulers and miners, built to do the same job all day.</summary>
public sealed record IndustrialRules : DriveRules
{
    public IndustrialRules()
    {
        (MaxKm, SecondsPer1000Km, MaxShipMetres) = (1250, 22, 100);
        (ChargeMW, CapacitorMWh, PowerFactor, HeatFactor, CoolingPerSecond) = (18, 3.6, 0.8, 1, 10);
    }
}

/// <summary>Wormhole Drive - Military, and the first large drive: a furnace behind armour, which reaches far and keeps the heat in.</summary>
public sealed record MilitaryRules : DriveRules
{
    public MilitaryRules()
    {
        (MaxKm, SecondsPer1000Km, MaxShipMetres) = (2000, 30, 400);
        (ChargeMW, CapacitorMWh, PowerFactor, HeatFactor, CoolingPerSecond) = (36, 12, 1, 1, 8);
    }
}

/// <summary>Wormhole Drive - Prototech Performance.</summary>
public sealed record PrototechPerformanceRules : DriveRules
{
    public PrototechPerformanceRules()
    {
        (MaxKm, SecondsPer1000Km, MaxShipMetres) = (750, 13, 40);
        (ChargeMW, CapacitorMWh, PowerFactor, HeatFactor, CoolingPerSecond) = (12, 1.2, 0.45, 1.1, 21);
    }
}

/// <summary>Wormhole Drive - Prototech Industrial.</summary>
public sealed record PrototechIndustrialRules : DriveRules
{
    public PrototechIndustrialRules()
    {
        (MaxKm, SecondsPer1000Km, MaxShipMetres) = (1875, 19, 100);
        (ChargeMW, CapacitorMWh, PowerFactor, HeatFactor, CoolingPerSecond) = (27, 5.4, 0.72, 1, 15);
    }
}

/// <summary>Wormhole Drive - Prototech Military.</summary>
public sealed record PrototechMilitaryRules : DriveRules
{
    public PrototechMilitaryRules()
    {
        (MaxKm, SecondsPer1000Km, MaxShipMetres) = (3000, 25, 400);
        (ChargeMW, CapacitorMWh, PowerFactor, HeatFactor, CoolingPerSecond) = (54, 18, 0.9, 1, 12);
    }
}
