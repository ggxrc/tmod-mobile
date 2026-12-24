using System;

namespace tModMobile.Domain.Input;

public readonly record struct StickOutput(
    float X,
    float Y,
    float Magnitude,
    bool InDeadzone);

public static class JoystickKinematics
{
    public static StickOutput Evaluate(
        float rawDx,
        float rawDy,
        float maxRadiusPx,
        float deadzoneFraction = 0.15f)
    {
        if (!float.IsFinite(rawDx) || !float.IsFinite(rawDy) ||
            !float.IsFinite(maxRadiusPx) || maxRadiusPx <= 0.001f)
        {
            return new StickOutput(0f, 0f, 0f, true);
        }

        float dz = float.IsFinite(deadzoneFraction) ? Math.Clamp(deadzoneFraction, 0f, 0.9f) : 0f;
        float len = MathF.Sqrt(rawDx * rawDx + rawDy * rawDy);
        float normalizedRadius = len / maxRadiusPx;

        if (len <= 0f || normalizedRadius <= dz)
            return new StickOutput(0f, 0f, 0f, true);

        float scaled = Math.Clamp((normalizedRadius - dz) / (1f - dz), 0f, 1f);
        float dirX = rawDx / len;
        float dirY = rawDy / len;

        return new StickOutput(dirX * scaled, dirY * scaled, scaled, false);
    }
}
