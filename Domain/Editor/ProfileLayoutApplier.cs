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
        float scale)
    {
        float s = float.IsFinite(scale) && scale > 0f ? scale : 1f;
        var opacities = new Dictionary<HudControlId, float>();

        CircleControl ApplyCircle(CircleControl ctrl)
        {
            ControlLayoutOverride? ov = profile.GetOverride(ctrl.Id);
            if (ov == null)
                return ctrl;

            opacities[ctrl.Id] = Math.Clamp(ov.Opacity, 0.1f, 1.0f);
            float ovScale = ov.Enabled ? Math.Clamp(ov.Scale, 0.5f, 2.5f) : 0f;
            var center = new PointF(ctrl.Center.X + ov.OffsetX, ctrl.Center.Y + ov.OffsetY);
            return new CircleControl(ctrl.Id, center, ctrl.VisualRadius * ovScale, ctrl.HitRadius * ovScale);
        }

        RectControl ApplyRect(RectControl ctrl)
        {
            ControlLayoutOverride? ov = profile.GetOverride(ctrl.Id);
            if (ov == null)
                return ctrl;

            opacities[ctrl.Id] = Math.Clamp(ov.Opacity, 0.1f, 1.0f);
            if (!ov.Enabled)
                return ctrl with { IsVisible = false };

            float ovScale = Math.Clamp(ov.Scale, 0.5f, 2.5f);
            return new RectControl(
                ctrl.Id,
                ScaleCentered(ctrl.VisualRect, ov.OffsetX, ov.OffsetY, ovScale),
                ScaleCentered(ctrl.HitRect, ov.OffsetX, ov.OffsetY, ovScale),
                ctrl.IsVisible);
        }

        HudLayout applied = baseLayout with
        {
            MoveStick = ApplyCircle(baseLayout.MoveStick),
            AimStick = ApplyCircle(baseLayout.AimStick),
            Jump = ApplyCircle(baseLayout.Jump),
            Grapple = ApplyCircle(baseLayout.Grapple),
            Interact = ApplyCircle(baseLayout.Interact),
            SmartCursor = ApplyCircle(baseLayout.SmartCursor),
            LockOn = ApplyCircle(baseLayout.LockOn),
            AimModeToggle = ApplyRect(baseLayout.AimModeToggle),
            AutoSwingToggle = ApplyRect(baseLayout.AutoSwingToggle),
            QuickHeal = ApplyRect(baseLayout.QuickHeal),
            QuickMana = ApplyRect(baseLayout.QuickMana),
            QuickBuff = ApplyRect(baseLayout.QuickBuff),
            Mount = ApplyRect(baseLayout.Mount),
            ZoomIn = ApplyRect(baseLayout.ZoomIn),
            ZoomOut = ApplyRect(baseLayout.ZoomOut)
        };

        float cycleW = 92f * s;
        float cycleH = 30f * s;
        float cycleX = safeArea.X + Math.Clamp(profile.CycleProfileX, 0f, 1f) * safeArea.Width - cycleW * 0.5f;
        float cycleY = safeArea.Y + Math.Clamp(profile.CycleProfileY, 0f, 1f) * safeArea.Height - cycleH * 0.5f;
        var cycleRect = new RectF(cycleX, cycleY, cycleW, cycleH);
        var cycleControl = new RectControl(HudControlId.CycleProfile, cycleRect, cycleRect, profile.ShowCycleProfileButton);

        var customButtons = new CustomButtonLayout[profile.CustomButtons.Count];
        for (int i = 0; i < profile.CustomButtons.Count; i++)
        {
            CustomKeybindButtonSpec spec = profile.CustomButtons[i];
            float size = 46f * s * Math.Clamp(spec.Scale, 0.5f, 2.5f);
            float cx = safeArea.X + Math.Clamp(spec.NormalizedX, 0f, 1f) * safeArea.Width;
            float cy = safeArea.Y + Math.Clamp(spec.NormalizedY, 0f, 1f) * safeArea.Height;
            var rect = new RectF(cx - size * 0.5f, cy - size * 0.5f, size, size);
            customButtons[i] = new CustomButtonLayout(spec, rect, rect);
        }

        return new AppliedHudLayout(applied, cycleControl, customButtons, opacities);
    }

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
