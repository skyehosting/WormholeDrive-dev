using System.Runtime.CompilerServices;
using Keen.Game2.Client.GameSystems.CameraSystems;

namespace WormholeDrive.SelfTest;

/// <summary>One photographer for each world the player's side has open. Kept apart, since a server never loads the game's client code.</summary>
internal static class Darkroom
{
    private static readonly ConditionalWeakTable<Session, Photographer> Open = new();

    public static void Before(object camera)
    {
        if (Of(camera) is not { } one)
            return;
        Album.Look();
        one.Before((CameraComponent)camera);
    }

    public static void After(object camera) => Of(camera)?.After((CameraComponent)camera);

    private static Photographer? Of(object camera) =>
        ((CameraComponent)camera).Entity.Scene?.UserObject is Session { IsUnloading: false } session ? Open.GetValue(session, s => new Photographer(s)) : null;
}
