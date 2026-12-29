using System.Text.Json;
using Keen.Game2.Simulation.GameSystems.BlockPlacement;
using Keen.Game2.Simulation.GameSystems.BlockPlacement.Projections;
using Keen.Game2.Simulation.Utils;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Toolbar;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.ObjectBuilders;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game;
using WormholeDrive.Game.Drive;

namespace WormholeDrive.SelfTest;

/// <summary>
/// A world from before a generator was replaced, loaded with others in their place (Game/BlockSwap.cs). Only in the windowless test world, in
/// three runs: tools/selftest/world/successors.sh saves it, makes a copy of the plugin in which two generators stand under other IDs, loads
/// the world with that, saves it, and loads that once more with nothing left to replace.
/// </summary>
internal static class SuccessorTests
{
    private static readonly string Kept = Path.Combine(PluginPaths.Data, "saved-generators.json"), Drawn = Path.Combine(PluginPaths.Data, "blueprint");
    private static readonly string[] Replaced = ["WormholeDriveIndustrial", "WormholeDriveStationCage"];

    public static IEnumerable<TestCase> All => Environment.GetEnvironmentVariable("WORMHOLE_SELFTEST_AT_ONCE") == "1" ?
    [
        new([], "Saved before generators were replaced", Saves),
        new([], "Loaded with others in their place", on => Loads(on, again: false)),
        new([], "Loaded once more with nothing left to replace", on => Loads(on, again: true)),
    ] : [];

    /// <param name="Still">What is saved of each generator that nobody uses, by its name.</param>
    private sealed record Before(Dictionary<string, string> Still, string Ship, int Blocks, int Docked, string Home, string Far, string Stored, double[] StoredAt);

    private static IEnumerable<Step> Saves(Bench on)
    {
        Coupled pair = null!;
        foreach (Step step in Coupled.Build(on, on.Place + new Vector3D(0, 2000, 0), heavy: false, made => pair = made))
            yield return step;
        Placed seat = on.Yard.Beside(pair.Ship.Drive, "Cockpit150", new Vector3I(1, 0, 0));
        yield return on.Stands(seat);
        Mentions.Leave(on, Replaced[0], seat, pair.Ship.Drive);
        GateTests.Pair gate = null!;
        foreach (Step step in GateTests.Linked(on, TestPlace.Near(on.Place + new Vector3D(0, 5000, 0)), made => gate = made))
            yield return step;

        on.Stage("a leaning station with a ship generator and a station generator on it: turned, painted, named, not quite built, and set up in their own way");
        Placed last = on.Yard.Found("all kinds", "ArmorHeavyCube", on.Place, Quaternion.CreateFromYawPitchRoll(0.7f, 0.4f, -1.1f));
        yield return on.Stands(last);
        var still = new List<Placed>();
        foreach (string kind in Replaced)
        {
            still.Add(on.Yard.Turned(last, kind, made => SetUp(made, $"Old faithful {still.Count}")));
            yield return on.Stands(still[^1]);
            on.Note($"{kind} at {still[^1].Cell}, looking {still[^1].Turn.Forward} with {still[^1].Turn.Up} up");
            last = on.Yard.Attach(still[^1], "ArmorHeavyCube");
            yield return on.Stands(last);
        }
        on.Stage("a blueprint of it, a projection, and a wreck in a place the game puts away");
        EntityBundle drawn = GridSerializationExtensions.SerializeGridToBundle(last.Grid.Get<CubeGridComponent>(), null, on.World)!.Value.Item1;
        var writing = new BlueprintFile(Drawn).Write(drawn);
        yield return on.Until("the blueprint is written", () => writing.IsCompleted, 10);
        on.Must(writing.GetAwaiter().GetResult(), "whole");
        Placed frame = on.Yard.Found("to be projected", Replaced[0], on.Place + new Vector3D(0, 200, 0), still: false);
        yield return on.Stands(frame);
        Projected.Show(on, frame.Grid, on.Place + new Vector3D(0, 260, 0));
        Vector3D putAway = on.Place + new Vector3D(1000, 0, 0);
        Placed wreck = on.Yard.Found("wreck", Replaced[0], putAway, still: false);
        yield return on.Stands(wreck);
        wreck.Get<WormholeDriveComponent>().JumpKm = 321;
        string stored = wreck.Get<WormholeDriveComponent>().GateId;

        on.Stage("the game puts the wreck away");
        yield return on.Wait(1);
        WorldPlace place = WorldPlace.Make(on.World, Around(putAway));
        yield return on.Until("the game takes it into one of the world's places", place.TakesIn, 15);
        yield return on.Until("and puts it away", () => { place.PutAway(); return Find(on, stored) == null; }, 30);
        yield return on.Wait(2); // (its files are written beside: a save in the same moment doesn't find them yet)

        Write(on, new Before([], pair.Ship.Panel.Drive.GateId, pair.Ship.Blocks, Yard.Blocks(pair.Other), gate.Home.Panel.Drive.GateId, gate.Far.Panel.Drive.GateId, stored, [putAway.X, putAway.Y, putAway.Z]), still.Select(s => s.Get<WormholeDriveComponent>()));
        foreach (Step step in SaveTests.Save(on, "Self-test generators"))
            yield return step;
    }

    private static IEnumerable<Step> Loads(Bench on, bool again)
    {
        Before before = JsonSerializer.Deserialize<Before>(File.ReadAllText(Kept))!;
        on.Note($"{BlockSuccessors.All.Count} IDs are listed with a successor");
        foreach ((string id, string text) in before.Still)
        {
            on.Must(Find(on, id) != null, $"generator {id[..6]} is there");
            WormholeDriveComponent drive = Find(on, id)!;
            (string due, string now) = (SavedBlock.Today(text), SavedBlock.Of(on.World, drive));
            on.Check(now == due, $"{drive.Name}, {drive.Entity.DebugName}: cell, turn, paint, build state, rights, owner, settings and charge are what they were", now == due ? $"{now.Length} characters alike" : SavedBlock.Differences(due, now));
            string[] parts = MovingParts.Of(drive.Entity);
            if (Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_PLAYER") is null or "") // (else the test world takes out whatever is drawn)
                on.Check(parts.Length > 0, "a player's game gives it the moving parts of the block that stands there now", string.Join(", ", parts));
            on.Check(drive.Size == (drive.Entity.DebugName.Contains("Station") ? DriveSize.StationCage : DriveSize.Industrial), "it is the kind it was", $"{drive.Size}");
        }
        WormholeDriveComponent own = Find(on, before.Ship) ?? throw new StopTest("the ship's generator isn't there");
        on.Check(own.Name.Contains("Industrial") && !BlockSuccessors.All.Keys.Any(old => own.Name.Contains(old.ToString())), "one that nobody has named is called what its kind is called", own.Name);

        Mentions.Check(on, Replaced[0], Placed.Of(Yard.Of<BlockToolbarServerComponent>(own.Grid.Entity)!.Block.Entity), own.Entity);

        on.Stage("somebody comes near the place that was put away");
        WorldPlace place = WorldPlace.Find(on.World, Around(new(before.StoredAt[0], before.StoredAt[1], before.StoredAt[2]))) ?? throw new StopTest("the world's place isn't there any more");
        yield return on.Until("the wreck is there with its generator", () => { place.Load(); return Find(on, before.Stored) != null; }, 20);
        on.Check(Find(on, before.Stored)!.JumpKm == 321, "set as it was", $"{Find(on, before.Stored)!.JumpKm} km");

        if (!again)
        {
            on.Stage("weld the generator of the projection, and build the blueprint");
            Entity projection = on.World.GetEntitiesOfType<ProjectionSourceComponent>().FirstOrDefault() ?? throw new StopTest("the projection isn't there");
            (BuildResultEnum result, Entity? block) = Projected.Weld(on, projection);
            on.Check(result == BuildResultEnum.Success && block?.TryGet<WormholeDriveComponent>()?.Size == DriveSize.Industrial, "the projected generator is built", $"{result}, {block?.DebugName}");
            var reading = new BlueprintFile(Drawn).Read();
            yield return on.Until("the blueprint is read", () => reading.IsCompleted, 20);
            var building = on.Yard.Spawn(reading.GetAwaiter().GetResult(), on.Place + new Vector3D(300, 0, 0));
            yield return on.Until("and built", () => building.IsCompleted, 10);
            Entity[] made = building.GetAwaiter().GetResult();
            made.ToList().ForEach(on.Yard.Adopt);
            yield return on.Wait(0.5);
            int whole = Yard.Blocks(Find(on, before.Still.Keys.First())!.Grid.Entity);
            on.Check(made.Length == 1 && Yard.Blocks(made[0]) == whole, "with every block", $"{made.Sum(Yard.Blocks)} of {whole}");
            on.Check(Yard.Of<WormholeDriveComponent>(made[0]) is { JumpKm: 123, CloseBehind: true } copy && copy.Name.StartsWith("Old faithful"), "its generators set and named as they were");

            Write(on, before, before.Still.Keys.Select(id => Find(on, id)!));
            foreach (Step step in SaveTests.Save(on, "Self-test generators"))
                yield return step;
        }

        on.Stage("the station gate, and the ship");
        (Panel home, Panel far) = (new Panel(Placed.Of(Find(on, before.Home)!.Entity)), new Panel(Placed.Of(Find(on, before.Far)!.Entity)));
        on.Check(home.Drive.PartnerId == before.Far && far.Drive.PartnerId == before.Home, "both stations still name each other");
        yield return on.Until("their gate stands open again", () => new Backstage(on.World).Of(home) is { } gate && gate == new Backstage(on.World).Of(far) && gate.Mouths.All(m => m.Cycle.PhaseAt(m.Age(new Backstage(on.World).Now)) == MouthPhase.Open), 90, () => home.Text);
        Craft ship = Craft.Of(on, Placed.Of(own.Entity));
        Entity[] Docked() => [.. ship.Grid.Get<CubeGridComponent>().GetAllGridsInShip().Where(g => g != ship.Grid)];
        on.Must(ship.Blocks == before.Blocks && Docked() is [var other] && Yard.Blocks(other) == before.Docked, "the ship is whole, with what was docked to it", $"{ship.Blocks} of {before.Blocks} blocks, {Docked().Length} docked");
        ship.Follow(); // (an opening with nobody near isn't watched)
        Vector3D from = ship.Where;
        foreach (Step step in ship.Open(400).Concat(ship.FlyThrough()))
            yield return step;
        yield return on.Wait(3);
        double km = (ship.Where - from).Length() / 1000;
        on.Check(km is > 390 and < 410, "it opens a wormhole and comes out 400 km on", $"{km:0.0} km");
        on.Check(ship.Blocks == before.Blocks && Docked() is [var still] && Yard.Blocks(still) == before.Docked, "whole, and with what is docked to it");
    }

    private static BoundingBoxD Around(Vector3D place) => new(place - new Vector3D(30), place + new Vector3D(30));

    private static WormholeDriveComponent? Find(Bench on, string id) =>
        on.World.GetEntitiesOfType<WormholeDriveComponent>().Where(e => !e.Gone()).Select(e => e.Get<WormholeDriveComponent>()).FirstOrDefault(d => d.GateId == id);

    private static void Write(Bench on, Before before, IEnumerable<WormholeDriveComponent> still) =>
        File.WriteAllText(Kept, JsonSerializer.Serialize(before with { Still = still.ToDictionary(d => d.GateId, d => SavedBlock.Of(on.World, d)) }));

    /// <summary>Everything other than a new block has it.</summary>
    private static void SetUp(EntityObjectBuilder made, string name)
    {
        var block = (PowerableBlockObjectBuilder)made.OB<CubeBlockComponent, CubeBlockObjectBuilder>();
        (block.Color, block.BuildProgress, block.HealthIntegrity, block.DisplayName, block.ShowOnHud) = (new ColorHSV(0.83f, 0.61f, 0.42f, 1), 0.85f, 0.9f, name, true);
        WormholeDriveObjectBuilder drive = made.OB<WormholeDriveComponent, WormholeDriveObjectBuilder>();
        (drive.JumpKm, drive.GateMetres, drive.OpenSeconds, drive.CloseBehind) = (123, 40, 77, true);
        drive.GateId = new SavedName(drive.GateId, Failsafe: false, WormholeScale: 3.5f).Write();
        (drive.GateRight, drive.GateUp, drive.GateAhead, drive.GateTurn) = (3, -4, 60, 30);
        (drive.Coolant, drive.NoBackupCoolant, drive.NoLightFlicker, drive.Alarm) = ("Hydrogen", true, true, AlarmSounds.All[^1].Name);
        drive.StoredKj = 7_654_321;
    }
}
