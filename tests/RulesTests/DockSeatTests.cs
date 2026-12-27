using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class DockSeatTests
{
    private static readonly Vector3 Place = new(-52, -9, 37);

    private static Quaternion Turn(double degrees) => Quaternion.CreateFromAxisAngle(Vector3.Up, (float)(degrees * Math.PI / 180));

    private static DockSeat AtRest()
    {
        var seat = new DockSeat();
        for (int i = 0; i <= DockSeat.Settles; i++)
            seat.Learn(Place, Quaternion.Identity);
        return seat;
    }

    private static double? LooksFor(DockSeat seat, int frames, Vector3 at, double degrees = 0)
    {
        double? off = null;
        for (int i = 0; i < frames; i++)
            off = seat.Look(at, Turn(degrees));
        return off;
    }

    [Fact]
    public void Where_nothing_is_known_nothing_is_wrong()
    {
        var seat = new DockSeat();
        Assert.False(seat.Strays(Place, Quaternion.Identity));
        Assert.Null(LooksFor(seat, 100, Place));
    }

    [Fact]
    public void One_that_sits_right_is_left_alone()
    {
        DockSeat seat = AtRest();
        Assert.False(seat.Strays(Place + new Vector3(0.1f, 0, 0), Turn(1)));
        Assert.Null(LooksFor(seat, 100, Place + new Vector3(0.02f, 0, 0), 0.2));
    }

    [Fact]
    public void One_that_heard_of_a_move_before_its_ship_goes_with_the_ship()
    {
        DockSeat seat = AtRest();
        Assert.True(seat.Strays(Place + new Vector3(0, 0, 10_000_000), Quaternion.Identity));
        Assert.True(seat.Strays(Place + new Vector3(0, 0, 68f / 60), Quaternion.Identity)); // (one step late at 68 m/s)
        Assert.True(seat.Strays(Place, Turn(20)));
        Assert.True(seat.Strays(new Vector3(float.NaN, 0, 0), Quaternion.Identity));
    }

    [Fact]
    public void One_that_stays_off_is_told_after_a_few_frames_and_then_again()
    {
        DockSeat seat = AtRest();
        Vector3 off = Place + new Vector3(0, 0, 8.59f);
        Assert.Null(LooksFor(seat, DockSeat.Patience - 1, off));
        Assert.Equal(8.59, LooksFor(seat, 1, off)!.Value, 2);
        Assert.Null(LooksFor(seat, 1, off));
        Assert.NotNull(LooksFor(seat, DockSeat.Patience - 1, off));
    }

    [Fact]
    public void Off_for_a_moment_is_nothing()
    {
        DockSeat seat = AtRest();
        for (int i = 0; i < 20; i++)
        {
            Assert.Null(LooksFor(seat, DockSeat.Patience - 1, Place + new Vector3(3, 0, 0)));
            Assert.Null(seat.Look(Place, Quaternion.Identity));
        }
    }

    [Theory]
    [InlineData(0.05)] // m/s: hardly to be seen
    [InlineData(0.5)]
    [InlineData(5)]
    public void A_piston_at_work_shown_late_is_no_fault(double speed)
    {
        const int late = 9; // frames
        var seat = new DockSeat();
        for (int i = 0; i < 600; i++)
        {
            Vector3 Out(int frame) => Place + new Vector3(0, (float)(speed * frame / 60), 0);
            seat.Learn(Out(i), Quaternion.Identity);
            Assert.False(seat.Strays(Out(i - late), Quaternion.Identity));
            Assert.Null(seat.Look(Out(i - late), Quaternion.Identity));
        }
        Assert.True(seat.Strays(Place + new Vector3(0, 0, 10_000_000), Quaternion.Identity)); // (but it goes through a wormhole with its ship)
    }

    [Fact]
    public void Nor_is_a_rotor_that_spins()
    {
        var seat = new DockSeat();
        for (int i = 0; i < 600; i++)
        {
            seat.Learn(Place, Turn(6 * i));
            Assert.False(seat.Strays(Place, Turn(6 * (i - 9))));
            Assert.Null(seat.Look(Place, Turn(6 * (i - 9))));
        }
    }

    [Fact]
    public void Once_a_piston_stands_still_it_is_watched_again()
    {
        DockSeat seat = AtRest();
        Vector3 further = Place + new Vector3(0, 2, 0);
        seat.Learn(further, Quaternion.Identity);
        Assert.Null(LooksFor(seat, 50, Place));
        for (int i = 0; i < DockSeat.Settles; i++)
            seat.Learn(further, Quaternion.Identity);
        Assert.Equal(2, LooksFor(seat, DockSeat.Patience, Place)!.Value, 3);
    }
}
