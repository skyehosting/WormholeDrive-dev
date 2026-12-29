using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>Does something in the very step in which a ship with others docked to it jumps: right before the plugin moves them, or right after.</summary>
internal static class JumpMoment
{
    private static Entity? _ship;
    private static bool _moved;
    private static Action? _then;

    /// <summary>Whether it was done.</summary>
    public static bool Came => _then == null;

    /// <param name="moved">Whether to wait until they are at their new place. Else it is done as their move is asked for, which is made at the start of the next step.</param>
    public static void Of(Entity ship, bool moved, Action then) => (_ship, _moved, _then) = (ship, moved, then);

    public static void AfterAsked(Travellers group) => Now(group, moved: false);

    public static void AfterMoved(Travellers group) => Now(group, moved: true);

    private static void Now(Travellers group, bool moved)
    {
        if (_then is not { } then || moved != _moved || group.Root != _ship)
            return;
        _then = null;
        then();
    }
}
