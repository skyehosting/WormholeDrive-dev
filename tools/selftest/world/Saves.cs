using Keen.Game2.Game.SessionComponents;

/// Saves the world when a test asks for it: the name to save it under is in the file, which goes once that is done. What the game said about it is left beside it.
static class Saves {
  static bool _busy;
  public static void Look(WorldSessionComponent world, string asked) { if (!_busy && File.Exists(asked)) { _busy = true; Save(world, asked); } }
  static async void Save(WorldSessionComponent world, string asked) {
    string said;
    try { said = (await world.TrySaveWorldSession(File.ReadAllText(asked), (Keen.VRage.Multiplayer.ClientId?)null)).ToString(); } catch (Exception e) { said = e.ToString(); }
    Console.WriteLine($"SAVED: {said}"); File.WriteAllText(asked + "d", said); File.Delete(asked); _busy = false;
  }
}
