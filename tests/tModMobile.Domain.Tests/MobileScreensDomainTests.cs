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
}
