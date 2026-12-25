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
    RectControl MapCloseX);

public static class HudLayoutBuilder
{
    public const int HotbarSlotCount = 10;

    public static int SlotIndex(int col, int row)
    {
        if (col < 0 || col >= 10)
            throw new ArgumentOutOfRangeException(nameof(col));
        if (row < 0 || row >= 5)
            throw new ArgumentOutOfRangeException(nameof(row));

        return col < 2
            ? 2 * row + col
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

    public static HudLayout Build(
        ViewportSnapshot vp,
        RectF safeArea,
        float responsiveScale,
        MovementStickMode moveMode,
        HotbarOrientation hotbarOrientation,
        bool hotbarExpanded,
        int selectedSlot,
        bool showZoomButtons,
        RectF minimapRect)
    {
        float s = float.IsFinite(responsiveScale) && responsiveScale > 0f
            ? Math.Clamp(responsiveScale, CoordinateMapper.MinResponsiveScale, CoordinateMapper.MaxResponsiveScale)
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

        int clampedSelected = Math.Clamp(selectedSlot, 0, HotbarSlotCount - 1);

        // Hotbar (D-09, D-10, 06-UI-SPEC): TwoColumns 2x5 (64h + 4h gap) or legacy Horizontal/Vertical (48s + 4s gap).
        var slots = new RectControl[HotbarSlotCount];
        RectControl hotbarCollapse;
        bool isVertical = hotbarOrientation == HotbarOrientation.Vertical;
        bool isTwoColumns = hotbarOrientation == HotbarOrientation.TwoColumns;

        if (isTwoColumns)
        {
            float slotSize = 64f * s;
            float slotGap = 4f * s;
            float slotPitch = slotSize + slotGap;
            float chevHeight = MathF.Max(44f * s, 44f);
            for (int col = 0; col < 2; col++)
            {
                for (int row = 0; row < 5; row++)
                {
                    int idx = SlotIndex(col, row);
                    bool visible = hotbarExpanded || idx == clampedSelected;
                    float sx = hotbarExpanded ? safe.X + col * slotPitch : safe.X;
                    float sy = hotbarExpanded ? safe.Y + (4 - row) * slotPitch : safe.Y;
                    var rect = new RectF(sx, sy, slotSize, slotSize);
                    slots[idx] = new RectControl(HudControlId.HotbarSlot0 + idx, rect, rect, visible);
                }
            }

            RectF chevRect = hotbarExpanded
                ? new RectF(safe.X, safe.Y + 5f * slotPitch, slotSize, chevHeight)
                : new RectF(safe.X + slotPitch, safe.Y, MathF.Max(44f * s, 44f), slotSize);
            hotbarCollapse = new RectControl(HudControlId.HotbarCollapseToggle, chevRect, chevRect, true);
        }
        else
        {
            float slotSize = 48f * s;
            float slotGap = 4f * s;
            float slotPitch = 52f * s;
            float chevronShort = 44f * s;

            for (int i = 0; i < HotbarSlotCount; i++)
            {
                float sx = isVertical ? safe.X : safe.X + i * slotPitch;
                float sy = isVertical ? safe.Y + i * slotPitch : safe.Y;
                bool visible = hotbarExpanded || i == clampedSelected;
                // Collapsed hotbar snaps the sole visible slot to the safe origin so no empty gap floats left/top.
                if (!hotbarExpanded && visible)
                {
                    sx = safe.X;
                    sy = safe.Y;
                }
                var rect = new RectF(sx, sy, slotSize, slotSize);
                slots[i] = new RectControl(HudControlId.HotbarSlot0 + i, rect, rect, visible);
            }

            int chevronIndex = hotbarExpanded ? HotbarSlotCount : 1;
            float chevX = isVertical ? safe.X : safe.X + (chevronIndex - 1) * slotPitch + slotSize + slotGap;
            float chevY = isVertical ? safe.Y + (chevronIndex - 1) * slotPitch + slotSize + slotGap : safe.Y;
            var chevRect = isVertical
                ? new RectF(chevX, chevY, slotSize, chevronShort)
                : new RectF(chevX, chevY, chevronShort, slotSize);
            hotbarCollapse = new RectControl(HudControlId.HotbarCollapseToggle, chevRect, chevRect, true);
        }

        // Movement stick (D-01): 168dp base (r=84), 64dp thumb (r=32), 72dp drag, 104dp fixed hit.
        var moveCenter = new PointF(safe.X + 128f * s, safeBottom - 128f * s);
        var moveStick = new CircleControl(HudControlId.MoveStick, moveCenter, 84f * s, 104f * s);
        float zoneLeft = isVertical ? safe.X + 56f * s : safe.X;
        float zoneRight = MathF.Max(zoneLeft, screenW * 0.45f);
        float zoneTop = screenH * 0.42f;
        var moveDynamicZone = new RectF(zoneLeft, zoneTop, zoneRight - zoneLeft, MathF.Max(0f, screenH - zoneTop));

        // Aim/Use stick and Action Arc (D-03, D-04, D-12, D-13) matching 02-UI-SPEC.md offsets.
        float ax = safeRight - 180f * s;
        float ay = safeBottom - 108f * s;
        var aimStick = new CircleControl(HudControlId.AimStick, new PointF(ax, ay), 72f * s, 80f * s);
        var jump = new CircleControl(HudControlId.Jump, new PointF(ax + 108f * s, ay + 56f * s), 32f * s, 36f * s);
        var grapple = new CircleControl(HudControlId.Grapple, new PointF(ax - 104f * s, ay - 68f * s), 30f * s, 34f * s);
        var interact = new CircleControl(HudControlId.Interact, new PointF(ax + 112f * s, ay - 28f * s), 28f * s, 32f * s);
        var smartCursor = new CircleControl(HudControlId.SmartCursor, new PointF(ax - 36f * s, ay - 112f * s), 20f * s, 22f * s);
        var lockOn = new CircleControl(HudControlId.LockOn, new PointF(ax + 36f * s, ay - 112f * s), 20f * s, 22f * s);
        var aimModeToggle = CenteredRect(HudControlId.AimModeToggle, ax - 108f * s, ay + 8f * s, 40f * s, 36f * s, 44f * s, 40f * s);
        var autoSwingToggle = CenteredRect(HudControlId.AutoSwingToggle, ax - 96f * s, ay + 64f * s, 40f * s, 36f * s, 44f * s, 40f * s);

        // Quick Actions 1x4 bar (D-11): 48dp buttons with 8dp gap (216dp total), 24dp below minimap.
        bool hasMinimap =
            float.IsFinite(minimapRect.X) &&
            float.IsFinite(minimapRect.Y) &&
            float.IsFinite(minimapRect.Width) &&
            float.IsFinite(minimapRect.Height) &&
            minimapRect.Width > 0f &&
            minimapRect.Height > 0f;
        float quickSize = 48f * s;
        float quickGap = 8f * s;
        float quickStartX = safeRight - (4f * quickSize + 3f * quickGap);
        float quickY = hasMinimap ? minimapRect.Y + minimapRect.Height + 24f * s : safe.Y + 16f * s;

        var quickHeal = SquareControl(HudControlId.QuickHeal, quickStartX, quickY, quickSize);
        var quickMana = SquareControl(HudControlId.QuickMana, quickStartX + (quickSize + quickGap), quickY, quickSize);
        var quickBuff = SquareControl(HudControlId.QuickBuff, quickStartX + 2f * (quickSize + quickGap), quickY, quickSize);
        var mount = SquareControl(HudControlId.Mount, quickStartX + 3f * (quickSize + quickGap), quickY, quickSize);

        // Optional Zoom +/- pair (D-14): 44dp buttons with 8dp gap (96dp total), 24dp below Quick Actions.
        float zoomSize = 44f * s;
        float zoomGap = 8f * s;
        float zoomStartX = safeRight - (2f * zoomSize + zoomGap);
        float zoomY = quickY + quickSize + 24f * s;
        var zoomIn = SquareControl(HudControlId.ZoomIn, zoomStartX, zoomY, zoomSize, showZoomButtons);
        var zoomOut = SquareControl(HudControlId.ZoomOut, zoomStartX + zoomSize + zoomGap, zoomY, zoomSize, showZoomButtons);

        // Fullscreen Map Close X (D-15): 48dp at top-right of safe area (not part of HitTestGameplay).
        float closeSize = 48f * s;
        var mapCloseX = SquareControl(HudControlId.MapCloseX, safeRight - closeSize, safe.Y, closeSize);

        return new HudLayout(
            Scale: s,
            SafeArea: safe,
            MoveMode: moveMode,
            HotbarOrientation: hotbarOrientation,
            HotbarExpanded: hotbarExpanded,
            SelectedSlot: clampedSelected,
            ShowZoomButtons: showZoomButtons,
            MoveStick: moveStick,
            MoveStickThumbRadius: 32f * s,
            MoveStickDragRadius: 72f * s,
            MoveDynamicZone: moveDynamicZone,
            AimStick: aimStick,
            AimStickThumbRadius: 30f * s,
            AimStickDragRadius: 64f * s,
            Jump: jump,
            Grapple: grapple,
            Interact: interact,
            SmartCursor: smartCursor,
            LockOn: lockOn,
            AimModeToggle: aimModeToggle,
            AutoSwingToggle: autoSwingToggle,
            HotbarSlots: slots,
            HotbarCollapseToggle: hotbarCollapse,
            QuickHeal: quickHeal,
            QuickMana: quickMana,
            QuickBuff: quickBuff,
            Mount: mount,
            ZoomIn: zoomIn,
            ZoomOut: zoomOut,
            MapCloseX: mapCloseX);
    }

    public static HudControlId HitTestGameplay(HudLayout layout, PointF pos)
    {
        if (!float.IsFinite(pos.X) || !float.IsFinite(pos.Y))
            return HudControlId.None;

        // Action Arc buttons and toggles first so they never lose touches to overlapping stick zones.
        if (layout.Jump.ContainsHit(pos)) return HudControlId.Jump;
        if (layout.Grapple.ContainsHit(pos)) return HudControlId.Grapple;
        if (layout.Interact.ContainsHit(pos)) return HudControlId.Interact;
        if (layout.SmartCursor.ContainsHit(pos)) return HudControlId.SmartCursor;
        if (layout.LockOn.ContainsHit(pos)) return HudControlId.LockOn;
        if (ContainsHit(layout.AimModeToggle, pos)) return HudControlId.AimModeToggle;
        if (ContainsHit(layout.AutoSwingToggle, pos)) return HudControlId.AutoSwingToggle;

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

        if (layout.AimStick.ContainsHit(pos)) return HudControlId.AimStick;

        bool hitMove = layout.MoveMode == MovementStickMode.Fixed
            ? layout.MoveStick.ContainsHit(pos)
            : layout.MoveDynamicZone.Contains(pos.X, pos.Y);
        if (hitMove) return HudControlId.MoveStick;

        return HudControlId.None;
    }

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
