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
        new([121, 213], "Someone standing in the docked ship stays where they stand", on => Stands(on, docked: true, inTheOther: true)),
        new([121], "Someone sitting in the docked ship comes along in their seat", Sits),
        new([213], "Someone standing aboard a ship that follows another stays where they stand", on => Stands(on, docked: false, follows: true)),
        new([213, 216], "Someone standing aboard a ship that came in sideways stays where they stand as it is turned", on => Stands(on, docked: false, sideways: true)),
    ];

    private static IEnumerable<Step> Stands(Bench on, bool docked, bool follows = false, bool sideways = false, bool inTheOther = false)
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
        Placed gravity = on.Yard.Attach(inTheOther ? pair!.Battery : ship.Box, "GravityGenerator500");
        Entity deck = gravity.Grid;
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
        Vector3D Spot() => Joints.Against(deck, person).At;
        Vector3D stood = Spot();
        double speed = 0, before = 0, entering = 0, inside = 0, after = 0, fastest = 0;
        int off = 0, steps = 0;
        var slid = new List<string>();
        bool been = false;
        double outAt = double.NaN;
        var watch = new Watch([new Built("the ship", deck.Data.GetWorldTransform().Position, Yard.Blocks(deck))], []);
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
                (been, entering) = (true, (Spot() - stood).Length());
            double now = (Spot() - stood).Length(); // (against where they stood before the trip, all the way: a shift as they go in must not count as their place)
            steps++;
            if (now > 0.05)
                slid.Add($"{(ship.Trip != null ? "inside" : "out")} step {steps}: {100 * now:0} cm");
            off += OnFeet(person) ? 0 : 1;
            if (steps > 3) // (a step of the world goes by as the ship is moved; after that they are in their place again)
            {
                if (ship.Trip != null)
                    inside = Math.Max(inside, now);
                else
                    after = Math.Max(after, now);
            }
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
        on.Check(entering < 0.1, "they stand where they stood as the wormhole takes the ship in", $"{100 * entering:0.0} cm off");
        on.Check(inside < 0.05, "they stay where they stood on the way", $"{100 * inside:0} cm off at most");
        on.Check(after < 0.05, "and as they come out", $"{100 * after:0} cm off at most");
        (double most, IReadOnlyList<double> shifted) = watch.Walked();
        on.Check(most < 0.3 && shifted.Count <= 10, $"and so it is seen {eyes.Whose}", $"{100 * most:0} cm off at most, {shifted.Count} of {watch.Seen.Count} pictures more than 5 cm");
        person.TryGet<CharacterMovementComponent>()?.TurnOnJetpack();
        pair?.Same("after the trip");
        if (seat != null)
            on.Check(NoseTests.Off(seat, course) < 1, "the ship was turned to where its seat looks", $"{NoseTests.Off(seat, course):0.0} degrees off");
    }

    /// <summary>A passenger in the ship that is docked: they leave with it, sit there all the way, and get up at the other end.</summary>
    private static IEnumerable<Step> Sits(Bench on)
    {
        Coupled pair = null!;
        foreach (Step step in Coupled.Build(on, on.Place, heavy: false, made => pair = made, more: "Cockpit150"))
            yield return step;
        foreach (Step step in pair.Ship.Open(500))
            yield return step;
        on.Stage("someone takes the seat of the docked ship");
        on.Engineer.Sit(pair.More!);
        yield return on.Until("they sit", () => on.Engineer.Sits, 10);
        yield return on.Wait(1);
        pair.Remember();
        bool always = true;
        foreach (Step step in pair.Ship.FlyThrough(watch: () => always &= on.Engineer.Sits))
            yield return step;
        on.Check(always && on.Engineer.Sits, "they sat in it all the way");
        on.Check(on.Engineer.Well, "they are alive and well");
        pair.Same("after the trip");
        double From() => (on.Engineer.Where - pair.More!.Block.Data.GetWorldTransform().Position).Length();
        on.Check(From() < 3, "their body is in the seat", $"{From():0.0} m from it");
        on.Note($"{From():0.0} m, {pair.Ship.Speed:0} m/s");
        on.Engineer.GetUp();
        yield return on.Until("they get up", () => !on.Engineer.Sits, 10);
        on.Note($"{From():0.0} m, {pair.Ship.Speed:0} m/s");
        yield return on.Wait(0.05);
        on.Note($"{From():0.0} m, {pair.Ship.Speed:0} m/s, body {(on.Engineer.Body.Data.TryGet(out RigidBodyData b) ? b.LinearVelocity.Length() : -1):0} m/s");
        yield return on.Wait(0.5);
        on.Note($"{From():0.0} m, {pair.Ship.Speed:0} m/s, body {(on.Engineer.Body.Data.TryGet(out RigidBodyData c) ? c.LinearVelocity.Length() : -1):0} m/s");
    }

    private static bool OnFeet(Entity person) => person.Data.TryGet(out CharacterPhysicsState state) && state.State == CharacterState.OnGround;

    private static string Doing(Entity person, Craft ship) =>
        $"{(person.Data.TryGet(out CharacterPhysicsState state) ? state.State.ToString() : "nothing")}, {Joints.Against(ship.Grid, person).At.Length():0.0} m from the ship's middle";
}
