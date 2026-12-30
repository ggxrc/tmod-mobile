using System;

namespace tModMobile.Domain.Input;

public enum InputPreference
{
    Auto = 0,
    Touch = 1,
    MouseKeyboard = 2
}

public readonly record struct ModeGateState(
    bool IsModEnabled,
    bool IsTouchActive,
    bool IsTelemetryEnabled);

public static class RuntimeModeGate
{
    public static ModeGateState Evaluate(bool modEnabled, InputMode currentMode, bool showDiagnosticOverlay) => new(
        IsModEnabled: modEnabled,
        IsTouchActive: modEnabled && currentMode == InputMode.Touch,
        IsTelemetryEnabled: modEnabled && showDiagnosticOverlay);

    public static bool ShouldOpenMenuSpriteBatch(
        bool isModEnabled,
        bool isTouchActive,
        bool isTelemetryEnabled,
        bool hasTouchMenuContent,
        bool isEditorOpen) =>
        isTelemetryEnabled || (isTouchActive && hasTouchMenuContent) || (isModEnabled && isEditorOpen);
}

public sealed class InputModePolicy
{
    public const float BaseMouseMoveThresholdDp = 12f;
    public const double MoveWindowMs = 250.0;

    private bool _hasLastPos;
    private float _lastX;
    private float _lastY;
    private double _windowStartMs;
    private float _accumulatedDistance;

    public InputMode CurrentMode { get; private set; } = InputMode.MouseKeyboard;
    public InputPreference Preference { get; private set; } = InputPreference.Auto;

    public bool ApplyPreference(InputPreference preference)
    {
        Preference = preference;
        if (preference == InputPreference.Touch)
        {
            ResetMotionAccumulator();
            if (CurrentMode == InputMode.Touch)
                return false;

            CurrentMode = InputMode.Touch;
            return true;
        }

        if (preference == InputPreference.MouseKeyboard)
        {
            ResetMotionAccumulator();
            if (CurrentMode == InputMode.MouseKeyboard)
                return false;

            CurrentMode = InputMode.MouseKeyboard;
            return true;
        }

        return false;
    }

    public bool OnTouchEvent(RawTouchEvent evt)
    {
        _ = evt;
        if (Preference != InputPreference.Auto)
            return false;

        ResetMotionAccumulator();

        if (CurrentMode == InputMode.Touch)
            return false;

        CurrentMode = InputMode.Touch;
        return true;
    }

    public bool OnPointerEvent(RawPointerEvent evt, float responsiveScale)
    {
        if (Preference != InputPreference.Auto)
            return false;

        if (evt.IsSyntheticTouchMouse)
            return false;

        if (evt.IsButtonDown || evt.IsKeyDown)
        {
            ResetMotionAccumulator();
            if (CurrentMode == InputMode.MouseKeyboard)
                return false;

            CurrentMode = InputMode.MouseKeyboard;
            return true;
        }

        if (!float.IsFinite(evt.ScreenX) || !float.IsFinite(evt.ScreenY) || !double.IsFinite(evt.TimestampMs))
            return false;

        if (!_hasLastPos || evt.TimestampMs < _windowStartMs || evt.TimestampMs - _windowStartMs > MoveWindowMs)
        {
            _hasLastPos = true;
            _lastX = evt.ScreenX;
            _lastY = evt.ScreenY;
            _windowStartMs = evt.TimestampMs;
            _accumulatedDistance = 0f;
            return false;
        }

        float dx = evt.ScreenX - _lastX;
        float dy = evt.ScreenY - _lastY;
        _lastX = evt.ScreenX;
        _lastY = evt.ScreenY;
        _accumulatedDistance += MathF.Sqrt(dx * dx + dy * dy);

        float scale = float.IsFinite(responsiveScale) && responsiveScale > 0f
            ? Math.Clamp(responsiveScale, CoordinateMapper.MinResponsiveScale, CoordinateMapper.MaxResponsiveScale)
            : 1f;

        if (CurrentMode == InputMode.Touch && _accumulatedDistance >= BaseMouseMoveThresholdDp * scale)
        {
            ResetMotionAccumulator();
            CurrentMode = InputMode.MouseKeyboard;
            return true;
        }

        return false;
    }

    public void Reset()
    {
        Preference = InputPreference.Auto;
        CurrentMode = InputMode.MouseKeyboard;
        ResetMotionAccumulator();
    }

    private void ResetMotionAccumulator()
    {
        _hasLastPos = false;
        _lastX = 0f;
        _lastY = 0f;
        _windowStartMs = 0.0;
        _accumulatedDistance = 0f;
    }
}
