using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.SelfTest;

/// <summary>A ship of the player's own with an antenna, and the player in its seat: what it takes to notice wormholes and find stations.</summary>
internal sealed class Crewed
{
    private Crewed(Bench on, Craft ship, Placed antenna, Placed seat) => (Ship, Antenna, Seat, Places) = (ship, antenna, seat, new PlaceSheet(on, ship.Panel.Drive));

    public Craft Ship { get; }
    public Placed Antenna { get; }
    public Placed Seat { get; }
    /// <summary>The list in its drive's panel.</summary>
    public PlaceSheet Places { get; }

    public static IEnumerable<Step> Build(Bench on, string drive, Action<Crewed> done, double ice = 20_000)
    {
        on.Yard.Owner = on.Engineer.Identity; // (whoever presses has to be one who may use the drive)
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, drive, on.Place, made => ship = made, ice))
            yield return step;
        on.Stage("an antenna, and the player takes the seat");
        Placed antenna = on.Yard.Attach(ship.Battery, "Antenna150");
        Placed seat = on.Yard.Beside(ship.Drive, "Cockpit150", new Vector3I(1, 0, 0));
        yield return on.Stands(antenna, seat);
        on.Engineer.Sit(seat);
        yield return on.Until("they sit", () => on.Engineer.Sits, 10);
        var made = new Crewed(on, ship, antenna, seat);
        yield return on.Until("the drive knows of a working antenna", () => Game.Server.Discoveries.HasAntenna(ship.Panel.Drive), 10);
        yield return on.Wait(1.5); // (who sits where is listed once a second)
        done(made);
    }
}
