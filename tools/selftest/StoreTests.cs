using Keen.VRage.Core.Model;
using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.SelfTest;

/// <summary>What a drive takes from its ship: ice and hydrogen through conveyors, power from reactors and batteries.</summary>
internal static class StoreTests
{
    private const double Ice = 1234;

    public static IEnumerable<TestCase> All =>
    [
        new([143, 192], "Ice through every conveyor port", IceThroughEveryPort),
    ];

    private static IEnumerable<Step> IceThroughEveryPort(Bench on)
    {
        foreach (string name in Drives.All)
            foreach (ModelDummy port in BlockBook.Get(name).PortsLike(""))
            {
                on.Stage($"{name}, port {port.Name}: place the drive, a tube and a container");
                Placed drive = on.Yard.Found(name, name, on.Place + new Vector3D(60 * on.Yard.Grids.Count, 0, 0), still: !Drives.Ships.Contains(name));
                yield return on.Stands(drive);
                Placed tube = on.Yard.Join(drive, port.Name, port.Scale.X < 1 ? "ConveyorStraight50" : "ConveyorStraight250");
                yield return on.Stands(tube);
                Placed box = on.Yard.Join(tube, "", port.Scale.X < 1 ? "CargoContainer150" : "CargoContainer250");
                yield return on.Stands(box);
                yield return on.Until("the game joins drive, tube and container", () => Yard.Joined(drive, tube) && Yard.Joined(tube, box), 5);
                on.Check(Yard.Gap(drive, tube) < Yard.Gap(tube, box) + 0.03, "the port meets the tube as closely as the game's own container does", $"{100 * Yard.Gap(drive, tube):0.0} cm, the container {100 * Yard.Gap(tube, box):0.0} cm");
                on.Must(Goods.PutIce(box, Ice) == Ice, $"{Ice} ice goes into the container");
                var panel = new Panel(drive);
                yield return on.Hope("the drive reaches that ice", () => new Backstage(on.World).IceFor(panel) == Ice, 5, () => $"{new Backstage(on.World).IceFor(panel):N0} ice");
                if (Backstage.Cooled(panel))
                    yield return on.Hope("the panel counts that ice", () => panel.Shows(Ice), 5, () => panel.Text);
                else
                    yield return on.Hope("the panel is there and says nothing of coolant: this world's settings have station drives need none (StationCooling is false)",
                        () => panel.Text.Contains("Charge:") && !panel.Text.Contains("coolant:"), 5, () => panel.Text);
            }
    }
}
