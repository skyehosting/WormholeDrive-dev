using Keen.Game2.Simulation.GameSystems.Factions;
using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Multiplayer;
using SE2Core;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Signatures in the running world: tells the <see cref="SignatureWatch"/> what opens and who comes out, asks the drives who notices it,
/// and hands on to each player's game what is theirs to know. It only looks: whatever fails in here is written down, and the
/// wormhole opens all the same.
/// </summary>
internal sealed class Signatures
{
    private readonly Session _session;
    private readonly Func<WormholeConfig> _config;
    private readonly WhoIsWhere _people;
    private readonly Requests _requests;
    private readonly ServerNews _news;
    private readonly SignatureWatch _watch;
    private readonly Ears<WormholeDriveComponent> _ears = new();
    private readonly Dictionary<WormholeDriveComponent, (bool Works, double At)> _antennas = new();
    private readonly Dictionary<string, ClientId> _here = new();
    private readonly Dictionary<string, IdentityId> _identities = new();
    private readonly HashSet<string> _failed = new();
    private double _now, _passedAt = double.NaN;

    public required Func<IReadOnlyList<WormholeDriveComponent>> Drives { get; init; }
    public required Func<IReadOnlyList<Wormhole>> Holes { get; init; }

    /// <summary>Signatures as players have them, for their lists.</summary>
    public SignatureWatch Watch => _watch;
    /// <summary>A player's list of signatures has changed.</summary>
    public event Action<Asker>? Changed;

    public Signatures(Session session, SignatureShelf shelf, Func<WormholeConfig> config, WhoIsWhere people, Requests requests, ServerNews news)
    {
        (_session, _config, _people, _requests, _news) = (session, config, people, requests, news);
        _watch = new SignatureWatch(shelf, config, Together);
        _watch.Listen += opening => _ears.Ask(opening, Drives!());
        _watch.Show += (player, mark) =>
        {
            if (_here.TryGetValue(player, out ClientId client))
                _news.To(client, new News { Signature = mark });
        };
        requests.On(ServerWords.Help, Help);
    }

    /// <summary>A ship's wormhole stands: its entrance is opening, its exit has its place.</summary>
    public void Stood(Wormhole hole) => Safely("an entrance", () =>
    {
        if (hole.Drive is not { } drive || hole.Mouths is not [{ } entrance, { } exit])
            return;
        _watch.Entrance(entrance.Id, WhoseOf(drive), entrance.Door.Centre, 2 * entrance.Cycle.Radius, exit.Id, exit.Door.Centre, Aboard(drive));
    });

    /// <summary>An exit begins to open. (One without an entrance lets out who was dropped out of a tunnel: nobody notices that.)</summary>
    public void ExitOpens(Mouth exit) => Safely("an exit", () =>
    {
        Wormhole hole = exit.Hole;
        if (hole.Mouths.Count != 2 || hole.DarkSeconds == null && (hole.OwnersGate || hole.Owners.Count == 0))
            return; // (behind a gate, or from a save that doesn't say whose it is)
        _watch.Exit(exit.Id, hole.DarkSeconds != null ? null : hole.Drive is { } drive ? WhoseOf(drive) : WhoseOf(hole.Owners[0]), exit.Door.Centre, 2 * exit.Cycle.Radius);
    });

    /// <summary>Two stations are linked by their players, now and not before the world was loaded.</summary>
    public void Linked(Wormhole gate) => Safely("a gate", () =>
    {
        _watch.Gate(gate.Mouths[0].Id, WhoseOf(gate.Drive!), gate.Mouths[0].Door.Centre, 2 * gate.Mouths[0].Cycle.Radius);
        _watch.Gate(gate.Mouths[1].Id, WhoseOf(gate.Partner!), gate.Mouths[1].Door.Centre, 2 * gate.Mouths[1].Cycle.Radius);
    });

    /// <summary>A tunnel a save caught people in stands again.</summary>
    public void Again(Wormhole hole) => Safely("a saved tunnel", () =>
    {
        if (hole.DarkSeconds != null || hole.Owners.Count > 0 && !hole.OwnersGate)
            _watch.Again(hole.Mouths[0].Id, hole.Mouths[0].Door.Centre, hole.Mouths[1].Id, hole.Mouths[1].Door.Centre, hole.DarkSeconds != null ? null : hole.Owners[0]);
    });

    /// <summary>Somebody is out of a tunnel: at its exit, or before it.</summary>
    public void Out(Trip trip, Vector3D at) => Safely("a trip's end", () =>
    {
        if (!trip.Early && trip.ExitMouth is { } exit)
            _watch.CameOut(exit.Id, exit.Door.Centre);
        List<(string Key, string Name)> party = trip.Group.People.Where(p => !p.Gone() && KeyOf(p) != null).DistinctBy(KeyOf).Select(p => (KeyOf(p)!, NameOf(p))).ToList();
        if (trip.Hole is { } hole)
            _watch.Rode(party.Select(p => p.Key), hole.Mouths.Select(EndOf).ToArray());
        else if (trip.Drop is { } saved)
            _watch.RodeSaved(party.Select(p => p.Key), saved.From, saved.To);
        if (trip.Drop == null)
            return;
        List<string> crew = trip.Hole is { } shut ? Drives().Where(d => shut.Owners.Contains(d.GateId) && !d.Entity.Gone()).SelectMany(Aboard).Distinct().ToList() : [];
        _watch.DroppedOut(trip.Hole?.Id ?? -1 - trip.Lane, party, at, crew);
    });

    public void Tick(double now)
    {
        _now = now;
        foreach ((OpeningMark opening, WormholeDriveComponent drive) in _ears.Turn())
            if (!drive.Entity.Gone() && Ear.Hears(drive.Working, Reach(drive), At(drive), opening.At, () => Antenna(drive)))
                _watch.Noticed(opening, Aboard(drive));
        if (double.IsNaN(_passedAt) || now < _passedAt)
            _passedAt = now;
        else if (now - _passedAt >= 1)
        {
            FindPlayers();
            double seconds = now - _passedAt;
            _passedAt = now;
            _watch.Pass(seconds, _here.Keys.ToHashSet(), Holes().SelectMany(h => h.Mouths).Select(m => m.Id).ToHashSet());
            if (_antennas.Count > 0)
                foreach (WormholeDriveComponent gone in _antennas.Keys.Where(d => d.Entity.Gone()).ToList())
                    _antennas.Remove(gone);
        }
    }

    /// <summary>Brings the times up to this moment: the world is being saved.</summary>
    public void Settle() => _watch.Age(_here.Keys.ToHashSet());

    /// <summary>Somebody has come into the game: what still shows for them.</summary>
    public void Greet(ClientId client)
    {
        FindPlayers();
        if (_requests.WhoIs(client) is { } who)
            foreach (SignatureNews mark in _watch.Marks(who.Key))
                _news.To(client, new News { Signature = mark });
    }

    /// <summary>How far a drive notices openings: as far as it opens them itself. A station drive that isn't on a station opens none.</summary>
    public double Reach(WormholeDriveComponent drive)
    {
        bool station = GateLinks.OnStation(drive);
        WormholeConfig rules = _config();
        return drive.Size == DriveSize.Station ? station ? rules.StationMaxKm : 0 : rules.For(drive.Size).ShipMaxKm;
    }

    /// <summary>Whether an antenna works aboard, looked up once a second at most.</summary>
    public bool Antenna(WormholeDriveComponent drive)
    {
        if (!_antennas.TryGetValue(drive, out var known) || _now - known.At > 1 || _now < known.At)
            _antennas[drive] = known = (Discoveries.HasAntenna(drive), _now);
        return known.Works;
    }

    private void Help(Asker? asker, WormholeDriveComponent drive, Request request)
    {
        if (asker == null)
            return; // (a hotbar doesn't say who is in need)
        string text;
        bool good = true;
        if (request.Id == "back")
        {
            if (!_watch.NoHelp(asker.Key))
                return;
            text = SignatureTexts.HelpBack;
        }
        else if (_people.All(_now).FirstOrDefault(p => p.Client.Equals(asker.Client))?.At is not { } here)
            return;
        else
        {
            string? why = _watch.Help(asker.Key, asker.Name, here);
            (good, text) = (why == null, why ?? SignatureTexts.HelpCalled);
            if (good)
                Log.Write($"{asker.Name} calls for help at ({here.X:0}, {here.Y:0}, {here.Z:0}).");
        }
        _news.To(asker.Client, new News { Notice = new Notice("Wormhole", text, good ? Tone.Info : Tone.Refused) });
        Changed?.Invoke(asker);
    }

    /// <summary>Everybody aboard a drive's ship or station, whoever has left the game there too.</summary>
    private List<string> Aboard(WormholeDriveComponent drive) => _people.BodiesAboard(drive.Grid, _now).Select(KeyOf).OfType<string>().Distinct().ToList();

    private TunnelEnd? EndOf(Mouth mouth)
    {
        Wormhole hole = mouth.Hole;
        // (Through the back of an opening: that has the number of its front, by which it is known already, or it is the server's own.)
        if (mouth.Dark)
            return Holes().SelectMany(h => h.Mouths.Select(m => (Hole: h, Mouth: m))).FirstOrDefault(m => !m.Mouth.Dark && m.Mouth.Id == mouth.Id) is { Mouth: { } front } ? EndOf(front) : null;
        if (hole.Standing || hole.DarkSeconds != null && (mouth.Waiting || mouth.Kind == MouthKind.Entrance) || hole.DarkSeconds == null && hole.Owners.Count == 0)
            return null;
        bool first = mouth == hole.Mouths[0], gate = mouth.Kind == MouthKind.Gate || hole.OwnersGate;
        Whose whose = hole.DarkSeconds != null ? new Whose($"dark {mouth.Id}", "", "") : WhoseOf(gate ? Nearest(hole.Owners, mouth.Door.Centre) : hole.Owners[0]);
        return new TunnelEnd(mouth.Id, gate && hole.DarkSeconds == null ? SignatureEnd.Gate : first ? SignatureEnd.In : SignatureEnd.Out, whose, mouth.Door.Centre, 2 * mouth.Cycle.Radius);
    }

    /// <summary>Which of a gate's two drives stands at one end of it.</summary>
    private string Nearest(IReadOnlyList<string> owners, Vector3D end) =>
        Drives().Where(d => owners.Contains(d.GateId) && !d.Entity.Gone()).MinBy(d => (At(d) - end).LengthSquared())?.GateId ?? owners[0];

    private Whose WhoseOf(string gateId) => Drives().FirstOrDefault(d => d.GateId == gateId && !d.Entity.Gone()) is { } drive ? WhoseOf(drive) : new Whose(gateId, "", "");

    private Whose WhoseOf(WormholeDriveComponent drive) => new(drive.GateId, OwnerOf(drive.Grid.Entity) is { } owner ? Key(owner) : "", PlaceBook.Clean(drive.Grid.DisplayName.EvaluateText()));

    /// <summary>The player a body or a ship belongs to; null: nobody, or no player.</summary>
    private IdentityId? OwnerOf(Entity thing) =>
        thing.TryGet<OwnershipComponent>() is { } owned && owned.Owner != default && _session.Get<IdentitiesSessionComponent>().IsPlayerIdentity(owned.Owner) ? owned.Owner : null;

    private string? KeyOf(Entity body) => OwnerOf(body) is { } owner ? Key(owner) : null;
    private string NameOf(Entity body) => (OwnerOf(body) is { } owner ? _requests.NameOf(owner) : null) ?? "Somebody";
    private static string Key(IdentityId identity) => ((long)identity).ToString(System.Globalization.CultureInfo.InvariantCulture);
    private static Vector3D At(WormholeDriveComponent drive) => drive.Entity.Data.GetWorldTransform().Position;

    private bool Together(string a, string b)
    {
        if (a == b)
            return true;
        try
        {
            if (!_identities.ContainsKey(a) || !_identities.ContainsKey(b))
                foreach (IdentityId player in _session.Get<IdentitiesSessionComponent>().GetPlayerIdentityIds())
                    _identities[Key(player)] = player;
            return _identities.TryGetValue(a, out IdentityId one) && _identities.TryGetValue(b, out IdentityId other) && _session.Get<IFactions>().InSameFaction(one, other);
        }
        catch (Exception ex)
        {
            Note("factions", ex);
            return false; // (then they read a code, as strangers do)
        }
    }

    private void FindPlayers()
    {
        _here.Clear();
        foreach (ClientId client in _session.Get<IdentitiesSessionComponent>().GetClientIds())
            if (_requests.WhoIs(client) is { } who)
                _here[who.Key] = client;
    }

    private void Safely(string what, Action does)
    {
        try
        {
            does();
        }
        catch (Exception ex)
        {
            Note(what, ex);
        }
    }

    private void Note(string what, Exception ex)
    {
        if (_failed.Add(what))
            Log.Write($"Signatures: {what} couldn't be noticed: {ex}");
    }
}
