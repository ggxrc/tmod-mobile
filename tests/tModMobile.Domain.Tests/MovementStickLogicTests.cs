using tModMobile.Domain.Hud;
using tModMobile.Domain.Input;
using Xunit;

namespace tModMobile.Domain.Tests;

public class MovementStickLogicTests
{
    [Fact]
    public void DynamicMode_AnchorsAtDownAndResetsOnUp()
    {
        var stick = new MovementStickLogic();
        var fixedCenter = new PointF(200f, 800f);
        var downPos = new PointF(350f, 750f);

        stick.OnDown(downPos, MovementStickMode.Dynamic, fixedCenter);
        Assert.True(stick.IsActive);
        Assert.Equal(downPos, stick.AnchorCenter);

        stick.OnUp();
        Assert.False(stick.IsActive);
        Assert.Equal(default, stick.AnchorCenter);
        Assert.Equal(default, stick.CurrentKnobOffset);
    }

    [Fact]
    public void FixedMode_KeepsConfiguredCenter()
    {
        var stick = new MovementStickLogic();
        var fixedCenter = new PointF(200f, 800f);

        stick.OnDown(new PointF(240f, 780f), MovementStickMode.Fixed, fixedCenter);
        Assert.True(stick.IsActive);
        Assert.Equal(fixedCenter, stick.AnchorCenter);

        stick.OnUp();
        Assert.False(stick.IsActive);
        Assert.Equal(fixedCenter, stick.AnchorCenter);
    }

    [Fact]
    public void Deadzone_AndSwipeUpDownThresholds_ReuseJoystickKinematics()
    {
        var stick = new MovementStickLogic();
        var center = new PointF(200f, 800f);
        stick.OnDown(center, MovementStickMode.Dynamic, center);

        MovementStickOutput insideDz = stick.OnMove(new PointF(214f, 800f), 100f, 100.0);
        Assert.Equal(0f, insideDz.MoveX);
        Assert.Equal(0f, insideDz.MoveY);
        Assert.False(insideDz.MoveLeft);
        Assert.False(insideDz.MoveRight);
        Assert.False(insideDz.SwipeUpJump);
        Assert.False(insideDz.SwipeDownDrop);

        MovementStickOutput up = stick.OnMove(new PointF(200f, 720f), 100f, 116.0);
        Assert.True(up.SwipeUpJump);
        Assert.False(up.SwipeDownDrop);

        MovementStickOutput down = stick.OnMove(new PointF(200f, 890f), 100f, 132.0);
        Assert.True(down.SwipeDownDrop);
        Assert.False(down.SwipeUpJump);
    }

    [Fact]
    public void DoubleTapSameDirectionWithin300ms_EmitsNeutralBreakThenDashPulse()
    {
        var stick = new MovementStickLogic();
        var center = new PointF(200f, 800f);
        stick.OnDown(center, MovementStickMode.Dynamic, center);

        MovementStickOutput firstPush = stick.OnMove(new PointF(290f, 800f), 100f, 100.0);
        Assert.True(firstPush.MoveRight);
        Assert.False(firstPush.InjectNeutralBreak);
        Assert.Equal(0, firstPush.DashPulseDir);

        MovementStickOutput neutral = stick.OnMove(center, 100f, 160.0);
        Assert.False(neutral.MoveRight);
        Assert.Equal(0, neutral.DashPulseDir);

        MovementStickOutput breakTick = stick.OnMove(new PointF(290f, 800f), 100f, 260.0);
        Assert.True(breakTick.InjectNeutralBreak);
        Assert.False(breakTick.MoveRight);
        Assert.False(breakTick.MoveLeft);
        Assert.Equal(0, breakTick.DashPulseDir);

        MovementStickOutput dashTick = stick.OnMove(new PointF(290f, 800f), 100f, 276.0);
        Assert.False(dashTick.InjectNeutralBreak);
        Assert.True(dashTick.MoveRight);
        Assert.Equal(1, dashTick.DashPulseDir);
    }

    [Fact]
    public void DoubleTapLeftWithLiftAndRetap_EmitsNegativeDashPulse()
    {
        var stick = new MovementStickLogic();
        var center = new PointF(200f, 800f);

        stick.OnDown(center, MovementStickMode.Fixed, center);
        stick.OnMove(new PointF(110f, 800f), 100f, 100.0);
        stick.OnUp();

        stick.OnDown(center, MovementStickMode.Fixed, center);
        MovementStickOutput breakTick = stick.OnMove(new PointF(110f, 800f), 100f, 250.0);
        Assert.True(breakTick.InjectNeutralBreak);
        Assert.Equal(0, breakTick.DashPulseDir);

        MovementStickOutput dashTick = stick.OnMove(new PointF(110f, 800f), 100f, 266.0);
        Assert.False(dashTick.InjectNeutralBreak);
        Assert.True(dashTick.MoveLeft);
        Assert.Equal(-1, dashTick.DashPulseDir);
    }

    [Fact]
    public void DoubleTap_Outside300msOrOppositeDirection_DoesNotFireDash()
    {
        var stick = new MovementStickLogic();
        var center = new PointF(200f, 800f);
        stick.OnDown(center, MovementStickMode.Dynamic, center);

        stick.OnMove(new PointF(290f, 800f), 100f, 100.0);
        stick.OnMove(center, 100f, 150.0);
        MovementStickOutput late = stick.OnMove(new PointF(290f, 800f), 100f, 500.0);
        Assert.False(late.InjectNeutralBreak);
        Assert.Equal(0, late.DashPulseDir);

        stick.OnMove(center, 100f, 550.0);
        MovementStickOutput opposite = stick.OnMove(new PointF(110f, 800f), 100f, 650.0);
        Assert.False(opposite.InjectNeutralBreak);
        Assert.Equal(0, opposite.DashPulseDir);
        Assert.True(opposite.MoveLeft);
    }

    [Fact]
    public void OnDown_WhileActive_KeepsExistingAnchorFixedUntilRelease()
    {
        var stick = new MovementStickLogic();
        var fixedCenter = new PointF(200f, 800f);
        var firstDown = new PointF(240f, 760f);
        var movedPos = new PointF(300f, 760f);
        var secondDown = new PointF(500f, 400f);

        stick.OnDown(firstDown, MovementStickMode.Dynamic, fixedCenter);
        stick.OnMove(movedPos, 100f, 100.0);
        PointF knobBefore = stick.CurrentKnobOffset;

        // Second OnDown while held must not jump anchor or reset knob offset
        stick.OnDown(secondDown, MovementStickMode.Dynamic, fixedCenter);
        Assert.True(stick.IsActive);
        Assert.Equal(firstDown, stick.AnchorCenter);
        Assert.Equal(knobBefore, stick.CurrentKnobOffset);

        // After release, re-anchoring at a new touch works normally
        stick.OnUp();
        stick.OnDown(secondDown, MovementStickMode.Dynamic, fixedCenter);
        Assert.True(stick.IsActive);
        Assert.Equal(secondDown, stick.AnchorCenter);
        Assert.Equal(default, stick.CurrentKnobOffset);
    }
}
