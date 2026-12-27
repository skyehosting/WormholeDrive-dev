using System.Diagnostics; using System.Reflection;
using Keen.VRage.Core; using Keen.VRage.Core.Game.Systems; using Keen.VRage.DCS.Components;

/// Whoever hosts a game with SE2 Online sees all but their own ship a little later than it is (its "host playback"). WORMHOLE_TESTWORLD_HOSTING=1, with
/// its MotionSmoothing among WORMHOLE_TESTWORLD_ONLINE, does so here: the ship that others are held to is the player's own. Its clock is the one on the
/// wall, so the world runs no faster than a real one.
sealed class Hosting {
  const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
  readonly Session _player; readonly MethodInfo _tick; readonly FieldInfo _on, _played; readonly Stopwatch _since = Stopwatch.StartNew(); int _steps; bool _said;

  public static Hosting Start(Session player) =>
    Environment.GetEnvironmentVariable("WORMHOLE_TESTWORLD_HOSTING") == "1" && AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Y51_SE2Online.KeenNetcode.MotionSmoothing")).FirstOrDefault(t => t != null) is { } theirs ? new(player, theirs) : null;
  Hosting(Session player, Type theirs) { _player = player; _tick = theirs.GetMethod("HostTick", Any); _on = theirs.GetField("_hostPlayout", Any); _played = theirs.GetField("HostPlayed", Any); }

  public void Step(HashSet<Entity> own) {
    while (_since.Elapsed.TotalSeconds < _steps / 60.0) Thread.Sleep(1);
    if (_steps++ < 300) return;
    try { _on.SetValue(null, true); _tick.Invoke(null, [_player, own]); } catch (Exception e) { if (!_said) Console.WriteLine($"HOSTING: {e.GetBaseException()}"); _said = true; }
    if (_steps % 1200 == 0) Console.WriteLine($"HOSTING {_steps}: {own.Count} own, {_played.GetValue(null)} shown late");
  }
}
