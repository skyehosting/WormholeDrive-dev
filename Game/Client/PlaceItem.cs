using System.ComponentModel;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>One line of the list on screen. It stays the same object while what it says changes, so that it keeps its place, and whoever has marked it their mark.</summary>
internal sealed class PlaceItem : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs Everything = new("");
    private (PlaceLine Line, bool Picks, bool Chosen, bool Narrow) _now;

    public event PropertyChangedEventHandler? PropertyChanged;

    public PlaceLine Line => _now.Line;
    public PlaceRow? Row => _now.Line.Row;

    public bool IsHeading => Row == null;
    public bool IsRow => Row != null;
    public string Heading => _now.Line.Heading;
    public string Name => Row?.Name ?? "";
    /// <summary>What the drive is set to.</summary>
    public bool Chosen => _now.Chosen;
    public bool CanPick => _now.Picks && Row is { Why: null };
    public bool CanNotPick => _now.Picks && Row is { Why: not null };
    public bool Star => Row?.Star == true;
    /// <summary>How far, at the end of the first line; in a narrow panel it stands in the second.</summary>
    public string Far => _now.Narrow ? "" : Kilometres;
    public string Sub => string.Join(", ", new[] { _now.Narrow ? Kilometres : "", Row?.Sub ?? "", Row?.Why ?? "" }.Where(t => t.Length > 0));
    public bool HasSub => Sub.Length > 0;
    public double Shade => Row is { Why: not null } ? 0.55 : 1;

    private string Kilometres => Row?.Km is { } km ? RoughKm.Text(km) : "";

    /// <param name="picks">Whether this list is one to pick from; else it is only read.</param>
    /// <param name="chosen">The drive is set to it.</param>
    public void Say(PlaceLine line, bool picks, bool chosen, bool narrow)
    {
        if (_now == (line, picks, chosen, narrow))
            return;
        _now = (line, picks, chosen, narrow);
        PropertyChanged?.Invoke(this, Everything);
    }
}
