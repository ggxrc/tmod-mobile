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
}
