using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Keen.Game2.Simulation.GameSystems.Progression;
using Keen.Game2.Simulation.GameSystems.Toolbars;
using Keen.Game2.Simulation.GameSystems.Toolbars.Targets;
using Keen.Game2.Simulation.RuntimeSystems.Saves;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.DCS.Definitions;
using Keen.VRage.DCS.ObjectBuilders;
using Keen.VRage.DCS.Serialization;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Serialization;
using Keen.VRage.Library.Serialization.Migrations;
using Keen.VRage.Library.Serialization.Serializers;
using Keen.VRage.Library.Utils;
using WormholeDrive.Rules;

namespace WormholeDrive.Game;

/// <summary>
/// Reads saves that name a block another one has taken the place of (<see cref="BlockSuccessors"/>) as if the new one had always stood there.
/// <para>It is the game's own way, with nothing patched: for every world, stored ship or blueprint it opens, the game makes one of each class
/// that derives from <see cref="DataMigrationBase"/>, in plugins too, and lets it change what was saved before anything is built of it. Its
/// own block replacements work the same way (EntityMigrations), but only in saves older than the replacement's game version; ours come with
/// the plugin's versions, so this one counts as newer than any save. After loading would be too late: the game has dropped the blocks it
/// doesn't know by then.</para>
/// With an empty list the game puts it aside at once and reads everything as it always did.
/// </summary>
public sealed partial class BlockSwap : DataMigrationBase
{
    private static readonly Version NewerThanAnySave = new(int.MaxValue, 0, 0, 0);

    /// <summary>What else names blocks in a save, besides the blocks themselves: hotbars, what players have unlocked, projections being placed.</summary>
    private static readonly HashSet<Type> Mentions =
    [
        typeof(ToolbarActionBlock), typeof(BlockGroupToolbarTile), typeof(BlockKindToolbarTile), typeof(BlockListToolbarTile),
        typeof(PlayerProgressionData), typeof(FactionProgressionData), typeof(BuildingInfoComponentObjectBuilder),
    ];

    private readonly ImmutableArray<MigrationInfo> _kinds, _blocks, _mentions;
    private readonly Dictionary<Guid, Guid> _known = [];
    private readonly Dictionary<Guid, SuccessorBlock> _successors = [];
    private readonly Dictionary<Guid, Rearranged> _rearranged = [];
    private readonly SwapNews _news = new();
    /// <summary>Which kinds of blocks the save has is read first: with none to replace, its blocks are read the fast way, as ever.</summary>
    private bool _none;

    private sealed record Rearranged(int[] Places, IReadOnlyList<(Guid Id, Type? Kind)> Parts);

    public BlockSwap()
    {
        _kinds = [new MigrationInfo(NewerThanAnySave, (ref dynamic read) => Kinds(read as GenericObject))];
        _blocks = [new MigrationInfo(NewerThanAnySave, (ref dynamic read) => Block(read as GenericObject))];
        _mentions = [new MigrationInfo(NewerThanAnySave, (ref dynamic read) => Mention(read as GenericObject))];
    }

    public override Version Version => BlockSuccessors.All.Count == 0 ? SerializationHelper.MinVersion : NewerThanAnySave;

    public override ImmutableArray<MigrationInfo> GetMigrations(Type type)
    {
        if (type == typeof(SessionComponentsSnapshot))
            _news.World = true;
        return type == typeof(EOBUpdateContext) ? _kinds
            : type == typeof(EntityObjectBuilderObjectBuilder) && !_none ? _blocks
            : Mentions.Contains(type) ? _mentions : [];
    }

    /// <summary>The save's list of the kinds of blocks in it, and which parts each has: what its blocks are read by.</summary>
    private void Kinds(GenericObject? save)
    {
        _none = true;
        if (save == null || !save.TryGetValue("Snapshots", out object? list) || list is not GenericDictionary<Guid, object> kinds)
            return;
        foreach (Guid old in BlockSuccessors.All.Keys)
        {
            if (!kinds.TryGetValue(old, out object? value) || value is not GenericObject kind || !Replaced(old, out SuccessorBlock? successor))
                continue;
            _none = false;
            (Guid Id, Type? Kind)[] saved = Parts(kind);
            Guid[] renamed = PartMatch.Renamed(saved, successor.Parts);
            saved = [.. saved.Select((part, i) => (renamed[i], part.Kind))];
            kinds.Remove(old);
            if (!kinds.TryGetValue(successor.Id, out object? there))
            {
                kind["Definition"] = successor.Id;
                kind["Components"] = Listed(renamed, kind["Components"]);
                kinds.Add(successor.Id, kind);
            }
            else if (Parts((GenericObject)there!) is var wanted && !wanted.SequenceEqual(saved))
                _rearranged[old] = new Rearranged(PartMatch.Places(saved, wanted), wanted); // the save has both: the old ones are put in the order of the new
        }
    }

    private void Block(GenericObject? block)
    {
        if (block == null || !block.TryGetValue("Definition", out object? id) || id is not Guid old || !Replaced(old, out SuccessorBlock? successor))
            return;
        block["Definition"] = successor.Id;
        if (block["ObjectBuilders"] is GenericList<object> parts)
        {
            foreach (GenericObject part in parts)
                Rename(part["Value"] as GenericObject, "DisplayName", successor);
            if (_rearranged.TryGetValue(old, out Rearranged? order))
                Rearrange(parts, order);
        }
        string was = block["DebugName"] as string ?? old.ToString();
        block["DebugName"] = successor.Name;
        _news.Replaced(was, successor.Name);
    }

    /// <summary>Everything in it that names an old block names the new one.</summary>
    private void Mention(GenericObject? place)
    {
        foreach (string name in place?.Keys.ToArray() ?? [])
            switch (place![name])
            {
                case Guid id when Now(id) is var now && now != id:
                    place[name] = now;
                    if (Replaced(id, out SuccessorBlock? successor))
                        Rename(place, "Label", successor);
                    break;
                case GenericList<EntityCompositeDefinition> kinds:
                    EntityCompositeDefinition?[] named = [.. ((System.Collections.IEnumerable)kinds).Cast<EntityCompositeDefinition?>()];
                    if (!named.Any(kind => kind != null && Now(kind.Guid) != kind.Guid))
                        break;
                    kinds.Clear();
                    foreach (EntityCompositeDefinition? kind in named.Select(Now).Distinct()) // (it may have the new one as well)
                        kinds.Add(kind);
                    break;
            }
    }

    private bool Replaced(Guid id, [NotNullWhen(true)] out SuccessorBlock? successor)
    {
        successor = null;
        return Now(id) is var now && now != id && _successors.TryGetValue(now, out successor);
    }

    /// <summary>What stands for it now; the ID itself if it isn't listed, or if its successor isn't in the content.</summary>
    private Guid Now(Guid id)
    {
        if (!BlockSuccessors.All.ContainsKey(id))
            return id;
        if (_known.TryGetValue(id, out Guid now))
            return now;
        now = BlockSuccessors.Of(id);
        if (now != id && SuccessorBlock.Find(now) is { } block)
            _successors[now] = block;
        else if (now != id && (!Singleton<DefinitionManager>.Instance.TryGetDefinition(now, out Definition? other) || other is EntityCompositeDefinition))
        {
            WormholePlugin.Say($"the block {id} was to be replaced by {now}, but that one isn't in the content: it is left as it is.");
            now = id;
        }
        return _known[id] = now;
    }

    private EntityCompositeDefinition? Now(EntityCompositeDefinition? kind) =>
        kind != null && Now(kind.Guid) is var now && now != kind.Guid && Singleton<DefinitionManager>.Instance.TryGetDefinition(now, out EntityCompositeDefinition? successor) ? successor : kind;

    private static (Guid Id, Type? Kind)[] Parts(GenericObject kind) =>
        [.. ((System.Collections.IEnumerable)kind["Components"]!).Cast<Guid>().Zip(((System.Collections.IEnumerable)kind["ObjectBuilders"]!).Cast<Type?>())];

    private static GenericList<Guid> Listed(Guid[] ids, object? like)
    {
        var list = new GenericList<Guid>((like as IGenericType)!.Type!);
        foreach (Guid id in ids)
            list.Add(id);
        return list;
    }

    private static void Rearrange(GenericList<object> parts, Rearranged order)
    {
        object?[] had = [.. ((System.Collections.IEnumerable)parts).Cast<object?>()];
        parts.Clear();
        for (int i = 0; i < order.Places.Length; i++)
            parts.Add(order.Places[i] >= 0 ? had[order.Places[i]] : new GenericObject(typeof(KeyedCollectionPair<Guid, object>))
            {
                ["Key"] = order.Parts[i].Id, ["Value"] = order.Parts[i].Kind is { } kind ? new GenericObject(kind) : null,
            });
    }

    /// <summary>A block nobody has named is called what its kind is called. The name a player gave it stays.</summary>
    private static void Rename(GenericObject? kept, string member, SuccessorBlock successor)
    {
        if (kept != null && kept.TryGetValue(member, out object? name) && name is GenericObject text && text.TryGetValue("RawText", out object? raw) && raw is string shown)
            text["RawText"] = KindName().Replace(shown, _ => successor.Shown);
    }

    /// <summary>How the game writes the name of a kind of block: the key of its text, and its size.</summary>
    [GeneratedRegex(@"\{Loc:[^{}]+\} \{BLOCK_SIZE:[0-9a-fA-F-]{36}\}")]
    private static partial Regex KindName();
}
