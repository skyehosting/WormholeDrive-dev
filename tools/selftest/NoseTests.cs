using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.SelfTest;

/// <summary>Ships docked together, flown from the smaller one and into the wormhole sideways: the tunnel turns all of it to where that pilot looks, however heavy it is.</summary>
internal static class NoseTests
{
    private const float Fast = 60; // m/s

    public static IEnumerable<TestCase> All =>
    [
        new([216], "Docked ships that fly in sideways are turned to where their pilot looks", on => Sideways(on, heavy: false, askew: 20)),
        new([216], "And so are heavy ones", on => Sideways(on, heavy: true, askew: -35)),
    ];

    private static IEnumerable<Step> Sideways(Bench on, bool heavy, double askew)
    {
        Coupled pair = null!;
        foreach (Step step in Coupled.Build(on, on.Place, heavy, made => pair = made, more: "Cockpit150"))
            yield return step;
        Placed seat = pair.More!;
        on.Engineer.Sit(seat);
        yield return on.Until("the engineer sits in the docked craft's cockpit", () => on.Engineer.Sits, 10);
        foreach (Step step in pair.Ship.Open(1000))
            yield return step;
        Vector3D course = pair.Ship.Forward;
        pair.Remember();
        Vector3 look = seat.Block.Data.GetWorldTransform().Orientation.GetForward();
        pair.Turn(askew, Vector3.Normalize(Vector3.Cross(look, (Vector3)course)));
        yield return on.Wait(1);
        pair.Same("turned aside before the opening");
        double entered = Off(seat, course);
        Vector3 up = Up(seat);
        on.Note($"the pilot looks {entered:0} degrees off the way in");
        var watch = new Watch([new Built("the ship", pair.Ship.Where, pair.Ship.Blocks), new Built("the docked craft", pair.Other.Data.GetWorldTransform().Position, Yard.Blocks(pair.Other))], []);
        using (var eyes = new Eyes(on, watch))
        {
            foreach (Step step in eyes.Open(on))
                yield return step;
            double worst = 0, speed = 0, over = double.NaN, late = 0, fastest = 0, last = double.NaN, at = double.NaN;
            bool been = false;
            yield return on.Until("they are through", () =>
            {
                eyes.Look();
                worst = Math.Max(worst, pair.Moved.Metres);
                if (pair.Ship.Trip != null)
                {
                    been = true;
                    double off = Off(seat, course);
                    if (on.Now - at is > 0.2 and < 1 && !double.IsNaN(last))
                        fastest = Math.Max(fastest, Math.Abs(off - last) / (on.Now - at));
                    if (double.IsNaN(at) || on.Now - at > 0.2)
                        (last, at) = (off, on.Now);
                    late = off;
                }
                else if (!been)
                    pair.Ship.Push(course * (speed = Math.Min(Fast, speed + 0.25)));
                else if (double.IsNaN(over))
                    over = on.Now;
                return on.Now - over > 3;
            }, 120, () => pair.Ship.Stands(course));
            on.Must(entered > 30, "they flew in far off to one side", $"{entered:0} degrees");
            on.Check(late < 1.5, "at the end of the tunnel their pilot looks ahead", $"{late:0.0} degrees off");
            on.Check(Off(seat, course) < 1.5, "and so they come out", $"{Off(seat, course):0.0} degrees off");
            on.Check(fastest < 32, "they were turned gently", $"{fastest:0} degrees a second at most");
            on.Note($"what was up for the pilot is {Math.Acos(Math.Clamp(Vector3.Dot(up, Up(seat)), -1, 1)) * 180 / Math.PI:0} degrees off now");
            on.Check(worst < 0.05, "the docked craft stays in its place all the while", $"{100 * worst:0.0} cm at most");
            (double most, IReadOnlyList<double> shifted) = watch.Shifted(1);
            on.Check(most < 0.05, $"and is drawn there in every picture {eyes.Whose}", $"{100 * most:0.0} cm off at most, {shifted.Count} of {watch.Seen.Count} pictures");
        }
        on.Engineer.GetUp();
        yield return on.Until("they get up again", () => !on.Engineer.Sits, 10);
        pair.Same("after the ride");
        pair.Ship.Follow();
    }

    /// <summary>How far off that way a seat looks, in degrees.</summary>
    public static double Off(Placed seat, Vector3D way) =>
        Math.Acos(Math.Clamp(Vector3D.Dot((Vector3D)seat.Block.Data.GetWorldTransform().Orientation.GetForward(), way), -1, 1)) * 180 / Math.PI;

    private static Vector3 Up(Placed seat) => seat.Block.Data.GetWorldTransform().Orientation.GetUp();
}
