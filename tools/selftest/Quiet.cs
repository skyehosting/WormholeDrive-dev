using Keen.Game2.Simulation.RuntimeSystems.Saves;
using Keen.VRage.Core.Game.Components;

namespace WormholeDrive.SelfTest;

/// <summary>The game's autosave is paused while the tests run, so that nothing of them gets into the save, and put back as it was afterwards.</summary>
internal sealed class Quiet : IDisposable
{
    private readonly SaveSessionComponent? _saves;
    private readonly bool _was;

    public Quiet(Session world)
    {
        _saves = world.TryGet<SaveSessionComponent>();
        if (_saves != null)
            (_was, _saves.EnableAutosave) = (_saves.EnableAutosave, false);
    }

    public string What => _saves == null ? "There is no autosave here." : _was ? "Autosave is paused until the tests are done." : "Autosave was off already.";

    public void Dispose()
    {
        if (_saves != null)
            _saves.EnableAutosave = _was;
    }
}
