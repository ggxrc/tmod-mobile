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

    [Fact]
    public void TryRoute_CapturesTargetOnDown_RetainsAcrossMove_AndConfirmsOnlyOnInternalUp()
    {
        var router = new FingerRouter();
        var bagButton = new RectF(10f, 10f, 60f, 32f);
        TouchTarget HitTest(PointF p) => bagButton.Contains(p.X, p.Y)
            ? new TouchTarget(TouchLayer.Ui, "inv:Craft", Consumed: true)
            : new TouchTarget(TouchLayer.World, "world");

        Assert.True(router.TryRoute(new RawTouchEvent(5, TouchPhase.Down, 0.02f, 0.02f, 1f, 100), new PointF(20f, 20f), HitTest, out ActiveFinger down));
        Assert.Equal("inv:Craft", down.Target.Id);
        Assert.True(down.Target.Consumed);

        Assert.True(router.TryRoute(new RawTouchEvent(5, TouchPhase.Move, 0.5f, 0.5f, 1f, 110), new PointF(500f, 500f), HitTest, out ActiveFinger moved));
        Assert.Equal("inv:Craft", moved.Target.Id);

        Assert.True(router.TryRoute(new RawTouchEvent(5, TouchPhase.Cancel, 0.5f, 0.5f, 0f, 120), new PointF(500f, 500f), HitTest, out ActiveFinger canceled));
        Assert.Equal("inv:Craft", canceled.Target.Id);
        Assert.Empty(router.ActiveFingers);

        Assert.True(router.TryRoute(new RawTouchEvent(6, TouchPhase.Down, 0.02f, 0.02f, 1f, 130), new PointF(25f, 25f), HitTest, out _));
        Assert.True(router.TryRoute(new RawTouchEvent(6, TouchPhase.Up, 0.02f, 0.02f, 0f, 160), new PointF(30f, 25f), HitTest, out ActiveFinger up));
        Assert.Equal("inv:Craft", up.Target.Id);
        Assert.True(HitTest(up.CurrentScreen).Id == up.Target.Id);
    }

    [Fact]
    public void TryRoute_RejectsOrphanMoveUpCancel_AndDuplicateDown()
    {
        var router = new FingerRouter();
        TouchTarget HitTest(PointF p) => new(TouchLayer.World, "world");

        Assert.False(router.TryRoute(new RawTouchEvent(99, TouchPhase.Move, 0.5f, 0.5f, 1f, 10), new PointF(100f, 100f), HitTest, out _));
        Assert.False(router.TryRoute(new RawTouchEvent(99, TouchPhase.Up, 0.5f, 0.5f, 0f, 20), new PointF(100f, 100f), HitTest, out _));
        Assert.False(router.TryRoute(new RawTouchEvent(99, TouchPhase.Cancel, 0.5f, 0.5f, 0f, 30), new PointF(100f, 100f), HitTest, out _));
        Assert.Empty(router.ActiveFingers);

        Assert.True(router.TryRoute(new RawTouchEvent(1, TouchPhase.Down, 0.1f, 0.1f, 1f, 40), new PointF(10f, 10f), _ => new TouchTarget(TouchLayer.Ui, "inv:Inv", Consumed: true), out _));
        Assert.False(router.TryRoute(new RawTouchEvent(1, TouchPhase.Down, 0.8f, 0.8f, 1f, 50), new PointF(900f, 900f), HitTest, out _));
        Assert.Single(router.ActiveFingers);
        Assert.False(router.TryGetPrimaryUnclaimedFinger(out _));

        router.CancelAll();
        Assert.Empty(router.ActiveFingers);
    }
}
