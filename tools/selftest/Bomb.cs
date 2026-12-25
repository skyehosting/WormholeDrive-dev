using Keen.Game2.Simulation.WorldObjects.Weapons;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>A warhead with a battery, set off in an opening.</summary>
internal static class Bomb
{
    /// <param name="spares">Metres before the opening at which it goes off.</param>
    public static IEnumerable<Step> In(Bench on, Mouth mouth, double spares = 8)
    {
        on.Stage("set off a warhead in the opening");
        Vector3D at = mouth.Door.Centre;
        on.Engineer.Go(at + new Vector3D(0, 2000, 0), at);
        on.Engineer.Safe(false); // (nothing of theirs can be hurt otherwise)
        Placed warhead = on.Yard.Found("warhead", "Warhead250", at - mouth.Door.Axis * spares, still: false);
        yield return on.Stands(warhead);
        Placed battery = on.Yard.Attach(warhead, "Battery150"); // (one without power can't be armed)
        yield return on.Stands(battery);
        Goods.Fill(battery, 1);
        TimerExplosiveBlockComponent bomb = warhead.Get<TimerExplosiveBlockComponent>();
        yield return on.Until("the warhead has power", () => bomb.IsPowered, 10);
        bomb.SetNewCountdownTime(TimeSpan.FromSeconds(3));
        bomb.Arm();
        bomb.StartCountdown();
        yield return on.Until("the warhead goes off", () => !warhead.Stands, 15);
        yield return on.Wait(1);
        on.Engineer.Safe(true); // (or they run out of air out here)
    }
}
