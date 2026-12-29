using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.SelfTest;

/// <summary>Ice that isn't beside the drive but behind a sorter, a rotor, a hinge or in a docked ship.</summary>
internal static class PipeTests
{
    private const double Ice = 2345;

    public static IEnumerable<TestCase> All =>
    [
        new([158], "Ice behind a sorter", Sorter),
        new([158], "Ice behind a rotor", BehindRotor),
        new([158], "Ice in a docked ship", InDockedShip),
    ];

    internal static IEnumerable<Step> DriveWithTube(Bench on, Vector3D at, Action<Placed, Placed> done)
    {
        on.Stage("place a drive and a tube");
        Placed drive = on.Yard.Found("ship with WormholeDriveIndustrial", "WormholeDriveIndustrial", at, still: false);
        yield return on.Stands(drive);
        Placed tube = on.Yard.Join(drive, "Back", "ConveyorStraight250");
        yield return on.Stands(tube);
        Placed battery = on.Yard.Attach(drive, "Battery250");
        yield return on.Stands(battery);
        done(drive, tube);
    }

    private static Step Counts(Bench on, Placed drive, string where) =>
        on.Hope($"the panel counts the ice {where}", () => new Panel(drive).Shows(Ice), 10, () => new Panel(drive).Text);

    private static Step CountsNone(Bench on, Placed drive, string where) =>
        on.Hope($"the panel counts no ice {where}", () => new Panel(drive).Says("coolant: 0 kg ice"), 10, () => new Panel(drive).Text);

    private static IEnumerable<Step> Sorter(Bench on)
    {
        Placed drive = null!, tube = null!;
        foreach (Step step in DriveWithTube(on, on.Place, (d, t) => (drive, tube) = (d, t)))
            yield return step;
        on.Stage("a sorter behind the tube, a container behind the sorter");
        Placed sorter = on.Yard.Join(tube, "", "ConveyorSorter150", "ConveyorBack");
        yield return on.Stands(sorter);
        Placed box = on.Yard.Join(sorter, "ConveyorFront", "CargoContainer250");
        yield return on.Stands(box);
        on.Must(Goods.PutIce(box, Ice) == Ice, $"{Ice} ice goes in");
        on.Note("(In this version of the game no block has a filter yet, so there is no sorter that could block ice.)");
        yield return Counts(on, drive, "behind a sorter");
    }

    /// <summary>(Not a hinge: folded as the game makes it, its head leaves no room for a container.)</summary>
    private static IEnumerable<Step> BehindRotor(Bench on)
    {
        Placed drive = null!, tube = null!, head = null!;
        foreach (Step step in DriveWithTube(on, on.Place, (d, t) => (drive, tube) = (d, t)))
            yield return step;
        on.Stage("a rotor behind the tube, a container on its head");
        Placed rotor = on.Yard.Join(tube, "", "Rotor250", "ConveyorBottom");
        yield return on.Stands(rotor);
        foreach (Step step in Joints.Top(on, rotor, "RotorHead250", made => head = made))
            yield return step;
        Placed box = on.Yard.Join(head, "", "CargoContainer250");
        yield return on.Stands(box);
        on.Must(Goods.PutIce(box, Ice) == Ice, $"{Ice} ice goes in");
        yield return Counts(on, drive, "beyond the rotor");
    }

    private static IEnumerable<Step> InDockedShip(Bench on)
    {
        Placed drive = null!, tube = null!;
        foreach (Step step in DriveWithTube(on, on.Place, (d, t) => (drive, tube) = (d, t)))
            yield return step;
        on.Stage("a connector behind the tube; another ship with a connector and a container of ice");
        Placed ours = on.Yard.Join(tube, "", "Connector150", "LargeConveyor_Back");
        yield return on.Stands(ours);
        Placed theirs = on.Yard.Found("docked ship", "Connector150", on.Place + new Vector3D(0, 60, 0), still: false);
        yield return on.Stands(theirs);
        Placed box = on.Yard.Join(theirs, "LargeConveyor_Back", "CargoContainer250");
        yield return on.Stands(box);
        on.Must(Goods.PutIce(box, Ice) == Ice, $"{Ice} ice goes in");
        yield return CountsNone(on, drive, "while the other ship isn't docked");
        foreach (Step step in Joints.Dock(on, ours, theirs))
            yield return step;
        yield return Counts(on, drive, "in the docked ship");
        Joints.Undock(ours);
        yield return on.Until("the ships undock", () => !Joints.Docked(ours), 5);
        yield return CountsNone(on, drive, "after it has undocked");
    }
}
