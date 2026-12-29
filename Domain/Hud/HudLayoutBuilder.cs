using System;
using tModMobile.Domain.Input;

namespace tModMobile.Domain.Hud;

public readonly record struct CircleControl(
    HudControlId Id,
    PointF Center,
    float VisualRadius,
    float HitRadius)
{
    public bool ContainsHit(PointF p)
    {
        if (!float.IsFinite(p.X) || !float.IsFinite(p.Y))
            return false;

        float dx = p.X - Center.X;
        float dy = p.Y - Center.Y;
        return dx * dx + dy * dy <= HitRadius * HitRadius;
    }
}

public readonly record struct RectControl(
    HudControlId Id,
    RectF VisualRect,
    RectF HitRect,
    bool IsVisible = true);

public sealed record HudLayout(
    float Scale,
    RectF SafeArea,
    MovementStickMode MoveMode,
    HotbarOrientation HotbarOrientation,
    bool HotbarExpanded,
    int SelectedSlot,
    bool ShowZoomButtons,
    CircleControl MoveStick,
    float MoveStickThumbRadius,
    float MoveStickDragRadius,
    RectF MoveDynamicZone,
    CircleControl AimStick,
    float AimStickThumbRadius,
    float AimStickDragRadius,
    CircleControl Jump,
    CircleControl Grapple,
    CircleControl Interact,
    CircleControl SmartCursor,
    CircleControl LockOn,
    RectControl AimModeToggle,
    RectControl AutoSwingToggle,
    RectControl[] HotbarSlots,
    RectControl HotbarCollapseToggle,
    RectControl QuickHeal,
    RectControl QuickMana,
    RectControl QuickBuff,
    RectControl Mount,
    RectControl ZoomIn,
    RectControl ZoomOut,
    RectControl MapCloseX,
    CircleControl UseItem = default,
    RectControl Backpack = default,
    RectControl Pause = default,
    RectControl Chat = default,
    float MoveStickActivationRadius = 0f,
    HotbarCorner HotbarCorner = HotbarCorner.TopLeft);

public readonly record struct GridMetrics(
    float OriginX,
    float OriginY,
    float CellSize,
    float Gap,
    float Pitch,
    int Columns,
    int Rows,
    float TotalWidth,
    float TotalHeight,
    float MinTactileSize,
    bool Compacted);

public static class HudLayoutBuilder
{
    public const int HotbarSlotCount = 10;
    public const float DefaultMoveStickActivationScale = 1.60f;
    public const float MinMoveStickActivationScale = 1.00f;
    public const float MaxMoveStickActivationScale = 3.00f;

    public static GridMetrics ComputeGridMetrics(ViewportSnapshot vp, RectF safeArea, float hudScale)
    {
        float safeX = float.IsFinite(safeArea.X) ? safeArea.X : 0f;
        float safeY = float.IsFinite(safeArea.Y) ? safeArea.Y : 0f;
        float safeW = float.IsFinite(safeArea.Width) && safeArea.Width > 0f ? safeArea.Width : 0f;
        float safeH = float.IsFinite(safeArea.Height) && safeArea.Height > 0f ? safeArea.Height : 0f;

        float screenH = float.IsFinite(vp.ScreenHeight) && vp.ScreenHeight > 0f ? vp.ScreenHeight : safeY + safeH;
        float baseScale = CoordinateMapper.ComputeResponsiveScale(screenH);
        float h = float.IsFinite(hudScale) && hudScale > 0f
            ? Math.Clamp(hudScale, CoordinateMapper.MinResponsiveScale, CoordinateMapper.MaxResponsiveScale)
            : baseScale;

        float minTactile = MathF.Ceiling(44f * baseScale);
        float minGap = MathF.Max(2f * baseScale, 2f);

        float cellSize = MathF.Max(minTactile, 64f * h);
        float gap = MathF.Max(minGap, 4f * h);
        bool compacted = false;

        // Reserve space for 10x5 grid + coins/ammo + secondary tabbed panel + chevron + bottom movement strip.
        float reservedRight = MathF.Max(96f * baseScale, 1.5f * cellSize) + 220f * baseScale;
        float availW = MathF.Max(10f * minTactile + 9f * minGap, safeW - reservedRight);
        float chevReserve = MathF.Max(minTactile, 44f * h) + gap;
        float moveStripReserve = 128f * baseScale;
        float availH = MathF.Max(5f * minTactile + 4f * minGap, safeH - chevReserve - moveStripReserve);

        float neededW = 10f * cellSize + 9f * gap;
        float neededH = 5f * cellSize + 4f * gap;
        float ratioW = neededW > availW ? availW / neededW : 1f;
        float ratioH = neededH > availH ? availH / neededH : 1f;
        float ratio = MathF.Min(ratioW, ratioH);

        if (ratio < 0.999f)
        {
            compacted = true;
            cellSize = MathF.Max(minTactile, MathF.Floor(cellSize * ratio));
            gap = MathF.Max(minGap, MathF.Floor(gap * ratio));
        }

        float pitch = cellSize + gap;
        return new GridMetrics(
            OriginX: safeX,
            OriginY: safeY,
            CellSize: cellSize,
            Gap: gap,
            Pitch: pitch,
            Columns: 10,
            Rows: 5,
            TotalWidth: 10f * cellSize + 9f * gap,
            TotalHeight: 5f * cellSize + 4f * gap,
            MinTactileSize: minTactile,
            Compacted: compacted);
    }

    public static int SlotIndex(int col, int row)
    {
        if (col < 0 || col >= 10)
            throw new ArgumentOutOfRangeException(nameof(col));
        if (row < 0 || row >= 5)
            throw new ArgumentOutOfRangeException(nameof(row));

        return col < 2
            ? col * 5 + (4 - row)
            : 10 + 8 * (4 - row) + (col - 2);
    }

    public static HotbarOrientation ResolveOrientation(
        bool hasConfigFile,
        bool hasExplicitConfigOrientation,
        HotbarOrientation configOrientation,
        HotbarOrientation? profileBaseOrientation,
        bool hasLegacyLayoutsFile)
    {
        if (hasExplicitConfigOrientation)
            return Enum.IsDefined(typeof(HotbarOrientation), configOrientation)
                ? configOrientation
                : HotbarOrientation.TwoColumns;

        if (profileBaseOrientation.HasValue && Enum.IsDefined(typeof(HotbarOrientation), profileBaseOrientation.Value))
            return profileBaseOrientation.Value;

        if (hasConfigFile || hasLegacyLayoutsFile)
            return HotbarOrientation.Horizontal;

        return HotbarOrientation.TwoColumns;
    }

    public static RectF ComputeDefaultMinimapAnchor(RectF safeArea, float baseScale)
    {
        float s = float.IsFinite(baseScale) && baseScale > 0.1f ? baseScale : 1f;
        float size = 240f * s;
        float x = MathF.Max(safeArea.X, safeArea.X + safeArea.Width - size);
        float y = safeArea.Y + 90f * s;
        return new RectF(x, y, size, size);
    }

    public static HudLayout Build(
        ViewportSnapshot vp,
        RectF safeArea,
        float responsiveScale,
        MovementStickMode moveMode,
        HotbarOrientation hotbarOrientation,
        bool hotbarExpanded,
        int selectedSlot,
        bool showZoomButtons,
        RectF minimapRect,
        HotbarCorner hotbarCorner = HotbarCorner.TopLeft)
    {
        float s = float.IsFinite(responsiveScale) && responsiveScale > 0f
            ? Math.Clamp(responsiveScale, 0.35f, CoordinateMapper.MaxResponsiveScale)
            : 1f;

        float safeX = float.IsFinite(safeArea.X) ? safeArea.X : 0f;
        float safeY = float.IsFinite(safeArea.Y) ? safeArea.Y : 0f;
        float safeW = float.IsFinite(safeArea.Width) && safeArea.Width > 0f ? safeArea.Width : 0f;
        float safeH = float.IsFinite(safeArea.Height) && safeArea.Height > 0f ? safeArea.Height : 0f;
        var safe = new RectF(safeX, safeY, safeW, safeH);
        float safeRight = safe.X + safe.Width;
        float safeBottom = safe.Y + safe.Height;

        float screenW = float.IsFinite(vp.ScreenWidth) && vp.ScreenWidth > 0f ? vp.ScreenWidth : safeRight;
        float screenH = float.IsFinite(vp.ScreenHeight) && vp.ScreenHeight > 0f ? vp.ScreenHeight : safeBottom;
        float baseScale = CoordinateMapper.ComputeResponsiveScale(screenH > 0f ? screenH : safe.Height);
        float minTactile = MathF.Ceiling(44f * baseScale);

        int clampedSelected = Math.Clamp(selectedSlot, 0, HotbarSlotCount - 1);

        // Hotbar (D-09, D-10): ONLY HotbarSlots and HotbarCollapseToggle depend on hotbarOrientation/hotbarCorner/hotbarExpanded.
        // Every other HUD control uses one invariant geometry so switching hotbar style or corner never moves anything else.
        var slots = new RectControl[HotbarSlotCount];
        RectControl hotbarCollapse;
        bool isVertical = hotbarOrientation == HotbarOrientation.Vertical;
        bool isTwoColumns = hotbarOrientation == HotbarOrientation.TwoColumns;
        bool isRightCorner = hotbarCorner is HotbarCorner.TopRight or HotbarCorner.BottomRight;
        bool isBottomCorner = hotbarCorner is HotbarCorner.BottomLeft or HotbarCorner.BottomRight;

        GridMetrics grid = ComputeGridMetrics(vp, safe, s);
        float chevReserveSize = MathF.Max(minTactile, MathF.Min(44f * s, grid.CellSize));

        if (isTwoColumns)
        {
            float slotSize = grid.CellSize;
            float slotPitch = grid.Pitch;
            float chevSize = chevReserveSize;
            float hbColsW = hotbarExpanded ? 2f * slotSize + grid.Gap : slotSize;
            float hbRowsH = hotbarExpanded ? 5f * slotSize + 4f * grid.Gap : slotSize;
            float hbTotalH = hotbarExpanded ? hbRowsH + grid.Gap + chevSize : slotSize;
            float hbTotalW = hotbarExpanded ? hbColsW : slotSize + grid.Gap + chevSize;

            float hbOriginX = isRightCorner ? safeRight - hbColsW : grid.OriginX;
            float hbOriginY = isBottomCorner ? safeBottom - hbTotalH : grid.OriginY;

            for (int col = 0; col < 2; col++)
            {
                for (int row = 0; row < 5; row++)
                {
                    int idx = SlotIndex(col, row);
                    bool visible = hotbarExpanded || idx == clampedSelected;
                    float sx = hotbarExpanded ? hbOriginX + col * slotPitch : (isRightCorner ? safeRight - slotSize : grid.OriginX);
                    float sy = hotbarExpanded ? hbOriginY + (4 - row) * slotPitch : (isBottomCorner ? safeBottom - slotSize : grid.OriginY);
                    var rect = new RectF(sx, sy, slotSize, slotSize);
                    slots[idx] = new RectControl(HudControlId.HotbarSlot0 + idx, rect, rect, visible);
                }
            }

            RectF chevRect = hotbarExpanded
                ? new RectF(isRightCorner ? safeRight - slotSize : hbOriginX, hbOriginY + 5f * slotPitch, slotSize, chevSize)
                : new RectF(
                    isRightCorner ? safeRight - hbTotalW : grid.OriginX + slotPitch,
                    isBottomCorner ? safeBottom - slotSize : grid.OriginY,
                    chevSize,
                    slotSize);
            hotbarCollapse = new RectControl(HudControlId.HotbarCollapseToggle, chevRect, chevRect, true);
        }
        else
        {
            float slotSize = MathF.Max(minTactile, 48f * s);
            float slotGap = 4f * s;
            float slotPitch = slotSize + slotGap;
            float chevronShort = MathF.Max(minTactile, 44f * s);

            if (hotbarExpanded)
            {
                float needed = 10f * slotSize + 10f * slotGap + chevronShort;
                float avail = isVertical ? safe.Height : safe.Width;
                if (needed > avail && avail > 10f * minTactile + minTactile)
                {
                    float ratio = avail / needed;
                    slotSize = MathF.Max(minTactile, MathF.Floor(slotSize * ratio));
                    slotGap = MathF.Max(2f * baseScale, MathF.Floor(slotGap * ratio));
                    slotPitch = slotSize + slotGap;
                    chevronShort = MathF.Max(minTactile, MathF.Floor(chevronShort * ratio));
                }
            }

            int visibleCount = hotbarExpanded ? HotbarSlotCount : 1;
            float hbSpanW = isVertical ? slotSize : visibleCount * slotSize + (visibleCount - 1) * slotGap + slotGap + chevronShort;
            float hbSpanH = isVertical ? visibleCount * slotSize + (visibleCount - 1) * slotGap + slotGap + chevronShort : slotSize;
            float hbStartX = isRightCorner ? safeRight - hbSpanW : safe.X;
            float hbStartY = isBottomCorner ? safeBottom - hbSpanH : safe.Y;

            for (int i = 0; i < HotbarSlotCount; i++)
            {
                bool visible = hotbarExpanded || i == clampedSelected;
                float sx;
                float sy;
                if (!hotbarExpanded && visible)
                {
                    sx = isRightCorner ? safeRight - slotSize : safe.X;
                    sy = isBottomCorner ? safeBottom - slotSize : safe.Y;
                }
                else
                {
                    sx = isVertical ? hbStartX : hbStartX + i * slotPitch;
                    sy = isVertical ? hbStartY + i * slotPitch : hbStartY;
                }
                var rect = new RectF(sx, sy, slotSize, slotSize);
                slots[i] = new RectControl(HudControlId.HotbarSlot0 + i, rect, rect, visible);
            }

            int chevronIndex = hotbarExpanded ? HotbarSlotCount : 1;
            float chevX;
            float chevY;
            if (isVertical)
            {
                chevX = hbStartX;
                chevY = hbStartY + (chevronIndex - 1) * slotPitch + slotSize + slotGap;
            }
            else if (isRightCorner && !hotbarExpanded)
            {
                chevX = safeRight - slotSize - slotGap - chevronShort;
                chevY = hbStartY;
            }
            else
            {
                chevX = hbStartX + (chevronIndex - 1) * slotPitch + slotSize + slotGap;
                chevY = hbStartY;
            }
            var chevRect = isVertical
                ? new RectF(chevX, chevY, slotSize, chevronShort)
                : new RectF(chevX, chevY, chevronShort, slotSize);
            hotbarCollapse = new RectControl(HudControlId.HotbarCollapseToggle, chevRect, chevRect, true);
        }

        // Fixed invariant geometry for all non-hotbar controls (independent of hotbar orientation, corner, or expanded state).
        float hotbarBottomReserve = grid.OriginY + 5f * grid.Pitch + chevReserveSize;
        float maxLeftW = MathF.Max(220f * baseScale, safe.Width * 0.46f);
        float maxLeftH = MathF.Max(140f * baseScale, safeBottom - (hotbarBottomReserve + 6f * baseScale));
        float gsLeft = MathF.Min(s, MathF.Min(maxLeftW / 368f, maxLeftH / 248f));
        gsLeft = MathF.Max(gsLeft, minTactile / 60f);

        float leftHalfW = 144f * gsLeft + 40f * gsLeft;
        float moveX = SafeClamp(safe.X + MathF.Max(208f * gsLeft, leftHalfW), safe.X + leftHalfW, safeRight - leftHalfW);
        float moveY = SafeClamp(safeBottom - MathF.Max(120f * gsLeft, 114f * gsLeft), safe.Y + 136f * gsLeft, safeBottom - 114f * gsLeft);
        if (moveY - 136f * gsLeft < hotbarBottomReserve + 4f && safe.Width > 2f * grid.Pitch + 2f * leftHalfW + 8f)
        {
            float minXRightOfHotbar = grid.OriginX + 2f * grid.Pitch + 4f + leftHalfW;
            if (minXRightOfHotbar + leftHalfW <= safe.X + safe.Width * 0.52f)
                moveX = MathF.Max(moveX, minXRightOfHotbar);
        }

        var moveCenter2 = new PointF(moveX, moveY);
        float stickHitR = MathF.Max(minTactile * 0.5f, 96f * gsLeft);
        var moveStick2 = new CircleControl(HudControlId.MoveStick, moveCenter2, 84f * gsLeft, stickHitR);
        float zoneLeft2 = safe.X;
        float zoneRight2 = MathF.Max(zoneLeft2, screenW * 0.45f);
        float zoneTop2 = MathF.Max(screenH * 0.42f, hotbarBottomReserve + 4f);
        var moveDynamicZone2 = new RectF(zoneLeft2, zoneTop2, zoneRight2 - zoneLeft2, MathF.Max(0f, screenH - zoneTop2));

        bool hasMinimap2 =
            float.IsFinite(minimapRect.X) &&
            float.IsFinite(minimapRect.Y) &&
            float.IsFinite(minimapRect.Width) &&
            float.IsFinite(minimapRect.Height) &&
            minimapRect.Width > 0f &&
            minimapRect.Height > 0f;
        float zoomSize2 = MathF.Max(minTactile, 44f * baseScale);

        float rightTopLimit = hasMinimap2 ? minimapRect.Y + minimapRect.Height + 6f * baseScale : safe.Y;
        float maxRightH = MathF.Max(140f * baseScale, safeBottom - rightTopLimit);
        float gsRight = MathF.Min(s, MathF.Min(maxLeftW / 368f, maxRightH / 248f));
        gsRight = MathF.Max(gsRight, minTactile / 60f);

        float rightHalfW = 144f * gsRight + 40f * gsRight;
        float aimX = SafeClamp(safeRight - MathF.Max(208f * gsRight, rightHalfW), safe.X + rightHalfW, safeRight - rightHalfW);
        float aimY = SafeClamp(safeBottom - MathF.Max(120f * gsRight, 114f * gsRight), safe.Y + 136f * gsRight, safeBottom - 114f * gsRight);
        var aimCenter2 = new PointF(aimX, aimY);
        var aimStick2 = new CircleControl(HudControlId.AimStick, aimCenter2, 84f * gsRight, MathF.Max(minTactile * 0.5f, 96f * gsRight));

        float colDxL = 144f * gsLeft;
        float colDxR = 144f * gsRight;
        float topR2 = MathF.Max(minTactile * 0.5f, 40f * gsLeft);
        float subR2 = MathF.Max(minTactile * 0.5f, 30f * gsLeft);
        float topR2R = MathF.Max(minTactile * 0.5f, 40f * gsRight);
        float subR2R = MathF.Max(minTactile * 0.5f, 30f * gsRight);

        float centerX2 = safe.X + safe.Width * 0.5f;
        float leftClusterRight = moveCenter2.X + colDxL + topR2;
        float rightClusterLeft = aimCenter2.X - colDxR - topR2R;
        float zoomY2 = safeBottom - zoomSize2;
        float zoomOutX2 = SafeClamp(leftClusterRight + 8f * baseScale, leftClusterRight + 4f, MathF.Max(leftClusterRight + 4f, centerX2 - zoomSize2 - 4f));
        float zoomInX2 = SafeClamp(rightClusterLeft - zoomSize2 - 8f * baseScale, MathF.Min(centerX2 + 4f, rightClusterLeft - zoomSize2 - 4f), rightClusterLeft - zoomSize2 - 4f);
        var zoomOut2 = SquareControl(HudControlId.ZoomOut, zoomOutX2, zoomY2, zoomSize2, showZoomButtons);
        var zoomIn2 = SquareControl(HudControlId.ZoomIn, zoomInX2, zoomY2, zoomSize2, showZoomButtons);

        float topD2 = topR2 * 2f;
        float subD2 = subR2 * 2f;
        float topD2R = topR2R * 2f;
        float subD2R = subR2R * 2f;

        var aimModeToggle2 = CenteredRect(HudControlId.AimModeToggle, moveCenter2.X - colDxL, moveCenter2.Y - 96f * gsLeft, topD2, topD2, topD2, topD2);
        var autoSwingToggle2 = CenteredRect(HudControlId.AutoSwingToggle, moveCenter2.X - colDxL, moveCenter2.Y + 8f * gsLeft, subD2, subD2, subD2, subD2);
        var smartCursor2 = new CircleControl(HudControlId.SmartCursor, new PointF(moveCenter2.X - colDxL, moveCenter2.Y + 84f * gsLeft), subR2, subR2);

        var quickHeal2 = CenteredRect(HudControlId.QuickHeal, moveCenter2.X + colDxL, moveCenter2.Y - 96f * gsLeft, topD2, topD2, topD2, topD2);
        var quickMana2 = CenteredRect(HudControlId.QuickMana, moveCenter2.X + colDxL, moveCenter2.Y + 8f * gsLeft, subD2, subD2, subD2, subD2);
        var quickBuff2 = CenteredRect(HudControlId.QuickBuff, moveCenter2.X + colDxL, moveCenter2.Y + 84f * gsLeft, subD2, subD2, subD2, subD2);

        var grapple2 = new CircleControl(HudControlId.Grapple, new PointF(aimCenter2.X - colDxR, aimCenter2.Y - 96f * gsRight), topR2R, topR2R);
        var useItem2 = new CircleControl(HudControlId.UseItem, new PointF(aimCenter2.X - colDxR, aimCenter2.Y + 8f * gsRight), subR2R, subR2R);
        var lockOn2 = new CircleControl(HudControlId.LockOn, new PointF(aimCenter2.X - colDxR, aimCenter2.Y + 84f * gsRight), subR2R, subR2R);

        var jump2 = new CircleControl(HudControlId.Jump, new PointF(aimCenter2.X + colDxR, aimCenter2.Y - 96f * gsRight), topR2R, topR2R);
        var mount2 = CenteredRect(HudControlId.Mount, aimCenter2.X + colDxR, aimCenter2.Y + 8f * gsRight, subD2R, subD2R, subD2R, subD2R);
        var interact2 = new CircleControl(HudControlId.Interact, new PointF(aimCenter2.X + colDxR, aimCenter2.Y + 84f * gsRight), subR2R, subR2R);

        float sideBtnSize2 = MathF.Max(minTactile, MathF.Min(48f * baseScale, grid.CellSize));
        float sideX2 = grid.OriginX + 2f * grid.Pitch;
        float sideY2 = grid.OriginY + grid.Pitch;
        var backpack2 = SquareControl(HudControlId.Backpack, sideX2, sideY2, sideBtnSize2);
        var pause2 = SquareControl(HudControlId.Pause, sideX2, sideY2 + sideBtnSize2 + grid.Gap, sideBtnSize2);

        float chatRightBound = hasMinimap2 ? minimapRect.X - 8f * baseScale : safeRight;
        float chatX2 = SafeClamp(chatRightBound - sideBtnSize2, safe.X, safeRight - sideBtnSize2);
        float chatY2 = safe.Y;
        var chat2 = SquareControl(HudControlId.Chat, chatX2, chatY2, sideBtnSize2);

        float closeSize2 = MathF.Max(minTactile, 48f * baseScale);
        var mapCloseX2 = SquareControl(HudControlId.MapCloseX, safeRight - closeSize2, safe.Y, closeSize2);

        return new HudLayout(
            Scale: s,
            SafeArea: safe,
            MoveMode: moveMode,
            HotbarOrientation: hotbarOrientation,
            HotbarExpanded: hotbarExpanded,
            SelectedSlot: clampedSelected,
            ShowZoomButtons: showZoomButtons,
            MoveStick: moveStick2,
            MoveStickThumbRadius: 40f * gsLeft,
            MoveStickDragRadius: 72f * gsLeft,
            MoveDynamicZone: moveDynamicZone2,
            AimStick: aimStick2,
            AimStickThumbRadius: 40f * gsRight,
            AimStickDragRadius: 72f * gsRight,
            Jump: jump2,
            Grapple: grapple2,
            Interact: interact2,
            SmartCursor: smartCursor2,
            LockOn: lockOn2,
            AimModeToggle: aimModeToggle2,
            AutoSwingToggle: autoSwingToggle2,
            HotbarSlots: slots,
            HotbarCollapseToggle: hotbarCollapse,
            QuickHeal: quickHeal2,
            QuickMana: quickMana2,
            QuickBuff: quickBuff2,
            Mount: mount2,
            ZoomIn: zoomIn2,
            ZoomOut: zoomOut2,
            MapCloseX: mapCloseX2,
            UseItem: useItem2,
            Backpack: backpack2,
            Pause: pause2,
            Chat: chat2,
            MoveStickActivationRadius: moveStick2.HitRadius * DefaultMoveStickActivationScale,
            HotbarCorner: hotbarCorner);
    }

    public static RectF GetHotbarBounds(HudLayout layout)
    {
        float minX = float.MaxValue;
        float minY = float.MaxValue;
        float maxX = float.MinValue;
        float maxY = float.MinValue;
        bool any = false;

        void Include(RectF r)
        {
            if (r.Width <= 0f || r.Height <= 0f)
                return;
            minX = MathF.Min(minX, r.X);
            minY = MathF.Min(minY, r.Y);
            maxX = MathF.Max(maxX, r.X + r.Width);
            maxY = MathF.Max(maxY, r.Y + r.Height);
            any = true;
        }

        if (layout.HotbarSlots != null)
        {
            for (int i = 0; i < layout.HotbarSlots.Length; i++)
            {
                if (layout.HotbarSlots[i].IsVisible)
                    Include(layout.HotbarSlots[i].HitRect);
            }
        }

        if (layout.HotbarCollapseToggle.IsVisible)
            Include(layout.HotbarCollapseToggle.HitRect);

        return any ? new RectF(minX, minY, maxX - minX, maxY - minY) : default;
    }

    public static HotbarCorner ResolveCornerFromPoint(PointF pos, RectF safeArea)
    {
        float midX = safeArea.Width > 1f ? safeArea.X + safeArea.Width * 0.5f : pos.X;
        float midY = safeArea.Height > 1f ? safeArea.Y + safeArea.Height * 0.5f : pos.Y;
        bool right = pos.X >= midX;
        bool bottom = pos.Y >= midY;
        return (right, bottom) switch
        {
            (false, false) => HotbarCorner.TopLeft,
            (true, false) => HotbarCorner.TopRight,
            (false, true) => HotbarCorner.BottomLeft,
            _ => HotbarCorner.BottomRight
        };
    }

    public static float GetEffectiveMoveStickActivationRadius(HudLayout layout)
    {
        if (layout.MoveStick.HitRadius <= 0f)
            return 0f;

        return float.IsFinite(layout.MoveStickActivationRadius) && layout.MoveStickActivationRadius > 0.01f
            ? layout.MoveStickActivationRadius
            : layout.MoveStick.HitRadius;
    }

    public static bool IsPointInMoveStickActivationArea(HudLayout layout, PointF pos)
    {
        if (!float.IsFinite(pos.X) || !float.IsFinite(pos.Y) || layout.MoveStick.HitRadius <= 0f)
            return false;

        float r = GetEffectiveMoveStickActivationRadius(layout);
        if (r <= 0f)
            return false;

        float dx = pos.X - layout.MoveStick.Center.X;
        float dy = pos.Y - layout.MoveStick.Center.Y;
        return dx * dx + dy * dy <= r * r;
    }

    public static HudControlId HitTestGameplay(
        HudLayout layout,
        PointF pos,
        bool allowMoveStick = true,
        bool allowAimStick = true)
    {
        if (!float.IsFinite(pos.X) || !float.IsFinite(pos.Y))
            return HudControlId.None;

        // Action Arc buttons and toggles first so they never lose touches to overlapping stick zones.
        if (layout.Jump.ContainsHit(pos)) return HudControlId.Jump;
        if (layout.Grapple.ContainsHit(pos)) return HudControlId.Grapple;
        if (layout.UseItem.ContainsHit(pos)) return HudControlId.UseItem;
        if (layout.Interact.ContainsHit(pos)) return HudControlId.Interact;
        if (layout.SmartCursor.ContainsHit(pos)) return HudControlId.SmartCursor;
        if (layout.LockOn.ContainsHit(pos)) return HudControlId.LockOn;
        if (ContainsHit(layout.AimModeToggle, pos)) return HudControlId.AimModeToggle;
        if (ContainsHit(layout.AutoSwingToggle, pos)) return HudControlId.AutoSwingToggle;

        if (ContainsHit(layout.Backpack, pos)) return HudControlId.Backpack;
        if (ContainsHit(layout.Pause, pos)) return HudControlId.Pause;
        if (ContainsHit(layout.Chat, pos)) return HudControlId.Chat;

        if (ContainsHit(layout.HotbarCollapseToggle, pos)) return HudControlId.HotbarCollapseToggle;
        for (int i = 0; i < layout.HotbarSlots.Length; i++)
        {
            if (ContainsHit(layout.HotbarSlots[i], pos))
                return layout.HotbarSlots[i].Id;
        }

        if (ContainsHit(layout.QuickHeal, pos)) return HudControlId.QuickHeal;
        if (ContainsHit(layout.QuickMana, pos)) return HudControlId.QuickMana;
        if (ContainsHit(layout.QuickBuff, pos)) return HudControlId.QuickBuff;
        if (ContainsHit(layout.Mount, pos)) return HudControlId.Mount;

        if (layout.ShowZoomButtons)
        {
            if (ContainsHit(layout.ZoomIn, pos)) return HudControlId.ZoomIn;
            if (ContainsHit(layout.ZoomOut, pos)) return HudControlId.ZoomOut;
        }

        if (allowAimStick && layout.AimStick.ContainsHit(pos)) return HudControlId.AimStick;

        if (allowMoveStick && IsPointInMoveStickActivationArea(layout, pos)) return HudControlId.MoveStick;

        return HudControlId.None;
    }

    public static bool IsHotbarInternalGap(HudLayout layout, PointF pos)
    {
        if (!float.IsFinite(pos.X) || !float.IsFinite(pos.Y))
            return false;

        if (ContainsHit(layout.HotbarCollapseToggle, pos))
            return false;

        float minX = float.MaxValue;
        float minY = float.MaxValue;
        float maxX = float.MinValue;
        float maxY = float.MinValue;
        bool anyVisible = false;

        for (int i = 0; i < layout.HotbarSlots.Length; i++)
        {
            RectControl slot = layout.HotbarSlots[i];
            if (!slot.IsVisible)
                continue;

            if (slot.HitRect.Contains(pos.X, pos.Y))
                return false;

            anyVisible = true;
            minX = MathF.Min(minX, slot.HitRect.X);
            minY = MathF.Min(minY, slot.HitRect.Y);
            maxX = MathF.Max(maxX, slot.HitRect.X + slot.HitRect.Width);
            maxY = MathF.Max(maxY, slot.HitRect.Y + slot.HitRect.Height);
        }

        if (!anyVisible)
            return false;

        if (layout.HotbarCollapseToggle.IsVisible)
        {
            RectF chev = layout.HotbarCollapseToggle.HitRect;
            minX = MathF.Min(minX, chev.X);
            minY = MathF.Min(minY, chev.Y);
            maxX = MathF.Max(maxX, chev.X + chev.Width);
            maxY = MathF.Max(maxY, chev.Y + chev.Height);
        }

        return new RectF(minX, minY, maxX - minX, maxY - minY).Contains(pos.X, pos.Y);
    }

    private static float SafeClamp(float value, float min, float max) =>
        min <= max ? Math.Clamp(value, min, max) : (min + max) * 0.5f;

    private static bool ContainsHit(RectControl ctrl, PointF pos) =>
        ctrl.IsVisible && ctrl.HitRect.Contains(pos.X, pos.Y);

    private static RectControl SquareControl(HudControlId id, float x, float y, float size, bool isVisible = true)
    {
        var rect = new RectF(x, y, size, size);
        return new RectControl(id, rect, rect, isVisible);
    }

    private static RectControl CenteredRect(
        HudControlId id,
        float cx,
        float cy,
        float visW,
        float visH,
        float hitW,
        float hitH) =>
        new(
            id,
            new RectF(cx - visW * 0.5f, cy - visH * 0.5f, visW, visH),
            new RectF(cx - hitW * 0.5f, cy - hitH * 0.5f, hitW, hitH),
            true);
}
