using System.Text.Json;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game;
using WormholeDrive.Game.Drive;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>
/// A world saved while a ship with another docked to it is in the tunnel, and loaded again. Only in the windowless test world: a player's
/// game can't load a world while the tests in it go on. Two runs: the first saves it, the second is started with what was saved.
/// </summary>
internal static class SaveTests
{
    private static readonly string Asked = Path.Combine(PluginPaths.Data, "world.save"), Kept = Path.Combine(PluginPaths.Data, "saved-trip.json");

    public static IEnumerable<TestCase> All => Environment.GetEnvironmentVariable("WORMHOLE_SELFTEST_AT_ONCE") == "1" ?
    [
        new([124], "Saved inside the tunnel, with a ship docked", Saves),
        new([124], "Loaded inside the tunnel, with a ship docked", Loads),
    ] : [];

    private sealed record Before(string Drive, int Blocks, int Docked, double[] At, double[] Turned, double[] Exit, bool Halfway, double Ice, double Inside);

    private static IEnumerable<Step> Saves(Bench on)
    {
        Coupled pair = null!;
        foreach (Step step in Coupled.Build(on, on.Place, heavy: false, made => pair = made))
            yield return step;
        pair.Remember();
        Vector3D from = pair.Ship.Where, way = pair.Ship.Forward;
        foreach (Step step in pair.Ship.Open(1000))
            yield return step;
        foreach (Step step in pair.Ship.FlyIn())
            yield return step;
        yield return on.Wait(15);
        on.Stage("save the world in the middle of the trip");
        (Vector3D at, Quaternion turned) = Joints.Against(pair.Ship.Grid, pair.Other);
        Vector3D goes = from + way * 1_000_000;
        var before = new Before(pair.Ship.Panel.Drive.GateId, pair.Ship.Blocks, Yard.Blocks(pair.Other), [at.X, at.Y, at.Z], [turned.X, turned.Y, turned.Z, turned.W], [goes.X, goes.Y, goes.Z], pair.Ship.Trip != null, new Backstage(on.World).IceFor(pair.Ship.Panel), Goods.IceInside(pair.Ship.Drive));
        on.Must(before.Halfway, "it is still in the tunnel");
        on.Must(before.Inside > 1000, "and has ice in its generator", $"{before.Inside:N0} of {before.Ice:N0} kg");
        File.WriteAllText(Kept, JsonSerializer.Serialize(before));
        foreach (Step step in Save(on, "Self-test tunnel"))
            yield return step;
        yield return on.Until("the ship that was saved comes out as well", () => pair.Ship.Trip == null, 120);
        pair.Same("as it comes out");
    }

    /// <summary>Has the test world save itself under a name (tools/selftest/world/Saves.cs).</summary>
    internal static IEnumerable<Step> Save(Bench on, string name)
    {
        File.WriteAllText(Asked, name);
        yield return on.Until("the world is saved", () => !File.Exists(Asked), 60);
        string said = File.ReadAllText(Asked + "d");
        on.Must(said == "Success", "the game says so", said);
    }

    private static IEnumerable<Step> Loads(Bench on)
    {
        on.Must(File.Exists(Kept), "a world was saved for this", Kept);
        Before before = JsonSerializer.Deserialize<Before>(File.ReadAllText(Kept))!;
        WormholeDriveComponent? drive = null;
        yield return on.Until("the ship is there again", () => (drive = on.World.GetEntitiesOfType<WormholeDriveComponent>().Select(e => e.Get<WormholeDriveComponent>()).FirstOrDefault(d => d.GateId == before.Drive)) != null, 10);
        Craft ship = Craft.Of(on, Placed.Of(drive!.Entity));
        Entity[] rest = [.. ship.Grid.Get<CubeGridComponent>().GetAllGridsInShip().Where(g => g != ship.Grid)];
        on.Check(ship.Blocks == before.Blocks, "with every block", $"{ship.Blocks} of {before.Blocks}");
        (double ice, double inside) = (new Backstage(on.World).IceFor(ship.Panel), Goods.IceInside(ship.Drive));
        on.Check(inside > before.Inside - 1000 && ice > before.Ice - 1000 && ice <= before.Ice, "with the ice that was in its generator, less what has melted since", $"{before.Inside:N0} to {inside:N0} kg, with the container's {before.Ice:N0} to {ice:N0}");
        yield return on.Hope("what was docked to it is docked again", () => (rest = [.. ship.Grid.Get<CubeGridComponent>().GetAllGridsInShip().Where(g => g != ship.Grid)]).Length == 1, 10, () => $"{rest.Length} other grids");
        on.Note(ship.Trip is { } trip ? $"it is in the tunnel, trip {trip.Id}" : $"it isn't in the tunnel, but {(ship.Where - Exit(before)).Length() / 1000:N0} km from where it was going");
        yield return on.Until("the trip goes on and it comes out", () => ship.Trip == null, 180);
        yield return on.Wait(3);
        double off = (ship.Where - Exit(before)).Length() / 1000;
        on.Check(off < 50, "near where it was going", $"{off:N1} km off");
        rest = [.. ship.Grid.Get<CubeGridComponent>().GetAllGridsInShip().Where(g => g != ship.Grid)];
        on.Must(rest.Length == 1 && Yard.Blocks(rest[0]) == before.Docked, "with the docked ship, whole", $"{rest.Length} docked, {(rest.Length > 0 ? Yard.Blocks(rest[0]) : 0)} of {before.Docked} blocks");
        (double metres, double degrees) = Joints.Changed((new Vector3D(before.At[0], before.At[1], before.At[2]), new Quaternion((float)before.Turned[0], (float)before.Turned[1], (float)before.Turned[2], (float)before.Turned[3])), Joints.Against(ship.Grid, rest[0]));
        on.Check(metres < 0.05 && degrees < 1, "in the very place it had", $"{100 * metres:0.0} cm, {degrees:0.0} degrees");
        yield return on.Wait(10);
        on.Check(ship.Trip == null && ship.Blocks == before.Blocks, "and all is still well ten seconds later");
    }

    private static Vector3D Exit(Before before) => new(before.Exit[0], before.Exit[1], before.Exit[2]);
}
