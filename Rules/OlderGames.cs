namespace WormholeDrive.Rules;

/// <summary>
/// Tells which players have an older plugin. A game from 0.9.0 on says hello, with its version, as soon as the server has said what it
/// knows; one before that can't. Whoever hasn't said it after a while plays with an older one.
/// </summary>
public sealed class OlderGames(double wait = 30)
{
    private readonly Dictionary<long, double> _greeted = new();
    private readonly HashSet<long> _told = new();

    public void Greeted(long player, double now)
    {
        if (!_told.Contains(player))
            _greeted[player] = now;
    }

    public void SaidHello(long player) => _greeted.Remove(player);

    /// <summary>Whether a player is known to play with an older one.</summary>
    public bool Has(long player) => _told.Contains(player);

    /// <summary>Those whose time is up now, each once.</summary>
    public IReadOnlyList<long> Due(double now)
    {
        if (_greeted.Count == 0)
            return [];
        List<long> due = _greeted.Where(g => now - g.Value > wait).Select(g => g.Key).ToList();
        foreach (long player in due)
        {
            _greeted.Remove(player);
            _told.Add(player);
        }
        return due;
    }

    /// <summary>They have left: if they come back, perhaps with another version, it is looked at afresh.</summary>
    public void Forget(Func<long, bool> stillHere)
    {
        foreach (long gone in _greeted.Keys.Where(p => !stillHere(p)).ToList())
            _greeted.Remove(gone);
        _told.RemoveWhere(p => !stillHere(p));
    }
}
