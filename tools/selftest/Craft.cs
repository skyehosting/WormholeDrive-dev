using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using WormholeDrive.Game;
using WormholeDrive.Game.Drive;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>A ship with a wormhole drive, a tube and a container of ice behind it, and a battery: the least a player would fly with.</summary>
internal sealed class Craft
{
    private readonly Bench _on;
    private readonly Backstage _behind;

    private readonly Vector3D _from;

    private Craft(Bench on, Placed drive, Placed box, Placed battery) => (_from, _on, Drive, Box, Battery, Panel, _behind) = (drive.Grid.Data.GetWorldTransform().Position, on, drive, box, battery, new Panel(drive), new Backstage(on.World));

    public Placed Drive { get; }
    public Placed Box { get; }
    public Placed Battery { get; }
    public Panel Panel { get; }
    /// <summary>All of its ice: in the container, and in the drive itself.</summary>
    public double Ice => (Box == Drive ? 0 : Goods.IceIn(Box)) + Goods.IceInside(Drive);
    public Entity Grid => Drive.Grid;
    public Vector3D Where => Grid.Data.GetWorldTransform().Position;
    public Vector3D Forward => (Vector3D)Drive.Block.Data.GetWorldTransform().Orientation.GetForward();
    public Wormhole? Hole => _behind.Of(Panel);
    public Trip? Trip => _behind.TripOf(Grid);

    /// <summary>Builds one, a block at a time. It is handed over once all of it stands and is joined.</summary>
    public static IEnumerable<Step> Build(Bench on, string drive, Vector3D at, Action<Craft> done, double ice = 20_000)
    {
        on.Stage($"build a ship with a {drive}, ice and a battery");
        Placed core = on.Yard.Found($"ship with {drive}", drive, at, still: false);
        yield return on.Stands(core);
        Placed box = null!;
        foreach (Step step in Larder.Build(on, core, made => box = made))
            yield return step;
        Placed battery = on.Yard.Attach(core, Larder.Small(core) ? "Battery150" : "Battery250");
        yield return on.Stands(battery);
        yield return on.Until("the drive runs", () => core.Get<WormholeDriveComponent>().Working, 5);
        if (ice > 0)
            on.Note($"{Goods.PutIce(box, ice):N0} ice put in");
        done(new Craft(on, core, box, battery));
    }

    /// <summary>A ship somebody else has built, by its drive: it has a box and a battery of its own, wherever they are.</summary>
    public static Craft Of(Bench on, Placed drive) => new(on, drive, drive, drive);

    /// <summary>Presses a button of the drive's panel.</summary>
    public void Press(string what, string? id = null) => _behind.Press(Panel, what, id);

    /// <summary>Sets the jump in the panel, presses Open wormhole and waits until ships can fly in.</summary>
    /// <param name="anyway">It has no coolant: the panel must warn, and a second press goes all the same.</param>
    public IEnumerable<Step> Open(double km, bool anyway = false, bool backwards = false)
    {
        _on.Stage($"set {km:N0} km and press Open wormhole");
        Panel.Drive.JumpKm = (float)km;
        yield return _on.Until("the panel shows that distance", () => Panel.Says($"Jump {km:N0} km"), 10, () => Panel.Text);
        Goods.Charge(Panel);
        Panel.Drive.Order = backwards ? DriveOrder.OpenBackwards : DriveOrder.Open;
        if (anyway)
        {
            yield return _on.Until("the panel warns that there isn't enough coolant, and asks to press again", () => Panel.Says("NOT ENOUGH COOLANT") && Panel.Says("Open again"), 10, () => Panel.Text);
            Panel.Drive.Order = DriveOrder.Open;
        }
        foreach (Step step in Opens())
            yield return step;
    }

    /// <summary>Picks the place it last jumped from in the panel, as the button for it does, and opens a wormhole there once the drive is cold.</summary>
    public IEnumerable<Step> OpenBack()
    {
        yield return _on.Until("the wormhole it came by has closed", () => Hole == null, 90);
        _on.Stage("pick \"Back to where I came from\"");
        Press("goal", PlaceBook.Back);
        yield return _on.Until("the panel shows that place instead of a distance", () => !Panel.Says("Jump ") && Panel.Says("inside"), 10, () => Panel.Text);
        foreach (Step step in OpenThere())
            yield return step;
    }

    /// <summary>Opens a wormhole to the place picked in the panel, once the one it came by has closed and the drive is cold.</summary>
    public IEnumerable<Step> OpenThere()
    {
        yield return _on.Until("no wormhole of its own is open", () => Hole == null, 90);
        _on.Note(Panel.View.Status.ReplaceLineEndings(" / "));
        yield return _on.Until("the drive has cooled down", () => !Panel.Drive.Heat.Hot && Panel.Drive.CooldownLeft <= 0, 180, () => $"{Panel.Drive.Heat.Degrees:N0} degrees");
        Goods.Charge(Panel);
        Panel.Drive.Order = DriveOrder.Open;
        foreach (Step step in Opens())
            yield return step;
    }

    private IEnumerable<Step> Opens()
    {
        yield return _on.Until("the wormhole opens", () => Hole != null, 30, () => Panel.View.Status.ReplaceLineEndings(" / "));
        yield return _on.Until("the opening has torn all the way open", () => Hole is { } hole && hole.Mouths[0].Cycle.Formed(hole.Mouths[0].Age(_behind.Now)) && hole.Mouths[0].Cycle.Admits(hole.Mouths[0].Age(_behind.Now), 0), 30); // (until then its edge blasts a hull it meets)
    }

    /// <summary>Flies into the opening until the server has it on its way.</summary>
    public IEnumerable<Step> FlyIn(Vector3D? way = null, double speed = 60)
    {
        Vector3D course = (way ?? Forward) * speed;
        yield return _on.Until("the ship is inside the tunnel", () => Trip != null || Pushed(course), 60, () => Stands(course));
        Trip inside = Trip!;
        _on.Note($"{inside.Hole?.Kilometres:N0} km to go, {inside.Width:0} m wide as the server sees it");
    }

    /// <summary>Flies into the opening ahead as a pilot does, with the thrusters on until it is in, and waits until it is out at the far end.</summary>
    public IEnumerable<Step> FlyThrough(Vector3D? way = null, double speed = 60, double most = 900, Action? watch = null)
    {
        foreach (Step step in FlyIn(way, speed))
            yield return step;
        double entered = _on.Now;
        yield return _on.Until("the ship comes out again", () => Watched(watch) && Trip == null, most, () => $"{Seconds = _on.Now - entered:0} s inside, at {Speed:0} m/s");
        Follow();
    }

    /// <summary>Whoever stands by goes where the ship is, as its pilot would: the game puts away what nobody is near.</summary>
    public void Follow()
    {
        if (!Grid.Gone() && !_on.Engineer.Sits) // (the red tunnel may leave nothing of it; and who sits aboard comes along anyway)
            _on.Engineer.Go(Where + new Vector3D(30, 40, 50), Where);
    }

    /// <summary>How long the last trip took.</summary>
    public double Seconds { get; private set; }

    /// <summary>Where the ship is against the opening it flies to, for when it isn't taken in.</summary>
    public string Stands(Vector3D course)
    {
        if (Trip != null)
            return $"at {Speed:0} m/s";
        if (Hole?.Mouths[0].Door is not { } door)
            return $"at {Speed:0} m/s{(_lastStood.Length > 0 ? $"; as the opening closed: {_lastStood}" : "")}";
        ShipProfile ship = Travellers.Gather(_on.World, Grid).Measure(door.Axis);
        double depth = door.Depth(ship.Centre);
        return $"at {Speed:0} m/s, {ship.Width:0.0} m wide, {-depth:0.0} m before the opening, {(ship.Centre - door.Centre - door.Axis * depth).Length():0.0} m off its middle, its radius {Hole!.Mouths[0].Cycle.Radius:0.0} m";
    }

    /// <summary>Moves it aside, as it is.</summary>
    public void Shift(Vector3D by)
    {
        WorldTransform at = Grid.Data.GetWorldTransform();
        Grid.Data.Teleport(new WorldTransform(at.Position + by, at.Orientation));
    }

    private static bool Watched(Action? watch)
    {
        watch?.Invoke();
        return true;
    }

    private Vector3D _lastSeen;
    private string _lastStood = "";

    private bool Pushed(Vector3D velocity)
    {
        if (Grid.Gone())
            throw new StopTest($"the ship is gone from the world, {_on.Now - _on.StageSince:0.0} s into this step, last seen {(_lastSeen - _from).Length():N0} m from where it was built");
        _lastSeen = Where;
        if (Hole != null)
            _lastStood = Stands(velocity);
        Push(velocity);
        return false;
    }

    /// <summary>Rolls it over on the spot, about the way it flies.</summary>
    public void Roll(double degrees)
    {
        WorldTransform at = Grid.Data.GetWorldTransform();
        Quaternion turn = Quaternion.CreateFromAxisAngle((Vector3)Forward, (float)(degrees * Math.PI / 180));
        Grid.Data.Teleport(new WorldTransform(at.Position, Quaternion.Normalize(turn * at.Orientation)));
    }

    /// <summary>What is up for whoever sits in it.</summary>
    public Vector3 Up => Drive.Block.Data.GetWorldTransform().Orientation.GetUp();

    public int Blocks => Yard.Blocks(Grid);

    /// <summary>How many degrees it flies past where it points.</summary>
    public double Aside => !Grid.Gone() && Grid.Data.TryGet(out RigidBodyData body) && body.LinearVelocity.Length() is > 1 and var fast
        ? Math.Acos(Math.Clamp(Vector3D.Dot((Vector3D)body.LinearVelocity / fast, Forward), -1, 1)) * 180 / Math.PI : 0;
    public double Speed => !Grid.Gone() && Grid.Data.TryGet(out RigidBodyData body) ? body.LinearVelocity.Length() : 0;

    /// <summary>Stops it gently, all that hangs on it as well: only what stands still can be photographed.</summary>
    public IEnumerable<Step> Rest()
    {
        List<Entity> all = [.. Travellers.Gather(_on.World, Grid).Grids];
        Vector3D way = Grid.Data.TryGet(out RigidBodyData body) && body.LinearVelocity.Length() > 0 ? Vector3D.Normalize((Vector3D)body.LinearVelocity) : Forward;
        double speed = Speed;
        yield return _on.Until("the ship is stopped, gently", () =>
        {
            speed = Math.Max(0, speed - 0.25);
            foreach (Entity one in all.Where(g => !g.Gone()))
                one.Data.TryWrite(new RigidBodyData((Vector3)(way * speed), Vector3.Zero));
            return speed <= 0;
        }, 30);
        yield return _on.Wait(1);
    }

    /// <summary>Sets it moving straight ahead.</summary>
    public void Push(double speed) => Push(Forward * speed);

    public void Push(Vector3D velocity) => Grid.Data.TryWrite(new RigidBodyData((Vector3)velocity, Vector3.Zero));
}
