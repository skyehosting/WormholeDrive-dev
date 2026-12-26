using System.Text.RegularExpressions;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>Jumps of single ships: how long they take, how far they go, what they use, and where they come out.</summary>
internal static class FlightTests
{
    public static IEnumerable<TestCase> All =>
    [
        new([168, 180], "The three classes take the time the panel says", Classes),
        new([149], "3,000 km with the Military Prototech", Furthest),
        new([115], "Hydrogen cools the drive", Hydrogen),
        new([107], "A ship comes out where it went in", OffTheMiddle),
        new([185], "The size slider makes it twice as wide", TwiceAsWide),
        new([106], "Back to where I came from", BackAgain),
    ];

    private static IEnumerable<Step> BackAgain(Bench on)
    {
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => ship = made))
            yield return step;
        Vector3D start = ship.Where;
        int blocks = ship.Blocks;
        foreach (Step step in ship.Open(300))
            yield return step;
        foreach (Step step in ship.FlyThrough())
            yield return step;
        double away = (ship.Where - start).Length() / 1000;
        on.Check(away > 290, "it is far away", $"{away:N0} km");
        foreach (Step step in ship.OpenBack())
            yield return step;
        foreach (Step step in ship.FlyThrough())
            yield return step;
        double left = (ship.Where - start).Length() / 1000;
        on.Check(left < 15, "it is back where it came from", $"{left:0.0} km from there");
        yield return on.Wait(3);
        on.Check(ship.Blocks == blocks, "the ship is whole", $"{ship.Blocks} of {blocks} blocks");
    }

    private static IEnumerable<Step> Classes(Bench on)
    {
        var took = new List<double>();
        foreach (string drive in new[] { "WormholeDrivePerformance", "WormholeDriveIndustrial", "WormholeDriveMilitary" })
        {
            Craft ship = null!;
            foreach (Step step in Craft.Build(on, drive, on.Place + new Vector3D(0, 500 * took.Count, 0), made => ship = made))
                yield return step;
            on.Engineer.Go(ship.Where + new Vector3D(20, 10, 0), ship.Where);
            foreach (Step step in ship.Open(500))
                yield return step;
            double said = SaidSeconds(ship.Panel);
            Vector3D start = ship.Where;
            foreach (Step step in ship.FlyThrough())
                yield return step;
            took.Add(ship.Seconds);
            on.Check(Math.Abs(ship.Seconds - said) < 3, "the trip took what the panel said", $"{ship.Seconds:0.0} s, the panel said about {said:0} s");
            double km = (ship.Where - start).Length() / 1000;
            on.Check(Math.Abs(km - 500) < 25, "it went as far as was set", $"{km:N0} km");
        }
        on.Check(took[0] < took[1] && took[1] < took[2], "Performance is the quickest, Military the slowest", string.Join(", ", took.Select(t => $"{t:0} s")));
    }

    /// <summary>What the panel says the trip will take.</summary>
    private static double SaidSeconds(Panel panel) =>
        Regex.Match(panel.Text, @"about (\d+) (s|min)") is { Success: true } said ? double.Parse(said.Groups[1].Value) * (said.Groups[2].Value == "s" ? 1 : 60) : throw new StopTest($"the panel says no time: {panel.Text}");

    private static IEnumerable<Step> Furthest(Bench on)
    {
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDrivePrototechMilitary", on.Place, made => ship = made))
            yield return step;
        foreach (Step step in ship.Open(3000))
            yield return step;
        double ice = Goods.IceIn(ship.Box), hottest = 0;
        Vector3D start = ship.Where;
        int blocks = ship.Blocks;
        foreach (Step step in ship.FlyThrough(watch: () => hottest = Math.Max(hottest, ship.Panel.Drive.Heat.Degrees)))
            yield return step;
        double km = (ship.Where - start).Length() / 1000;
        on.Check(Math.Abs(km - 3000) < 40, "it went 3,000 km", $"{km:N0} km in {ship.Seconds:0} s");
        yield return on.Wait(20);
        on.Check(hottest is > 500 and < 2000, "the core gets hot but stays under 2,000", $"{hottest:N0} at most");
        on.Check(ship.Blocks == blocks, "nothing exploded", $"{ship.Blocks} of {blocks} blocks");
        on.Check(Goods.IceIn(ship.Box) < ice, "ice was used", $"{ice:N0} to {Goods.IceIn(ship.Box):N0}");
    }

    private static IEnumerable<Step> Hydrogen(Bench on)
    {
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => ship = made, ice: 0))
            yield return step;
        on.Stage("add a hydrogen tank and fill it");
        Placed tank = on.Yard.Attach(ship.Box, "HydrogenTank500");
        yield return on.Stands(tank);
        Goods.Fill(tank, 1);
        double full = Goods.Held(tank);
        yield return on.Until("the panel counts the hydrogen", () => ship.Panel.Shows(full), 15, () => ship.Panel.Text);
        foreach (Step step in ship.Open(500))
            yield return step;
        foreach (Step step in ship.FlyThrough())
            yield return step;
        yield return on.Hope("hydrogen is used", () => Goods.Held(tank) < full, 30, () => $"{full:N0} to {Goods.Held(tank):N0} L");
        on.Check(ship.Blocks > 0, "the ship is whole");
    }

    private static IEnumerable<Step> OffTheMiddle(Bench on)
    {
        foreach ((string side, Vector3D off) in new[] { ("left", new Vector3D(-1, 0, 0)), ("bottom", new Vector3D(0, -1, 0)) })
        {
            Craft ship = null!;
            foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place + off * 1000, made => ship = made))
                yield return step;
            on.Engineer.Go(ship.Where + new Vector3D(20, 10, 0), ship.Where);
            ship.Panel.Drive.WormholeScale = 5;
            foreach (Step step in ship.Open(200))
                yield return step;
            Wormhole hole = ship.Hole!;
            Mouth way = hole.Mouths[0], exit = hole.Mouths[1];
            double aside = 0.55 * way.Cycle.Radius;
            on.Stage($"fly in {aside:0} m from the middle, towards the {side} edge");
            ship.Shift(off * aside);
            on.Note(ship.Stands(default));
            yield return on.Wait(0.2);
            foreach (Step step in ship.FlyThrough())
                yield return step;
            Vector3D from = ship.Where - exit.Door.Centre;
            from -= exit.Door.Axis * Vector3D.Dot(from, exit.Door.Axis);
            on.Check(Vector3D.Dot(from, off) > 0.5 * aside && (from - off * Vector3D.Dot(from, off)).Length() < 0.4 * aside, $"it comes out towards the {side} edge too", $"{Vector3D.Dot(from, off):0.0} m of {aside:0.0} m");
        }
    }

    private static IEnumerable<Step> TwiceAsWide(Bench on)
    {
        var wide = new List<double>();
        foreach (float scale in new[] { 2.5f, 5f })
        {
            Craft ship = null!;
            foreach (Step step in Craft.Build(on, "WormholeDriveMilitary", on.Place + new Vector3D(0, 1000 * wide.Count, 0), made => ship = made))
                yield return step;
            on.Engineer.Go(ship.Where + new Vector3D(20, 10, 0), ship.Where);
            ship.Panel.Drive.WormholeScale = scale;
            foreach (Step step in ship.Open(100))
                yield return step;
            wide.Add(2 * ship.Hole!.Mouths[0].Cycle.Radius);
            on.Check(ship.Panel.Says($"{wide[^1]:0} m wide"), $"at {scale} the panel gives the width that opens", $"{wide[^1]:0.0} m");
        }
        on.Check(Math.Abs(wide[1] / wide[0] - 2) < 0.1, "5 is twice as wide as 2.5", $"{wide[0]:0.0} and {wide[1]:0.0} m");
    }
}
