using Avalonia.Threading;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// The list of places as the server has last sent it, for the one panel that shows it. News comes in on the game's thread, panels live
/// on the screen's: what comes goes over in order, and everything in here belongs to the screen's.
/// </summary>
internal static class PlacesKnown
{
    /// <summary>The list; its round is 0 until the server has answered.</summary>
    public static PlaceList List { get; private set; } = new();

    /// <summary>The places this player is being shown the way to.</summary>
    public static IReadOnlySet<string> Ways { get; private set; } = new HashSet<string>();

    /// <summary>Something in here has changed.</summary>
    public static event Action? Changed;

    /// <summary>A panel has been opened: what an earlier one showed doesn't hold for its drive.</summary>
    public static void Begin() => List = new PlaceList();

    public static void Take(PlacesNews news) => Dispatcher.UIThread.Post(() =>
    {
        List.Take(news);
        Changed?.Invoke();
    });

    public static void Take(PlaceChanges changes) => Dispatcher.UIThread.Post(() =>
    {
        if (List.Take(changes))
            Changed?.Invoke();
    });

    public static void Shown(IReadOnlySet<string> ways) => Dispatcher.UIThread.Post(() =>
    {
        Ways = ways;
        Changed?.Invoke();
    });
}
