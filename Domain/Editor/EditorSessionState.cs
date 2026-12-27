#nullable enable
using System;
using System.Collections.Generic;
using tModMobile.Domain.Hud;
using tModMobile.Domain.Input;

namespace tModMobile.Domain.Editor;

public enum EditorTab
{
    Simple = 0,
    Advanced = 1,
    Custom = 2
}

public sealed class EditorSessionState
{
    public bool IsOpen { get; private set; }
    public EditorTab ActiveTab { get; private set; } = EditorTab.Simple;
    public HudControlId SelectedControl { get; set; } = HudControlId.None;
    public string? SelectedCustomButtonId { get; set; }
    public long? ActiveDragFingerId => _dragFingerId;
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
    private long? _dragFingerId;
    private PointF _dragStartPos;
    private float _dragOriginOffsetX;
    private float _dragOriginOffsetY;
    private float _dragOriginNormX;
    private float _dragOriginNormY;

    public void Open(LayoutProfileCollection activeCollection)
    {
        _originalSnapshot = activeCollection.Clone();
        WorkingProfiles = activeCollection.Clone();
        ActiveTab = EditorTab.Simple;
        ClearSelection();
        IsOpen = true;
    }

    public void SetTab(EditorTab tab)
    {
        if (!IsOpen)
            return;

        ActiveTab = tab;
        _dragFingerId = null;
        _dragControl = HudControlId.None;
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

    public LayoutProfile? DuplicateActiveProfile()
    {
        if (!IsOpen)
            return null;

        LayoutProfile duplicated = WorkingProfiles.DuplicateProfile(WorkingProfiles.ActiveIndex);
        ClearSelection();
        return duplicated;
    }

    public bool DeleteActiveProfile()
    {
        if (!IsOpen)
            return false;

        bool deleted = WorkingProfiles.DeleteProfile(WorkingProfiles.ActiveIndex);
        if (deleted)
            ClearSelection();

        return deleted;
    }

    public void LinkActiveProfileToMods(IEnumerable<string>? activeMods)
    {
        if (!IsOpen)
            return;

        List<string> normalized = LayoutProfileStore.NormalizeLinkedMods(activeMods);
        if (normalized.Count == 0)
        {
            UnlinkActiveProfileToGlobal();
            return;
        }

        WorkingCopy.Scope = ProfileScope.Modpack;
        WorkingCopy.LinkedMods = normalized;
    }

    public void UnlinkActiveProfileToGlobal()
    {
        if (!IsOpen)
            return;

        WorkingCopy.Scope = ProfileScope.Global;
        WorkingCopy.LinkedMods.Clear();
    }

    public bool ToggleShowGrid()
    {
        if (!IsOpen)
            return false;

        WorkingCopy.ShowGrid = !WorkingCopy.ShowGrid;
        return WorkingCopy.ShowGrid;
    }

    public int CycleGridSizePreset()
    {
        if (!IsOpen)
            return 16;

        WorkingCopy.GridSizePx = WorkingCopy.GridSizePx switch
        {
            8 => 16,
            16 => 32,
            32 => 8,
            _ => 8
        };
        return WorkingCopy.GridSizePx;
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

    public void BeginDrag(long fingerId, PointF startPos)
    {
        if (!IsOpen || _dragFingerId.HasValue)
            return;

        if (!float.IsFinite(startPos.X) || !float.IsFinite(startPos.Y))
            return;

        if (SelectedCustomButtonId != null)
        {
            CustomKeybindButtonSpec? spec = WorkingCopy.CustomButtons.Find(b => b.Id == SelectedCustomButtonId);
            if (spec == null)
                return;

            _dragFingerId = fingerId;
            _dragStartPos = startPos;
            _dragOriginNormX = float.IsFinite(spec.NormalizedX) ? spec.NormalizedX : 0.5f;
            _dragOriginNormY = float.IsFinite(spec.NormalizedY) ? spec.NormalizedY : 0.5f;
            return;
        }

        if (SelectedControl == HudControlId.CycleProfile)
        {
            _dragFingerId = fingerId;
            _dragStartPos = startPos;
            _dragOriginNormX = float.IsFinite(WorkingCopy.CycleProfileX) ? WorkingCopy.CycleProfileX : 0.5f;
            _dragOriginNormY = float.IsFinite(WorkingCopy.CycleProfileY) ? WorkingCopy.CycleProfileY : 0.08f;
            return;
        }

        if (GetVanillaOverride(SelectedControl) is { } vov)
        {
            _dragFingerId = fingerId;
            _dragControl = SelectedControl;
            _dragStartPos = startPos;
            _dragOriginNormX = float.IsFinite(vov.NormalizedX) ? vov.NormalizedX : 0.85f;
            _dragOriginNormY = float.IsFinite(vov.NormalizedY) ? vov.NormalizedY : 0.25f;
            return;
        }

        if (SelectedControl != HudControlId.None)
        {
            ControlLayoutOverride ov = WorkingCopy.GetOrCreateOverride(SelectedControl);
            _dragFingerId = fingerId;
            _dragControl = SelectedControl;
            _dragStartPos = startPos;
            _dragOriginOffsetX = float.IsFinite(ov.OffsetX) ? ov.OffsetX : 0f;
            _dragOriginOffsetY = float.IsFinite(ov.OffsetY) ? ov.OffsetY : 0f;
            _accumulatedOffsetX = _dragOriginOffsetX;
            _accumulatedOffsetY = _dragOriginOffsetY;
        }
    }

    public void UpdateDrag(long fingerId, PointF currentPos, RectF safeArea)
    {
        if (!IsOpen || _dragFingerId != fingerId)
            return;

        if (!float.IsFinite(currentPos.X) || !float.IsFinite(currentPos.Y))
            return;

        float totalDx = currentPos.X - _dragStartPos.X;
        float totalDy = currentPos.Y - _dragStartPos.Y;

        if (SelectedCustomButtonId != null)
        {
            CustomKeybindButtonSpec? spec = WorkingCopy.CustomButtons.Find(b => b.Id == SelectedCustomButtonId);
            if (spec != null && safeArea.Width > 0f && safeArea.Height > 0f)
            {
                float snappedDx = Snap(totalDx, WorkingCopy.GridSizePx, WorkingCopy.SnapToGrid);
                float snappedDy = Snap(totalDy, WorkingCopy.GridSizePx, WorkingCopy.SnapToGrid);
                spec.NormalizedX = Math.Clamp(_dragOriginNormX + snappedDx / safeArea.Width, 0f, 1f);
                spec.NormalizedY = Math.Clamp(_dragOriginNormY + snappedDy / safeArea.Height, 0f, 1f);
            }
            return;
        }

        if (SelectedControl == HudControlId.CycleProfile)
        {
            if (safeArea.Width > 0f && safeArea.Height > 0f)
            {
                float snappedDx = Snap(totalDx, WorkingCopy.GridSizePx, WorkingCopy.SnapToGrid);
                float snappedDy = Snap(totalDy, WorkingCopy.GridSizePx, WorkingCopy.SnapToGrid);
                WorkingCopy.CycleProfileX = Math.Clamp(_dragOriginNormX + snappedDx / safeArea.Width, 0f, 1f);
                WorkingCopy.CycleProfileY = Math.Clamp(_dragOriginNormY + snappedDy / safeArea.Height, 0f, 1f);
            }
            return;
        }

        if (GetVanillaOverride(SelectedControl) is { } vov)
        {
            if (safeArea.Width > 0f && safeArea.Height > 0f)
            {
                float snappedDx = Snap(totalDx, WorkingCopy.GridSizePx, WorkingCopy.SnapToGrid);
                float snappedDy = Snap(totalDy, WorkingCopy.GridSizePx, WorkingCopy.SnapToGrid);
                vov.UseCustomPosition = true;
                vov.NormalizedX = Math.Clamp(_dragOriginNormX + snappedDx / safeArea.Width, 0f, 1f);
                vov.NormalizedY = Math.Clamp(_dragOriginNormY + snappedDy / safeArea.Height, 0f, 1f);
            }
            return;
        }

        if (SelectedControl != HudControlId.None)
        {
            ControlLayoutOverride ov = WorkingCopy.GetOrCreateOverride(SelectedControl);
            _accumulatedOffsetX = _dragOriginOffsetX + totalDx;
            _accumulatedOffsetY = _dragOriginOffsetY + totalDy;
            ov.OffsetX = Snap(_accumulatedOffsetX, WorkingCopy.GridSizePx, WorkingCopy.SnapToGrid);
            ov.OffsetY = Snap(_accumulatedOffsetY, WorkingCopy.GridSizePx, WorkingCopy.SnapToGrid);
        }
    }

    public void EndDrag(long fingerId)
    {
        if (_dragFingerId != fingerId)
            return;

        _dragFingerId = null;
        _dragControl = HudControlId.None;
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
        _dragFingerId = null;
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
        _dragFingerId = null;
    }

    public void NudgeSelectedVanillaControl(float dx, float dy, RectF currentRect, RectF safeArea)
    {
        if (!IsOpen || safeArea.Width <= 0f || safeArea.Height <= 0f || !float.IsFinite(dx) || !float.IsFinite(dy))
            return;

        if (GetVanillaOverride(SelectedControl) is not { } vov)
            return;

        PointF center = currentRect.Center;
        float xPx = (center.X - safeArea.X) + dx;
        float yPx = (center.Y - safeArea.Y) + dy;
        float snappedX = Snap(xPx, WorkingCopy.GridSizePx, WorkingCopy.SnapToGrid);
        float snappedY = Snap(yPx, WorkingCopy.GridSizePx, WorkingCopy.SnapToGrid);
        vov.UseCustomPosition = true;
        vov.NormalizedX = Math.Clamp(snappedX / safeArea.Width, 0f, 1f);
        vov.NormalizedY = Math.Clamp(snappedY / safeArea.Height, 0f, 1f);
    }

    public void ResetSelectedVanillaPosition()
    {
        if (!IsOpen)
            return;

        if (SelectedControl == HudControlId.VanillaMinimap)
            WorkingCopy.Minimap = LayoutProfile.CreateDefaultMinimapOverride();
        else if (SelectedControl == HudControlId.VanillaInfoAccs)
            WorkingCopy.InfoAccs = LayoutProfile.CreateDefaultInfoAccsOverride();
    }

    private VanillaUiElementOverride? GetVanillaOverride(HudControlId id) => id switch
    {
        HudControlId.VanillaMinimap => WorkingCopy.Minimap,
        HudControlId.VanillaInfoAccs => WorkingCopy.InfoAccs,
        _ => null
    };

    public void SetSelectedScale(float scale)
    {
        if (!IsOpen || SelectedControl == HudControlId.None || !float.IsFinite(scale))
            return;

        if (GetVanillaOverride(SelectedControl) is { } vov)
        {
            vov.Scale = Math.Clamp(scale, VanillaUiLayoutMath.MinVanillaScale, VanillaUiLayoutMath.MaxVanillaScale);
            return;
        }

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

    public void SetMoveStickActivationScale(float scale)
    {
        if (!IsOpen || !float.IsFinite(scale))
            return;

        WorkingCopy.MoveStickActivationScale = Math.Clamp(
            scale,
            HudLayoutBuilder.MinMoveStickActivationScale,
            HudLayoutBuilder.MaxMoveStickActivationScale);
    }

    public void ToggleControlEnabled(HudControlId id)
    {
        if (!IsOpen)
            return;

        if (GetVanillaOverride(id) is { } vov)
        {
            vov.Enabled = !vov.Enabled;
            return;
        }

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

    public bool RebindCustomButton(string id, string modName, string keybindName)
    {
        if (!IsOpen || string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(keybindName))
            return false;

        CustomKeybindButtonSpec? spec = WorkingCopy.CustomButtons.Find(b => b.Id == id);
        if (spec == null)
            return false;

        spec.ModName = string.IsNullOrWhiteSpace(modName) ? "Vanilla" : modName.Trim();
        spec.KeybindName = keybindName.Trim();
        return true;
    }

    public bool UpdateCustomButtonVisuals(
        string id,
        string? iconKey,
        string? colorHex,
        string? initials,
        string? label = null)
    {
        if (!IsOpen || string.IsNullOrWhiteSpace(id))
            return false;

        CustomKeybindButtonSpec? spec = WorkingCopy.CustomButtons.Find(b => b.Id == id);
        if (spec == null)
            return false;

        spec.IconKey = iconKey;
        if (colorHex != null)
            spec.ColorHex = colorHex;
        spec.Initials = initials;
        if (label != null)
            spec.Label = label;

        LayoutProfileStore.NormalizeCustomButton(spec);
        return true;
    }

    public void SetSelectedCustomScale(float scale)
    {
        if (!IsOpen || SelectedCustomButtonId == null)
            return;

        CustomKeybindButtonSpec? spec = WorkingCopy.CustomButtons.Find(b => b.Id == SelectedCustomButtonId);
        if (spec != null && float.IsFinite(scale))
            spec.Scale = Math.Clamp(scale, 0.5f, 2.5f);
    }

    public void SetSelectedCustomOpacity(float opacity)
    {
        if (!IsOpen || SelectedCustomButtonId == null)
            return;

        CustomKeybindButtonSpec? spec = WorkingCopy.CustomButtons.Find(b => b.Id == SelectedCustomButtonId);
        if (spec != null && float.IsFinite(opacity))
            spec.Opacity = Math.Clamp(opacity, 0.1f, 1.0f);
    }

    public void NudgeSelectedCustomButton(float dx, float dy, RectF safeArea)
    {
        if (!IsOpen || SelectedCustomButtonId == null || safeArea.Width <= 0f || safeArea.Height <= 0f)
            return;

        if (!float.IsFinite(dx) || !float.IsFinite(dy))
            return;

        CustomKeybindButtonSpec? spec = WorkingCopy.CustomButtons.Find(b => b.Id == SelectedCustomButtonId);
        if (spec == null)
            return;

        float xPx = (float.IsFinite(spec.NormalizedX) ? spec.NormalizedX : 0.5f) * safeArea.Width + dx;
        float yPx = (float.IsFinite(spec.NormalizedY) ? spec.NormalizedY : 0.5f) * safeArea.Height + dy;
        float snappedX = Snap(xPx, WorkingCopy.GridSizePx, WorkingCopy.SnapToGrid);
        float snappedY = Snap(yPx, WorkingCopy.GridSizePx, WorkingCopy.SnapToGrid);
        spec.NormalizedX = Math.Clamp(snappedX / safeArea.Width, 0f, 1f);
        spec.NormalizedY = Math.Clamp(snappedY / safeArea.Height, 0f, 1f);
    }
}
