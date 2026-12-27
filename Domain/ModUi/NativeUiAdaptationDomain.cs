#nullable enable
using System;
using System.Collections.Generic;

namespace tModMobile.Domain.ModUi;

public enum UiGestureAction
{
    None = 0,
    RightClick = 1,
    RightClickHold = 2,
    QuickMoveShift = 3,
    FavoriteAlt = 4,
    QuickTrashCtrl = 5,
    DropHeldItem = 6,
    EscapeBack = 7
}

public static class NativeUiScaleMath
{
    public const float MinUiScale = 0.5f;
    public const float MaxUiScale = 2.0f;
    public const float MinHudScale = 0.35f;
    public const float MaxHudScale = 2.5f;
    public const float ReferenceUiScale = 1.45f;
    public const float MainMenuReferenceHeight = 900f;
    public const float MobileMenuReferenceHeight = 640f;
    public const float MinVirtualUiWidth = 600f;
    public const float MinVirtualUiHeight = 450f;
    public const float MinMenuVirtualWidth = 800f;
    public const float MinMenuVirtualHeight = 540f;

    public static float ComputeMainMenuUiScale(int screenW, int screenH, float wantedScale, bool dontScaleMainMenuUp)
    {
        if (dontScaleMainMenuUp || screenH <= 0)
            return 1f;

        float wanted = float.IsFinite(wantedScale) && wantedScale > 0.1f ? wantedScale : 1f;
        float mobileFloor = screenH / MobileMenuReferenceHeight;
        float target = MathF.Max(wanted, mobileFloor);
        float maxAllowed = screenW > 0
            ? Math.Clamp(MathF.Min(screenW / MinMenuVirtualWidth, screenH / MinMenuVirtualHeight), 1.0f, MaxUiScale)
            : MaxUiScale;
        return Math.Clamp(target, MinUiScale, maxAllowed);
    }

    public static float ComputeMainMenuUiScale(int screenH, bool dontScaleMainMenuUp) =>
        ComputeMainMenuUiScale(0, screenH, 1f, dontScaleMainMenuUp);

    public static float ResolveTargetUiScale(
        bool isGameMenu,
        bool dontScaleMainMenuUp,
        float wantedScale,
        int screenW,
        int screenH) =>
        isGameMenu
            ? ComputeMainMenuUiScale(screenW, screenH, wantedScale, dontScaleMainMenuUp)
            : ComputeAllowedUiScale(wantedScale, screenW, screenH);

    public static float ComputeAllowedUiScale(float wantedScale, int screenW, int screenH)
    {
        float wanted = float.IsFinite(wantedScale) ? wantedScale : 1f;
        if (screenW <= 0 || screenH <= 0)
            return Math.Clamp(wanted, MinUiScale, MaxUiScale);

        float maxAllowed = Math.Clamp(
            MathF.Min(screenW / MinVirtualUiWidth, screenH / MinVirtualUiHeight),
            1.0f,
            MaxUiScale);
        return Math.Clamp(wanted, MinUiScale, maxAllowed);
    }

    public static float ComputeUnifiedModScale(float responsiveScale, float mainUiScale)
    {
        float r = float.IsFinite(responsiveScale) && responsiveScale > 0.1f ? responsiveScale : 1f;
        float u = float.IsFinite(mainUiScale) && mainUiScale > 0.1f
            ? Math.Clamp(mainUiScale, MinUiScale, MaxUiScale)
            : 1f;
        return Math.Clamp(r * (u / ReferenceUiScale), 0.5f, 1.55f);
    }

    public static float ComputeUnifiedHudScale(float responsiveScale, float mainUiScale, float controlsScale)
    {
        float r = float.IsFinite(responsiveScale) && responsiveScale > 0.1f ? responsiveScale : 1f;
        float c = float.IsFinite(controlsScale) ? Math.Clamp(controlsScale, 0.75f, 1.75f) : 1f;
        return Math.Clamp(r * c, MinHudScale, MaxHudScale);
    }
}

public readonly record struct ResolutionMode(int Width, int Height);

public static class DisplayResolutionCatalog
{
    private static readonly float[] AspectScales = { 1.0f, 0.90f, 0.80f, 0.75f, 0.6667f };
    private static readonly ResolutionMode[] StandardModes =
    {
        new(1280, 720),
        new(1600, 900),
        new(1920, 1080)
    };

    public static List<ResolutionMode> BuildModes(
        int nativeW,
        int nativeH,
        int minW,
        int minH,
        int maxW,
        int maxH,
        IReadOnlyList<ResolutionMode> existing,
        int maxCount = 99)
    {
        int safeMaxCount = Math.Max(1, maxCount);
        var set = new HashSet<ResolutionMode>();

        void TryAdd(int w, int h)
        {
            if (w >= minW && w <= maxW && h >= minH && h <= maxH)
                set.Add(new ResolutionMode(w, h));
        }

        if (existing != null)
        {
            for (int i = 0; i < existing.Count; i++)
                TryAdd(existing[i].Width, existing[i].Height);
        }

        if ((existing == null || existing.Count <= 1) && nativeW >= minW && nativeH >= minH)
        {
            TryAdd(nativeW, nativeH);

            for (int i = 0; i < AspectScales.Length; i++)
            {
                float s = AspectScales[i];
                int w = ((int)MathF.Round(nativeW * s / 2f)) * 2;
                int h = ((int)MathF.Round(nativeH * s / 2f)) * 2;
                if (w >= minW && h >= minH)
                    TryAdd(Math.Clamp(w, minW, maxW), Math.Clamp(h, minH, maxH));
            }

            for (int i = 0; i < StandardModes.Length; i++)
            {
                ResolutionMode std = StandardModes[i];
                if (std.Width <= nativeW && std.Height <= nativeH)
                    TryAdd(std.Width, std.Height);
            }
        }

        var result = new List<ResolutionMode>(set);
        result.Sort((a, b) =>
        {
            int cmp = a.Width.CompareTo(b.Width);
            return cmp != 0 ? cmp : a.Height.CompareTo(b.Height);
        });

        if (result.Count > safeMaxCount)
            result.RemoveRange(safeMaxCount, result.Count - safeMaxCount);

        return result;
    }
}

public readonly record struct NativePanelLayoutSpec(
    float WidthPercent,
    float MaxWidthPx,
    float MaxTopPx,
    float MaxHeightInsetPx,
    bool WidenScrollbars,
    bool EnlargeBottomButtons);

public static class NativeUiPanelLayoutPolicy
{
    public static NativePanelLayoutSpec ResolveForState(string stateTypeName) => stateTypeName switch
    {
        "UICharacterSelect" or "UIWorldSelect" => new(0.80f, 960f, 56f, 112f, true, false),
        "UIModConfig" or "UIModConfigList" => new(0.82f, 980f, 58f, 116f, true, true),
        "UICharacterCreation" or "UIWorldCreation" => new(0.80f, 920f, 56f, 112f, true, false),
        _ => new(0.80f, 960f, 60f, 120f, true, false)
    };

    public static (float TopInsetPx, float TotalHeightInsetPx) ComputeCenteredVerticalInsets(
        float minMarginPx,
        float safeTopPx,
        float safeBottomPx)
    {
        float min = float.IsFinite(minMarginPx) && minMarginPx > 0f ? minMarginPx : 0f;
        float top = float.IsFinite(safeTopPx) && safeTopPx > 0f ? safeTopPx : 0f;
        float bottom = float.IsFinite(safeBottomPx) && safeBottomPx > 0f ? safeBottomPx : 0f;
        float margin = MathF.Max(min, MathF.Max(top, bottom));
        return (margin, margin * 2f);
    }

    public static bool IsCenteredModalCandidate(
        bool isKnownState,
        float hAlign,
        float vAlign,
        float maxWidthPx,
        float widthPx,
        float widthPercent,
        float heightPercent)
    {
        if (!float.IsFinite(hAlign) || !float.IsFinite(vAlign))
            return false;

        if (hAlign <= 0.15f || hAlign >= 0.85f)
            return false;

        if ((vAlign <= 0.15f || vAlign >= 0.85f) && heightPercent < 0.5f)
            return false;

        if (MathF.Abs(hAlign - 0.5f) >= 0.05f)
            return false;

        if (isKnownState)
            return true;

        float maxW = float.IsFinite(maxWidthPx) ? maxWidthPx : 0f;
        float wPx = float.IsFinite(widthPx) ? widthPx : 0f;
        float wPct = float.IsFinite(widthPercent) ? widthPercent : 0f;
        return maxW >= 400f || wPx >= 360f || wPct >= 0.5f;
    }
}

public sealed class InventoryScrollAccumulator
{
    public const float PixelsPerWheelNotch = 36f;

    private float _accumPx;

    public int Accumulate(float deltaY)
    {
        if (!float.IsFinite(deltaY) || MathF.Abs(deltaY) < 0.001f)
            return 0;

        _accumPx += deltaY;
        int notches = (int)(_accumPx / PixelsPerWheelNotch);
        if (notches == 0)
            return 0;

        _accumPx -= notches * PixelsPerWheelNotch;
        return notches * 120;
    }

    public void Reset() => _accumPx = 0f;
}
