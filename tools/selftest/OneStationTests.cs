using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Drive;

namespace WormholeDrive.SelfTest;

/// <summary>A gate leads to another station: never to a second drive on the same one, nor to one so near that its two ends would stand in each other.</summary>
internal static class OneStationTests
{
    public static IEnumerable<TestCase> All =>
    [
        new([207], "Two drives on one station can't be linked to each other", OnOneStation),
        new([207], "Two stations too near each other can't be linked", TooNear),
    ];

    private static IEnumerable<Step> OnOneStation(Bench on)
    {
        Station home = null!, far = null!;
        foreach (Step step in Station.Build(on, "WormholeDriveStationCage", "one station", on.Place, Quaternion.Identity, made => home = made))
            yield return step;
        on.Stage("a Vessel on the same station");
        Placed second = on.Yard.Attach(home.Drive, "WormholeDriveStationVessel");
        yield return on.Stands(second);
        yield return on.Until("the second drive runs as well", () => second.Get<WormholeDriveComponent>().Working, 15);
        yield return on.Wait(3);
        var beside = new Panel(second);
        on.Check(home.Panel.Offers.Length == 0 && beside.Offers.Length == 0, "neither panel lists the other drive", string.Join(" | ", home.Panel.Offers.Concat(beside.Offers).DefaultIfEmpty("both lists are empty")));
        if (home.Panel.View.Destinations.Length > 0)
            on.Note("Other stations of this world have gates too: the panel offers those, and has nothing to say.");
        else
            on.Check(home.Panel.Says("No generator on another station"), "the panel says what is missing", home.Panel.View.Status.ReplaceLineEndings(" / "));
        on.Stage("a gate between the two, as a save of 0.13.1 may hold one");
        (home.Panel.Drive.GateOpen, home.Panel.Drive.PartnerId, beside.Drive.GateOpen, beside.Drive.PartnerId) = (true, beside.Drive.GateId, true, home.Panel.Drive.GateId);
        yield return on.Until("it is let go of", () => !home.Panel.Drive.GateOpen && !beside.Drive.GateOpen, 10);
        yield return on.Wait(2);
        on.Check(home.Gate == null && home.Panel.Drive.PartnerId.Length == 0 && beside.Drive.PartnerId.Length == 0, "and doesn't open");
        foreach (Step step in Station.Build(on, "WormholeDriveStationVessel", "another station", on.Place + new Vector3D(300_000, 0, 0), Quaternion.Identity, made => far = made))
            yield return step;
        yield return on.Until("both list the other station", () => home.Panel.Offers.Length == 1 && beside.Offers.Length == 1, 15);
        on.Check(far.Panel.Offers.Length == 2, "from there both drives can be picked", string.Join(" | ", far.Panel.Offers));
    }

    private static IEnumerable<Step> TooNear(Bench on)
    {
        Station home = null!, far = null!;
        foreach (Step step in Station.Build(on, "WormholeDriveStationCage", "first station", on.Place, Quaternion.Identity, made => home = made))
            yield return step;
        foreach (Step step in Station.Build(on, "WormholeDriveStationVessel", "second station, 40 m beside it", on.Place + new Vector3D(40, 0, 0), Quaternion.Identity, made => far = made))
            yield return step;
        yield return on.Until("the panel lists the other station", () => home.Panel.Offers.Length > 0, 15);
        home.Panel.Drive.Destination = home.Panel.Offers[0];
        Goods.Charge(home.Panel);
        Goods.Charge(far.Panel);
        on.Stage("press Link");
        home.Panel.Drive.Order = DriveOrder.Open;
        yield return on.Until("the panel refuses and says why", () => home.Panel.Says("would stand in each other"), 10, () => home.Panel.View.Status.ReplaceLineEndings(" / "));
        yield return on.Wait(2);
        on.Check(home.Gate == null && far.Gate == null && !home.Panel.Drive.GateOpen, "no gate opens");
    }
}
