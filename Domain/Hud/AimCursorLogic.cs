#nullable enable
using System;
using tModMobile.Domain.Input;

namespace tModMobile.Domain.Hud;

public enum AimCursorMode
{
    PrecisionTile = 0,
    QuickAim = 1
}

public readonly record struct AimCursorResolution(
    PointF WorldTarget,
    PointF Direction,
    float Magnitude,
    bool IsTileSnapped);

public readonly record struct IdleCursorResolution(
    PointF WorldTarget,
    PointF Direction,
    bool KeepPin,
    bool IsTileSnapped);

public static class AimCursorLogic
{
    public const float TileSize = 16f;
    public const float QuickToolMaxDist = 112f;
    public const float QuickWeaponMaxDist = 192f;
    public const float QuickMinDist = 20f;
    public const float PrecisionToolMinDist = 16f;
    public const float PrecisionToolDefaultMaxDist = 192f;
    public const float PrecisionWeaponMaxDist = 320f;

    public static PointF SnapToTileCenter(PointF world)
    {
        float x = float.IsFinite(world.X) ? world.X : 0f;
        float y = float.IsFinite(world.Y) ? world.Y : 0f;
        return new PointF(
            MathF.Floor(x / TileSize) * TileSize + TileSize * 0.5f,
            MathF.Floor(y / TileSize) * TileSize + TileSize * 0.5f);
    }

    public static AimCursorResolution ResolveStickTarget(
        PointF playerCenter,
        PointF stickVec,
        AimCursorMode mode,
        bool isTool,
        float toolMaxDist = PrecisionToolDefaultMaxDist)
    {
        float px = SanitizeFinite(playerCenter.X);
        float py = SanitizeFinite(playerCenter.Y);
        float sx = SanitizeFinite(stickVec.X);
        float sy = SanitizeFinite(stickVec.Y);

        float rawLen = MathF.Sqrt(sx * sx + sy * sy);
        if (rawLen <= 0.001f)
            return new AimCursorResolution(new PointF(px, py), new PointF(1f, 0f), 0f, false);

        var dir = new PointF(sx / rawLen, sy / rawLen);
        float mag = Math.Clamp(rawLen, 0f, 1f);

        float dist;
        bool snap = false;
        if (mode == AimCursorMode.QuickAim)
        {
            float max = isTool ? QuickToolMaxDist : QuickWeaponMaxDist;
            dist = QuickMinDist + mag * (max - QuickMinDist);
        }
        else
        {
            float safeToolMax = float.IsFinite(toolMaxDist) ? MathF.Max(160f, toolMaxDist) : PrecisionToolDefaultMaxDist;
            float max = isTool ? safeToolMax : PrecisionWeaponMaxDist;
            dist = PrecisionToolMinDist + mag * (max - PrecisionToolMinDist);
            snap = isTool;
        }

        var world = new PointF(px + dir.X * dist, py + dir.Y * dist);
        if (snap)
            world = SnapToTileCenter(world);

        return new AimCursorResolution(world, dir, mag, snap);
    }

    public static AimCursorResolution ResolveWorldTouchTarget(
        PointF playerCenter,
        PointF rawWorld,
        AimCursorMode mode,
        bool isTool,
        PointF fallbackDir)
    {
        float px = SanitizeFinite(playerCenter.X);
        float py = SanitizeFinite(playerCenter.Y);
        float wx = SanitizeFinite(rawWorld.X);
        float wy = SanitizeFinite(rawWorld.Y);

        float dx = wx - px;
        float dy = wy - py;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        PointF dir = dist > 0.001f
            ? new PointF(dx / dist, dy / dist)
            : NormalizeOrDefault(fallbackDir, new PointF(1f, 0f));

        if (mode == AimCursorMode.QuickAim)
        {
            float max = isTool ? QuickToolMaxDist : QuickWeaponMaxDist;
            float clampedDist = MathF.Min(dist, max);
            var clampedWorld = new PointF(px + dir.X * clampedDist, py + dir.Y * clampedDist);
            float mag = Math.Clamp(clampedDist / max, 0.15f, 1f);
            return new AimCursorResolution(clampedWorld, dir, mag, false);
        }

        bool snap = isTool;
        var targetWorld = snap ? SnapToTileCenter(new PointF(wx, wy)) : new PointF(wx, wy);
        return new AimCursorResolution(targetWorld, dir, 1f, snap);
    }

    public static IdleCursorResolution ResolveIdleTarget(
        PointF playerCenter,
        PointF lastAimDir,
        float lastAimMag,
        AimCursorMode mode,
        bool isTool,
        bool hasPinnedWorld,
        PointF pinnedWorld,
        bool movingLeft,
        bool movingRight)
    {
        _ = lastAimMag;
        float px = SanitizeFinite(playerCenter.X);
        float py = SanitizeFinite(playerCenter.Y);
        PointF dir = NormalizeOrDefault(lastAimDir, new PointF(1f, 0f));
        bool keepPin = mode == AimCursorMode.PrecisionTile && hasPinnedWorld;

        if (movingLeft || movingRight)
        {
            float moveX = movingLeft ? -1f : 1f;
            if (keepPin)
            {
                float pwx = SanitizeFinite(pinnedWorld.X);
                if ((pwx - px) * moveX < 0f)
                {
                    keepPin = false;
                    dir = new PointF(moveX, 0f);
                }
            }
            else
            {
                dir = new PointF(moveX, 0f);
            }
        }

        if (keepPin)
        {
            var pin = new PointF(SanitizeFinite(pinnedWorld.X), SanitizeFinite(pinnedWorld.Y));
            bool snap = isTool;
            if (snap)
                pin = SnapToTileCenter(pin);
            return new IdleCursorResolution(pin, dir, true, snap);
        }

        float idleDist = mode == AimCursorMode.QuickAim
            ? (isTool ? 72f : 112f)
            : (isTool ? 48f : 120f);
        var world = new PointF(px + dir.X * idleDist, py + dir.Y * idleDist);
        bool snapIdle = mode == AimCursorMode.PrecisionTile && isTool;
        if (snapIdle)
            world = SnapToTileCenter(world);

        return new IdleCursorResolution(world, dir, false, snapIdle);
    }

    private static PointF NormalizeOrDefault(PointF v, PointF fallback)
    {
        float x = SanitizeFinite(v.X);
        float y = SanitizeFinite(v.Y);
        float len = MathF.Sqrt(x * x + y * y);
        return len > 0.001f ? new PointF(x / len, y / len) : fallback;
    }

    private static float SanitizeFinite(float v) => float.IsFinite(v) ? v : 0f;
}
