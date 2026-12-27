using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.SelfTest;

/// <summary>A player in the middle of a convoy, as with the panel's "Escort ships": one ship right ahead, one behind, and neither may ever vanish.</summary>
internal static class EscortTests
{
    private const double Fast = 55, Quick = 400; // m/s: how they fly, and what no ship is seen to outrun

    public static IEnumerable<TestCase> All => [new([96], "The ship right ahead stays in sight, and the one behind", InTheMiddle)];

    private static IEnumerable<Step> InTheMiddle(Bench on)
    {
        var all = new List<Craft>();
        Vector3D ahead = Vector3D.Zero;
        foreach (string place in new[] { "ahead", "in the middle, the player's own", "behind" })
        {
            on.Stage($"the ship {place}");
            foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place - ahead * 60 * all.Count, all.Add))
                yield return step;
            ahead = all[0].Forward;
        }
        (Craft first, Craft own, Craft last) = (all[0], all[1], all[2]);
        first.Panel.Drive.OpenSeconds = 60;
        foreach (Step step in first.Open(1000))
            yield return step;
        Placed seat = on.Yard.Beside(own.Drive, "Cockpit150", new Vector3I(1, 0, 0));
        yield return on.Stands(seat);
        on.Engineer.Sit(seat);
        yield return on.Until("the player sits in the middle one", () => on.Engineer.Sits, 10);
        yield return on.Wait(2);
        Built[] ships = [new("the player's ship", own.Where, own.Blocks), new("the ship ahead", first.Where, first.Blocks), new("the ship behind", last.Where, last.Blocks)];
        var watch = new Watch(ships, []);
        using var eyes = new Eyes(on, watch);
        foreach (Step step in eyes.Open(on))
            yield return step;
        on.Stage("all three fly in, close behind each other");
        bool[] been = new bool[3];
        double speed = 0, over = double.NaN;
        yield return on.Until("all of them are through", () =>
        {
            eyes.Look();
            speed = Math.Min(Fast, speed + 0.25);
            for (int i = 0; i < 3; i++)
                if (all[i].Trip != null)
                    been[i] = true;
                else if (!been[i])
                    all[i].Push(ahead * speed);
            if (been.All(b => b) && all.All(c => c.Trip == null) && double.IsNaN(over))
                over = on.Now;
            return on.Now - over > 3;
        }, 150, () => string.Join(", ", all.Select((c, i) => $"{i + 1}: {(c.Trip != null ? "inside" : been[i] ? "out" : "before it")}")));
        on.Must(watch.Failed == null, "they could be watched all the way", watch.Failed);
        on.Note($"{watch.Seen.Count} pictures {eyes.Whose}, {1000 * watch.LongestPause:0} ms the longest between two");
        for (int i = 1; i < ships.Length; i++)
        {
            IReadOnlyList<string> breaks = watch.Breaks(i, Quick);
            string seen = breaks.Count == 0 ? "in none" : $"in {breaks.Count}: {string.Join("; ", breaks.Take(6))}";
            if (eyes.Played)
                on.Check(breaks.Count == 0, $"{ships[i].Name} never vanishes from the picture or leaps", seen);
            else
                on.Must(breaks.Count > 0, $"{ships[i].Name} is somewhere else in the server's world as it is taken in and let out, and the test sees it", seen);
        }
        double before = Vector3D.Dot(first.Where - own.Where, ahead), after = Vector3D.Dot(last.Where - own.Where, ahead);
        on.Check(before is > 30 and < 120, "the first is still ahead at the end", $"{before:0} m");
        on.Check(after is < -30 and > -120, "and the last behind", $"{-after:0} m");
        on.Engineer.GetUp();
        yield return on.Until("the player gets up", () => !on.Engineer.Sits, 10);
        own.Follow();
    }
}
