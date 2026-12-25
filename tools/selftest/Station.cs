using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Drive;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>A station with all a gate needs: a platform, a station drive, a reactor with uranium, and a container of ice piped to the drive.</summary>
internal sealed class Station
{
    private readonly Backstage _behind;

    private Station(Bench on, Placed drive, Placed box) => (Drive, Box, Panel, _behind) = (drive, box, new Panel(drive), new Backstage(on.World));

    public Placed Drive { get; }
    public Placed Box { get; }
    public Panel Panel { get; }
    public Wormhole? Gate => _behind.Of(Panel);
    /// <summary>The end of the gate that stands here.</summary>
    public Mouth? Mouth => Gate?.Mouths.MinBy(m => (m.Door.Centre - Drive.Block.Data.GetWorldTransform().Position).LengthSquared());

    public static IEnumerable<Step> Build(Bench on, string drive, string name, Vector3D at, Quaternion turn, Action<Station> done, double ice = 20_000, double uranium = 6000)
    {
        on.Stage($"{name}: a platform with a {drive}");
        Placed core = on.Yard.Found(name, drive, at, turn);
        yield return on.Stands(core);
        Placed floor = on.Yard.Attach(core, "ArmorHeavyCube");
        yield return on.Stands(floor);
        on.Stage($"{name}: two reactors with uranium");
        Placed last = floor;
        for (int i = 0; i < 2; i++)
        {
            Placed reactor = last = on.Yard.Attach(last, "Reactor250");
            yield return on.Stands(reactor);
            double fuel = Goods.Fuel(reactor, uranium);
            on.Must(fuel > 0, "the reactor takes the uranium", $"{fuel:N0} of {uranium:N0}");
        }
        on.Stage($"{name}: ice in a container, piped to the drive");
        Placed tube = on.Yard.Join(core, "Back", "ConveyorStraight250");
        yield return on.Stands(tube);
        Placed box = on.Yard.Join(tube, "", "CargoContainer250");
        yield return on.Stands(box);
        yield return on.Until("the drive is joined to the container", () => Yard.Joined(core, tube) && Yard.Joined(tube, box), 5);
        on.Must(Goods.PutIce(box, ice) > 0.9 * ice, "the ice goes in");
        yield return on.Until("the station drive runs", () => core.Get<WormholeDriveComponent>().Working, 10);
        done(new Station(on, core, box));
    }
}
