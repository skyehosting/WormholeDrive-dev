using Keen.Game2.Simulation.GameSystems.BlockPlacement; using Keen.Game2.Simulation.GameSystems.BlockPlacement.Projections; using Keen.Game2.Simulation.WorldObjects.CubeBlocks; using Keen.Game2.Simulation.WorldObjects.CubeGrids; using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.Physicss; using Keen.VRage.Core; using Keen.VRage.Core.Game.Components; using Keen.VRage.Core.Game.Data; using Keen.VRage.Core.Game.Definitions; using Keen.VRage.Core.Game.Systems; using Keen.VRage.DCS.Accessors; using Keen.VRage.DCS.Components; using Keen.VRage.DCS.ObjectBuilders; using Keen.VRage.Library.Mathematics; using Keen.VRage.Physics.Data;

/// What a server before 0.14.0 kept when a player with 0.14.0 built a generator there in survival: a projection of a block with a part more than its kind has there, the storage for ice (Game/OtherVersions.cs).
/// Such a world ended the game of whoever loaded it, or welded that block. One is kept in ../oldworlds (0.13.13-projection).
static class PartTooMany {
  static readonly Guid Storage = new("5189b026-0637-5f9e-af7d-784c739f22b5"); // its key in every block (tools/content/drives/ice_storage.py)
  /// The first of these has no other of its kind in the world: what the save says of its kind is taken from the projection then.
  static readonly string[] Kinds = ["WormholeDriveMilitary", "WormholeDriveIndustrial"];
  public static string Alone => Kinds[0];

  public static List<string> Show(Session session) {
    var projections = session.Get<GridProjectionsSessionComponent>();
    for (int i = 0; i < Kinds.Length; i++) {
      var block = OurBlocks.All.First(b => OurBlocks.NameOf(b.Composition) == Kinds[i]).Get(); if (block.ObjectBuilders.Keys.IndexOf(Storage) >= 0) throw new Exception("this version has the storage itself: make this world with one before 0.14.0");
      block.ObjectBuilders.Insert(Storage, block.ObjectBuilders.Count, new InventoryObjectBuilder());
      var bundle = new EntityBundle(); bundle.Add(block, null, isRoot: true);
      var shown = projections.PrepareGridProjection(bundle, default); shown.OB<WorldTransformComponent, WorldTransformComponentObjectBuilder>().Transform = new WorldTransform(new Vector3D(150 * i, 300, 0), Quaternion.Identity);
      bundle.RootBuilders[0].OB<GridPhysicsComponent, GridPhysicsObjectBuilder>().MotionType = BodyArgs.Motion.Dynamic; // (one that stands still would have to be welded onto something)
      session.Get<IEntitySpawner>().SpawnEntity(shown);
    }
    return [.. Kinds];
  }

  /// What is wrong with them in a world that has loaded: each has to have the parts of its kind, and to come out of a welder with a storage that works.
  public static List<string> Wrong(Session session, string[] due) {
    var wrong = new List<string>(); var all = session.GetEntitiesOfType<ProjectionSourceComponent>().ToArray(); if (all.Length != due.Length) wrong.Add($"{all.Length} of {due.Length} projections are there");
    var first = new ProjectionSourceComponent.ChildRef([0, 0]);
    foreach (var one in all) {
      var shown = one.Get<ProjectionSourceComponent>(); var block = shown.TryGetOB(first); string name = OurBlocks.NameOf(block.Definition);
      if (!block.ObjectBuilders.Keys.ToArray().SequenceEqual(block.Definition.Ids)) { wrong.Add($"the projected {name} has {block.ObjectBuilders.Count} parts, its kind {block.Definition.Ids.Length}"); continue; }
      var (result, made) = session.Get<GridProjectionsSessionComponent>().TryMaterializeBlock(shown, first, default);
      if (made == null) wrong.Add($"the projected {name} can't be welded: {result}"); else if (IceStorages.Wrong(made.Get<CubeBlockComponent>()) is { } what) wrong.Add($"the projected {name}, welded: {what}");
    }
    return wrong;
  }
}
