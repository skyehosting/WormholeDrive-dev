using Keen.Game2.Game.EngineComponents; using Keen.Game2.Game.Helpers; using Keen.Game2.Game.Networking; using Keen.Game2.Game.RuntimeSystems.GameSessions; using Keen.Game2.Game.SessionComponents; using Keen.VRage.Core.Services.Data; using Keen.VRage.Core.Services.Networking; using Keen.Game2.Simulation; using Keen.Game2.Simulation.GameSystems.Physicss; using Keen.Game2.Simulation.GameSystems.ProceduralGeneration; using Keen.Game2.Simulation.GameSystems.Water; using Keen.Game2.Simulation.RuntimeSystems; using Keen.Game2.Simulation.RuntimeSystems.CoreConfigurations; using Keen.Game2.Simulation.RuntimeSystems.CoreScenes; using Keen.Game2.Simulation.RuntimeSystems.GameData; using Keen.Game2.Simulation.RuntimeSystems.Serialization; using Keen.Game2.Simulation.Scripting; using Keen.VRage.AI.Extensions; using Keen.VRage.Audio.Extensions; using Keen.VRage.Game.Armor.Components; using Keen.VRage.Core; using Keen.VRage.Core.EngineComponents; using Keen.VRage.Core.Extensions; using Keen.VRage.Core.Game.Data; using Keen.VRage.Core.Game.Extensions; using Keen.VRage.Core.Platform; using Keen.VRage.Core.Platform.CrashReporting; using Keen.VRage.Core.Plugins; using Keen.VRage.Core.Project; using Keen.VRage.Core.Render; using Keen.VRage.Core.Services.GameSessions; using Keen.VRage.Core.StreamingResources; using Keen.VRage.Core.Worlds; using Keen.VRage.DCS.Builders; using Keen.VRage.DCS.Components; using Keen.VRage.Game.Multiplayer; using Keen.VRage.Game.ProceduralGeneration; using Keen.VRage.Game.ReplayTool; using Keen.VRage.Input.Extensions; using Keen.VRage.Library.Definitions; using Keen.VRage.Library.Diagnostics; using Keen.VRage.Library.Extensions; using Keen.VRage.Library.Filesystem.StorageManagers; using Keen.VRage.Library.Localization; using Keen.VRage.Library.Mathematics; using Keen.VRage.Library.Serialization.Validation; using Keen.VRage.Library.Threading; using Keen.VRage.Library.Utils; using Keen.VRage.Multiplayer; using Keen.VRage.Multiplayer.CoreConfigurations; using Keen.VRage.Physics; using Keen.VRage.Physics.Extensions; using Keen.VRage.Physics.Havok; using Keen.VRage.Platform.Windows; using Keen.VRage.Platform.Windows.Extensions; using Keen.VRage.Render.CoreConfigurations; using Keen.VRage.Render.Data; using Keen.VRage.Render.EngineComponents; using Keen.VRage.Render.Extensions; using Keen.VRage.Render.Options; using Keen.VRage.Render.Utils; using Keen.VRage.Scripting.Project; using Keen.VRage.Steam.Data; using Keen.VRage.Steam.Extensions; using Keen.VRage.Voxels.Extensions; 
using Keen.VRage.Core; using Keen.VRage.Core.EngineComponents; using Keen.VRage.Core.Extensions; using Keen.VRage.Core.Project; using Keen.VRage.Core.Platform.CrashReporting;
using Keen.VRage.Core.StreamingResources; using Keen.VRage.Library.Utils; using Keen.VRage.DCS.Builders; using Keen.VRage.DCS.Components; using Keen.VRage.Physics.Extensions; using Keen.VRage.Physics.Havok;
using Keen.VRage.Library.Filesystem; using Keen.VRage.Library.Filesystem.StorageManagers; using Keen.VRage.Library.Memory; using Keen.VRage.Library.Definitions;
using Keen.VRage.Core.Worlds; using Keen.VRage.Core.Game.Systems; using Keen.VRage.Multiplayer.Replications; using Keen.VRage.Multiplayer.Transport; using Keen.VRage.Multiplayer.Transport.OutOfProcess.Server;
using Keen.Game2.Simulation.RuntimeSystems; using Keen.Game2.Simulation.RuntimeSystems.CoreScenes; using Keen.Game2.Simulation.RuntimeSystems.GameData; using Keen.Game2.Simulation.RuntimeSystems.Serialization;
using Keen.Game2.Simulation.GameSystems.ProceduralGeneration; using Keen.Game2.Simulation.GameSystems.Water; using Keen.Game2.Simulation.GameSystems.Physicss;
using Keen.Game2.Game.GameComponents; using Keen.Game2.Game.SessionComponents; using Keen.Game2.Game.EngineComponents;
using Keen.Game2.Simulation; using Keen.Game2.Simulation.GameSystems.GameTimes; using Keen.VRage.Core.Services.GameSessions;
using Task = Keen.VRage.Library.Threading.Task;

/// The engine and the server as GameApp and GameAppComponent put them together, without what draws, sounds, reports, listens or logs in.
static class Parts {
  public static void Add(EngineBuilder e, List<VRageProject> projects, IProjectLocator where, string[] args) {
    e.AddLibrary(new LibraryEngineComponent.ObjectBuilder { ContentSetup = new RootPathSetup(), ValidateContentIntegrity = false, CrashReportingSetup = new CrashReportingSetup { GameID = "WormholeTestWorld", Options = CrashReportingOptions.Disabled } });
    e.AddOptionsStorage();
    e.AddProjectManager(new ProjectManagerEngineComponent.ObjectBuilder { ProjectLocators = new Dictionary<string, IProjectLocator> { { "", where } } });
    e.AddDefinitionSetManager();
    e.AddEngineDataLoader(new EngineDataLoaderComponent.ObjectBuilder { Projects = projects });
    e.Add<StreamingResourceManagerEngineComponent>(new EntityBuilder.ComponentBuildInfo { ObjectBuilder = new StreamingResourceManagerEngineComponentObjectBuilder { MemoryPoolBudgets = new MemoryPoolSize(1000000000L, 0L) } });

    e.Add<ProceduralGeneratorEngineComponent>();
    e.Add<ProceduralGeneratorGameEngineComponent>();
    e.Add<MotionParentEngineComponent>();
    e.Add<WaterSessionServerConfiguratorComponent>();
    e.AddDebugDrawServer(new DebugDrawServerEngineComponent.ObjectBuilder { RenderMeshBuilderFactoryFunc = () => new NoDraw() });
    e.AddLocalization();
    e.AddUgcArbiterService();
    e.AddOfflineGameServiceFallbacks();
    e.AddVoxelsServer(args);
    e.AddStreamedStorages();
    e.AddPlanetTextureStreaming();
    e.Add<DefaultPhysicsSettingsComponent>();
    e.AddPhysicsServer(new HavokPhysicsEngineComponentObjectBuilder());
    e.AddAI();
    e.Add<Keen.VRage.Audio.EngineComponents.MinimalAudioEngineComponent>();
    e.Add<WallTimeProviderComponent>(new Clock());
  }
  public static void AddCore(GameCoreScene scene) {
    FileSystem.AppData.RegisterContainerType<WorldSessionSaveGameMetaData>("SaveGames", singleton: false, new MaxCountBackupPolicy(5));
    scene.Dynamic().Create("App", typeof(AppStub));
    scene.Dynamic().Create("Core Game Data", typeof(SceneWideServiceProviderComponent), typeof(GameWorldsComponent), typeof(GameDataLoaderComponent));
  }
  /// <param name="save">"$Content:Survival", or null for an empty world.</param>
  public static async Keen.VRage.Library.Threading.Task<Entity> Start(GameCoreScene scene, string save) {
    await Task.SetLifetime(scene);
    Singleton<Keen.VRage.Library.Localization.TextManager>.Instance.InitializeBaseCulture();
    EntityBuilder server = scene.Dynamic();
    server.WithComponent<Clock>(); server.WithComponent<ReplicationServerCoreComponent>(); if (PlayerSide.Wanted) PlayerSide.Join(ref server); server.WithComponent<OutOfProcessServerTransportCoreComponent>(); server.WithComponent<LoggingIncidentReportingCoreComponent>();
    var world = GameWorldBuilder.CreateBaseGame(ref server, isServer: true); GameWorldBuilder.BuildGameServer(ref server);
    if (save != null) world.WorldContainerToLoad = new WorldSessionComponentObjectBuilder.ContainerLoadData { WorldContainerToLoad = new ContainerId(save), DetachFromContainerAfterLoad = Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_OVER") != "1" };
    var data = scene.Single<GameDataLoaderComponent>();
    data.AdditionalWorldServiceComponents.Add((ComponentType: typeof(ArmorMesherComponent), ObjectBuilder: new ArmorMesherObjectBuilder { AllowColliderOnDemandLoading = true }));
    await data.PreloadWorldDataIfNeeded(); await data.LoadWorldDataIfNeeded();
    if (PlayerSide.Wanted) { PlayerSide.Blind(); PlayerSide.Again(scene); }
    await scene.TransitionToGame(server, PlayerSide.Wanted ? PlayerSide.Build(scene) : null);
    return scene.GameServer;
  }
}
/// The world's clock: a sixtieth of a second each step.
[DefaultTag("ITimeProvider")]
public sealed partial class Clock : Component, ITimeProviderEx {
  TimeSpan _now;
  public TimeSpan FrameTime => _now;
  public TimeSpan FrameDelta => UpdateTime.TIME_PER_FRAME;
  public void Step() => _now += UpdateTime.TIME_PER_FRAME;
}
/// Stands where the game's own window, network and pause would be: a game nobody joins, and that never waits.
public sealed partial class AppStub : CoreSceneComponent, IGameApp, ISessionConfigurator, IClientConnectionsObserver, IServerGameSessionProvider, IGameSessionProvider, IServerGameSession, IPause {
  public event Action<IPeerToPeerSession, GameServiceUser> OnConnected { add { } remove { } }
  public event Action<GameServiceUser> OnDisconnected { add { } remove { } }
  public Keen.VRage.Library.Threading.Task<IServerGameSession> ServerGameSession => Keen.VRage.Library.Threading.Task.FromResult<IServerGameSession>(this);
  public Keen.VRage.Library.Threading.Task<IGameSession> GameSession => Keen.VRage.Library.Threading.Task.FromResult<IGameSession>(this);
  public IPeerToPeerSession Communication => null;
  public GameServiceUser Server => default;
  public SessionJoinCode? JoinCode => null;
  public bool IsDedicated => true;
  public bool IsMember(GameServiceUser user) => true;
  public bool Paused { get => false; set { } }
  void ISessionConfigurator.ConfigureSession(SessionBuilder session) {
    session.ExternalServices.Add(Scene.Serializer.TryResolveService<Keen.VRage.Core.Render.IDebugDraw>());
    session.ExternalServices.Add<Keen.VRage.Core.Render.IMeshBuilderFactory>(new NoDraw());
    session.ExternalServices.Add((IClientConnectionsObserver)this); session.ExternalServices.Add((IServerGameSessionProvider)this);
    session.ExternalServices.Add((IGameSessionProvider)this); session.ExternalServices.Add((IPause)this);
  }
  public Task LoadGameAsync(WorldLoadArgs args) => throw new NotSupportedException();
  public Task LoadDedicatedServerAsync(WorldLoadArgs args) => throw new NotSupportedException();
  public Task LoadNetworkClientAsync(GameSessionID id) => throw new NotSupportedException();
  public void Disconnect() { }
  public void Unload() { }
  public void ExitGame() { }
}
