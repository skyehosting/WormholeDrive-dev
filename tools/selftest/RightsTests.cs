using System.Reflection;
using Keen.Game2.Simulation.StreamedUI.Terminal.ControlPanel;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using WormholeDrive.Game;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.SelfTest;

/// <summary>A stranger at the player's things, and the player's drive at a stranger's: who may use what.</summary>
internal static class RightsTests
{
    private static readonly StringId Everyone = StringId.Get("Everyone");

    public static IEnumerable<TestCase> All =>
    [
        new([165], "A stranger can use a drive only as long as it is shared", Shared),
        new([164], "What a docked stranger has stored is left alone", Stores),
    ];

    private static IEnumerable<Step> Shared(Bench on)
    {
        Crewed crew = null!;
        foreach (Step step in Crewed.Build(on, "WormholeDriveIndustrial", made => crew = made))
            yield return step;
        WormholeDriveComponent drive = crew.Ship.Panel.Drive;
        Vector3D at = drive.Entity.Data.GetWorldTransform().Position;
        Goods.Charge(crew.Ship.Panel);
        using var stranger = new Stranger(on, at + new Vector3D(0, 10, 0), at);
        yield return on.Wait(1.5); // (who is where is listed once a second)
        bool Has(string point) => crew.Places.For(stranger.Who.Key).Any(r => r.Name == point);

        on.Stage("a stranger presses a button of the drive");
        stranger.Press(drive, "point", name: "Not shared");
        yield return on.Wait(0.5);
        on.Check(!Has("Not shared"), "refused: the drive isn't theirs");

        on.Stage("share the drive with everyone");
        BlockPermissionsComponent rights = drive.Entity.Get<BlockPermissionsComponent>();
        StringId own = rights.AccessGroup;
        rights.AccessGroup = Everyone;
        stranger.Press(drive, "point", name: "Shared");
        yield return on.Hope("now it does what they press", () => Has("Shared"), 5);
        WormholeDriveDetailModelServer panel = Opened(on, drive, stranger);
        panel.JumpKm = 333;
        on.Check(Math.Abs(drive.JumpKm - 333) < 1, "the panel they have opened works", $"{drive.JumpKm:0} km");

        on.Stage("take the share back while their panel is still open");
        rights.AccessGroup = own;
        stranger.Forget();
        panel.JumpKm = 444;
        panel.Open();
        stranger.Press(drive, "point", name: "Taken back");
        yield return on.Wait(3);
        on.Check(crew.Ship.Hole == null, "their \"Open wormhole\" opens nothing any more");
        on.Check(Math.Abs(drive.JumpKm - 333) < 1, "their slider moves nothing", $"{drive.JumpKm:0} km");
        on.Check(!Has("Taken back"), "the buttons of their list do nothing");
        on.Check(stranger.Told.Count(n => n.Notice?.Text.Contains("shared with you any more") == true) == 1, "and they are told why, once", stranger.Read);
        on.Check(Math.Abs(panel.JumpKm - 333) < 1, "their panel shows what the drive is set to", $"{panel.JumpKm:0} km");

        on.Stage("the owner's own panel, and the stranger's once it is shared again");
        rights.AccessGroup = Everyone;
        panel.Open();
        yield return on.Until("shared again, their open panel opens the wormhole", () => crew.Ship.Hole != null, 10, () => crew.Ship.Panel.Text);
        rights.AccessGroup = own;
        panel.Close();
        yield return on.Wait(2);
        on.Check(crew.Ship.Hole != null, "not shared any more, they can't close it");
        WormholeDriveDetailModelServer mine = Opened(on, drive, null);
        mine.Close();
        yield return on.Until("its owner can", () => crew.Ship.Hole == null, 30);
        on.Check(Hooks.PanelOwner.On, "the game tells whose panel is whose", Hooks.PanelOwner.OffReason);
        Close(on, panel);
        Close(on, mine);
    }

    /// <summary>The panel as the game makes it for whoever opens it.</summary>
    /// <param name="by">Null: whoever stands by.</param>
    private static WormholeDriveDetailModelServer Opened(Bench on, WormholeDriveComponent drive, Stranger? by)
    {
        var made = on.World.Get<StreamedControlPanelSessionComponent>().TryCreateDetailModel(drive.Entity, typeof(WormholeDriveDetailModel)) as WormholeDriveDetailModelServer
            ?? throw new StopTest("the game makes no panel for this drive");
        if ((by?.Who ?? new PlaceSheet(on, drive).Who) is { Client: var client } && client != default)
            Hooks.AfterPanelOpened(made, client);
        return made;
    }

    private static readonly MethodInfo? Shut = typeof(StreamedControlPanelSessionComponent).GetMethod("DetachDetailModel", BindingFlags.Instance | BindingFlags.NonPublic);

    private static void Close(Bench on, WormholeDriveDetailModelServer panel) => Shut?.Invoke(on.World.Get<StreamedControlPanelSessionComponent>(), [panel]);

    private static IEnumerable<Step> Stores(Bench on)
    {
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => ship = made))
            yield return step;
        using var stranger = new Stranger(on, on.Place + new Vector3D(0, 90, 0), on.Place);
        Tank(on, ship.Box, out Placed ourTank);
        yield return on.Stands(ourTank);
        on.Stage("a stranger's ship with a battery, hydrogen and ice docks");
        Placed ours = on.Yard.Join(ship.Box, "ConveyorLeft", "Connector150", "LargeConveyor_Back");
        yield return on.Stands(ours);
        on.Yard.Owner = stranger.Identity;
        Placed theirs = on.Yard.Found("a stranger's ship", "Connector150", on.Place + new Vector3D(0, 80, 0), still: false);
        yield return on.Stands(theirs);
        Placed box = on.Yard.Join(theirs, "LargeConveyor_Back", "CargoContainer250");
        yield return on.Stands(box);
        Placed battery = on.Yard.Attach(box, "Battery250");
        yield return on.Stands(battery);
        Tank(on, box, out Placed tank);
        yield return on.Stands(tank);
        on.Yard.Owner = on.Engineer.Identity;
        foreach (Step step in Joints.Dock(on, ours, theirs))
            yield return step;
        Goods.PutIce(box, 5000);
        Goods.PutIce(ship.Box, -Goods.IceIn(ship.Box) + 3000);
        foreach (Placed one in new[] { ship.Battery, battery, ourTank, tank })
            Goods.Fill(one, 0.5);
        yield return on.Wait(3);
        (double Kj, double Litres, double Ice) before = (Goods.Held(battery), Goods.Held(tank), Goods.IceIn(box)), own = (Goods.Held(ship.Battery), Goods.Held(ourTank), Goods.IceIn(ship.Box));
        on.Note($"theirs: {Say(before)}; the player's: {Say(own)}");
        on.Check(ship.Panel.Shows(own.Ice) || !ship.Panel.Shows(before.Ice + own.Ice), "the panel counts only the player's own ice", ship.Panel.Text);
        on.Stage("open a wormhole with an empty drive: what it lacks comes out of the batteries at once");
        (ship.Panel.Drive.JumpKm, ship.Panel.Drive.StoredKj) = (200, 0);
        (double Theirs, double Ours) held = default;
        ship.Panel.Drive.Order = DriveOrder.Open;
        yield return on.Until("the wormhole opens", () =>
        {
            if (ship.Hole == null)
                held = (Goods.Held(battery), Goods.Held(ship.Battery));
            return ship.Hole != null;
        }, 10, () => ship.Panel.Text);
        (double theirsGave, double oursGave) = ((held.Theirs - Goods.Held(battery)) / 3600, (held.Ours - Goods.Held(ship.Battery)) / 3600);
        on.Check(oursGave > 20, "the player's own battery pays for it", $"{oursGave:N1} kWh");
        on.Check(theirsGave < 1, "the stranger's doesn't", $"{theirsGave:N1} kWh");
        yield return on.Until("the opening has torn all the way open", () => ship.Hole!.Mouths[0].Cycle.PhaseAt(ship.Hole.Mouths[0].Age(new Backstage(on.World).Now)) == MouthPhase.Open, 30);
        foreach (Step step in ship.FlyThrough())
            yield return step;
        yield return on.Wait(20);
        (double Kj, double Litres, double Ice) after = (Goods.Held(battery), Goods.Held(tank), Goods.IceIn(box)), left = (Goods.Held(ship.Battery), Goods.Held(ourTank), Goods.IceIn(ship.Box));
        on.Note($"theirs: {Say(after)}; the player's: {Say(left)}. (As the drive charges again both batteries give alike: the game itself shares power between ships that are docked.)");
        on.Check(after.Ice == before.Ice, "their ice is where it was", $"{before.Ice:N0} to {after.Ice:N0} kg");
        on.Check(after.Litres >= before.Litres, "so is their hydrogen", $"{before.Litres:N0} to {after.Litres:N0} L");
        on.Check(left.Ice < own.Ice || left.Litres < own.Litres, "the player's own coolant went down");
    }

    private static void Tank(Bench on, Placed box, out Placed tank) => tank = on.Yard.Attach(box, "HydrogenTank500");

    private static string Say((double Kj, double Litres, double Ice) held) => $"{held.Kj / 3600:N1} kWh, {held.Litres:N0} L hydrogen, {held.Ice:N0} kg ice";
}
