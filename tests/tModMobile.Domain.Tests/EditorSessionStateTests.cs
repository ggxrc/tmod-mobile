using tModMobile.Domain.Editor;
using tModMobile.Domain.Hud;
using Xunit;

namespace tModMobile.Domain.Tests;

public class EditorSessionStateTests
{
    [Fact]
    public void Snap_RoundsToGridWhenEnabled()
    {
        Assert.Equal(32f, EditorSessionState.Snap(27f, 16, enabled: true));
        Assert.Equal(27f, EditorSessionState.Snap(27f, 16, enabled: false));
    }

    [Fact]
    public void ApplyAndCancel_AreTransactional()
    {
        var original = new LayoutProfile { Name = "Combate", SnapToGrid = true, GridSizePx = 16 };
        var session = new EditorSessionState();

        session.Open(original);
        session.SelectedControl = HudControlId.Jump;
        session.NudgeSelectedControl(25f, 0f);
        session.SetSelectedScale(1.8f);

        LayoutProfile? cancelled = session.Cancel();
        Assert.NotNull(cancelled);
        Assert.Null(cancelled!.GetOverride(HudControlId.Jump));

        session.Open(original);
        session.SelectedControl = HudControlId.Jump;
        session.NudgeSelectedControl(25f, 0f);
        LayoutProfile? applied = session.Apply();
        Assert.NotNull(applied);
        Assert.Equal(32f, applied!.GetOverride(HudControlId.Jump)!.OffsetX);
    }

    [Fact]
    public void ResetToDefault_ClearsOverridesAndCustomButtonsPreservingName()
    {
        var original = new LayoutProfile { Name = "Exploração" };
        original.GetOrCreateOverride(HudControlId.Jump).OffsetX = 40f;
        original.CustomButtons.Add(new CustomKeybindButtonSpec { ModName = "Mod", KeybindName = "Act" });

        var session = new EditorSessionState();
        session.Open(original);
        session.ResetToDefault();

        Assert.Equal("Exploração", session.WorkingCopy.Name);
        Assert.Empty(session.WorkingCopy.Overrides);
        Assert.Empty(session.WorkingCopy.CustomButtons);
    }

    [Fact]
    public void CreateRenameSwitchResetAndCancel_LeavesOriginalCollectionUnchanged()
    {
        LayoutProfileCollection original = LayoutProfileStore.CreateDefaultCollection();
        original.ActiveIndex = 1;
        original.Profiles[1].GetOrCreateOverride(HudControlId.Jump).OffsetX = 16f;

        var session = new EditorSessionState();
        session.Open(original);

        Assert.Equal("Construção", session.WorkingCopy.Name);

        LayoutProfile? created = session.CreateProfile("Chefe");
        Assert.NotNull(created);
        Assert.Equal(5, session.WorkingProfiles.Profiles.Count);
        Assert.Equal(4, session.ActiveIndex);
        Assert.Equal("Chefe", session.WorkingCopy.Name);

        Assert.False(session.RenameActiveProfile("   "));
        Assert.Equal("Chefe", session.WorkingCopy.Name);

        Assert.True(session.RenameActiveProfile("  Chefe — Ação é ç  "));
        Assert.Equal("Chefe — Ação é ç", session.WorkingCopy.Name);

        session.SelectedControl = HudControlId.Jump;
        session.NudgeSelectedControl(32f, 0f);
        session.CyclePreviousProfile();
        Assert.Equal(3, session.ActiveIndex);
        Assert.Equal("Custom", session.WorkingCopy.Name);

        session.SelectProfile(1);
        session.ResetToDefault();
        Assert.Empty(session.WorkingCopy.Overrides);
        Assert.Equal("Construção", session.WorkingCopy.Name);

        LayoutProfileCollection? restored = session.CancelCollection();
        Assert.False(session.IsOpen);
        Assert.NotNull(restored);
        Assert.Equal(4, restored!.Profiles.Count);
        Assert.Equal(1, restored.ActiveIndex);
        Assert.Equal(16f, restored.Profiles[1].GetOverride(HudControlId.Jump)!.OffsetX);
        Assert.Equal(4, original.Profiles.Count);
        Assert.Equal(1, original.ActiveIndex);
        Assert.Equal(16f, original.Profiles[1].GetOverride(HudControlId.Jump)!.OffsetX);
    }

    [Fact]
    public void NudgeSelectedControl_AccumulatesBeforeSnappingAndUsesRoundToEven()
    {
        Assert.Equal(0f, EditorSessionState.Snap(8f, 16, enabled: true));
        Assert.Equal(32f, EditorSessionState.Snap(24f, 16, enabled: true));

        var profile = new LayoutProfile { Name = "Combate", SnapToGrid = true, GridSizePx = 16 };
        var session = new EditorSessionState();
        session.Open(profile);
        session.SelectedControl = HudControlId.Jump;

        session.NudgeSelectedControl(5f, 0f);
        Assert.Equal(0f, session.WorkingCopy.GetOverride(HudControlId.Jump)!.OffsetX);

        session.NudgeSelectedControl(5f, 0f);
        session.NudgeSelectedControl(5f, 0f);
        Assert.Equal(16f, session.WorkingCopy.GetOverride(HudControlId.Jump)!.OffsetX);

        session.WorkingCopy.SnapToGrid = false;
        session.SelectedControl = HudControlId.Grapple;
        session.NudgeSelectedControl(12.375f, -4.125f);
        Assert.Equal(12.375f, session.WorkingCopy.GetOverride(HudControlId.Grapple)!.OffsetX);
        Assert.Equal(-4.125f, session.WorkingCopy.GetOverride(HudControlId.Grapple)!.OffsetY);
    }

    [Fact]
    public void OpenCollection_WithInvalidActiveIndex_NormalizesWorkingCopyToZero()
    {
        LayoutProfileCollection col = LayoutProfileStore.CreateDefaultCollection();
        col.ActiveIndex = 99;

        var session = new EditorSessionState();
        session.Open(col);

        Assert.Equal(0, session.ActiveIndex);
        Assert.Equal("Combate", session.WorkingCopy.Name);
    }

    [Fact]
    public void ApplyCollection_IsIdempotentOnSecondCall_AndPeekKeepsSessionRecoverableOnFailure()
    {
        LayoutProfileCollection col = LayoutProfileStore.CreateDefaultCollection();
        var session = new EditorSessionState();
        session.Open(col);
        session.CreateProfile("Arena");
        session.SelectedControl = HudControlId.Jump;
        session.NudgeSelectedControl(32f, 0f);

        LayoutProfileCollection? peeked = session.PeekWorkingCollection();
        Assert.NotNull(peeked);
        Assert.True(session.IsOpen);
        Assert.Equal(5, session.WorkingProfiles.Profiles.Count);
        Assert.Equal("Arena", session.WorkingCopy.Name);

        LayoutProfileCollection? firstApply = session.ApplyCollection();
        LayoutProfileCollection? secondApply = session.ApplyCollection();
        Assert.NotNull(firstApply);
        Assert.Null(secondApply);
        Assert.False(session.IsOpen);
    }

    [Fact]
    public void SetTab_ChangesOnlyActiveTab_AndBackLeavesSessionIntact()
    {
        LayoutProfileCollection col = LayoutProfileStore.CreateDefaultCollection();
        var session = new EditorSessionState();
        session.Open(col);
        Assert.Equal(EditorTab.Simple, session.ActiveTab);

        session.SelectedControl = HudControlId.Jump;
        session.NudgeSelectedControl(32f, 0f);
        session.SetTab(EditorTab.Advanced);
        Assert.Equal(EditorTab.Advanced, session.ActiveTab);
        Assert.Equal(32f, session.WorkingCopy.GetOverride(HudControlId.Jump)!.OffsetX);

        session.SetTab(EditorTab.Custom);
        Assert.Equal(EditorTab.Custom, session.ActiveTab);

        LayoutProfileCollection? cancelled = session.CancelCollection();
        Assert.NotNull(cancelled);
        Assert.Null(cancelled!.ActiveProfile.GetOverride(HudControlId.Jump));
    }

    [Fact]
    public void BeginUpdateEndDrag_IsIdempotentOnSamePosition_AccumulatesBeforeGridSnap_AndEnforcesSingleFinger()
    {
        var profile = new LayoutProfile { Name = "Combate", SnapToGrid = true, GridSizePx = 16 };
        var session = new EditorSessionState();
        session.Open(profile);
        var safe = new tModMobile.Domain.Input.RectF(96f, 32f, 2208f, 1015f);

        session.SelectedControl = HudControlId.Jump;
        session.BeginDrag(10L, new tModMobile.Domain.Input.PointF(100f, 100f));

        // E24: second finger cannot hijack active drag
        session.BeginDrag(20L, new tModMobile.Domain.Input.PointF(500f, 500f));
        session.UpdateDrag(20L, new tModMobile.Domain.Input.PointF(700f, 700f), safe);
        Assert.Equal(0f, session.WorkingCopy.GetOverride(HudControlId.Jump)!.OffsetX);

        // Three 4px steps -> 12px -> snaps to 16px from origin; repeating same position is idempotent (E23)
        session.UpdateDrag(10L, new tModMobile.Domain.Input.PointF(104f, 100f), safe);
        Assert.Equal(0f, session.WorkingCopy.GetOverride(HudControlId.Jump)!.OffsetX);
        session.UpdateDrag(10L, new tModMobile.Domain.Input.PointF(108f, 100f), safe);
        Assert.Equal(16f, session.WorkingCopy.GetOverride(HudControlId.Jump)!.OffsetX);
        session.UpdateDrag(10L, new tModMobile.Domain.Input.PointF(112f, 100f), safe);
        Assert.Equal(16f, session.WorkingCopy.GetOverride(HudControlId.Jump)!.OffsetX);
        session.UpdateDrag(10L, new tModMobile.Domain.Input.PointF(112f, 100f), safe);
        Assert.Equal(16f, session.WorkingCopy.GetOverride(HudControlId.Jump)!.OffsetX);

        session.EndDrag(20L);
        Assert.Equal(10L, session.ActiveDragFingerId);
        session.EndDrag(10L);
        Assert.Null(session.ActiveDragFingerId);

        // T-06-21: Cancel restores pre-drag position
        LayoutProfile? restored = session.Cancel();
        Assert.NotNull(restored);
        Assert.Null(restored!.GetOverride(HudControlId.Jump));
    }
}
