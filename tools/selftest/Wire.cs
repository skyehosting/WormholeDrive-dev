using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Serialization;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Serialization;

namespace WormholeDrive.SelfTest;

/// <summary>What a player builds goes to a server as bytes, by the game's own serializer. Unlike in a save nothing in them says how the sender's blocks are made.</summary>
internal static class Wire
{
    public static EntityBundle Sent(EntityBundle blocks)
    {
        using var bytes = new MemoryStream();
        using (SerializationContext to = Context(bytes))
            SerializationHelper.Serialize(to, blocks, SerializerFormat.Binary);
        using var there = new MemoryStream(bytes.ToArray());
        using SerializationContext from = Context(there);
        return SerializationHelper.Deserialize<EntityBundle>(from, SerializerFormat.Binary)!;
    }

    private static SerializationContext Context(Stream bytes) => new(bytes, "wire", ServiceLocatorContext.Builder.Create(
        [new BlobSetIndexer(), new EntityProxySerializationContext(), new DefinitionManagerDefinitionSerializationContext(Singleton<DefinitionManager>.Instance)]));
}
