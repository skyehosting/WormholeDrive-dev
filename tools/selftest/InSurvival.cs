using Keen.VRage.Core.Game.Components;
using Keen.Game2.Simulation.GameSystems.Player;

namespace WormholeDrive.SelfTest;

/// <summary>
/// In a world that is in creative as a whole nothing is ever used up, and every test of ice, fuel and power would fail there. So such a
/// world is in survival while the tests run, and in creative again afterwards. Should it be saved meanwhile, the save says creative.
/// </summary>
internal sealed class InSurvival : IDisposable
{
    private static GameModeSessionComponent? _lent;
    private readonly GameModeSessionComponent _mode;

    public InSurvival(Session world)
    {
        _mode = world.Get<GameModeSessionComponent>();
        if (!_mode.CreativeGlobal)
            return;
        _lent = _mode;
        _mode.CreativeGlobal = false;
    }

    public string What => _lent == _mode ? "This whole world is in creative: it is in survival until the tests are done, and in creative again afterwards." : "The world is in survival.";

    public void Dispose()
    {
        if (_lent != _mode)
            return;
        _lent = null;
        _mode.CreativeGlobal = true;
    }

    /// <summary>After the game has written down how a world is set.</summary>
    public static void AfterSerialize(GameModeSessionComponent __instance, GameModeObjectBuilder ob)
    {
        if (__instance == _lent)
            ob.CreativeGlobal = true;
    }
}
