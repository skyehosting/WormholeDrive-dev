using System.Reflection;
using Keen.Game2.Client.GameSystems.Blueprints;
using Keen.Game2.Simulation.RuntimeSystems.Serialization;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Definitions;
using Keen.VRage.DCS.Builders;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Serialization;
using WormholeDrive.Game;
using Task = Keen.VRage.Library.Threading.Task;

namespace WormholeDrive.SelfTest;

/// <summary>A blueprint in a folder, written and read by the game's own classes for it (BlueprintWriter and Blueprint use the same two).</summary>
internal sealed class BlueprintFile(string folder) : IEntityContainerAdapter<BlueprintMetadata>
{
    public string Id => folder;

    /// <summary>Of this version of the game, as the one that is saved says.</summary>
    public BlueprintMetadata Meta
    {
        get
        {
            object meta = new BlueprintMetadata();
            VersionExt now = VersionExt.FromAssembly(typeof(Blueprint).Assembly);
            typeof(BlueprintMetadata).GetProperty("GameVersion")!.SetValue(meta, now.Version);
            typeof(BlueprintMetadata).GetProperty("GameBuildNumber")!.SetValue(meta, now.BuildNumber);
            return (BlueprintMetadata)meta;
        }
    }

    public Keen.VRage.Library.Threading.Task<bool> Write(EntityBundle bundle)
    {
        Directory.CreateDirectory(folder);
        return Written(new EntityContainerSerializer<BlueprintMetadata>(this));

        async Keen.VRage.Library.Threading.Task<bool> Written(EntityContainerSerializer<BlueprintMetadata> to)
        {
            await to.Serialize(bundle, null, null);
            return true;
        }
    }

    public Keen.VRage.Library.Threading.Task<EntityBundle> Read() =>
        new EntityContainerDeserializer<BlueprintMetadata>(this, Singleton<DefinitionManager>.Instance.GetPostProcessor<DefaultPrefabsPostProcessor>()).Deserialize();

    public Keen.VRage.Library.Threading.Task<Stream?> TryOpenReadStream(string file) => Task.FromResult<Stream?>(File.Exists(Path.Combine(folder, file)) ? File.OpenRead(Path.Combine(folder, file)) : null);
    public Keen.VRage.Library.Threading.Task<Stream> OpenWriteStream(string file) => Task.FromResult<Stream>(File.Create(Path.Combine(folder, file)));
    public Task StoreBlobs(BlobSetIndexer index, IDataOffloadingSnapshot data) => default;
    public Task ExportBlobs(BlobSetIndexer index, IStreamedOutBlobs data) => default;
    public Task DeleteUnrelatedBlobs(BlobSetIndexer index, IStreamedOutBlobs? data = null) => default;
    public Task DeleteFileIfPresent(string file) => default;
    public void Dispose() { }
}
