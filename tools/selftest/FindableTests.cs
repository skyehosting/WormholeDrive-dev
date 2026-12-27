using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>"Who can find this gate" in a station drive's panel: what its owner chooses there, and what they and a stranger read in their own lists.</summary>
internal static class FindableTests
{
    private const string Stranger = "1234567"; // (a player nobody here is in a faction with)

    public static IEnumerable<TestCase> All => [new([109], "Who can find a gate: by name, by a code, or only the faction", Choices)];

    private static IEnumerable<Step> Choices(Bench on)
    {
        Crewed crew = null!;
        foreach (Step step in Crewed.Build(on, "WormholeDriveIndustrial", made => crew = made))
            yield return step;
        on.Engineer.GetUp();
        yield return on.Until("the player gets up", () => !on.Engineer.Sits, 10);
        GateTests.Pair pair = null!;
        Vector3D near = on.Place + new Vector3D(3000, 0, 0);
        foreach (Step step in GateTests.Linked(on, TestPlace.Near(near), made => pair = made))
            yield return step;
        var behind = new Backstage(on.World);
        PlaceSheet list = crew.Places;
        Vector3D panel = pair.Home.Panel.Drive.Entity.Data.GetWorldTransform().Position;
        on.Engineer.Go(panel + new Vector3D(0, 12, 0), panel); // (the server asks whether whoever presses stands there)
        foreach (string choice in new[] { GateMark.ByName, GateMark.ByCode, GateMark.OwnOnly })
        {
            on.Stage($"choose \"{Said(choice)}\"");
            behind.AskAs(list.Who, pair.Home.Panel.Drive, new Request(ServerWords.Findable) { Id = choice });
            yield return on.Until("the panel marks that choice", () => Marked() == choice, 5, () => Marked() ?? "none");
            yield return on.Wait(2);
            on.Check(Marked() == choice, "and it stays");
            GateFinds told = list.Finds(pair.Home.Panel.Drive)!;
            on.Check(told.Name.Length > 0 && told.Code.Length > 0 && told.Name != told.Code, "it knows a name and a code to show others", $"\"{told.Name}\", \"{told.Code}\"");
            yield return on.Hope("in the owner's own list the station stands by its name", () => list.Rows.Any(r => r.Name.Contains(Cut(told.Name))), 10, () => list.Text());
            on.Check(!list.Rows.Any(r => r.Name.Contains(told.Code)), "and nowhere by its code");
            // (Nobody is told of a gate they have never been near: a stranger knows it once they have seen it.)
            string? seen = list.ReadBy(Stranger, pair.Home.Panel.Drive);
            on.Check(seen != null == (choice != GateMark.OwnOnly), choice == GateMark.OwnOnly ? "a stranger can't find it at all" : "a stranger can find it");
            if (seen != null)
                on.Check(choice == GateMark.ByName ? seen.Contains(told.Name) : seen.Contains(told.Code) && !seen.Contains(told.Name), "and reads what the panel says they would", $"\"{seen}\"");
        }
        behind.AskAs(list.Who, pair.Home.Panel.Drive, new Request(ServerWords.Findable) { Id = GateMark.ByCode });

        string? Marked() => list.Finds(pair.Home.Panel.Drive)?.Choice;
    }

    private static string Cut(string name) => name.Length > 30 ? name[..30] : name; // (long names are cut in the list)

    private static string Said(string choice) => choice == GateMark.ByName ? "everyone, by name" : choice == GateMark.ByCode ? "everyone, by a code" : "only my faction";
}
