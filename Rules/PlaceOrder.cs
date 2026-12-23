namespace WormholeDrive.Rules;

/// <summary>One line of the list as it is drawn: a heading (no row), or a place.</summary>
public readonly record struct PlaceLine(string Heading, PlaceRow? Row);

/// <summary>
/// In which order a player's places stand: straight ahead, where the ship came from, favourites, what is in reach, what isn't; in each
/// the nearest first. While somebody points at the list nothing in it moves, so that nobody picks the wrong place because the ship did.
/// </summary>
public static class PlaceOrder
{
    public const string Favourites = "Favourites", InReach = "In reach", OutOfReach = "Out of reach", Others = "Others";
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
            if (group.Key > 1 && (picks || lines.Count > 0 || group.Key == 2)) // (all that is known and nothing else needs no heading)
                lines.Add(new PlaceLine(group.Key switch { 2 => Favourites, 3 => picks ? InReach : Others, _ => OutOfReach }, null));
            foreach (PlaceRow row in group.OrderBy(r => r.Km ?? double.MaxValue).ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(r => r.Id, StringComparer.Ordinal))
                lines.Add(new PlaceLine("", row));
        }
        return lines;
    }

    /// <summary>The same lines as they stand, with what is known of them now. What has gone goes; what is new waits until nobody points at the list.</summary>
    public static List<PlaceLine> Held(IReadOnlyList<PlaceLine> before, IReadOnlyCollection<PlaceRow> rows)
    {
        Dictionary<string, PlaceRow> now = rows.ToDictionary(r => r.Id);
        now[Ahead.Id] = Ahead;
        return before.Where(l => l.Row == null || now.ContainsKey(l.Row.Id)).Select(l => l.Row == null ? l : l with { Row = now[l.Row.Id] }).ToList();
    }

    public static bool Matches(PlaceRow row, string? search) => (search ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .All(word => new[] { row.Name, row.Sub, row.Why ?? "" }.Any(t => t.Contains(word, StringComparison.CurrentCultureIgnoreCase)));

    private static int Group(PlaceRow row, bool picks) => row.Id == Ahead.Id ? 0 : row.Id == PlaceBook.Back ? 1 : row.Star ? 2 : row.Why == null || !picks ? 3 : 4;
}
