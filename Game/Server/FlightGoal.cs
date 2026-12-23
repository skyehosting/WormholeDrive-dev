using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>The place a drive's next wormhole goes to, as it was picked in its panel.</summary>
/// <param name="Id">Which place: a station's, a point's.</param>
/// <param name="Name">As whoever picked it calls it.</param>
/// <param name="Towards">If it is out of reach: a part of the way.</param>
/// <param name="Pick">Tells this pick from the next one of the same place.</param>
internal sealed record FlightGoal(string Id, string Name, Goal Where, bool Towards, long Pick);
