using tModMobile.Domain.Input;
using Xunit;

namespace tModMobile.Domain.Tests;

public class InputModePolicyTests
{
    [Fact]
    public void StartsInMouseKeyboard_AndFlipsToTouchOnce()
    {
        var policy = new InputModePolicy();
        Assert.Equal(InputMode.MouseKeyboard, policy.CurrentMode);

        Assert.True(policy.OnTouchEvent(new RawTouchEvent(1, TouchPhase.Down, 0.5f, 0.5f, 1f, 100)));
        Assert.Equal(InputMode.Touch, policy.CurrentMode);

        Assert.False(policy.OnTouchEvent(new RawTouchEvent(1, TouchPhase.Move, 0.52f, 0.5f, 1f, 116)));
        Assert.Equal(InputMode.Touch, policy.CurrentMode);
    }

    [Fact]
    public void IgnoresSyntheticTouchMouseEvents()
    {
        var policy = new InputModePolicy();
        policy.OnTouchEvent(new RawTouchEvent(1, TouchPhase.Down, 0.5f, 0.5f, 1f, 100));

        Assert.False(policy.OnPointerEvent(new RawPointerEvent(true, true, false, 500f, 500f, 110), 1f));
        Assert.False(policy.OnPointerEvent(new RawPointerEvent(true, false, false, 900f, 500f, 120), 1f));
        Assert.Equal(InputMode.Touch, policy.CurrentMode);
    }

    [Fact]
    public void IgnoresSmallPhysicalMouseJitter_AndSwitchesOnSustainedMotion()
    {
        var policy = new InputModePolicy();
        policy.OnTouchEvent(new RawTouchEvent(1, TouchPhase.Down, 0.5f, 0.5f, 1f, 0));

        // First move establishes baseline; 4px jitter stays below 12px threshold at 1080p.
        Assert.False(policy.OnPointerEvent(new RawPointerEvent(false, false, false, 100f, 100f, 10), 1f));
        Assert.False(policy.OnPointerEvent(new RawPointerEvent(false, false, false, 104f, 100f, 30), 1f));
        Assert.Equal(InputMode.Touch, policy.CurrentMode);

        // Additional 9px within 250ms crosses 12px threshold (4 + 9 = 13).
        Assert.True(policy.OnPointerEvent(new RawPointerEvent(false, false, false, 113f, 100f, 60), 1f));
        Assert.Equal(InputMode.MouseKeyboard, policy.CurrentMode);
    }

    [Fact]
    public void SwitchesImmediatelyOnPhysicalButtonOrKey()
    {
        var policy = new InputModePolicy();
        policy.OnTouchEvent(new RawTouchEvent(1, TouchPhase.Down, 0.5f, 0.5f, 1f, 0));
        Assert.True(policy.OnPointerEvent(new RawPointerEvent(false, true, false, 100f, 100f, 10), 1f));
        Assert.Equal(InputMode.MouseKeyboard, policy.CurrentMode);

        policy.OnTouchEvent(new RawTouchEvent(2, TouchPhase.Down, 0.5f, 0.5f, 1f, 20));
        Assert.True(policy.OnPointerEvent(new RawPointerEvent(false, false, true, 100f, 100f, 30), 1f));
        Assert.Equal(InputMode.MouseKeyboard, policy.CurrentMode);
    }

    [Fact]
    public void StaleMovementOutsideWindow_ResetsAccumulator()
    {
        var policy = new InputModePolicy();
        policy.OnTouchEvent(new RawTouchEvent(1, TouchPhase.Down, 0.5f, 0.5f, 1f, 0));

        Assert.False(policy.OnPointerEvent(new RawPointerEvent(false, false, false, 100f, 100f, 10), 1f));
        Assert.False(policy.OnPointerEvent(new RawPointerEvent(false, false, false, 110f, 100f, 50), 1f));

        // 300ms later (> 250ms window): resets baseline instead of summing 10 + 10.
        Assert.False(policy.OnPointerEvent(new RawPointerEvent(false, false, false, 120f, 100f, 400), 1f));
        Assert.Equal(InputMode.Touch, policy.CurrentMode);

        policy.Reset();
        Assert.Equal(InputMode.MouseKeyboard, policy.CurrentMode);
    }
}
