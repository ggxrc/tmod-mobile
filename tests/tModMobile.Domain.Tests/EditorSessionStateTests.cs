using System.Collections.Generic;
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

        // Three steps -> 13px -> snaps to 16px from origin; repeating same position is idempotent (E23)
        session.UpdateDrag(10L, new tModMobile.Domain.Input.PointF(104f, 100f), safe);
        Assert.Equal(0f, session.WorkingCopy.GetOverride(HudControlId.Jump)!.OffsetX);
        session.UpdateDrag(10L, new tModMobile.Domain.Input.PointF(109f, 100f), safe);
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

    [Fact]
    public void RebindCustomButton_PreservesPositionVisualsAndTriggerMode()
    {
        var session = new EditorSessionState();
        session.Open(new LayoutProfile { Name = "Combate" });

        var spec = new CustomKeybindButtonSpec
        {
            Id = "btn1",
            ModName = "CalamityMod",
            KeybindName = "Rage",
            Label = "RG",
            ColorHex = "#F5C542",
            VanillaIconId = 100,
            IconKey = "item:CalamityMod/Muramasa",
            Initials = "RG",
            TriggerMode = KeybindTriggerMode.Hold,
            NormalizedX = 0.77f,
            NormalizedY = 0.42f,
            Scale = 1.3f,
            Opacity = 0.75f
        };
        session.AddCustomButton(spec);

        Assert.True(session.RebindCustomButton("btn1", "TerrariaOverhaul", "Dodge"));
        CustomKeybindButtonSpec updated = Assert.Single(session.WorkingCopy.CustomButtons);
        Assert.Equal("TerrariaOverhaul", updated.ModName);
        Assert.Equal("Dodge", updated.KeybindName);
        Assert.Equal(0.77f, updated.NormalizedX);
        Assert.Equal(0.42f, updated.NormalizedY);
        Assert.Equal(1.3f, updated.Scale);
        Assert.Equal(0.75f, updated.Opacity);
        Assert.Equal("item:CalamityMod/Muramasa", updated.IconKey);
        Assert.Equal(100, updated.VanillaIconId);
        Assert.Equal("#F5C542", updated.ColorHex);
        Assert.Equal("RG", updated.Initials);
        Assert.Equal("RG", updated.Label);
        Assert.Equal(KeybindTriggerMode.Hold, updated.TriggerMode);
    }

    [Fact]
    public void GridPresetAndProfileCrud_AreTransactionalAndRevertOnCancel()
    {
        LayoutProfileCollection original = LayoutProfileStore.CreateDefaultCollection();
        var session = new EditorSessionState();
        session.Open(original);

        Assert.True(session.WorkingCopy.ShowGrid);
        Assert.False(session.ToggleShowGrid());
        Assert.False(session.WorkingCopy.ShowGrid);

        Assert.Equal(16, session.WorkingCopy.GridSizePx);
        Assert.Equal(32, session.CycleGridSizePreset());
        Assert.Equal(8, session.CycleGridSizePreset());
        Assert.Equal(16, session.CycleGridSizePreset());

        session.LinkActiveProfileToMods(new[] { "ZMod", "AMod", "ZMod" });
        Assert.Equal(ProfileScope.Modpack, session.WorkingCopy.Scope);
        Assert.Equal(new[] { "AMod", "ZMod" }, session.WorkingCopy.LinkedMods);

        LayoutProfile? dup = session.DuplicateActiveProfile();
        Assert.NotNull(dup);
        Assert.Equal(5, session.WorkingProfiles.Profiles.Count);
        Assert.Equal("Combate (Cópia)", dup!.Name);

        Assert.True(session.DeleteActiveProfile());
        Assert.Equal(4, session.WorkingProfiles.Profiles.Count);

        session.UnlinkActiveProfileToGlobal();
        Assert.Equal(ProfileScope.Global, session.WorkingCopy.Scope);
        Assert.Empty(session.WorkingCopy.LinkedMods);

        LayoutProfileCollection? restored = session.CancelCollection();
        Assert.NotNull(restored);
        Assert.Equal(4, restored!.Profiles.Count);
        Assert.True(restored.Profiles[0].ShowGrid);
        Assert.Equal(ProfileScope.Global, restored.Profiles[0].Scope);
        Assert.Empty(restored.Profiles[0].LinkedMods);
    }

    [Fact]
    public void CustomButtonVisualsAndNudge_ClampAndSnapSafely()
    {
        var session = new EditorSessionState();
        session.Open(new LayoutProfile { Name = "Custom", SnapToGrid = true, GridSizePx = 16 });
        var safe = new tModMobile.Domain.Input.RectF(0f, 0f, 1000f, 500f);

        session.AddCustomButton(new CustomKeybindButtonSpec { Id = "c1", NormalizedX = 0.5f, NormalizedY = 0.5f });
        session.SetSelectedCustomScale(5.0f);
        session.SetSelectedCustomOpacity(0.01f);
        session.NudgeSelectedCustomButton(10f, -1000f, safe);
        Assert.True(session.UpdateCustomButtonVisuals("c1", "atlas:Jump", "#1E2B44", "", "JMP"));

        CustomKeybindButtonSpec btn = Assert.Single(session.WorkingCopy.CustomButtons);
        Assert.Equal(2.5f, btn.Scale);
        Assert.Equal(0.1f, btn.Opacity);
        Assert.Equal(512f / 1000f, btn.NormalizedX, 3);
        Assert.Equal(0f, btn.NormalizedY);
        Assert.Equal("atlas:Jump", btn.IconKey);
        Assert.Equal("#1E2B44", btn.ColorHex);
        Assert.Equal(string.Empty, btn.Initials);
        Assert.Equal("JMP", btn.Label);
    }

    [Fact]
    public void ProfileLayoutApplier_HidesInactiveModButtonsInGameplay_ButShowsAllInEditor()
    {
        var vp = new tModMobile.Domain.Input.ViewportSnapshot(1280f, 720f, 1f, 1f, 0f, 0f, 1f);
        var safe = new tModMobile.Domain.Input.RectF(40f, 20f, 1200f, 680f);
        HudLayout baseLayout = HudLayoutBuilder.Build(vp, safe, 1f, MovementStickMode.Dynamic, HotbarOrientation.Horizontal, true, 0, false, default);

        var profile = new LayoutProfile { Name = "Pack" };
        profile.CustomButtons.Add(new CustomKeybindButtonSpec { Id = "v", ModName = "Vanilla", KeybindName = "Jump" });
        profile.CustomButtons.Add(new CustomKeybindButtonSpec { Id = "active", ModName = "CalamityMod", KeybindName = "Rage" });
        profile.CustomButtons.Add(new CustomKeybindButtonSpec { Id = "inactive", ModName = "MissingMod", KeybindName = "Boost" });

        AppliedHudLayout editorView = ProfileLayoutApplier.Apply(baseLayout, profile, safe, 1f, activeMods: null);
        Assert.Equal(3, editorView.CustomButtons.Length);

        var activeMods = new HashSet<string> { "CalamityMod" };
        AppliedHudLayout gameplayView = ProfileLayoutApplier.Apply(baseLayout, profile, safe, 1f, activeMods);
        Assert.Equal(2, gameplayView.CustomButtons.Length);
        Assert.Contains(gameplayView.CustomButtons, b => b.Spec.Id == "v");
        Assert.Contains(gameplayView.CustomButtons, b => b.Spec.Id == "active");
        Assert.DoesNotContain(gameplayView.CustomButtons, b => b.Spec.Id == "inactive");
        Assert.Equal(3, profile.CustomButtons.Count); // Preserved in profile/JSON
    }

    [Fact]
    public void VanillaMinimapAndInfoAccs_SupportDragNudgeScaleToggleResetAndCancel()
    {
        LayoutProfileCollection original = LayoutProfileStore.CreateDefaultCollection();
        var session = new EditorSessionState();
        session.Open(original);
        var safe = new tModMobile.Domain.Input.RectF(0f, 0f, 1000f, 500f);

        // Minimap drag, scale clamping, toggle, and reset
        session.SelectedControl = HudControlId.VanillaMinimap;
        session.BeginDrag(1L, new tModMobile.Domain.Input.PointF(500f, 250f));
        session.UpdateDrag(1L, new tModMobile.Domain.Input.PointF(300f, 150f), safe);
        session.EndDrag(1L);
        Assert.True(session.WorkingCopy.Minimap.UseCustomPosition);
        session.SetSelectedScale(0.10f);
        Assert.Equal(VanillaUiLayoutMath.MinVanillaScale, session.WorkingCopy.Minimap.Scale, 3);
        session.SetSelectedScale(3.0f);
        Assert.Equal(VanillaUiLayoutMath.MaxVanillaScale, session.WorkingCopy.Minimap.Scale, 3);
        session.ToggleControlEnabled(HudControlId.VanillaMinimap);
        Assert.False(session.WorkingCopy.Minimap.Enabled);

        session.ResetSelectedVanillaPosition();
        Assert.True(session.WorkingCopy.Minimap.Enabled);
        Assert.False(session.WorkingCopy.Minimap.UseCustomPosition);
        Assert.Equal(0.72f, session.WorkingCopy.Minimap.Scale, 3);

        // InfoAccs nudge
        session.SelectedControl = HudControlId.VanillaInfoAccs;
        var curInfoRect = new tModMobile.Domain.Input.RectF(700f, 200f, 200f, 160f);
        session.NudgeSelectedVanillaControl(-100f, 50f, curInfoRect, safe);
        Assert.True(session.WorkingCopy.InfoAccs.UseCustomPosition);
        Assert.Equal(0.704f, session.WorkingCopy.InfoAccs.NormalizedX, 3);
        Assert.Equal(0.672f, session.WorkingCopy.InfoAccs.NormalizedY, 3);

        // Cancel restores original profile
        LayoutProfileCollection? restored = session.CancelCollection();
        Assert.NotNull(restored);
        Assert.False(restored!.ActiveProfile.InfoAccs.UseCustomPosition);
        Assert.True(restored.ActiveProfile.Minimap.Enabled);
    }

    [Fact]
    public void SetMoveStickActivationScale_ClampsAndIsTransactional()
    {
        LayoutProfileCollection original = LayoutProfileStore.CreateDefaultCollection();
        var session = new EditorSessionState();

        session.Open(original);
        session.SetMoveStickActivationScale(2.40f);
        Assert.Equal(2.40f, session.WorkingCopy.MoveStickActivationScale, 3);
        session.SetMoveStickActivationScale(0.20f);
        Assert.Equal(HudLayoutBuilder.MinMoveStickActivationScale, session.WorkingCopy.MoveStickActivationScale, 3);
        session.SetMoveStickActivationScale(5.00f);
        Assert.Equal(HudLayoutBuilder.MaxMoveStickActivationScale, session.WorkingCopy.MoveStickActivationScale, 3);
        session.SetMoveStickActivationScale(float.NaN);
        Assert.Equal(HudLayoutBuilder.MaxMoveStickActivationScale, session.WorkingCopy.MoveStickActivationScale, 3);

        LayoutProfileCollection? cancelled = session.CancelCollection();
        Assert.Equal(HudLayoutBuilder.DefaultMoveStickActivationScale, cancelled!.ActiveProfile.MoveStickActivationScale, 3);

        session.Open(original);
        session.SetMoveStickActivationScale(2.15f);
        LayoutProfileCollection? applied = session.ApplyCollection();
        Assert.Equal(2.15f, applied!.ActiveProfile.MoveStickActivationScale, 3);
    }
}
