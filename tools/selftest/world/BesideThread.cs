using Keen.VRage.Core.Game.Systems; using Keen.VRage.DCS.Scenes; using Keen.VRage.DCS.Accessors; using Keen.VRage.Library.Memory; using Keen.VRage.Library.Threading;

/// The server's half on a thread of its own, at the same moment as the player's: as a game played alone runs it (InProcessServerThread).
sealed class BesideThread : IDisposable {
  readonly Session _session; readonly ManualResetEventSlim _start = new(false, 0), _done = new(false, 0); readonly Thread _thread; bool _over; Exception _failed;
  public BesideThread(Session session) {
    _session = session; var home = System.Threading.SynchronizationContext.Current;
    _thread = new Thread(() => {
      using var services = ThreadStaticServices.EnsureServices(); System.Threading.SynchronizationContext.SetSynchronizationContext(home);
      while (true) {
        _start.Wait(); _start.Reset(); if (_over) return;
        try { Attach(true); _session.Update(true); BumpAllocator.Instance.FreeAll(); } catch (Exception e) { _failed = e; } finally { Attach(false); _done.Set(); }
      }
    }) { IsBackground = true, Name = "In-Process Server Thread", Priority = ThreadPriority.Highest };
    _thread.Start();
  }
  void Attach(bool attached) => SceneMarshal.SetExternallySynchronizedThread(_session.Scene, Thread.CurrentThread, attached);
  public void Start() { Attach(false); _start.Set(); }
  public void Finish() { _done.Wait(); _done.Reset(); Attach(true); if (_failed is { } e) throw new Exception("the server's step failed", e); }
  public void Dispose() { _over = true; _start.Set(); }
}
