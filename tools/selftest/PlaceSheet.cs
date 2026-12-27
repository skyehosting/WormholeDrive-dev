using System.Reflection;
using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Multiplayer;
using WormholeDrive.Game.Drive;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>
/// "Known Signatures" in a drive's panel, as whoever stands by has it open: the same rows the server sends them, put under the same headings
/// their game puts them under. Its buttons are pressed as that player, through the same checks as over the network.
/// </summary>
internal sealed class PlaceSheet
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T Part<T>(object of, string field) =>
        (T)(of.GetType().GetField(field, Any)?.GetValue(of) ?? throw new StopTest($"{of.GetType().Name}'s {field} has another name now"));

    private readonly WormholeDriveComponent _drive;
    private readonly Backstage _behind;
    /// <summary>Wormholes of the tests before: their traces stay in the list for half an hour, under the same names.</summary>
    private readonly HashSet<string> _old = [];

    public PlaceSheet(Bench on, WormholeDriveComponent drive)
    {
        (_drive, _behind, Who) = (drive, new Backstage(on.World), Reader(on));
        _old = [.. Rows.Where(r => r.Heard != null).Select(r => r.Id)];
    }

    private Places Places => _behind.Places;

    /// <summary>Whoever stands by, as the server knows them when they press a button.</summary>
    public Asker Who { get; }

    private static Asker Reader(Bench on)
    {
        var people = on.World.Get<IdentitiesSessionComponent>();
        return new Asker(people.TryGetClientFromEntity(on.Engineer.Body) ?? default, on.Engineer.Identity, "self-test");
    }

    /// <summary>What the server has in the book for them.</summary>
    public PlaceBook Book => Part<PlaceBook>(Places, "_book");

    public IReadOnlyList<PlaceRow> Rows => For(Who.Key);

    /// <summary>The rows somebody else would read here.</summary>
    public IReadOnlyList<PlaceRow> For(string player)
    {
        Vector3D at = _drive.Entity.Data.GetWorldTransform().Position;
        WormholeConfig rules = Backstage.RulesFor(_drive);
        IReadOnlyList<PlaceRow> all = Part<PlaceRows>(Part<object>(Places, "_lists"), "<rows>P").For(player, _drive.GateId, TransitLanes.LaneAt(at) >= 0 ? null : at, !GateLinks.OnStation(_drive) && rules.JumpToPlaces, rules, _behind.Planets, out _, Discoveries.HasAntenna(_drive));
        return [.. all.Where(r => !_old.Contains(r.Id))];
    }

    /// <summary>The list as it stands in the panel, headings and all.</summary>
    public IReadOnlyList<PlaceLine> Lines => PlaceOrder.Lines(Rows, picks: true, PlaceTexts.NoWormholes, PlaceTexts.NoGps);

    /// <summary>What stands under a heading. Null: the heading isn't there.</summary>
    public IReadOnlyList<PlaceLine>? Under(string heading)
    {
        IReadOnlyList<PlaceLine> lines = Lines;
        int at = lines.TakeWhile(l => l.Heading != heading).Count();
        return at == lines.Count ? null : [.. lines.Skip(at + 1).TakeWhile(l => l.Heading.Length == 0)];
    }

    public int Count(string heading, string name) => Under(heading)?.Count(l => l.Row?.Name.Contains(name, StringComparison.OrdinalIgnoreCase) == true) ?? 0;

    /// <summary>The list in one line, for the log.</summary>
    public string Text(string? heading = null) =>
        string.Join(" / ", (heading == null ? Lines : Under(heading) ?? []).Select(l => l.Heading.Length > 0 ? $"[{l.Heading}]" : l.Row is { } row ? $"{row.Name}: {row.Sub}{(row.Why == null ? "" : $", {row.Why}")}{(row.Star ? " *" : "")}" : l.Note)) is { Length: > 0 } text ? text : "nothing";

    /// <summary>"Who can find this gate", as whoever stands by reads it in a station drive's panel; null: it isn't shown to them.</summary>
    public GateFinds? Finds(WormholeDriveComponent station) => (Part<Func<Asker, WormholeDriveComponent, GateFinds?>>(Part<object>(Places, "_lists"), "<Finds>k__BackingField"))(Who, station);

    /// <summary>What another player may read of a station's gate once they have seen it; null: they aren't told of it.</summary>
    public string? ReadBy(string player, WormholeDriveComponent station)
    {
        GateSights sights = Part<GateSights>(Places, "_sights");
        string id = sights.Gates.IdOf(station.GateId) ?? throw new StopTest("the server has no mark for this gate");
        return sights.MayKnow(player, id) ? sights.NameFor(player, id) : null;
    }

    /// <summary>What the drive is set to.</summary>
    public string? Goal => Part<PlaceRows>(Part<object>(Places, "_lists"), "<rows>P").Goal(_drive.GateId);

    /// <summary>Presses a button of the list, or whatever else the panel asks the server for.</summary>
    public void Press(string what, string? id = null, string? name = null) => _behind.AskAs(Who, _drive, new Request(what) { Id = id, Name = name });
}
