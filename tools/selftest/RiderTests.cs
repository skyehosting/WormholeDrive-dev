using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Character;
using Keen.VRage.Physics.Data;

namespace WormholeDrive.SelfTest;

/// <summary>Someone on their feet aboard a ship, held down by its own gravity, all the way through a wormhole.</summary>
internal static class RiderTests
{
    public static IEnumerable<TestCase> All =>
    [
        new([213], "Someone standing aboard stays where they stand", on => Stands(on, docked: false)),
        new([213], "Someone standing aboard a ship with another docked to it stays where they stand", on => Stands(on, docked: true)),
        new([213], "Someone standing aboard a ship that follows another stays where they stand", on => Stands(on, docked: false, follows: true)),
        new([213, 216], "Someone standing aboard a ship that came in sideways stays where they stand as it is turned", on => Stands(on, docked: false, sideways: true)),
    ];

    private static IEnumerable<Step> Stands(Bench on, bool docked, bool follows = false, bool sideways = false)
    {
        Craft ship = null!;
        Coupled? pair = null;
        if (docked)
            foreach (Step step in Coupled.Build(on, on.Place, heavy: false, made => (pair, ship) = (made, made.Ship)))
                yield return step;
        else
            foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place, made => ship = made))
                yield return step;
        on.Stage("gravity aboard, and someone standing on it");
        Placed gravity = on.Yard.Attach(ship.Box, "GravityGenerator500");
        yield return on.Stands(gravity);
        var up = (Vector3D)gravity.Block.Data.GetWorldTransform().Orientation.GetUp();
        Entity person = on.Engineer.Body;
        pair?.Remember();
        Craft? first = null;
        if (follows)
            foreach (Step step in Craft.Build(on, "WormholeDriveIndustrial", on.Place + ship.Forward * 40, made => first = made))
                yield return step;
        foreach (Step step in (first ?? ship).Open(1000))
            yield return step;
        Placed? seat = sideways ? on.Yard.Beside(ship.Drive, "Cockpit150", new Vector3I(1, 0, 0), Vector3.Left) : null; // (only now: the wormhole opens where the seat looks)
        if (seat != null)
        {
            yield return on.Stands(seat);
            on.Note($"the seat looks {NoseTests.Off(seat, ship.Forward):0} degrees off the way in");
        }
        Vector3D course = ship.Forward;
        Vector3D over = gravity.Block.Data.GetWorldTransform().Position;
        on.Engineer.Go(over + up * 4, over + up * 4 + ship.Forward, up);
        person.TryGet<CharacterMovementComponent>()?.TurnOffJetpack();
        yield return on.Until("they stand on their feet", () => OnFeet(person), 15, () => Doing(person, ship));
        yield return on.Wait(1);
        Vector3D Spot() => Joints.Against(ship.Grid, person).At;
        Vector3D stood = Spot();
        double speed = 0, before = 0, inside = 0, after = 0, fastest = 0;
        int off = 0, steps = 0;
        var slid = new List<string>();
        bool been = false;
        double outAt = double.NaN;
        var watch = new Watch([new Built("the ship", ship.Where, ship.Blocks)], []);
        using var eyes = new Eyes(on, watch);
        foreach (Step step in eyes.Open(on))
            yield return step;
        yield return on.Until("the ship is through", () =>
        {
            eyes.Look();
            if (first is { Trip: null } && !been)
                first.Push(speed);
            if (ship.Trip == null && !been)
            {
                // (Gently, and both alike: the game's own thrusters would carry whoever stands there along.)
                speed = Math.Min(60, speed + 0.25);
                ship.Push(speed);
                person.Data.TryWrite(new RigidBodyData((Vector3)(ship.Forward * speed), Vector3.Zero));
                before = Math.Max(before, (Spot() - stood).Length());
                return false;
            }
            if (!been)
                (been, stood) = (true, Spot());
            double now = (Spot() - stood).Length();
            steps++;
            if (now > 0.05)
                slid.Add($"{(ship.Trip != null ? "inside" : "out")} step {steps}: {100 * now:0} cm");
            off += OnFeet(person) ? 0 : 1;
            if (ship.Trip != null)
                inside = Math.Max(inside, now);
            else
                after = Math.Max(after, now);
            fastest = Math.Max(fastest, person.Data.TryGet(out RigidBodyData moves) && ship.Grid.Data.TryGet(out RigidBodyData led) ? (moves.LinearVelocity - led.LinearVelocity).Length() : 0);
            if (ship.Trip == null && double.IsNaN(outAt))
                outAt = on.Now;
            return on.Now - outAt > 4;
        }, 120, () => Doing(person, ship));
        on.Note($"{100 * before:0} cm out of place before they went in; in the air for {off} of {steps} steps; {fastest:0.0} m/s against the ship at most");
        on.Note($"out of place in {slid.Count} steps: {string.Join(", ", slid.Take(12))}");
        // (That would be the test's own doing: it pushes ship and person towards the opening.)
        on.Must(before < 0.3, "they stood still on the deck as the ship flew up to the opening", $"{100 * before:0} cm off at most");
        on.Check(on.Engineer.Well, "they are alive and well");
        on.Check(inside < 0.1, "they stay where they stood on the way", $"{100 * inside:0} cm off at most");
        on.Check(after < 0.1, "and as they come out", $"{100 * after:0} cm off at most");
        (double most, IReadOnlyList<double> shifted) = watch.Walked();
        on.Check(most < 0.3, $"and so it is seen {eyes.Whose}", $"{100 * most:0} cm off at most, {shifted.Count} of {watch.Seen.Count} pictures more than 5 cm");
        person.TryGet<CharacterMovementComponent>()?.TurnOnJetpack();
        pair?.Same("after the trip");
        if (seat != null)
            on.Check(NoseTests.Off(seat, course) < 1, "the ship was turned to where its seat looks", $"{NoseTests.Off(seat, course):0.0} degrees off");
    }

    private static bool OnFeet(Entity person) => person.Data.TryGet(out CharacterPhysicsState state) && state.State == CharacterState.OnGround;

    private static string Doing(Entity person, Craft ship) =>
        $"{(person.Data.TryGet(out CharacterPhysicsState state) ? state.State.ToString() : "nothing")}, {Joints.Against(ship.Grid, person).At.Length():0.0} m from the ship's middle";
}
