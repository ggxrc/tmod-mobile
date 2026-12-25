#nullable enable
using System;
using System.Collections.Generic;
using tModMobile.Domain.Input;

namespace tModMobile.Domain.Screens;

public enum MobileInventoryTab
{
    Inventory = 0,
    Crafting = 1,
    Equipment = 2,
    Housing = 3,
    Bestiary = 4,
    Journey = 5
}

public sealed class MobileInventoryState
{
    public MobileInventoryTab ActiveTab { get; set; } = MobileInventoryTab.Inventory;
    public int SelectedSlot { get; set; } = -1;
    public int ActiveLoadoutIndex { get; set; }
    public string CraftingFilter { get; set; } = "All";

    public static bool CanTrashItem(bool isFavorited) => !isFavorited;

    public static int ComputeSplitAmount(int totalStack, float ratio)
    {
        if (totalStack <= 1)
            return totalStack;

        float clamped = Math.Clamp(ratio, 0f, 1f);
        return Math.Clamp((int)MathF.Round(totalStack * clamped), 1, totalStack - 1);
    }

    public static bool ShouldCraftRepeat(long holdDurationMs, long lastCraftMs, long nowMs, long repeatIntervalMs = 120)
    {
        if (holdDurationMs < 350)
            return false;

        return (nowMs - lastCraftMs) >= repeatIntervalMs;
    }
}

public sealed class HighValueTradeGuard
{
    public int ThresholdCopper { get; set; } = 10000; // 1 Gold default
    private int _armedSlot = -1;

    public bool RequiresSecondTap(int slotIndex, int priceCopper)
    {
        if (priceCopper < ThresholdCopper)
        {
            _armedSlot = -1;
            return false;
        }

        if (_armedSlot == slotIndex)
        {
            _armedSlot = -1;
            return false;
        }

        _armedSlot = slotIndex;
        return true;
    }

    public void Reset() => _armedSlot = -1;
}

public sealed class InertialScrollPhysics
{
    public float Position { get; private set; }
    public float Velocity { get; private set; }

    public void SetVelocity(float velocity) => Velocity = velocity;

    public void SetPosition(float position, float minPosition, float maxPosition)
    {
        Position = Math.Clamp(position, minPosition, Math.Max(minPosition, maxPosition));
    }

    public void Reset()
    {
        Position = 0f;
        Velocity = 0f;
    }

    public float Step(float dtSeconds, float minPosition, float maxPosition, float friction = 6.0f)
    {
        Position += Velocity * dtSeconds;
        Velocity *= MathF.Exp(-friction * Math.Max(0f, dtSeconds));
        if (MathF.Abs(Velocity) < 0.5f)
            Velocity = 0f;

        float clamped = Math.Clamp(Position, minPosition, Math.Max(minPosition, maxPosition));
        if (clamped != Position)
        {
            Position = clamped;
            Velocity = 0f;
        }

        return Position;
    }
}

public enum MenuScreenKind
{
    Unknown = 0,
    ClassicTitle = 1,
    CharacterSelect = 2,
    WorldSelect = 3,
    WorldLoad = 4,
    Creation = 5,
    OtherUiState = 6
}

public sealed class MenuTapTracker
{
    private long? _activeFingerId;
    private string _pressedId = string.Empty;
    private int _contextToken;
    private float _downX;
    private float _downY;
    private bool _dragged;

    public bool IsTracking => _activeFingerId.HasValue;
    public string ActiveId => _activeFingerId.HasValue && !_dragged ? _pressedId : string.Empty;

    public void OnDown(long fingerId, string targetId, float x, float y, int contextToken)
    {
        _activeFingerId = fingerId;
        _pressedId = targetId ?? string.Empty;
        _contextToken = contextToken;
        _downX = x;
        _downY = y;
        _dragged = false;
    }

    public bool OnMove(long fingerId, float x, float y, float dragThresholdPx)
    {
        if (_activeFingerId != fingerId)
            return false;

        if (!_dragged)
        {
            float dx = x - _downX;
            float dy = y - _downY;
            if ((dx * dx + dy * dy) > dragThresholdPx * dragThresholdPx)
                _dragged = true;
        }

        return _dragged;
    }

    public bool OnUp(long fingerId, string? currentHitId, int contextToken, out string confirmedId)
    {
        confirmedId = string.Empty;
        if (_activeFingerId != fingerId)
            return false;

        bool valid = !_dragged &&
            contextToken == _contextToken &&
            !string.IsNullOrEmpty(_pressedId) &&
            string.Equals(_pressedId, currentHitId, StringComparison.Ordinal);

        if (valid)
            confirmedId = _pressedId;

        Reset();
        return valid;
    }

    public void OnCancel(long? fingerId = null)
    {
        if (!fingerId.HasValue || _activeFingerId == fingerId.Value)
            Reset();
    }

    public void Reset()
    {
        _activeFingerId = null;
        _pressedId = string.Empty;
        _contextToken = 0;
        _downX = 0f;
        _downY = 0f;
        _dragged = false;
    }
}

public readonly record struct MenuEntrySlot(int Index, RectF DrawRect, RectF HitRect);

public readonly record struct MenuTitleLayout(
    RectF ColumnViewport,
    IReadOnlyList<MenuEntrySlot> Entries,
    float MaxScroll,
    float TextScale);

public readonly record struct SelectPanelItemSlot(
    int Index,
    RectF DrawRect,
    RectF HitRect,
    RectF PlayHitRect,
    RectF DeleteHitRect);

public readonly record struct SelectPanelLayout(
    RectF PanelRect,
    RectF TitlePlaqueRect,
    RectF ListViewport,
    RectF BackButtonRect,
    RectF CreateButtonRect,
    IReadOnlyList<SelectPanelItemSlot> Items,
    float MaxScroll,
    float TextScale,
    float ButtonTextScale);

public readonly record struct WorldLoadSnapshot(
    bool IsGenerating,
    string StageMessage,
    float? OverallProgress,
    float? StageProgress,
    string TipText,
    bool HasErrorOrCancel);

public readonly record struct WorldLoadLayout(
    RectF PanelRect,
    RectF StageTextRect,
    RectF? OverallBarRect,
    RectF? StageBarRect,
    RectF? TipTextRect,
    RectF CancelButtonRect,
    float TextScale,
    float ButtonTextScale);

public static class MobileMenuLayout
{
    public const float TitleStep576 = 108f;
    public const float MinTouchSize = 44f;

    public static float ComputeMenuTextScale(float viewportHeight)
    {
        if (!float.IsFinite(viewportHeight) || viewportHeight <= 0f)
            return 1f;

        return Math.Clamp(viewportHeight / 576f, 0.5f, 3.0f);
    }

    public static RectF ClipToViewport(RectF rect, RectF viewport)
    {
        float x1 = MathF.Max(rect.X, viewport.X);
        float y1 = MathF.Max(rect.Y, viewport.Y);
        float x2 = MathF.Min(rect.Right, viewport.Right);
        float y2 = MathF.Min(rect.Bottom, viewport.Bottom);
        return new RectF(x1, y1, MathF.Max(0f, x2 - x1), MathF.Max(0f, y2 - y1));
    }

    public static MenuTitleLayout ComputeTitleLayout(
        RectF safeArea,
        float viewportHeight,
        float responsiveScale,
        int itemCount,
        float scrollOffset,
        int focusedIndex = -1)
    {
        float s = Math.Max(0.5f, responsiveScale);
        float textScale = ComputeMenuTextScale(viewportHeight);
        float topY = safeArea.Y + safeArea.Height * 0.28f;
        float bottomY = safeArea.Bottom - 24f * s;
        float vpHeight = MathF.Max(MinTouchSize * s, bottomY - topY);
        float colWidth = MathF.Min(safeArea.Width - 32f * s, 560f * s);
        float colX = safeArea.X + (safeArea.Width - colWidth) * 0.5f;
        var viewport = new RectF(colX, topY, colWidth, vpHeight);

        if (itemCount <= 0)
            return new MenuTitleLayout(viewport, Array.Empty<MenuEntrySlot>(), 0f, textScale);

        float step = MathF.Max(MinTouchSize * s, TitleStep576 * s);
        float itemHeight = MathF.Max(MinTouchSize * s, step - 12f * s);
        float contentHeight = itemCount * step;
        float maxScroll = MathF.Max(0f, contentHeight - vpHeight);

        float effectiveScroll = Math.Clamp(scrollOffset, 0f, maxScroll);
        if (focusedIndex >= 0 && focusedIndex < itemCount && maxScroll > 0f)
        {
            float itemTop = focusedIndex * step;
            float itemBottom = itemTop + itemHeight;
            if (itemTop < effectiveScroll)
                effectiveScroll = itemTop;
            else if (itemBottom > effectiveScroll + vpHeight)
                effectiveScroll = Math.Clamp(itemBottom - vpHeight, 0f, maxScroll);
        }

        var entries = new List<MenuEntrySlot>(itemCount);
        for (int i = 0; i < itemCount; i++)
        {
            float y = topY + i * step - effectiveScroll;
            var rawRect = new RectF(colX, y, colWidth, itemHeight);
            RectF clipped = ClipToViewport(rawRect, viewport);
            if (clipped.Width > 0f && clipped.Height > 0f)
                entries.Add(new MenuEntrySlot(i, rawRect, clipped));
        }

        return new MenuTitleLayout(viewport, entries, maxScroll, textScale);
    }

    public static SelectPanelLayout ComputeSelectPanelLayout(
        RectF safeArea,
        float viewportHeight,
        float responsiveScale,
        int itemCount,
        float scrollOffset)
    {
        float s = Math.Max(0.5f, responsiveScale);
        float textScale = ComputeMenuTextScale(viewportHeight);
        float buttonScale = textScale * (20f / 28f);

        float plaqueH = MathF.Max(MinTouchSize * s, 48f * s);
        float topOffset = plaqueH * 0.55f;
        float panelW = MathF.Min(952f * s, safeArea.Width);
        float panelH = MathF.Min(888f * s, MathF.Max(MinTouchSize * 4f * s, safeArea.Height - topOffset));
        float panelX = safeArea.X + (safeArea.Width - panelW) * 0.5f;
        float panelY = safeArea.Y + topOffset + MathF.Max(0f, (safeArea.Height - topOffset - panelH) * 0.5f);
        var panelRect = new RectF(panelX, panelY, panelW, panelH);

        float plaqueW = MathF.Min(panelW * 0.6f, 420f * s);
        var titlePlaqueRect = new RectF(
            panelX + (panelW - plaqueW) * 0.5f,
            panelY - plaqueH * 0.48f,
            plaqueW,
            plaqueH);

        float pad = 20f * s;
        float footerBtnH = MathF.Max(MinTouchSize * s, 52f * s);
        float footerH = footerBtnH + 16f * s;
        float footerY = panelRect.Bottom - footerBtnH - 12f * s;

        float backW = MathF.Min(panelW * 0.36f, MathF.Max(140f * s, MinTouchSize * s));
        float createW = MathF.Min(panelW * 0.48f, MathF.Max(220f * s, MinTouchSize * s));
        var backBtnRect = new RectF(panelX + pad, footerY, backW, footerBtnH);
        var createBtnRect = new RectF(panelRect.Right - pad - createW, footerY, createW, footerBtnH);

        float listTop = panelY + plaqueH * 0.55f + 12f * s;
        float listBottom = panelRect.Bottom - footerH - 8f * s;
        float listHeight = MathF.Max(MinTouchSize * s, listBottom - listTop);
        var listViewport = new RectF(panelX + pad, listTop, MathF.Max(MinTouchSize * s, panelW - pad * 2f), listHeight);

        if (itemCount <= 0)
        {
            return new SelectPanelLayout(
                panelRect,
                titlePlaqueRect,
                listViewport,
                backBtnRect,
                createBtnRect,
                Array.Empty<SelectPanelItemSlot>(),
                0f,
                textScale,
                buttonScale);
        }

        float cardH = MathF.Max(MinTouchSize * s * 1.8f, 112f * s);
        float gap = 10f * s;
        float step = cardH + gap;
        float contentHeight = itemCount * cardH + Math.Max(0, itemCount - 1) * gap;
        float maxScroll = MathF.Max(0f, contentHeight - listHeight);
        float effectiveScroll = Math.Clamp(scrollOffset, 0f, maxScroll);

        float playBtnW = MathF.Min(listViewport.Width * 0.32f, MathF.Max(160f * s, MinTouchSize * s));
        float deleteBtnW = MathF.Max(MinTouchSize * s, 56f * s);
        float btnH = MathF.Max(MinTouchSize * s, cardH - 24f * s);

        var items = new List<SelectPanelItemSlot>(itemCount);
        for (int i = 0; i < itemCount; i++)
        {
            float y = listTop + i * step - effectiveScroll;
            var drawRect = new RectF(listViewport.X, y, listViewport.Width, cardH);
            RectF hitRect = ClipToViewport(drawRect, listViewport);
            if (hitRect.Width <= 0f || hitRect.Height <= 0f)
                continue;

            float btnY = y + (cardH - btnH) * 0.5f;
            var rawPlay = new RectF(drawRect.Right - 10f * s - playBtnW, btnY, playBtnW, btnH);
            var rawDelete = new RectF(rawPlay.X - 8f * s - deleteBtnW, btnY, deleteBtnW, btnH);

            RectF playHit = ClipToViewport(rawPlay, listViewport);
            RectF deleteHit = ClipToViewport(rawDelete, listViewport);

            items.Add(new SelectPanelItemSlot(i, drawRect, hitRect, playHit, deleteHit));
        }

        return new SelectPanelLayout(
            panelRect,
            titlePlaqueRect,
            listViewport,
            backBtnRect,
            createBtnRect,
            items,
            maxScroll,
            textScale,
            buttonScale);
    }

    public static WorldLoadLayout ComputeWorldLoadLayout(
        RectF safeArea,
        float viewportHeight,
        float responsiveScale,
        in WorldLoadSnapshot snapshot)
    {
        float s = Math.Max(0.5f, responsiveScale);
        float textScale = ComputeMenuTextScale(viewportHeight);
        float buttonScale = textScale * (20f / 28f);

        float panelW = MathF.Min(952f * s, safeArea.Width);
        float panelH = MathF.Min(640f * s, safeArea.Height);
        float panelX = safeArea.X + (safeArea.Width - panelW) * 0.5f;
        float panelY = safeArea.Y + (safeArea.Height - panelH) * 0.5f;
        var panelRect = new RectF(panelX, panelY, panelW, panelH);

        float cancelH = MathF.Max(MinTouchSize * s, 52f * s);
        float cancelW = MathF.Min(panelW * 0.45f, MathF.Max(180f * s, MinTouchSize * s));
        var cancelRect = new RectF(
            panelX + (panelW - cancelW) * 0.5f,
            panelRect.Bottom - cancelH - 16f * s,
            cancelW,
            cancelH);

        float tipH = !string.IsNullOrWhiteSpace(snapshot.TipText) ? 44f * s : 0f;
        RectF? tipRect = tipH > 0f
            ? new RectF(panelX + 24f * s, cancelRect.Y - tipH - 12f * s, panelW - 48f * s, tipH)
            : null;

        float contentBottom = (tipRect?.Y ?? cancelRect.Y) - 12f * s;
        float centerY = panelY + (contentBottom - panelY) * 0.42f;
        float stageH = MathF.Max(48f * s, 64f * s);
        var stageRect = new RectF(panelX + 24f * s, centerY - stageH * 0.5f, panelW - 48f * s, stageH);

        RectF? overallBar = null;
        RectF? stageBar = null;
        if (!snapshot.HasErrorOrCancel)
        {
            float barW = panelW * 0.55f;
            float barH = MathF.Max(16f * s, 24f * s);
            float barX = panelX + (panelW - barW) * 0.5f;
            float nextBarY = stageRect.Bottom + 16f * s;

            if (snapshot.OverallProgress.HasValue && nextBarY + barH <= contentBottom)
            {
                overallBar = new RectF(barX, nextBarY, barW, barH);
                nextBarY += barH + 12f * s;
            }

            if (snapshot.StageProgress.HasValue && nextBarY + barH <= contentBottom)
            {
                stageBar = new RectF(barX, nextBarY, barW, barH);
            }
        }

        return new WorldLoadLayout(
            panelRect,
            stageRect,
            overallBar,
            stageBar,
            tipRect,
            cancelRect,
            textScale,
            buttonScale);
    }
}
