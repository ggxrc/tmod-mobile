#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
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
    public const int MinLongPressMs = 200;
    public const int MaxLongPressMs = 1000;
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

    public static int ClampLongPressMs(int longPressMs) =>
        Math.Clamp(longPressMs, MinLongPressMs, MaxLongPressMs);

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

    public ModUiGestureResult OnMove(PointF pos, long timestampMs, int longPressMs = (int)LongPressThresholdMs)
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

        return UpdateHold(timestampMs, longPressMs);
    }

    public ModUiGestureResult UpdateHold(long timestampMs, int longPressMs = (int)LongPressThresholdMs)
    {
        if (!_down || _dragged || _longPressFired)
            return new ModUiGestureResult(ModUiActionKind.None, 0f, LongPressProgress);

        int threshold = ClampLongPressMs(longPressMs);
        long elapsed = Math.Max(0, timestampMs - _downTimestampMs);
        LongPressProgress = Math.Clamp(elapsed / (float)threshold, 0f, 1f);
        if (elapsed >= threshold)
        {
            _longPressFired = true;
            return new ModUiGestureResult(ModUiActionKind.RightClick, 0f, 1f);
        }

        return new ModUiGestureResult(ModUiActionKind.None, 0f, LongPressProgress);
    }

    public void Cancel()
    {
        _down = false;
        _dragged = false;
        _longPressFired = false;
        _lastTapTimestampMs = 0;
        LongPressProgress = 0f;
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
    public bool IsActive { get; private set; }
    public bool DragLock { get; set; }

    public bool SyncEnabled(bool enabled)
    {
        if (enabled)
        {
            IsActive = true;
            return false;
        }

        IsActive = false;
        bool releasedDrag = DragLock;
        DragLock = false;
        return releasedDrag;
    }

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

    public static PointF ProjectPoint(PointF point, RectF fromBounds, RectF toBounds)
    {
        if (fromBounds.Width <= 0f || fromBounds.Height <= 0f ||
            toBounds.Width <= 0f || toBounds.Height <= 0f)
        {
            return point;
        }

        float nx = (point.X - fromBounds.X) / fromBounds.Width;
        float ny = (point.Y - fromBounds.Y) / fromBounds.Height;
        return new PointF(toBounds.X + nx * toBounds.Width, toBounds.Y + ny * toBounds.Height);
    }

    public static bool ShouldCancelGestureOnViewportChange(
        ViewportSnapshot previous,
        ViewportSnapshot current,
        RectF previousSafeArea,
        RectF currentSafeArea)
    {
        return MathF.Abs(previous.ScreenWidth - current.ScreenWidth) > 0.5f ||
               MathF.Abs(previous.ScreenHeight - current.ScreenHeight) > 0.5f ||
               MathF.Abs(previous.MainUiScale - current.MainUiScale) > 0.001f ||
               MathF.Abs(previousSafeArea.X - currentSafeArea.X) > 0.5f ||
               MathF.Abs(previousSafeArea.Y - currentSafeArea.Y) > 0.5f ||
               MathF.Abs(previousSafeArea.Width - currentSafeArea.Width) > 0.5f ||
               MathF.Abs(previousSafeArea.Height - currentSafeArea.Height) > 0.5f;
    }
}

public static class ModUiLayerPlanner
{
    public static int FindInsertIndex(IReadOnlyList<string> layerNames, string anchorName)
    {
        for (int i = 0; i < layerNames.Count; i++)
        {
            if (string.Equals(layerNames[i], anchorName, StringComparison.Ordinal))
                return i;
        }

        return layerNames.Count;
    }

    public static List<T> InsertPreservingOrder<T>(
        IReadOnlyList<T> layers,
        Func<T, string> getName,
        string anchorName,
        T overlayLayer)
    {
        var result = new List<T>(layers.Count + 1);
        int insertIndex = layers.Count;
        for (int i = 0; i < layers.Count; i++)
        {
            if (insertIndex == layers.Count && string.Equals(getName(layers[i]), anchorName, StringComparison.Ordinal))
                insertIndex = i;
        }

        for (int i = 0; i < layers.Count; i++)
        {
            if (i == insertIndex)
                result.Add(overlayLayer);
            result.Add(layers[i]);
        }

        if (insertIndex == layers.Count)
            result.Add(overlayLayer);

        return result;
    }
}

public enum ImeTextOwnerKind
{
    None = 0,
    PlayerChat,
    Sign,
    Chest,
    KnownModField,
    UnknownOrSensitive
}

public sealed class ImeTextOwnerState
{
    public ImeTextOwnerKind OwnerKind { get; private set; }
    public string OwnerId { get; private set; } = string.Empty;
    public bool IsFocused { get; private set; }
    public bool IsSensitive { get; private set; }
    public bool IsObscured { get; private set; }
    public bool IsComposing { get; private set; }
    public bool PendingConfirmValid { get; private set; }
    public string MirrorText { get; private set; } = string.Empty;
    public int CursorIndex { get; private set; }

    public bool ShouldMirror =>
        IsFocused &&
        !IsSensitive &&
        IsObscured &&
        OwnerKind != ImeTextOwnerKind.None &&
        OwnerKind != ImeTextOwnerKind.UnknownOrSensitive;

    public void SetTextOwner(
        ImeTextOwnerKind kind,
        string ownerId,
        bool isFocused,
        bool isSensitive,
        bool isObscured)
    {
        if (!isFocused || kind == ImeTextOwnerKind.None)
        {
            OwnerKind = ImeTextOwnerKind.None;
            OwnerId = string.Empty;
            IsFocused = false;
            IsSensitive = false;
            IsObscured = false;
            IsComposing = false;
            PendingConfirmValid = false;
            MirrorText = string.Empty;
            CursorIndex = 0;
            return;
        }

        string normalizedId = ownerId ?? string.Empty;
        if (kind != OwnerKind || !string.Equals(normalizedId, OwnerId, StringComparison.Ordinal))
        {
            IsComposing = false;
            PendingConfirmValid = false;
            MirrorText = string.Empty;
            CursorIndex = 0;
        }

        OwnerKind = kind;
        OwnerId = normalizedId;
        IsFocused = true;
        IsSensitive = isSensitive;
        IsObscured = isObscured;
    }

    public void BeginComposition(string partialText)
    {
        if (!IsFocused || OwnerKind == ImeTextOwnerKind.None)
            return;

        IsComposing = true;
        PendingConfirmValid = false;
        if (ShouldMirror)
            MirrorText = partialText ?? string.Empty;
    }

    public string CommitText(string committedText)
    {
        if (!IsFocused || OwnerKind == ImeTextOwnerKind.None)
            return string.Empty;

        string safe = committedText ?? string.Empty;
        IsComposing = false;
        PendingConfirmValid = true;
        if (ShouldMirror)
        {
            MirrorText = safe;
            CursorIndex = safe.Length;
        }

        return safe;
    }

    public bool TryConfirm(out string textToSend)
    {
        if (!IsFocused ||
            IsComposing ||
            !PendingConfirmValid ||
            OwnerKind == ImeTextOwnerKind.None ||
            OwnerKind == ImeTextOwnerKind.UnknownOrSensitive ||
            IsSensitive)
        {
            textToSend = string.Empty;
            return false;
        }

        textToSend = MirrorText;
        PendingConfirmValid = false;
        return true;
    }

    public void Cancel()
    {
        IsComposing = false;
        PendingConfirmValid = false;
        MirrorText = string.Empty;
        CursorIndex = 0;
    }
}

public static class ImeTextTransfer
{
    public static string TruncateAtGraphemeBoundary(string text, int maxCodeUnits)
    {
        if (string.IsNullOrEmpty(text) || maxCodeUnits <= 0)
            return string.Empty;

        if (text.Length <= maxCodeUnits)
            return text;

        TextElementEnumerator enumerator = StringInfo.GetTextElementEnumerator(text);
        int end = 0;
        while (enumerator.MoveNext())
        {
            int nextEnd = enumerator.ElementIndex + enumerator.GetTextElement().Length;
            if (nextEnd > maxCodeUnits)
                break;
            end = nextEnd;
        }

        return text[..end];
    }
}
