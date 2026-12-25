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
}
