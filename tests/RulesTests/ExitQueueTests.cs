using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class ExitQueueTests
{
    private const double Deep = 240; // metres behind the opening a ship's nose starts

    private static Outbound Ship(double length, double speed = 250, double slowTo = 50, double aside = 0, double width = 60) =>
        new(new Vector3D(aside, 0, 0), width / 2, length, Deep + length, speed, slowTo);

    /// <summary>How far a ship's nose is past the opening, so long after it began to come out: the server's own sums.</summary>
    private static double Nose(Outbound ship, double t)
    {
        double at = -Deep;
        for (double s = 0; s < t; s += 0.02)
            at += 0.02 * ArrivalSpeed.At(ship.Speed, ship.SlowTo, s - ship.Seconds);
        return at;
    }

    /// <summary>All of them wait at once. When each comes out, and the longest anyone had been held up at the front.</summary>
    private static (List<double> Out, double Jam) Run(params Outbound[] ships)
    {
        var queue = new ExitQueue();
        var left = new List<double>();
        double jam = 0;
        for (double now = 0; left.Count < ships.Length && now < 1000; now += 0.05)
        {
            for (int i = left.Count; i < ships.Length; i++)
                jam = Math.Max(jam, queue.Waited(1, i, ships[i], now));
            queue.Forget(now);
            if (!queue.Free(1, ships[left.Count], now))
                continue;
            queue.Leaves(1, left.Count, ships[left.Count], now);
            left.Add(now);
        }
        return (left, jam);
    }

    [Fact]
    public void Ten_long_ships_at_a_station_come_out_behind_each_other_and_none_is_pushed_out()
    {
        (List<double> left, double jam) = Run([.. Enumerable.Repeat(Ship(200), 10)]);
        Assert.Equal(10, left.Count);
        Assert.InRange(jam, 0, 1); // (45 s would push it out)
        Assert.InRange(left[^1], 30, 60);
    }

    [Theory]
    [InlineData(200, 250, 200, 250)]
    [InlineData(30, 250, 600, 250)]
    [InlineData(600, 250, 30, 250)]
    [InlineData(100, 60, 100, 500)]
    [InlineData(100, 500, 100, 60)]
    [InlineData(200, 40, 200, 40)]
    public void Nobody_runs_into_the_one_that_was_slowed_ahead(double length1, double speed1, double length2, double speed2)
    {
        Outbound first = Ship(length1, speed1), second = Ship(length2, speed2);
        (List<double> left, _) = Run(first, second);
        for (double t = left[1]; t < left[1] + second.Seconds + ArrivalSpeed.Within + 5; t += 0.1)
        {
            double gap = Nose(first, t - left[0]) - length1 - Nose(second, t - left[1]);
            Assert.True(gap > 5 || speed1 < 50 && speed2 > speed1, $"{gap:0} m between them {t - left[1]:0.0} s after the second came out");
        }
    }

    [Fact]
    public void Where_nobody_is_slowed_the_next_waits_as_long_as_it_always_did()
    {
        Outbound ship = Ship(200, slowTo: 0);
        (List<double> left, _) = Run(ship, ship, ship);
        Assert.InRange(left[1] - left[0], ship.Seconds + 1, ship.Seconds + 1.06);
        Assert.InRange(left[2] - left[1], ship.Seconds + 1, ship.Seconds + 1.06);
        // A creeping one is given 15 s, and no more.
        var queue = new ExitQueue();
        queue.Leaves(1, 1, Ship(200, speed: 5, slowTo: 0), 0);
        Assert.False(queue.Free(1, ship, 14.9));
        Assert.True(queue.Free(1, ship, 15));
    }

    [Fact]
    public void Two_that_fit_beside_each_other_come_out_together()
    {
        var queue = new ExitQueue();
        queue.Leaves(1, 1, Ship(200, aside: -40), 0);
        Assert.True(queue.Free(1, Ship(200, aside: 31), 0));    // 71 m apart, 60 m wide
        Assert.False(queue.Free(1, Ship(200, aside: 29), 0));   // 9 m to spare
        Assert.True(queue.Free(2, Ship(200, aside: -40), 0));   // another opening
    }

    [Fact]
    public void Only_the_first_in_line_with_the_way_free_is_in_a_jam()
    {
        var queue = new ExitQueue();
        Outbound ship = Ship(200, slowTo: 0);
        Assert.Equal(0, queue.Waited(1, 7, ship, 0));
        Assert.Equal(0, queue.Waited(1, 8, ship, 0));
        Assert.Equal(20, queue.Waited(1, 7, ship, 20));
        Assert.Equal(0, queue.Waited(1, 8, ship, 20));
        queue.Gone(7); // (gone some other way)
        Assert.Equal(0, queue.Waited(1, 8, ship, 21));
        Assert.Equal(9, queue.Waited(1, 8, ship, 30));
        queue.Leaves(1, 9, ship, 30);
        Assert.Equal(0, queue.Waited(1, 8, ship, 31));
    }

    [Fact]
    public void A_ship_is_slowed_within_three_seconds_and_never_sped_up()
    {
        Assert.Equal(250, ArrivalSpeed.At(250, 50, -1));
        Assert.Equal(250, ArrivalSpeed.At(250, 50, 0));
        Assert.Equal(150, ArrivalSpeed.At(250, 50, 1.5), 6);
        Assert.Equal(50, ArrivalSpeed.At(250, 50, 3), 6);
        Assert.Equal(50, ArrivalSpeed.At(250, 50, 60), 6);
        Assert.Equal(30, ArrivalSpeed.At(30, 50, 60));
        Assert.Equal(250, ArrivalSpeed.At(250, 0, 60));
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("-1", 0)]
    [InlineData("5", 10)]
    [InlineData("10", 10)]
    [InlineData("500", 500)]
    [InlineData("900", 500)]
    public void The_speed_at_a_station_is_one_that_makes_sense_or_none(string written, double counts) =>
        Assert.Equal(counts, WormholeConfig.Parse($"{{\"StationArrivalSpeed\": {written}}}").StationArrivalSpeed);
}
