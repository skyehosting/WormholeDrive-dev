using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class DriveLightTests
{
    private static readonly DriveStands Waiting = new(On: true, Busy: false, Cooled: 1, Rested: 1, Charged: 1);

    [Fact]
    public void Blue_when_ready_orange_while_it_works_red_while_it_recovers_dark_when_off()
    {
        Assert.Equal(new DriveLight(Lamp.Ready, 40, 500), DriveLight.Of(Waiting, 500));
        Assert.Equal(Lamp.Active, DriveLight.Of(Waiting with { Busy = true, Charged = 0.2, Cooled = 0 }, 500).Lamp);
        Assert.Equal(Lamp.Off, DriveLight.Of(Waiting with { On = false, Busy = true }, 500).Lamp);
        foreach (DriveStands behind in new[] { Waiting with { Cooled = 0.5 }, Waiting with { Rested = 0.5 }, Waiting with { Charged = 0.5 } })
            Assert.Equal(new DriveLight(Lamp.Recharging, 20, 500), DriveLight.Of(behind, 500));
    }

    [Fact]
    public void The_gauge_shows_what_is_furthest_behind_and_is_never_full_before_it_is_ready()
    {
        Assert.Equal(4, DriveLight.Of(Waiting with { Cooled = 0.9, Rested = 0.1, Charged = 0.7 }, 500).Full);
        Assert.Equal(new DriveLight(Lamp.Recharging, 39, 500), DriveLight.Of(Waiting with { Charged = 0.9999 }, 500));
        Assert.Equal(0, DriveLight.Of(Waiting with { Charged = double.NaN }, 500).Full);
    }

    [Theory]
    [InlineData(Lamp.Off, 0, 0, false), InlineData(Lamp.Recharging, 40, 131_071, true), InlineData(Lamp.Ready, 40, 100_000, true), InlineData(Lamp.Ready, 40, 500, true), InlineData(Lamp.Active, 13, 1_250, false)]
    public void It_goes_to_the_shader_in_one_number_that_turns_no_picture(Lamp lamp, int full, int km, bool onGlass)
    {
        int told = new DriveLight(lamp, full, km).Told(onGlass);
        Assert.True(told > 3); // (1, 2 and 3 turn a panel's picture: LCDInputs.hlsli, RotateUV)
        // As DriveLight.hlsl, Read, takes it apart.
        Assert.Equal((int)lamp, told & 3);
        Assert.Equal(full, told >> 2 & 63);
        Assert.Equal(km, told >> 8 & 131071);
        Assert.Equal(onGlass, (told >> 25 & 1) != 0);
    }

    [Fact]
    public void It_travels_and_an_older_game_passes_over_it()
    {
        var light = new DriveLightNews("one", new Spot(1, 2, 3), new Spot(0.125, 0, -4), Lamp.Recharging, 12, 480);
        Assert.Equal(light, News.Parse(new News { Light = light }.ToJson())!.Light);
        Assert.Null(News.Parse("""{"V":11,"SomethingNewer":{"A":1}}""")!.Light);
        Assert.True(DriveLightNews.Lasts > 3 * DriveLightNews.Again); // (two may get lost)
    }

    [Fact]
    public void Only_drives_with_models_of_our_own_have_such_lights()
    {
        Assert.All(new[] { DriveSize.Small, DriveSize.Large, DriveSize.Station }, size => Assert.Null(DriveLook.Of(size)));
        Assert.All(new[] { DriveSize.Performance, DriveSize.Industrial, DriveSize.Military }.Select(size => DriveLook.Of(size)!), look =>
            Assert.True(look.Loud(Lamp.Active) > look.Loud(Lamp.Recharging) && look.Loud(Lamp.Recharging) > look.Loud(Lamp.Ready) && look.Loud(Lamp.Ready) > 0 && look.Loud(Lamp.Off) == 0));
    }
}
