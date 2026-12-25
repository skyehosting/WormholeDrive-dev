namespace WormholeDrive.SelfTest;

/// <summary>The plugin's own blocks that a player can build.</summary>
internal static class Drives
{
    public static readonly string[] Ships = ["WormholeDrivePerformance", "WormholeDriveIndustrial", "WormholeDriveMilitary", "WormholeDrivePrototechPerformance", "WormholeDrivePrototechIndustrial", "WormholeDrivePrototechMilitary"];
    public static readonly string[] Stations = ["WormholeDriveStationCage", "WormholeDriveStationVessel"];
    public static readonly string[] All = [.. Ships, .. Stations];
}
