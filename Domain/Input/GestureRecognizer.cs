#nullable enable
using System;
using System.Collections.Generic;

namespace tModMobile.Domain.Input;

public enum GestureKind
{
    None,
    Tap,
    DoubleTap,
    LongPressStart,
    DragStart,
    DragMove
}

public readonly record struct GestureEvent(
    long FingerId,
    TouchLayer Owner,
    GestureKind Kind,
    PointF ScreenPos,
    PointF Delta);

public sealed class GestureRecognizer
{
    public const float BaseDragThresholdDp = 14f;
    public const double DoubleTapWindowMs = 300.0;
    public const float BaseDoubleTapRadiusDp = 42f;
    public const float BasePinchDeadzoneDp = 4f;

    private sealed class FingerState
    {
        public TouchLayer Owner;
        public PointF StartScreen;
        public PointF LastScreen;
        public double DownTimestampMs;
        public bool IsDragging;
        public bool LongPressFired;
    }

    private readonly Dictionary<long, FingerState> _states = new();

    private bool _hasLastTap;
    private double _lastTapTimestampMs;
    private PointF _lastTapPos;
    private TouchLayer _lastTapOwner;

    private readonly Dictionary<TouchLayer, float> _pinchBaselines = new();

    public bool Update(
        RawTouchEvent evt,
        PointF screenPos,
        TouchLayer owner,
        float responsiveScale,
        int longPressMs,
        out GestureEvent gesture)
    {
        float scale = SanitizeScale(responsiveScale);
        gesture = new GestureEvent(evt.FingerId, owner, GestureKind.None, screenPos, default);

        switch (evt.Phase)
        {
            case TouchPhase.Down:
                _states[evt.FingerId] = new FingerState
                {
                    Owner = owner,
                    StartScreen = screenPos,
                    LastScreen = screenPos,
                    DownTimestampMs = evt.TimestampMs,
                    IsDragging = false,
                    LongPressFired = false
                };
                return false;

            case TouchPhase.Move:
            {
                if (!_states.TryGetValue(evt.FingerId, out FingerState? state))
                {
                    _states[evt.FingerId] = new FingerState
                    {
                        Owner = owner,
                        StartScreen = screenPos,
                        LastScreen = screenPos,
                        DownTimestampMs = evt.TimestampMs
                    };
                    return false;
                }

                float dxFromStart = screenPos.X - state.StartScreen.X;
                float dyFromStart = screenPos.Y - state.StartScreen.Y;
                float distFromStart = MathF.Sqrt(dxFromStart * dxFromStart + dyFromStart * dyFromStart);
                var frameDelta = new PointF(screenPos.X - state.LastScreen.X, screenPos.Y - state.LastScreen.Y);

                if (!state.IsDragging && distFromStart >= BaseDragThresholdDp * scale)
                {
                    state.IsDragging = true;
                    state.LastScreen = screenPos;
                    gesture = new GestureEvent(evt.FingerId, state.Owner, GestureKind.DragStart, screenPos, frameDelta);
                    return true;
                }

                if (state.IsDragging)
                {
                    state.LastScreen = screenPos;
                    gesture = new GestureEvent(evt.FingerId, state.Owner, GestureKind.DragMove, screenPos, frameDelta);
                    return true;
                }

                state.LastScreen = screenPos;
                return false;
            }

            case TouchPhase.Up:
            {
                if (!_states.Remove(evt.FingerId, out FingerState? state))
                    return false;

                if (state.IsDragging || state.LongPressFired)
                    return false;

                float dt = (float)(evt.TimestampMs - _lastTapTimestampMs);
                float dx = screenPos.X - _lastTapPos.X;
                float dy = screenPos.Y - _lastTapPos.Y;
                float dist = MathF.Sqrt(dx * dx + dy * dy);

                if (_hasLastTap &&
                    state.Owner == _lastTapOwner &&
                    dt >= 0f &&
                    dt <= DoubleTapWindowMs &&
                    dist <= BaseDoubleTapRadiusDp * scale)
                {
                    _hasLastTap = false;
                    gesture = new GestureEvent(evt.FingerId, state.Owner, GestureKind.DoubleTap, screenPos, default);
                    return true;
                }

                _hasLastTap = true;
                _lastTapTimestampMs = evt.TimestampMs;
                _lastTapPos = screenPos;
                _lastTapOwner = state.Owner;
                gesture = new GestureEvent(evt.FingerId, state.Owner, GestureKind.Tap, screenPos, default);
                return true;
            }

            case TouchPhase.Cancel:
            default:
                if (_states.Remove(evt.FingerId, out FingerState? cancelled))
                    _pinchBaselines.Remove(cancelled.Owner);
                else
                    _pinchBaselines.Remove(owner);
                return false;
        }
    }

    public void CheckLongPresses(
        double nowMs,
        float responsiveScale,
        int longPressMs,
        List<GestureEvent> output)
    {
        _ = SanitizeScale(responsiveScale);
        int thresholdMs = longPressMs > 0 ? longPressMs : 450;

        foreach (var pair in _states)
        {
            FingerState state = pair.Value;
            if (state.IsDragging || state.LongPressFired)
                continue;

            if (nowMs - state.DownTimestampMs >= thresholdMs)
            {
                state.LongPressFired = true;
                output.Add(new GestureEvent(pair.Key, state.Owner, GestureKind.LongPressStart, state.LastScreen, default));
            }
        }
    }

    public float ComputePinchDelta(IReadOnlyCollection<ActiveFinger> fingers, float responsiveScale, TouchLayer targetLayer = TouchLayer.World)
    {
        float scale = SanitizeScale(responsiveScale);
        int count = 0;
        ActiveFinger first = default;
        ActiveFinger second = default;

        foreach (ActiveFinger finger in fingers)
        {
            if (finger.Owner != targetLayer)
                continue;

            if (count == 0)
                first = finger;
            else if (count == 1)
                second = finger;
            else
            {
                _pinchBaselines.Remove(targetLayer);
                return 0f;
            }

            count++;
        }

        if (count != 2)
        {
            _pinchBaselines.Remove(targetLayer);
            return 0f;
        }

        float dx = second.CurrentScreen.X - first.CurrentScreen.X;
        float dy = second.CurrentScreen.Y - first.CurrentScreen.Y;
        float distance = MathF.Sqrt(dx * dx + dy * dy);
        if (!float.IsFinite(distance))
        {
            _pinchBaselines.Remove(targetLayer);
            return 0f;
        }

        if (!_pinchBaselines.TryGetValue(targetLayer, out float lastDistance))
        {
            _pinchBaselines[targetLayer] = distance;
            return 0f;
        }

        float rawDelta = distance - lastDistance;
        if (MathF.Abs(rawDelta) < BasePinchDeadzoneDp * scale)
            return 0f;

        _pinchBaselines[targetLayer] = distance;
        return rawDelta / scale;
    }

    public void Reset()
    {
        _states.Clear();
        _hasLastTap = false;
        _pinchBaselines.Clear();
    }

    private static float SanitizeScale(float scale) =>
        float.IsFinite(scale)
            ? Math.Clamp(scale, CoordinateMapper.MinResponsiveScale, CoordinateMapper.MaxResponsiveScale)
            : 1f;
}
