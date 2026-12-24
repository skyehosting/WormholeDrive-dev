using Keen.VRage.Core.Game.Definitions; using Keen.VRage.Library.Definitions; using Keen.VRage.Library.Utils;
/// One of our drives as it is found in the content: its name there, in recipes.json and in the plugin (Rules/DriveSize.cs), and its two prefabs.
record OurDrive(string Name, string Size, Guid Server, Guid Client) {
  public static readonly OurDrive[] All = {
    new("WormholeDrive", "Large", new("79b66adb-326f-5271-8891-5c82d8894afb"), new("c0e949ea-d2ab-5c3d-bc64-085889734dec")),
    new("WormholeDriveSmall", "Small", new("6d3463ab-a799-51eb-af2d-65174a75a7ae"), new("3d57559e-d1eb-5ec2-8370-73a960833755")),
    new("WormholeDriveStation", "Station", new("7be2c7b1-8340-5658-99bd-9d287bc7e67f"), new("0ebc074e-5949-5d09-854a-cdb1a93abc43")),
    new("WormholeDrivePerformance", "Performance", new("e7fb6114-ec20-5209-87e9-62bb68f564cc"), new("361b062a-d03e-588b-aac9-0f6dd7d00f54")) };

  public bool Load(out PrefabDefinition server, out PrefabDefinition client) =>
    Singleton<DefinitionManager>.Instance.TryGetDefinition(Server, out server) & Singleton<DefinitionManager>.Instance.TryGetDefinition(Client, out client);
}
