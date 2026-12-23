using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class PlaceOrderTests
{
    private static readonly PlaceRow
        Shop = new("s:Shop", "Shop", "station, gates to Palatine") { Km = 1200, Star = true, Own = true },
        Home = new("p:1", "Home", "set point") { Km = 86, Star = true, Own = true },
        Near = new("s:Near", "Vallis Reach", "station") { Km = 310, Own = true },
        Next = new("s:Next", "Byblos Station", "station") { Km = 310, Own = true },
        Far = new("s:Far", "Caligo Station", "station") { Km = 3380, Why = "too far: 2 jumps", Own = true },
        Mine = new("p:2", "Old Mine", "set point") { Km = 4, Why = "too near: fly there", Own = true },
        Back = new(PlaceBook.Back, "Back to where I came from", "") { Km = 520 };
    private static readonly PlaceRow[] All = [Far, Near, Back, Mine, Shop, Next, Home];

    private static string Text(IEnumerable<PlaceLine> lines) => string.Join(" | ", lines.Select(l => l.Row?.Name ?? l.Heading.ToUpperInvariant()));

    [Fact]
    public void Blind_then_back_favourites_in_reach_out_of_reach_and_the_nearest_first() =>
        Assert.Equal("Blind | Back to where I came from | FAVOURITES | Home | Shop | IN REACH | Byblos Station | Vallis Reach | OUT OF REACH | Old Mine | Caligo Station", Text(PlaceOrder.Lines(All, true)));

    [Fact]
    public void In_a_list_that_is_only_read_nothing_is_offered_or_out_of_reach() =>
        Assert.Equal("FAVOURITES | Home | Shop | OTHERS | Old Mine | Byblos Station | Vallis Reach | Caligo Station", Text(PlaceOrder.Lines([.. All.Where(r => r != Back)], false)));

    [Fact]
    public void One_group_in_a_list_that_is_only_read_needs_no_heading() => Assert.Equal("Old Mine | Vallis Reach", Text(PlaceOrder.Lines([Near, Mine], false)));

    [Fact]
    public void An_empty_heading_never_stands_there() => Assert.Equal("Blind", Text(PlaceOrder.Lines([], true)));

    [Fact]
    public void While_somebody_points_at_the_list_only_its_numbers_change()
    {
        List<PlaceLine> before = PlaceOrder.Lines(All, true);
        PlaceRow nearer = Far with { Km = 90, Why = null }, added = Near with { Id = "s:New", Name = "New" };
        List<PlaceLine> held = PlaceOrder.Held(before, [.. All.Where(r => r != Far && r != Mine), nearer, added]);
        Assert.Equal(Text(before).Replace("Old Mine | ", ""), Text(held));
        Assert.Equal(nearer, held[^1].Row);
    }
}
