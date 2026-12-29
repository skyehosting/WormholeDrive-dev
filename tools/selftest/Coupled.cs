using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game;

namespace WormholeDrive.SelfTest;

/// <summary>A ship with a connector at its side and another craft docked to it.</summary>
internal sealed class Coupled
{
    private readonly Bench _on;
    private (Vector3D, Quaternion) _sat;

    private Coupled(Bench on, Craft ship, Placed ours, Placed theirs, Placed last, Placed? more) => (_on, Ship, Ours, Theirs, Battery, More) = (on, ship, ours, theirs, last, more);

    public Craft Ship { get; }
    public Placed Ours { get; }
    public Placed Theirs { get; }
    /// <summary>The docked craft's battery, where it isn't a heavy one.</summary>
    public Placed Battery { get; }
    /// <summary>What else was asked for aboard the docked craft.</summary>
    public Placed? More { get; }
    public Entity Other => Theirs.Grid;
    public int Blocks => Ship.Blocks + Yard.Blocks(Other);
    public int Before { get; private set; }
    public (double Metres, double Degrees) Moved => Joints.Changed(_sat, Joints.Against(Ship.Grid, Other));

    /// <param name="more">One more block for the docked craft.</param>
    /// <param name="wide">So many metres of beam on the far side of the docked craft.</param>
    public static IEnumerable<Step> Build(Bench on, Vector3D at, bool heavy, Action<Coupled> done, string? more = null, double wide = 0)
    {
        Craft ship = null!;
        foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", at, made => ship = made))
            yield return step;
        on.Stage(heavy ? "dock a craft of heavy armour to one side" : "dock a craft with a container to one side");
        Placed ours = on.Yard.Join(ship.Box, "ConveyorLeft", "Connector150", "LargeConveyor_Back");
        yield return on.Stands(ours);
        Placed theirs = on.Yard.Found("docked craft", "Connector150", at + new Vector3D(0, 80, 0), still: false);
        yield return on.Stands(theirs);
        Placed box = on.Yard.Join(theirs, "LargeConveyor_Back", "CargoContainer250"), last = box;
        yield return on.Stands(last);
        for (int i = 0; i < (heavy ? 4 : 1); i++)
        {
            last = on.Yard.Attach(last, heavy ? "ArmorHeavyCube" : "Battery250");
            yield return on.Stands(last);
        }
        Placed? extra = more == null ? null : on.Yard.Attach(last, more);
        if (extra != null)
            yield return on.Stands(extra);
        Placed beam = box;
        for (double metres = 0; metres < wide; metres += 2.5)
        {
            beam = beam == box ? on.Yard.Attach(box, "ArmorHeavyCube") : on.Yard.Beside(beam, "ArmorHeavyCube", Away(box, beam));
            yield return on.Stands(beam);
        }
        foreach (Step step in Joints.Dock(on, ours, theirs))
            yield return step;
        yield return on.Wait(2);
        var ships = new Coupled(on, ship, ours, theirs, last, extra);
        ships.Remember();
        done(ships);
    }

    /// <summary>The way from one block to another, along the axis on which they are furthest apart.</summary>
    internal static Vector3I Away(Placed from, Placed to)
    {
        Vector3I way = to.Cell - from.Cell;
        return Math.Abs(way.Y) >= Math.Max(Math.Abs(way.X), Math.Abs(way.Z)) ? new Vector3I(0, Math.Sign(way.Y), 0)
            : Math.Abs(way.X) >= Math.Abs(way.Z) ? new Vector3I(Math.Sign(way.X), 0, 0) : new Vector3I(0, 0, Math.Sign(way.Z));
    }

    /// <summary>Turns the two on the spot, as one.</summary>
    public void Turn(double degrees, Vector3 about)
    {
        WorldTransform led = Ship.Grid.Data.GetWorldTransform(), other = Other.Data.GetWorldTransform();
        Quaternion turn = Quaternion.CreateFromAxisAngle(about, (float)(degrees * Math.PI / 180));
        Ship.Grid.Data.Teleport(new WorldTransform(led.Position, Quaternion.Normalize(turn * led.Orientation)));
        Other.Data.Teleport(new WorldTransform(led.Position + Vector3D.Transform(other.Position - led.Position, turn), Quaternion.Normalize(turn * other.Orientation)));
    }

    /// <summary>Notes how the two sit now, and what they are made of.</summary>
    public void Remember() => (_sat, Before) = (Joints.Against(Ship.Grid, Other), Blocks);

    /// <summary>Checks that nothing has changed since.</summary>
    public void Same(string when)
    {
        _on.Must(!Ship.Grid.Gone() && !Other.Gone(), $"both are there {when}");
        _on.Check(Joints.Docked(Ours), $"they are docked {when}");
        (double metres, double degrees) = Moved;
        _on.Check(metres < 0.05 && degrees < 0.5, $"it sits where it sat {when}", $"{100 * metres:0.0} cm, {degrees:0.00} degrees");
        _on.Check(Blocks == Before, $"nothing broke {when}", $"{Blocks} of {Before} blocks");
    }
}
