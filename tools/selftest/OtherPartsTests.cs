using System.Text.Json;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game;
using WormholeDrive.Game.Drive;

namespace WormholeDrive.SelfTest;

/// <summary>
/// The successor of a block may be made of other parts, or name the same ones otherwise, as our two oldest generators did: what is saved of each part has
/// to find its place. Also run by tools/selftest/world/successors.sh, which lists the oldest generators with two of today's as their successors.
/// </summary>
internal static class OtherPartsTests
{
    private static readonly string Kept = Path.Combine(PluginPaths.Data, "saved-parts.json");

    /// <summary>The old one and its successor. The save has a WormholeDriveIndustrial of its own as well, whose list of parts is another one, but no military one.</summary>
    private static readonly (string Old, string New)[] Pairs = [("WormholeDrive", "WormholeDriveIndustrial"), ("WormholeDriveSmall", "WormholeDriveMilitary")];

    public static IEnumerable<TestCase> All => Environment.GetEnvironmentVariable("WORMHOLE_SELFTEST_AT_ONCE") == "1" ?
    [
        new([], "Saved with generators of other parts", Saves),
        new([], "Loaded with successors that have other parts", Loads),
    ] : [];

    private sealed record Before(string Gate, string Kind, string Successor, Dictionary<string, string> Parts);

    /// <summary>The list for successors.sh: block and definition of each, old and new.</summary>
    private static string List => string.Join(';', Pairs.Select(p => (Old: BlockBook.Get(p.Old), New: BlockBook.Get(p.New))).Select(p => $"{p.Old.Prefab.Composition!.Guid}={p.New.Prefab.Composition!.Guid};{p.Old.Cube.Guid}={p.New.Cube.Guid}"));

    private static IEnumerable<Step> Saves(Bench on)
    {
        var before = new List<Before>();
        foreach ((string kind, string successor) in Pairs.Append((Pairs[0].New, Pairs[0].New)))
        {
            Placed one = on.Yard.Found(kind, kind, on.Place + new Vector3D(200 * before.Count, 0, 0), Quaternion.CreateFromYawPitchRoll(0.7f, 0.4f, -1.1f));
            yield return on.Stands(one);
            WormholeDriveComponent drive = one.Get<WormholeDriveComponent>();
            (drive.JumpKm, drive.OpenSeconds, drive.CloseBehind, drive.StoredKj, drive.Failsafe) = (111 + before.Count, 33, true, 654_321, false);
            before.Add(new Before(drive.GateId, kind, successor, SavedBlock.PartsOf(on.World, drive)));
        }
        File.WriteAllText(Kept, JsonSerializer.Serialize(before));
        File.WriteAllText(Path.Combine(PluginPaths.Data, "successors.txt"), List);
        foreach (Step step in SaveTests.Save(on, "Self-test parts"))
            yield return step;
    }

    private static IEnumerable<Step> Loads(Bench on)
    {
        foreach (Before before in JsonSerializer.Deserialize<Before[]>(File.ReadAllText(Kept))!)
        {
            WormholeDriveComponent drive = on.World.GetEntitiesOfType<WormholeDriveComponent>().Select(e => e.Get<WormholeDriveComponent>()).FirstOrDefault(d => d.GateId == before.Gate)
                ?? throw new StopTest($"generator {before.Gate[..6]}, now a {before.Successor}, isn't there");
            on.Check(drive.Entity.DebugName == before.Successor + "_ServerComposition", $"a {before.Successor} stands there", $"{drive.Entity.DebugName}, {drive.Size}");
            Dictionary<string, string> now = SavedBlock.PartsOf(on.World, drive);
            foreach ((string part, string text) in before.Parts)
            {
                string due = SavedBlock.Today(text).Replace($"{{Loc:{before.Kind}}}", $"{{Loc:{before.Successor}}}"); // (nobody has named it: it is called what its kind is called)
                on.Check(now.TryGetValue(part, out string? has) && has == due, $"with its {part}", has == null ? "gone" : has == due ? $"{due.Length} characters alike" : SavedBlock.Differences(due, has));
            }
        }
        yield return on.Wait(1);
    }
}
