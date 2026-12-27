using Keen.Game2.Simulation.WorldObjects.SafeZones;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.ObjectBuilders;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>A wormhole that closes on a ship cuts it in two, but not where the game's own safe zones protect it.</summary>
internal static class SafeZoneTests
{
    public static IEnumerable<TestCase> All =>
    [
        new([155], "A wormhole that closes on a ship inside a safe zone leaves it whole", on => ShutOn(on, safe: true)),
        new([155], "Outside a safe zone it cuts the ship in two", on => ShutOn(on, safe: false, blasts: false)),
        new([155], "Outside a safe zone its edge blasts the ship as it closes", on => ShutOn(on, safe: false)),
    ];

    /// <param name="blasts">Without them only the cut itself is left: a blast may well take all of what is cut off with it.</param>
    private static IEnumerable<Step> ShutOn(Bench on, bool safe, bool blasts = true)
    {
        // (Else it waits for the ship, and pulls it in.)
        using var rules = new LentRules(on.World, own => own with { WaitsForShips = false, PullSpeed = 0, RingBlast = blasts ? own.RingBlast : 0 });
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => ship = made))
            yield return step;
        on.Stage("beams behind it, so that there is something to cut");
        Placed last = ship.Box;
        for (int i = 0; i < 5; i++)
        {
            last = on.Yard.Beside(last, "ArmorHeavyCube", new Vector3I(0, 0, 1));
            yield return on.Stands(last);
        }
        using var zone = new Zone(on);
        if (safe)
        {
            on.Stage("a safe zone round it, as the game's stations have one");
            SafeZoneComponent guard = zone.Around(ship.Where, 400);
            yield return on.Wait(1);
            on.Must(guard.Radius > 100 && new SafeZones(on.World).Over(ship.Grid.Get<Keen.Game2.Simulation.WorldObjects.CubeGrids.CubeGridComponent>()).Count > 0, "the game says that the ship is in a safe zone", $"it reaches {guard.Radius:0} m");
        }
        int blocks = ship.Blocks, others = on.Yard.Loose().Count;
        ship.Panel.Drive.OpenSeconds = 20;
        foreach (Step step in ship.Open(100))
            yield return step;
        Mouth mouth = ship.Hole!.Mouths[0];
        on.Stage("fly in slowly and stop with a third of it through");
        yield return on.Until("a third of the ship is through", () =>
        {
            ship.Push(mouth.Door.Axis * 12);
            return Through(ship, mouth) > 0.33;
        }, 25, () => ship.Stands(mouth.Door.Axis));
        double part = Through(ship, mouth);
        on.Stage("wait there until the wormhole closes by itself");
        yield return on.Until("the wormhole closes on it", () =>
        {
            if (!ship.Grid.Gone())
                ship.Push(Vector3D.Zero);
            return ship.Hole == null && !new Backstage(on.World).Stands(mouth);
        }, 90, () => $"{part:P0} of it was through");
        int left = ship.Grid.Gone() ? 0 : ship.Blocks, pieces = on.Yard.Loose().Count - others;
        if (safe)
        {
            on.Check(left == blocks, "inside the safe zone the ship is whole, down to the last block", $"{left} of {blocks} blocks");
            on.Check(pieces == 0, "and nothing has come off it", $"{pieces} pieces");
        }
        else if (blasts)
            on.Check(left < blocks, "outside of one it has lost blocks to the edge", $"{left} of {blocks} blocks left on it, {pieces} other pieces");
        else
            on.Check(left < blocks && pieces == 1, "outside of one it is in two pieces now", $"{left} of {blocks} blocks left on it, {pieces} other pieces");
        foreach (Step step in on.Look(safe ? "Shut-on-a-ship-in-a-safe-zone" : blasts ? "Blasted-as-it-shut" : "Shut-on-a-ship", mouth.Door.Centre + new Vector3D(28, 12, 6), mouth.Door.Centre))
            yield return step;
    }

    /// <summary>How much of a ship is through an opening, by its length.</summary>
    private static double Through(Craft ship, Mouth mouth)
    {
        ShipProfile shape = Travellers.Gather(ship.Panel.Drive.World, ship.Grid).Measure(mouth.Door.Axis);
        return (mouth.Door.Depth(shape.Centre) + shape.HalfLength) / (2 * shape.HalfLength);
    }

    /// <summary>A safe zone of the game's own, for as long as a test lasts.</summary>
    private sealed class Zone(Bench on) : IDisposable
    {
        private Entity? _made;

        public SafeZoneComponent Around(Vector3D at, float metres)
        {
            EntityObjectBuilder shape = (SafeZonesAdmin.GetSafeZonePrefab() ?? throw new StopTest("the game has no safe zones of its own any more")).Get();
            shape.OB<WorldTransformComponent, WorldTransformComponentObjectBuilder>().Transform = new WorldTransform(at, Quaternion.Identity);
            SafeZoneObjectBuilder about = shape.OB<SafeZoneComponent, SafeZoneObjectBuilder>();
            (about.Radius, about.ZoneName) = (metres, Yard.Called);
            return (_made = on.World.Get<IEntitySpawner>().SpawnEntity(shape)).Get<SafeZoneComponent>();
        }

        public void Dispose()
        {
            if (_made is { } zone && !zone.Gone())
                on.World.MarkEntityForClose(zone);
        }
    }
}
