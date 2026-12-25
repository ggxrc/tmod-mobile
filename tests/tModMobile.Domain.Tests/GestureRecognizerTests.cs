using System.Collections.Generic;
using tModMobile.Domain.Input;
using Xunit;

namespace tModMobile.Domain.Tests;

public class GestureRecognizerTests
{
    [Fact]
    public void DetectsTap_AndDoubleTap_WithinWindow()
    {
        var recognizer = new GestureRecognizer();
        var pos = new PointF(500f, 500f);

        recognizer.Update(new RawTouchEvent(1, TouchPhase.Down, 0.2f, 0.4f, 1f, 100), pos, TouchLayer.World, 1f, 450, out _);
        Assert.True(recognizer.Update(new RawTouchEvent(1, TouchPhase.Up, 0.2f, 0.4f, 0f, 180), pos, TouchLayer.World, 1f, 450, out GestureEvent first));
        Assert.Equal(GestureKind.Tap, first.Kind);

        recognizer.Update(new RawTouchEvent(1, TouchPhase.Down, 0.2f, 0.4f, 1f, 300), pos, TouchLayer.World, 1f, 450, out _);
        Assert.True(recognizer.Update(new RawTouchEvent(1, TouchPhase.Up, 0.2f, 0.4f, 0f, 360), pos, TouchLayer.World, 1f, 450, out GestureEvent second));
        Assert.Equal(GestureKind.DoubleTap, second.Kind);
    }

    [Fact]
    public void DoubleTap_DoesNotTrigger_AfterWindowExpires()
    {
        var recognizer = new GestureRecognizer();
        var pos = new PointF(500f, 500f);

        recognizer.Update(new RawTouchEvent(1, TouchPhase.Down, 0.2f, 0.4f, 1f, 100), pos, TouchLayer.World, 1f, 450, out _);
        recognizer.Update(new RawTouchEvent(1, TouchPhase.Up, 0.2f, 0.4f, 0f, 150), pos, TouchLayer.World, 1f, 450, out _);

        recognizer.Update(new RawTouchEvent(1, TouchPhase.Down, 0.2f, 0.4f, 1f, 600), pos, TouchLayer.World, 1f, 450, out _);
        Assert.True(recognizer.Update(new RawTouchEvent(1, TouchPhase.Up, 0.2f, 0.4f, 0f, 650), pos, TouchLayer.World, 1f, 450, out GestureEvent second));
        Assert.Equal(GestureKind.Tap, second.Kind);
    }

    [Fact]
    public void CheckLongPresses_FiresWithoutMove_AndSuppressesUpTap()
    {
        var recognizer = new GestureRecognizer();
        var output = new List<GestureEvent>();
        var pos = new PointF(300f, 300f);

        recognizer.Update(new RawTouchEvent(7, TouchPhase.Down, 0.1f, 0.2f, 1f, 1000), pos, TouchLayer.World, 1f, 450, out _);
        recognizer.CheckLongPresses(1400, 1f, 450, output);
        Assert.Empty(output);

        recognizer.CheckLongPresses(1460, 1f, 450, output);
        Assert.Single(output);
        Assert.Equal(GestureKind.LongPressStart, output[0].Kind);
        Assert.Equal(7, output[0].FingerId);

        output.Clear();
        recognizer.CheckLongPresses(1600, 1f, 450, output);
        Assert.Empty(output);

        Assert.False(recognizer.Update(new RawTouchEvent(7, TouchPhase.Up, 0.1f, 0.2f, 0f, 1700), pos, TouchLayer.World, 1f, 450, out _));
    }

    [Fact]
    public void DetectsDragStart_AndDragMove_UsingResponsiveScale()
    {
        var recognizer = new GestureRecognizer();
        recognizer.Update(new RawTouchEvent(1, TouchPhase.Down, 0.5f, 0.5f, 1f, 0), new PointF(100f, 100f), TouchLayer.World, 2f, 450, out _);

        // At scale 2f, drag threshold is 28px. 20px must not start drag.
        Assert.False(recognizer.Update(new RawTouchEvent(1, TouchPhase.Move, 0.51f, 0.5f, 1f, 16), new PointF(120f, 100f), TouchLayer.World, 2f, 450, out _));

        // 30px triggers DragStart.
        Assert.True(recognizer.Update(new RawTouchEvent(1, TouchPhase.Move, 0.52f, 0.5f, 1f, 32), new PointF(130f, 100f), TouchLayer.World, 2f, 450, out GestureEvent start));
        Assert.Equal(GestureKind.DragStart, start.Kind);

        // Subsequent move triggers DragMove.
        Assert.True(recognizer.Update(new RawTouchEvent(1, TouchPhase.Move, 0.54f, 0.5f, 1f, 48), new PointF(150f, 100f), TouchLayer.World, 2f, 450, out GestureEvent move));
        Assert.Equal(GestureKind.DragMove, move.Kind);
        Assert.Equal(20f, move.Delta.X, 3);
    }

    [Fact]
    public void ComputePinchDelta_InitializesDeltaAndResetsWhenCountChanges()
    {
        var recognizer = new GestureRecognizer();
        var oneFinger = new[]
        {
            new ActiveFinger(1, TouchLayer.World, new PointF(100f, 100f), new PointF(100f, 100f), default, 0, 0)
        };
        Assert.Equal(0f, recognizer.ComputePinchDelta(oneFinger, 1f));

        var twoStart = new[]
        {
            new ActiveFinger(1, TouchLayer.World, new PointF(100f, 100f), new PointF(100f, 100f), default, 0, 0),
            new ActiveFinger(2, TouchLayer.World, new PointF(200f, 100f), new PointF(200f, 100f), default, 0, 0)
        };
        Assert.Equal(0f, recognizer.ComputePinchDelta(twoStart, 1f));

        var twoSpread = new[]
        {
            new ActiveFinger(1, TouchLayer.World, new PointF(100f, 100f), new PointF(100f, 100f), default, 0, 0),
            new ActiveFinger(2, TouchLayer.World, new PointF(200f, 100f), new PointF(250f, 100f), default, 0, 0)
        };
        Assert.Equal(50f, recognizer.ComputePinchDelta(twoSpread, 1f), 3);

        // Dropping back to 1 finger resets baseline.
        Assert.Equal(0f, recognizer.ComputePinchDelta(oneFinger, 1f));
        Assert.Equal(0f, recognizer.ComputePinchDelta(twoSpread, 1f));
    }

    [Fact]
    public void ComputePinchDelta_IgnoresMixedWorldAndMapFingers()
    {
        var recognizer = new GestureRecognizer();
        var mixedStart = new[]
        {
            new ActiveFinger(1, TouchLayer.World, new PointF(100f, 100f), new PointF(100f, 100f), default, 0, 0),
            new ActiveFinger(2, TouchLayer.Map, new PointF(200f, 100f), new PointF(200f, 100f), default, 0, 0)
        };
        var mixedSpread = new[]
        {
            new ActiveFinger(1, TouchLayer.World, new PointF(100f, 100f), new PointF(100f, 100f), default, 0, 0),
            new ActiveFinger(2, TouchLayer.Map, new PointF(200f, 100f), new PointF(280f, 100f), default, 0, 0)
        };

        Assert.Equal(0f, recognizer.ComputePinchDelta(mixedStart, 1f, TouchLayer.World));
        Assert.Equal(0f, recognizer.ComputePinchDelta(mixedSpread, 1f, TouchLayer.World));
        Assert.Equal(0f, recognizer.ComputePinchDelta(mixedStart, 1f, TouchLayer.Map));
        Assert.Equal(0f, recognizer.ComputePinchDelta(mixedSpread, 1f, TouchLayer.Map));
    }

    [Fact]
    public void ComputePinchDelta_IsolatesMapPinchFromWorldFingers_AndResetsBaselineOnLayerSwitch()
    {
        var recognizer = new GestureRecognizer();
        var worldStart = new[]
        {
            new ActiveFinger(1, TouchLayer.World, new PointF(100f, 100f), new PointF(100f, 100f), default, 0, 0),
            new ActiveFinger(2, TouchLayer.World, new PointF(200f, 100f), new PointF(200f, 100f), default, 0, 0)
        };
        var worldSpread = new[]
        {
            new ActiveFinger(1, TouchLayer.World, new PointF(100f, 100f), new PointF(100f, 100f), default, 0, 0),
            new ActiveFinger(2, TouchLayer.World, new PointF(200f, 100f), new PointF(250f, 100f), default, 0, 0)
        };
        Assert.Equal(0f, recognizer.ComputePinchDelta(worldStart, 1f, TouchLayer.World));
        Assert.Equal(50f, recognizer.ComputePinchDelta(worldSpread, 1f, TouchLayer.World), 3);

        var bothStart = new[]
        {
            new ActiveFinger(1, TouchLayer.World, new PointF(100f, 100f), new PointF(100f, 100f), default, 0, 0),
            new ActiveFinger(2, TouchLayer.World, new PointF(200f, 100f), new PointF(250f, 100f), default, 0, 0),
            new ActiveFinger(3, TouchLayer.Map, new PointF(400f, 400f), new PointF(400f, 400f), default, 0, 0),
            new ActiveFinger(4, TouchLayer.Map, new PointF(600f, 400f), new PointF(600f, 400f), default, 0, 0)
        };
        var bothMapSpread = new[]
        {
            new ActiveFinger(1, TouchLayer.World, new PointF(100f, 100f), new PointF(100f, 100f), default, 0, 0),
            new ActiveFinger(2, TouchLayer.World, new PointF(200f, 100f), new PointF(350f, 100f), default, 0, 0),
            new ActiveFinger(3, TouchLayer.Map, new PointF(400f, 400f), new PointF(400f, 400f), default, 0, 0),
            new ActiveFinger(4, TouchLayer.Map, new PointF(600f, 400f), new PointF(640f, 400f), default, 0, 0)
        };
        var bothWorldSpread = new[]
        {
            new ActiveFinger(1, TouchLayer.World, new PointF(100f, 100f), new PointF(100f, 100f), default, 0, 0),
            new ActiveFinger(2, TouchLayer.World, new PointF(200f, 100f), new PointF(370f, 100f), default, 0, 0),
            new ActiveFinger(3, TouchLayer.Map, new PointF(400f, 400f), new PointF(400f, 400f), default, 0, 0),
            new ActiveFinger(4, TouchLayer.Map, new PointF(600f, 400f), new PointF(640f, 400f), default, 0, 0)
        };

        // First Map query initializes Map baseline without disturbing World's 150px baseline.
        Assert.Equal(0f, recognizer.ComputePinchDelta(bothStart, 1f, TouchLayer.Map));
        // Map delta ignores World fingers moving simultaneously from 150px to 250px.
        Assert.Equal(40f, recognizer.ComputePinchDelta(bothMapSpread, 1f, TouchLayer.Map), 3);

        // Querying World preserves World's 150px baseline across the Map queries (250 - 150 = 100).
        Assert.Equal(100f, recognizer.ComputePinchDelta(bothMapSpread, 1f, TouchLayer.World), 3);
        Assert.Equal(20f, recognizer.ComputePinchDelta(bothWorldSpread, 1f, TouchLayer.World), 3);

        // Cancel clears only that layer's pinch baseline.
        recognizer.Update(new RawTouchEvent(1, TouchPhase.Cancel, 0f, 0f, 0f, 50), new PointF(100f, 100f), TouchLayer.World, 1f, 450, out _);
        Assert.Equal(0f, recognizer.ComputePinchDelta(bothWorldSpread, 1f, TouchLayer.World));
    }

    [Fact]
    public void InputIntentEmpty_DoesNotSelectHotbarSlotZero()
    {
        InputIntent empty = InputIntent.Empty;
        Assert.Equal(-1, empty.SelectedHotbarSlot);
        Assert.Equal(0f, empty.MoveX);
        Assert.Equal(0f, empty.MoveY);
        Assert.False(empty.JumpHeld);
        Assert.False(empty.UseItemHeld);
        Assert.False(empty.AutoSwingPulse);
    }
}
