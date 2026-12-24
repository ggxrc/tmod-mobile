using tModMobile.Domain.Input;
using Xunit;

namespace tModMobile.Domain.Tests;

public class FingerRouterTests
{
    [Fact]
    public void Route_LocksOwnerOnDown_AndRetainsOwnerOnDragOut()
    {
        var router = new FingerRouter();
        var hudBox = new RectF(100f, 100f, 200f, 120f);
        TouchLayer HitTest(PointF p) => hudBox.Contains(p.X, p.Y) ? TouchLayer.Hud : TouchLayer.World;

        TouchLayer downOwner = router.Route(
            new RawTouchEvent(1, TouchPhase.Down, 0.1f, 0.1f, 1f, 100),
            new PointF(150f, 150f),
            HitTest);
        Assert.Equal(TouchLayer.Hud, downOwner);
        Assert.True(router.HasClaimedLayer(TouchLayer.Hud));

        // Drag far outside hudBox: must retain Hud ownership and never leak to World.
        TouchLayer moveOwner = router.Route(
            new RawTouchEvent(1, TouchPhase.Move, 0.8f, 0.8f, 1f, 120),
            new PointF(1800f, 800f),
            HitTest);
        Assert.Equal(TouchLayer.Hud, moveOwner);
        Assert.False(router.TryGetPrimaryUnclaimedFinger(out _));

        TouchLayer upOwner = router.Route(
            new RawTouchEvent(1, TouchPhase.Up, 0.8f, 0.8f, 0f, 150),
            new PointF(1800f, 800f),
            HitTest);
        Assert.Equal(TouchLayer.Hud, upOwner);
        Assert.Empty(router.ActiveFingers);
    }

    [Fact]
    public void Route_MultiFinger_HudFingerDoesNotBlockSecondWorldFinger()
    {
        var router = new FingerRouter();
        var hudBox = new RectF(100f, 100f, 200f, 120f);
        TouchLayer HitTest(PointF p) => hudBox.Contains(p.X, p.Y) ? TouchLayer.Hud : TouchLayer.World;

        router.Route(new RawTouchEvent(10, TouchPhase.Down, 0.1f, 0.1f, 1f, 100), new PointF(150f, 150f), HitTest);
        TouchLayer secondOwner = router.Route(new RawTouchEvent(20, TouchPhase.Down, 0.5f, 0.5f, 1f, 110), new PointF(1200f, 540f), HitTest);

        Assert.Equal(TouchLayer.World, secondOwner);
        Assert.True(router.HasClaimedLayer(TouchLayer.Hud));
        Assert.True(router.TryGetPrimaryUnclaimedFinger(out ActiveFinger primary));
        Assert.Equal(20, primary.FingerId);
        Assert.Equal(TouchLayer.World, primary.Owner);
    }

    [Fact]
    public void TryGetPrimaryUnclaimedFinger_SelectsEarliestUiOrWorldFinger()
    {
        var router = new FingerRouter();
        TouchLayer uiFirst(PointF p) => p.X < 500f ? TouchLayer.Ui : TouchLayer.World;

        router.Route(new RawTouchEvent(2, TouchPhase.Down, 0.1f, 0.1f, 1f, 200), new PointF(200f, 200f), uiFirst);
        router.Route(new RawTouchEvent(3, TouchPhase.Down, 0.6f, 0.5f, 1f, 250), new PointF(1200f, 500f), uiFirst);

        Assert.True(router.TryGetPrimaryUnclaimedFinger(out ActiveFinger primary));
        Assert.Equal(2, primary.FingerId);
        Assert.Equal(TouchLayer.Ui, primary.Owner);

        router.Route(new RawTouchEvent(2, TouchPhase.Cancel, 0.1f, 0.1f, 0f, 260), new PointF(200f, 200f), uiFirst);
        Assert.True(router.TryGetPrimaryUnclaimedFinger(out ActiveFinger nextPrimary));
        Assert.Equal(3, nextPrimary.FingerId);

        router.Reset();
        Assert.Empty(router.ActiveFingers);
    }
}
