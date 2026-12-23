using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>Docked ships in the tunnel: the push that drives them all doesn't set them drifting, nor does what watches over them.</summary>
public class DockGuardTests
{
    private const double Tick = 1 / 60.0;

    /// <summary>Flies so many seconds with a drift that <paramref name="off"/> gives from the time and how often they were put back.</summary>
    private static (DockGuard Guard, int Times) Fly(double seconds, Func<double, int, double> off)
    {
        var guard = new DockGuard();
        int times = 0;
        for (double t = 0; t < seconds; t += Tick)
            if (guard.Look(t, off(t, times), 0))
                times++;
        return (guard, times);
    }

    [Fact]
    public void It_never_touches_ships_that_sit_where_they_sat()
    {
        Assert.Equal(0, Fly(600, (t, _) => 0.03 * Math.Abs(Math.Sin(t * 40))).Times); // the tremble of the reckoning, ten minutes long
    }

    [Fact]
    public void One_odd_step_is_not_a_drift() => Assert.Equal(0, Fly(60, (t, _) => (int)(t * 60) % 20 < 3 ? 2 : 0).Times);

    [Fact]
    public void A_ship_that_slipped_is_put_back_once() 
    {
        (DockGuard guard, int times) = Fly(60, (t, put) => t < 5 || put > 0 ? 0 : 7.98);
        Assert.Equal(1, times);
        Assert.False(guard.GaveUp);
        Assert.Equal(7.98, guard.Furthest);
    }

    [Fact]
    public void If_putting_back_does_not_help_it_stops_for_good()
    {
        (DockGuard guard, int times) = Fly(600, (_, _) => 1.5);
        Assert.Equal(1, times);
        Assert.True(guard.GaveUp);
    }

    [Fact]
    public void If_putting_back_makes_it_worse_it_stops_for_good() => Assert.Equal(1, Fly(600, (_, put) => 0.2 + put).Times);

    [Fact]
    public void It_does_not_fight_something_that_keeps_pushing()
    {
        double since = 0; int seen = 0;
        (DockGuard guard, int times) = Fly(600, (t, put) => { if (put != seen) (seen, since) = (put, t); return (t - since) * 0.05; });
        Assert.Equal(DockGuard.Most, times);
        Assert.True(guard.GaveUp);
    }

    [Fact]
    public void What_was_torn_off_is_not_hauled_back() => Assert.Equal(0, Fly(60, (t, _) => t * 30 + 26).Times);

    [Fact]
    public void Numbers_that_are_none_do_nothing()
    {
        var guard = new DockGuard();
        for (int i = 0; i < 100; i++)
            Assert.False(guard.Look(i, double.NaN, double.PositiveInfinity));
    }

    // The game (MultiEntitySharedMotionSessionComponent.ApplyPendingVelocityChanges) moves ships docked to each other as one body. It adds
    // up what each one's own speed changed by, times its mass, and the turning that gives about the middle of them all.
    private static readonly (Vector3D At, double Mass)[] Ships = [(new(0, 0, 0), 4_000_000), (new(38, 6, -12), 900_000), (new(-21, -9, 30), 60_000)];

    private static (Vector3D Speed, Vector3D Twist) Push(Func<int, Vector3D> change)
    {
        double mass = Ships.Sum(s => s.Mass);
        Vector3D middle = Ships.Aggregate(Vector3D.Zero, (sum, s) => sum + s.At * s.Mass) / mass, push = Vector3D.Zero, twist = Vector3D.Zero;
        for (int i = 0; i < Ships.Length; i++)
        {
            push += change(i) * Ships[i].Mass;
            twist += Vector3D.Cross(Ships[i].At - middle, change(i) * Ships[i].Mass);
        }
        return (push / mass, twist / mass);
    }

    [Fact]
    public void Pushing_every_ship_alike_moves_them_all_as_fast_and_twists_nothing()
    {
        var speed = new Vector3D(3, -1, 55);
        (Vector3D gets, Vector3D twist) = Push(_ => speed);
        Assert.True((gets - speed).Length() < 1e-9);
        Assert.True(twist.Length() < 1e-9);
    }

    [Fact]
    public void Pushing_the_carrier_alone_would_have_been_too_slow_and_twisted_them()
    {
        (Vector3D gets, Vector3D twist) = Push(i => i == 0 ? new Vector3D(0, 0, 55) : Vector3D.Zero);
        Assert.True(gets.Z < 46);
        Assert.True(twist.Length() > 1);
    }

    [Fact]
    public void In_a_turn_each_gets_the_speed_of_its_own_spot_so_the_middle_goes_as_a_rigid_ship_would()
    {
        Vector3D speed = new(0, 0, 55), turning = new(0.02, 0.1, 0);
        double mass = Ships.Sum(s => s.Mass);
        Vector3D middle = Ships.Aggregate(Vector3D.Zero, (sum, s) => sum + s.At * s.Mass) / mass;
        (Vector3D gets, _) = Push(i => Footing.FloorSpeed(speed, turning, Ships[0].At, Ships[i].At));
        Assert.True((gets - Footing.FloorSpeed(speed, turning, Ships[0].At, middle)).Length() < 1e-9);
    }
}
