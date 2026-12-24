using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>What the six ship drives are for: Performance is quick and short, Military slow and far, Industrial between them; a Prototech drive does what its class does, better.</summary>
public class ShipDriveBalanceTests
{
    private static readonly WormholeConfig Rules = new WormholeConfig().Sane();
    private static readonly DriveSize[] Classes = [DriveSize.Performance, DriveSize.Industrial, DriveSize.Military], Prototechs = [DriveSize.PrototechPerformance, DriveSize.PrototechIndustrial, DriveSize.PrototechMilitary];

    public static TheoryData<DriveSize> Six => new([.. Classes, .. Prototechs]);

    private static DriveRules Of(DriveSize size) => Rules.For(size).Drive;

    private static void Climbs(IEnumerable<double> values, string what)
    {
        double[] all = [.. values];
        Assert.True(all.Zip(all.Skip(1)).All(p => p.First < p.Second), $"{what}: {string.Join(", ", all)}");
    }

    [Fact]
    public void From_class_to_class_drives_reach_further_and_are_slower()
    {
        foreach (DriveSize[] line in new[] { Classes, Prototechs })
        {
            Climbs(line.Select(d => Of(d).MaxKm), "reach");
            Climbs(line.Select(d => Rules.For(d).TripSeconds(1000)), "trip");
            Climbs(line.Select(d => Of(d).CapacitorMWh / Of(d).ChargeMW), "time to charge");
            Climbs(line.Select(d => 1 / Of(d).CoolingPerSecond), "time to cool");
            Climbs(line.Select(d => Of(d).PowerFactor), "power");
        }
    }

    [Fact]
    public void A_prototech_drive_is_better_than_its_class_in_everything_but_its_price()
    {
        foreach ((DriveSize plain, DriveSize proto) in Classes.Zip(Prototechs))
        {
            (DriveRules a, DriveRules b) = (Of(plain), Of(proto));
            Assert.All(new[] { b.MaxKm / a.MaxKm, b.ChargeMW / a.ChargeMW, b.CapacitorMWh / a.CapacitorMWh, b.CoolingPerSecond / a.CoolingPerSecond }, better => Assert.Equal(1.5, better, 9));
            Assert.True(b.SecondsPer1000Km < a.SecondsPer1000Km && b.PowerFactor < a.PowerFactor);
            Assert.Equal((a.HeatFactor, a.MaxShipMetres), (b.HeatFactor, b.MaxShipMetres)); // (as hot for every kilometre, and for the same ships)
        }
    }

    /// <summary>Its longest jump out of the cold, open for as long as a pilot can set it: hot, but never critical while there is coolant.</summary>
    [Theory, MemberData(nameof(Six))]
    public void A_full_jump_never_makes_a_cold_core_critical(DriveSize size)
    {
        WormholeConfig rules = Rules.For(size);
        var core = new CoreHeat(rules);
        double km = rules.Drive.MaxKm;
        Assert.True(JumpQuote.For(rules, km, 60, 0).Heat.Degrees < rules.CriticalHeat); // (all of its heat at once, as if nothing cooled it meanwhile)
        HeatState state = core.Opened(km, 60);
        double hottest = state.Degrees;
        for (double t = 0; t < 3600 && state.Hot; t += 0.1)
        {
            double running = t is >= 10 && t < 10 + rules.MaxOpenSeconds ? core.Holding(km) : 0;
            state = core.Step(state, core.Wanted(state, 0.1, running), 0.1, out bool critical, running);
            Assert.False(critical);
            hottest = Math.Max(hottest, state.Degrees);
        }
        Assert.False(state.Hot);
        Assert.True(hottest < 0.95 * rules.CriticalHeat, $"{hottest:0} degrees");
    }

    /// <summary>A usual ship's longest jump is paid from the drive's own store. (That grows for a wider one.)</summary>
    [Theory]
    [InlineData(DriveSize.Performance, 40), InlineData(DriveSize.Industrial, 60), InlineData(DriveSize.Military, 100)]
    [InlineData(DriveSize.PrototechPerformance, 40), InlineData(DriveSize.PrototechIndustrial, 60), InlineData(DriveSize.PrototechMilitary, 100)]
    public void A_full_drive_makes_its_longest_jump(DriveSize size, double shipMetres)
    {
        WormholeConfig rules = Rules.For(size);
        double needs = JumpQuote.For(rules, rules.Drive.MaxKm, shipMetres * rules.MouthScale, 0).TotalKwh;
        Assert.True(needs <= 1000 * rules.Drive.CapacitorMWh, $"{needs:0} kWh");
    }

    /// <summary>The numbers the balance was settled by, for a few ships.</summary>
    [Theory]
    [InlineData(DriveSize.Performance, 500, 8, 0.1927, 1.445, 7.50, 484.0, 0.576, 6986, 1956)]
    [InlineData(DriveSize.Performance, 500, 25, 0.4673, 3.504, 7.50, 484.0, 0.576, 12350, 3458)]
    [InlineData(DriveSize.Performance, 500, 25, 0.4673, 3.504, 7.50, 484.0, 0.576, 12350, 3458)]
    [InlineData(DriveSize.Industrial, 1250, 20, 1.4441, 4.814, 27.50, 845.0, 1.408, 19284, 5400)]
    [InlineData(DriveSize.Industrial, 1250, 70, 3.8172, 12.724, 27.50, 845.0, 1.408, 36078, 10102)]
    [InlineData(DriveSize.Industrial, 500, 25, 0.7476, 2.492, 11.00, 440.0, 0.733, 11227, 3144)]
    [InlineData(DriveSize.Military, 2000, 40, 5.0421, 8.404, 60.00, 1250.0, 2.604, 40344, 11296)]
    [InlineData(DriveSize.Military, 2000, 150, 14.0759, 23.460, 60.00, 1250.0, 2.604, 78125, 21875)]
    [InlineData(DriveSize.Military, 500, 25, 0.9345, 1.558, 15.00, 440.0, 0.917, 11227, 3144)]
    [InlineData(DriveSize.PrototechPerformance, 750, 8, 0.2449, 1.225, 9.75, 632.5, 0.502, 9129, 2556)]
    [InlineData(DriveSize.PrototechPerformance, 750, 25, 0.5918, 2.959, 9.75, 632.5, 0.502, 16139, 4519)]
    [InlineData(DriveSize.PrototechPerformance, 500, 25, 0.4205, 2.103, 6.50, 484.0, 0.384, 12350, 3458)]
    [InlineData(DriveSize.PrototechIndustrial, 1875, 20, 1.9843, 4.410, 35.62, 1182.5, 1.314, 26987, 7556)]
    [InlineData(DriveSize.PrototechIndustrial, 1875, 70, 5.2267, 11.615, 35.62, 1182.5, 1.314, 50488, 14137)]
    [InlineData(DriveSize.PrototechIndustrial, 500, 25, 0.6729, 1.495, 9.50, 440.0, 0.489, 11227, 3144)]
    [InlineData(DriveSize.PrototechMilitary, 3000, 40, 7.0805, 7.867, 75.00, 1790.0, 2.486, 57772, 16176)]
    [InlineData(DriveSize.PrototechMilitary, 3000, 150, 19.6960, 21.884, 75.00, 1790.0, 2.486, 111875, 31325)]
    [InlineData(DriveSize.PrototechMilitary, 500, 25, 0.8411, 0.935, 12.50, 440.0, 0.611, 11227, 3144)]    public void The_numbers_are_the_ones_it_was_settled_by(DriveSize size, double km, double shipMetres, double mwh, double toCharge, double trip, double heat, double toCool, double hydrogen, double ice)
    {
        WormholeConfig rules = Rules.For(size);
        JumpQuote quote = JumpQuote.For(rules, km, Math.Max(rules.MinMouthMetres, shipMetres * rules.MouthScale), 0);
        Assert.Equal((mwh, toCharge, trip), (Math.Round(quote.TotalKwh / 1000, 4), Math.Round(60 * quote.TotalKwh / 1000 / rules.Drive.ChargeMW, 3), Math.Round(rules.TripSeconds(km), 2)));
        Assert.Equal((heat, toCool), (Math.Round(quote.Heat.Degrees, 1), Math.Round(quote.Heat.Degrees / rules.Drive.CoolingPerSecond / 60, 3)));
        Assert.Equal((hydrogen, ice), (Math.Round(quote.Hydrogen), Math.Round(quote.Ice)));
    }

    [Fact]
    public void One_number_makes_all_travel_slower_or_quicker()
    {
        WormholeConfig slow = (Rules with { TravelTime = 4 }).Sane();
        foreach (DriveSize size in Enum.GetValues<DriveSize>())
            Assert.Equal(4 * Rules.For(size).TripSeconds(3000), slow.For(size).TripSeconds(3000), 9);
        Assert.Equal(30, Rules.For(DriveSize.Station).TripSeconds(3000), 9); // (gates as they were)
        Assert.Equal(slow.MinTripSeconds, slow.For(DriveSize.Performance).TripSeconds(1));
    }

    /// <summary>A long way costs a Performance drive many short jumps with waits between: there the slow drives are the quick ones.</summary>
    [Fact]
    public void Over_a_long_way_the_far_reaching_drives_are_there_first()
    {
        double Way(DriveSize size)
        {
            WormholeConfig rules = Rules.For(size);
            double jumps = Math.Ceiling(6000 / rules.Drive.MaxKm), km = 6000 / jumps;
            JumpQuote quote = JumpQuote.For(rules, km, 100, 0);
            return jumps * rules.TripSeconds(km) + (jumps - 1) * Math.Max(quote.TotalKwh * 3.6 / rules.Drive.ChargeMW, quote.Heat.Degrees / rules.Drive.CoolingPerSecond);
        }
        Climbs(Enumerable.Reverse(Classes).Select(Way), "classes");
        Climbs(Enumerable.Reverse(Prototechs).Select(Way), "prototechs");
        Assert.All(Classes.Zip(Prototechs), pair => Assert.True(Way(pair.Second) < 0.65 * Way(pair.First)));
    }

    /// <summary>The first two ship drives do what the ones that took their place do.</summary>
    [Fact]
    public void The_older_drives_keep_up_with_the_newer_ones() =>
        Assert.Equal((Rules.For(DriveSize.Performance), Rules.For(DriveSize.Military)), (Rules.For(DriveSize.Small), Rules.For(DriveSize.Large)));
}
