namespace WormholeDrive.Rules;

/// <summary>What players read about places: on the left of a drive's panel, and on screen.</summary>
public static class PlaceTexts
{
    /// <summary>What a drive's next jump goes to, for its panel.</summary>
    /// <param name="metres">How near to it one comes out.</param>
    /// <param name="above">It lies in a planet's pull: one comes out so many metres above it. 0: it doesn't.</param>
    public static string Goal(string name, NextJump next, double metres, double above, WormholeConfig rules)
    {
        string whole = RoughKm.Text(next.Aim == JumpAim.Towards || next.Reach == InReach.TooFar ? RoughKm.Up(next.Whole) : next.Whole);
        if (next.Aim == JumpAim.Towards)
            return $"Goal: {name}, {whole}. This jump: {RoughKm.Text(next.Along)} towards it, then {More(next, rules)}.";
        return next.Reach switch
        {
            InReach.TooFar => $"Goal: {name}, {whole}. Too far for this drive: {Count(NextJump.Jumps(next.Whole, rules), "jump")}.",
            InReach.TooNear => $"Goal: {name}, {whole}. Too near for a jump: fly there.",
            _ => $"Goal: {name}, {whole}. Point anywhere: you come out {(above > 0 ? $"about {Near(above / 1000)} above it, where the gravity ends" : $"about {Near(metres / 1000)} from it")}.",
        };
    }

    /// <summary>For the ship that has arrived where its drive was set to go.</summary>
    /// <param name="away">How far its middle is, in metres.</param>
    /// <param name="zone">How far its safe zone reaches; 0: none.</param>
    public static string Arrived(string name, double away, double zone) =>
        $"{name}: {Near(away / 1000)}.{(zone > 0 && away - zone is > 50 and var ahead ? $" Its safe zone begins {Near(ahead / 1000)} ahead." : "")}";

    /// <summary>For the ship that has come a part of the way.</summary>
    /// <param name="left">Kilometres still to go.</param>
    public static string Closer(string name, double left, WormholeConfig rules) => NextJump.Judge(left, rules) == InReach.TooNear
        ? $"{name}: {RoughKm.Text(left)} left. Fly there."
        : $"{name}: {RoughKm.Text(RoughKm.Up(left))} left. {(NextJump.Jumps(left, rules) is 1 ? "One more jump" : $"{NextJump.Jumps(left, rules):N0} more jumps")}.";

    public static string Discovered(string name, int known, int all) => $"Discovered: {name}. {known} of {Count(all, "station")} known.";

    /// <summary>The one line for who can read a list, but not fly by it.</summary>
    public const string StationDrive = "A station drive opens gates. To fly to a place, pick it in your ship's drive.";
    public const string InTunnel = "You can't set a point in a tunnel.";
    public const string NoPoints = "This server doesn't let you set points.";
    public const string OnlyAhead = "This server lets ships fly straight ahead only.";
    public const string NeverLeft = "This ship hasn't been through a wormhole yet.";

    public static string TooManyPoints(int most) => $"You have {Count(most, "point")}. Delete one first.";
    public static string PointSet(string name) => $"Point set: {name}.";
    public static string MayNot(string who) => $"{who} may not use this drive any more. Pick a place again.";

    private static string More(NextJump next, WormholeConfig rules) => NextJump.Jumps(next.Whole - next.Along, rules) is 1 ? "one more" : $"{NextJump.Jumps(next.Whole - next.Along, rules):N0} more";
    /// <summary>Short distances to the tenth of a kilometre, where whole ones say too little.</summary>
    private static string Near(double kilometres) => kilometres < 9.95 ? $"{kilometres:0.#} km" : RoughKm.Text(kilometres);
    internal static string Count(int number, string thing) => number == 1 ? $"1 {thing}" : $"{number:N0} {thing}s";
}
