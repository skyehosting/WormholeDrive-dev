using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>The machines that hold a station's gate: they all do the same, and what lives in them keeps to its bounds.</summary>
public class StationMachineTests
{
    private static readonly DriveSize[] Machines = [DriveSize.Station, DriveSize.StationCage, DriveSize.StationVessel, DriveSize.StationWall];

    [Fact]
    public void Only_they_are_for_stations() => Assert.Equal(Machines, Enum.GetValues<DriveSize>().Where(s => s.IsStation()));

    [Fact]
    public void They_differ_in_nothing_but_their_looks()
    {
        // (With settings of one's own, so that none of them quietly takes a ship drive's.)
        WormholeConfig rules = new WormholeConfig { StationMaxKm = 4321, StationChargeMW = 77, StationCapacitorMWh = 13 }.Sane();
        DriveRules first = rules.For(DriveSize.Station).Drive;
        Assert.Equal((4321, 77, 13), (first.MaxKm, first.ChargeMW, first.CapacitorMWh));
        Assert.All(Machines, size => Assert.Equal(first, rules.For(size).Drive));
        // (The newer ones cost the same and only work a little sooner while they are built.)
        Assert.All(Machines, size => Assert.Equal(size == DriveSize.Station ? rules.Recipes.Station : rules.Recipes.Station.Eased(), rules.Recipes.For(size)));
    }

    [Fact]
    public void Numbers_that_are_saved_and_sent_stay_what_they_were() =>
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7, 8], new[] { DriveSize.Large, DriveSize.Small, DriveSize.Station, DriveSize.Performance, DriveSize.Industrial, DriveSize.Military, DriveSize.PrototechPerformance, DriveSize.PrototechIndustrial, DriveSize.PrototechMilitary }.Select(s => (int)s));

    [Fact]
    public void Lightning_jumps_on_the_machine_and_from_outside_its_ball() => Assert.All(CoreTable.Cores, machine =>
    {
        (DriveSize size, DriveCore core) = (machine.Key, machine.Value);
        Vector3 half = size == DriveSize.StationVessel ? new(2.5f, 3.75f, 2.5f) : new(2.5f, 2.5f, 2.5f), middle = new(0.125f, 0.125f, 0.125f);
        Assert.NotEmpty(core.Arcs);
        Assert.All(core.Arcs.SelectMany(a => new[] { a.From, a.To }).Append(core.Heart), spot => Assert.True(Vector3.Abs(spot - middle) is var off && off.X < half.X && off.Y < half.Y && off.Z < half.Z, $"{size}: {spot} is outside"));
        Assert.All(core.Arcs, arc => Assert.True((arc.From - core.Heart).Length() > core.Ball + 0.2 && (arc.To - core.Heart).Length() > core.Ball - 0.01, $"{size}: {arc}"));
    });

    [Theory]
    [InlineData(Lamp.Active, 5, 11)]
    [InlineData(Lamp.Recharging, 0.4, 0.9)]
    [InlineData(Lamp.Ready, 0.05, 0.2)]
    [InlineData(Lamp.Off, 0, 0)]
    public void Lightning_comes_as_often_as_it_works(Lamp lamp, double least, double most)
    {
        DriveCore core = CoreTable.Cores[DriveSize.StationCage];
        var arcs = new CoreArcs(core, new Random(3));
        int count = 0;
        const double Seconds = 600;
        for (double now = 0; now < Seconds; now += 1 / 60.0)
            if (arcs.Next(lamp, 0, now) is { } arc)
            {
                count++;
                Assert.Contains(core.Arcs, a => a.From == arc.From && (a.To - arc.To).Length() < 0.2);
            }
        Assert.InRange(count / Seconds, least, most);
    }

    [Fact]
    public void Its_core_never_jumps_but_is_there_at_once_for_whoever_comes()
    {
        var power = new CorePower();
        power.Move(Lamp.Active, 50);
        Assert.Equal(CorePower.Working, power.Now);
        double was = power.Now;
        for (double now = 50; now < 80; now += 1 / 60.0)
        {
            power.Move(now < 55 ? Lamp.Ready : now < 60 ? Lamp.Active : now < 65 ? Lamp.Recharging : Lamp.Off, now);
            Assert.InRange(Math.Abs(power.Now - was), 0, 1 / 60.0 / CorePower.Rises + 1e-9);
            was = power.Now;
        }
        Assert.Equal(0, power.Now);
    }

    [Fact]
    public void It_is_heard_to_start_and_to_stop_and_only_then()
    {
        var sounds = new CoreSounds(new Random(1));
        Assert.Null(sounds.Turn(Lamp.Active)); // (seen for the first time: it has long been at work)
        Assert.Null(sounds.Turn(Lamp.Active));
        Assert.Equal(CoreSounds.Down, sounds.Turn(Lamp.Recharging));
        Assert.Null(sounds.Turn(Lamp.Ready));
        Assert.Equal(CoreSounds.Up, sounds.Turn(Lamp.Active));
        Assert.Equal(CoreSounds.Down, sounds.Turn(Lamp.Off));
    }

    [Fact]
    public void Bolts_that_jump_together_make_one_sound()
    {
        var sounds = new CoreSounds(new Random(2));
        int heard = 0;
        for (int frame = 0; frame < 600; frame++)
            if (sounds.Crack(100 + frame / 60.0) is var (name, loud, pitch))
            {
                heard++;
                Assert.Contains(name, CoreSounds.Zaps);
                Assert.InRange(loud, 0.3, 1);
                Assert.InRange(pitch, 0.85, 1.2);
            }
        Assert.InRange(heard, 45, 10 / CoreSounds.Between + 1);
        Assert.NotNull(sounds.Crack(5)); // (the clock went back: another world)
    }

    [Fact]
    public void It_hums_at_work_and_hardly_while_it_waits()
    {
        Assert.Equal(1, CoreSounds.Loud(CorePower.Working));
        Assert.InRange(CoreSounds.Loud(CorePower.Recharging), 0.1, 0.3);
        Assert.InRange(CoreSounds.Loud(CorePower.Waiting), 0, 0.03);
    }

    [Fact]
    public void Its_wobble_follows_the_pressure_and_the_hum_sags_under_it()
    {
        Assert.Equal(0, CoreSounds.Strained(0).Loud);
        Assert.InRange(CoreSounds.Strained(CorePressure.Resting).Loud, 0.03, 0.15);
        Assert.Equal(1, CoreSounds.Strained(1).Loud);
        Assert.InRange(CoreSounds.Strained(CorePressure.Most).Pitch / CoreSounds.Strained(0).Pitch, 1.05, 1.25);
        Assert.InRange(CoreSounds.Sags(1), 0.92, 0.98);
    }

    /// <summary>Two ships, one after the other; the second while the first has not quite settled.</summary>
    [Fact]
    public void Each_ship_is_heard_to_come_on_once()
    {
        var pressure = new CorePressure();
        var sounds = new CoreSounds(new Random(1));
        int surges = 0;
        for (double now = 0; now < 60; now += 1 / 60.0)
        {
            pressure.Move(Lamp.Active, now is > 10 and < 15 or > 30 and < 38, now);
            surges += sounds.Surged(pressure.Now) ? 1 : 0;
        }
        Assert.Equal(2, surges);
    }

    [Fact]
    public void Motors_that_start_together_make_few_sounds()
    {
        var sounds = new CoreSounds(new Random(4));
        int heard = 0;
        for (double now = 0; now < 2; now += 1 / 60.0)
            if (sounds.Brace(now) is var (name, loud, pitch))
            {
                heard++;
                Assert.Contains(name, CoreSounds.Braces);
                Assert.InRange(loud, 0.6, 1);
                Assert.InRange(pitch, 0.9, 1.12);
            }
        Assert.InRange(heard, 10, 2 / CoreSounds.Apart + 1);
    }

    [Fact]
    public void Every_sound_of_it_comes_with_the_plugin()
    {
        string root = AppContext.BaseDirectory.Split(Path.DirectorySeparatorChar + "tests" + Path.DirectorySeparatorChar)[0];
        foreach (string name in new[] { CoreSounds.Running, CoreSounds.Up, CoreSounds.Down, CoreSounds.Clamps, CoreSounds.Strain, CoreSounds.Surge }.Concat(CoreSounds.Zaps).Concat(CoreSounds.Braces))
            Assert.True(File.Exists(Path.Combine(root, "Sounds", name + ".ogg")), name);
    }
}
