namespace WormholeDrive.SelfTest;

/// <summary>Every test there is, in the order they are run.</summary>
internal static class AllTests
{
    private static readonly TestCase[] All = [.. StoreTests.All, .. PowerTests.All, .. GateTests.All, .. OneStationTests.All, .. FarGateTests.All, .. FailsafeTests.All, .. OldDriveTests.All, .. NetworkTests.All, .. FlightTests.All, .. ShutdownTests.All, .. PanelTests.All, .. PipeTests.All, .. IceStorageTests.All, .. IceJoinedTests.All, .. IceSharedTests.All, .. OtherVersionTests.All, .. DockTests.All, .. ConvoyTests.All, .. WayUpTests.All, .. NoseTests.All, .. RiderTests.All, .. ReplicaTests.All, .. DriveTests.All, .. WarheadTests.All, .. SightTests.All, .. LookTests.All, .. ListTests.All, .. SafeZoneTests.All, .. TimerTests.All, .. WreckTests.All, .. BreakoutTests.All, .. OwnShipsTests.All, .. EscortTests.All, .. FindableTests.All, .. FastTravelTests.All, .. RightsTests.All, .. CompanyTests.All, .. FeelTests.All, .. BackTests.All, .. StationBlockTests.All, .. SaveTests.All, .. SuccessorTests.All, .. OtherPartsTests.All, .. PortTests.All];
    /// <summary>Not tests: only run when they are asked for by name.</summary>
    private static readonly TestCase[] OnRequest = [BlockSheets.Test];

    /// <param name="wanted">Numbers of the test page or parts of names, separated by commas. Empty: all of them.</param>
    public static IReadOnlyList<TestCase> Picked(string? wanted)
    {
        string[] parts = (wanted ?? "").Split([',', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length == 0 ? All : All.Concat(OnRequest).Where(t => parts.Any(p => int.TryParse(p, out int number) ? t.Numbers.Contains(number) : t.Name.Contains(p, StringComparison.OrdinalIgnoreCase))).ToArray();
    }

    public static int NumberOf(TestCase test) => All.Concat(OnRequest).TakeWhile(t => t.Name != test.Name).Count();
}
