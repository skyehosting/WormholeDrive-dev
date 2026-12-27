using System.Collections.Concurrent;
using System.Diagnostics;
using WormholeDrive.Rules;

namespace WormholeDrive.SelfTest;

/// <summary>
/// What the plugin does to a player's picture, read off as numbers while it does it: shakes, bumps, flickering lights, how dark the world
/// is drawn, the rings on an opening, how hard a station machine is pressed. Nothing comes in where nobody plays.
/// </summary>
internal static class Gauges
{
    private static readonly ConcurrentQueue<(double At, float Power)> _shakes = new();
    private static readonly ConcurrentQueue<(double At, float Stops)> _dark = new();
    private static readonly ConcurrentQueue<double> _bumps = new(), _stutters = new();
    private static readonly ConcurrentQueue<(double At, float Level, int Lights)> _lights = new();
    private static readonly ConcurrentQueue<(double At, double Oldest, double? Younger)> _rings = new();
    private static readonly ConcurrentQueue<(double At, double Pressure, CorePressure Of)> _pressed = new();
    private static readonly ConcurrentQueue<(double At, double Held)> _plates = new();

    /// <summary>In seconds, by a clock of its own.</summary>
    public static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    public static IReadOnlyList<(double At, float Power)> Shakes => [.. _shakes];
    /// <summary>In stops: 0.51 is thirty percent of the light gone.</summary>
    public static IReadOnlyList<(double At, float Stops)> Dark => [.. _dark];
    public static IReadOnlyList<double> Bumps => [.. _bumps];
    public static IReadOnlyList<double> Stutters => [.. _stutters];
    /// <summary>How bright the ships' lights are sent to the screen (1: as they are), and how many are dimmed.</summary>
    public static IReadOnlyList<(double At, float Level, int Lights)> Lights => [.. _lights];
    public static IReadOnlyList<(double At, double Oldest, double? Younger)> Rings => [.. _rings];
    /// <summary>How hard each station machine is pressed that this player has seen in the last while: one they have left is still reckoned for some seconds.</summary>
    public static IReadOnlyList<(double At, double Pressure, CorePressure Of)> Pressed => [.. _pressed];
    /// <summary>How hard each plate of a Vessel holds against it.</summary>
    public static IReadOnlyList<(double At, double Held)> Plates => [.. _plates];

    /// <summary>Whether they are read at all: only while a test asks for it.</summary>
    public static volatile bool On;

    public static void Reset()
    {
        _shakes.Clear();
        _dark.Clear();
        _bumps.Clear();
        _stutters.Clear();
        _lights.Clear();
        _rings.Clear();
        _pressed.Clear();
        _plates.Clear();
    }

    /// <summary>Every shake of the view the plugin asks for: only through these does it move a camera.</summary>
    public static void AfterShake(object __instance)
    {
        if (On && Shaking?.GetValue(__instance) is true && new StackTrace(1, false).GetFrames().Take(6).Any(f => f.GetMethod()?.DeclaringType?.FullName?.StartsWith("WormholeDrive.Game.") == true))
            _shakes.Enqueue((Now, 1));
    }

    private static System.Reflection.PropertyInfo? Shaking => _shaking ??= Type.GetType(SelfTestFeature.ShakeType + ", Game2.Client")?.GetProperty("Shaking");
    private static System.Reflection.PropertyInfo? _shaking;

    public static void AfterDarken(float __result) => Note(_dark, (Now, __result));

    public static void AfterBump(bool __result)
    {
        if (__result)
            Note(_bumps, Now);
    }

    public static void AfterStutter() => Note(_stutters, Now);

    public static void AfterLights(float ____level, System.Collections.ICollection ____near) => Note(_lights, (Now, ____near.Count == 0 ? 1 : ____level, ____near.Count));

    public static void AfterRings(Wake? __result)
    {
        if (__result is { } wake)
            Note(_rings, (Now, wake.Age, wake.Younger));
    }

    public static void AfterPressed(CorePressure __instance) => Note(_pressed, (Now, __instance.Now, __instance));

    public static void AfterPlate(PlateHold __instance) => Note(_plates, (Now, __instance.Held));

    private static void Note<T>(ConcurrentQueue<T> into, T what)
    {
        if (On)
            into.Enqueue(what);
    }
}
