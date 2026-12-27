using Keen.Game2.Simulation.StreamedUI.Categories;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Drive;

namespace WormholeDrive.SelfTest;

/// <summary>The Cage and the Vessel as blocks: in the build menu, against every side, built up from the empty frame, painted.</summary>
internal static class StationBlockTests
{
    private static readonly string[] Both = ["WormholeDriveStationCage", "WormholeDriveStationVessel"];

    public static IEnumerable<TestCase> All => [new([192], "The Cage and the Vessel: in the menu, placed on every side, welded up and painted", Placing)];

    private static IEnumerable<Step> Placing(Bench on)
    {
        on.Stage("the build menu");
        // (Every block has a tile of its own that is in no menu; what is offered is in one more, together with others.)
        static BlockGroupDefinition[] Tiles(string block) => [.. BlockBook.Get(block).Cube.BlockKind?.BlockGroups ?? []];
        BlockGroupDefinition[] shared = [.. Tiles(Both[0]).Intersect(Tiles(Both[1]))];
        on.Check(shared.Length == 1, "the Cage and the Vessel share a tile of the menu", $"{shared.Length}");
        foreach (string block in BlockBook.All.Keys.Where(k => k.StartsWith("WormholeDriveStation") && !Both.Contains(k)))
            on.Check(!Tiles(block).Intersect(shared).Any() && Tiles(block).Length < 2, $"{block} isn't offered", $"{Tiles(block).Length}");

        on.Stage("against every side of a block on a station");
        int row = 0;
        foreach (string block in Both)
        {
            int stand = 0;
            var refused = new List<string>();
            foreach (Vector3I side in new[] { new Vector3I(1, 0, 0), new Vector3I(-1, 0, 0), new Vector3I(0, 1, 0), new Vector3I(0, -1, 0), new Vector3I(0, 0, 1), new Vector3I(0, 0, -1) })
            {
                Placed box = on.Yard.Found($"{block} {side}", "CargoContainer250", on.Place + new Vector3D(40 * (row % 6), 0, -40 * (row++ / 6)));
                yield return on.Stands(box);
                Placed? drive = null;
                try
                {
                    drive = on.Yard.Against(box, block, side);
                }
                catch (StopTest no)
                {
                    refused.Add($"{side}: {no.Message}");
                }
                if (drive == null)
                    continue;
                yield return on.Stands(drive);
                stand += drive.Stands ? 1 : 0;
            }
            on.Check(stand == 6, $"the {block} can be placed on all six", refused.Count == 0 ? $"{stand}" : string.Join("; ", refused));
        }
        on.Yard.Clear();
        yield return on.Wait(1);

        foreach (string name in Both)
        {
            on.Stage($"{name}: welded up from the empty frame");
            Placed battery = on.Yard.Found($"a {name} on its own", "Battery250", on.Place + new Vector3D(0, 0, 60 * Array.IndexOf(Both, name)));
            yield return on.Stands(battery);
            Placed drive = on.Yard.Attach(battery, name);
            yield return on.Stands(drive);
            CubeBlockComponent block = drive.Get<CubeBlockComponent>();
            WormholeDriveComponent works = drive.Get<WormholeDriveComponent>();
            block.ChangeBuildProgress(-0.99f);
            yield return on.Wait(1);
            on.Check(!works.Working, "as a frame it doesn't work", $"built {100 * block.EffectiveBuildProgress:0} %");
            foreach (double to in new[] { 0.25, 0.5, 0.75, 1 })
            {
                yield return on.Until($"built to {100 * to:0} %", () =>
                {
                    if (block.EffectiveBuildProgress >= to - 0.001)
                        return true;
                    block.ChangeBuildProgress(0.02f);
                    return false;
                }, 10, () => $"built {100 * block.EffectiveBuildProgress:0} %");
                on.Check(drive.Stands, "it still stands");
                foreach (Step step in on.Look($"{Short(name)}-built-{100 * to:0}", Before(drive), At(drive), 1.5))
                    yield return step;
            }
            yield return on.Until("whole, it works", () => works.Working, 10);

            on.Stage($"{name}: painted red, then blue");
            foreach ((string colour, ColorHSV paint) in new[] { ("red", new ColorHSV(0, 0.9f, 0.7f, 1)), ("blue", new ColorHSV(0.6f, 0.9f, 0.7f, 1)) })
            {
                block.Color = paint;
                yield return on.Wait(0.5);
                on.Check(block.Color == paint, $"it takes the {colour} paint");
                foreach (Step step in on.Look($"{Short(name)}-painted-{colour}", Before(drive), At(drive), 1.5))
                    yield return step;
            }
        }
    }

    private static string Short(string name) => name.Replace("WormholeDriveStation", "");

    private static Vector3D At(Placed drive) => drive.Block.Data.GetWorldTransform().Position;

    /// <summary>In front of it, a little aside and above.</summary>
    private static Vector3D Before(Placed drive)
    {
        WorldTransform at = drive.Block.Data.GetWorldTransform();
        return at.Position + 8 * (Vector3D)at.Orientation.GetForward() + 3 * (Vector3D)at.Orientation.GetRight() + 2 * (Vector3D)at.Orientation.GetUp();
    }
}
