#nullable enable
using System;
using tModMobile.Domain.Hud;

namespace tModMobile.Domain.Editor;

public sealed class EditorSessionState
{
    public bool IsOpen { get; private set; }
    public HudControlId SelectedControl { get; set; } = HudControlId.None;
    public string? SelectedCustomButtonId { get; set; }
    public LayoutProfile WorkingCopy { get; private set; } = new();
    private LayoutProfile? _originalSnapshot;

    public void Open(LayoutProfile activeProfile)
    {
        _originalSnapshot = activeProfile.Clone();
        WorkingCopy = activeProfile.Clone();
        SelectedControl = HudControlId.None;
        SelectedCustomButtonId = null;
        IsOpen = true;
    }

    public LayoutProfile? Apply()
    {
        if (!IsOpen)
            return null;

        LayoutProfile result = WorkingCopy.Clone();
        _originalSnapshot = null;
        IsOpen = false;
        SelectedControl = HudControlId.None;
        SelectedCustomButtonId = null;
        return result;
    }

    public LayoutProfile? Cancel()
    {
        if (!IsOpen)
            return null;

        LayoutProfile? restored = _originalSnapshot?.Clone();
        _originalSnapshot = null;
        IsOpen = false;
        SelectedControl = HudControlId.None;
        SelectedCustomButtonId = null;
        return restored;
    }

    public void ResetToDefault()
    {
        if (!IsOpen)
            return;

        string name = WorkingCopy.Name;
        WorkingCopy = new LayoutProfile { Name = name };
        SelectedControl = HudControlId.None;
        SelectedCustomButtonId = null;
    }

    public static float Snap(float value, int gridSizePx, bool enabled)
    {
        if (!enabled || gridSizePx <= 1)
            return value;

        return MathF.Round(value / gridSizePx) * gridSizePx;
    }

    public void NudgeSelectedControl(float dx, float dy)
    {
        if (!IsOpen || SelectedControl == HudControlId.None)
            return;

        ControlLayoutOverride ov = WorkingCopy.GetOrCreateOverride(SelectedControl);
        ov.OffsetX = Snap(ov.OffsetX + dx, WorkingCopy.GridSizePx, WorkingCopy.SnapToGrid);
        ov.OffsetY = Snap(ov.OffsetY + dy, WorkingCopy.GridSizePx, WorkingCopy.SnapToGrid);
    }

    public void SetSelectedScale(float scale)
    {
        if (!IsOpen || SelectedControl == HudControlId.None)
            return;

        ControlLayoutOverride ov = WorkingCopy.GetOrCreateOverride(SelectedControl);
        ov.Scale = Math.Clamp(scale, 0.5f, 2.5f);
    }

    public void SetSelectedOpacity(float opacity)
    {
        if (!IsOpen || SelectedControl == HudControlId.None)
            return;

        ControlLayoutOverride ov = WorkingCopy.GetOrCreateOverride(SelectedControl);
        ov.Opacity = Math.Clamp(opacity, 0.1f, 1.0f);
    }

    public void ToggleControlEnabled(HudControlId id)
    {
        if (!IsOpen)
            return;

        ControlLayoutOverride ov = WorkingCopy.GetOrCreateOverride(id);
        ov.Enabled = !ov.Enabled;
    }

    public void AddCustomButton(CustomKeybindButtonSpec spec)
    {
        if (!IsOpen)
            return;

        WorkingCopy.CustomButtons.Add(spec);
        SelectedCustomButtonId = spec.Id;
        SelectedControl = HudControlId.None;
    }

    public bool RemoveCustomButton(string id)
    {
        if (!IsOpen)
            return false;

        int removed = WorkingCopy.CustomButtons.RemoveAll(b => b.Id == id);
        if (removed > 0 && SelectedCustomButtonId == id)
            SelectedCustomButtonId = null;

        return removed > 0;
    }
}
