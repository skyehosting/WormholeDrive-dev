using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Server;
using WormholeDrive.Rules;

namespace WormholeDrive.SelfTest;

/// <summary>
/// What is felt more than seen: whether the view shakes, the lights flicker, the world darkens, a ring runs over an opening, a machine
/// gives under a ship. Each is read off the player's own screen as numbers (<see cref="Gauges"/>), and photographed where a picture tells more.
/// </summary>
internal static class FeelTests
{
    public static IEnumerable<TestCase> All =>
    [
        new([160], "Rumble 0: nothing shakes from start to end", on => Rides(on, rumble: 0)),
        new([94, 160], "With Rumble 1 it shakes, and the ship's lights flicker only now and then, with a bump", on => Rides(on, rumble: 1)),
        new([91], "The world gets softly darker near a wormhole, and bright again", Darkens),
        new([88], "Two ships close behind each other: each sends its own ring over the opening", Rings),
        new([198], "The machines give as a ship goes through, and settle again", Presses),
    ];

    private static IEnumerable<Step> Rides(Bench on, float rumble)
    {
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => ship = made))
            yield return step;
        Placed seat = on.Yard.Beside(ship.Drive, "Cockpit150", new Vector3I(1, 0, 0)), lamp = on.Yard.Attach(ship.Battery, "InteriorLight50");
        yield return on.Stands(seat, lamp);
        on.Engineer.Sit(seat);
        yield return on.Until("the engineer sits in the cockpit", () => on.Engineer.Sits, 10);
        using var look = new LentLook(own => own.Rumble = rumble);
        yield return on.Wait(1);
        using var gauges = new Reading();
        foreach (Step step in ship.Open(1000))
            yield return step;
        foreach (Step step in ship.FlyIn())
            yield return step;
        double inAt = Gauges.Now;
        yield return on.Until("the ship comes out again", () => ship.Trip == null, 300);
        double outAt = Gauges.Now;
        yield return on.Wait(5);
        ship.Push(0);
        yield return on.Wait(1);
        if (!Seen(on))
            yield break;
        on.Must(look.Holds, "the settings stayed as the test wants them");
        if (rumble == 0)
        {
            on.Check(Gauges.Shakes.Count == 0, "the view didn't shake once: before, inside or after", $"{Gauges.Shakes.Count} shakes{(Gauges.Shakes.Count > 0 ? $", the first {Gauges.Shakes[0].At - inAt:0.0} s after going in" : "")}");
            yield break;
        }
        on.Check(Gauges.Shakes.Count(s => s.At > inAt && s.At < outAt) > 10, "with 1 it shakes in the tunnel", $"{Gauges.Shakes.Count}");
        IReadOnlyList<double> bumps = Gauges.Bumps, stutters = Gauges.Stutters;
        var inside = Gauges.Lights.Where(l => l.At > inAt + 1 && l.At < outAt - 1).ToList();
        double flickers = inside.Count == 0 ? 0 : inside.Count(l => l.Level < 0.98) / (double)inside.Count;
        on.Note($"{outAt - inAt:0} s inside: {bumps.Count} bumps, and the lights flickered with {stutters.Count} of them, {100 * flickers:0.0} % of the time, down to {(inside.Count == 0 ? 1 : inside.Min(l => l.Level)):0.00}");
        on.Check(stutters.All(s => bumps.Any(b => Math.Abs(b - s) < 0.1)), "they never flicker without a bump");
        on.Check(bumps.Count == 0 || stutters.Count <= 0.6 * bumps.Count + 1, "nor with most of the bumps");
        on.Check(flickers < 0.15, "most of the time they shine steadily", $"{100 * (1 - flickers):0} % of the time");
        if (stutters.Count > 0)
            on.Check(inside.Any(l => l.Level < 0.95 && l.Lights > 0), "and when they do, the ship's own lights dim", $"{inside.Max(l => l.Lights)} lights");
    }

    private static IEnumerable<Step> Darkens(Bench on)
    {
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => ship = made))
            yield return step;
        ship.Panel.Drive.OpenSeconds = 180;
        foreach (Step step in ship.Open(200))
            yield return step;
        Mouth mouth = ship.Hole!.Mouths[0];
        (Vector3D centre, Vector3D axis, double radius) = (mouth.Door.Centre, mouth.Door.Axis, mouth.Cycle.Radius);
        Vector3D aside = Vector3D.Normalize(Vector3D.Cross(axis, Vector3D.Up));
        Vector3D From(double metres) => centre + aside * (radius + metres); // (from the side: nobody falls in, and the ship is in sight)
        using var gauges = new Reading();
        double Reads() => Gauges.Dark.Count == 0 ? double.NaN : Gauges.Dark[^1].Stops;
        on.Stage("from 500 m away towards the opening, at 40 m/s");
        double away = 500;
        on.Engineer.Go(From(away), centre);
        yield return on.Wait(3);
        double far = Reads();
        Gauges.Reset();
        yield return on.Until("they fly up to it", () =>
        {
            on.Engineer.Go(From(away = Math.Max(3, away - 40 / 60.0)), centre);
            return away <= 3;
        }, 30, () => $"{away:0} m");
        yield return on.Wait(4);
        double near = Reads();
        var coming = Gauges.Dark;
        on.Stage("and away again");
        yield return on.Until("they fly off", () =>
        {
            on.Engineer.Go(From(away = Math.Min(500, away + 40 / 60.0)), centre);
            return away >= 500;
        }, 30, () => $"{away:0} m");
        yield return on.Wait(4);
        double again = Reads();
        if (Seen(on))
        {
            static double Gone(double stops) => 100 * (1 - Math.Pow(2, -stops));
            on.Check(far < 0.01 && again < 0.01, "500 m away the world is as bright as ever", $"{Gone(far):0.0} % darker before, {Gone(again):0.0} % after");
            on.Check(Gone(near) is > 20 and < 30.5, "right beside the opening it is darker, by up to 30 %", $"{Gone(near):0.0} %");
            on.Check(coming.Pairs().All(p => Math.Abs(p.Next.Stops - p.Last.Stops) < 0.05), "it never jumps", $"at most {coming.Pairs().Max(p => Math.Abs(p.Next.Stops - p.Last.Stops)):0.000} stops from one picture to the next");
            on.Check(coming.Pairs().All(p => p.Next.Stops >= p.Last.Stops - 0.001), "and only gets darker on the way there");
        }
        on.Stage("the same view of the ship twice: from far off, and with the player beside the opening");
        Vector3D eye = ship.Where + aside * 30 + Vector3D.Up * 8;
        foreach (double metres in new[] { 500.0, 3.0 })
        {
            on.Engineer.Go(From(metres), centre);
            yield return on.Wait(4);
            foreach (Step step in on.Look($"Darker-{(metres > 100 ? "1-player-far-off" : "2-player-beside-it")}", eye, ship.Where, 2, stays: true))
                yield return step;
        }
    }

    private static IEnumerable<Step> Rings(Bench on)
    {
        Craft first = null!, second = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => first = made))
            yield return step;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place - first.Forward * 60, made => second = made))
            yield return step;
        first.Panel.Drive.OpenSeconds = 60;
        foreach (Step step in first.Open(500))
            yield return step;
        Mouth mouth = first.Hole!.Mouths[0];
        using var by = new Stranger(on, mouth.Door.Centre + new Vector3D(0, 60, 0), mouth.Door.Centre);
        yield return on.Wait(1);
        Vector3D aside = Vector3D.Normalize(Vector3D.Cross(mouth.Door.Axis, Vector3D.Up)), from = mouth.Door.Centre - 40 * mouth.Door.Axis + 12 * aside + new Vector3D(0, 6, 0);
        on.Engineer.Go(from, mouth.Door.Centre);
        yield return on.Wait(2);
        using var gauges = new Reading();
        by.Forget();
        int Sent() => by.Told.Count(n => n.Touched?.Id == mouth.Id);
        double one = double.NaN, other = double.NaN;
        yield return on.Until("both ships are in", () =>
        {
            foreach (Craft ship in new[] { first, second })
                if (ship.Trip == null)
                    ship.Push(mouth.Door.Axis * 20);
            if (double.IsNaN(one) && Sent() > 0)
                one = on.Now;
            if (double.IsNaN(other) && Sent() > 1)
                other = on.Now;
            return first.Trip != null && second.Trip != null;
        }, 60, () => $"{first.Stands(mouth.Door.Axis)}; {second.Stands(mouth.Door.Axis)}");
        foreach (Step step in on.Look("Rings-two-on-the-opening", from, mouth.Door.Centre, 0.3, stays: true))
            yield return step;
        yield return on.Wait(8);
        on.Note(string.Join(", ", by.Told.Where(n => n.Touched?.Id == mouth.Id).Select(n => $"{mouth.Door.Depth(n.Touched!.At):0.0} m deep")));
        on.Check(Sent() == 2, "one ship, one ring: two are sent for two ships", $"{Sent()}");
        on.Check(other - one is > 1 and < Wake.Seconds, "the second starts while the first still runs", $"{other - one:0.0} s after it");
        on.Check(by.Told.Where(n => n.Touched?.Id == mouth.Id).All(n => ((Vector3D)n.Touched!.At - mouth.Door.Centre).Length() < 1.5 * mouth.Cycle.Radius), "each where its ship goes in");
        if (!Seen(on))
            yield break;
        var rings = Gauges.Rings;
        on.Must(rings.Count > 0, "the player's own screen draws them");
        var back = rings.Pairs().Where(p => p.Next.Oldest < p.Last.Oldest - 0.02).ToList();
        on.Check(back.All(p => p.Last.Oldest > Wake.Seconds - 0.3), "the first runs on to the edge: it neither ends early nor starts over", back.Count == 0 ? $"up to {rings.Max(r => r.Oldest):0.0} s" : string.Join(", ", back.Select(p => $"from {p.Last.Oldest:0.0} to {p.Next.Oldest:0.0} s")));
        on.Check(rings.Any(r => r.Younger != null), "and for a while both run together", $"{rings.Count(r => r.Younger != null)} of {rings.Count} pictures");
    }

    private static IEnumerable<Step> Presses(Bench on)
    {
        GateTests.Pair pair = null!;
        foreach (Step step in GateTests.Linked(on, twoSectors: false, made => pair = made))
            yield return step;
        foreach ((string name, Station here, bool plates) in new[] { ("Cage", pair.Home, false), ("Vessel", pair.Far, true) })
        {
            on.Stage($"a ship flies in at the {name}");
            Mouth mouth = here.Mouth!;
            Vector3D axis = mouth.Door.Axis;
            Craft ship = null!;
            foreach (Step step in Craft.Build(on, "WormholeDrivePerformance", GateTests.Before(on, mouth), made => ship = made))
                yield return step;
            Vector3D core = here.Drive.Block.Data.GetWorldTransform().Position, stand = core + 9 * (Vector3D)here.Drive.Block.Data.GetWorldTransform().Orientation.GetForward();
            on.Engineer.Go(stand, core);
            yield return on.Wait(4);
            using var gauges = new Reading();
            yield return on.Wait(3);
            var resting = Gauges.Pressed;
            double holds = Most(Gauges.Plates.Select(p => p.Held));
            foreach (Step step in on.Look($"{name}-9-at-rest", stand, core, 0.3, stays: true))
                yield return step;
            Gauges.Reset();
            double goes = double.NaN;
            yield return on.Until("the ship goes through", () =>
            {
                if (ship.Trip == null && double.IsNaN(goes))
                    ship.Push(axis * 10);
                if (double.IsNaN(goes) && ship.Trip != null)
                    goes = Gauges.Now;
                return !double.IsNaN(goes);
            }, 60, () => ship.Stands(axis));
            foreach (Step step in on.Look($"{name}-9-under-pressure", stand, core, 0, stays: true))
                yield return step;
            yield return on.Wait(20);
            foreach (Step step in on.Look($"{name}-9-settled", stand, core, 0.3, stays: true))
                yield return step;
            if (!Seen(on))
                yield break;
            var all = Gauges.Pressed;
            on.Must(all.Count > 0, "the machine on the player's screen feels what is in it");
            // (The one they came from is forgotten by now: each is held against itself only.)
            CorePressure machine = all[^1].Of;
            var pressed = all.Where(p => p.Of == machine).ToList();
            on.Note($"{all.Select(p => p.Of).Distinct().Count()} machines reckoned meanwhile, {pressed.Count} of {all.Count} numbers are this one's");
            double rest = Most(resting.Where(p => p.Of == machine).Select(p => p.Pressure)), most = Most(pressed.Select(p => p.Pressure)), end = Most(pressed.Where(p => p.At > pressed[^1].At - 2).Select(p => p.Pressure));
            on.Check(rest is > 0.03 and < 0.4, "with nobody in the gate it is pressed a little", $"{rest:0.00}");
            on.Check(most > 0.6, "as the ship goes through it swells", $"up to {most:0.00}");
            on.Check(end < 0.4, "and settles again", $"{end:0.00}");
            double jump = Most(pressed.Pairs().Where(p => p.Next.At - p.Last.At < 0.05).Select(p => Math.Abs(p.Next.Pressure - p.Last.Pressure)));
            on.Check(jump < 0.25, "without a jump", $"{jump:0.000} from one picture to the next at most");
            if (!plates)
                continue;
            double held = Most(Gauges.Plates.Select(p => p.Held));
            on.Check(held > holds + 0.3, "every plate is drawn in and turned against it", $"from {holds:0.00} to {held:0.00}");
            on.Check(held <= CorePressure.Most, "never so far that two would touch", $"{held:0.00} of {CorePressure.Most:0.0}");
        }
    }

    private static double Most(IEnumerable<double> of) => of.DefaultIfEmpty(0).Max();

    /// <summary>Whether there is a player whose screen can be read.</summary>
    private static bool Seen(Bench on)
    {
        if (!Album.Watched)
        {
            on.Note("(Nobody looks on in this world: what a player's screen does can't be read here.)");
            return false;
        }
        on.Must(SelfTestFeature.GaugeFeature?.On == true, "the player's screen can be read", SelfTestFeature.GaugeFeature?.OffReason);
        return true;
    }

    /// <summary>The gauges are read for as long as this is there.</summary>
    private sealed class Reading : IDisposable
    {
        public Reading()
        {
            Gauges.Reset();
            Gauges.On = true;
        }

        public void Dispose() => Gauges.On = false;
    }
}
