using System.Collections.Generic;
using tModMobile.Domain.Hud;
using tModMobile.Domain.Input;
using tModMobile.Domain.Screens;
using Xunit;

namespace tModMobile.Domain.Tests;

public class MobileScreensDomainTests
{
    [Fact]
    public void CanTrashItem_BlocksFavoritedItems()
    {
        Assert.False(MobileInventoryState.CanTrashItem(isFavorited: true));
        Assert.True(MobileInventoryState.CanTrashItem(isFavorited: false));
    }

    [Fact]
    public void ComputeSplitAmount_ClampsWithinValidRange()
    {
        Assert.Equal(5, MobileInventoryState.ComputeSplitAmount(10, 0.5f));
        Assert.Equal(1, MobileInventoryState.ComputeSplitAmount(10, 0.0f));
        Assert.Equal(9, MobileInventoryState.ComputeSplitAmount(10, 1.0f));
        Assert.Equal(1, MobileInventoryState.ComputeSplitAmount(1, 0.5f));
    }

    [Fact]
    public void HighValueTradeGuard_Thresholds9999_10000_10001_AndRevalidatesFullOffer()
    {
        var guard = new HighValueTradeGuard { ThresholdCopper = 10000 };
        var sword = new InventoryItemIdentity(ItemType: 4, Prefix: 0, Stack: 1, Favorited: false);

        // 9,999 copper -> executes immediately on first tap (both Buy and Sell)
        var buy9999 = new TradeSelection(VendorId: 1, ContextToken: 10, TradeOperation.Buy, SlotIndex: 0, sword, Quantity: 1, CurrencyId: -1, TotalPriceCopper: 9999);
        Assert.Equal(TradeGuardResult.ExecuteNow, guard.EvaluateTap(buy9999, hasSufficientFunds: true, hasDestinationSpace: true));

        var sell9999 = buy9999 with { Operation = TradeOperation.Sell };
        Assert.Equal(TradeGuardResult.ExecuteNow, guard.EvaluateTap(sell9999, hasSufficientFunds: true, hasDestinationSpace: true));

        // 10,000 and 10,001 copper -> arms on first tap, executes on second identical tap
        var buy10000 = buy9999 with { TotalPriceCopper = 10000 };
        Assert.Equal(TradeGuardResult.ArmedNeedsSecondTap, guard.EvaluateTap(buy10000, true, true));
        Assert.True(guard.IsArmed);
        Assert.Equal(TradeGuardResult.ExecuteNow, guard.EvaluateTap(buy10000, true, true));
        Assert.False(guard.IsArmed);

        var sell10001 = sell9999 with { TotalPriceCopper = 10001 };
        Assert.Equal(TradeGuardResult.ArmedNeedsSecondTap, guard.EvaluateTap(sell10001, true, true));
        Assert.True(guard.Revalidate(sell10001, hasSufficientFunds: true, hasDestinationSpace: true));
        Assert.False(guard.IsArmed);

        // Varying any single field between taps disarms and does NOT execute
        TradeSelection[] mutations =
        {
            buy10000 with { VendorId = 2 },
            buy10000 with { ContextToken = 11 },
            buy10000 with { Operation = TradeOperation.Sell },
            buy10000 with { SlotIndex = 1 },
            buy10000 with { Item = sword with { ItemType = 5 } },
            buy10000 with { Quantity = 2 },
            buy10000 with { CurrencyId = 71 },
            buy10000 with { TotalPriceCopper = 9998 }, // even a price drop disarms!
            buy10000 with { TotalPriceCopper = 12000 }
        };

        foreach (TradeSelection mutated in mutations)
        {
            Assert.Equal(TradeGuardResult.ArmedNeedsSecondTap, guard.EvaluateTap(buy10000, true, true));
            Assert.False(guard.Revalidate(mutated, true, true));
            Assert.False(guard.IsArmed);
        }

        // Insufficient funds, destination full, overflow, and Reset never transact
        Assert.Equal(TradeGuardResult.Rejected, guard.EvaluateTap(buy10000, hasSufficientFunds: false, hasDestinationSpace: true));
        Assert.Equal(TradeGuardResult.Rejected, guard.EvaluateTap(buy10000, hasSufficientFunds: true, hasDestinationSpace: false));
        Assert.False(HighValueTradeGuard.TryComputeTotalPriceCopper(long.MaxValue / 2, 3, out _));

        Assert.Equal(TradeGuardResult.ArmedNeedsSecondTap, guard.EvaluateTap(buy10000, true, true));
        guard.Reset();
        Assert.False(guard.IsArmed);
        Assert.False(guard.Revalidate(buy10000, true, true));
    }

    [Fact]
    public void InertialScrollPhysics_DeceleratesAndClamps()
    {
        var scroll = new InertialScrollPhysics();
        scroll.SetVelocity(200f);
        float p1 = scroll.Step(0.1f, 0f, 100f);
        Assert.True(p1 > 0f);
        Assert.True(scroll.Velocity < 200f);

        scroll.SetVelocity(5000f);
        float clamped = scroll.Step(1.0f, 0f, 100f);
        Assert.Equal(100f, clamped);
        Assert.Equal(0f, scroll.Velocity);
    }

    [Fact]
    public void InertialScrollPhysics_Reset_ZeroesPositionAndVelocity()
    {
        var scroll = new InertialScrollPhysics();
        scroll.SetVelocity(300f);
        scroll.Step(0.1f, 0f, 200f);
        Assert.True(scroll.Position > 0f);

        scroll.Reset();
        Assert.Equal(0f, scroll.Position);
        Assert.Equal(0f, scroll.Velocity);
    }

    [Fact]
    public void MenuTapTracker_DownAndUpOnSameEntry_DeliversSingleAction()
    {
        var tracker = new MenuTapTracker();
        tracker.OnDown(1, "menu:title:0", 500f, 400f, contextToken: 10);

        Assert.True(tracker.OnUp(1, "menu:title:0", contextToken: 10, out string confirmed));
        Assert.Equal("menu:title:0", confirmed);
        Assert.False(tracker.OnUp(1, "menu:title:0", contextToken: 10, out _));
    }

    [Fact]
    public void MenuTapTracker_ContextChangedBetweenDownAndUp_DeliversZero()
    {
        var tracker = new MenuTapTracker();
        tracker.OnDown(1, "menu:title:0", 500f, 400f, contextToken: 10);

        Assert.False(tracker.OnUp(1, "menu:title:0", contextToken: 11, out string confirmed));
        Assert.Equal(string.Empty, confirmed);
    }

    [Fact]
    public void MenuTapTracker_CancelOutsideOrDrag_DeliversZero()
    {
        var tracker = new MenuTapTracker();
        tracker.OnDown(1, "menu:title:0", 500f, 400f, contextToken: 10);
        tracker.OnCancel(1);
        Assert.False(tracker.OnUp(1, "menu:title:0", contextToken: 10, out _));

        tracker.OnDown(2, "menu:title:0", 500f, 400f, contextToken: 10);
        Assert.False(tracker.OnUp(2, "menu:title:1", contextToken: 10, out _));

        tracker.OnDown(3, "menu:title:0", 500f, 400f, contextToken: 10);
        Assert.True(tracker.OnMove(3, 500f, 450f, dragThresholdPx: 14f));
        Assert.False(tracker.OnUp(3, "menu:title:0", contextToken: 10, out _));
    }

    [Fact]
    public void MobileMenuLayout_TitleLayout_Uses108sStepAndScrollsExcessKeepingFocus()
    {
        var safe = new RectF(96f, 32.4f, 2208f, 1015.2f);
        MenuTitleLayout layout = MobileMenuLayout.ComputeTitleLayout(safe, 1080f, 1f, itemCount: 10, scrollOffset: 0f, focusedIndex: 9);

        Assert.True(layout.MaxScroll > 0f);
        Assert.Equal(MobileMenuLayout.ComputeMenuTextScale(1080f), layout.TextScale, 3);
        Assert.Contains(layout.Entries, e => e.Index == 9);
        Assert.Equal(108f, layout.Entries[1].DrawRect.Y - layout.Entries[0].DrawRect.Y, 2);
    }

    [Fact]
    public void MobileMenuLayout_SelectPanel_E55_TangentCardLosesClippedPartForTouch()
    {
        var safe = new RectF(96f, 32.4f, 2208f, 1015.2f);
        SelectPanelLayout layout = MobileMenuLayout.ComputeSelectPanelLayout(safe, 1080f, 1f, itemCount: 12, scrollOffset: 50f);

        Assert.True(layout.MaxScroll > 0f);
        SelectPanelItemSlot? clippedCard = null;
        foreach (SelectPanelItemSlot item in layout.Items)
        {
            if (item.DrawRect.Bottom > layout.ListViewport.Bottom)
            {
                clippedCard = item;
                break;
            }
        }

        Assert.NotNull(clippedCard);
        Assert.True(clippedCard!.Value.HitRect.Bottom <= layout.ListViewport.Bottom + 0.01f);
        Assert.False(clippedCard.Value.HitRect.Contains(clippedCard.Value.DrawRect.X + 10f, layout.ListViewport.Bottom + 2f));
        Assert.False(clippedCard.Value.HitRect.Contains(layout.BackButtonRect.X + 10f, layout.BackButtonRect.Y + 10f));
    }

    [Fact]
    public void MobileMenuLayout_SelectPanel_E56_EmptyAndSingleFittingItemHaveZeroInertia()
    {
        var safe = new RectF(96f, 32.4f, 2208f, 1015.2f);

        SelectPanelLayout emptyLayout = MobileMenuLayout.ComputeSelectPanelLayout(safe, 1080f, 1f, itemCount: 0, scrollOffset: 0f);
        Assert.Empty(emptyLayout.Items);
        Assert.Equal(0f, emptyLayout.MaxScroll);
        Assert.True(emptyLayout.CreateButtonRect.Width >= 44f);
        Assert.True(emptyLayout.BackButtonRect.Width >= 44f);

        SelectPanelLayout singleLayout = MobileMenuLayout.ComputeSelectPanelLayout(safe, 1080f, 1f, itemCount: 1, scrollOffset: 0f);
        Assert.Single(singleLayout.Items);
        Assert.Equal(0f, singleLayout.MaxScroll);
    }

    [Fact]
    public void MobileMenuLayout_SelectPanel_E57_HomonymousItemsPreserveNativeOrderDuringScroll()
    {
        var safe = new RectF(96f, 32.4f, 2208f, 1015.2f);
        SelectPanelLayout layout = MobileMenuLayout.ComputeSelectPanelLayout(safe, 1080f, 1f, itemCount: 10, scrollOffset: 150f);

        for (int i = 1; i < layout.Items.Count; i++)
        {
            Assert.Equal(layout.Items[i - 1].Index + 1, layout.Items[i].Index);
            Assert.True(layout.Items[i].DrawRect.Y > layout.Items[i - 1].DrawRect.Y);
        }
    }

    [Fact]
    public void MobileMenuLayout_SelectPanel_FooterButtonsMeetMin44sTouchTarget()
    {
        var safe = new RectF(48f, 16f, 1184f, 544f);
        float s = 576f / 1080f;
        SelectPanelLayout layout = MobileMenuLayout.ComputeSelectPanelLayout(safe, 576f, s, itemCount: 3, scrollOffset: 0f);

        Assert.True(layout.PanelRect.Width <= 952f * s + 0.1f);
        Assert.True(layout.PanelRect.Height <= 888f * s + 0.1f);
        Assert.True(layout.BackButtonRect.Height >= 44f * s - 0.1f);
        Assert.True(layout.CreateButtonRect.Height >= 44f * s - 0.1f);
    }

    [Fact]
    public void MobileMenuLayout_WorldLoad_GenerationWithBothProgresses_Shows55PercentBarsAndTip()
    {
        var safe = new RectF(96f, 32.4f, 2208f, 1015.2f);
        var snapshot = new WorldLoadSnapshot(
            IsGenerating: true,
            StageMessage: "Gerando cavernas",
            OverallProgress: 0.42f,
            StageProgress: 0.75f,
            TipText: "Dica: cave mais fundo",
            HasErrorOrCancel: false);

        WorldLoadLayout layout = MobileMenuLayout.ComputeWorldLoadLayout(safe, 1080f, 1f, snapshot);

        Assert.NotNull(layout.OverallBarRect);
        Assert.NotNull(layout.StageBarRect);
        Assert.NotNull(layout.TipTextRect);
        Assert.Equal(layout.PanelRect.Width * 0.55f, layout.OverallBarRect!.Value.Width, 1);
        Assert.Equal(layout.PanelRect.Width * 0.55f, layout.StageBarRect!.Value.Width, 1);
        Assert.True(layout.CancelButtonRect.Height >= 44f);
    }

    [Fact]
    public void MobileMenuLayout_WorldLoad_ExistingWorldWithoutProgress_OmitsSimulatedBars()
    {
        var safe = new RectF(96f, 32.4f, 2208f, 1015.2f);
        var snapshot = new WorldLoadSnapshot(
            IsGenerating: false,
            StageMessage: "Carregando dados do mundo",
            OverallProgress: null,
            StageProgress: null,
            TipText: string.Empty,
            HasErrorOrCancel: false);

        WorldLoadLayout layout = MobileMenuLayout.ComputeWorldLoadLayout(safe, 1080f, 1f, snapshot);

        Assert.Null(layout.OverallBarRect);
        Assert.Null(layout.StageBarRect);
        Assert.Null(layout.TipTextRect);
        Assert.True(layout.CancelButtonRect.Height >= 44f);
    }

    [Fact]
    public void MobileMenuLayout_WorldLoad_ErrorOrCancel_PrevailsOverBars()
    {
        var safe = new RectF(96f, 32.4f, 2208f, 1015.2f);
        var snapshot = new WorldLoadSnapshot(
            IsGenerating: true,
            StageMessage: "Falha ao carregar o mundo",
            OverallProgress: 0.5f,
            StageProgress: 0.5f,
            TipText: "Dica",
            HasErrorOrCancel: true);

        WorldLoadLayout layout = MobileMenuLayout.ComputeWorldLoadLayout(safe, 1080f, 1f, snapshot);

        Assert.Null(layout.OverallBarRect);
        Assert.Null(layout.StageBarRect);
        Assert.True(layout.CancelButtonRect.Height >= 44f);
    }

    [Fact]
    public void MobileInventoryLayout_Covers50UniqueIndices_HitsCentersEdgesAndMissesGaps()
    {
        var vp = new ViewportSnapshot(2400f, 1080f, 1f, 1f, 0f, 0f, 1f);
        var safe = new RectF(96f, 32.4f, 2208f, 1015.2f);
        float s = CoordinateMapper.ComputeResponsiveScale(1080f);
        float h = s * 1.30f;

        MobileInventoryLayout layout = MobileInventoryLayout.Compute(vp, safe, h, s, isJourneyMode: false, hasChest: false, hasShop: false);

        Assert.Equal(50, layout.MainSlots.Count);
        Assert.Equal(4, layout.CoinSlots.Count);
        Assert.Equal(4, layout.AmmoSlots.Count);
        Assert.True(layout.WorldVisibleBottomRect.Height >= 100f);

        var seen = new HashSet<int>();
        foreach (InventoryGridSlot slot in layout.MainSlots)
        {
            Assert.InRange(slot.SlotIndex, 0, 49);
            Assert.True(seen.Add(slot.SlotIndex));

            // Center hit
            var center = new PointF(slot.Rect.X + slot.Rect.Width * 0.5f, slot.Rect.Y + slot.Rect.Height * 0.5f);
            Assert.True(layout.HitTestGrid(center, out InventorySlotSource src, out int hitIdx));
            Assert.Equal(InventorySlotSource.MainInventory, src);
            Assert.Equal(slot.SlotIndex, hitIdx);

            // Inner edge hit
            var edge = new PointF(slot.Rect.X + 1f, slot.Rect.Y + 1f);
            Assert.True(layout.HitTestGrid(edge, out _, out int edgeIdx));
            Assert.Equal(slot.SlotIndex, edgeIdx);
        }

        Assert.Equal(50, seen.Count);

        // Left column top-to-bottom: 0..4 (1..5); right column top-to-bottom: 5..9 (6..0)
        Assert.True(layout.MainSlots[0].Rect.Y < layout.MainSlots[4].Rect.Y);
        Assert.True(layout.MainSlots[5].Rect.Y < layout.MainSlots[9].Rect.Y);
        Assert.Equal(layout.MainSlots[0].Rect.Y, layout.MainSlots[5].Rect.Y, 2);
        Assert.Equal(layout.MainSlots[4].Rect.Y, layout.MainSlots[9].Rect.Y, 2);

        // Gap between col 0 and col 1 misses
        float gapX = layout.MainSlots[0].Rect.Right + layout.Grid.Gap * 0.5f;
        float gapY = layout.MainSlots[0].Rect.Y + layout.Grid.CellSize * 0.5f;
        Assert.False(layout.HitTestGrid(new PointF(gapX, gapY), out _, out _));

        // Slot 37 hit test
        InventoryGridSlot slot37 = layout.MainSlots[37];
        Assert.True(layout.HitTestGrid(new PointF(slot37.Rect.X + slot37.Rect.Width * 0.5f, slot37.Rect.Y + slot37.Rect.Height * 0.5f), out var src37, out int idx37));
        Assert.Equal(InventorySlotSource.MainInventory, src37);
        Assert.Equal(37, idx37);

        // Coins and Ammo
        Assert.True(layout.HitTestGrid(new PointF(layout.CoinSlots[0].Rect.X + 4f, layout.CoinSlots[0].Rect.Y + 4f), out var coinSrc, out int coinIdx));
        Assert.Equal(InventorySlotSource.Coins, coinSrc);
        Assert.Equal(50, coinIdx);

        Assert.True(layout.HitTestGrid(new PointF(layout.AmmoSlots[3].Rect.X + 4f, layout.AmmoSlots[3].Rect.Y + 4f), out var ammoSrc, out int ammoIdx));
        Assert.Equal(InventorySlotSource.Ammo, ammoSrc);
        Assert.Equal(57, ammoIdx);
    }

    [Fact]
    public void MobileInventoryState_SelectionUpdatesOrInvalidatesByIdentity()
    {
        var state = new MobileInventoryState();
        var potion = new InventoryItemIdentity(ItemType: 28, Prefix: 0, Stack: 5, Favorited: false);
        state.SelectSlot(InventorySlotSource.MainInventory, 37, potion);

        Assert.Equal(InventorySlotSource.MainInventory, state.SelectedSource);
        Assert.Equal(37, state.SelectedSlot);
        Assert.Equal(potion, state.SelectedIdentity);

        // Stack changes (e.g. consumed 1), same item type and prefix -> updates stack
        var afterUse = new InventoryItemIdentity(ItemType: 28, Prefix: 0, Stack: 4, Favorited: true);
        Assert.True(state.ReconcileSelection((src, slot) => src == InventorySlotSource.MainInventory && slot == 37 ? afterUse : default));
        Assert.Equal(4, state.SelectedIdentity.Stack);
        Assert.True(state.SelectedIdentity.Favorited);

        // Item replaced or emptied -> invalidates selection
        var different = new InventoryItemIdentity(ItemType: 29, Prefix: 0, Stack: 1, Favorited: false);
        Assert.False(state.ReconcileSelection((_, _) => different));
        Assert.Equal(InventorySlotSource.None, state.SelectedSource);
        Assert.Equal(-1, state.SelectedSlot);
        Assert.True(state.SelectedIdentity.IsEmpty);
    }

    [Fact]
    public void MobileScreensDomain_WrapTextByWords_PreservesAccentsAndCounts()
    {
        string summary = "Poção de Cura Maior ×9999 — Restaura 150 de vida instantaneamente (ação rápida)";
        IReadOnlyList<string> lines = MobileInventoryLayout.WrapTextByWords(summary, maxWidth: 220f, s => s.Length * 10f);

        Assert.True(lines.Count >= 2);
        string rejoined = string.Join(" ", lines);
        Assert.Contains("Poção", rejoined);
        Assert.Contains("×9999", rejoined);
        Assert.Contains("ação", rejoined);
    }

    [Fact]
    public void MobileScreensDomain_AnchorSummaryRect_AvoidsFingerAndStaysInsideSafeArea()
    {
        var safe = new RectF(96f, 32.4f, 2208f, 1015.2f);
        var slot = new RectF(120f, 120f, 64f, 64f);
        var finger = new PointF(152f, 152f);

        RectF box = MobileInventoryLayout.AnchorSummaryRect(slot, 280f, 140f, safe, finger);

        Assert.True(box.X >= safe.X);
        Assert.True(box.Y >= safe.Y);
        Assert.True(box.Right <= safe.Right);
        Assert.True(box.Bottom <= safe.Bottom);
        Assert.False(box.Contains(finger.X, finger.Y));
    }

    [Fact]
    public void InventoryUseCommand_CanOfferUseSelected_OnlyForUsableCommonInventorySelection()
    {
        var potion = new InventoryItemIdentity(ItemType: 28, Prefix: 0, Stack: 3, Favorited: false);
        Assert.True(InventoryUseCommand.CanOfferUseSelected(InventorySlotSource.MainInventory, 14, potion, isUsableItem: true, isCommonInventory: true));

        Assert.False(InventoryUseCommand.CanOfferUseSelected(InventorySlotSource.MainInventory, 14, default, isUsableItem: true, isCommonInventory: true));
        Assert.False(InventoryUseCommand.CanOfferUseSelected(InventorySlotSource.MainInventory, 14, potion, isUsableItem: false, isCommonInventory: true));
        Assert.False(InventoryUseCommand.CanOfferUseSelected(InventorySlotSource.MainInventory, 14, potion, isUsableItem: true, isCommonInventory: false));
        Assert.False(InventoryUseCommand.CanOfferUseSelected(InventorySlotSource.Coins, 50, potion, isUsableItem: true, isCommonInventory: true));
    }

    [Fact]
    public void InventoryUseCommand_TryConfirmUseOnUp_ConfirmsOnceAndBlocksInvalidTransitions()
    {
        var potion = new InventoryItemIdentity(ItemType: 28, Prefix: 0, Stack: 3, Favorited: false);
        var state = new InventoryUseCommand();

        // Valid confirmation consumes once
        state.BeginDown(fingerId: 7, contextToken: 1, InventorySlotSource.MainInventory, 14, potion);
        Assert.True(state.TryConfirmOnUp(
            fingerId: 7,
            isUpInsideButton: true,
            currentContextToken: 1,
            InventorySlotSource.MainInventory,
            14,
            potion,
            isUsableNow: true,
            out PendingUseRequest req));
        Assert.Equal(14, req.SlotIndex);
        Assert.True(state.ConsumePendingUse(1, (_, _) => potion, out PendingUseRequest consumed));
        Assert.Equal(14, consumed.SlotIndex);
        Assert.False(state.ConsumePendingUse(1, (_, _) => potion, out _));

        // Drag blocks confirmation
        state.BeginDown(fingerId: 8, contextToken: 1, InventorySlotSource.MainInventory, 14, potion);
        state.MarkDragged(8);
        Assert.False(state.TryConfirmOnUp(8, true, 1, InventorySlotSource.MainInventory, 14, potion, true, out _));

        // Up outside button blocks confirmation
        state.BeginDown(fingerId: 9, contextToken: 1, InventorySlotSource.MainInventory, 14, potion);
        Assert.False(state.TryConfirmOnUp(9, false, 1, InventorySlotSource.MainInventory, 14, potion, true, out _));

        // Cancel blocks confirmation
        state.BeginDown(fingerId: 10, contextToken: 1, InventorySlotSource.MainInventory, 14, potion);
        state.Cancel(10);
        Assert.False(state.TryConfirmOnUp(10, true, 1, InventorySlotSource.MainInventory, 14, potion, true, out _));

        // Changed origin or empty slot or context change blocks confirmation
        state.BeginDown(fingerId: 11, contextToken: 1, InventorySlotSource.MainInventory, 14, potion);
        Assert.False(state.TryConfirmOnUp(11, true, 1, InventorySlotSource.MainInventory, 15, potion, true, out _));

        state.BeginDown(fingerId: 12, contextToken: 1, InventorySlotSource.MainInventory, 14, potion);
        Assert.False(state.TryConfirmOnUp(12, true, 1, InventorySlotSource.MainInventory, 14, default, true, out _));

        state.BeginDown(fingerId: 13, contextToken: 1, InventorySlotSource.MainInventory, 14, potion);
        Assert.False(state.TryConfirmOnUp(13, true, 2, InventorySlotSource.MainInventory, 14, potion, true, out _));
    }

    [Fact]
    public void MobileInventoryState_TryTransfer_ValidMoveAndSwapConservesTotal()
    {
        var invState = new MobileInventoryState();
        var slots = new InventoryItemIdentity[50];
        slots[12] = new InventoryItemIdentity(ItemType: 2, Prefix: 0, Stack: 40, Favorited: false);
        slots[15] = new InventoryItemIdentity(ItemType: 3, Prefix: 0, Stack: 15, Favorited: false);

        int beforeTotal = slots[12].Stack + slots[15].Stack + slots[20].Stack;

        // Move 12 -> empty 20
        invState.BeginDrag(fingerId: 1, contextToken: 1, InventorySlotSource.MainInventory, 12, slots[12]);
        Assert.True(invState.TryApplyConservingTransfer(1, 1, cursorOccupied: false, slots, dstSlot: 20, maxStack: 9999, out var reason1));
        Assert.Equal(TransferRejectReason.None, reason1);
        Assert.True(slots[12].IsEmpty);
        Assert.Equal(40, slots[20].Stack);

        // Swap 20 <-> 15
        invState.BeginDrag(fingerId: 2, contextToken: 1, InventorySlotSource.MainInventory, 20, slots[20]);
        Assert.True(invState.TryApplyConservingTransfer(2, 1, cursorOccupied: false, slots, dstSlot: 15, maxStack: 9999, out var reason2));
        Assert.Equal(TransferRejectReason.None, reason2);
        Assert.Equal(3, slots[15].ItemType == 2 ? 3 : slots[20].ItemType);
        Assert.Equal(2, slots[15].ItemType);
        Assert.Equal(40, slots[15].Stack);
        Assert.Equal(15, slots[20].Stack);
        Assert.Equal(beforeTotal, slots[12].Stack + slots[15].Stack + slots[20].Stack);
    }

    [Fact]
    public void MobileInventoryState_TryTransfer_RejectsOccupiedCursorChangedOriginAndFullDestination()
    {
        var invState = new MobileInventoryState();
        var slots = new InventoryItemIdentity[50];
        var dirt = new InventoryItemIdentity(ItemType: 2, Prefix: 0, Stack: 25, Favorited: false);
        var fullDirt = new InventoryItemIdentity(ItemType: 2, Prefix: 0, Stack: 9999, Favorited: false);
        slots[10] = dirt;
        slots[11] = fullDirt;

        // Cursor occupied -> rejected, both preserved
        invState.BeginDrag(1, 1, InventorySlotSource.MainInventory, 10, dirt);
        Assert.False(invState.TryApplyConservingTransfer(1, 1, cursorOccupied: true, slots, 14, 9999, out var rCursor));
        Assert.Equal(TransferRejectReason.CursorOccupied, rCursor);
        Assert.Equal(dirt, slots[10]);
        Assert.True(slots[14].IsEmpty);

        // Destination full (same item at maxStack) -> rejected, both preserved
        invState.BeginDrag(2, 1, InventorySlotSource.MainInventory, 10, dirt);
        Assert.False(invState.TryApplyConservingTransfer(2, 1, cursorOccupied: false, slots, 11, 9999, out var rFull));
        Assert.Equal(TransferRejectReason.DestinationFull, rFull);
        Assert.Equal(dirt, slots[10]);
        Assert.Equal(fullDirt, slots[11]);

        // Origin changed during drag -> rejected
        invState.BeginDrag(3, 1, InventorySlotSource.MainInventory, 10, dirt);
        slots[10] = dirt with { Stack = 24 };
        Assert.False(invState.TryApplyConservingTransfer(3, 1, cursorOccupied: false, slots, 14, 9999, out var rOrigin));
        Assert.Equal(TransferRejectReason.OriginChanged, rOrigin);
        Assert.Equal(24, slots[10].Stack);
        Assert.True(slots[14].IsEmpty);
    }

    [Fact]
    public void MobileInventoryState_CancelDrag_AndIsSelectionCurrent_BehaveDeterministically()
    {
        var invState = new MobileInventoryState();
        var item = new InventoryItemIdentity(ItemType: 50, Prefix: 1, Stack: 1, Favorited: true);
        invState.SelectSlot(InventorySlotSource.MainInventory, 12, item);
        Assert.True(invState.IsSelectionCurrent((_, _) => item));
        Assert.False(invState.IsSelectionCurrent((_, _) => item with { Favorited = false }));
        Assert.False(invState.IsSelectionCurrent((_, _) => default));

        invState.BeginDrag(5, 1, InventorySlotSource.MainInventory, 12, item);
        Assert.True(invState.IsDragging);
        invState.CancelDrag(99); // wrong finger
        Assert.True(invState.IsDragging);
        invState.CancelDrag(5);
        Assert.False(invState.IsDragging);
    }

    [Fact]
    public void MobileInventoryLayout_E51_SharedBoundarySelectsSingleSlotAndGapCancelsTransfer()
    {
        var vp = new ViewportSnapshot(2400f, 1080f, 1f, 1f, 0f, 0f, 1f);
        var safe = new RectF(96f, 32.4f, 2208f, 1015.2f);
        float s = CoordinateMapper.ComputeResponsiveScale(1080f);
        MobileInventoryLayout layout = MobileInventoryLayout.Compute(vp, safe, s * 1.30f, s, false, false, false);

        InventoryGridSlot s0 = layout.MainSlots[0];
        InventoryGridSlot s1 = layout.MainSlots[5];

        // Boundary inside s0 selects only s0
        Assert.True(layout.HitTestGrid(new PointF(s0.Rect.Right - 0.5f, s0.Rect.Y + 10f), out var src0, out int idx0));
        Assert.Equal(InventorySlotSource.MainInventory, src0);
        Assert.Equal(0, idx0);

        // Gap between s0 and s1 misses grid hit (cancels transfer)
        float midGapX = (s0.Rect.Right + s1.Rect.X) * 0.5f;
        Assert.False(layout.HitTestGrid(new PointF(midGapX, s0.Rect.Y + 10f), out _, out _));
        Assert.True(layout.IsInsideGridArea(new PointF(midGapX, s0.Rect.Y + 10f)));
    }

    [Fact]
    public void SplitStack_E52_DisabledForEmptyOrUnitStack_AndHandlesExtremesAndNonFinite()
    {
        var invState = new MobileInventoryState();
        var empty = default(InventoryItemIdentity);
        var unit = new InventoryItemIdentity(ItemType: 2, Prefix: 0, Stack: 1, Favorited: false);
        var pair = new InventoryItemIdentity(ItemType: 2, Prefix: 0, Stack: 2, Favorited: false);
        var stack10 = new InventoryItemIdentity(ItemType: 2, Prefix: 0, Stack: 10, Favorited: false);

        // E52: empty or unit stack leaves Split inactive
        Assert.False(MobileInventoryState.CanSplitStack(empty));
        Assert.False(MobileInventoryState.CanSplitStack(unit));
        Assert.False(invState.OpenSplit(1, InventorySlotSource.MainInventory, 0, empty));
        Assert.False(invState.OpenSplit(1, InventorySlotSource.MainInventory, 0, unit));
        Assert.Equal(1, MobileInventoryState.ComputeSplitAmount(1, 0.5f));

        // Extremes for 2 and 9999 + non-finite ratios
        Assert.Equal(1, MobileInventoryState.ComputeSplitAmount(2, 0f));
        Assert.Equal(1, MobileInventoryState.ComputeSplitAmount(2, 1f));
        Assert.Equal(1, MobileInventoryState.ComputeSplitAmount(2, float.NaN));
        Assert.Equal(1, MobileInventoryState.ComputeSplitAmount(2, float.PositiveInfinity));
        Assert.Equal(1, MobileInventoryState.ComputeSplitAmount(2, float.NegativeInfinity));

        Assert.Equal(1, MobileInventoryState.ComputeSplitAmount(9999, 0f));
        Assert.Equal(9998, MobileInventoryState.ComputeSplitAmount(9999, 1f));
        Assert.Equal(1, MobileInventoryState.ComputeSplitAmount(9999, float.NaN));
        Assert.Equal(1, MobileInventoryState.ComputeSplitAmount(9999, float.PositiveInfinity));
        Assert.Equal(1, MobileInventoryState.ComputeSplitAmount(9999, float.NegativeInfinity));

        // Stack of 10 split into 3 and 7 conserves 10
        Assert.True(invState.OpenSplit(1, InventorySlotSource.MainInventory, 4, pair));
        invState.CancelSplit();
        Assert.False(invState.IsSplitOpen);

        Assert.True(invState.OpenSplit(1, InventorySlotSource.MainInventory, 4, stack10, 0.3f));
        Assert.True(invState.ConfirmSplit(1, (_, _) => stack10, out int splitAmt, out int remAmt));
        Assert.Equal(3, splitAmt);
        Assert.Equal(7, remAmt);
        Assert.Equal(10, splitAmt + remAmt);

        // Item change between OpenSplit and ConfirmSplit cancels safely
        Assert.True(invState.OpenSplit(1, InventorySlotSource.MainInventory, 4, stack10, 0.5f));
        Assert.False(invState.ConfirmSplit(1, (_, _) => stack10 with { Stack = 9 }, out _, out _));
    }

    [Fact]
    public void TrashConfirmation_BlocksFavoritedBeforeAndAfterConfirmation()
    {
        var invState = new MobileInventoryState();
        var fav = new InventoryItemIdentity(ItemType: 50, Prefix: 0, Stack: 5, Favorited: true);
        var normal = new InventoryItemIdentity(ItemType: 50, Prefix: 0, Stack: 5, Favorited: false);

        // Blocked before confirmation
        Assert.False(invState.RequestTrash(1, InventorySlotSource.MainInventory, 3, fav, out string msg1));
        Assert.Equal("Remova a estrela para descartar este item.", msg1);
        Assert.False(invState.IsTrashConfirmOpen);

        // Allowed to open when unfavorited, then blocked if favorited before confirmation
        Assert.True(invState.RequestTrash(1, InventorySlotSource.MainInventory, 3, normal, out _));
        Assert.True(invState.IsTrashConfirmOpen);
        Assert.False(invState.ConfirmTrash(1, (_, _) => fav, out _, out _, out string msg2));
        Assert.Equal("Remova a estrela para descartar este item.", msg2);
        Assert.False(invState.IsTrashConfirmOpen);

        // Confirmed when still unfavorited and unchanged
        Assert.True(invState.RequestTrash(1, InventorySlotSource.MainInventory, 3, normal, out _));
        Assert.True(invState.ConfirmTrash(1, (_, _) => normal, out var src, out int slot, out string msg3));
        Assert.Equal(InventorySlotSource.MainInventory, src);
        Assert.Equal(3, slot);
        Assert.Equal(string.Empty, msg3);
    }

    [Fact]
    public void ReconcileAfterSort_E53_InvalidatesAmbiguousHomonymousSelectionAndCancelsTrash()
    {
        var invState = new MobileInventoryState();
        var slots = new InventoryItemIdentity[50];
        var swordA = new InventoryItemIdentity(ItemType: 4, Prefix: 0, Stack: 1, Favorited: false);
        var swordB = new InventoryItemIdentity(ItemType: 4, Prefix: 0, Stack: 1, Favorited: false);
        slots[5] = swordA;
        slots[12] = swordB;

        invState.SelectSlot(InventorySlotSource.MainInventory, 5, swordA);
        Assert.True(invState.RequestTrash(1, InventorySlotSource.MainInventory, 5, swordA, out _));

        // Ambiguous homonymous items -> invalidates selection and cancels pending trash
        Assert.False(invState.ReconcileAfterSort((_, idx) => slots[idx]));
        Assert.Equal(-1, invState.SelectedSlot);
        Assert.False(invState.IsTrashConfirmOpen);

        // Unique item staying at its slot -> preserves selection
        slots[12] = default;
        invState.SelectSlot(InventorySlotSource.MainInventory, 5, swordA);
        Assert.True(invState.ReconcileAfterSort((_, idx) => slots[idx]));
        Assert.Equal(5, invState.SelectedSlot);
    }

    [Fact]
    public void MobileInventoryState_OpenTab_FiltersContextAndPreservesOnlyValidSelection()
    {
        var invState = new MobileInventoryState();
        var item = new InventoryItemIdentity(ItemType: 100, Prefix: 0, Stack: 2, Favorited: false);
        invState.SelectSlot(InventorySlotSource.MainInventory, 7, item);

        // Journey and Players unavailable when flags are false
        Assert.False(MobileInventoryState.IsTabAvailable(MobileInventoryTab.Journey, isJourneyMode: false, isMultiplayer: false));
        Assert.False(MobileInventoryState.IsTabAvailable(MobileInventoryTab.Players, isJourneyMode: false, isMultiplayer: false));
        Assert.False(invState.TryOpenTab(MobileInventoryTab.Journey, false, false, (_, _) => item));
        Assert.False(invState.TryOpenTab(MobileInventoryTab.Players, false, false, (_, _) => item));
        Assert.Equal(MobileInventoryTab.Inventory, invState.ActiveTab);

        // Switch to Equipment and back while item is unchanged -> selection preserved
        Assert.True(invState.TryOpenTab(MobileInventoryTab.Equipment, false, false, (_, _) => item));
        Assert.Equal(MobileInventoryTab.Equipment, invState.ActiveTab);
        Assert.True(invState.TryOpenTab(MobileInventoryTab.Inventory, false, false, (_, _) => item));
        Assert.Equal(7, invState.SelectedSlot);

        // Switch to Bestiary and back when item changed -> selection cleared
        Assert.True(invState.TryOpenTab(MobileInventoryTab.Bestiary, true, true, (_, _) => item));
        Assert.True(invState.TryOpenTab(MobileInventoryTab.Inventory, true, true, (_, _) => default));
        Assert.Equal(-1, invState.SelectedSlot);
    }

    [Fact]
    public void MobileInventoryState_TrySwitchLoadout_ResolvesIndices0To2()
    {
        var invState = new MobileInventoryState();
        Assert.True(invState.TrySwitchLoadout(0));
        Assert.Equal(0, invState.ActiveLoadoutIndex);
        Assert.True(invState.TrySwitchLoadout(1));
        Assert.Equal(1, invState.ActiveLoadoutIndex);
        Assert.True(invState.TrySwitchLoadout(2));
        Assert.Equal(2, invState.ActiveLoadoutIndex);

        Assert.False(invState.TrySwitchLoadout(-1));
        Assert.False(invState.TrySwitchLoadout(3));
        Assert.Equal(2, invState.ActiveLoadoutIndex);
    }

    [Fact]
    public void CraftingHoldState_ShortTapAt349MsCraftsOnce_AndRepeatStartsAt350MsAnd120MsInterval()
    {
        var hold = new CraftingHoldState();

        // Release at 349ms -> crafts 1 unit
        hold.BeginPress(fingerId: 1, contextToken: 5, recipeIndex: 12, resultItemType: 20, nowMs: 1000);
        Assert.False(hold.StepHold(1349, isInsideTarget: true, currentContextToken: 5, currentRecipeIndex: 12, isRecipeAvailable: true, out bool craftAt349));
        Assert.False(craftAt349);
        Assert.True(hold.OnUp(1, isInsideTarget: true, currentContextToken: 5, currentRecipeIndex: 12, isRecipeAvailable: true, out bool craftOnShortUp));
        Assert.True(craftOnShortUp);
        Assert.False(hold.IsPressing);

        // Hold to 350ms -> starts repeat (1st unit), 469ms -> still 1, 470ms -> 2nd unit, Up -> 0 extra
        hold.BeginPress(fingerId: 2, contextToken: 5, recipeIndex: 12, resultItemType: 20, nowMs: 2000);
        Assert.True(hold.StepHold(2350, isInsideTarget: true, currentContextToken: 5, currentRecipeIndex: 12, isRecipeAvailable: true, out bool craftAt350));
        Assert.True(craftAt350);
        Assert.False(hold.StepHold(2469, isInsideTarget: true, currentContextToken: 5, currentRecipeIndex: 12, isRecipeAvailable: true, out bool craftAt469));
        Assert.False(craftAt469);
        Assert.True(hold.StepHold(2470, isInsideTarget: true, currentContextToken: 5, currentRecipeIndex: 12, isRecipeAvailable: true, out bool craftAt470));
        Assert.True(craftAt470);

        // Release after repeat -> no extra craft
        Assert.False(hold.OnUp(2, isInsideTarget: true, currentContextToken: 5, currentRecipeIndex: 12, isRecipeAvailable: true, out bool craftOnRepeatUp));
        Assert.False(craftOnRepeatUp);
    }

    [Fact]
    public void CraftingHoldState_DroppedFramesDoNotAccumulate_AndInvalidationStopsRepeat()
    {
        var hold = new CraftingHoldState();
        hold.BeginPress(fingerId: 3, contextToken: 1, recipeIndex: 4, resultItemType: 9, nowMs: 0);
        Assert.True(hold.StepHold(350, true, 1, 4, true, out bool first));
        Assert.True(first);

        // Jump 700ms (dropped frames) -> only 1 craft, next tick at +100ms does not fire
        Assert.True(hold.StepHold(1050, true, 1, 4, true, out bool afterDrop));
        Assert.True(afterDrop);
        Assert.False(hold.StepHold(1150, true, 1, 4, true, out bool tooSoon));
        Assert.False(tooSoon);

        // Leaving target, recipe unavailable, recipe change, context change, or Cancel stops repeat
        Assert.False(hold.StepHold(1300, isInsideTarget: false, 1, 4, true, out _));
        Assert.False(hold.IsPressing);

        hold.BeginPress(4, 1, 4, 9, 2000);
        Assert.False(hold.StepHold(2350, true, 1, 4, isRecipeAvailable: false, out _));
        Assert.False(hold.IsPressing);

        hold.BeginPress(5, 1, 4, 9, 3000);
        hold.Cancel(5);
        Assert.False(hold.OnUp(5, true, 1, 4, true, out _));
    }

    [Fact]
    public void ContainerTransfer_ContextChangedOrClosedInvalidatesDrag_AndPartialPreservesTotal()
    {
        var invState = new MobileInventoryState();
        var inv = new InventoryItemIdentity[50];
        var chest = new InventoryItemIdentity[40];

        inv[10] = new InventoryItemIdentity(ItemType: 2, Prefix: 0, Stack: 50, Favorited: false);
        chest[3] = new InventoryItemIdentity(ItemType: 2, Prefix: 0, Stack: 9970, Favorited: false);
        int totalBefore = inv[10].Stack + chest[3].Stack;

        // Swapped/closed container (contextToken 1 -> 2) invalidates drag & target
        invState.BeginDrag(1, contextToken: 1, InventorySlotSource.MainInventory, 10, inv[10]);
        Assert.False(invState.TryApplyContainerTransfer(
            1, currentContextToken: 2, cursorOccupied: false,
            inv, InventorySlotSource.Chest, chest, dstSlot: 3, maxStack: 9999, out var rCtx));
        Assert.Equal(TransferRejectReason.ContextChanged, rCtx);
        Assert.Equal(totalBefore, inv[10].Stack + chest[3].Stack);

        // Partial transfer inv[10] (50) -> chest[3] (9970) moves 29, leaves 21, total preserved
        invState.BeginDrag(2, contextToken: 2, InventorySlotSource.MainInventory, 10, inv[10]);
        Assert.True(invState.TryApplyContainerTransfer(
            2, currentContextToken: 2, cursorOccupied: false,
            inv, InventorySlotSource.Chest, chest, dstSlot: 3, maxStack: 9999, out var rOk));
        Assert.Equal(TransferRejectReason.None, rOk);
        Assert.Equal(21, inv[10].Stack);
        Assert.Equal(9999, chest[3].Stack);
        Assert.Equal(totalBefore, inv[10].Stack + chest[3].Stack);

        // Full destination rejects without loss
        invState.BeginDrag(3, contextToken: 2, InventorySlotSource.MainInventory, 10, inv[10]);
        Assert.False(invState.TryApplyContainerTransfer(
            3, currentContextToken: 2, cursorOccupied: false,
            inv, InventorySlotSource.Chest, chest, dstSlot: 3, maxStack: 9999, out var rFull));
        Assert.Equal(TransferRejectReason.DestinationFull, rFull);
        Assert.Equal(totalBefore, inv[10].Stack + chest[3].Stack);
    }

    [Fact]
    public void MobileInventoryLayout_WithChest_Exposes40ChestSlotsAbove44s()
    {
        var vp = new ViewportSnapshot(2400f, 1080f, 1f, 1f, 0f, 0f, 1f);
        var safe = new RectF(96f, 32.4f, 2208f, 1015.2f);
        float s = CoordinateMapper.ComputeResponsiveScale(1080f);
        MobileInventoryLayout layout = MobileInventoryLayout.Compute(vp, safe, s * 1.30f, s, false, hasChest: true, hasShop: false);

        Assert.Equal(40, layout.ChestSlots.Count);
        foreach (InventoryGridSlot slot in layout.ChestSlots)
        {
            Assert.Equal(InventorySlotSource.Chest, slot.Source);
            Assert.True(slot.Rect.Width >= 44f * s - 0.1f);
            Assert.True(slot.Rect.Height >= 44f * s - 0.1f);
        }

        InventoryGridSlot c0 = layout.ChestSlots[0];
        Assert.True(layout.HitTestGrid(new PointF(c0.Rect.X + 10f, c0.Rect.Y + 10f), out var src, out int idx));
        Assert.Equal(InventorySlotSource.Chest, src);
        Assert.Equal(0, idx);
    }

    [Fact]
    public void MobileMenuLayout_ComputeSelectCardActions_SeparatesButtonsAndHandlesWorldSeed()
    {
        var safe = new RectF(96f, 32.4f, 2208f, 1015.2f);
        SelectPanelLayout layout = MobileMenuLayout.ComputeSelectPanelLayout(safe, 1080f, 1f, itemCount: 2, scrollOffset: 0f);
        SelectPanelItemSlot slot = layout.Items[0];

        SelectCardActionSlots charActions = MobileMenuLayout.ComputeSelectCardActions(slot, isWorld: false, responsiveScale: 1f, layout.ListViewport);
        Assert.True(charActions.PlayRect.Width >= 44f);
        Assert.True(charActions.FavoriteRect.X >= charActions.PlayRect.Right);
        Assert.True(charActions.CloudRect.X >= charActions.FavoriteRect.Right);
        Assert.True(charActions.RenameRect.X >= charActions.CloudRect.Right);
        Assert.True(charActions.DeleteRect.X >= charActions.RenameRect.Right);
        Assert.Equal(0f, charActions.SeedRect.Width);

        SelectCardActionSlots worldActions = MobileMenuLayout.ComputeSelectCardActions(slot, isWorld: true, responsiveScale: 1f, layout.ListViewport);
        Assert.True(worldActions.SeedRect.Width >= 44f);
        Assert.True(worldActions.SeedRect.X >= worldActions.RenameRect.Right);
        Assert.True(worldActions.DeleteRect.X >= worldActions.SeedRect.Right);
    }

    [Fact]
    public void SettingsSliderMath_ClampsSnapsAndGuardsInvalidInputs()
    {
        Assert.Equal(0f, SettingsSliderMath.NormalizedProgress(float.NaN, 0f, 1f));
        Assert.Equal(0f, SettingsSliderMath.NormalizedProgress(0.5f, 1f, 1f));
        Assert.Equal(0.5f, SettingsSliderMath.NormalizedProgress(0.5f, 0f, 1f), 3);

        Assert.Equal(0f, SettingsSliderMath.ValueFromDragX(100f, 0f, 150f, 0f, 1f, 0.05f));
        Assert.Equal(0f, SettingsSliderMath.ValueFromDragX(100f, 200f, 50f, 0f, 1f, 0.05f));
        Assert.Equal(1f, SettingsSliderMath.ValueFromDragX(100f, 200f, 350f, 0f, 1f, 0.05f));
        Assert.Equal(0.5f, SettingsSliderMath.ValueFromDragX(100f, 200f, 200f, 0f, 1f, 0.05f), 3);
        Assert.Equal(128f, SettingsSliderMath.ValueFromDragX(0f, 255f, 128f, 0f, 255f, 1f), 1);
    }

    [Fact]
    public void MobileMenuLayout_ComputeCreationLayout_KeepsTargetsAbove44sInsideSafeArea()
    {
        var safe = new RectF(96f, 32.4f, 2208f, 1015.2f);

        CreationScreenLayout world = MobileMenuLayout.ComputeCreationLayout(safe, 1080f, 1f, isWorldCreation: true);
        Assert.Equal(3, world.OptionButtons.Count);
        Assert.True(world.BackButtonRect.Height >= 44f);
        Assert.True(world.CreateButtonRect.Height >= 44f);
        Assert.True(world.NameButtonRect.Height >= 44f);
        Assert.True(world.RandomButtonRect.Height >= 44f);
        Assert.True(world.BackButtonRect.Y >= world.OptionButtons[0].Bottom);

        CreationScreenLayout character = MobileMenuLayout.ComputeCreationLayout(safe, 1080f, 1f, isWorldCreation: false);
        Assert.Equal(4, character.OptionButtons.Count);
        Assert.True(character.SlidersAreaRect.Height >= 60f);
        Assert.True(character.BackButtonRect.Y >= character.SlidersAreaRect.Bottom);
    }
}
