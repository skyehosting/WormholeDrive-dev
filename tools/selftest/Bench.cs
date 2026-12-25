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
        StageSince = Now;
        report.Stage(what);
    }

    /// <summary>When the stage it is at began.</summary>
    public double StageSince { get; private set; }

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
    /// Where nobody looks on, it is passed over.
    /// </summary>
    /// <param name="from">Null: with their own eyes.</param>
    /// <param name="aboard">Both places are meant from the ship they sit in, and go along with it.</param>
    /// <param name="settles">How long it is looked at first: long for textures to come in, 0 for something that is over in a moment.</param>
    public IEnumerable<Step> Look(string name, Vector3D? from, Vector3D at, double settles = 2.5, bool aboard = false)
    {
        if (!Album.Watched)
        {
            Note($"(No picture \"{name}\": nobody looks on in this world.)");
            yield break;
        }
        if (from is { } eye && !aboard)
            engineer.Go(eye + 8 * Vector3D.Normalize(eye - at), at); // (behind the camera, so as not to be in the picture; and what they are near is loaded)
        var shot = new Shot(name, from, at, aboard ? [] : [.. Yard.Standing().Where(b => (b.At - at).Length() < 1500)], aboard, settles);
        Album.Wanted = shot;
        yield return Hope($"{name}: the player sees all of it, where the server has it", () => shot.Lacks is "" || shot.Failed != null, 20, () => shot.Lacks ?? "the screen didn't answer");
        yield return Hope($"{name}: a picture is taken", () => shot.Over, 15 + settles, () => shot.Failed ?? $"{Path.GetFileName(shot.File) ?? "none"}, {shot.Pace}");
        Album.Wanted = null;
    }

    /// <summary>Waits until blocks that were just placed are there. Only told if they never are.</summary>
    public Step Stands(params Placed[] blocks) => new("", () => blocks.All(b => b.Stands), 5, Must: true, () => string.Join(", ", blocks.Where(b => !b.Stands).Select(b => b.Kind.Name)));

    public Step Wait(double seconds)
    {
        double end = Now + seconds;
        return new Step("", () => Now >= end, seconds + 1, Must: false);
    }
}
