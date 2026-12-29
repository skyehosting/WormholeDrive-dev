using Keen.VRage.Core.Game.Components;
using Keen.VRage.DCS.Components;
using Keen.Game2.Simulation.GameSystems.Player;
using System.Diagnostics; using System.Net; using System.Runtime.CompilerServices; using System.Runtime.Loader;
using Keen.VRage.Core; using Keen.VRage.Core.EngineComponents; using Keen.VRage.Core.Extensions; using Keen.VRage.Core.Project; using Keen.VRage.Core.Plugins; using Keen.VRage.Core.Platform.CrashReporting;
using Keen.VRage.Library.Definitions; using Keen.VRage.Library.Utils; using Keen.VRage.Library.Diagnostics; using Keen.VRage.Library.Reflection;
using Keen.VRage.DCS.Builders; using Keen.VRage.DCS.Components; using Keen.VRage.Physics.Extensions; using Keen.VRage.Physics.Havok; using Keen.VRage.Platform.Windows;
using Keen.Game2.Simulation.RuntimeSystems.CoreScenes; using Keen.Game2.Simulation.RuntimeSystems.GameData; using Keen.Game2.Simulation.RuntimeSystems.Serialization;
using Keen.Game2.Game.GameComponents; using Keen.Game2.Game.SessionComponents;
using Keen.VRage.Core.Game.Systems;

sealed class Host : VRageCore {
  public Host(in CoreSettings s, string[] a) : base(in s, a) { }
  public EngineBuilder NewBuilder() => CreateEngineBuilder();
}

static class TestWorld {
  static readonly Stopwatch Since = Stopwatch.StartNew();
  static void Say(string s) { Console.WriteLine($"[{Since.Elapsed.TotalSeconds,6:0.0}] {s}"); Console.Out.Flush(); }

  [MethodImpl(MethodImplOptions.NoInlining)]
  public static int Run(string[] a) {
    string data = a[0], dll = Path.GetFullPath(a[1]); double most = double.Parse(a[2]);
    string before = Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_BEFORE") is { Length: > 0 } others ? others + ";" : ""; // (plugins a player has in their list before ours)
    string[] args = ["-nosplash", "-localDedicatedServer", "-allowMultiple", "-appData:" + data, "-plugins:" + before + dll];
    Singleton<MetadataManager>.Instance.PushContext(AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(Entry.G, "SpaceEngineers2.dll")));
    Singleton<MetadataManager>.Instance.PushContext(typeof(TestWorld).Assembly);
    var settings = new CoreSettings { ApplicationName = "WormholeTestWorld", PlatformFactory = new VRageWindows(), SingleInstance = false, ShowMessageBoxOnCrash = false, CustomUserDataPath = data };
    var host = new Host(in settings, args); var plugins = new PluginHost(args); GameCoreScene scene;
    KeepLogsHere(Path.Combine(data, "WormholeDrive"));
    using (EngineBuilder engine = host.NewBuilder()) {
      scene = new GameCoreScene(new GameCoreSerializer(engine)); engine.EntitySerializer = scene.Serializer; engine.SceneBuilder.UserObject = scene;
      engine.AddService(VersionExt.FromAssembly(typeof(WorldSessionComponent).Assembly));
      var projects = new List<VRageProject> { LocalProjectLocator.GetProject(new FileInfo(Path.Combine(Entry.G, @"..\GameData\Vanilla\Vanilla.vrgproj"))) };
      plugins.InvokeOnBeforeProjectsLoaded(projects); OnlineParts.Install(); LateState.Install(); LateOrder.Install(); Somebody.Install();
      var where = new LocalProjectLocator(); projects.ForEach(where.CacheProjectPaths);
      Parts.Add(engine, projects, where, args);
      plugins.InvokeOnBeforeEngineInstantiated(engine);
      engine.EntityBuilder.OnEntityAllocatedCallback += plugins.PostEngineInit;
    }
    Say("engine up");
    // (Where something was thrown: what comes out of the world's step has lost it.)
    if (Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_THROWN") is { Length: > 0 } kind)
      AppDomain.CurrentDomain.FirstChanceException += (_, e) => { if (e.Exception.GetType().Name == kind) Say($"THROWN {e.Exception.Message}\n{new StackTrace(1, false)}"); };
    Parts.AddCore(scene);
    Say("core up");
    Entity server = Wait(host, Parts.Start(scene, a.Length > 3 ? a[3] : null), 300, "the world to load");
    var world = server.Get<WorldSessionComponent>(); Session session = world.OwnedSession; session.Get<GameModeSessionComponent>().CreativeGlobal = Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_CREATIVE") == "1"; Say("world up: " + session);
    var stations = new Discovered(session);
    PlayerScreen screen = PlayerSide.Wanted ? new PlayerScreen(session, scene.GameClient.Get<WorldSessionComponent>().OwnedSession) : null; var theirClock = PlayerSide.Wanted ? scene.GameClient.Get<Clock>() : null;
    if (screen != null) { Say("the player's half is up"); PlayerSide.Check("world up"); }
    Action<int> probe = null; // (something else that looks on, step by step: a dll of its own with a PortProbe(server's session, player's session, where to write))
    if (Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_PROBE") is { Length: > 0 } looker) {
      var its = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(looker)).GetType("PortProbe", true); probe = its.GetMethod("Look")!.CreateDelegate<Action<int>>(Activator.CreateInstance(its, session, screen?.Player, Path.Combine(data, "probe.txt")));
    }
    Hosting hosting = screen != null ? Hosting.Start(screen.Player) : null;
    using var beside = Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_PLAYER") == "3" ? new BesideThread(session) : null;
    var old = OldWorld.Asked(session, world, Path.Combine(data, "WormholeDrive"));
    int wobble = int.TryParse(Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_WOBBLE"), out int ms) ? ms : 0; var chance = new Random(7);
    var clock = server.Get<Clock>(); int ticks = (int)(most * 60); var real = Stopwatch.StartNew();
    for (int i = 0; i < ticks; i++) {
      host.UpdateQueue.ProcessQueue(); world.Pause.SetPaused(false);
      if (old != null && old.Done(i)) break;
      if (screen != null) scene.GameClient.Get<WorldSessionComponent>().Pause.SetPaused(false);
      if (beside != null) { beside.Start(); for (var held = (From: Stopwatch.GetTimestamp(), For: chance.NextDouble() * wobble); Stopwatch.GetElapsedTime(held.From).TotalMilliseconds < held.For;) Thread.SpinWait(50); } // (drawing keeps the player's half back, now more, now less)
      if (screen != null) { hosting?.Step(screen.Ships); screen.Player.Update(true); theirClock.Step(); }
      if (beside != null) beside.Finish(); else session.Update(true);
      clock.Step(); screen?.Look(i); probe?.Invoke(i);
      if (i == 300) Say(HowSaved(session));
      stations.TellAll(); Saves.Look(world, Path.Combine(data, "WormholeDrive", "world.save"));
      if (i % 600 == 0) Say($"tick {i}, {real.Elapsed.TotalSeconds:0.0} s");
      if (File.Exists(Path.Combine(data, "WormholeDrive", "selftest.done"))) { Say("the self-test says it is done, " + HowSaved(session)); break; }
    }
    Log.Default?.Flush(); plugins.Dispose(); return old?.Exit ?? 0;
  }

  /// What a save made at this moment would say, held against how the world is: the self-test puts a creative world into survival only while it runs.
  static string HowSaved(Session session) {
    var kept = new EntityBundle(); session.EntitySerializer.Serialize(session.SessionComponents, kept, (entity, _) => entity == session.SessionComponents);
    var mode = kept.Builders.SelectMany(b => b.ObjectBuilders.Cast<object?>()).Select(o => o is KeyValuePair<Guid, object?> pair ? pair.Value : o).OfType<GameModeObjectBuilder>().First();
    return $"creative now: {session.Get<GameModeSessionComponent>().CreativeGlobal}, in a save made now: {mode.CreativeGlobal}";
  }

  /// The plugin's log always goes to the player's own folder; a trial on this PC must not leave anything there.
  static void KeepLogsHere(string folder) {
    foreach (var plugin in AppDomain.CurrentDomain.GetAssemblies().Where(x => x.GetName().Name == "WormholeDrive"))
      plugin.GetType("SE2Core.Log")!.GetProperty("Path")!.GetSetMethod(true)!.Invoke(null, [Path.Combine(folder, "plugin.log")]);
  }

  static T Wait<T>(Host host, Keen.VRage.Library.Threading.Task<T> task, double seconds, string what) {
    var watch = Stopwatch.StartNew();
    while (!task.IsCompleted) { host.UpdateQueue.ProcessQueue(); Thread.Sleep(2); if (watch.Elapsed.TotalSeconds > seconds) throw new TimeoutException(what); }
    return task.GetAwaiter().GetResult();
  }
}
