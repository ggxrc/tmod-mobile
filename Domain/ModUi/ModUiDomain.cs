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

    public ModUiGestureResult OnMove(
        PointF pos,
        long timestampMs,
        int longPressMs = (int)LongPressThresholdMs,
        float dragThresholdPx = DragThresholdPx)
    {
        if (!_down)
            return new ModUiGestureResult(ModUiActionKind.None, 0f, 0f);

        float dx = pos.X - _lastPos.X;
        float dy = pos.Y - _lastPos.Y;
        _lastPos = pos;

        float threshold = float.IsFinite(dragThresholdPx) && dragThresholdPx > 0f
            ? dragThresholdPx
            : DragThresholdPx;
        float totalDx = pos.X - _downPos.X;
        float totalDy = pos.Y - _downPos.Y;
        if (!_dragged && (totalDx * totalDx + totalDy * totalDy) > threshold * threshold)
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

    public static RowLayoutResult LayoutRows(
        RectF safeArea,
        float headerHeight,
        float footerHeight,
        int rowCount,
        float rowHeight,
        float gap,
        float scrollOffset,
        float minTouchSize = 44f)
    {
        float safeH = MathF.Max(0f, safeArea.Height);
        float safeW = MathF.Max(0f, safeArea.Width);
        float effectiveFooterH = MathF.Min(safeH, MathF.Max(0f, footerHeight));
        float remainingAfterFooter = MathF.Max(0f, safeH - effectiveFooterH);
        float effectiveHeaderH = MathF.Min(remainingAfterFooter, MathF.Max(0f, headerHeight));
        float bodyH = MathF.Max(0f, remainingAfterFooter - effectiveHeaderH);

        var headerRect = new RectF(safeArea.X, safeArea.Y, safeW, effectiveHeaderH);
        var bodyViewport = new RectF(safeArea.X, safeArea.Y + effectiveHeaderH, safeW, bodyH);
        var footerRect = new RectF(safeArea.X, safeArea.Y + effectiveHeaderH + bodyH, safeW, effectiveFooterH);

        if (rowCount <= 0 || bodyH <= 0f || safeW <= 0f)
            return new RowLayoutResult(headerRect, bodyViewport, footerRect, Array.Empty<RectF>(), 0f);

        float effectiveRowH = MathF.Max(minTouchSize, rowHeight);
        float effectiveGap = MathF.Max(0f, gap);
        float step = effectiveRowH + effectiveGap;
        float contentHeight = rowCount * effectiveRowH + Math.Max(0, rowCount - 1) * effectiveGap;
        float maxScroll = MathF.Max(0f, contentHeight - bodyH);
        float clampedScroll = Math.Clamp(scrollOffset, 0f, maxScroll);

        var rows = new List<RectF>(rowCount);
        for (int i = 0; i < rowCount; i++)
        {
            float y = bodyViewport.Y + i * step - clampedScroll;
            rows.Add(new RectF(bodyViewport.X, y, safeW, effectiveRowH));
        }

        return new RowLayoutResult(headerRect, bodyViewport, footerRect, rows, maxScroll);
    }
}

public readonly record struct RowLayoutResult(
    RectF HeaderRect,
    RectF BodyViewport,
    RectF FooterRect,
    IReadOnlyList<RectF> Rows,
    float MaxScroll);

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

    public static string ComputeVisibleTextWindow(string text, int cursorIndex, int maxChars)
    {
        if (string.IsNullOrEmpty(text) || maxChars <= 0)
            return string.Empty;

        int clampedCursor = Math.Clamp(cursorIndex, 0, text.Length);
        var elements = new List<(int Start, int Length)>();
        TextElementEnumerator enumerator = StringInfo.GetTextElementEnumerator(text);
        while (enumerator.MoveNext())
            elements.Add((enumerator.ElementIndex, enumerator.GetTextElement().Length));

        if (elements.Count <= maxChars)
            return text;

        int cursorElement = elements.Count - 1;
        for (int i = 0; i < elements.Count; i++)
        {
            if (clampedCursor <= elements[i].Start + elements[i].Length)
            {
                cursorElement = i;
                break;
            }
        }

        int endElement = Math.Max(maxChars - 1, cursorElement);
        if (endElement >= elements.Count)
            endElement = elements.Count - 1;
        int startElement = Math.Max(0, endElement - maxChars + 1);

        int startChar = elements[startElement].Start;
        int endChar = elements[endElement].Start + elements[endElement].Length;
        return text[startChar..endChar];
    }
}

public readonly record struct PauseMenuEntry(
    string Id,
    string Label,
    bool IsEnabled,
    bool OpensModConfig = false);

public static class PauseMenuPlanner
{
    public static bool IsPauseTargetActive(bool inWorld, bool isPaused) => inWorld && isPaused;

    public static IReadOnlyList<PauseMenuEntry> BuildEntries(
        bool isMultiplayer,
        bool achievementsAvailable,
        bool bestiaryAvailable,
        IReadOnlyList<string>? extraLabels = null)
    {
        var list = new List<PauseMenuEntry>(6 + (extraLabels?.Count ?? 0))
        {
            new("resume", "Continuar", true),
            new("controls", "Controles", true, OpensModConfig: true),
            new("settings", "Configurações", true),
            new("achievements", "Conquistas", achievementsAvailable),
            new("bestiary", "Bestiário", bestiaryAvailable),
            new("save_exit", isMultiplayer ? "Desconectar" : "Salvar e sair", true)
        };

        if (extraLabels != null)
        {
            for (int i = 0; i < extraLabels.Count; i++)
            {
                string label = extraLabels[i];
                if (!string.IsNullOrWhiteSpace(label))
                    list.Add(new PauseMenuEntry($"extra:{i}", label, true));
            }
        }

        return list;
    }

    public static RowLayoutResult ComputeLayout(
        RectF safeArea,
        float responsiveScale,
        int entryCount,
        float scrollOffset)
    {
        float s = Math.Max(0.5f, responsiveScale);
        float panelW = MathF.Min(640f * s, safeArea.Width);
        float panelH = MathF.Min(720f * s, safeArea.Height);
        float panelX = safeArea.X + (safeArea.Width - panelW) * 0.5f;
        float panelY = safeArea.Y + (safeArea.Height - panelH) * 0.5f;
        var panelRect = new RectF(panelX + 20f * s, panelY + 16f * s, MathF.Max(44f * s, panelW - 40f * s), MathF.Max(44f * s, panelH - 32f * s));

        return SafeAreaViewportAdapter.LayoutRows(
            panelRect,
            headerHeight: 56f * s,
            footerHeight: 0f,
            rowCount: entryCount,
            rowHeight: 68f * s,
            gap: 10f * s,
            scrollOffset: scrollOffset,
            minTouchSize: 44f * s);
    }
}

public enum SettingsOriginKind
{
    None = 0,
    Title = 1,
    Pause = 2
}

public readonly record struct SettingsReturnSnapshot(
    SettingsOriginKind Origin,
    int CategoryIndex,
    float ScrollOffset,
    bool ShouldOpenEditor,
    bool ShouldOpenIme);

public sealed class SettingsReturnState
{
    public SettingsOriginKind Origin { get; private set; } = SettingsOriginKind.None;
    public int CategoryIndex { get; private set; }
    public float ScrollOffset { get; private set; }

    public void Enter(SettingsOriginKind origin, int categoryIndex, float scrollOffset)
    {
        Origin = origin;
        CategoryIndex = Math.Max(0, categoryIndex);
        ScrollOffset = Math.Max(0f, scrollOffset);
    }

    public void UpdatePosition(int categoryIndex, float scrollOffset)
    {
        CategoryIndex = Math.Max(0, categoryIndex);
        ScrollOffset = Math.Max(0f, scrollOffset);
    }

    public SettingsReturnSnapshot ReturnToSource()
    {
        var snapshot = new SettingsReturnSnapshot(
            Origin,
            CategoryIndex,
            ScrollOffset,
            ShouldOpenEditor: false,
            ShouldOpenIme: false);
        Origin = SettingsOriginKind.None;
        return snapshot;
    }
}

public sealed class SettingsApplyState
{
    public string PendingKey { get; private set; } = string.Empty;
    public bool IsPending { get; private set; }
    public bool IsSuccess { get; private set; }
    public bool HasError { get; private set; }
    public string ErrorMessage { get; private set; } = string.Empty;

    public void BeginPending(string key)
    {
        PendingKey = key ?? string.Empty;
        IsPending = true;
        IsSuccess = false;
        HasError = false;
        ErrorMessage = string.Empty;
    }

    public void MarkSucceeded()
    {
        IsPending = false;
        IsSuccess = true;
        HasError = false;
        ErrorMessage = string.Empty;
    }

    public void MarkFailed(string message)
    {
        IsPending = false;
        IsSuccess = false;
        HasError = true;
        ErrorMessage = string.IsNullOrWhiteSpace(message) ? "Falha ao aplicar alteração." : message;
    }

    public void Reset()
    {
        PendingKey = string.Empty;
        IsPending = false;
        IsSuccess = false;
        HasError = false;
        ErrorMessage = string.Empty;
    }
}

public readonly record struct SettingsPanelLayout(
    RectF PanelRect,
    RectF HeaderRect,
    RectF CategoryStripRect,
    IReadOnlyList<RectF> CategoryTabs,
    float MaxCategoryScrollX,
    RowLayoutResult RowsLayout,
    RectF BackButtonRect,
    RectF RestoreButtonRect);

public static class SettingsLayoutPlanner
{
    public static SettingsPanelLayout ComputeLayout(
        RectF safeArea,
        float responsiveScale,
        int categoryCount,
        int selectedCategory,
        float categoryScrollX,
        int rowCount,
        float rowScrollY)
    {
        float s = Math.Max(0.5f, responsiveScale);
        float panelW = MathF.Min(952f * s, safeArea.Width);
        float panelH = MathF.Min(888f * s, safeArea.Height);
        float panelX = safeArea.X + (safeArea.Width - panelW) * 0.5f;
        float panelY = safeArea.Y + (safeArea.Height - panelH) * 0.5f;
        var panelRect = new RectF(panelX, panelY, panelW, panelH);

        float pad = 20f * s;
        float headerH = MathF.Max(44f * s, 56f * s);
        float stripH = MathF.Max(44f * s, 56f * s);
        float footerBtnH = MathF.Max(44f * s, 52f * s);
        float footerH = footerBtnH + 16f * s;

        var headerRect = new RectF(panelX + pad, panelY + 12f * s, MathF.Max(44f * s, panelW - pad * 2f), headerH);
        var stripRect = new RectF(panelX + pad, headerRect.Bottom + 8f * s, headerRect.Width, stripH);

        float tabW = MathF.Max(44f * s, 128f * s);
        float tabGap = 8f * s;
        float totalTabsW = categoryCount > 0
            ? categoryCount * tabW + Math.Max(0, categoryCount - 1) * tabGap
            : 0f;
        float maxCatScroll = MathF.Max(0f, totalTabsW - stripRect.Width);
        float clampedCatScroll = Math.Clamp(categoryScrollX, 0f, maxCatScroll);

        var tabs = new List<RectF>(Math.Max(0, categoryCount));
        for (int i = 0; i < categoryCount; i++)
        {
            float tx = stripRect.X + i * (tabW + tabGap) - clampedCatScroll;
            tabs.Add(new RectF(tx, stripRect.Y, tabW, stripH));
        }

        float rowsTop = stripRect.Bottom + 8f * s;
        float rowsBottom = panelRect.Bottom - footerH - 8f * s;
        float rowsAreaH = MathF.Max(0f, rowsBottom - rowsTop);
        var rowsArea = new RectF(panelX + pad, rowsTop, headerRect.Width, rowsAreaH);

        RowLayoutResult rowsLayout = SafeAreaViewportAdapter.LayoutRows(
            rowsArea,
            headerHeight: 0f,
            footerHeight: 0f,
            rowCount: rowCount,
            rowHeight: 80f * s,
            gap: 8f * s,
            scrollOffset: rowScrollY,
            minTouchSize: 44f * s);

        float footerY = panelRect.Bottom - footerBtnH - 12f * s;
        float backW = MathF.Min(panelW * 0.36f, MathF.Max(140f * s, 44f * s));
        float restoreW = MathF.Min(panelW * 0.44f, MathF.Max(180f * s, 44f * s));
        var backRect = new RectF(panelX + pad, footerY, backW, footerBtnH);
        var restoreRect = new RectF(panelRect.Right - pad - restoreW, footerY, restoreW, footerBtnH);

        return new SettingsPanelLayout(
            panelRect,
            headerRect,
            stripRect,
            tabs,
            maxCatScroll,
            rowsLayout,
            backRect,
            restoreRect);
    }
}
