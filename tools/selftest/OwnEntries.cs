using Keen.Game2.Simulation.GameSystems.GPS;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.GameSystems.Player;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.DCS.Definitions;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.SelfTest;

/// <summary>The player's own GPS list in the game: a test puts entries of its own there, as the game does it, takes them away again, and sees whether the rest is as it was.</summary>
internal sealed class OwnEntries : IDisposable
{
    private readonly GPSMarkersServerData _kept;
    private readonly GPSMarkersConfiguration _kinds = Singleton<DefinitionManager>.Instance.GetConfiguration<GPSMarkersConfiguration>();
    private readonly List<GPSMarker> _mine = [];

    public OwnEntries(Bench on) => _kept = on.World.Get<InProcessPerPlayerDataSessionComponent>().GetPerPlayerData<GPSMarkersServerData>(on.Engineer.Identity);

    /// <summary>All that is in it, in words.</summary>
    public string Text => string.Join(" | ", _kept.GPSMarkers.Select(m => FormattableString.Invariant($"{m.Name} {m.Position.X:0.0},{m.Position.Y:0.0},{m.Position.Z:0.0} {m.Hidden}")));
    public int Count => _kept.GPSMarkers.Count;

    /// <summary>As if the player had saved a place there, switched on.</summary>
    public void Add(string name, Vector3D at)
    {
        var entry = new GPSMarker(_kinds.PlayerMadeMarkerType, name, "", at, _kinds.PlayerCreatedMarkerIcon, ColorSRGB.White, alwaysShow: false, hidden: false);
        _mine.Add(entry);
        _kept.GPSMarkers.Add(entry);
    }

    public void Dispose()
    {
        foreach (GPSMarker entry in _mine)
            _kept.GPSMarkers.Remove(entry);
        _mine.Clear();
    }
}
