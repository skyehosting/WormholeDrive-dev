using System.Reflection;
using WormholeDrive.Game.Drive;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>What the plugin's server knows and no panel tells: the openings that stand, and the trips under way.</summary>
internal sealed class Backstage(Session world)
{
    private static readonly FieldInfo Holes = Field("_holes"), Runner = Field("_trips"), Clock = Field("_now");

    private WormholeServer Server => WormholeServer.For(world) ?? throw new StopTest("wormholes don't run in this world");

    private static readonly FieldInfo Config = Field("_config"), Asks = Field("_requests");

    /// <summary>The server's rules as they are for this drive.</summary>
    public static WormholeConfig RulesFor(WormholeDriveComponent drive) => ((ConfigFile)Config.GetValue(new Backstage(drive.World).Server)!).Current.For(drive.Size);

    /// <summary>Presses one of the panel's own buttons, the way a hotbar does.</summary>
    public void Press(Panel panel, string what, string? id = null) => ((Requests)Asks.GetValue(Server)!).Pressed(panel.Drive, new Request(what) { Id = id });

    /// <summary>The colour the server has told the lights of a drive to have; off as long as nobody is near enough to see them.</summary>
    public Lamp LampOf(Panel panel)
    {
        object lights = Lights.GetValue(Server)!;
        var told = (System.Collections.IDictionary)(lights.GetType().GetField("_told", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(lights) ?? throw new StopTest("where the server keeps what it told the lights has another name now"));
        return told[panel.Drive] is (DriveLight light, double) ? light.Lamp : Lamp.Off;
    }

    private static readonly FieldInfo Lights = Field("_lights");

    /// <summary>The time the server goes by for its openings.</summary>
    public double Now => (double)Clock.GetValue(Server)!;

    /// <summary>The wormhole a drive holds or has opened; null once it is gone.</summary>
    public Wormhole? Of(Panel drive) => ((List<Wormhole>)Holes.GetValue(Server)!).FirstOrDefault(h => !h.Closing && (h.Drive == drive.Drive || h.Partner == drive.Drive));

    public Trip? TripOf(Entity grid) => ((TripRunner)Runner.GetValue(Server)!).Trips.FirstOrDefault(t => t.Group.Members.Contains(grid));

    private static FieldInfo Field(string name) => typeof(WormholeServer).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new StopTest($"the server's {name} has another name now");
}
