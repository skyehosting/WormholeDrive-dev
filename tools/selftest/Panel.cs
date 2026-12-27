using System.Globalization;
using WormholeDrive.Game.Drive;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>A drive's control panel, as a player has it open: the very lines they read, kept up to date because somebody looks.</summary>
internal sealed class Panel(Placed block)
{
    public WormholeDriveComponent Drive { get; } = block.Get<WormholeDriveComponent>();

    public PanelView View
    {
        get
        {
            Drive.WatchedAt = Environment.TickCount64;
            return PanelView.Of(Drive);
        }
    }

    /// <summary>The drives of the tests on other stations that it lists. (In a player's world there are others as well: NPC stations have gates.)</summary>
    public string[] Offers => [.. View.Destinations.Where(d => d.Contains(Yard.Called))];

    public string Text => string.Join(" | ", View.Needs.Select(n => n.Text).Prepend(View.Status.ReplaceLineEndings(" / ")));

    /// <summary>Whether a line has this number in it, written as this PC writes numbers.</summary>
    public bool Shows(double amount) => Text is var text && (text.Contains(amount.ToString("N0", CultureInfo.CurrentCulture)) || text.Contains(amount.ToString("N0", CultureInfo.InvariantCulture)));

    public bool Says(string words) => Text.Contains(words, StringComparison.OrdinalIgnoreCase);
}
