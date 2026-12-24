using tModMobile.Domain.Input;
using Xunit;

namespace tModMobile.Domain.Tests;

public class JoystickKinematicsTests
{
    [Fact]
    public void InsideDeadzone_ReturnsZeroAndInDeadzoneTrue()
    {
        StickOutput output = JoystickKinematics.Evaluate(10f, 0f, 100f, 0.15f);
        Assert.True(output.InDeadzone);
        Assert.Equal(0f, output.X);
        Assert.Equal(0f, output.Y);
        Assert.Equal(0f, output.Magnitude);
    }

    [Fact]
    public void AtMaxRadius_ReturnsUnitVector()
    {
        StickOutput output = JoystickKinematics.Evaluate(100f, 0f, 100f, 0.15f);
        Assert.False(output.InDeadzone);
        Assert.Equal(1f, output.X, 4);
        Assert.Equal(0f, output.Y, 4);
        Assert.Equal(1f, output.Magnitude, 4);
    }

    [Fact]
    public void BeyondMaxRadius_ClampsMagnitudeToOne()
    {
        StickOutput output = JoystickKinematics.Evaluate(200f, 200f, 100f, 0.2f);
        Assert.False(output.InDeadzone);
        Assert.Equal(1f, output.Magnitude, 4);
        Assert.Equal(0.7071f, output.X, 3);
        Assert.Equal(0.7071f, output.Y, 3);
    }

    [Fact]
    public void RescalesSmoothlyOutsideDeadzone()
    {
        StickOutput output = JoystickKinematics.Evaluate(60f, 0f, 100f, 0.2f);
        Assert.False(output.InDeadzone);
        Assert.Equal(0.5f, output.Magnitude, 4);
        Assert.Equal(0.5f, output.X, 4);
        Assert.Equal(0f, output.Y, 4);
    }

    [Theory]
    [InlineData(float.NaN, 0f, 100f)]
    [InlineData(10f, float.PositiveInfinity, 100f)]
    [InlineData(10f, 10f, 0f)]
    [InlineData(10f, 10f, -50f)]
    public void SanitizesInvalidInputs(float dx, float dy, float maxRadius)
    {
        StickOutput output = JoystickKinematics.Evaluate(dx, dy, maxRadius);
        Assert.True(output.InDeadzone);
        Assert.Equal(0f, output.Magnitude);
    }
}
