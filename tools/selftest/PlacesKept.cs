using System.Reflection;
using System.Text.Json;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>What the player has in their list of places, as it was before a test: their stations, points, names and stars are put back at its end.</summary>
internal sealed class PlacesKept : IDisposable
{
    private readonly PlacesFile _file;
    private readonly string _player;
    private readonly string? _before;

    public PlacesKept(PlaceSheet sheet, Places places)
    {
        _file = (PlacesFile)(typeof(Places).GetField("_file", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(places) ?? throw new StopTest("the server keeps the players' places elsewhere now"));
        _player = sheet.Who.Key;
        _before = _file.Players.TryGetValue(_player, out PlayerPlaces? theirs) ? JsonSerializer.Serialize(theirs) : null;
    }

    public void Dispose()
    {
        if (_before == null)
            _file.Players.Remove(_player);
        else
            _file.Players[_player] = JsonSerializer.Deserialize<PlayerPlaces>(_before)!;
    }
}
