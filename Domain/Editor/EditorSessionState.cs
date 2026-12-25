#nullable enable
using System;
using tModMobile.Domain.Hud;

namespace tModMobile.Domain.Editor;

public sealed class EditorSessionState
{
    public bool IsOpen { get; private set; }
    public HudControlId SelectedControl { get; set; } = HudControlId.None;
    public string? SelectedCustomButtonId { get; set; }
    public LayoutProfileCollection WorkingProfiles { get; private set; } = LayoutProfileStore.CreateDefaultCollection();
    public int ActiveIndex
    {
        get => WorkingProfiles.ActiveIndex;
        set
        {
            if (!IsOpen || WorkingProfiles.Profiles.Count == 0)
                return;

            WorkingProfiles.ActiveIndex = value < 0 || value >= WorkingProfiles.Profiles.Count ? 0 : value;
            ClearSelection();
        }
    }

    public LayoutProfile WorkingCopy => WorkingProfiles.ActiveProfile;
    private LayoutProfileCollection? _originalSnapshot;
    private HudControlId _dragControl = HudControlId.None;
    private float _accumulatedOffsetX;
    private float _accumulatedOffsetY;

    public void Open(LayoutProfileCollection activeCollection)
    {
        _originalSnapshot = activeCollection.Clone();
        WorkingProfiles = activeCollection.Clone();
        ClearSelection();
        IsOpen = true;
    }

    public void Open(LayoutProfile activeProfile)
    {
        var collection = new LayoutProfileCollection
        {
            ActiveIndex = 0,
            Profiles = { activeProfile.Clone() }
        };
        Open(collection);
    }

    public LayoutProfileCollection? PeekWorkingCollection() =>
        IsOpen ? WorkingProfiles.Clone() : null;

    public void CompleteApply()
    {
        if (!IsOpen)
            return;

        _originalSnapshot = null;
        IsOpen = false;
        ClearSelection();
    }

    public LayoutProfileCollection? ApplyCollection()
    {
        if (!IsOpen)
            return null;

        LayoutProfileCollection result = WorkingProfiles.Clone();
        CompleteApply();
        return result;
    }

    public LayoutProfile? Apply() =>
        ApplyCollection()?.ActiveProfile;

    public LayoutProfileCollection? CancelCollection()
    {
        if (!IsOpen)
            return null;

        LayoutProfileCollection? restored = _originalSnapshot?.Clone();
        _originalSnapshot = null;
        IsOpen = false;
        ClearSelection();
        return restored;
    }

    public LayoutProfile? Cancel() =>
        CancelCollection()?.ActiveProfile;

    public void SelectProfile(int index)
    {
        if (!IsOpen || WorkingProfiles.Profiles.Count == 0)
            return;

        int count = WorkingProfiles.Profiles.Count;
        WorkingProfiles.ActiveIndex = ((index % count) + count) % count;
        ClearSelection();
    }

    public LayoutProfile? CycleNextProfile()
    {
        if (!IsOpen)
            return null;

        LayoutProfile next = WorkingProfiles.CycleNext();
        ClearSelection();
        return next;
    }

    public LayoutProfile? CyclePreviousProfile()
    {
        if (!IsOpen || WorkingProfiles.Profiles.Count == 0)
            return null;

        int prevIndex = (WorkingProfiles.ActiveIndex - 1 + WorkingProfiles.Profiles.Count) % WorkingProfiles.Profiles.Count;
        WorkingProfiles.ActiveIndex = prevIndex;
        ClearSelection();
        return WorkingProfiles.ActiveProfile;
    }

    public LayoutProfile? CreateProfile(string name)
    {
        if (!IsOpen)
            return null;

        LayoutProfile created = WorkingProfiles.CreateProfile(name);
        ClearSelection();
        return created;
    }

    public bool RenameActiveProfile(string newName)
    {
        if (!IsOpen)
            return false;

        return WorkingProfiles.RenameProfile(WorkingProfiles.ActiveIndex, newName);
    }

    public void ResetToDefault()
    {
        if (!IsOpen)
            return;

        string name = WorkingCopy.Name;
        _ = WorkingCopy; // ensure ActiveIndex is normalized
        WorkingProfiles.Profiles[WorkingProfiles.ActiveIndex] = new LayoutProfile { Name = name };
        ClearSelection();
    }

    public void BeginControlDrag()
    {
        if (!IsOpen || SelectedControl == HudControlId.None)
        {
            _dragControl = HudControlId.None;
            return;
        }

        ControlLayoutOverride ov = WorkingCopy.GetOrCreateOverride(SelectedControl);
        _dragControl = SelectedControl;
        _accumulatedOffsetX = ov.OffsetX;
        _accumulatedOffsetY = ov.OffsetY;
    }

    public void EndControlDrag()
    {
        _dragControl = HudControlId.None;
    }

    public static float Snap(float value, int gridSizePx, bool enabled)
    {
        if (!enabled || gridSizePx <= 1)
            return value;

        return MathF.Round(value / gridSizePx, MidpointRounding.ToEven) * gridSizePx;
    }

    public void NudgeSelectedControl(float dx, float dy)
    {
        if (!IsOpen || SelectedControl == HudControlId.None)
            return;

        ControlLayoutOverride ov = WorkingCopy.GetOrCreateOverride(SelectedControl);
        if (_dragControl != SelectedControl)
        {
            _dragControl = SelectedControl;
            _accumulatedOffsetX = ov.OffsetX;
            _accumulatedOffsetY = ov.OffsetY;
        }

        _accumulatedOffsetX += dx;
        _accumulatedOffsetY += dy;
        ov.OffsetX = Snap(_accumulatedOffsetX, WorkingCopy.GridSizePx, WorkingCopy.SnapToGrid);
        ov.OffsetY = Snap(_accumulatedOffsetY, WorkingCopy.GridSizePx, WorkingCopy.SnapToGrid);
    }

    private void ClearSelection()
    {
        SelectedControl = HudControlId.None;
        SelectedCustomButtonId = null;
        _dragControl = HudControlId.None;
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
