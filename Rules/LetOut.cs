namespace WormholeDrive.Rules;

/// <summary>
/// When those in a tunnel are let out of it: one after another, each once its own trip is over and the one before is clear of the exit.
/// The server's own sums (Game/Server/TripRunner.cs, Fly and WayOut), so that a player's game knows when its ship's turn is.
/// </summary>
public static class LetOut
{
    /// <summary>How long the next has to wait after a ship is let out.</summary>
    /// <param name="deep">How far behind the exit its bow is then (Doorway.Deep); null where it is put before the exit.</param>
    public static double Clears(double half, double? deep, double speed) => Math.Min(15, (deep is { } d ? 2 * half + d : 0) / Math.Max(speed, 1) + 1);

    /// <summary>
    /// How fast another is let out, by how fast it went in: as fast, but not below 50 (WormholeConfig.ExitSpeedFor). Unless the player's own
    /// trip says that this server lets all out at one speed.
    /// </summary>
    public static double Speed(double speedIn, double mineIn, double mineOut) => Math.Abs(mineOut - Math.Max(50, mineIn)) < 2 ? Math.Max(50, speedIn) : mineOut;

    /// <summary>
    /// How long another's trip is, by the player's own. The far end of a ship's wormhole takes its time to form, and whoever goes in
    /// meanwhile arrives as it is ready: together. Else every trip through one tunnel is as long as the way.
    /// </summary>
    /// <param name="later">How much later than the player it was taken in; below 0 for one before.</param>
    public static double Seconds(double mine, double later, bool gate) =>
        gate || mine >= new ExitCue(MouthCycle.ShipOpeningSeconds, 2).Lead - 0.01 ? mine : Math.Max(3, mine - later);

    /// <summary>For so long before one is let out it runs on ahead of the others, if there are any behind to see it go (Course.Running).</summary>
    public static double Parting(double seconds) => Math.Min(4, 0.5 * seconds);

    /// <summary>When each of those in a lane is let out: in the order they fly in, one at a time.</summary>
    /// <param name="clear">Until when the exit is in use by those let out before.</param>
    /// <param name="line">The first of them first: when its own trip is over, half its length, and how fast it comes out.</param>
    public static double[] Turns(double now, double clear, double? deep, IReadOnlyList<(double Ready, double Half, double Speed)> line)
    {
        var turns = new double[line.Count];
        for (int i = 0; i < line.Count; i++)
        {
            turns[i] = Math.Max(now, Math.Max(line[i].Ready, clear));
            clear = turns[i] + Clears(line[i].Half, deep, line[i].Speed);
        }
        return turns;
    }
}
