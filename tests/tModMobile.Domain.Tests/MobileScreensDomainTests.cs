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
    public void HighValueTradeGuard_RequiresSecondTapOnlyAboveThreshold()
    {
        var guard = new HighValueTradeGuard { ThresholdCopper = 10000 };
        Assert.False(guard.RequiresSecondTap(slotIndex: 0, priceCopper: 500));
        Assert.True(guard.RequiresSecondTap(slotIndex: 2, priceCopper: 25000));
        Assert.False(guard.RequiresSecondTap(slotIndex: 2, priceCopper: 25000));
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
        Assert.Equal(1f, layout.TextScale, 3);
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
}
