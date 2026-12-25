#nullable enable
using System;
using tModMobile.Domain.Input;

namespace tModMobile.Domain.ModUi;

public enum ModUiActionKind
{
    None = 0,
    LeftClick,
    RightClick,
    DoubleClick,
    Scroll
}

public readonly record struct ModUiGestureResult(
    ModUiActionKind Action,
    float ScrollDeltaY,
    float LongPressProgress);

public sealed class ModUiGestureTranslator
{
    public const long LongPressThresholdMs = 450;
    public const long DoubleTapWindowMs = 300;
    public const float DragThresholdPx = 10f;

    private bool _down;
    private bool _dragged;
    private bool _longPressFired;
    private long _downTimestampMs;
    private long _lastTapTimestampMs;
    private PointF _lastPos;
    private PointF _downPos;

    public float LongPressProgress { get; private set; }

    public void OnDown(PointF pos, long timestampMs)
    {
        _down = true;
        _dragged = false;
        _longPressFired = false;
        _downTimestampMs = timestampMs;
        _downPos = pos;
        _lastPos = pos;
        LongPressProgress = 0f;
    }

    public ModUiGestureResult OnMove(PointF pos, long timestampMs)
    {
        if (!_down)
            return new ModUiGestureResult(ModUiActionKind.None, 0f, 0f);

        float dx = pos.X - _lastPos.X;
        float dy = pos.Y - _lastPos.Y;
        _lastPos = pos;

        float totalDx = pos.X - _downPos.X;
        float totalDy = pos.Y - _downPos.Y;
        if (!_dragged && (totalDx * totalDx + totalDy * totalDy) > DragThresholdPx * DragThresholdPx)
            _dragged = true;

        if (_dragged)
        {
            LongPressProgress = 0f;
            return new ModUiGestureResult(ModUiActionKind.Scroll, dy, 0f);
        }

        return UpdateHold(timestampMs);
    }

    public ModUiGestureResult UpdateHold(long timestampMs)
    {
        if (!_down || _dragged || _longPressFired)
            return new ModUiGestureResult(ModUiActionKind.None, 0f, LongPressProgress);

        long elapsed = Math.Max(0, timestampMs - _downTimestampMs);
        LongPressProgress = Math.Clamp(elapsed / (float)LongPressThresholdMs, 0f, 1f);
        if (elapsed >= LongPressThresholdMs)
        {
            _longPressFired = true;
            return new ModUiGestureResult(ModUiActionKind.RightClick, 0f, 1f);
        }

        return new ModUiGestureResult(ModUiActionKind.None, 0f, LongPressProgress);
    }

    public ModUiGestureResult OnUp(long timestampMs)
    {
        if (!_down)
            return new ModUiGestureResult(ModUiActionKind.None, 0f, 0f);

        bool wasDragged = _dragged;
        bool wasLongPress = _longPressFired;
        _down = false;
        _dragged = false;
        _longPressFired = false;
        LongPressProgress = 0f;

        if (wasDragged || wasLongPress)
            return new ModUiGestureResult(ModUiActionKind.None, 0f, 0f);

        if (_lastTapTimestampMs > 0 && (timestampMs - _lastTapTimestampMs) <= DoubleTapWindowMs)
        {
            _lastTapTimestampMs = 0;
            return new ModUiGestureResult(ModUiActionKind.DoubleClick, 0f, 0f);
        }

        _lastTapTimestampMs = timestampMs;
        return new ModUiGestureResult(ModUiActionKind.LeftClick, 0f, 0f);
    }
}

public sealed class ImeFocusDebouncer
{
    public const long DebounceMs = 180;
    private long _lastTransitionMs;

    public bool IsTextInputActive { get; private set; }
    public bool MirrorBarVisible => IsTextInputActive;

    public bool? Update(bool desiredFocused, long timestampMs)
    {
        if (desiredFocused == IsTextInputActive)
            return null;

        if (_lastTransitionMs > 0 && (timestampMs - _lastTransitionMs) < DebounceMs)
            return null;

        IsTextInputActive = desiredFocused;
        _lastTransitionMs = timestampMs;
        return desiredFocused;
    }

    public void ForceToggle(long timestampMs)
    {
        IsTextInputActive = !IsTextInputActive;
        _lastTransitionMs = timestampMs;
    }
}

public sealed class VirtualCursorState
{
    public float X { get; private set; }
    public float Y { get; private set; }
    public bool DragLock { get; set; }

    public void SetPosition(float x, float y, float maxWidth, float maxHeight)
    {
        X = Math.Clamp(x, 0f, Math.Max(1f, maxWidth - 1f));
        Y = Math.Clamp(y, 0f, Math.Max(1f, maxHeight - 1f));
    }

    public void MoveBy(float dx, float dy, float maxWidth, float maxHeight)
    {
        SetPosition(X + dx, Y + dy, maxWidth, maxHeight);
    }
}

public static class SafeAreaViewportAdapter
{
    public static RectF ClampActionBar(RectF bar, RectF safeArea)
    {
        if (safeArea.Width <= 0f || safeArea.Height <= 0f)
            return bar;

        float x = Math.Clamp(bar.X, safeArea.X, Math.Max(safeArea.X, safeArea.X + safeArea.Width - bar.Width));
        float y = Math.Clamp(bar.Y, safeArea.Y, Math.Max(safeArea.Y, safeArea.Y + safeArea.Height - bar.Height));
        return new RectF(x, y, bar.Width, bar.Height);
    }
}
