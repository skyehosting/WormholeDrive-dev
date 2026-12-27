using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game;
using WormholeDrive.Game.Drive;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>"Known Signatures" in the drive's panel: what stands there, under which heading, and that a ship gets to what is picked.</summary>
internal static class ListTests
{
    public static IEnumerable<TestCase> All =>
    [
        new([110], "An open wormhole and a closed one stand under their own headings", OpenAndClosed),
        new([104], "Back to the way in after dropping out on the way", BackToTheWayIn),
        new([210], "Stations of one's own stand in the list only while their gate is open", OwnStations),
        new([106], "A point set here is flown back to, and the game's GPS list stays as it is", SetPoint),
        new([108], "Stars, a new name and the hotbar's next favourite", Favourites),
        new([108, 211], "A GPS entry of one's own is flown to", GpsEntry),
        new([105], "A station nobody aboard knew is found, and flown back to twice", FindAStation),
        new([129], "One jump towards a place that is too far", OneJumpTowards),
    ];

    private static double Km(Vector3D a, Vector3D b) => (a - b).Length() / 1000;

    private static IEnumerable<Step> OpenAndClosed(Bench on)
    {
        Crewed crew = null!;
        foreach (Step step in Crewed.Build(on, "WormholeDriveIndustrial", made => crew = made))
            yield return step;
        PlaceSheet list = crew.Places;
        string own = Yard.Called;
        on.Stage("look at the list with no wormhole of this ship open");
        on.Check(list.Under(PlaceOrder.Signatures) != null, "the heading \"Open wormholes\" is there", list.Text());
        on.Check(list.Count(PlaceOrder.Signatures, own) == 0, "none of this ship's stands under it", list.Text(PlaceOrder.Signatures));
        yield return on.Hope("with none open it says so under the heading", () => list.Text(PlaceOrder.Signatures).Contains(PlaceTexts.NoWormholes), 100, () => list.Text(PlaceOrder.Signatures));
        foreach (Step step in crew.Ship.Open(400))
            yield return step;
        yield return on.Hope("both ends of this ship's stand under \"Open wormholes\" and are said to be open", () => list.Count(PlaceOrder.Signatures, own) == 2 && list.Text(PlaceOrder.Signatures).Contains("open now"), 5, () => list.Text(PlaceOrder.Signatures));
        on.Check(!list.Text(PlaceOrder.Signatures).Contains(PlaceTexts.NoWormholes), "nothing there says that none is open any more");
        on.Check(list.Count(PlaceOrder.Closed, own) == 0, "it isn't under \"Closed wormholes\" as well", list.Text(PlaceOrder.Closed));
        on.Stage("press Close wormhole and keep watching the list");
        Mouth[] ends = [.. crew.Ship.Hole!.Mouths];
        crew.Ship.Panel.Drive.Order = DriveOrder.Close;
        yield return on.Until("both openings close, and nothing is left of them", () => !ends.Any(new Backstage(on.World).Stands), 60);
        double closed = on.Now;
        yield return on.Hope("a moment later both stand under \"Closed wormholes\"", () => list.Count(PlaceOrder.Closed, own) == 2, 4, () => $"{on.Now - closed:0.0} s after, {list.Text(PlaceOrder.Closed)}");
        on.Check(list.Count(PlaceOrder.Signatures, own) == 0 && list.Under(PlaceOrder.Signatures) != null, "it is gone from \"Open wormholes\", and the heading is still there", list.Text(PlaceOrder.Signatures));
        on.Check(list.Text(PlaceOrder.Closed).Contains("fades in"), "it says how long its trace will last", list.Text(PlaceOrder.Closed));
    }

    private static IEnumerable<Step> BackToTheWayIn(Bench on)
    {
        Crewed crew = null!;
        foreach (Step step in Crewed.Build(on, "WormholeDriveIndustrial", made => crew = made))
            yield return step;
        (Craft ship, PlaceSheet list) = (crew.Ship, crew.Places);
        foreach (Step step in ship.Open(1000))
            yield return step;
        Vector3D start = ship.Hole!.Mouths[0].Door.Centre;
        foreach (Step step in ship.FlyIn())
            yield return step;
        yield return on.Wait(15);
        on.Stage("press Shut down tunnel on the way");
        list.Press(ServerWords.Shutdown);
        yield return on.Until("the ship drops out", () => ship.Trip == null, 20);
        double fell = Km(ship.Where, start);
        on.Check(fell > 50, "somewhere on the way", $"{fell:N0} km from where it went in");
        yield return on.Wait(0.5);
        on.Check(ship.Aside < 1, "it flies on where its nose points", $"{ship.Aside:0.0} degrees past it, at {ship.Speed:0} m/s");
        yield return on.Hope("both ends of its tunnel stand under \"Closed wormholes\"", () => Ends(list, "way in") == 1 && Ends(list, "way out") == 1, 40, () => list.Text());
        on.Check(list.Under(PlaceOrder.Closed)?.Where(l => l.Row?.Name.Contains(Yard.Called) == true).All(l => l.Row!.Sub.Contains("trace fades")) == true, "each says how long its trace will last", list.Text(PlaceOrder.Closed));
        PlaceRow back = list.Rows.FirstOrDefault(r => r.Name.Contains(Yard.Called) && r.Name.Contains("way in") && r.Shut == true) ?? throw new StopTest($"no way in to pick: {list.Text()}");
        on.Check(back.Km is { } far && Math.Abs(far - fell) < 0.1 * fell + 5, "the list says how far back it is", $"{back.Km:N0} km, it is {fell:N0}");
        foreach (Step step in Fly(on, crew, back))
            yield return step;
        double left = Km(ship.Where, start);
        on.Check(left < 3, "it comes out where it flew in", $"{left:0.0} km from there");
    }

    /// <summary>How many ends of this ship's tunnels of one kind are listed as closed.</summary>
    private static int Ends(PlaceSheet list, string end) => list.Under(PlaceOrder.Closed)?.Count(l => l.Row is { } row && row.Name.Contains(Yard.Called) && row.Name.Contains(end)) ?? 0;

    private static IEnumerable<Step> OwnStations(Bench on)
    {
        Crewed crew = null!;
        foreach (Step step in Crewed.Build(on, "WormholeDrivePerformance", made => crew = made))
            yield return step;
        PlaceSheet list = crew.Places;
        List<string> Npc() => [.. list.Rows.Where(r => r.Id.StartsWith(PlaceBook.Station)).Select(r => r.Id).Order()];
        List<string> npc = Npc();
        on.Note($"{npc.Count} NPC stations are known here");
        Station home = null!;
        bool Shows(string station) => list.Text().Contains(station);
        int Times(string station) => list.Lines.Count(l => l.Row?.Name.Contains(station) == true);
        const string first = "station in One", second = "station in Two"; // (a list shows no more than 40 letters of a name)
        foreach (Step step in GateTests.Linked(on, (on.Place + new Vector3D(0, 0, -1500), "One", on.Place + new Vector3D(60_000, 0, 0), "Two"), _ => { }, ready: made =>
            {
                home = made.Home;
                on.Check(!Shows(first) && !Shows(second), "while the gate is shut, neither of the two stations is in the list", list.Text());
            }))
            yield return step;
        on.Stage("look at the ship drive's list while the gate is open");
        yield return on.Hope("each of the two stands there once, under \"Open wormholes\"", () => Times(first) == 1 && Times(second) == 1 && list.Count(PlaceOrder.Signatures, first) == 1 && list.Count(PlaceOrder.Signatures, second) == 1, 15, () => list.Text());
        yield return on.Wait(4);
        on.Check(Times(first) == 1 && Times(second) == 1, "still once each a few seconds later", list.Text());
        on.Check(npc.SequenceEqual(Npc()), "the NPC stations are there as before", $"{Npc().Count} of {npc.Count}");
        on.Stage("shut the gate and look once more");
        home.Panel.Drive.Order = DriveOrder.Close;
        yield return on.Until("the gate shuts", () => home.Gate == null, 30);
        yield return on.Hope("both are gone from the list, from \"Closed wormholes\" too", () => !Shows(first) && !Shows(second), 15, () => list.Text());
        on.Check(npc.SequenceEqual(Npc()), "the NPC stations are still there", $"{Npc().Count} of {npc.Count}");
    }

    private static IEnumerable<Step> FindAStation(Bench on)
    {
        Crewed crew = null!;
        foreach (Step step in Crewed.Build(on, "WormholeDriveIndustrial", made => crew = made))
            yield return step;
        (Craft ship, PlaceSheet list) = (crew.Ship, crew.Places);
        Places places = new Backstage(on.World).Places;
        double near = new Backstage(on.World).Settings.DiscoverKm;
        if (places.Stations.All.Count == 0 || near <= 0)
        {
            on.Note(near <= 0 ? "This world's settings let nobody find stations (DiscoverKm is 0)." : "There are no NPC stations in this world.");
            yield break;
        }
        using var kept = new PlacesKept(list, places);
        // (Of those they know one is forgotten for the test, if there is no other. All of it is put back at the end.)
        bool InSpace(StationPlace s) => Arrival.Over(new Goal(s.Middle, GoalKind.Station), new Backstage(on.World).Settings, new Backstage(on.World).Planets) <= 0;
        StationPlace station = places.Stations.All.Values.Where(InSpace).DefaultIfEmpty(places.Stations.All.Values.First()).OrderBy(s => list.Book.Known(list.Who.Key).Contains(s.Id)).ThenBy(s => ((Vector3D)s.Middle - on.Place).Length()).First();
        list.Book.Forget(list.Who.Key, station.Id, near: false);
        on.Check(list.Rows.All(r => r.Id != station.Id), $"{station.Name} isn't in the list yet", $"{places.Stations.All.Count} stations, {list.Book.Known(list.Who.Key).Count} known");
        on.Stage($"fly past {station.Name}");
        Vector3D home = ship.Where, up = new(0, 1, 0);
        ship.Shift((Vector3D)station.Middle + up * (near * 1000 + 6000) - ship.Where);
        yield return on.Wait(7);
        on.Check(!list.Book.Knows(list.Who.Key, station.Id), "from further away it isn't found", $"{Km(ship.Where, station.Middle):0.0} km from it");
        ship.Shift((Vector3D)station.Middle + up * (near * 1000 - 1500) - ship.Where);
        yield return on.Until($"{station.Name} is found and stands in the list", () => list.Rows.Any(r => r.Id == station.Id && r.Name.Length > 0), 12, () => $"{Km(ship.Where, station.Middle):0.0} km from it");
        on.Note(PlaceTexts.Discovered(station.Name, list.Book.Known(list.Who.Key).Count(places.Stations.All.ContainsKey), places.Stations.All.Count));
        var came = new List<Vector3D>();
        for (int time = 0; time < 2; time++)
        {
            on.Stage(time == 0 ? "go far away and jump to it" : "and once more");
            ship.Shift(home - ship.Where);
            yield return on.Wait(1);
            PlaceRow row = list.Rows.FirstOrDefault(r => r.Id == station.Id) ?? throw new StopTest($"it is gone from the list: {list.Text()}");
            if (row.Why != null)
            {
                // (Too far from the tests' own place: from half a reach beside it, then.)
                ship.Shift((Vector3D)station.Middle + up * 400_000 - ship.Where);
                yield return on.Wait(1);
                row = list.Rows.First(r => r.Id == station.Id);
            }
            foreach (Step step in Fly(on, crew, row))
                yield return step;
            came.Add(ship.Where);
            double away = Km(ship.Where, station.Middle) * 1000, zone = station.Zone;
            on.Check(away > zone && away < Math.Max(zone, new Backstage(on.World).Settings.StationArrivalMetres) + 2500, "it comes out beside the station, outside its safe zone", $"{away:N0} m from its middle, its zone reaches {zone:N0} m");
            yield return on.Wait(3);
            on.Check(!ship.Grid.Gone() && ship.Drive.Stands, "the ship is whole and clear of the station");
        }
        on.Note($"the two exits are {(came[0] - came[1]).Length():N0} m apart");
    }

    private static IEnumerable<Step> SetPoint(Bench on)
    {
        Crewed crew = null!;
        foreach (Step step in Crewed.Build(on, "WormholeDriveIndustrial", made => crew = made))
            yield return step;
        (Craft ship, PlaceSheet list) = (crew.Ship, crew.Places);
        using var kept = new PlacesKept(list, new Backstage(on.World).Places);
        using var entries = new OwnEntries(on);
        string gps = entries.Text;
        Vector3D start = ship.Where;
        on.Stage("press Set a point here and name it");
        list.Press("point", name: "Home of the self-test");
        yield return on.Until("the point is in the list by that name", () => list.Rows.Any(r => r.Point && r.Name == "Home of the self-test"), 5, () => list.Text());
        foreach (Step step in ship.Open(300).Concat(ship.FlyThrough()))
            yield return step;
        on.Check(Km(ship.Where, start) > 250, "it is far away", $"{Km(ship.Where, start):N0} km");
        PlaceRow point = list.Rows.FirstOrDefault(r => r.Name == "Home of the self-test") ?? throw new StopTest($"the point is gone: {list.Text()}");
        foreach (Step step in Fly(on, crew, point))
            yield return step;
        on.Check(Km(ship.Where, start) < 3, "it comes out near the point", $"{Km(ship.Where, start):0.0} km from it");
        on.Check(entries.Text == gps, "the GPS list of the game is exactly as it was", $"{entries.Count} entries");
    }

    private static IEnumerable<Step> Favourites(Bench on)
    {
        Crewed crew = null!;
        foreach (Step step in Crewed.Build(on, "WormholeDriveIndustrial", made => crew = made))
            yield return step;
        PlaceSheet list = crew.Places;
        using var kept = new PlacesKept(list, new Backstage(on.World).Places);
        foreach (string old in list.Book.Stars(list.Who.Key).ToList())
            list.Press("star", old); // (only the two of this test: they are all put back)
        on.Stage("three points at places of their own");
        Vector3D home = crew.Ship.Where;
        var points = new List<string>();
        for (int i = 0; i < 3; i++)
        {
            // (A point is set where the player is: they and their ship go there for it, 50 km on each time.)
            crew.Ship.Shift(new Vector3D(50_000, 0, 0));
            yield return on.Wait(2.5);
            string name = $"Self-test point {i + 1}";
            list.Press("point", name: name);
            yield return on.Until($"\"{name}\" is in the list", () => list.Rows.Any(r => r.Name == name), 5, () => list.Text());
            points.Add(list.Rows.First(r => r.Name == name).Id);
        }
        crew.Ship.Shift(home - crew.Ship.Where);
        yield return on.Wait(2.5);
        on.Stage("star two of them, rename the third");
        list.Press("star", points[0]);
        list.Press("star", points[1]);
        list.Press("name", points[2], "Renamed by the self-test");
        yield return on.Hope("the two with a star stand together under \"Favourites\"", () => list.Under(PlaceOrder.Favourites) is { Count: 2 } two && two.All(l => points.Take(2).Contains(l.Row!.Id)), 5, () => list.Text(PlaceOrder.Favourites));
        on.Check(list.Count(PlaceOrder.InReach, "Renamed by the self-test") == 1, "the third has its new name", list.Text(PlaceOrder.InReach));
        yield return on.Wait(3);
        on.Check(new PlaceSheet(on, crew.Ship.Panel.Drive).Rows.Any(r => r.Id == points[2] && r.Name == "Renamed by the self-test"), "opened again, the list still has that name");
        on.Stage("press Next favourite on the cockpit's hotbar, three times");
        var went = new List<string?>();
        for (int i = 0; i < 3; i++)
        {
            crew.Ship.Press("favourite", "next");
            yield return on.Wait(1.5);
            went.Add(list.Goal);
        }
        on.Check(went.All(g => g != null && points.Take(2).Contains(g)) && went[0] != went[1] && went[1] != went[2], "each press sets the drive to the other favourite", string.Join(", ", went.Select(g => list.Rows.FirstOrDefault(r => r.Id == g)?.Name ?? "nothing")));
        crew.Ship.Press("favourite", "back");
        yield return on.Wait(1.5);
        on.Check(list.Goal != went[2], "Previous favourite goes back", list.Rows.FirstOrDefault(r => r.Id == list.Goal)?.Name ?? "nothing");
    }

    private static IEnumerable<Step> GpsEntry(Bench on)
    {
        Crewed crew = null!;
        foreach (Step step in Crewed.Build(on, "WormholeDriveIndustrial", made => crew = made))
            yield return step;
        (Craft ship, PlaceSheet list) = (crew.Ship, crew.Places);
        using var entries = new OwnEntries(on);
        string before = entries.Text;
        Vector3D there = ship.Where + new Vector3D(180_000, 20_000, -90_000);
        on.Stage("save a place as GPS in the game, 200 km away");
        entries.Add("Self-test mine", there);
        string gps = entries.Text;
        yield return on.Until("it stands under \"Your GPS entries\"", () => list.Count(PlaceOrder.Gps, "Self-test mine") == 1, 15, () => list.Text());
        PlaceRow entry = list.Rows.First(r => r.Name == "Self-test mine");
        double far = Km(ship.Where, there);
        on.Check(entry.Km is { } said && Math.Abs(said - far) < 0.05 * far + 2, "with how far it is", $"{entry.Km:N0} km, it is {far:N0}");
        foreach (Step step in Fly(on, crew, entry))
            yield return step;
        on.Check(Km(ship.Where, there) < 3, "it comes out about 1 km from it", $"{Km(ship.Where, there):0.0} km from it");
        on.Check(entries.Text == gps, "the GPS list of the game is as it was", $"{entries.Count} entries");
        entries.Dispose();
        on.Check(entries.Text == before, "the test's own entry is taken away again", $"{entries.Count} entries");
    }

    private static IEnumerable<Step> OneJumpTowards(Bench on)
    {
        Crewed crew = null!;
        foreach (Step step in Crewed.Build(on, "WormholeDrivePerformance", made => crew = made))
            yield return step;
        (Craft ship, PlaceSheet list) = (crew.Ship, crew.Places);
        using var entries = new OwnEntries(on);
        Vector3D there = ship.Where + new Vector3D(700_000, 0, -350_000);
        entries.Add("Self-test far away", there);
        yield return on.Until("the place is in the list as too far", () => Row()?.Why?.Contains("too far") == true, 15, () => list.Text());
        PlaceRow? Row() => list.Rows.FirstOrDefault(r => r.Name == "Self-test far away");
        double far = Km(ship.Where, there);
        int jumps = Jumps(Row()!);
        on.Check(jumps == 2 && Row()!.Towards, "it says so many jumps, and offers one towards it", Row()!.Why);
        on.Stage("press One jump towards it");
        list.Press("towards", Row()!.Id);
        yield return on.Until("the panel names the goal and this jump", () => ship.Panel.Says("Self-test far away") && ship.Panel.Says("towards it"), 10, () => ship.Panel.Text);
        foreach (Step step in ship.OpenThere().Concat(ship.FlyThrough()))
            yield return step;
        double left = Km(ship.Where, there);
        on.Check(left < far - 100, "it is clearly nearer than before", $"{far:N0} to {left:N0} km");
        Vector3D way = Vector3D.Normalize(there - on.Place);
        double aside = Vector3D.Cross(ship.Where - on.Place, way).Length() / 1000;
        on.Check(aside < 0.1 * far, "on the way there", $"{aside:0.0} km beside it");
        yield return on.Hope("it needs one jump less now", () => Row() is { } row && Jumps(row) == jumps - 1, 10, () => $"{Row()?.Name}: {Row()?.Sub} {Row()?.Why}");
    }

    /// <summary>How many jumps the list says it takes: one if it is in reach.</summary>
    private static int Jumps(PlaceRow row) => row.Why == null ? 1 : System.Text.RegularExpressions.Regex.Match(row.Why, @"(\d+) jump") is { Success: true } said ? int.Parse(said.Groups[1].Value) : 0;

    /// <summary>Picks a place in the list, opens the wormhole and flies through it.</summary>
    private static IEnumerable<Step> Fly(Bench on, Crewed crew, PlaceRow place)
    {
        on.Stage($"pick \"{place.Name}\" and fly there");
        on.Check(place.Why == null, "it can be picked", $"{place.Name}: {place.Sub} {place.Why}");
        crew.Places.Press("goal", place.Id);
        yield return on.Until("the drive is set to it", () => crew.Places.Goal == place.Id, 5, () => crew.Places.Goal ?? "nothing");
        foreach (Step step in crew.Ship.OpenThere().Concat(crew.Ship.FlyThrough()))
            yield return step;
    }
}
