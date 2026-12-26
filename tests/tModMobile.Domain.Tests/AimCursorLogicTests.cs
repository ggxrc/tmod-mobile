using System;
using tModMobile.Domain.Hud;
using tModMobile.Domain.Input;
using Xunit;

namespace tModMobile.Domain.Tests;

public class AimCursorLogicTests
{
    [Fact]
    public void PrecisionTile_ScalesWithStickMagnitude_AndSnapsToolsOnly()
    {
        var player = new PointF(100f, 100f);

        AimCursorResolution toolHalf = AimCursorLogic.ResolveStickTarget(player, new PointF(0.5f, 0f), AimCursorMode.PrecisionTile, isTool: true, toolMaxDist: 192f);
        AimCursorResolution toolFull = AimCursorLogic.ResolveStickTarget(player, new PointF(1.0f, 0f), AimCursorMode.PrecisionTile, isTool: true, toolMaxDist: 192f);
        Assert.True(toolHalf.IsTileSnapped);
        Assert.True(toolFull.IsTileSnapped);
        Assert.True(toolFull.WorldTarget.X > toolHalf.WorldTarget.X);
        Assert.Equal(8f, MathF.Floor(toolFull.WorldTarget.X) % 16f, 1);
        Assert.Equal(8f, MathF.Floor(toolFull.WorldTarget.Y) % 16f, 1);

        AimCursorResolution weapon = AimCursorLogic.ResolveStickTarget(player, new PointF(0.75f, 0.25f), AimCursorMode.PrecisionTile, isTool: false);
        Assert.False(weapon.IsTileSnapped);
        Assert.True(weapon.WorldTarget.X > player.X);
        Assert.True(weapon.WorldTarget.Y > player.Y);
    }

    [Fact]
    public void QuickAim_ClampsRange_OnStickAndWorldTouch()
    {
        var player = new PointF(200f, 200f);

        AimCursorResolution stickTool = AimCursorLogic.ResolveStickTarget(player, new PointF(1f, 0f), AimCursorMode.QuickAim, isTool: true);
        Assert.False(stickTool.IsTileSnapped);
        Assert.Equal(player.X + AimCursorLogic.QuickToolMaxDist, stickTool.WorldTarget.X, 1);

        AimCursorResolution touchWeapon = AimCursorLogic.ResolveWorldTouchTarget(player, new PointF(900f, 200f), AimCursorMode.QuickAim, isTool: false, new PointF(1f, 0f));
        Assert.Equal(player.X + AimCursorLogic.QuickWeaponMaxDist, touchWeapon.WorldTarget.X, 1);
        Assert.Equal(1f, touchWeapon.Magnitude, 2);

        AimCursorResolution touchTool = AimCursorLogic.ResolveWorldTouchTarget(player, new PointF(200f, 600f), AimCursorMode.QuickAim, isTool: true, new PointF(0f, 1f));
        Assert.Equal(player.Y + AimCursorLogic.QuickToolMaxDist, touchTool.WorldTarget.Y, 1);
    }

    [Fact]
    public void IdleTarget_KeepsStationaryPin_AndFollowsMovementWhenMovingAway()
    {
        var player = new PointF(160f, 160f);
        var pin = new PointF(232f, 168f);

        IdleCursorResolution stationary = AimCursorLogic.ResolveIdleTarget(
            player, new PointF(1f, 0f), 1f, AimCursorMode.PrecisionTile, isTool: true,
            hasPinnedWorld: true, pinnedWorld: pin, movingLeft: false, movingRight: false);
        Assert.True(stationary.KeepPin);
        Assert.Equal(pin.X, stationary.WorldTarget.X, 1);

        IdleCursorResolution movingAway = AimCursorLogic.ResolveIdleTarget(
            player, new PointF(1f, 0f), 1f, AimCursorMode.PrecisionTile, isTool: true,
            hasPinnedWorld: true, pinnedWorld: pin, movingLeft: true, movingRight: false);
        Assert.False(movingAway.KeepPin);
        Assert.Equal(-1f, movingAway.Direction.X, 2);
        Assert.True(movingAway.WorldTarget.X < player.X);
    }
}
