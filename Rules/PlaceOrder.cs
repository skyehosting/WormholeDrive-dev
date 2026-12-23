namespace WormholeDrive.Rules;

/// <summary>One line of the list as it is drawn: a heading (no row), or a place.</summary>
public readonly record struct PlaceLine(string Heading, PlaceRow? Row);

/// <summary>
/// In which order a player's places stand: straight ahead, where the ship came from, what others offer them, favourites, what is in reach, signatures, what is out
/// of reach, the player's own GPS entries; in each the nearest first, of signatures the newest. While somebody points at the list nothing in it moves, so that nobody picks the wrong place because the ship did.
/// </summary>
public static class PlaceOrder
{
    public const string Favourites = "Favourites", InReach = "In reach", OutOfReach = "Out of reach", Others = "Others", Signatures = "Signatures", Offers = "Offered to you", Gps = "Your GPS entries";
    /// <summary>The first line: no place at all.</summary>
    public static readonly PlaceRow Ahead = new("", "Straight ahead, as far as the slider says", "");

    /// <param name="picks">Whether anything can be picked in this list.</param>
    /// <param name="search">Any part of a name, of what a place is, or of why it can't be flown to.</param>
    public static List<PlaceLine> Lines(IReadOnlyCollection<PlaceRow> rows, bool picks, string? search)
    {
        List<PlaceRow> found = (picks ? rows.Prepend(Ahead) : rows).Where(r => Matches(r, search)).ToList();
        var lines = new List<PlaceLine>();
        foreach (IGrouping<int, PlaceRow> group in found.GroupBy(r => Group(r, picks)).OrderBy(g => g.Key))
        {
            if (group.Key > 1 && (picks || lines.Count > 0 || group.Key is 2 or 3 or 5 or 7)) // (all that is known and nothing else needs no heading)
                lines.Add(new PlaceLine(group.Key switch { 2 => Offers, 3 => Favourites, 4 => picks ? InReach : Others, 5 => Signatures, 7 => Gps, _ => OutOfReach }, null));
            foreach (PlaceRow row in group.OrderByDescending(r => r.Heard ?? 0).ThenBy(r => r.Km ?? double.MaxValue).ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(r => r.Id, StringComparer.Ordinal))
                lines.Add(new PlaceLine("", row));
        }
        return lines;
    }

    /// <summary>Without the player's GPS entries, unless they want to see them or look for something: there may be hundreds. What is picked stays.</summary>
    public static IReadOnlyCollection<PlaceRow> Folded(IReadOnlyCollection<PlaceRow> rows, bool gps, string? search, string? goal) =>
        gps || !string.IsNullOrWhiteSpace(search) ? rows : rows.Where(r => r.Gps != true || r.Id == goal).ToList();

    /// <summary>The same lines as they stand, with what is known of them now. What has gone goes; what is new waits until nobody points at the list.</summary>
    public static List<PlaceLine> Held(IReadOnlyList<PlaceLine> before, IReadOnlyCollection<PlaceRow> rows)
    {
        Dictionary<string, PlaceRow> now = rows.ToDictionary(r => r.Id);
        now[Ahead.Id] = Ahead;
        return before.Where(l => l.Row == null || now.ContainsKey(l.Row.Id)).Select(l => l.Row == null ? l : l with { Row = now[l.Row.Id] }).ToList();
    }

    public static bool Matches(PlaceRow row, string? search) => (search ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .All(word => new[] { row.Name, row.Sub, row.Why ?? "" }.Any(t => t.Contains(word, StringComparison.CurrentCultureIgnoreCase)));

    private static int Group(PlaceRow row, bool picks) => row.Id == Ahead.Id ? 0 : row.Id == PlaceBook.Back ? 1 : row.Offer == true ? 2 : row.Gps == true ? 7 : row.Heard != null ? 5 : row.Star ? 3 : row.Why == null || !picks ? 4 : 6;
}
