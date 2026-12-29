using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.SelfTest;

/// <summary>What a test works with: the world, a yard to build in, and the means to check, wait and tell where it is.</summary>
internal sealed class Bench(Session world, TestReport report, Vector3D place, IdentityId owner, Engineer engineer, Func<double> clock)
{
    public Session World => world;
    public Engineer Engineer => engineer;
    public Yard Yard { get; } = new(world, owner);
    /// <summary>Where this test may build: nothing else is there.</summary>
    public Vector3D Place => place;
    /// <summary>Seconds of game time since the self-test began.</summary>
    public double Now => clock();

    /// <summary>Tells the operator on screen, and the log, what is being done now.</summary>
    public void Stage(string what)
    {
        (StageSince, StageName) = (Now, what);
        report.Stage(what);
    }

    /// <summary>When the stage it is at began.</summary>
    public double StageSince { get; private set; }
    /// <summary>What is being done now.</summary>
    public string StageName { get; private set; } = "";

    /// <summary>Metres: from here no opening, however wide, takes whoever goes on to the other side of it for somebody who flies in (MouthWatch.Reach).</summary>
    private const double FarOff = 1000;
    /// <summary>Metres from what a picture is of: what stands there belongs in it.</summary>
    private const double Near = 30;

    /// <summary>For the log only: a number or a state worth knowing.</summary>
    public void Note(string what) => report.Note(what);

    /// <summary>Notes whether something is as it should be. The test goes on either way.</summary>
    public bool Check(bool good, string what, string? seen = null)
    {
        report.Check(good, seen == null ? what : $"{what} ({seen})");
        return good;
    }

    /// <summary>As Check, but the test stops here if it isn't.</summary>
    public void Must(bool good, string what, string? seen = null)
    {
        if (!Check(good, what, seen))
            throw new StopTest($"stopped: {what}");
    }

    /// <summary>Waits until something is so, and notes it. If it never is, the test stops.</summary>
    public Step Until(string what, Func<bool> ready, double seconds, Func<string>? seen = null) => new(what, ready, seconds, Must: true, seen);

    /// <summary>As Until, but the test goes on without it.</summary>
    public Step Hope(string what, Func<bool> ready, double seconds, Func<string>? seen = null) => new(what, ready, seconds, Must: false, seen);

    /// <summary>
    /// Shows the player something from a place of its own, holds what they see against what the server has, and takes a picture of it.
    /// Where nobody looks on, all goes the same way, but for the picture.
    /// </summary>
    /// <param name="from">Null: with their own eyes.</param>
    /// <param name="aboard">Both places are meant from the ship they sit in, and go along with it.</param>
    /// <param name="settles">How long it is looked at first: long for textures to come in, 0 for something that is over in a moment.</param>
    /// <param name="around">An opening stands between this place and the last: whoever stands by goes round it, high above. Straight across, they would fly into it.</param>
    /// <param name="stays">Whoever stands by stays where they are; only the picture is taken from elsewhere.</param>
    /// <param name="screen">With the HUD and the signs over it.</param>
    public IEnumerable<Step> Look(string name, Vector3D? from, Vector3D at, double settles = 2.5, bool aboard = false, bool around = false, bool stays = false, bool screen = false)
    {
        if (around)
            yield return Round(at);
        if (from is { } eye && !aboard && !stays)
            engineer.Go(Aside(eye, at), at);
        if (!Album.Watched)
        {
            Note($"(No picture \"{name}\": nobody looks on in this world.)");
            yield return Wait(settles);
            Outside(name, from != null && !aboard && !stays);
            yield break;
        }
        var shot = new Shot(name, from, at, aboard ? [] : [.. Yard.Standing().Where(b => (b.At - at).Length() < 1500)], aboard, settles) { WithScreen = screen };
        Album.Wanted = shot;
        yield return Hope($"{name}: the player sees all of it, where the server has it", () => shot.Lacks is "" || shot.Failed != null, 20, () => shot.Lacks is "" ? $"{shot.Built.Count} things stand there" : shot.Lacks ?? "the screen didn't answer");
        yield return Hope($"{name}: a picture is taken", () => shot.Over, 15 + settles, () => shot.Failed ?? $"{Path.GetFileName(shot.File) ?? "none"}, {shot.Pace}");
        Album.Wanted = null;
        Shows(shot, from != null && !aboard && !stays);
    }

    /// <summary>Holds against the world whether the picture can show what it is of: what stood there still does, and whoever looks on wasn't taken into a wormhole.</summary>
    private void Shows(Shot shot, bool went)
    {
        var now = Yard.Standing();
        foreach (Built gone in shot.Built.Where(b => (b.At - shot.At).Length() < Near && !now.Any(n => n.Name == b.Name && (n.At - b.At).Length() < 2)))
            Check(false, $"{shot.Name}: {gone.Name} is still where it was when the picture is taken");
        Outside(shot.Name, went);
    }

    private void Outside(string name, bool went)
    {
        if (went && new Backstage(world).TripOf(engineer.Body) != null)
            Check(false, $"{name}: whoever looks on stands outside (they were taken into a wormhole, so the picture shows its inside)");
    }

    /// <summary>Takes whoever stands by high above a place first: from there they can go to any side of an opening without flying into it.</summary>
    public Step Round(Vector3D at)
    {
        engineer.Go(at + FarOff * Vector3D.Up, at);
        return Wait(0.1);
    }

    /// <summary>
    /// Where whoever stands by isn't in the picture, and near enough for all of it to be loaded: behind the camera, or above or beside it
    /// where a ship or station is in the way. (Put into one, they would push it over.)
    /// </summary>
    private Vector3D Aside(Vector3D eye, Vector3D at)
    {
        Vector3D back = Vector3D.Normalize(eye - at), side = Vector3D.Normalize(Vector3D.Cross(back, Math.Abs(back.Y) > 0.9 ? Vector3D.Right : Vector3D.Up)), above = Vector3D.Cross(side, back);
        Vector3D[] places = [eye + 8 * back, eye + 4 * back + 12 * above, eye + 4 * back - 12 * above, eye + 4 * back + 12 * side, eye + 4 * back - 12 * side];
        return places.FirstOrDefault(p => Yard.Room(p) > 4, places.MaxBy(Yard.Room));
    }

    /// <summary>Waits until blocks that were just placed are there. Only told if they never are.</summary>
    public Step Stands(params Placed[] blocks) => new("", () => blocks.All(b => b.Stands), 5, Must: true, () => string.Join(", ", blocks.Where(b => !b.Stands).Select(b => b.Kind.Name)));

    public Step Wait(double seconds)
    {
        double end = Now + seconds;
        return new Step("", () => Now >= end, seconds + 1, Must: false);
    }
}
