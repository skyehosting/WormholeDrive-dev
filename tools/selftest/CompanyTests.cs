using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game;
using WormholeDrive.Game.Drive;
using WormholeDrive.Game.Server;
using WormholeDrive.Rules;

namespace WormholeDrive.SelfTest;

/// <summary>What another player nearby sees, hears and is offered: played by a made-up one, to whom the server tells all it would tell a friend.</summary>
internal static class CompanyTests
{
    public static IEnumerable<TestCase> All =>
    [
        new([134], "Another player sees this ship's wormhole on their HUD, and gets places shared and offered", Notices),
        new([135], "A call for help reaches another player, who jumps there", Helps),
        new([136], "The overheat alarm reaches only those near the drive", Alarms),
        new([182], "A station link that is cleared stays cleared, whoever else has the panel open", Cleared),
        new([183], "A ship with two drives, copied: each drive shows its own lights, for a newcomer too", TwoDrives),
    ];

    /// <summary>A second ship with an antenna, the made-up player's own, and them in its seat.</summary>
    private static IEnumerable<Step> Neighbour(Bench on, Stranger who, Vector3D at, Action<Craft> done)
    {
        on.Yard.Owner = who.Identity;
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", at, made => ship = made))
            yield return step;
        Placed antenna = on.Yard.Attach(ship.Battery, "Antenna150"), seat = on.Yard.Beside(ship.Drive, "Cockpit150", new Vector3I(1, 0, 0));
        yield return on.Stands(antenna, seat);
        on.Yard.Owner = on.Engineer.Identity;
        who.Sit(seat);
        yield return on.Until("the other player sits in their own ship", () => who.Sits, 10);
        yield return on.Until("its drive knows of a working antenna", () => Discoveries.HasAntenna(ship.Panel.Drive), 10);
        yield return on.Wait(1.5);
        done(ship);
    }

    private static IEnumerable<Step> Notices(Bench on)
    {
        Crewed crew = null!;
        foreach (Step step in Crewed.Build(on, "WormholeDriveIndustrial", made => crew = made))
            yield return step;
        using var other = new Stranger(on, on.Place + new Vector3D(3000, 20, 0), on.Place);
        Craft theirs = null!;
        foreach (Step step in Neighbour(on, other, on.Place + new Vector3D(3000, 0, 0), made => theirs = made))
            yield return step;
        var list = new PlaceSheet(on, theirs.Panel.Drive);
        SignatureNews[] Marks() => [.. other.Told.Select(n => n.Signature).OfType<SignatureNews>()];

        other.Forget();
        foreach (Step step in crew.Ship.Open(200))
            yield return step;
        Mouth way = crew.Ship.Hole!.Mouths[0], exit = crew.Ship.Hole.Mouths[1];
        Vector3D goes = exit.Door.Centre, comes = way.Door.Centre;
        yield return on.Until("a mark for it comes up on the other player's HUD", () => Marks().Any(m => m.Left > 0 && Near(m.At, comes)), 20, () => $"{Marks().Length} marks");
        on.Check(Marks().All(m => !m.Own), "it isn't marked as one of their own");
        on.Check(!Marks().Any(m => Near(m.At, goes)), "and nothing gives the exit away yet");
        IEnumerable<PlaceRow> Rows() => list.For(other.Who.Key);
        on.Check(Rows().Any(r => r.Heard != null && r.Shut != true), "it stands in their list as an open wormhole", Said(Rows()));
        foreach (Step step in crew.Ship.FlyThrough())
            yield return step;
        double outAt = on.Now;
        yield return on.Wait(20);
        on.Check(!Marks().Any(m => Near(m.At, goes)), "twenty seconds after the ship is out, the exit isn't shown yet");
        yield return on.Hope("about a minute and a half after, they see where it came out", () => Marks().Any(m => Near(m.At, goes)), 120, () => $"{on.Now - outAt:0} s after");
        on.Note($"{on.Now - outAt:0} s after the ship was out");
        yield return on.Hope("once it is closed, it stands there as closed", () => Rows().Any(r => r.Heard != null && r.Shut == true), 60, () => Said(Rows()));

        on.Stage("share one place with the faction, and offer another to this player");
        PlaceSheet own = crew.Places;
        foreach (string name in new[] { "Self-test shared", "Self-test given" })
        {
            own.Press("point", name: name);
            yield return on.Until($"\"{name}\" is in the list", () => own.Rows.Any(r => r.Name == name), 5, () => own.Text());
        }
        string shared = own.Rows.First(r => r.Name == "Self-test shared").Id, given = own.Rows.First(r => r.Name == "Self-test given").Id;
        own.Press("share", shared);
        yield return on.Wait(1);
        on.Check(!Rows().Any(r => r.Name == "Self-test shared"), "somebody who isn't in the faction doesn't get what is shared with it", Said(Rows()));
        other.Friend = true;
        yield return on.Hope("somebody who is does", () => Rows().Any(r => r.Name == "Self-test shared"), 10, () => Said(Rows()));
        other.Friend = false;
        yield return on.Hope("and has it no longer once they leave", () => !Rows().Any(r => r.Name == "Self-test shared"), 10, () => Said(Rows()));
        other.Forget();
        own.Press("give", given, other.Who.Name);
        yield return on.Hope("the offer reaches the other player", () => other.Read.Contains("offers you a place"), 5, () => other.Read);
        PlaceRow? offered = Rows().FirstOrDefault(r => r.Name == "Self-test given");
        on.Must(offered != null, "it stands among what is offered to them", Said(Rows()));
        other.Press(theirs.Panel.Drive, "take", offered!.Id);
        yield return on.Hope("they take it, and it is in their own list", () => list.Book.Knows(other.Who.Key, Rows().FirstOrDefault(r => r.Name == "Self-test given")?.Id ?? "") || Rows().Any(r => r.Name == "Self-test given" && r.Point), 5, () => Said(Rows()));
    }

    private static IEnumerable<Step> Helps(Bench on)
    {
        Crewed crew = null!;
        foreach (Step step in Crewed.Build(on, "WormholeDriveIndustrial", made => crew = made))
            yield return step;
        using var other = new Stranger(on, on.Place + new Vector3D(3000, 20, 0), on.Place);
        Craft theirs = null!;
        foreach (Step step in Neighbour(on, other, on.Place + new Vector3D(3000, 0, 0), made => theirs = made))
            yield return step;
        var list = new PlaceSheet(on, theirs.Panel.Drive);
        foreach (Step step in crew.Ship.Open(1000))
            yield return step;
        foreach (Step step in crew.Ship.FlyIn())
            yield return step;
        yield return on.Wait(15);
        on.Stage("shut the tunnel down on the way, and call for help");
        crew.Places.Press(ServerWords.Shutdown);
        yield return on.Until("the ship drops out", () => crew.Ship.Trip == null, 20);
        yield return on.Wait(3);
        crew.Ship.Push(0);
        other.Forget();
        crew.Places.Press(ServerWords.Help);
        PlaceRow? Row() => list.For(other.Who.Key).FirstOrDefault(r => r.Name.Contains("Help", StringComparison.OrdinalIgnoreCase));
        yield return on.Until("the other player has it on their HUD", () => other.Told.Any(n => n.Signature is { Left: > 0 } mark && mark.Name.Contains("Help", StringComparison.OrdinalIgnoreCase)), 10,
            () => string.Join(", ", other.Told.Select(n => n.Signature?.Name)));
        string id = other.Told.Last(n => n.Signature?.Name.Contains("Help", StringComparison.OrdinalIgnoreCase) == true).Signature!.Id;
        yield return on.Until("and in their list", () => Row() != null, 10, () => Said(list.For(other.Who.Key)));

        on.Stage("they pick it and jump");
        Goods.Charge(theirs.Panel);
        other.Press(theirs.Panel.Drive, "goal", Row()!.Id);
        yield return on.Until("their drive is set to it", () => list.Goal == Row()?.Id, 5, () => list.Goal ?? "nothing");
        on.Engineer.GetUp();
        yield return on.Until("the player gets up", () => !on.Engineer.Sits, 10);
        foreach (Step step in theirs.OpenThere())
            yield return step;
        foreach (Step step in theirs.FlyThrough())
            yield return step;
        double away = (theirs.Where - crew.Ship.Where).Length();
        on.Check(away < 5000, "they come out near the ship that called", $"{away / 1000:0.0} km from it");

        on.Stage("stop calling for help");
        Vector3D panel = crew.Ship.Panel.Drive.Entity.Data.GetWorldTransform().Position;
        on.Engineer.Go(panel + new Vector3D(0, 10, 0), panel);
        yield return on.Wait(1.5);
        other.Forget();
        crew.Places.Press(ServerWords.Help, "back");
        yield return on.Hope("the mark goes from the other player's HUD", () => other.Told.Any(n => n.Signature is { Left: <= 0 } gone && gone.Id == id), 10);
        yield return on.Hope("and the call from their list", () => Row() == null, 10, () => Said(list.For(other.Who.Key)));
    }

    private static IEnumerable<Step> Alarms(Bench on)
    {
        GateTests.Pair pair = null!;
        foreach (Step step in GateTests.Linked(on, TestPlace.Near(on.Place), made => pair = made, ice: 0))
            yield return step;
        if (!Backstage.Cooled(pair.Home.Panel))
        {
            on.Note("This world's settings have station drives need no coolant (StationCooling is false), so none ever sounds an alarm.");
            yield break;
        }
        Vector3D at = pair.Home.Panel.Drive.Entity.Data.GetWorldTransform().Position;
        using var near = new Stranger(on, at + new Vector3D(0, 40, 0), at);
        using var far = new Stranger(on, at + new Vector3D(0, 1300, 0), at);
        string drive = pair.Home.Panel.Drive.GateId;
        int Heard(Stranger who) => who.Told.Count(n => n.Alarm is { Left: not null } alarm && alarm.Drive == drive);
        yield return on.Until("the alarm sounds for whoever stands at the drive", () => Heard(near) > 0, 120, () => $"{pair.Home.Panel.Drive.Heat.Degrees:0} degrees");
        yield return on.Wait(5);
        on.Check(Heard(far) == 0, "whoever is 1,300 m away hears nothing of it", $"{Heard(near)} and {Heard(far)} times");
        on.Check(near.Told.Last(n => n.Alarm?.Drive == drive).Alarm!.Left > 0, "those near are told how long it lasts", $"{near.Told.Last(n => n.Alarm?.Drive == drive).Alarm!.Left:0} s");
        on.Stage("now both of them stand beside it");
        far.Go(at + new Vector3D(30, 40, 0), at);
        yield return on.Until("then both hear it", () => Heard(far) > 0, 10);
        near.Forget();
        yield return on.Until("the failsafe shuts the gate", () => pair.Home.Gate == null, 180);
        yield return on.Hope("and the alarm ends for them", () => near.Told.Any(n => n.Alarm is { Left: null } end && end.Drive == drive), 30);
    }

    private static IEnumerable<Step> Cleared(Bench on)
    {
        GateTests.Pair pair = null!;
        foreach (Step step in GateTests.Linked(on, TestPlace.Near(on.Place), made => pair = made))
            yield return step;
        WormholeDriveComponent drive = pair.Home.Panel.Drive;
        pair.Home.Panel.Drive.Order = DriveOrder.Close;
        yield return on.Until("the gate shuts", () => pair.Home.Gate == null, 30);
        on.Stage("two players have the panel open, one of them clears the link");
        using WormholeDriveDetailModelServer first = FailsafeTests.Opened(drive), second = FailsafeTests.Opened(drive);
        on.Must(drive.Destination.Length > 0 && first.Destination == drive.Destination && second.Destination == drive.Destination, "both show the link", $"\"{first.Destination}\"");
        string link = drive.Destination;
        first.Destination = null;
        yield return on.Wait(1);
        on.Check(drive.Destination.Length == 0, "the link is cleared", $"\"{drive.Destination}\"");
        on.Stage("a third station is built and gets another name");
        int listed = first.Destinations.Count;
        Station third = null!;
        foreach (Step step in Station.Build(on, "WormholeDriveStationCage", "a third station", on.Place + new Vector3D(20_000, 0, 0), Quaternion.Identity, made => third = made))
            yield return step;
        yield return on.Until("it is in the list of both panels", () => first.Destinations.Count > listed && second.Destinations.Count > listed, 20, () => $"{first.Destinations.Count} and {second.Destinations.Count}");
        yield return on.Wait(30);
        on.Check(drive.Destination.Length == 0, "half a minute later it is still cleared", $"\"{drive.Destination}\"");
        on.Check(string.IsNullOrEmpty(first.Destination), "in the panel of whoever cleared it", $"\"{first.Destination}\"");
        on.Check(string.IsNullOrEmpty(second.Destination), "and in the other one", $"\"{second.Destination}\"");
        on.Stage("one of them picks it again, then moves the gate; the other moves it too");
        second.Destination = link;
        yield return on.Hope("the other one's panel shows the new pick", () => first.Destination == link, 3, () => $"\"{first.Destination}\"");
        first.GateUp = 20;
        yield return on.Wait(1);
        second.GateRight = 15;
        yield return on.Wait(1);
        on.Check(drive.GatePlace.Up == 20 && drive.GatePlace.Right == 15, "both moves count", $"{drive.GatePlace.Up:0} m up, {drive.GatePlace.Right:0} m to the right");
    }

    private static IEnumerable<Step> TwoDrives(Bench on)
    {
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => ship = made))
            yield return step;
        on.Stage("a second drive on the same ship, both charged");
        Placed more = on.Yard.Attach(ship.Battery, "WormholeDrivePerformance");
        yield return on.Stands(more);
        var second = new Panel(more);
        foreach (Panel one in new[] { ship.Panel, second })
            Goods.Charge(one);
        Goods.Fill(ship.Battery, 0.05); // (enough for the lights, too little for the copies to fill themselves up)
        using var near = new Stranger(on, on.Place + new Vector3D(0, 40, 0), on.Place);
        yield return on.Wait(1);
        double[] held = [ship.Panel.Drive.StoredKj, second.Drive.StoredKj];
        on.Stage("copy the ship beside itself");
        var copying = on.Yard.Copy(ship.Grid, on.Place + new Vector3D(150, 0, 0));
        yield return on.Until("the copy stands", () => copying.IsCompleted, 10);
        Entity copy = copying.GetAwaiter().GetResult().First(e => e.TryGet<CubeGridComponent>() != null);
        on.Yard.Adopt(copy);
        WormholeDriveComponent[] Copies() => [.. on.World.GetEntitiesOfType<WormholeDriveComponent>().Select(e => e.Get<WormholeDriveComponent>()).Where(d => d.Grid.Entity == copy)];
        yield return on.Until("it has two drives", () => Copies().Length == 2, 10, () => $"{Copies().Length}");
        WormholeDriveComponent[] made = Copies(), all = [ship.Panel.Drive, second.Drive, .. made];
        on.Check(ship.Panel.Drive.StoredKj > 0.98 * held[0] && second.Drive.StoredKj > 0.98 * held[1], "the original keeps its charge", $"{ship.Panel.Drive.StoredKj / 3600:N0} and {second.Drive.StoredKj / 3600:N0} kWh");
        on.Check(made.All(d => d.StoredKj < 0.05 * held.Min() && d.Heat.Degrees < 1), "both drives of the copy are empty and cold", string.Join(", ", made.Select(d => $"{d.StoredKj / 3600:N1} kWh, {d.Heat.Degrees:0} degrees")));
        on.Stage("weld the copy up"); // (in survival a copy stands as frames, and without power its lights are dark)
        foreach (var block in copy.Get<CubeGridComponent>().CubeBlockStorage.GetAllCubeBlocks().ToArray().OfType<CubeBlockComponent>())
            block.ChangeBuildProgress(1);
        foreach (Placed battery in copy.Get<CubeGridComponent>().CubeBlockStorage.GetAllCubeBlocks().ToArray().OfType<CubeBlockComponent>().Select(b => Placed.Of(b.Entity)).Where(b => b.Kind.Name == "Battery250").ToList())
        {
            foreach (Step step in Goods.Refill(on, battery))
                yield return step;
            Goods.Fill(battery, 0.03); // (enough for the lights; full, it would pay for a wormhole, and the drive be ready)
        }
        yield return on.Until("its drives have power", () => made.All(d => d.Working), 10);
        DriveLightNews? Light(Stranger who, WormholeDriveComponent of) => who.Told.LastOrDefault(n => n.Light?.Drive == of.GateId)?.Light;
        string Shown(Stranger who) => string.Join(", ", all.Select(d => Light(who, d) is { } l ? $"{l.Lamp} {l.Full} %" : "nothing"));
        yield return on.Until("whoever stands by is told the lights of all four", () => all.All(d => Light(near, d) != null), 10, () => Shown(near));
        yield return on.Wait(6);
        on.Check(all.Select(d => d.GateId).Distinct().Count() == 4, "all four have a name of their own on the server");
        Rightly(near, "each has its own");
        on.Stage("a player joins now");
        using var late = new Stranger(on, on.Place + new Vector3D(0, 60, 0), on.Place);
        yield return on.Until("they are told the lights of all four as well", () => all.All(d => Light(late, d) != null), 10, () => Shown(late));
        Rightly(late, "the same ones");

        void Rightly(Stranger who, string what)
        {
            on.Check(all.All(d => Light(who, d) is { } l && ((Vector3D)l.At - d.Entity.Data.GetWorldTransform().Position).Length() < 1), $"{what}: told for the place each drive is at");
            on.Note(string.Join(", ", all.Select(d => $"{d.Size}: {(d.Working ? "works" : "doesn't work")}, {d.StoredKj / 3600:N1} kWh, built {100 * d.Entity.Get<CubeBlockComponent>().EffectiveBuildProgress:0} %")));
            // (Of two drives on one ship only one counts, and the other's lights are out.)
            Lamp[] first = [.. all[..2].Select(d => Light(who, d)!.Lamp)], copied = [.. all[2..].Select(d => Light(who, d)!.Lamp)];
            on.Check(first.Count(l => l == Lamp.Ready) == 1 && first.Count(l => l == Lamp.Off) == 1, $"{what}: on the original the drive that counts is ready, the other one dark", Shown(who));
            on.Check(copied.Count(l => l == Lamp.Recharging) == 1 && copied.Count(l => l == Lamp.Off) == 1, $"{what}: on the copy the one that counts is charging, the other one dark", Shown(who));
        }
    }

    private static bool Near(Vector3D a, Vector3D b) => (a - b).Length() < 2000;

    private static string Said(IEnumerable<PlaceRow> rows) => string.Join(" / ", rows.Select(r => $"{r.Name}: {r.Sub}"));
}
