namespace WormholeDrive.SelfTest;

/// <summary>A rotor, hinge or piston of the game with the top that belongs to it.</summary>
/// <param name="Port">Where the container's tube goes on; none: it is just put on its side.</param>
internal sealed record Jointed(string Name, string Block, string Top, string Port = "")
{
    public static readonly Jointed Rotor = new("rotor", "Rotor250", "RotorHead250", "ConveyorBottom"), Hinge = new("hinge", "Hinge250", "HingeHead250"), Piston = new("piston", "Piston150", "PistonHead150");

    /// <summary>Puts it on a ship's container and has the game put its top on.</summary>
    public IEnumerable<Step> On(Bench on, Placed box, Action<Placed> topped)
    {
        Placed under = Port == "" ? on.Yard.Attach(box, Block) : on.Yard.Join(box, "ConveyorRight", Block, Port);
        yield return on.Stands(under);
        foreach (Step step in Joints.Top(on, under, Top, topped))
            yield return step;
    }
}
