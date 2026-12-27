using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using WormholeDrive.Game;
using WormholeDrive.Game.Drive;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>The player's own ships, docked to each other as they left them: copies of them fly, the ships themselves aren't touched.</summary>
internal static class OwnShipsTests
{
    private const int MostShips = 2;

    public static IEnumerable<TestCase> All => [new([208], "Copies of your own docked ships go through and sit as before", Copies)];

    private static IEnumerable<Step> Copies(Bench on)
    {
        List<Travellers> theirs = [];
        var seen = new HashSet<Entity>();
        foreach (Entity drive in on.World.GetEntitiesOfType<WormholeDriveComponent>().Where(d => !d.Gone()))
            if (drive.GetTopLevelParent() is var grid && !seen.Contains(grid) && grid.TryGet<CubeGridComponent>() != null && grid.Data.Has<DynamicTag>())
            {
                Travellers group = Travellers.Gather(on.World, grid);
                seen.UnionWith(group.Members);
                if (group.Grids.Count() > 1)
                    theirs.Add(group);
            }
        if (theirs.Count == 0)
        {
            on.Note("No ship with a wormhole drive has another docked to it in this world, so there is nothing to copy.");
            yield break;
        }
        theirs = [.. theirs.OrderByDescending(Blocks).Take(MostShips)];
        for (int i = 0; i < theirs.Count; i++)
            foreach (Step step in Flies(on, theirs[i], on.Place + new Vector3D(0, 0, 1500 * i)))
                yield return step;
    }

    private static int Blocks(Travellers group) => group.Grids.Sum(Yard.Blocks);

    private static IEnumerable<Step> Flies(Bench on, Travellers own, Vector3D to)
    {
        on.Stage($"a copy of {own.Grids.Count()} ships and parts that hang together, {Blocks(own):N0} blocks");
        on.Engineer.Go(to + new Vector3D(60, 120, 90), to);
        int before = Blocks(own), parts = own.Grids.Count();
        var making = on.Yard.Copy(own.Root, to, full: true);
        yield return on.Until("the copy is built", () => making.IsCompleted, 60);
        List<Entity> made = [.. making.GetAwaiter().GetResult().Where(e => !e.Gone() && e.TryGet<CubeGridComponent>() != null)];
        made.ForEach(on.Yard.Adopt);
        yield return on.Wait(4);
        Entity drive = made.SelectMany(g => on.World.GetEntitiesOfType<WormholeDriveComponent>().Where(d => !d.Gone() && d.GetTopLevelParent() == g)).FirstOrDefault() ?? throw new StopTest("the copy has no wormhole drive");
        var ship = Craft.Of(on, Placed.Of(drive));
        List<Entity> others = [.. Travellers.Gather(on.World, ship.Grid).Grids.Where(g => g != ship.Grid)];
        on.Must(others.Count == parts - 1, "all of it hangs together as in the original", $"{others.Count + 1} of {parts} parts, {made.Sum(Yard.Blocks):N0} of {before:N0} blocks");
        foreach (Step step in ship.Open(500))
            yield return step;
        List<(Entity Grid, int Blocks, (Vector3D, Quaternion) Sat)> sat = [.. others.Select(g => (g, Yard.Blocks(g), Joints.Against(ship.Grid, g)))];
        int blocks = ship.Blocks;
        Vector3D course = ship.Hole!.Mouths[0].Door.Axis;
        foreach (Step step in ship.FlyThrough(course))
            yield return step;
        foreach (double later in new[] { 1.0, 9 })
        {
            yield return on.Wait(later);
            yield return on.Round(ship.Where);
            on.Engineer.Go(ship.Where + 160 * course + new Vector3D(0, 50, 0), ship.Where); // (ahead of it: behind it stands the opening)
            on.Must(!ship.Grid.Gone() && sat.All(s => !s.Grid.Gone()), "all of it has come out");
            double most = sat.Max(s => Joints.Changed(s.Sat, Joints.Against(ship.Grid, s.Grid)).Metres);
            on.Check(most < 0.1, $"everything sits where it sat, {later:0} s after the exit", $"{100 * most:0.0} cm off at most");
        }
        on.Check(ship.Blocks == blocks && sat.All(s => Yard.Blocks(s.Grid) == s.Blocks), "nothing broke");
        foreach (Step step in ship.Rest())
            yield return step;
        // (From where it flies to: behind it stands the opening it came out of, twice as wide as the ship.)
        foreach (Step step in on.Look("Own-ships-after-the-trip", ship.Where + 110 * course + new Vector3D(0, 50, 0), ship.Where, around: true))
            yield return step;
    }
}
