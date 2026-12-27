#nullable enable
using System;
using System.Collections.Generic;
using tModMobile.Domain.Input;

namespace tModMobile.Domain.Editor;

public static class VanillaUiLayoutMath
{
    public const float MinVanillaScale = 0.35f;
    public const float MaxVanillaScale = 1.80f;
    public const float VanillaMinimapBasePx = 240f;
    public const float VanillaInfoBaseWidthPx = 260f;
    public const float VanillaInfoBaseHeightPx = 240f;

    public static RectF ComputeMinimapRect(
        VanillaUiElementOverride ov,
        RectF safeArea,
        float uiScale,
        float screenW,
        float screenH)
    {
        float u = SanitizeUiScale(uiScale);
        float scale = Math.Clamp(FiniteOr(ov.Scale, 0.72f), MinVanillaScale, MaxVanillaScale);
        float size = VanillaMinimapBasePx * scale * u;

        float x;
        float y;
        if (!ov.UseCustomPosition)
        {
            x = screenW - (52f + VanillaMinimapBasePx * scale) * u;
            y = 90f * u;
        }
        else
        {
            float cx = safeArea.X + Math.Clamp(FiniteOr(ov.NormalizedX, 0.88f), 0f, 1f) * safeArea.Width;
            float cy = safeArea.Y + Math.Clamp(FiniteOr(ov.NormalizedY, 0.26f), 0f, 1f) * safeArea.Height;
            x = cx - size * 0.5f;
            y = cy - size * 0.5f;
        }

        if (screenW > 0f)
            x = SafeClamp(x, 0f, MathF.Max(0f, screenW - size));
        if (screenH > 0f)
            y = SafeClamp(y, 0f, MathF.Max(0f, screenH - size));

        return new RectF(x, y, size, size);
    }

    public static RectF ComputeInfoAccsRect(
        VanillaUiElementOverride ov,
        RectF safeArea,
        float uiScale,
        float screenW,
        float screenH,
        bool minimapEnabled)
    {
        float u = SanitizeUiScale(uiScale);
        float scale = Math.Clamp(FiniteOr(ov.Scale, 0.90f), MinVanillaScale, MaxVanillaScale);
        float w = VanillaInfoBaseWidthPx * scale * u;
        float h = VanillaInfoBaseHeightPx * scale * u;

        float x;
        float y;
        if (!ov.UseCustomPosition)
        {
            x = screenW - 280f * u;
            y = (minimapEnabled ? 351f : 90f) * u;
        }
        else
        {
            float cx = safeArea.X + Math.Clamp(FiniteOr(ov.NormalizedX, 0.88f), 0f, 1f) * safeArea.Width;
            float cy = safeArea.Y + Math.Clamp(FiniteOr(ov.NormalizedY, 0.56f), 0f, 1f) * safeArea.Height;
            x = cx - w * 0.5f;
            y = cy - h * 0.5f;
        }

        if (screenW > 0f)
            x = SafeClamp(x, 0f, MathF.Max(0f, screenW - w));
        if (screenH > 0f)
            y = SafeClamp(y, 0f, MathF.Max(0f, screenH - h));

        return new RectF(x, y, w, h);
    }

    public static (float NormX, float NormY) ToNormalizedCenter(RectF rect, RectF safeArea)
    {
        if (safeArea.Width <= 0f || safeArea.Height <= 0f)
            return (0.5f, 0.5f);

        PointF center = rect.Center;
        float nx = Math.Clamp((center.X - safeArea.X) / safeArea.Width, 0f, 1f);
        float ny = Math.Clamp((center.Y - safeArea.Y) / safeArea.Height, 0f, 1f);
        return (nx, ny);
    }

    private static float SanitizeUiScale(float uiScale) =>
        float.IsFinite(uiScale) && uiScale > 0.1f ? Math.Clamp(uiScale, 0.5f, 2.0f) : 1f;

    private static float FiniteOr(float value, float fallback) =>
        float.IsFinite(value) ? value : fallback;

    private static float SafeClamp(float value, float min, float max) =>
        min <= max ? Math.Clamp(value, min, max) : min;
}

public readonly record struct KeybindTriggerState(
    bool Current,
    bool Old,
    bool JustPressed,
    bool JustReleased);

public sealed class KeybindTriggerTracker
{
    private readonly HashSet<string> _ownedKeys = new(StringComparer.Ordinal);
    private readonly HashSet<string> _firedThisTick = new(StringComparer.Ordinal);

    public IReadOnlyCollection<string> OwnedKeys => _ownedKeys;

    public void BeginTick() => _firedThisTick.Clear();

    public KeybindTriggerState Fire(string fullKey)
    {
        bool wasOwned = _ownedKeys.Contains(fullKey);
        _ownedKeys.Add(fullKey);
        _firedThisTick.Add(fullKey);
        return new KeybindTriggerState(Current: true, Old: wasOwned, JustPressed: !wasOwned, JustReleased: false);
    }

    public List<string> CollectReleased()
    {
        var released = new List<string>();
        if (_ownedKeys.Count == 0)
            return released;

        foreach (string key in _ownedKeys)
        {
            if (!_firedThisTick.Contains(key))
                released.Add(key);
        }

        for (int i = 0; i < released.Count; i++)
            _ownedKeys.Remove(released[i]);

        return released;
    }

    public List<string> ReleaseAll()
    {
        var released = new List<string>(_ownedKeys);
        _ownedKeys.Clear();
        _firedThisTick.Clear();
        return released;
    }
}
