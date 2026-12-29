using System.Globalization;
using System.Text.Json;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>When a drive pulls ice into its own storage: seldom, and then to the brim.</summary>
public class IceFillTests
{
    private const double Long = double.PositiveInfinity; // since the last time: never yet

    [Theory]
    [InlineData(0, true)]
    [InlineData(4_499, true)]
    [InlineData(4_500, false)]  // half full: that lasts for a while
    [InlineData(9_000, false)]
    [InlineData(9_001, false)]  // more than fits, by hand or by another version's size: nothing to do, and nothing to go wrong
    public void It_fills_up_once_it_is_under_half(double holds, bool due) => Assert.Equal(due, IceFill.Due(holds, 9_000, 25, Long));

    /// <summary>A server that has a degree cost ten times the ice: half of a small storage is gone in one go.</summary>
    [Fact]
    public void It_fills_up_too_when_the_next_lot_is_more_than_it_has()
    {
        Assert.True(IceFill.Due(2_000, 3_500, 2_500, Long));
        Assert.False(IceFill.Due(3_500, 3_500, 5_000, Long)); // full already: the rest comes straight out of the containers
    }

    /// <summary>With empty containers it stays under half to the end: they aren't gone through at every step for that.</summary>
    [Fact]
    public void It_tries_only_every_other_second()
    {
        Assert.False(IceFill.Due(0, 9_000, 25, 1.9));
        Assert.True(IceFill.Due(0, 9_000, 25, IceFill.Every));
    }

    /// <summary>What is in it carries every generator over that time, at the most ice it can use: the straight way out of the containers is only for a server's own figures.</summary>
    [Theory]
    [InlineData(DriveSize.Performance)]
    [InlineData(DriveSize.Industrial)]
    [InlineData(DriveSize.Military)]
    [InlineData(DriveSize.PrototechPerformance)]
    [InlineData(DriveSize.PrototechIndustrial)]
    [InlineData(DriveSize.PrototechMilitary)]
    public void Half_of_it_lasts_far_longer_than_the_time_between_two_tries(DriveSize size)
    {
        WormholeConfig rules = new WormholeConfig().For(size);
        double second = rules.Drive.CoolingPerSecond * new CoreHeat(rules).Load(rules.MaxMouthMetres) * rules.IcePerDegree, most = Most(size);
        Assert.True(most / 2 > 5 * IceFill.Every * second, $"{second:N0} kg a second out of {most:N0}");
    }

    /// <summary>One longest jump of the ship it is made for (tools/content/drives/ice_storage.py), give or take what a pilot sets.</summary>
    [Theory]
    [InlineData(DriveSize.Performance, 20)]
    [InlineData(DriveSize.Industrial, 50)]
    [InlineData(DriveSize.Military, 120)]
    [InlineData(DriveSize.PrototechPerformance, 30)]
    [InlineData(DriveSize.PrototechIndustrial, 75)]
    [InlineData(DriveSize.PrototechMilitary, 180)]
    public void A_full_one_is_enough_for_the_longest_jump_of_the_ship_it_is_for(DriveSize size, double shipMetres)
    {
        WormholeConfig rules = new WormholeConfig().For(size);
        double ice = JumpQuote.For(rules, rules.Drive.MaxKm, shipMetres * rules.MouthScale, 0).Ice, most = Most(size);
        Assert.InRange(ice, 0.85 * most, most);
    }

    /// <summary>The readmes and the block's own description say how much fits in, in words of their own: they must not be behind.</summary>
    [Fact]
    public void All_that_says_how_much_fits_in_is_right()
    {
        string readme = Read("README.md"), more = Read("docs", "README.md"), wiki = Read("docs", "wiki.html");
        foreach (DriveSize size in new[] { DriveSize.Performance, DriveSize.Industrial, DriveSize.Military, DriveSize.PrototechPerformance, DriveSize.PrototechIndustrial, DriveSize.PrototechMilitary, DriveSize.StationCage, DriveSize.StationVessel })
        {
            string most = Most(size).ToString("N0", CultureInfo.InvariantCulture);
            Assert.True(size.IsStation() || readme.Contains($"° | {most} kg | "), $"README.md: {size} holds {most} kg");
            Assert.True(more.Split("**Its own storage**")[1].Split("**Hydrogen**")[0].Contains(most), $"docs/README.md: {size} holds {most} kg");
            Assert.True(wiki.Contains($"<td>{most} kg</td>"), $"{size} holds {most} kg: run dotnet run -c Release --project tools/wiki");
            string told = Read("WormholeContent", "Content", "Texts", "WormholeDrive.loc-texts").Split($"\"WormholeDrive{size}Description\"")[1].Split('\n')[0];
            Assert.True(told.Contains($"up to {most} kg at a time into its own storage"), $"the description: {size} holds {most} kg");
        }
    }

    /// <summary>What fits into it, by the content that goes into the game.</summary>
    private static double Most(DriveSize size)
    {
        using JsonDocument read = JsonDocument.Parse(Read("WormholeContent", "Content", "Blocks", "WormholeDrive", $"WormholeDrive{size}_IceStorage.def"));
        return read.RootElement.GetProperty("$Value").GetProperty("MaxMass").GetDouble();
    }

    private static string Read(params string[] file) => File.ReadAllText(Path.Combine([AppContext.BaseDirectory.Split(Path.DirectorySeparatorChar + "tests" + Path.DirectorySeparatorChar)[0], .. file]));
}
