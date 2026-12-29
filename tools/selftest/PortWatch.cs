using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Multiplayer.Replications.InProcess;
using WormholeDrive.Game;

namespace WormholeDrive.SelfTest;

/// <summary>
/// Watches some ships of a test in both halves of the game at once, step by step: whether each is solid where it is seen, and whether a
/// player can use every port that works on the server. Each half is looked at on its own thread. In the end it judges by itself.
/// </summary>
internal sealed class PortWatch
{
    /// <summary>Metres: from here on a port can't be used any more.</summary>
    private const double Beside = 0.02;
    /// <summary>Steps: so often the ports are looked at, and so long one may work on the server alone (a second).</summary>
    private const int Every = 6, Late = 60;
    /// <summary>Steps a part may be beside its place: after a jump it can be found and put back in the next one only (PartsAfterJump).</summary>
    private const int Moment = 2;

    private readonly Bench _on;
    private readonly HashSet<Entity> _ships;
    private readonly object _both = new();
    private readonly Half _here = new(), _theirs = new();
    private readonly Dictionary<(Entity Ship, string Port), (int Steps, string Since)> _missing = new();
    private Dictionary<Entity, HashSet<string>> _works = new();
    private int _ports, _longest;
    private string _lost = "";
    private string? _failed;

    /// <summary>What is being watched now: set by a test, asked by each half of the game.</summary>
    private static PortWatch? _now;

    private PortWatch(Bench on, IEnumerable<Entity> ships) => (_on, _ships) = (on, [.. ships]);

    /// <summary>What is known of one half of the game.</summary>
    private sealed class Half
    {
        public PortLook? Eyes;
        public Session? World;
        public int Steps, Seen, Longest;
        public double Worst;
        public string When = "";
        /// <summary>For how many steps each ship has had a part beside its place.</summary>
        public readonly Dictionary<Entity, int> Off = new();
    }

    /// <summary>From now on these ships are watched, until it is judged.</summary>
    public static PortWatch Over(Bench on, params Entity[] ships) => _now = new PortWatch(on, ships);

    /// <summary>One more ship, such as what stands on a rotor.</summary>
    public void Add(Entity ship)
    {
        lock (_both)
            _ships.Add(ship);
    }

    /// <summary>To be called after every step of either half of the game, on its own thread.</summary>
    public static void AfterStep(Session half, bool server)
    {
        if (_now is not { _failed: null } watch)
            return;
        try
        {
            watch.Look(half, server);
        }
        catch (Exception ex)
        {
            watch._failed = ex.ToString();
        }
    }

    private void Look(Session half, bool server)
    {
        Half its = server ? _here : _theirs;
        if (its.World != half)
            (its.World, its.Eyes) = (half, new PortLook(half));
        bool ports = its.Steps++ % Every == 0 && its.Eyes!.Ready;
        var works = new Dictionary<Entity, HashSet<string>>();
        foreach ((Entity ship, Entity ours) in server ? Ours() : Theirs(half))
        {
            if (SolidParts.Of(ship) is not { } solid)
                continue;
            lock (_both)
            {
                its.Seen++;
                its.Worst = Math.Max(its.Worst, solid.Metres);
                int off = its.Off[ship] = solid.Metres > Beside ? its.Off.GetValueOrDefault(ship) + 1 : 0;
                if (off == 1 && its.Longest <= Moment)
                    its.When = $", since: {_on.StageName}";
                its.Longest = Math.Max(its.Longest, off);
            }
            if (ports)
                works[ours] = its.Eyes!.Usable(ship);
        }
        if (!ports)
            return;
        lock (_both)
            if (server)
                (_works, _ports) = (works, Math.Max(_ports, works.Values.Sum(w => w.Count)));
            else
                Compare(works);
    }

    private List<(Entity, Entity)> Ours()
    {
        lock (_both)
            return [.. _ships.Where(s => s.InWorld(_on.World)).Select(s => (s, s))];
    }

    /// <summary>The player's own copies of those ships, each with the server's.</summary>
    private List<(Entity, Entity)> Theirs(Session player)
    {
        var both = new List<(Entity, Entity)>();
        if (player.TryGet<IInProcessReplicationPairingProvider>() is { } pairs)
            foreach (Entity ship in player.GetEntitiesOfType<CubeGridComponent>())
                if (ship.InWorld(player) && Paired(pairs, ship) is { } ours)
                    lock (_both)
                        if (_ships.Contains(ours))
                            both.Add((ship, ours));
        return both;
    }

    /// <summary>The server's ship that a ship of the player's is. Null as well when it is taken out of the world in this very moment.</summary>
    private static Entity? Paired(IInProcessReplicationPairingProvider pairs, Entity ship)
    {
        try { return pairs.GetPairedObject(ship); }
        catch (Exception) when (ship.Gone()) { return null; }
    }

    private void Compare(Dictionary<Entity, HashSet<string>> theirs)
    {
        foreach ((Entity ship, HashSet<string> works) in _works)
            foreach (string port in works)
            {
                (Entity, string) one = (ship, port);
                if (theirs.TryGetValue(ship, out HashSet<string>? can) && can.Contains(port))
                    _missing.Remove(one);
                else
                {
                    var lost = _missing.GetValueOrDefault(one, (Steps: 0, Since: _on.StageName));
                    _missing[one] = lost = (lost.Steps + Every, lost.Since);
                    if (lost.Steps > _longest)
                        (_longest, _lost) = (lost.Steps, $"{port}, since: {lost.Since}");
                }
            }
        foreach ((Entity Ship, string Port) gone in _missing.Keys.Where(k => !_works.TryGetValue(k.Ship, out HashSet<string>? works) || !works.Contains(k.Port)).ToList())
            _missing.Remove(gone);
    }

    /// <summary>Says what came of it, and ends it.</summary>
    public void Judge()
    {
        _now = null;
        _on.Must(_failed == null, "its ports can be watched", _failed);
        lock (_both)
        {
            _on.Check(_here.Seen > 0 && _here.Longest <= Moment, "on the server every part of it is solid in its place", Told(_here));
            if (_theirs.World == null)
            {
                _on.Note("(Nobody plays in this world: what a player can use wasn't looked at.)");
                return;
            }
            _on.Check(_theirs.Seen > 0 && _theirs.Longest <= Moment, "every part of it is solid where the player sees it", Told(_theirs));
            _on.Check(_ports > 0 && _longest <= Late, "the player can use every port that works on the server", _ports == 0 ? "no port works on the server" : _longest == 0 ? $"{_ports} ports" : $"{_ports} ports; not for {_longest / 60.0:0.0} s: {_lost}");
        }
    }

    private static string Told(Half its) => its.Seen == 0 ? "it isn't there" : $"{100 * its.Worst:0.0} cm off at most{(its.Longest > 0 ? $", for {its.Longest} steps at a time" : "")}{its.When}, in {its.Seen} looks";
}
