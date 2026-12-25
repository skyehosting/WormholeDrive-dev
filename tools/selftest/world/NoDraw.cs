using Keen.VRage.Core;  using Keen.VRage.Core.Render; using Keen.VRage.Library.Collections; using Keen.VRage.Library.Mathematics;

/// Takes whatever the game would draw for debugging, and draws nothing.
sealed class NoDraw : IMeshBuilderFactory, IMeshConsumer {
  public MeshBuilder CreateMeshBuilder(MeshBuilder.Type type, long parentId = 0L, int expectedVerticesCount = 100, string debugName = "") => new(this, type, parentId, expectedVerticesCount, debugName);
  public MeshBuilder2D CreateMeshBuilder2D(MeshBuilder2D.Type type, int expectedVerticesCount = 100, string debugName = "") => new(this, type, expectedVerticesCount, debugName);
  int IMeshConsumer.CommitBatch(MeshBuilderData data, PooledList<RelativeTransform> instances, IMeshConsumer.BatchTypes type, MeshBuilder.Type builderType, RenderRuntimeDataType runtimeDataType, long parentId, WorldTransform parentTransform, int overwriteBatchId, object customData) => 0;
  void IMeshConsumer.UpdateMeshTransform(int batchId, WorldTransform worldTransform) { }
  void IMeshConsumer.TryDisposeBatch(int batchId) { }
  void IMeshConsumer.DisposeBatch(int batchId) { }
  void IMeshConsumer.DisposeAllBatches() { }
  void IMeshConsumer.SubmitTexts(PooledList<IMeshConsumer.Text> texts, PooledList<RelativeTransform> instances, long parentId, WorldTransform transform, Vector3D worldToLocalOffset, object customData) { }
}
