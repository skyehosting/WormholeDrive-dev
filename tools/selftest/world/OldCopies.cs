using System.Collections.Immutable;
using Keen.VRage.Core.Game.Systems;
using Keen.Game2.Client.GameSystems.Blueprints; using Keen.Game2.Simulation.RuntimeSystems.Serialization; using Keen.Game2.Simulation.Utils; using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Components; using Keen.VRage.Core.Game.Data; using Keen.VRage.Core.Game.Definitions; using Keen.VRage.DCS.Builders; using Keen.VRage.DCS.Components; using Keen.VRage.DCS.ObjectBuilders; using Keen.VRage.DCS.Serialization;
using Keen.VRage.Library.Definitions; using Keen.VRage.Library.Serialization; using Keen.VRage.Library.Utils; using Keen.VRage.Multiplayer.Data; using Keen.VRage.Multiplayer.Replications.InProcess;
using Done = Keen.VRage.Library.Threading.Task;

/// What leaves a world with a generator in it: the blueprint that a player saves of its ship (copies/<block>), and what a server's game sends a player of it (copies/<block>.vrb).
/// Both are read by whichever version the other one has, and nothing but the type itself brings what is older up to date there.
static class OldCopies {
  static readonly string[] Of = ["WormholeDrive", "WormholeDriveSmall", OldGate.Block];

  public static List<string> Write(Session session, string folder, List<Standing> all) {
    var strategy = new ReplicationStrategy([.. Singleton<DefinitionManager>.Instance.GetDefinitionsOfType<PrefabBindingDefinition>()], out _); string to = Path.Combine(folder, "copies"); Directory.CreateDirectory(to);
    foreach (string block in Of) {
      var grid = Standing.GridAt(session, One(all, block).At); var server = GridSerializationExtensions.SerializeGridToBundle(grid.Get<CubeGridComponent>(), null, session)!.Value.Item1;
      var player = new EntityBundle { Roots = server.Roots }; foreach (EntityObjectBuilder one in server.Builders) player.Add(strategy.GetClientObjectBuilder(one), EntityAllocator.AllocateStub());
      using (var file = File.Create(Path.Combine(to, block + ".vrb"))) using (var context = Context(file)) SerializationHelper.Serialize(context, in player, SerializerFormat.Binary);
      Directory.CreateDirectory(Path.Combine(to, block)); var writing = new EntityContainerSerializer<BlueprintMetadata>(new Folder(Path.Combine(to, block))).Serialize(server, null, null); Wait(() => writing.IsCompleted); writing.GetAwaiter().GetResult();
    }
    return [.. Directory.GetFiles(to, "*", SearchOption.AllDirectories)];
  }

  /// What is wrong with them, read by this version: nothing, if every drive in them has the settings it stood with.
  public static List<string> Wrong(string folder, List<Standing> old) {
    var wrong = new List<string>(); string from = Path.Combine(folder, "copies"); if (!Directory.Exists(from)) return wrong;
    foreach (string block in Of) foreach (var (what, read) in new (string, Func<EntityBundle>)[] { ("blueprint", () => Drawn(Path.Combine(from, block))), ("ship sent to a player", () => Sent(Path.Combine(from, block + ".vrb"))) })
      try {
        var drives = read().Builders.SelectMany(Below).SelectMany(b => b.ObjectBuilders.Cast<object>()).Where(o => o?.GetType().Name == "WormholeDriveObjectBuilder").ToList(); if (drives.Count != 1) { wrong.Add($"{what} of {block}: {drives.Count} drives in it"); continue; }
        var was = One(old, block).AsNow().Kept; var now = Standing.AsNow(Standing.Settings(drives[0])); foreach (var (setting, value) in was) if (now.GetValueOrDefault(setting) != value) wrong.Add($"{what} of {block}: {setting} was {value}, is {now.GetValueOrDefault(setting) ?? "gone"}");
        Console.WriteLine($"READ: {what} of {block}, {now["GateId"]}");
      } catch (Exception e) { while (e.InnerException != null) e = e.InnerException; wrong.Add($"{what} of {block} can't be read: {e.GetType().Name}: {e.Message.Split('\n')[0]}"); }
    return wrong;
  }

  static Standing One(List<Standing> all, string block) => all.First(s => s.Name == block && s.Kept["GateOpen"] == "False");
  static EntityBundle Drawn(string folder) { var reading = new EntityContainerDeserializer<BlueprintMetadata>(new Folder(folder), Singleton<DefinitionManager>.Instance.GetPostProcessor<DefaultPrefabsPostProcessor>()).Deserialize(); Wait(() => reading.IsCompleted); return reading.GetAwaiter().GetResult(); }
  static EntityBundle Sent(string file) { using var stream = File.OpenRead(file); using var context = Context(stream); return SerializationHelper.Deserialize<EntityBundle>(context, SerializerFormat.Binary); }
  static IEnumerable<EntityObjectBuilder> Below(EntityObjectBuilder of) => new[] { of }.Concat(of.ObjectBuilders.OfType<HierarchyComponentObjectBuilder>().Where(h => h.Children != null).SelectMany(h => h.Children.Values.ToArray()).SelectMany(Below));
  static void Wait(Func<bool> done) { for (int i = 0; !done(); i++) { if (i > 10_000) throw new TimeoutException("the game's own files"); Thread.Sleep(1); } }

  /// As SE2 Online packs what it sends (EngineCodec.SerializeBundle).
  static SerializationContext Context(Stream s) => new(s, "bundle.vrb", new Numbers(), new DefinitionManagerDefinitionSerializationContext(Singleton<DefinitionManager>.Instance));
  sealed class Numbers : CustomSerializationContext, IEntityProxySerializationContext {
    public override ImmutableArray<Type> Keys => [GetType(), typeof(IEntityProxySerializationContext)];
    public Entity GetEntity(int entityId) => EntityAllocator.AllocateStub();
    public int GetEntityId(Entity entity) => 1;
  }

  /// A blueprint's folder, for the game's own classes that write and read one.
  sealed class Folder(string folder) : IEntityContainerAdapter<BlueprintMetadata> {
    public string Id => folder;
    public BlueprintMetadata Meta { get { object meta = new BlueprintMetadata(); var now = VersionExt.FromAssembly(typeof(Blueprint).Assembly); typeof(BlueprintMetadata).GetProperty("GameVersion").SetValue(meta, now.Version); typeof(BlueprintMetadata).GetProperty("GameBuildNumber").SetValue(meta, now.BuildNumber); return (BlueprintMetadata)meta; } }
    public Keen.VRage.Library.Threading.Task<Stream> TryOpenReadStream(string file) => Done.FromResult<Stream>(File.Exists(Path.Combine(folder, file)) ? File.OpenRead(Path.Combine(folder, file)) : null);
    public Keen.VRage.Library.Threading.Task<Stream> OpenWriteStream(string file) => Done.FromResult<Stream>(File.Create(Path.Combine(folder, file)));
    public Done StoreBlobs(BlobSetIndexer index, IDataOffloadingSnapshot data) => default;
    public Done ExportBlobs(BlobSetIndexer index, IStreamedOutBlobs data) => default;
    public Done DeleteUnrelatedBlobs(BlobSetIndexer index, IStreamedOutBlobs data = null) => default;
    public Done DeleteFileIfPresent(string file) => default;
    public void Dispose() { }
  }
}
