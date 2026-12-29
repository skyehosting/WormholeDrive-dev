using System.Text;
using System.Text.RegularExpressions;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.Utils;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.ObjectBuilders;
using Keen.VRage.DCS.Serialization;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Serialization;
using WormholeDrive.Game.Drive;

namespace WormholeDrive.SelfTest;

/// <summary>All that a save made now would keep of a generator, as the game writes it: cell, turn, paint, build state, name, rights, settings and charge, and whose it is.</summary>
internal static partial class SavedBlock
{
    public static string Of(Session world, WormholeDriveComponent drive) =>
        Text(Find(world, drive)) + $"\nowner {world.Get<OwnershipSessionComponent>().TryGetOwnerOf(drive.Entity)}";

    /// <summary>The same by its parts, for one that may have other parts afterwards: what each kind of part keeps.</summary>
    public static Dictionary<string, string> PartsOf(Session world, WormholeDriveComponent drive) =>
        Parts(Find(world, drive)).OfType<object>().ToDictionary(part => part.GetType().Name, Text);

    /// <summary>This generator in what the game makes ready to be saved.</summary>
    private static EntityObjectBuilder Find(Session world, WormholeDriveComponent drive)
    {
        EntityBundle bundle = (GridSerializationExtensions.SerializeGridToBundle(drive.Grid, null, world) ?? throw new StopTest("the game can't copy this grid")).Item1;
        return Blocks(bundle).First(b => Parts(b).OfType<WormholeDriveObjectBuilder>().Any(d => SavedName.Read(d.GateId).Id == drive.GateId));
    }

    private static string Text(object saved)
    {
        using var text = new MemoryStream();
        using (var context = new SerializationContext(text, "block", ServiceLocatorContext.Builder.Create([new BlobSetIndexer(), new EntityProxySerializationContext(), new EOBUpdateContext(), new DefinitionManagerDefinitionSerializationContext(Singleton<DefinitionManager>.Instance)])))
            SerializationHelper.Serialize(context, saved, SerializerFormat.Json);
        return Encoding.UTF8.GetString(text.ToArray());
    }

    private static List<EntityObjectBuilder> Blocks(EntityBundle bundle)
    {
        var all = new List<EntityObjectBuilder>();
        foreach (EntityObjectBuilder root in bundle.RootBuilders)
            foreach (EntityObjectBuilder child in root.OB<HierarchyComponent, HierarchyComponentObjectBuilder>().Children.Values)
                all.Add(child);
        return all;
    }

    private static List<object?> Parts(EntityObjectBuilder block)
    {
        var all = new List<object?>();
        foreach (object? part in block.ObjectBuilders.Values)
            all.Add(part);
        return all;
    }

    /// <summary>What must have come of it: the same, under the IDs of the blocks that were put in the place of others.</summary>
    public static string Today(string before)
    {
        foreach ((Guid old, Guid now) in BlockSuccessors.All)
            before = before.Replace(old.ToString(), now.ToString());
        return before;
    }

    /// <summary>The first lines that differ, for the log.</summary>
    public static string Differences(string before, string now)
    {
        string[] a = Lines(before), b = Lines(now);
        return string.Join("; ", a.Except(b).Take(6).Select(l => $"was {l.Trim()}").Concat(b.Except(a).Take(6).Select(l => $"is {l.Trim()}")));
    }

    private static string[] Lines(string text) => Ends().Split(text);

    [GeneratedRegex(@"[\n,{}\[\]]+")]
    private static partial Regex Ends();
}
