using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.SelfTest;

/// <summary>
/// Has a watch kept for a test, for as long as this is there: by the player's own screen. Where nobody looks on, the same is done in the
/// server's world, step by step: that shows nothing of what a player sees, but whether the test itself can be trusted.
/// </summary>
internal sealed class Eyes : IDisposable
{
    private readonly Watch _watch;
    private readonly Lookout? _own;

    public Eyes(Bench on, Watch watch)
    {
        (_watch, Played) = (watch, Album.Watched);
        _own = Played ? null : new Lookout(on.World, () => on.Engineer.Body, e => e.Data.TryGet(out WorldTransform at) ? at : null, () => on.Now);
        Album.Watching = watch;
    }

    /// <summary>Whether it is a player's screen that is watched.</summary>
    public bool Played { get; }

    /// <summary>To be called every step.</summary>
    public void Look() => _own?.Look(_watch);

    public string Whose => Played ? "on the player's screen" : "in the server's world: nobody looks on";

    /// <summary>Waits until all that is to be watched is on the screen.</summary>
    public IEnumerable<Step> Open(Bench on)
    {
        yield return on.Until("what is watched is on the screen", () => Looks() && _watch.Lacks is "" || _watch.Failed != null, 20, () => _watch.Failed ?? _watch.Lacks ?? "the screen didn't answer");
        on.Must(_watch.Failed == null, "it can be watched", _watch.Failed);
    }

    /// <summary>Points at every spot once.</summary>
    public IEnumerable<Step> Point(Bench on, Action<IReadOnlyList<double[]>> done)
    {
        (_watch.Reached, _watch.Points) = (null, true);
        yield return on.Until("the screen answers", () => Looks() && _watch.Reached != null || _watch.Failed != null, 10, () => _watch.Failed ?? "");
        on.Must(_watch.Failed == null, "they can be pointed at", _watch.Failed);
        done(_watch.Reached!);
    }

    public void Dispose() => Album.Watching = null;

    private bool Looks()
    {
        Look();
        return true;
    }
}
