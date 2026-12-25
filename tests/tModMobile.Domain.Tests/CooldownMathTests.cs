using tModMobile.Domain.Hud;
using Xunit;

namespace tModMobile.Domain.Tests;

public class CooldownMathTests
{
    [Fact]
    public void Evaluate_InactiveWhenRemainingZeroOrNegative()
    {
        CooldownState zero = CooldownMath.Evaluate(0, 3600);
        Assert.False(zero.IsActive);
        Assert.Equal(0f, zero.Fraction);
        Assert.Equal(0, zero.SecondsRemaining);
        Assert.Equal(0, zero.RadialFrameIndex);

        CooldownState negative = CooldownMath.Evaluate(-12, 3600);
        Assert.False(negative.IsActive);
        Assert.Equal(0f, negative.Fraction);
        Assert.Equal(0, negative.SecondsRemaining);
        Assert.Equal(0, negative.RadialFrameIndex);
    }

    [Fact]
    public void Evaluate_UsesFloatingPointDivision_ForPartialTicks()
    {
        CooldownState half = CooldownMath.Evaluate(1800, 3600);
        Assert.True(half.IsActive);
        Assert.Equal(0.5f, half.Fraction);
        Assert.Equal(30, half.SecondsRemaining);
        Assert.Equal(3, half.RadialFrameIndex);
    }

    [Fact]
    public void Evaluate_RoundsSecondsUpWithCeiling()
    {
        CooldownState state = CooldownMath.Evaluate(61, 3600);
        Assert.True(state.IsActive);
        Assert.Equal(2, state.SecondsRemaining);
    }

    [Fact]
    public void Evaluate_ClampsWhenRemainingExceedsBaselineOrBaselineNonPositive()
    {
        CooldownState overBaseline = CooldownMath.Evaluate(4000, 3600);
        Assert.True(overBaseline.IsActive);
        Assert.Equal(1f, overBaseline.Fraction);
        Assert.Equal(7, overBaseline.RadialFrameIndex);

        CooldownState zeroBaseline = CooldownMath.Evaluate(120, 0);
        Assert.True(zeroBaseline.IsActive);
        Assert.Equal(1f, zeroBaseline.Fraction);
        Assert.Equal(2, zeroBaseline.SecondsRemaining);
        Assert.Equal(7, zeroBaseline.RadialFrameIndex);
    }

    [Fact]
    public void Evaluate_TinyRemaining_ClampsRadialFrameToZero()
    {
        CooldownState tiny = CooldownMath.Evaluate(1, 3600);
        Assert.True(tiny.IsActive);
        Assert.Equal(1, tiny.SecondsRemaining);
        Assert.Equal(0, tiny.RadialFrameIndex);
    }
}
