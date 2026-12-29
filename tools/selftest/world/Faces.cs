using Keen.VRage.Core.Game.Definitions; using Keen.VRage.Library.Mathematics;

/// Where another block can hold on to one, as it lies unturned: the cell beside the first mount place of each of its sides.
sealed class Faces(PrefabDefinition block) {
  public (Vector3I Cell, Base6Directions.Direction Way) First() { var way = OurBlocks.CubeOf(block).MountPointsGroupsPerDirection.First(d => d.Value.Any()).Key; return (Beside(way), way); }
  public Vector3I Beside(Base6Directions.Direction way) => Vector3I.Round((Vector3)OurBlocks.CubeOf(block).MountPointsGroupsPerDirection.First(d => d.Key == way && d.Value.Any()).Value.First().GroupBoundingBox.Min + Base6Directions.GetVector(way));
}
