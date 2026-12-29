using System.Collections; using System.Reflection;
using Keen.VRage.Core.Game.Systems; using Keen.VRage.DCS.ObjectBuilders;
using Keen.Game2.Simulation.Utils; using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources; using Keen.Game2.Simulation.WorldObjects.CubeGrids; using Keen.Game2.Simulation.WorldObjects.CubeGrids.Physicss;
using Keen.VRage.Core.Game.Definitions; using Keen.VRage.DCS.Builders; using Keen.VRage.Library.Mathematics; using Keen.VRage.Library.Utils; using Keen.VRage.Physics.Data;

/// Two stations with a gate standing open between them, each on its battery. After loading it opens again only if both still name each other to the letter, in every version that there is:
/// so a name that a version writes in another way ends the gates of a world that is taken back to an older one.
sealed class OldGate(Session session) {
  /// Which of the old generators stands on a station.
  public const string Block = "WormholeDriveStation";
  const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
  public bool Stood { get; private set; }

  /// A station: the drive, a piece of armour on one of its mount faces, and a full battery on the armour's other side.
  public static void Station(Session session, Vector3D at, EntityObjectBuilder drive, Faces faces) {
    var grid = new GridBuilder(session); grid.SetPosition(at); grid.SetMotionType(BodyArgs.Motion.Static); grid.SetName("Old station");
    grid.AddBlock(Vector3I.Zero, IntegerOrientation.Identity, drive); var (armour, way) = faces.First(); grid.AddBlock(armour, IntegerOrientation.Identity, OurBlocks.Armour);
    var battery = OurBlocks.Named("Battery250"); var full = battery.Get(); full.OB<ResourceContainerComponent, ResourceContainerObjectBuilder>().CurrentChargeLevel = 1;
    grid.AddBlock(armour - new Faces(battery).Beside(way.GetOppositeDirection()), IntegerOrientation.Identity, full); grid.BuildOne();
  }

  /// To be called with every tick: a station that stands on nothing turns into a ship, and a ship has no gate.
  public void Look() {
    foreach (var grid in session.GetEntitiesOfType<CubeGridComponent>().ToArray()) if (grid.TryGet<GridPhysicsComponent>() is { } body && body.GridMotionType != BodyArgs.Motion.Static) body.SetGridMotion(isStatic: true);
    Stood |= Open().Any();
  }

  /// The gates that the plugin's server has open between two drives.
  IEnumerable<object> Open() {
    object server = OurBlocks.Plugin.GetType("WormholeDrive.Game.Server.WormholeServer", true).GetMethod("For", Any).Invoke(null, [session]); if (server == null) return [];
    static bool Is(object hole, string what) => (bool)hole.GetType().GetProperty(what, Any).GetValue(hole);
    return ((IEnumerable)server.GetType().GetField("_holes", Any).GetValue(server)).Cast<object>().Where(h => Is(h, "IsGate") && !Is(h, "Closing") && h.GetType().GetProperty("Partner", Any).GetValue(h) != null);
  }
}
