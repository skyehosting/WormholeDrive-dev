using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>The setting for the Citizen tunnel at half the shading: off unless asked for, and never on by a slip of the pen.</summary>
public class TunnelShadingTests
{
    [Fact]
    public void It_comes_switched_off() => Assert.Equal(TunnelShading.Full, new EffectSettings().TunnelShading);

    [Theory]
    [InlineData("Half", "Half")]
    [InlineData(" half ", "Half")]
    [InlineData("HALF", "Half")]
    [InlineData("full", "Full")]
    [InlineData("", "Full")]
    [InlineData("nonsense", "Full")]
    [InlineData(null, "Full")]
    public void What_is_written_is_one_of_the_two(string? written, string meant) =>
        Assert.Equal(meant, new EffectSettings { TunnelShading = written! }.Sane().TunnelShading);
}
