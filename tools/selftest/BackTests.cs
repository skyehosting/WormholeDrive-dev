using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Server;
using WormholeDrive.Rules;

namespace WormholeDrive.SelfTest;

/// <summary>The "DANGER!" at the top of the screen: it must come in time before the back of a wormhole, go when the ship turns away, and leave everybody else alone.</summary>
internal static class BackTests
{
    private const double Fast = 100, Room = 1500;

    public static IEnumerable<TestCase> All => [new([219], "\"DANGER!\" comes up before the back of a wormhole, and only there", Warned)];

    private static IEnumerable<Step> Warned(Bench on)
    {
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => ship = made))
            yield return step;
        Placed seat = on.Yard.Beside(ship.Drive, "Cockpit150", new Vector3I(1, 0, 0));
        yield return on.Stands(seat);
        on.Engineer.Sit(seat);
        yield return on.Until("the engineer sits in the cockpit", () => on.Engineer.Sits, 10);
        ship.Panel.Drive.OpenSeconds = 240;
        foreach (Step step in ship.Open(100, backwards: true))
            yield return step;
        if (!Album.Watched)
        {
            on.Note("(Nobody looks on in this world: there is no screen to warn anybody on.)");
            yield break;
        }
        Vector3D ahead = ship.Forward, aside = ship.Grid.Data.GetWorldTransform().Orientation.GetRight();
        Doorway door = ship.Hole!.Mouths[0].Door;
        double before = Vector3D.Dot(door.Centre - ship.Where, ahead);
        (bool On, double Metres, bool Shown) Now() => WarningSeen.Now(on.World);
        bool Never() => Now().On;

        on.Stage("behind the wormhole, standing still");
        bool warned = false;
        yield return on.Until("two seconds go by", Clock(on, 2, () => { ship.Push(0); warned |= Never(); }), 5);
        on.Check(!warned, "a ship that stands still isn't warned", $"{before:0} m before the back");

        on.Stage("away from the back: past it, and with it behind the ship");
        ship.Shift(-ahead * Room);
        yield return on.Wait(0.5);
        warned = false;
        yield return on.Until("two seconds go by, sideways", Clock(on, 2, () => { ship.Push(aside * Fast); warned |= Never(); }), 5);
        yield return on.Until("two seconds go by, away from it", Clock(on, 2, () => { ship.Push(-ahead * Fast); warned |= Never(); }), 5);
        on.Check(!warned, "whoever flies past or away from it isn't warned");

        on.Stage("straight at the back");
        ship.Shift(-aside * (2 * Fast));
        yield return on.Wait(0.5);
        double set = on.Now;
        yield return on.Until("\"DANGER!\" comes up", () => { ship.Push(ahead * Fast); return Now().On; }, 20, () => $"at {ship.Speed:0} m/s, {Vector3D.Dot(door.Centre - ship.Where, ahead):0} m before it");
        double came = Now().Metres;
        on.Note($"it came {on.Now - set:0.0} s after the ship set off, {came:0} m before the back");
        on.Check(Now().Metres >= Fast * Braking.Soonest, "early enough to turn round", $"{Now().Metres / Fast:0.0} s ahead at {Fast:0} m/s");
        yield return on.Until("the sign is on the screen", () => Now().Shown, 2);
        foreach (Step step in on.Look("Danger-1-before-the-back", null, Vector3D.Zero, 1.2, aboard: true, screen: true))
            yield return step;
        on.Check(Now() is { On: true, Shown: true }, "it stands for as long as the ship stays on that course", $"{Now().Metres:0} m before the back");

        on.Stage("turn away");
        double turned = on.Now;
        yield return on.Until("the warning goes", () => { ship.Push(aside * Fast); return !Now().On; }, 5);
        on.Note($"{on.Now - turned:0.0} s after the ship had turned away");
        yield return on.Until("and its sign is off the screen", () => !Now().Shown, 3);

        on.Stage("the player has turned the warning off (BackWarning)");
        using (new LentLook(own => own.BackWarning = false))
        {
            ship.Shift(door.Centre - ahead * Math.Min(Room, 0.9 * came) - ship.Where); // (nearer than it came before)
            warned = false;
            yield return on.Until("two seconds go by, straight at the back", Clock(on, 2, () => { ship.Push(ahead * Fast); warned |= Never(); }), 5);
            on.Check(!warned, "then nothing comes up", $"{Vector3D.Dot(door.Centre - ship.Where, ahead):0} m before the back");
        }
        yield return on.Until("turned on again, it is there at once", () => { ship.Push(ahead * Fast); return Now().On; }, 1.5);

        on.Stage("round to its front, and towards it");
        ship.Push(0);
        ship.Shift(aside * 3000);
        yield return on.Wait(0.5);
        ship.Shift(ahead * (2 * Room));
        yield return on.Wait(0.5);
        ship.Shift(-aside * 3000);
        yield return on.Wait(0.5);
        warned = false;
        yield return on.Until("two seconds go by, straight at the front", Clock(on, 2, () => { ship.Push(-ahead * Fast); warned |= Never(); }), 5);
        ship.Push(0);
        on.Check(!warned, "whoever flies in the right way isn't warned", $"{Vector3D.Dot(ship.Where - door.Centre, ahead):0} m before the front");
    }

    /// <summary>Does something at every step until so many seconds have gone by.</summary>
    private static Func<bool> Clock(Bench on, double seconds, Action does)
    {
        double from = double.NaN;
        return () =>
        {
            from = double.IsNaN(from) ? on.Now : from;
            does();
            return on.Now - from >= seconds;
        };
    }
}
