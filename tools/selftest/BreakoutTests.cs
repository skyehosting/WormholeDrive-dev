using System.Reflection;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>The red tunnel leads straight on, through a planet if one lies there, and its pilot may break out at any moment.</summary>
internal static class BreakoutTests
{
    public static IEnumerable<TestCase> All => [new([127], "Breaking out of the red tunnel in the middle of a planet", InsideOne)];

    private static IEnumerable<Step> InsideOne(Bench on)
    {
        var behind = new Backstage(on.World);
        if (behind.Planets.Count == 0)
        {
            on.Note("This world has no planets, so there is none to break out in.");
            yield break;
        }
        double clear = behind.Settings.PlanetMarginKm * 1000 + 40_000;
        (PlanetReach planet, Vector3D from) = behind.Planets.SelectMany(p => new[] { Vector3D.Up, Vector3D.Right, Vector3D.Forward, Vector3D.Left }.Select(way => (p, p.Centre + way * (p.GravityRadius + clear))))
            .First(spot => behind.Planets.All(p => (p.Centre - spot.Item2).Length() > p.GravityRadius + clear / 2));
        Vector3D through = Vector3D.Normalize(planet.Centre - from);
        on.Stage($"a ship in open space, {((planet.Centre - from).Length() - planet.GravityRadius) / 1000:0} km above the pull of {planet.Name}");
        on.Engineer.Go(from + new Vector3D(30, 30, 30), from);
        yield return on.Wait(3);
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", from, made => ship = made))
            yield return step;
        double far = 2 * (planet.Centre - from).Length(), reach = behind.Settings.For(ship.Panel.Drive.Size).Drive.MaxKm * 1000;
        on.Must(far < reach, "the drive reaches past the planet", $"{far / 1000:0} km of {reach / 1000:0} km");
        foreach (Step step in ship.Open(100, backwards: true))
            yield return step;
        using var chance = new Loaded(behind, OutInSpace(through, far / reach));
        foreach (Step step in ship.FlyIn())
            yield return step;
        Trip trip = ship.Trip!;
        on.Must(trip.Voyage != null, "it has a way to go");
        Vector3D ends = trip.Voyage!.Path.At(trip.Voyage.Path.Distance);
        on.Must(Vector3D.Dot(Vector3D.Normalize(ends - from), through) > 0.999, "the red tunnel leads straight through the planet", $"{(ends - from).Length() / 1000:0} km");
        yield return on.Until("the way is in the middle of the planet, five seconds on at least", () =>
            behind.Now - trip.Voyage.StartedAt > 5 && Vector3D.Dot(trip.Voyage.PositionAt(behind.Now) - planet.Centre, through) > -0.2 * planet.GravityRadius, 120, () => Away(planet, trip.Voyage.PositionAt(behind.Now)));
        on.Must((trip.Voyage.PositionAt(behind.Now) - planet.Centre).Length() < planet.GravityRadius, "the ship's place out there is inside the planet's pull", Away(planet, trip.Voyage.PositionAt(behind.Now)));
        on.Stage("the pilot holds [W] until they break out");
        double held = on.Now;
        try
        {
            Throttle.Held = ship.Grid;
            yield return on.Until("the ship breaks out", () => ship.Grid.Gone() || ship.Trip == null, 60);
        }
        finally
        {
            Throttle.Held = null;
        }
        on.Must(!ship.Grid.Gone(), "there is something left of the ship");
        Vector3D at = ship.Where;
        ship.Follow();
        on.Note($"[W] was held for {on.Now - held:0.0} s");
        foreach (PlanetReach near in behind.Planets.OrderBy(p => (p.Centre - at).Length() - p.GravityRadius).Take(1))
            on.Check((near.Centre - at).Length() > near.GravityRadius, "it comes out in open space, outside the planet's pull", Away(near, at));
        yield return on.Wait(5);
        on.Must(!ship.Grid.Gone(), "and is still there five seconds later");
        on.Check((planet.Centre - ship.Where).Length() > planet.GravityRadius, "nor does it fall", Away(planet, ship.Where));
        on.Check(on.Engineer.Well, "whoever flies along is alive");
        foreach (Step step in ship.Rest())
            yield return step;
        foreach (Step step in on.Look("Broke-out-of-the-red-tunnel", ship.Where + new Vector3D(14, 7, 14), ship.Where))
            yield return step;
    }

    private static string Away(PlanetReach planet, Vector3D at) => $"{(planet.Centre - at).Length() / 1000:0.0} km from the middle of {planet.Name}, whose pull ends at {planet.GravityRadius / 1000:0.0} km";

    /// <summary>The throws that lead out into space, that way, and so far of what the drive reaches (NegativeRoute, Ordeal.Somewhere).</summary>
    private static Dice OutInSpace(Vector3D way, double part)
    {
        double round = Math.Atan2(way.Y, way.X) / (2 * Math.PI);
        return new Dice(0.9, (way.Z + 1) / 2, round < 0 ? round + 1 : round, part * part * part);
    }

    /// <summary>Loaded dice for where red tunnels lead, as long as a test lasts.</summary>
    private sealed class Loaded : IDisposable
    {
        private readonly NegativeExits _exits;
        private readonly FieldInfo _chance;
        private readonly object? _fair;

        public Loaded(Backstage behind, Dice dice)
        {
            _exits = behind.RedWays;
            _chance = typeof(NegativeExits).GetFields(BindingFlags.Instance | BindingFlags.NonPublic).FirstOrDefault(f => f.FieldType == typeof(Random)) ?? throw new StopTest("where red tunnels lead is thrown elsewhere now");
            _fair = _chance.GetValue(_exits);
            _chance.SetValue(_exits, dice);
        }

        public void Dispose() => _chance.SetValue(_exits, _fair);
    }
}
