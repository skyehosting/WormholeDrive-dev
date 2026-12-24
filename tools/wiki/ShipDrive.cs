using WormholeDrive.Rules;

namespace WormholeDrive.Wiki;

/// <summary>What the wiki says of one of the ship drives besides what its rules do.</summary>
/// <param name="Metres">Wide, high and long.</param>
/// <param name="Usual">How wide a ship is that it is made for, in metres.</param>
internal sealed record ShipDrive(string Name, DriveSize Size, string Maker, string Metres, string Ports, string For, double Usual)
{
    public static readonly ShipDrive[] All =
    [
        new("Performance", DriveSize.Performance, "Vesper Driveworks", "1.5 x 1.5 x 2.5", "one small, at the back", "fighters and scouts", 25),
        new("Industrial", DriveSize.Industrial, "Karrow Heavy Works", "5 x 2.5 x 5", "one large, at the back", "haulers and miners", 60),
        new("Military", DriveSize.Military, "Halberd Ordnance", "5 x 7.5 x 7.5", "two large, at the back and on the right", "warships", 75),
    ];
}
