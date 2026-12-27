using System.Runtime.CompilerServices;
using Keen.Game2.Client.GameSystems.CameraSystems;

namespace WormholeDrive.SelfTest;

/// <summary>One photographer and one lookout for each world the player's side has open. Kept apart, since a server never loads the game's client code.</summary>
internal static class Darkroom
{
    private static readonly ConditionalWeakTable<Session, Photographer> Open = new();
    private static readonly ConditionalWeakTable<Session, Lookout> Lookouts = new();

    public static void Before(object camera)
    {
        if (Of(camera) is not { } one)
            return;
        Album.Look();
        one.Before((CameraComponent)camera);
    }

    public static void After(object camera)
    {
        Of(camera)?.After((CameraComponent)camera);
        if (World(camera) is { } session)
            Lookouts.GetValue(session, s =>
            {
                var screen = new OwnScreen(s);
                long from = System.Diagnostics.Stopwatch.GetTimestamp();
                return new Lookout(s, () => screen.Person, screen.Drawn, () => System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalSeconds);
            }).Look(Album.Watching);
    }

    private static Photographer? Of(object camera) => World(camera) is { } session ? Open.GetValue(session, s => new Photographer(s)) : null;

    private static Session? World(object camera) => ((CameraComponent)camera).Entity.Scene?.UserObject is Session { IsUnloading: false } session ? session : null;
}
