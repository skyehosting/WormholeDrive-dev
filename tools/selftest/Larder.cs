namespace WormholeDrive.SelfTest;

/// <summary>The container a drive gets its ice from.</summary>
internal static class Larder
{
    /// <summary>Whether a drive takes conveyors. Those of the first versions have no port: they reach into whatever container touches them.</summary>
    private static bool Pipes(Placed drive) => drive.Kind.PortsLike("").Any();

    public static bool Small(Placed drive) => Pipes(drive) && Port(drive) is var port && drive.Kind.PortsLike(port).First().Scale.X < 1;

    private static string Port(Placed drive) => drive.Kind.PortsLike("Back").Any() ? "Back" : "";

    /// <summary>Joins an empty container to a drive: by a tube at its back, or side by side.</summary>
    public static IEnumerable<Step> Build(Bench on, Placed drive, Action<Placed> done)
    {
        Placed box;
        if (Pipes(drive))
        {
            bool small = Small(drive);
            Placed tube = on.Yard.Join(drive, Port(drive), small ? "ConveyorStraight50" : "ConveyorStraight250");
            yield return on.Stands(tube);
            box = on.Yard.Join(tube, "", small ? "CargoContainer150" : "CargoContainer250");
            yield return on.Stands(box);
            yield return on.Until("the drive is joined to the container", () => Yard.Joined(drive, tube) && Yard.Joined(tube, box), 5);
        }
        else
        {
            box = on.Yard.Attach(drive, "CargoContainer250");
            yield return on.Stands(box);
        }
        done(box);
    }
}
