#nullable enable
using System;
using System.Collections.Generic;
using tModMobile.Domain.Hud;
using tModMobile.Domain.Input;

namespace tModMobile.Domain.Editor;

public readonly record struct CustomButtonLayout(
    CustomKeybindButtonSpec Spec,
    RectF VisualRect,
    RectF HitRect);

public sealed record AppliedHudLayout(
    HudLayout Layout,
    RectControl CycleProfile,
    CustomButtonLayout[] CustomButtons,
    IReadOnlyDictionary<HudControlId, float> OpacityMultipliers);

public static class ProfileLayoutApplier
{
    public static AppliedHudLayout Apply(
        HudLayout baseLayout,
        LayoutProfile profile,
        RectF safeArea,
        float scale,
        IReadOnlySet<string>? activeMods = null)
    {
        float s = float.IsFinite(scale) && scale > 0f ? scale : 1f;
        var opacities = new Dictionary<HudControlId, float>();

        static float FiniteOr(float value, float fallback) => float.IsFinite(value) ? value : fallback;

        CircleControl ClampCircle(CircleControl c)
        {
            if (safeArea.Width <= 0f || safeArea.Height <= 0f)
                return c;

            float r = MathF.Min(c.HitRadius, MathF.Min(safeArea.Width, safeArea.Height) * 0.5f);
            float cx = SafeClamp(c.Center.X, safeArea.X + r, safeArea.X + safeArea.Width - r);
            float cy = SafeClamp(c.Center.Y, safeArea.Y + r, safeArea.Y + safeArea.Height - r);
            return new CircleControl(c.Id, new PointF(cx, cy), MathF.Min(c.VisualRadius, r), r);
        }

        RectControl ClampRect(RectControl r)
        {
            if (!r.IsVisible || safeArea.Width <= 0f || safeArea.Height <= 0f)
                return r;

            RectF ClampBox(RectF box)
            {
                float w = MathF.Min(box.Width, safeArea.Width);
                float h = MathF.Min(box.Height, safeArea.Height);
                float x = SafeClamp(box.X, safeArea.X, safeArea.X + safeArea.Width - w);
                float y = SafeClamp(box.Y, safeArea.Y, safeArea.Y + safeArea.Height - h);
                return new RectF(x, y, w, h);
            }

            return new RectControl(r.Id, ClampBox(r.VisualRect), ClampBox(r.HitRect), r.IsVisible);
        }

        CircleControl ApplyCircle(CircleControl ctrl)
        {
            ControlLayoutOverride? ov = profile.GetOverride(ctrl.Id);
            if (ov == null)
                return ClampCircle(ctrl);

            opacities[ctrl.Id] = Math.Clamp(FiniteOr(ov.Opacity, 1f), 0.1f, 1.0f);
            float ovScale = ov.Enabled ? Math.Clamp(FiniteOr(ov.Scale, 1f), 0.5f, 2.5f) : 0f;
            var center = new PointF(ctrl.Center.X + FiniteOr(ov.OffsetX, 0f), ctrl.Center.Y + FiniteOr(ov.OffsetY, 0f));
            return ClampCircle(new CircleControl(ctrl.Id, center, ctrl.VisualRadius * ovScale, ctrl.HitRadius * ovScale));
        }

        RectControl ApplyRect(RectControl ctrl)
        {
            ControlLayoutOverride? ov = profile.GetOverride(ctrl.Id);
            if (ov == null)
                return ClampRect(ctrl);

            opacities[ctrl.Id] = Math.Clamp(FiniteOr(ov.Opacity, 1f), 0.1f, 1.0f);
            if (!ov.Enabled)
                return ctrl with { IsVisible = false };

            float ovScale = Math.Clamp(FiniteOr(ov.Scale, 1f), 0.5f, 2.5f);
            float ox = FiniteOr(ov.OffsetX, 0f);
            float oy = FiniteOr(ov.OffsetY, 0f);
            return ClampRect(new RectControl(
                ctrl.Id,
                ScaleCentered(ctrl.VisualRect, ox, oy, ovScale),
                ScaleCentered(ctrl.HitRect, ox, oy, ovScale),
                ctrl.IsVisible));
        }

        CircleControl appliedMoveStick = ApplyCircle(baseLayout.MoveStick);
        float moveAoeScale = Math.Clamp(
            FiniteOr(profile.MoveStickActivationScale, HudLayoutBuilder.DefaultMoveStickActivationScale),
            HudLayoutBuilder.MinMoveStickActivationScale,
            HudLayoutBuilder.MaxMoveStickActivationScale);
        float moveAoeRadius = appliedMoveStick.HitRadius > 0f ? appliedMoveStick.HitRadius * moveAoeScale : 0f;

        HudLayout applied = baseLayout with
        {
            MoveStick = appliedMoveStick,
            MoveStickActivationRadius = moveAoeRadius,
            AimStick = ApplyCircle(baseLayout.AimStick),
            Jump = ApplyCircle(baseLayout.Jump),
            Grapple = ApplyCircle(baseLayout.Grapple),
            Interact = ApplyCircle(baseLayout.Interact),
            SmartCursor = ApplyCircle(baseLayout.SmartCursor),
            LockOn = ApplyCircle(baseLayout.LockOn),
            UseItem = ApplyCircle(baseLayout.UseItem),
            AimModeToggle = ApplyRect(baseLayout.AimModeToggle),
            AutoSwingToggle = ApplyRect(baseLayout.AutoSwingToggle),
            QuickHeal = ApplyRect(baseLayout.QuickHeal),
            QuickMana = ApplyRect(baseLayout.QuickMana),
            QuickBuff = ApplyRect(baseLayout.QuickBuff),
            Mount = ApplyRect(baseLayout.Mount),
            ZoomIn = ApplyRect(baseLayout.ZoomIn),
            ZoomOut = ApplyRect(baseLayout.ZoomOut),
            Backpack = ApplyRect(baseLayout.Backpack),
            Pause = ApplyRect(baseLayout.Pause),
            Chat = ApplyRect(baseLayout.Chat)
        };

        float minTactile = 44f * s;
        float cycleW = 92f * s;
        float cycleH = 30f * s;
        float cycleHitW = MathF.Max(minTactile, cycleW);
        float cycleHitH = MathF.Max(minTactile, cycleH);
        float cycleCx = safeArea.X + Math.Clamp(FiniteOr(profile.CycleProfileX, 0.50f), 0f, 1f) * safeArea.Width;
        float cycleCy = safeArea.Y + Math.Clamp(FiniteOr(profile.CycleProfileY, 0.08f), 0f, 1f) * safeArea.Height;
        if (safeArea.Width > 0f && safeArea.Height > 0f)
        {
            cycleCx = SafeClamp(cycleCx, safeArea.X + cycleHitW * 0.5f, safeArea.X + safeArea.Width - cycleHitW * 0.5f);
            cycleCy = SafeClamp(cycleCy, safeArea.Y + cycleHitH * 0.5f, safeArea.Y + safeArea.Height - cycleHitH * 0.5f);
        }
        var cycleVisual = new RectF(cycleCx - cycleW * 0.5f, cycleCy - cycleH * 0.5f, cycleW, cycleH);
        var cycleHit = new RectF(cycleCx - cycleHitW * 0.5f, cycleCy - cycleHitH * 0.5f, cycleHitW, cycleHitH);
        var cycleControl = new RectControl(HudControlId.CycleProfile, cycleVisual, cycleHit, profile.ShowCycleProfileButton);

        var customButtonList = new List<CustomButtonLayout>(profile.CustomButtons.Count);
        for (int i = 0; i < profile.CustomButtons.Count; i++)
        {
            CustomKeybindButtonSpec spec = profile.CustomButtons[i];
            if (!ProfileMatcher.IsButtonModActive(spec.ModName, activeMods))
                continue;

            float btnScale = Math.Clamp(FiniteOr(spec.Scale, 1f), 0.5f, 2.5f);
            float size = 46f * s * btnScale;
            float hitSize = MathF.Max(minTactile, size);
            float nx = Math.Clamp(FiniteOr(spec.NormalizedX, 0.5f), 0f, 1f);
            float ny = Math.Clamp(FiniteOr(spec.NormalizedY, 0.5f), 0f, 1f);
            float cx = safeArea.X + nx * safeArea.Width;
            float cy = safeArea.Y + ny * safeArea.Height;
            if (safeArea.Width > 0f && safeArea.Height > 0f)
            {
                cx = SafeClamp(cx, safeArea.X + hitSize * 0.5f, safeArea.X + safeArea.Width - hitSize * 0.5f);
                cy = SafeClamp(cy, safeArea.Y + hitSize * 0.5f, safeArea.Y + safeArea.Height - hitSize * 0.5f);
            }
            var visualRect = new RectF(cx - size * 0.5f, cy - size * 0.5f, size, size);
            var hitRect = new RectF(cx - hitSize * 0.5f, cy - hitSize * 0.5f, hitSize, hitSize);
            customButtonList.Add(new CustomButtonLayout(spec, visualRect, hitRect));
        }

        return new AppliedHudLayout(applied, cycleControl, customButtonList.ToArray(), opacities);
    }

    public static IReadOnlyList<(HudControlId A, HudControlId B)> FindConflicts(AppliedHudLayout applied)
    {
        var conflicts = new List<(HudControlId A, HudControlId B)>();
        HudLayout l = applied.Layout;

        var rects = new List<(HudControlId Id, bool IsCircle, CircleControl Circle, RectF Rect)>
        {
            (l.MoveStick.Id, true, l.MoveStick, default),
            (l.AimStick.Id, true, l.AimStick, default),
            (l.Jump.Id, true, l.Jump, default),
            (l.Grapple.Id, true, l.Grapple, default),
            (l.Interact.Id, true, l.Interact, default),
            (l.SmartCursor.Id, true, l.SmartCursor, default),
            (l.LockOn.Id, true, l.LockOn, default)
        };

        void AddRect(RectControl rc)
        {
            if (rc.IsVisible)
                rects.Add((rc.Id, false, default, rc.HitRect));
        }

        AddRect(l.AimModeToggle);
        AddRect(l.AutoSwingToggle);
        AddRect(l.QuickHeal);
        AddRect(l.QuickMana);
        AddRect(l.QuickBuff);
        AddRect(l.Mount);
        AddRect(l.ZoomIn);
        AddRect(l.ZoomOut);
        AddRect(l.HotbarCollapseToggle);
        AddRect(applied.CycleProfile);
        for (int i = 0; i < l.HotbarSlots.Length; i++)
            AddRect(l.HotbarSlots[i]);

        for (int i = 0; i < rects.Count; i++)
        {
            var a = rects[i];
            if (a.IsCircle && a.Circle.HitRadius <= 0f)
                continue;

            for (int j = i + 1; j < rects.Count; j++)
            {
                var b = rects[j];
                if (b.IsCircle && b.Circle.HitRadius <= 0f)
                    continue;

                bool overlap = (a.IsCircle, b.IsCircle) switch
                {
                    (true, true) => CirclesOverlap(a.Circle, b.Circle),
                    (true, false) => CircleRectOverlap(a.Circle, b.Rect),
                    (false, true) => CircleRectOverlap(b.Circle, a.Rect),
                    (false, false) => RectsOverlap(a.Rect, b.Rect)
                };

                if (overlap)
                    conflicts.Add((a.Id, b.Id));
            }
        }

        return conflicts;
    }

    public static bool HasAnyConflict(
        AppliedHudLayout applied,
        out IReadOnlyList<(HudControlId A, HudControlId B)> builtInConflicts,
        out HashSet<string> customConflicts)
    {
        var builtIn = new List<(HudControlId A, HudControlId B)>(FindConflicts(applied));
        customConflicts = new HashSet<string>(StringComparer.Ordinal);
        HudLayout l = applied.Layout;

        var targets = new List<(HudControlId Id, string? CustomId, bool IsCircle, CircleControl Circle, RectF Rect)>
        {
            (l.MoveStick.Id, null, true, l.MoveStick, default),
            (l.AimStick.Id, null, true, l.AimStick, default),
            (l.Jump.Id, null, true, l.Jump, default),
            (l.Grapple.Id, null, true, l.Grapple, default),
            (l.Interact.Id, null, true, l.Interact, default),
            (l.SmartCursor.Id, null, true, l.SmartCursor, default),
            (l.LockOn.Id, null, true, l.LockOn, default)
        };

        if (l.UseItem.HitRadius > 0f)
            targets.Add((l.UseItem.Id, null, true, l.UseItem, default));

        void AddRectTarget(RectControl rc)
        {
            if (rc.IsVisible)
                targets.Add((rc.Id, null, false, default, rc.HitRect));
        }

        AddRectTarget(l.AimModeToggle);
        AddRectTarget(l.AutoSwingToggle);
        AddRectTarget(l.QuickHeal);
        AddRectTarget(l.QuickMana);
        AddRectTarget(l.QuickBuff);
        AddRectTarget(l.Mount);
        AddRectTarget(l.ZoomIn);
        AddRectTarget(l.ZoomOut);
        AddRectTarget(l.Backpack);
        AddRectTarget(l.Pause);
        AddRectTarget(l.Chat);
        AddRectTarget(l.HotbarCollapseToggle);
        AddRectTarget(applied.CycleProfile);
        for (int i = 0; i < l.HotbarSlots.Length; i++)
            AddRectTarget(l.HotbarSlots[i]);

        for (int i = 0; i < applied.CustomButtons.Length; i++)
        {
            CustomButtonLayout cb = applied.CustomButtons[i];
            targets.Add((HudControlId.None, cb.Spec.Id, false, default, cb.HitRect));
        }

        for (int i = 0; i < targets.Count; i++)
        {
            var a = targets[i];
            if (a.IsCircle && a.Circle.HitRadius <= 0f)
                continue;

            for (int j = i + 1; j < targets.Count; j++)
            {
                var b = targets[j];
                if (b.IsCircle && b.Circle.HitRadius <= 0f)
                    continue;

                if (a.CustomId == null && b.CustomId == null &&
                    a.Id != HudControlId.UseItem && b.Id != HudControlId.UseItem &&
                    a.Id != HudControlId.Backpack && b.Id != HudControlId.Backpack &&
                    a.Id != HudControlId.Pause && b.Id != HudControlId.Pause &&
                    a.Id != HudControlId.Chat && b.Id != HudControlId.Chat)
                {
                    continue; // Already checked by FindConflicts
                }

                bool overlap = (a.IsCircle, b.IsCircle) switch
                {
                    (true, true) => CirclesOverlap(a.Circle, b.Circle),
                    (true, false) => CircleRectOverlap(a.Circle, b.Rect),
                    (false, true) => CircleRectOverlap(b.Circle, a.Rect),
                    (false, false) => RectsOverlap(a.Rect, b.Rect)
                };

                if (!overlap)
                    continue;

                if (a.CustomId != null)
                    customConflicts.Add(a.CustomId);
                if (b.CustomId != null)
                    customConflicts.Add(b.CustomId);
                if (a.CustomId == null && b.CustomId == null)
                    builtIn.Add((a.Id, b.Id));
            }
        }

        builtInConflicts = builtIn;
        return builtIn.Count > 0 || customConflicts.Count > 0;
    }

    private static bool CirclesOverlap(CircleControl a, CircleControl b)
    {
        float dx = a.Center.X - b.Center.X;
        float dy = a.Center.Y - b.Center.Y;
        float sum = a.HitRadius + b.HitRadius;
        return dx * dx + dy * dy < sum * sum - 0.01f;
    }

    private static bool CircleRectOverlap(CircleControl c, RectF r)
    {
        float cx = SafeClamp(c.Center.X, r.X, r.X + r.Width);
        float cy = SafeClamp(c.Center.Y, r.Y, r.Y + r.Height);
        float dx = c.Center.X - cx;
        float dy = c.Center.Y - cy;
        return dx * dx + dy * dy < c.HitRadius * c.HitRadius - 0.01f;
    }

    private static float SafeClamp(float value, float min, float max) =>
        min <= max ? Math.Clamp(value, min, max) : (min + max) * 0.5f;

    private static bool RectsOverlap(RectF a, RectF b) =>
        a.X < b.X + b.Width - 0.01f && a.X + a.Width > b.X + 0.01f &&
        a.Y < b.Y + b.Height - 0.01f && a.Y + a.Height > b.Y + 0.01f;

    public static int HitTestCustomButton(CustomButtonLayout[] buttons, PointF pos)
    {
        for (int i = buttons.Length - 1; i >= 0; i--)
        {
            if (buttons[i].HitRect.Contains(pos.X, pos.Y))
                return i;
        }

        return -1;
    }

    private static RectF ScaleCentered(RectF r, float ox, float oy, float scale)
    {
        float cx = r.X + r.Width * 0.5f + ox;
        float cy = r.Y + r.Height * 0.5f + oy;
        float w = r.Width * scale;
        float h = r.Height * scale;
        return new RectF(cx - w * 0.5f, cy - h * 0.5f, w, h);
    }
}
