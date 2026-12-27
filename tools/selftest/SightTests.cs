using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.SelfTest;

/// <summary>
/// A ride as the player has it on their own screen, picture by picture: what is docked must never be drawn shifted, the ship never slow
/// down, those behind never vanish, and the seats be as easy to point at afterwards as before.
/// </summary>
internal static class SightTests
{
    private const float Fast = 60; // m/s
    private const double Quick = 400; // m/s: no ship is seen to move faster than this against the player's

    public static IEnumerable<TestCase> All =>
    [
        new([208, 212], "What a player sees: a ship docked, a hinge, and two ships behind", on => Ride(on, Jointed.Hinge, 2)),
        new([208], "What a player sees: a ship docked, and a rotor", on => Ride(on, Jointed.Rotor, 0)),
        new([208], "What a player sees: a ship docked, and a piston", on => Ride(on, Jointed.Piston, 0)),
    ];

    /// <param name="followers">So many ships follow.</param>
    private static IEnumerable<Step> Ride(Bench on, Jointed joint, int followers)
    {
        Coupled pair = null!;
        foreach (Step step in Coupled.Build(on, on.Place, heavy: false, made => pair = made))
            yield return step;
        on.Stage($"a {joint.Name} with its top, and a cockpit");
        Placed top = null!;
        foreach (Step step in joint.On(on, pair.Ship.Box, made => top = made))
            yield return step;
        Placed seat = on.Yard.Beside(pair.Ship.Drive, "Cockpit150", new Vector3I(1, 0, 0));
        yield return on.Stands(seat);
        var behind = new List<Craft>();
        for (int i = 1; i <= followers; i++)
            foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place - pair.Ship.Forward * 60 * i, made => behind.Add(made)))
                yield return step;
        on.Engineer.Sit(seat);
        yield return on.Until("the engineer sits in the cockpit", () => on.Engineer.Sits, 10);
        foreach (Step step in pair.Ship.Open(1000))
            yield return step;
        yield return on.Wait(2);
        pair.Remember();

        List<(string Name, Entity Grid)> ships = [("the ship", pair.Ship.Grid), ("the docked craft", pair.Other), ($"the {joint.Name}'s top", top.Grid), .. behind.Select((c, i) => ($"ship {i + 2}", c.Grid))];
        (string What, int Ship, Vector3D At)[] spots = [("the cockpit", 0, On(pair.Ship.Grid, seat)), ("the docked craft's battery", 1, On(pair.Other, pair.Battery)), ($"the {joint.Name}'s top", 2, Vector3D.Zero)];
        var watch = new Watch([.. ships.Select(s => new Built(s.Name, s.Grid.Data.GetWorldTransform().Position, Yard.Blocks(s.Grid)))], [.. spots.Select(s => (s.Ship, s.At))]);
        using (var eyes = new Eyes(on, watch))
        {
            foreach (Step step in eyes.Open(on))
                yield return step;
            on.Stage("point at the cockpit, the docked craft and the joint from every side");
            IReadOnlyList<double[]> before = [], after = [];
            foreach (Step step in eyes.Point(on, r => before = r))
                yield return step;
            for (int i = 0; i < spots.Length; i++)
                on.Must(before[i].Any(double.IsFinite), $"something is met there: {spots[i].What}", Told(before[i]));

            on.Stage("the ride, watched picture by picture");
            Craft[] all = [pair.Ship, .. behind];
            Vector3D course = pair.Ship.Forward;
            bool[] been = new bool[all.Length];
            double speed = 0, moving = double.NaN, over = double.NaN;
            yield return on.Until("all of them are through", () =>
            {
                eyes.Look();
                speed = Math.Min(Fast, speed + 0.25); // (gently: a leap in speed would bend the hinge)
                for (int i = 0; i < all.Length; i++)
                    if (all[i].Trip != null)
                        been[i] = true;
                    else if (!been[i])
                        all[i].Push(course * speed);
                if (double.IsNaN(moving) && speed == Fast)
                    moving = watch.Seen[^1].Time + 0.5; // (a player's screen is a moment behind)
                if (double.IsNaN(over) && been.All(b => b) && all.All(c => c.Trip == null))
                    over = on.Now;
                return on.Now - over > 3;
            }, 120, () => string.Join(", ", all.Select((c, i) => $"{i + 1}: {(c.Trip != null ? "inside" : been[i] ? "out" : "before it")}")));
            on.Must(watch.Failed == null, "they could be watched all the way", watch.Failed);

            on.Note($"{watch.Seen.Count} pictures {eyes.Whose}, {1000 * watch.LongestPause:0} ms the longest between two");
            for (int i = 1; i <= 2; i++)
            {
                (double most, IReadOnlyList<double> shifted) = watch.Shifted(i);
                on.Check(most < 0.05, $"{ships[i].Name} is drawn where it sits in every picture", $"{100 * most:0.0} cm off at most, {shifted.Count} pictures{(shifted.Count == 0 ? "" : $", from {shifted[0]:0.00} to {shifted[^1]:0.00} s")}");
            }
            (double slowest, double fastest) = watch.Speeds(moving);
            on.Check(slowest > 0.9 * Fast, "the ship is never seen to stop or slow down", $"{slowest:0} to {fastest:0} m/s");
            for (int i = 3; i < ships.Count; i++)
            {
                IReadOnlyList<string> breaks = watch.Breaks(i, Quick);
                string seen = breaks.Count == 0 ? "in none" : $"in {breaks.Count}: {string.Join("; ", breaks.Take(6))}";
                if (eyes.Played)
                    on.Check(breaks.Count == 0, $"{ships[i].Name} never vanishes from the picture or leaps", seen);
                else
                    on.Must(breaks.Count > 0, $"{ships[i].Name} is somewhere else in the server's world as it is taken in and let out, and the test sees it", seen);
            }

            on.Stage("point at them again, first in flight and then at rest");
            foreach (Step step in eyes.Point(on, r => after = r))
                yield return step;
            Same("in flight");
            yield return on.Until("the ships are stopped, gently", () =>
            {
                speed = Math.Max(0, speed - 0.25);
                foreach (Craft craft in all)
                    craft.Push(course * speed);
                return speed == 0;
            }, 20);
            yield return on.Wait(3);
            foreach (Step step in eyes.Point(on, r => after = r))
                yield return step;
            Same("at rest");

            void Same(string when)
            {
                for (int i = 0; i < spots.Length; i++)
                    on.Check(before[i].Zip(after[i]).All(p => Math.Abs(p.First - p.Second) < 0.03 || double.IsNaN(p.First) && double.IsNaN(p.Second)),
                        $"{spots[i].What} is met where it is seen, from every side as before, {when}", $"{Told(before[i])} before, {Told(after[i])} after");
            }
        }
        on.Engineer.GetUp();
        yield return on.Until("they get up again", () => !on.Engineer.Sits, 10);
        on.Engineer.Sit(seat);
        yield return on.Until("and sit down again", () => on.Engineer.Sits, 10);
        on.Engineer.GetUp();
        yield return on.Until("and up", () => !on.Engineer.Sits, 10);
        pair.Same("after the ride");
        pair.Ship.Follow();
    }

    /// <summary>Where a block is, measured from its ship.</summary>
    private static Vector3D On(Entity ship, Placed block)
    {
        WorldTransform at = ship.Data.GetWorldTransform();
        return Vector3D.Transform(block.Block.Data.GetWorldTransform().Position - at.Position, Quaternion.Inverse(at.Orientation));
    }

    private static string Told(IEnumerable<double> sides) => string.Join(" ", sides.Select(s => double.IsNaN(s) ? "-" : s.ToString("0.00"))) + " m";
}
