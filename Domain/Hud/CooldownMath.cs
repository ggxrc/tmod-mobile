using System;

namespace tModMobile.Domain.Hud;

public readonly record struct CooldownState(
    bool IsActive,
    float Fraction,
    int SecondsRemaining,
    int RadialFrameIndex);

public static class CooldownMath
{
    public static CooldownState Evaluate(int remainingTicks, int baselineTicks)
    {
        if (remainingTicks <= 0)
            return new CooldownState(false, 0f, 0, 0);

        int denom = Math.Max(baselineTicks, remainingTicks);
        float fraction = Math.Clamp((float)remainingTicks / denom, 0f, 1f);
        int seconds = (int)MathF.Ceiling(remainingTicks / 60f);
        int radialIndex = Math.Clamp((int)MathF.Ceiling(fraction * 8f) - 1, 0, 7);

        return new CooldownState(true, fraction, seconds, radialIndex);
    }
}
