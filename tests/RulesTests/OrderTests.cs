using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>
/// What a server and a player's game exchange is told apart by its place in the list alone. From 0.9.0 on the panel's list stays as it is:
/// a field more, less or elsewhere, and a press on one button arrives as another in every game of another version. New things are asked
/// for with <see cref="Rules.Request"/>.
/// </summary>
public class OrderTests
{
    private const string Panel = """
        Status DetailTitle Detail1 Level1 Detail2 Level2 Detail3 Level3 Detail4 Level4 IsStation MaxJumpKm MaxGateMetres JumpKm MaxOpenSeconds OpenSeconds
        CloseBehind LightFlicker GateMetres GateRight GateUp GateAhead GateTurn Destinations Destination PicksCoolant CoolantChoices Coolant BackupChoices
        BackupCoolant AlarmChoices Alarm CriticalExplodes Cooling StationCooling RingBlast RingCuts WarheadsCollapse PassThroughBystanders WaitsForShips
        DarkPassage OneDrivePerShip QuickTrips CanOpen CanClose OpenPresses ClosePresses DebugOn CanOpenBackwards ChargePresses EscortPresses BlockPresses
        BackwardsPresses ShowPresses HeatPresses IcePresses HydrogenPresses DrainPresses AlarmPresses
        """;

    [Fact]
    public void The_panels_exchanged_fields_stay_as_they_are()
    {
        List<string> fields = [];
        bool exchanged = false;
        foreach (string line in Source("Game/Drive/WormholeDriveDetailModel.cs"))
            if (Regex.IsMatch(line, @"^\s*\[(.*\W)?Notify\W"))
                exchanged = true;
            else if (Regex.Match(line, @"^    public ObservableCollection<string> (\w+)") is { Success: true } choices)
                fields.Add(choices.Groups[1].Value);
            else if (exchanged && Regex.Match(line, @"^    private [\w?<>]+ _(\w+)( =.*)?;") is { Success: true } field)
            {
                fields.Add(char.ToUpperInvariant(field.Groups[1].Value[0]) + field.Groups[1].Value[1..]);
                exchanged = false;
            }
        Assert.Equal(Panel.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries), fields);
        Assert.Equal(59, fields.Count);
    }

    [Fact]
    public void Messages_keep_their_order_and_what_they_carry()
    {
        string all = string.Join("\n", Source("Game/Network/WormholeStories.cs"));
        Assert.Equal(["Tell(Session session, ClientId client, string news)", "Hello(Session session, int newsVersion)", "AskRide(Session session, int lane)",
                "Ask(Session session, SkipOnReplicationFail<WormholeDriveDetailModel> panel, string request)", "Say(Session session, string request)"],
            Regex.Matches(all, @"NetworkStory (\w+\(.*\))").Select(m => m.Groups[1].Value));
    }

    private static string[] Source(string file, [CallerFilePath] string here = "") => File.ReadAllLines(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", file));
}
