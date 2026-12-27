using System.Reflection;
using System.Runtime.CompilerServices;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Drive;
using WormholeDrive.Game.Server;
using WormholeDrive.Rules;

namespace WormholeDrive.SelfTest;

/// <summary>A gate between two stations without any coolant: with the failsafe of their drives, and without.</summary>
internal static class FailsafeTests
{
    /// <summary>How long after a gate has shut nothing of it is left to see: its edge has fallen in, and the ripple after it is over.</summary>
    private const double Vanished = MouthCycle.ShipClosingSeconds + MouthCycle.AfterglowSeconds + 2;

    public static IEnumerable<TestCase> All =>
    [
        new([205], "Without coolant the failsafe shuts a station gate down", ShutsDown),
        new([205], "With the failsafe switched off the drive goes critical", GoesCritical),
        new([205], "The failsafe has a switch in a station drive's panel, and only there", Switch),
    ];

    /// <summary>The panel as the game makes it for whoever opens it: what it shows is asked of it, and its switch is flipped in it.</summary>
    private static IEnumerable<Step> Switch(Bench on)
    {
        Station station = null!;
        foreach (Step step in Station.Build(on, "WormholeDriveStationVessel", "station", on.Place, Quaternion.Identity, made => station = made))
            yield return step;
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDrivePerformance", on.Place + new Vector3D(0, 500, 0), made => ship = made))
            yield return step;
        on.Stage("open both panels and flip the switch");
        using WormholeDriveDetailModelServer panel = Opened(station.Panel.Drive), ships = Opened(ship.Panel.Drive);
        yield return on.Wait(1);
        bool cooled = Backstage.Cooled(station.Panel) && Backstage.RulesFor(station.Panel.Drive).GateFailsafe;
        on.Check(panel.HasFailsafe == cooled, cooled ? "the station's panel has the switch" : "the station's panel has no switch: this world's settings need no cooling for stations, or allow no failsafe");
        on.Check(!ships.HasFailsafe, "the ship's panel has none");
        on.Check(panel.FailsafeShown && station.Panel.Drive.Failsafe, "it is on");
        panel.FailsafeShown = false;
        yield return on.Wait(1);
        on.Check(!station.Panel.Drive.Failsafe && !panel.FailsafeShown, "switched off in the panel, it is off in the drive, and stays so");
        panel.FailsafeShown = true;
        yield return on.Wait(1);
        on.Check(station.Panel.Drive.Failsafe && panel.FailsafeShown, "and on again");
    }

    internal static WormholeDriveDetailModelServer Opened(WormholeDriveComponent drive)
    {
        var made = (WormholeDriveDetailModelServer)RuntimeHelpers.GetUninitializedObject(typeof(WormholeDriveDetailModelServer));
        (typeof(WormholeDriveDetailModelServer).GetField("_drive", BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new StopTest("the panel's drive has another name now")).SetValue(made, drive);
        typeof(WormholeDriveDetailModelServer).GetConstructor(Type.EmptyTypes)!.Invoke(made, null);
        return made;
    }

    /// <summary>One countdown, and no word of a drive that cools the gate where none has anything to cool it with.</summary>
    private static void OneStory(Bench on, Panel panel, string countdown) =>
        on.Check(panel.Text.Split(countdown).Length == 2 && !panel.Says("cools the gate alone"), "it says so once, and nothing that contradicts it", panel.Text);

    private static bool Needless(Bench on, Station station)
    {
        if (Backstage.Cooled(station.Panel))
            return false;
        on.Note("This world's settings have station drives need no coolant (StationCooling is false), so nothing can run out.");
        return true;
    }

    private static IEnumerable<Step> ShutsDown(Bench on)
    {
        GateTests.Pair pair = null!;
        foreach (Step step in GateTests.Linked(on, TestPlace.Near(on.Place), made => pair = made, ice: 0, ready: made =>
                     on.Check(made.Home.Panel.Drive.Failsafe && made.Far.Panel.Drive.Failsafe, "the failsafe is on in a drive that was just built")))
            yield return step;
        if (Needless(on, pair.Home))
            yield break;
        double opened = on.Now;
        on.Stage("wait for the failsafe");
        yield return on.Hope("the panel says that it isn't cooled, and when the failsafe steps in", () => pair.Home.Panel.Says("NOT COOLED") && pair.Home.Panel.Says("Failsafe shuts it down in"), 20, () => pair.Home.Panel.Text);
        OneStory(on, pair.Home.Panel, "Failsafe shuts it down in");
        Mouth mouth = pair.Home.Mouth!;
        Vector3D from = GateTests.Front(mouth), at = mouth.Door.Centre;
        foreach (Step step in on.Look("Failsafe-1-not-cooled", from, at, 4))
            yield return step;
        yield return on.Until("the gate shuts by itself", () => pair.Home.Gate == null && pair.Far.Gate == null, 180, () => $"{pair.Home.Panel.Drive.Heat.Degrees:N0} degrees after {on.Now - opened:0} s");
        on.Note($"{on.Now - opened:0} s after it opened: {pair.Home.Panel.View.Status.ReplaceLineEndings(" / ")}");
        on.Check(!pair.Home.Panel.Drive.GateOpen && !pair.Far.Panel.Drive.GateOpen, "both panels know it is shut");
        double hot = pair.Home.Panel.Drive.Heat.Degrees;
        foreach (Step step in on.Look("Failsafe-2-shut", from, at, Vanished))
            yield return step;
        yield return on.Wait(10);
        on.Check(!pair.Home.Panel.Says("Linked to") && pair.Home.Panel.Says("shut itself down"), "the panel says why it is shut, and no longer that it is linked", pair.Home.Panel.Text);
        on.Check(pair.Home.Drive.Stands && pair.Far.Drive.Stands, "nothing explodes");
        on.Check(pair.Home.Panel.Drive.Heat.Degrees < hot, "the core cools off by itself", $"{hot:N0} to {pair.Home.Panel.Drive.Heat.Degrees:N0} degrees");
    }

    private static IEnumerable<Step> GoesCritical(Bench on)
    {
        GateTests.Pair pair = null!;
        foreach (Step step in GateTests.Linked(on, TestPlace.Near(on.Place), made => pair = made, ice: 0, ready: made => made.Home.Panel.Drive.Failsafe = made.Far.Panel.Drive.Failsafe = false))
            yield return step;
        if (Needless(on, pair.Home))
            yield break;
        double opened = on.Now;
        bool explodes = Backstage.RulesFor(pair.Home.Panel.Drive).CriticalExplodes;
        on.Stage("nobody near, and wait");
        Vector3D at = pair.Home.Mouth!.Door.Centre;
        on.Engineer.Go(at + new Vector3D(0, 2000, 0), at);
        on.Engineer.Safe(false); // (nothing of theirs can be hurt otherwise)
        yield return on.Hope("the panel says that it isn't cooled, and when it is critical", () => pair.Home.Panel.Says("NOT COOLED") && pair.Home.Panel.Says("Critical in"), 20, () => pair.Home.Panel.Text);
        OneStory(on, pair.Home.Panel, "Critical in");
        bool Over() => explodes ? !pair.Home.Drive.Stands : pair.Home.Panel.Drive.Heat.Tripped;
        yield return on.Hope(explodes ? "the core goes critical and blows up" : "the core goes critical and shuts down (this world's settings have nothing explode)", Over, 240,
            () => !pair.Home.Drive.Stands ? "the drive is gone" : $"{pair.Home.Panel.Drive.Heat.Degrees:N0} degrees");
        on.Check(on.Now - opened > 60, "not before a minute was over", $"{on.Now - opened:0} s");
        on.Engineer.Safe(true);
        foreach (Step step in on.Look("Critical-what-is-left", at + new Vector3D(250, 120, 250), at, Vanished))
            yield return step;
        yield return on.Hope("no gate is left", () => pair.Far.Drive.Stands ? pair.Far.Gate == null : true, 30);
    }
}
