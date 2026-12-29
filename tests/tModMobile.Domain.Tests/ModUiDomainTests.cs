using System.Collections.Generic;
using tModMobile.Domain.Input;
using tModMobile.Domain.ModUi;
using Xunit;

namespace tModMobile.Domain.Tests;

public class ModUiDomainTests
{
    [Fact]
    public void ModUiGestureTranslator_TapDoubleTapLongPressAndScroll()
    {
        var tr = new ModUiGestureTranslator();

        tr.OnDown(new PointF(100, 100), 1000);
        Assert.Equal(ModUiActionKind.LeftClick, tr.OnUp(1080).Action);

        tr.OnDown(new PointF(100, 100), 1200);
        Assert.Equal(ModUiActionKind.DoubleClick, tr.OnUp(1250).Action);

        tr.OnDown(new PointF(100, 100), 2000);
        Assert.Equal(ModUiActionKind.RightClick, tr.UpdateHold(2500).Action);
        Assert.Equal(ModUiActionKind.None, tr.OnUp(2520).Action);

        tr.OnDown(new PointF(100, 100), 3000);
        ModUiGestureResult scroll = tr.OnMove(new PointF(100, 140), 3050);
        Assert.Equal(ModUiActionKind.Scroll, scroll.Action);
        Assert.Equal(40f, scroll.ScrollDeltaY);
    }

    [Fact]
    public void ModUiGestureTranslator_RespectsScaledDragThreshold_SoSmallWobbleStillClicks()
    {
        var tr = new ModUiGestureTranslator();

        tr.OnDown(new PointF(100, 100), 1000);
        ModUiGestureResult wobble = tr.OnMove(new PointF(100, 115), 1040, dragThresholdPx: 24f);
        Assert.Equal(ModUiActionKind.None, wobble.Action);
        Assert.Equal(ModUiActionKind.LeftClick, tr.OnUp(1080).Action);

        tr.OnDown(new PointF(100, 100), 1500);
        ModUiGestureResult drag = tr.OnMove(new PointF(100, 130), 1540, dragThresholdPx: 24f);
        Assert.Equal(ModUiActionKind.Scroll, drag.Action);
        Assert.Equal(ModUiActionKind.None, tr.OnUp(1580).Action);
    }

    [Fact]
    public void ImeFocusDebouncer_PreventsRapidFocusLoops()
    {
        var ime = new ImeFocusDebouncer();
        Assert.True(ime.Update(true, 1000));
        Assert.Null(ime.Update(false, 1050)); // debounced
        Assert.False(ime.Update(false, 1250));
    }

    [Fact]
    public void VirtualCursorState_ClampsToViewport()
    {
        var cursor = new VirtualCursorState();
        cursor.SetPosition(100, 100, 1280, 720);
        cursor.MoveBy(-500, 900, 1280, 720);
        Assert.Equal(0f, cursor.X);
        Assert.Equal(719f, cursor.Y);
    }

    [Fact]
    public void SafeAreaViewportAdapter_ClampsBottomBarInsideSafeArea()
    {
        var safe = new RectF(40, 20, 1200, 680);
        var bar = new RectF(10, 700, 300, 50);
        RectF clamped = SafeAreaViewportAdapter.ClampActionBar(bar, safe);
        Assert.Equal(40f, clamped.X);
        Assert.Equal(650f, clamped.Y);
    }

    [Fact]
    public void WorldClickGate_SuppressesStrayMouseLeftWhenOnlyMovingOrTransitioning()
    {
        // Moving or aiming without explicit use intent (including AimOnly or screen transitions)
        Assert.True(WorldClickGate.ShouldSuppressMouseLeft(isTouchMode: true, useItemAuthorized: false, hasUnclaimedPrimary: false, quickTapPending: false));
        // Explicit AimAndUse / AutoSwingPulse intent authorizes mouseLeft
        Assert.False(WorldClickGate.ShouldSuppressMouseLeft(isTouchMode: true, useItemAuthorized: true, hasUnclaimedPrimary: false, quickTapPending: false));
        // Unclaimed UI/World finger or deliberate quick tap authorizes mouseLeft
        Assert.False(WorldClickGate.ShouldSuppressMouseLeft(isTouchMode: true, useItemAuthorized: false, hasUnclaimedPrimary: true, quickTapPending: false));
        Assert.False(WorldClickGate.ShouldSuppressMouseLeft(isTouchMode: true, useItemAuthorized: false, hasUnclaimedPrimary: false, quickTapPending: true));
        // Legitimate UI click injection authorizes mouseLeft
        Assert.False(WorldClickGate.ShouldSuppressMouseLeft(isTouchMode: true, useItemAuthorized: false, hasUnclaimedPrimary: false, quickTapPending: false, uiClickAuthorized: true));
        // Physical MouseKeyboard mode never suppresses physical mouse
        Assert.False(WorldClickGate.ShouldSuppressMouseLeft(isTouchMode: false, useItemAuthorized: false, hasUnclaimedPrimary: false, quickTapPending: false));
    }

    // E35 MODU-01 adjacency
    [Fact]
    public void ModUiLayerPlanner_PreservesAdjacentLayersOnBothSidesOfAnchor()
    {
        var layers = new[] { "Vanilla: BeforeA", "Vanilla: Inventory", "Vanilla: AfterB", "Vanilla: Mouse Text" };
        var result = ModUiLayerPlanner.InsertPreservingOrder(layers, x => x, "Vanilla: Mouse Text", "tModMobile: Universal Mod UI Adapter");

        Assert.Equal(5, result.Count);
        Assert.Equal("Vanilla: BeforeA", result[0]);
        Assert.Equal("Vanilla: Inventory", result[1]);
        Assert.Equal("Vanilla: AfterB", result[2]);
        Assert.Equal("tModMobile: Universal Mod UI Adapter", result[3]);
        Assert.Equal("Vanilla: Mouse Text", result[4]);
    }

    // E36 MODU-01 empty
    [Fact]
    public void ModUiLayerPlanner_AppendsAtEndWhenAnchorMissingAndPreservesUnknownLayers()
    {
        var layers = new[] { "ThirdParty: MagicStorage", "ThirdParty: BossChecklist" };
        var result = ModUiLayerPlanner.InsertPreservingOrder(layers, x => x, "Vanilla: Missing", "tModMobile: Universal Mod UI Adapter");

        Assert.Equal(3, result.Count);
        Assert.Equal("ThirdParty: MagicStorage", result[0]);
        Assert.Equal("ThirdParty: BossChecklist", result[1]);
        Assert.Equal("tModMobile: Universal Mod UI Adapter", result[2]);
    }

    // E37 MODU-01 ordering
    [Fact]
    public void ModUiLayerPlanner_PreservesDuplicateLayerNamesAndRelativeOrder()
    {
        var layers = new[] { ("ModLayer", 1), ("ModLayer", 2), ("Vanilla: Mouse Text", 3), ("ModLayer", 4) };
        var result = ModUiLayerPlanner.InsertPreservingOrder(layers, x => x.Item1, "Vanilla: Mouse Text", ("Overlay", 99));

        Assert.Equal(5, result.Count);
        Assert.Equal(("ModLayer", 1), result[0]);
        Assert.Equal(("ModLayer", 2), result[1]);
        Assert.Equal(("Overlay", 99), result[2]);
        Assert.Equal(("Vanilla: Mouse Text", 3), result[3]);
        Assert.Equal(("ModLayer", 4), result[4]);
    }

    // E38 MODU-02 adjacency
    [Fact]
    public void RectF_Contains_TreatsSharedBoundaryAsStartInclusiveEndExclusive()
    {
        var left = new RectF(0, 0, 100, 50);
        var right = new RectF(100, 0, 100, 50);

        Assert.False(left.Contains(100, 25));
        Assert.True(right.Contains(100, 25));
    }

    // E39 MODU-02 empty & E40 MODU-02 ordering & 449/450/451 ms bounds
    [Fact]
    public void ModUiGestureTranslator_UpWithoutDownIsNone_CancelInvalidates_AndLongPressRespects450ms()
    {
        var tr = new ModUiGestureTranslator();

        // E39: Up without Down produces None
        Assert.Equal(ModUiActionKind.None, tr.OnUp(1000).Action);

        // E40: Cancel invalidates pending tap and prevents Up from firing
        tr.OnDown(new PointF(50, 50), 1100);
        Assert.Equal(ModUiActionKind.None, tr.UpdateHold(1300).Action);
        tr.Cancel();
        Assert.Equal(0f, tr.LongPressProgress);
        Assert.Equal(ModUiActionKind.None, tr.OnUp(1350).Action);

        // Exact 449 / 450 / 451 ms boundary at default 450 ms
        tr.OnDown(new PointF(50, 50), 2000);
        Assert.Equal(ModUiActionKind.None, tr.UpdateHold(2449).Action);
        Assert.Equal(ModUiActionKind.RightClick, tr.UpdateHold(2450).Action);
        Assert.Equal(ModUiActionKind.None, tr.UpdateHold(2451).Action);
        Assert.Equal(ModUiActionKind.None, tr.OnUp(2460).Action);

        // Clamped bounds [200, 1000]
        tr.OnDown(new PointF(50, 50), 3000);
        Assert.Equal(ModUiActionKind.None, tr.UpdateHold(3199, longPressMs: 50).Action);
        Assert.Equal(ModUiActionKind.RightClick, tr.UpdateHold(3200, longPressMs: 50).Action);
        tr.OnUp(3210);

        tr.OnDown(new PointF(50, 50), 4000);
        Assert.Equal(ModUiActionKind.None, tr.UpdateHold(4999, longPressMs: 2000).Action);
        Assert.Equal(ModUiActionKind.RightClick, tr.UpdateHold(5000, longPressMs: 2000).Action);
        tr.OnUp(5010);
    }

    // E41 MODU-03 idempotency & E42 MODU-03 concurrency
    [Fact]
    public void SafeAreaViewportAdapter_IdempotentMarginAndCancelsGestureOnResize()
    {
        var safe = new RectF(48, 24, 1184, 672);
        var bar = new RectF(20, 700, 240, 48);
        RectF once = SafeAreaViewportAdapter.ClampActionBar(bar, safe);
        RectF twice = SafeAreaViewportAdapter.ClampActionBar(once, safe);
        Assert.Equal(once, twice);

        PointF projected = SafeAreaViewportAdapter.ProjectPoint(new PointF(640, 360), new RectF(0, 0, 1280, 720), safe);
        PointF roundTrip = SafeAreaViewportAdapter.ProjectPoint(projected, safe, new RectF(0, 0, 1280, 720));
        Assert.InRange(roundTrip.X, 639.9f, 640.1f);
        Assert.InRange(roundTrip.Y, 359.9f, 360.1f);

        var vp1 = new ViewportSnapshot(1280, 720, 1f, 1f, 0, 0, 1f);
        var vp2 = new ViewportSnapshot(1600, 720, 1f, 1f, 0, 0, 1f);
        Assert.False(SafeAreaViewportAdapter.ShouldCancelGestureOnViewportChange(vp1, vp1, safe, safe));
        Assert.True(SafeAreaViewportAdapter.ShouldCancelGestureOnViewportChange(vp1, vp2, safe, safe));
    }

    // E43, E44, E45, E46 MODU-04 & T-06-09
    [Fact]
    public void ImeTextOwnerState_AndTransfer_EnforcePrivacyCompositionAndGraphemes()
    {
        var owner = new ImeTextOwnerState();

        // E43: Unknown/sensitive field preserves native editing without mirroring
        owner.SetTextOwner(ImeTextOwnerKind.UnknownOrSensitive, "mod:secret", isFocused: true, isSensitive: true, isObscured: true);
        Assert.False(owner.ShouldMirror);
        owner.CommitText("secret123");
        Assert.Equal(string.Empty, owner.MirrorText);
        Assert.False(owner.TryConfirm(out _));

        // E43: Empty known field keeps cursor and mirrors
        owner.SetTextOwner(ImeTextOwnerKind.PlayerChat, "chat", isFocused: true, isSensitive: false, isObscured: true);
        Assert.True(owner.ShouldMirror);
        Assert.Equal(string.Empty, owner.MirrorText);
        Assert.Equal(0, owner.CursorIndex);

        // U12 / E46: Partial composition does not confirm, and changing field invalidates prior confirmation
        owner.BeginComposition("ol");
        Assert.False(owner.TryConfirm(out _));
        Assert.Equal("ol", owner.MirrorText);

        owner.CommitText("ã é ç");
        // Switch field before confirming -> clears buffer and invalidates confirmation (T-06-09)
        owner.SetTextOwner(ImeTextOwnerKind.Sign, "sign:1", isFocused: true, isSensitive: false, isObscured: true);
        Assert.Equal(string.Empty, owner.MirrorText);
        Assert.False(owner.TryConfirm(out _));

        // Commit and confirm on current owner
        owner.CommitText("ã é ç");
        Assert.True(owner.TryConfirm(out string sent));
        Assert.Equal("ã é ç", sent);
        Assert.False(owner.TryConfirm(out _)); // confirmed once

        // E44: Combining grapheme sequence is never split mid-grapheme
        string combined = "e\u0301a\u0303";
        Assert.Equal("e\u0301", ImeTextTransfer.TruncateAtGraphemeBoundary(combined, 3));
        Assert.Equal(string.Empty, ImeTextTransfer.TruncateAtGraphemeBoundary(combined, 1));

        // E45: Repeated focus starts once, blur ends once
        var debouncer = new ImeFocusDebouncer();
        Assert.True(debouncer.Update(true, 1000));
        Assert.Null(debouncer.Update(true, 1500));
        Assert.False(debouncer.Update(false, 2000));
        Assert.Null(debouncer.Update(false, 2500));
    }

    // E47, E48 MODU-05 & T-06-10
    [Fact]
    public void VirtualCursorState_IdempotentActivationAndReleasesDragLockOnDisable()
    {
        var cursor = new VirtualCursorState();

        // E47: Reapplying enabled preserves single pointer and does not release
        Assert.False(cursor.SyncEnabled(true));
        Assert.True(cursor.IsActive);
        cursor.SetPosition(300, 200, 1280, 720);
        cursor.DragLock = true;
        Assert.False(cursor.SyncEnabled(true));
        Assert.Equal(300f, cursor.X);
        Assert.Equal(200f, cursor.Y);
        Assert.True(cursor.DragLock);

        // E48: Disabling during DragLock releases drag button before resuming direct touch
        Assert.True(cursor.SyncEnabled(false));
        Assert.False(cursor.IsActive);
        Assert.False(cursor.DragLock);
        Assert.False(cursor.SyncEnabled(false));
    }

    // 06-07-1: SafeAreaViewportAdapter.LayoutRows & accented IME creation field
    [Fact]
    public void SafeAreaViewportAdapter_LayoutRows_SeparatesFooterInMinimumArea_AndScrollsToAccentedCursor()
    {
        var minSafe = new RectF(20f, 16f, 400f, 260f);
        RowLayoutResult layout = SafeAreaViewportAdapter.LayoutRows(
            minSafe,
            headerHeight: 48f,
            footerHeight: 56f,
            rowCount: 8,
            rowHeight: 36f,
            gap: 8f,
            scrollOffset: 24f,
            minTouchSize: 44f);

        Assert.True(layout.FooterRect.Y >= layout.BodyViewport.Bottom - 0.01f);
        Assert.True(layout.BodyViewport.Y >= layout.HeaderRect.Bottom - 0.01f);
        Assert.True(layout.MaxScroll > 0f);
        Assert.All(layout.Rows, r => Assert.True(r.Height >= 44f - 0.01f));

        // Accented text scroll-to-cursor & field switch cancellation
        var owner = new ImeTextOwnerState();
        owner.SetTextOwner(ImeTextOwnerKind.KnownModField, "create:char:name", isFocused: true, isSensitive: false, isObscured: true);
        owner.CommitText("João Éric Ç");
        string visible = ImeTextTransfer.ComputeVisibleTextWindow(owner.MirrorText, owner.CursorIndex, maxChars: 6);
        Assert.Equal("Éric Ç", visible);

        // Confirming/switching to another field cancels prior edit
        owner.SetTextOwner(ImeTextOwnerKind.KnownModField, "create:world:seed", isFocused: true, isSensitive: false, isObscured: true);
        Assert.Equal(string.Empty, owner.MirrorText);
        Assert.False(owner.TryConfirm(out _));
    }

    // 06-07-2: Pause menu 6 core actions, in-world guard, and extras
    [Fact]
    public void PauseMenuPlanner_OrdersSixActions_PreservesExtras_AndRequiresInWorldPause()
    {
        Assert.False(PauseMenuPlanner.IsPauseTargetActive(inWorld: false, isPaused: true));
        Assert.False(PauseMenuPlanner.IsPauseTargetActive(inWorld: true, isPaused: false));
        Assert.True(PauseMenuPlanner.IsPauseTargetActive(inWorld: true, isPaused: true));

        IReadOnlyList<PauseMenuEntry> entries = PauseMenuPlanner.BuildEntries(
            isMultiplayer: false,
            achievementsAvailable: true,
            bestiaryAvailable: true,
            extraLabels: new[] { "Mod Extra" });

        Assert.Equal(7, entries.Count);
        Assert.Equal("Continuar", entries[0].Label);
        Assert.Equal("Controles", entries[1].Label);
        Assert.Equal("Configurações", entries[2].Label);
        Assert.Equal("Conquistas", entries[3].Label);
        Assert.Equal("Bestiário", entries[4].Label);
        Assert.Equal("Salvar e sair", entries[5].Label);
        Assert.Equal("Mod Extra", entries[6].Label);

        var safe = new RectF(96f, 32f, 2208f, 1015f);
        RowLayoutResult layout = PauseMenuPlanner.ComputeLayout(safe, responsiveScale: 1f, entries.Count, scrollOffset: 0f);
        Assert.Equal(entries.Count, layout.Rows.Count);
        Assert.True(layout.BodyViewport.Height > 0f);
    }

    // 06-07-3: Settings categories (0 or >9), 80s rows, apply state, and ReturnToSource
    [Fact]
    public void SettingsLayoutPlanner_PreservesBackWithoutCategories_ScrollsManyCategories_AndRestoresOrigin()
    {
        var safe = new RectF(96f, 32f, 2208f, 1015f);

        // 0 categories still keeps Back in footer
        SettingsPanelLayout emptyCats = SettingsLayoutPlanner.ComputeLayout(
            safe, responsiveScale: 1f, categoryCount: 0, selectedCategory: 0, categoryScrollX: 0f, rowCount: 1, rowScrollY: 0f);
        Assert.True(emptyCats.PanelRect.Width <= 952f + 0.01f);
        Assert.True(emptyCats.PanelRect.Height <= 888f + 0.01f);
        Assert.True(emptyCats.BackButtonRect.Height >= 44f);
        Assert.True(emptyCats.RestoreButtonRect.Height >= 44f);

        // >9 categories (12) allows horizontal scroll without limiting to 9
        SettingsPanelLayout manyCats = SettingsLayoutPlanner.ComputeLayout(
            safe, responsiveScale: 1f, categoryCount: 12, selectedCategory: 10, categoryScrollX: 400f, rowCount: 14, rowScrollY: 120f);
        Assert.True(manyCats.MaxCategoryScrollX > 0f);
        Assert.True(manyCats.RowsLayout.MaxScroll > 0f);
        Assert.All(manyCats.RowsLayout.Rows, r => Assert.True(r.Height >= 80f - 0.01f));

        // Pending/failed apply never reports success
        var apply = new SettingsApplyState();
        apply.BeginPending("volume");
        Assert.False(apply.IsSuccess);
        apply.MarkFailed("Erro ao aplicar");
        Assert.False(apply.IsSuccess);
        Assert.True(apply.HasError);
        apply.MarkSucceeded();
        Assert.True(apply.IsSuccess);
        Assert.False(apply.HasError);

        // ReturnToSource restores origin/category/scroll and disarms editor/IME
        var ret = new SettingsReturnState();
        ret.Enter(SettingsOriginKind.Pause, categoryIndex: 3, scrollOffset: 160f);
        SettingsReturnSnapshot restored = ret.ReturnToSource();
        Assert.Equal(SettingsOriginKind.Pause, restored.Origin);
        Assert.Equal(3, restored.CategoryIndex);
        Assert.Equal(160f, restored.ScrollOffset);
        Assert.False(restored.ShouldOpenEditor);
        Assert.False(restored.ShouldOpenIme);
    }

    [Fact]
    public void NativeUiScaleMath_UnlocksFull200PercentAt1080p_AndKeepsHudScaleIndependentOfUiScale()
    {
        Assert.Equal(1.0f, NativeUiScaleMath.ComputeAllowedUiScale(1.0f, 2400, 1080));
        Assert.Equal(2.0f, NativeUiScaleMath.ComputeAllowedUiScale(2.0f, 2400, 1080));
        Assert.Equal(1.6f, NativeUiScaleMath.ComputeAllowedUiScale(2.0f, 1280, 720), 3);

        float mod100 = NativeUiScaleMath.ComputeUnifiedModScale(1.0f, 1.0f);
        float mod200 = NativeUiScaleMath.ComputeUnifiedModScale(1.0f, 2.0f);
        Assert.True(mod200 > mod100 * 1.8f);
        Assert.True(mod200 <= 1.55f);

        // HUD scale must be strictly proportional to responsiveScale * controlsScale, independent of mainUiScale.
        float hud100 = NativeUiScaleMath.ComputeUnifiedHudScale(1.0f, 1.0f, 1.3f);
        float hud150 = NativeUiScaleMath.ComputeUnifiedHudScale(1.0f, 1.5f, 1.3f);
        float hud200 = NativeUiScaleMath.ComputeUnifiedHudScale(1.0f, 2.0f, 1.3f);
        Assert.Equal(1.3f, hud100, 4);
        Assert.Equal(hud100, hud150, 4);
        Assert.Equal(hud100, hud200, 4);

        // 720p vs 1080p vs 1440p maintain exact scale/height ratio even at min/max ControlsScale.
        float[] heights = { 720f, 1080f, 1440f };
        float[] controls = { 0.75f, 1.30f, 1.75f };
        foreach (float c in controls)
        {
            float expectedRatio = c / 1080f;
            foreach (float h in heights)
            {
                float r = CoordinateMapper.ComputeResponsiveScale(h);
                float hud = NativeUiScaleMath.ComputeUnifiedHudScale(r, 1.52f, c);
                Assert.Equal(expectedRatio, hud / h, 4);
            }
        }
    }

    [Fact]
    public void NativeUiScaleMath_ResolveTargetUiScale_EnlargesMenuSafelyAndHonorsWantedInGame()
    {
        Assert.Equal(1.6875f, NativeUiScaleMath.ResolveTargetUiScale(isGameMenu: true, dontScaleMainMenuUp: false, wantedScale: 1.52f, screenW: 2400, screenH: 1080), 4);
        Assert.Equal(1.90f, NativeUiScaleMath.ResolveTargetUiScale(isGameMenu: true, dontScaleMainMenuUp: false, wantedScale: 1.90f, screenW: 2400, screenH: 1080), 4);
        Assert.Equal(1.0f, NativeUiScaleMath.ResolveTargetUiScale(isGameMenu: true, dontScaleMainMenuUp: true, wantedScale: 1.52f, screenW: 2400, screenH: 1080), 4);
        Assert.Equal(1.3333f, NativeUiScaleMath.ResolveTargetUiScale(isGameMenu: true, dontScaleMainMenuUp: false, wantedScale: 1.52f, screenW: 1280, screenH: 720), 3);
        Assert.Equal(1.52f, NativeUiScaleMath.ResolveTargetUiScale(isGameMenu: false, dontScaleMainMenuUp: false, wantedScale: 1.52f, screenW: 2400, screenH: 1080), 4);
        Assert.Equal(1.6f, NativeUiScaleMath.ResolveTargetUiScale(isGameMenu: false, dontScaleMainMenuUp: false, wantedScale: 2.0f, screenW: 1280, screenH: 720), 3);
    }

    [Fact]
    public void DisplayResolutionCatalog_SynthesizesNativeAspectAndStandardModes_WhenOnlyOneReported()
    {
        var single = new[] { new ResolutionMode(2400, 1080) };
        List<ResolutionMode> synthesized = DisplayResolutionCatalog.BuildModes(
            nativeW: 2400,
            nativeH: 1080,
            minW: 800,
            minH: 720,
            maxW: 2400,
            maxH: 1200,
            existing: single);

        Assert.True(synthesized.Count > 3);
        Assert.Contains(new ResolutionMode(1280, 720), synthesized);
        Assert.Contains(new ResolutionMode(1600, 720), synthesized);
        Assert.Contains(new ResolutionMode(2400, 1080), synthesized);

        for (int i = 1; i < synthesized.Count; i++)
            Assert.True(synthesized[i].Width >= synthesized[i - 1].Width);

        // Multi-mode desktop list is preserved without synthesizing extras.
        var desktop = new[] { new ResolutionMode(1280, 720), new ResolutionMode(1920, 1080) };
        List<ResolutionMode> preserved = DisplayResolutionCatalog.BuildModes(
            1920, 1080, 800, 720, 1920, 1200, desktop);
        Assert.Equal(2, preserved.Count);
    }

    [Fact]
    public void NativeUiPanelLayoutPolicy_ExpandsCharacterWorldAndModConfigPanels()
    {
        NativePanelLayoutSpec charSel = NativeUiPanelLayoutPolicy.ResolveForState("UICharacterSelect");
        NativePanelLayoutSpec worldSel = NativeUiPanelLayoutPolicy.ResolveForState("UIWorldSelect");
        NativePanelLayoutSpec modCfg = NativeUiPanelLayoutPolicy.ResolveForState("UIModConfig");
        NativePanelLayoutSpec generic = NativeUiPanelLayoutPolicy.ResolveForState("UIMods");

        Assert.Equal(charSel, worldSel);
        Assert.InRange(charSel.WidthPercent, 0.65f, 0.70f);
        Assert.InRange(charSel.MaxWidthPx, 780f, 835f);
        Assert.Equal(0.85f, charSel.HeightScale, 4);
        Assert.True(modCfg.EnlargeBottomButtons && modCfg.WidenScrollbars);
        Assert.InRange(modCfg.WidthPercent, 0.68f, 0.70f);
        Assert.InRange(modCfg.MaxWidthPx, 820f, 835f);
        Assert.Equal(0.85f, modCfg.HeightScale, 4);
        Assert.InRange(generic.WidthPercent, 0.65f, 0.70f);
        Assert.Equal(0.85f, generic.HeightScale, 4);
        Assert.True(generic.WidenScrollbars);

        // BUG-20: vertical insets must be symmetric (top margin == bottom margin)
        Assert.Equal(charSel.MaxTopPx * 2f, charSel.MaxHeightInsetPx);
        Assert.Equal(modCfg.MaxTopPx * 2f, modCfg.MaxHeightInsetPx);
        Assert.Equal(generic.MaxTopPx * 2f, generic.MaxHeightInsetPx);
    }

    [Fact]
    public void NativeUiPanelLayoutPolicy_ComputeCenteredVerticalInsets_IsSymmetricAndGuardsNaN()
    {
        var (top1, total1) = NativeUiPanelLayoutPolicy.ComputeCenteredVerticalInsets(40f, 18f, 62f);
        Assert.Equal(62f, top1);
        Assert.Equal(124f, total1);

        var (top2, total2) = NativeUiPanelLayoutPolicy.ComputeCenteredVerticalInsets(40f, 10f, 12f);
        Assert.Equal(40f, top2);
        Assert.Equal(80f, total2);

        var (topNan, totalNan) = NativeUiPanelLayoutPolicy.ComputeCenteredVerticalInsets(float.NaN, -10f, float.PositiveInfinity);
        Assert.Equal(0f, topNan);
        Assert.Equal(0f, totalNan);
    }

    [Fact]
    public void NativeUiPanelLayoutPolicy_ComputeVisualCenterTopOffset_CentersAsymmetricModalsAndClampsToSafeArea()
    {
        // UICharacterSelect-like bounds (-35 header above, +65 bottom offset) -> shifts down to visual center
        float charTop = NativeUiPanelLayoutPolicy.ComputeVisualCenterTopOffset(
            currentTopPx: 0f, visualTop: 40f, visualBottom: 560f, screenHeightUi: 720f, safeTopUi: 10f, safeBottomUi: 10f);
        Assert.Equal(60f, charTop, 2);

        // UIModConfig-like bounds (-50 header above, +33 bottom) -> shifts down to visual center
        float cfgTop = NativeUiPanelLayoutPolicy.ComputeVisualCenterTopOffset(
            currentTopPx: 10f, visualTop: 20f, visualBottom: 600f, screenHeightUi: 700f, safeTopUi: 0f, safeBottomUi: 0f);
        Assert.Equal(50f, cfgTop, 2);

        // Already centered -> zero delta
        float centered = NativeUiPanelLayoutPolicy.ComputeVisualCenterTopOffset(
            currentTopPx: 0f, visualTop: 100f, visualBottom: 620f, screenHeightUi: 720f, safeTopUi: 0f, safeBottomUi: 0f);
        Assert.Equal(0f, centered, 2);

        // Tall modal slightly taller than usable height centers symmetrically (25..695 around 360)
        float tallCentered = NativeUiPanelLayoutPolicy.ComputeVisualCenterTopOffset(
            currentTopPx: 0f, visualTop: 10f, visualBottom: 680f, screenHeightUi: 720f, safeTopUi: 20f, safeBottomUi: 20f, minEdgeMarginUi: 8f);
        Assert.Equal(25f, 10f + tallCentered, 2);

        // Modal that fits inside usable height [28, 692] centers exactly at 35..685
        float fitted = NativeUiPanelLayoutPolicy.ComputeVisualCenterTopOffset(
            currentTopPx: 0f, visualTop: 10f, visualBottom: 660f, screenHeightUi: 720f, safeTopUi: 20f, safeBottomUi: 20f, minEdgeMarginUi: 8f);
        Assert.Equal(35f, 10f + fitted, 2);
        Assert.Equal(685f, 660f + fitted, 2);

        // Asymmetric safe insets [58, 702] (center 380) shift 10..510 to 130..630
        float asymOffset = NativeUiPanelLayoutPolicy.ComputeVisualCenterTopOffset(
            currentTopPx: 0f, visualTop: 10f, visualBottom: 510f, screenHeightUi: 720f, safeTopUi: 50f, safeBottomUi: 10f, minEdgeMarginUi: 8f);
        Assert.Equal(120f, asymOffset, 2);

        // Non-finite inputs return 0
        Assert.Equal(0f, NativeUiPanelLayoutPolicy.ComputeVisualCenterTopOffset(0f, float.NaN, 500f, 720f, 0f, 0f));
        Assert.Equal(0f, NativeUiPanelLayoutPolicy.ComputeVisualCenterTopOffset(0f, 100f, 50f, 720f, 0f, 0f));
    }

    [Fact]
    public void NativeUiScaleMath_ScaleMainMenuLogo_ReducesBy25PercentWhenEnabled()
    {
        Assert.Equal(0.75f, NativeUiScaleMath.ScaleMainMenuLogo(1.0f, modEnabled: true), 4);
        Assert.Equal(0.90f, NativeUiScaleMath.ScaleMainMenuLogo(1.2f, modEnabled: true), 4);
        Assert.Equal(1.2f, NativeUiScaleMath.ScaleMainMenuLogo(1.2f, modEnabled: false), 4);
        Assert.True(float.IsNaN(NativeUiScaleMath.ScaleMainMenuLogo(float.NaN, modEnabled: true)));
    }

    [Fact]
    public void MainMenuFooterLayoutMath_PreventsOverlapAcrossResolutionsAndLongPortugueseText()
    {
        static bool Overlaps(RectF a, RectF b) =>
            a.X < b.X + b.Width - 0.1f && a.X + a.Width > b.X + 0.1f &&
            a.Y < b.Y + b.Height - 0.1f && a.Y + a.Height > b.Y + 0.1f;

        (float W, float H)[] sizes = { (800f, 600f), (960f, 540f), (1422f, 640f) };
        foreach (var (w, h) in sizes)
        {
            const float leftW = 290f;
            var leftRect = new RectF(0f, h - 90f, leftW, 90f);
            MainMenuFooterLayout layout = MainMenuFooterLayoutMath.Compute(
                screenW: w,
                screenH: h,
                leftBlockWidth: leftW,
                themeRawW: 540f,
                themeRawH: 26f,
                switchRawW: 410f,
                switchRawH: 26f,
                newsRawW: 360f,
                newsRawH: 26f);

            // In bounds
            Assert.True(layout.ThemeRect.X >= -0.1f && layout.ThemeRect.Right <= w + 0.1f);
            Assert.True(layout.ThemeRect.Y >= -0.1f && layout.ThemeRect.Bottom <= h + 0.1f);
            Assert.True(layout.SwitchVersionRect.X >= -0.1f && layout.SwitchVersionRect.Right <= w + 0.1f);
            Assert.True(layout.NewsRect.X >= -0.1f && layout.NewsRect.Right <= w + 0.1f);
            Assert.True(layout.NewsRect.Y >= -0.1f && layout.NewsRect.Bottom <= h + 0.1f);

            // Zero overlaps between theme, switch version, news, and (on wide screens) left block
            Assert.False(Overlaps(layout.ThemeRect, layout.SwitchVersionRect));
            Assert.False(Overlaps(layout.ThemeRect, layout.NewsRect));
            Assert.False(Overlaps(layout.SwitchVersionRect, layout.NewsRect));
            if (w >= 960f)
                Assert.False(Overlaps(layout.ThemeRect, leftRect));
        }
    }

    [Fact]
    public void NativeUiPanelLayoutPolicy_IsCenteredModalCandidate_AcceptsCenteredModalsAndRejectsCorners()
    {
        // Known state centered container accepted
        Assert.True(NativeUiPanelLayoutPolicy.IsCenteredModalCandidate(
            isKnownState: true, hAlign: 0.5f, vAlign: 0.5f, maxWidthPx: 0f, widthPx: 0f, widthPercent: 0.8f, heightPercent: 0.8f));

        // Mod ConfigurationState-style modal with widthPercent = 0.7f and no explicit MaxWidth accepted
        Assert.True(NativeUiPanelLayoutPolicy.IsCenteredModalCandidate(
            isKnownState: false, hAlign: 0.5f, vAlign: 0.5f, maxWidthPx: 0f, widthPx: 0f, widthPercent: 0.7f, heightPercent: 0.7f));

        // Corner/side-anchored panels explicitly rejected
        Assert.False(NativeUiPanelLayoutPolicy.IsCenteredModalCandidate(
            isKnownState: false, hAlign: 0f, vAlign: 0.5f, maxWidthPx: 600f, widthPx: 400f, widthPercent: 0.5f, heightPercent: 0.6f));
        Assert.False(NativeUiPanelLayoutPolicy.IsCenteredModalCandidate(
            isKnownState: false, hAlign: 1f, vAlign: 0.5f, maxWidthPx: 600f, widthPx: 400f, widthPercent: 0.5f, heightPercent: 0.6f));
        // Horizontally centered modal with vAlign=0 and fixed pixel height (e.g. UIWorkshopHub) must be accepted
        Assert.True(NativeUiPanelLayoutPolicy.IsCenteredModalCandidate(
            isKnownState: false, hAlign: 0.5f, vAlign: 0f, maxWidthPx: 600f, widthPx: 400f, widthPercent: 0.6f, heightPercent: 0.2f));
    }

    [Fact]
    public void UiViewportFitMath_ScalesDownOverflowingContentProportionallyWithoutUpscaling()
    {
        // Content 1000x800 in safe 2200x1000 at currentUiScale 1.7 -> 1000*1.7=1700 <= 2068, 800*1.7=1360 > 900 -> fit = 900/800 = 1.125
        float fit = UiViewportFitMath.ComputeFitScale(1000f, 800f, 2200f, 1000f, 1.7f);
        Assert.Equal(1.125f, fit, 3);

        // Already fits -> keeps currentUiScale (never upscales)
        float fits = UiViewportFitMath.ComputeFitScale(600f, 400f, 2200f, 1000f, 1.5f);
        Assert.Equal(1.5f, fits, 3);

        // Respects min floor
        float clamped = UiViewportFitMath.ComputeFitScale(5000f, 5000f, 800f, 600f, 1.5f, minUiScale: 0.5f);
        Assert.Equal(0.5f, clamped, 3);
    }

    [Fact]
    public void UiSiblingOverlapMath_SeparatesOverlappingButtonsAndLeavesCleanRowsAlone()
    {
        HorizontalRowResolution clean = UiSiblingOverlapMath.ResolveHorizontalRow(
            new[] { new HorizontalSlot(0f, 200f), new HorizontalSlot(220f, 200f) },
            parentInnerWidth: 500f,
            gapPx: 6f);
        Assert.False(clean.Changed);

        HorizontalRowResolution overlap = UiSiblingOverlapMath.ResolveHorizontalRow(
            new[] { new HorizontalSlot(10f, 260f), new HorizontalSlot(200f, 260f) },
            parentInnerWidth: 460f,
            gapPx: 8f);
        Assert.True(overlap.Changed);
        Assert.True(overlap.Slots[0].Left >= 0f);
        Assert.True(overlap.Slots[0].Left + overlap.Slots[0].Width + 7.5f <= overlap.Slots[1].Left);
        Assert.True(overlap.Slots[1].Left + overlap.Slots[1].Width <= 460.5f);

        // Non-overlapping buttons where the right one overflows the modal edge must be contained inside parentInnerWidth.
        HorizontalRowResolution overflow = UiSiblingOverlapMath.ResolveHorizontalRow(
            new[] { new HorizontalSlot(0f, 220f), new HorizontalSlot(240f, 300f) },
            parentInnerWidth: 460f,
            gapPx: 6f);
        Assert.True(overflow.Changed);
        Assert.True(overflow.Slots[1].Left + overflow.Slots[1].Width <= 460.5f);

        // Single overflowing element is clamped inside parentInnerWidth.
        HorizontalRowResolution singleOverflow = UiSiblingOverlapMath.ResolveHorizontalRow(
            new[] { new HorizontalSlot(20f, 520f) },
            parentInnerWidth: 460f,
            gapPx: 6f);
        Assert.True(singleOverflow.Changed);
        Assert.True(singleOverflow.Slots[0].Left >= 0f);
        Assert.True(singleOverflow.Slots[0].Left + singleOverflow.Slots[0].Width <= 460.5f);
    }

    [Fact]
    public void InventoryScrollAccumulator_Emits120WheelSteps_AndPreservesRemainder()
    {
        var acc = new InventoryScrollAccumulator();
        Assert.Equal(0, acc.Accumulate(20f));
        Assert.Equal(120, acc.Accumulate(20f)); // 40px total -> 1 notch (120), 4px remainder
        Assert.Equal(120, acc.Accumulate(32f)); // 36px total -> 1 notch (120), 0px remainder
        Assert.Equal(-120, acc.Accumulate(-40f));
        acc.Reset();
        Assert.Equal(0, acc.Accumulate(30f));
    }
}
