using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>The living armour of a Prototech drive: its plates open as they were designed to, breathe while it is ready, and never jump.</summary>
public class ArmourTests
{
    /// <summary>One spot on a plate, where the design itself has it (tools/content/drives/proto_armour.py, Scale.placed).</summary>
    /// <param name="plate">Its name; then how it moves; how it hangs on the drive, and where; how far it is open; where the spot is then.</param>
    [Theory]
    [InlineData("JawUp", 0, 0.125, 0.06, -4.2, 149.25, false, -1.68388, 1.20192, 0.55000, 0.1, -2.01980, 1.05270, 0.15000)]
    [InlineData("JawUp", 0, 0.125, 0.06, -4.2, 149.25, true, 1.93388, 1.20192, -0.30000, 0.1, 2.26980, 1.05270, 0.10000)]
    [InlineData("JawUp", 0, 0.125, 0.06, -4.2, 149.25, false, -1.68388, 1.20192, 0.55000, 0.37, -2.06063, 1.09657, 0.15580)]
    [InlineData("JawUp", 0, 0.125, 0.06, -4.2, 149.25, true, 1.93388, 1.20192, -0.30000, 1, 2.28840, 1.27179, 0.04000)]
    [InlineData("FangUp", 0, 0.16, 0, -3, 122, false, -0.99263, 1.91038, 2.30500, 1, -1.33457, 2.13585, 1.90500)]
    [InlineData("BrowUp", 0, 0.17, -0.05, 0, 119.25, true, 1.15308, 1.96208, 2.59500, 1, 1.59562, 2.13832, 3.04500)]
    [InlineData("Corner", -10, 0, 0, 0, 135, false, -1.48104, 1.49588, -3.36500, 0.37, -1.85255, 1.44313, -3.75126)]
    [InlineData("Corner", -10, 0, 0, 0, 135, false, -1.48104, 1.49588, -3.36500, 1, -1.88156, 1.47214, -3.72419)]
    [InlineData("HeelUp", 8, 0, 0, 0, 135, false, -1.11950, 1.83713, 3.61589, 1, -1.43231, 1.72568, 3.19195)]
    [InlineData("SpineMiddle", 4.1, 0, 0, 0, 90, false, 0.12500, 2.23000, -1.37500, 1, -0.17500, 2.40089, -1.78828)]
    public void A_plate_opens_the_way_it_was_designed(string plate, double swing, double lift, double slide, double turn, double turned, bool about, double x, double y, double z, double open, double toX, double toY, double toZ)
    {
        Quaternion hung = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)(turned * Math.PI / 180));
        if (about)
            hung = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)Math.PI) * hung;
        (Vector3 at, Quaternion lies) = new PlateWay(swing, lift, slide, turn).Open(new Vector3((float)x, (float)y, (float)z), hung, open);
        Vector3 spot = at + lies * new Vector3(0.2f, 0.3f, -0.4f);
        Assert.True((spot - new Vector3((float)toX, (float)toY, (float)toZ)).Length() < 0.0005f, $"{plate}: {spot}");
    }

    [Fact]
    public void Shut_a_plate_lies_where_the_game_hung_it()
    {
        Quaternion hung = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 2);
        Assert.All(PlateTable.Ways.Values, way =>
        {
            (Vector3 at, Quaternion lies) = way.Open(new Vector3(1, 2, 3), hung, 0);
            Assert.True((at - new Vector3(1, 2, 3)).Length() < 1e-5f && Math.Abs(Math.Abs(Quaternion.Dot(lies, hung)) - 1) < 1e-5f);
        });
    }

    [Fact]
    public void White_and_black_plates_move_alike()
    {
        PlateWay[] all = [.. PlateTable.Ways.Values];
        Assert.Equal(30, all.Length);
        Assert.Equal(all[..15], all[15..]);
    }

    [Fact]
    public void Without_power_the_plates_lie_still_and_they_never_jump()
    {
        var armour = new ArmourBreath();
        double before = 0;
        var states = new[] { Lamp.Off, Lamp.Ready, Lamp.Active, Lamp.Recharging, Lamp.Ready, Lamp.Off };
        for (int i = 0; i < 6 * 5 * 60; i++)
        {
            Lamp now = states[i / 300];
            armour.Move(now, 1000 + i / 60.0);
            double open = armour.Open(0.3);
            Assert.InRange(open, 0, 1);
            Assert.True(Math.Abs(open - before) < 0.04, $"{now} after {i} pictures: from {before} to {open}");
            before = open;
            if (i % 300 == 299)
                Assert.True(now switch { Lamp.Off => open == 0 && armour.Still, Lamp.Active => open >= 0.9, _ => open <= 0.13 }, $"{now}: {open}");
        }
    }

    [Fact]
    public void They_breathe_one_after_another()
    {
        var armour = new ArmourBreath();
        for (double t = 0; t < 3; t += 0.1)
            armour.Move(Lamp.Ready, t);
        double[] now = [.. Enumerable.Range(0, 11).Select(i => armour.Open(i / 10.0))];
        Assert.True(now.Max() > 0.1 && now.Min() < 0.02);
    }

    [Fact]
    public void A_long_pause_opens_them_at_once()
    {
        var armour = new ArmourBreath();
        armour.Move(Lamp.Ready, 1);
        armour.Move(Lamp.Active, 500);
        Assert.True(armour.Open(0) >= 0.9);
    }
}
