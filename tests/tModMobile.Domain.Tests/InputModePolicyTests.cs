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

    [Fact]
    public void ManualPreference_SurvivesOpposingTouchAndPointerEvents()
    {
        var policy = new InputModePolicy();

        Assert.True(policy.ApplyPreference(InputPreference.Touch));
        Assert.Equal(InputMode.Touch, policy.CurrentMode);
        Assert.False(policy.OnPointerEvent(new RawPointerEvent(false, true, true, 100f, 100f, 10), 1f));
        Assert.False(policy.OnPointerEvent(new RawPointerEvent(false, false, false, 900f, 100f, 20), 1f));
        Assert.Equal(InputMode.Touch, policy.CurrentMode);

        Assert.True(policy.ApplyPreference(InputPreference.MouseKeyboard));
        Assert.Equal(InputMode.MouseKeyboard, policy.CurrentMode);
        Assert.False(policy.OnTouchEvent(new RawTouchEvent(1, TouchPhase.Down, 0.5f, 0.5f, 1f, 30)));
        Assert.Equal(InputMode.MouseKeyboard, policy.CurrentMode);

        // Returning to Auto re-enables automatic switching
        Assert.False(policy.ApplyPreference(InputPreference.Auto));
        Assert.True(policy.OnTouchEvent(new RawTouchEvent(2, TouchPhase.Down, 0.5f, 0.5f, 1f, 40)));
        Assert.Equal(InputMode.Touch, policy.CurrentMode);
    }

    [Fact]
    public void WindowBoundary250MsInclusive_AndThreshold12TimesScale()
    {
        var policy = new InputModePolicy();
        policy.OnTouchEvent(new RawTouchEvent(1, TouchPhase.Down, 0.5f, 0.5f, 1f, 0));

        // Scale = 2 -> threshold = 24px. 23.9px at 249ms stays in Touch.
        Assert.False(policy.OnPointerEvent(new RawPointerEvent(false, false, false, 100f, 100f, 1000), 2f));
        Assert.False(policy.OnPointerEvent(new RawPointerEvent(false, false, false, 123.9f, 100f, 1249), 2f));
        Assert.Equal(InputMode.Touch, policy.CurrentMode);

        // +0.1px at exactly 250ms (1250 - 1000 == 250) crosses 24px -> switches!
        Assert.True(policy.OnPointerEvent(new RawPointerEvent(false, false, false, 124.0f, 100f, 1250), 2f));
        Assert.Equal(InputMode.MouseKeyboard, policy.CurrentMode);

        // At 251ms, window resets instead of summing.
        policy.OnTouchEvent(new RawTouchEvent(2, TouchPhase.Down, 0.5f, 0.5f, 1f, 2000));
        Assert.False(policy.OnPointerEvent(new RawPointerEvent(false, false, false, 100f, 100f, 2000), 1f));
        Assert.False(policy.OnPointerEvent(new RawPointerEvent(false, false, false, 111.5f, 100f, 2100), 1f));
        Assert.False(policy.OnPointerEvent(new RawPointerEvent(false, false, false, 112.5f, 100f, 2251), 1f));
        Assert.Equal(InputMode.Touch, policy.CurrentMode);
    }

    [Fact]
    public void InvalidScaleDefaultsToOne_AndNonFiniteInputDoesNotAlterMode()
    {
        var policy = new InputModePolicy();
        policy.OnTouchEvent(new RawTouchEvent(1, TouchPhase.Down, 0.5f, 0.5f, 1f, 0));

        // Non-finite inputs are ignored
        Assert.False(policy.OnPointerEvent(new RawPointerEvent(false, false, false, float.NaN, 100f, 10), 1f));
        Assert.False(policy.OnPointerEvent(new RawPointerEvent(false, false, false, 100f, float.PositiveInfinity, 20), 1f));
        Assert.False(policy.OnPointerEvent(new RawPointerEvent(false, false, false, 100f, 100f, double.NaN), 1f));
        Assert.Equal(InputMode.Touch, policy.CurrentMode);

        // Invalid scale (-1f) falls back to 1f -> threshold = 12px (not 6px from MinResponsiveScale).
        Assert.False(policy.OnPointerEvent(new RawPointerEvent(false, false, false, 100f, 100f, 100), -1f));
        Assert.False(policy.OnPointerEvent(new RawPointerEvent(false, false, false, 111f, 100f, 150), -1f));
        Assert.Equal(InputMode.Touch, policy.CurrentMode);

        Assert.True(policy.OnPointerEvent(new RawPointerEvent(false, false, false, 112f, 100f, 180), float.NaN));
        Assert.Equal(InputMode.MouseKeyboard, policy.CurrentMode);
    }

    [Theory]
    [InlineData(false, InputMode.MouseKeyboard, false, false, false, false)]
    [InlineData(false, InputMode.MouseKeyboard, true, false, false, false)]
    [InlineData(false, InputMode.Touch, false, false, false, false)]
    [InlineData(false, InputMode.Touch, true, false, false, false)]
    [InlineData(true, InputMode.MouseKeyboard, false, true, false, false)]
    [InlineData(true, InputMode.MouseKeyboard, true, true, false, true)]
    [InlineData(true, InputMode.Touch, false, true, true, false)]
    [InlineData(true, InputMode.Touch, true, true, true, true)]
    public void RuntimeModeGate_Evaluate_MatchesTruthTable(
        bool modEnabled,
        InputMode currentMode,
        bool showDiag,
        bool expectedModEnabled,
        bool expectedTouchActive,
        bool expectedTelemetryEnabled)
    {
        ModeGateState state = RuntimeModeGate.Evaluate(modEnabled, currentMode, showDiag);
        Assert.Equal(expectedModEnabled, state.IsModEnabled);
        Assert.Equal(expectedTouchActive, state.IsTouchActive);
        Assert.Equal(expectedTelemetryEnabled, state.IsTelemetryEnabled);
    }

    [Theory]
    [InlineData(true, false, false, true, false, false)]
    [InlineData(true, false, true, false, false, true)]
    [InlineData(true, true, false, true, false, true)]
    [InlineData(true, true, false, false, false, false)]
    [InlineData(true, false, false, false, true, true)]
    [InlineData(false, false, false, true, true, false)]
    public void RuntimeModeGate_ShouldOpenMenuSpriteBatch_MatchesTruthTable(
        bool isModEnabled,
        bool isTouchActive,
        bool isTelemetryEnabled,
        bool hasTouchMenuContent,
        bool isEditorOpen,
        bool expected)
    {
        bool actual = RuntimeModeGate.ShouldOpenMenuSpriteBatch(
            isModEnabled,
            isTouchActive,
            isTelemetryEnabled,
            hasTouchMenuContent,
            isEditorOpen);
        Assert.Equal(expected, actual);
    }
}
