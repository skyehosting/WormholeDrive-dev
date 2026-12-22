using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>
/// The glass of a ship that goes through an opening of 50 m, told of it by Rules/GlassCut.cs and cut off there by WormholeGlass.hlsl:
/// it must go by the rule that hides the flames (Rules/GoneIn.cs) and the hull (the shroud), or a window would show without its ship.
/// </summary>
public class GlassCutTests
{
    // WormholeGlass.hlsl's own sum, line for line (OutOfSight, and the eye from the middle of the opening).
    private static bool OutOfSight(Vector3D eyeAt, Vector3D glassAt, GlassCut o)
    {
        Vector3D eye = eyeAt - o.Stands, at = glassAt - o.Stands;
        double from = Vector3D.Dot(eye, o.Way), to = Vector3D.Dot(at, o.Way);
        if (o.Radius <= 0 || (o.Inside && from > 0)) return false;
        bool gone = to > 0;
        bool through = gone != (from > 0) && (eye + (at - eye) * (from / (from - to))).Length() < o.Open;
        if (!gone) return through;
        return !through && to < 8 * o.Radius && (at - o.Way * to).Length() < 1.2 * o.Radius;
    }

    private static readonly Vector3D Stands = new(4e6, -2e5, 7e6), Way = Vector3D.Normalize(new Vector3D(1, 2, -3));
    private static readonly Vector3D Across = Vector3D.Normalize(Vector3D.Cross(Way, new Vector3D(0, 1, 0))), Up = Vector3D.Cross(Way, Across);
    private const double Radius = 50;

    private static GlassCut Opening(double stage = 1, bool inside = false) => GlassCut.Of(Stands, Way * 7, Radius, stage, 22, inside);
    /// <summary>A spot so far behind the opening, and so far off its axis, in metres.</summary>
    private static Vector3D Spot(double deep, double off, double up = 0) => Stands + Way * deep + Across * off + Up * up;

    [Fact]
    public void Glass_that_has_gone_in_is_hidden_just_where_a_flame_beside_it_is()
    {
        var random = new Random(5);
        int hidden = 0, seen = 0;
        for (int i = 0; i < 20000; i++)
        {
            Vector3D eye = Spot(1200 * random.NextDouble() - 600, 800 * random.NextDouble() - 400, 800 * random.NextDouble() - 400);
            Vector3D glass = Spot(500 * random.NextDouble() + 0.01, 140 * random.NextDouble() - 70, 140 * random.NextDouble() - 70);
            bool gone = GoneIn.Hidden(eye - Stands, glass - Stands, Way, Radius, 8, 1.2, aboard: false);
            Assert.Equal(gone, OutOfSight(eye, glass, Opening()));
            (hidden, seen) = gone ? (hidden + 1, seen) : (hidden, seen + 1);
        }
        Assert.True(hidden > 1000 && seen > 1000, $"{hidden} hidden, {seen} seen");
    }

    [Fact]
    public void A_window_that_slides_in_is_seen_through_the_opening_until_its_edge_stands_before_it()
    {
        Vector3D beside = Spot(-40, 200);   // (50 m from the middle the look at a window 10 m off the axis passes the edge as that is 10.67 m in)
        Assert.False(OutOfSight(beside, Spot(-1, 10), Opening()));
        Assert.False(OutOfSight(beside, Spot(10.6, 10), Opening()));
        Assert.True(OutOfSight(beside, Spot(10.8, 10), Opening()));
    }

    [Fact]
    public void What_is_still_out_is_hidden_only_by_the_back_of_the_opening()
    {
        Vector3D window = Spot(-20, 10);
        Assert.False(OutOfSight(Spot(-200, 30), window, Opening()));   // from in front
        Assert.False(OutOfSight(Spot(60, 300), window, Opening()));    // from behind, past the edge
        Assert.True(OutOfSight(Spot(200, 10), window, Opening()));     // from behind: the opening's back stands before it
    }

    [Fact]
    public void The_crew_see_their_own_glass_all_the_way()
    {
        Vector3D bow = Spot(30, 5);
        Assert.False(OutOfSight(Spot(-5, 0), bow, Opening(inside: true)));    // the bow is in, their eyes aren't: they look at it through the opening
        Assert.False(OutOfSight(Spot(0.01, 0), bow, Opening(inside: true)));  // and now they are in too
        Assert.False(OutOfSight(Spot(40, 5), Spot(-30, 5), Opening(inside: true))); // looking back at the stern, still out
        Assert.True(OutOfSight(Spot(40, 300), bow, Opening()));               // their view out there beside it is one like any other
        Assert.True(OutOfSight(Spot(-40, 300), bow, Opening(inside: true)));  // and so it is from in front
    }

    [Fact]
    public void Nothing_told_nothing_hidden() => Assert.False(OutOfSight(Spot(-40, 200), Spot(30, 5), default));

    [Fact]
    public void As_the_opening_gives_way_what_is_in_there_goes_and_what_is_out_stays()
    {
        Vector3D front = Spot(-200, 0);
        Assert.False(OutOfSight(front, Spot(30, 5), Opening(stage: 1.1)));    // its edge still stands
        Assert.True(OutOfSight(front, Spot(30, 5), Opening(stage: 1.7)));
        Assert.False(OutOfSight(front, Spot(-30, 5), Opening(stage: 1.7)));
    }

    [Fact]
    public void It_is_told_the_same_from_one_frame_to_the_next()
    {
        Assert.Equal(Opening(), Opening());
        Assert.Equal(Opening(stage: 1), Opening(stage: 1.05));   // begins to close: nothing of it has moved yet
        Assert.Equal(Opening(stage: 1.6), Opening(stage: 1.7));  // and as it does it isn't told of every bit
        Assert.NotEqual(Opening(), Opening(inside: true));
    }

    [Fact]
    public void Of_too_many_the_nearest_are_told_and_a_look_round_changes_nothing()
    {
        GlassCut[] all = new[] { 900, 100, 5000, 300, 40, 700 }.Select(far => GlassCut.Of(Stands + Way * far, Way, Radius, 1, 22, false)).ToArray();
        GlassCut[] told = GlassCut.Told(all, Stands);
        Assert.Equal(new[] { all[1], all[3], all[4], all[5] }, told);
        Assert.Equal(told, GlassCut.Told(all, Stands + Way * 150));   // others are the nearest now, but the same four
        Assert.Equal(all[..3], GlassCut.Told(all[..3], Stands));
    }
}
