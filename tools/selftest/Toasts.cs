using WormholeDrive.Game;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>
/// Tells the operator on screen how far the self-test is. Each notice stands for six seconds, and many stages take less than one: what
/// is only passing is left out when something newer has come up meanwhile, a result never is.
/// </summary>
internal sealed class Toasts(Session world)
{
    private const double Apart = 2.5;

    private readonly ServerNews _news = new(world);
    private readonly Queue<(string Title, string Text)> _results = new();
    private (string Title, string Text)? _passing;
    private double _saidAt = double.NegativeInfinity;

    /// <summary>Where it is now.</summary>
    public void Show(string title, string text) => _passing = (title, text);

    /// <summary>What must be seen: a result.</summary>
    public void Tell(string title, string text)
    {
        _results.Enqueue((title, text));
        _passing = null;
    }

    public void Tick(double now)
    {
        if (now - _saidAt < Apart || _results.Count == 0 && _passing == null)
            return;
        (string title, string text) = _results.Count > 0 ? _results.Dequeue() : _passing!.Value;
        if (_results.Count == 0 && _passing is { } next && next == (title, text))
            _passing = null;
        _saidAt = now;
        _news.ToAll(new News { Notice = new Notice(title, text, Tone.Info) });
    }
}
