#nullable enable
using System;
using System.Collections.Generic;
using tModMobile.Domain.Input;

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
    public const float MainMenuLogoScaleMultiplier = 0.75f;

    public static float ScaleMainMenuLogo(float rawLogoScale, bool modEnabled)
    {
        if (!modEnabled || !float.IsFinite(rawLogoScale))
            return rawLogoScale;

        return rawLogoScale * MainMenuLogoScaleMultiplier;
    }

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
    bool EnlargeBottomButtons,
    float HeightScale = 0.85f);

public static class NativeUiPanelLayoutPolicy
{
    public static NativePanelLayoutSpec ResolveForState(string stateTypeName) => stateTypeName switch
    {
        "UICharacterSelect" or "UIWorldSelect" => new(0.68f, 816f, 56f, 112f, true, false, 0.85f),
        "UIModConfig" or "UIModConfigList" => new(0.70f, 833f, 58f, 116f, true, true, 0.85f),
        "UICharacterCreation" or "UIWorldCreation" => new(0.68f, 782f, 56f, 112f, true, false, 0.85f),
        _ => new(0.68f, 816f, 60f, 120f, true, false, 0.85f)
    };

    public static float ComputeVisualCenterTopOffset(
        float currentTopPx,
        float visualTop,
        float visualBottom,
        float screenHeightUi,
        float safeTopUi,
        float safeBottomUi,
        float minEdgeMarginUi = 8f)
    {
        if (!float.IsFinite(currentTopPx) ||
            !float.IsFinite(visualTop) ||
            !float.IsFinite(visualBottom) ||
            !float.IsFinite(screenHeightUi) ||
            !float.IsFinite(safeTopUi) ||
            !float.IsFinite(safeBottomUi) ||
            !float.IsFinite(minEdgeMarginUi) ||
            screenHeightUi <= 1f ||
            visualBottom <= visualTop)
        {
            return 0f;
        }

        float sTop = safeTopUi > 0f ? safeTopUi : 0f;
        float sBot = safeBottomUi > 0f ? safeBottomUi : 0f;
        float edge = minEdgeMarginUi > 0f ? minEdgeMarginUi : 0f;
        float usableTop = sTop + edge;
        float usableBottom = MathF.Max(usableTop + 1f, screenHeightUi - sBot - edge);
        float delta = ((usableTop + usableBottom) * 0.5f) - ((visualTop + visualBottom) * 0.5f);
        if (visualBottom - visualTop <= usableBottom - usableTop)
            delta = Math.Clamp(delta, usableTop - visualTop, usableBottom - visualBottom);

        return currentTopPx + delta;
    }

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

        if (MathF.Abs(hAlign - 0.5f) >= 0.05f)
            return false;

        if (isKnownState)
            return true;

        float maxW = float.IsFinite(maxWidthPx) ? maxWidthPx : 0f;
        float wPx = float.IsFinite(widthPx) ? widthPx : 0f;
        float wPct = float.IsFinite(widthPercent) ? widthPercent : 0f;
        return maxW >= 360f || wPx >= 340f || wPct >= 0.45f;
    }
}

public static class UiViewportFitMath
{
    public static float ComputeFitScale(
        float contentWidthUi,
        float contentHeightUi,
        float safeWidthPx,
        float safeHeightPx,
        float currentUiScale,
        float minUiScale = NativeUiScaleMath.MinUiScale,
        float maxUiScale = NativeUiScaleMath.MaxUiScale,
        float fillRatioW = 0.94f,
        float fillRatioH = 0.90f)
    {
        float cur = float.IsFinite(currentUiScale) && currentUiScale > 0.05f ? currentUiScale : 1f;
        float minS = float.IsFinite(minUiScale) && minUiScale > 0.05f ? minUiScale : NativeUiScaleMath.MinUiScale;
        float maxS = float.IsFinite(maxUiScale) && maxUiScale >= minS ? maxUiScale : NativeUiScaleMath.MaxUiScale;

        if (!float.IsFinite(contentWidthUi) || !float.IsFinite(contentHeightUi) ||
            !float.IsFinite(safeWidthPx) || !float.IsFinite(safeHeightPx) ||
            contentWidthUi <= 1f || contentHeightUi <= 1f ||
            safeWidthPx <= 1f || safeHeightPx <= 1f)
        {
            return Math.Clamp(cur, minS, maxS);
        }

        float targetW = safeWidthPx * Math.Clamp(fillRatioW, 0.2f, 1.0f);
        float targetH = safeHeightPx * Math.Clamp(fillRatioH, 0.2f, 1.0f);
        float fitW = targetW / contentWidthUi;
        float fitH = targetH / contentHeightUi;
        float fit = MathF.Min(cur, MathF.Min(fitW, fitH));
        return Math.Clamp(fit, minS, maxS);
    }
}

public readonly record struct HorizontalSlot(float Left, float Width);

public readonly record struct HorizontalRowResolution(bool Changed, HorizontalSlot[] Slots);

public static class UiSiblingOverlapMath
{
    public static HorizontalRowResolution ResolveHorizontalRow(
        IReadOnlyList<HorizontalSlot> items,
        float parentInnerWidth,
        float gapPx = 6f)
    {
        int n = items?.Count ?? 0;
        if (n <= 0 || !float.IsFinite(parentInnerWidth) || parentInnerWidth <= 1f)
            return new HorizontalRowResolution(false, Array.Empty<HorizontalSlot>());

        var order = new int[n];
        for (int i = 0; i < n; i++)
            order[i] = i;

        Array.Sort(order, (a, b) =>
        {
            int cmp = items![a].Left.CompareTo(items[b].Left);
            return cmp != 0 ? cmp : a.CompareTo(b);
        });

        bool needsResolve = false;
        for (int k = 0; k < n; k++)
        {
            HorizontalSlot curr = items![order[k]];
            float currW = MathF.Max(0f, curr.Width);
            if (curr.Left < -1f || curr.Left + currW > parentInnerWidth + 1f)
            {
                needsResolve = true;
                break;
            }
            if (k > 0)
            {
                HorizontalSlot prev = items[order[k - 1]];
                if (prev.Left + MathF.Max(0f, prev.Width) > curr.Left + 1f)
                {
                    needsResolve = true;
                    break;
                }
            }
        }

        if (!needsResolve)
        {
            var unchanged = new HorizontalSlot[n];
            for (int i = 0; i < n; i++)
                unchanged[i] = items![i];
            return new HorizontalRowResolution(false, unchanged);
        }

        float gap = float.IsFinite(gapPx) && gapPx >= 0f ? gapPx : 0f;
        float maxGapSum = parentInnerWidth * 0.25f;
        if (gap * (n - 1) > maxGapSum)
            gap = maxGapSum / (n - 1);

        float usableW = MathF.Max(n, parentInnerWidth - gap * (n - 1));
        float totalDesired = 0f;
        for (int k = 0; k < n; k++)
        {
            float w = items![order[k]].Width;
            totalDesired += float.IsFinite(w) && w > 1f ? w : 1f;
        }

        float minSlotW = MathF.Min(24f, usableW / n);
        var widths = new float[n];
        float sumW = 0f;
        for (int k = 0; k < n; k++)
        {
            float desired = items![order[k]].Width;
            float w = MathF.Max(minSlotW, usableW * ((float.IsFinite(desired) && desired > 1f ? desired : 1f) / totalDesired));
            widths[k] = w;
            sumW += w;
        }

        if (sumW > usableW + 0.01f && sumW > 0f)
        {
            float norm = usableW / sumW;
            for (int k = 0; k < n; k++)
                widths[k] *= norm;
        }

        var result = new HorizontalSlot[n];
        float cursor = 0f;
        for (int k = 0; k < n; k++)
        {
            int origIdx = order[k];
            result[origIdx] = new HorizontalSlot(cursor, widths[k]);
            cursor += widths[k] + gap;
        }

        return new HorizontalRowResolution(true, result);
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

public readonly record struct MainMenuFooterLayout(
    RectF ThemeRect,
    float ThemeScale,
    float ThemeMaxWidth,
    RectF SwitchVersionRect,
    float SwitchVersionScale,
    RectF NewsRect,
    float NewsScale,
    float NewsBottomOffset);

public static class MainMenuFooterLayoutMath
{
    public static MainMenuFooterLayout Compute(
        float screenW,
        float screenH,
        float leftBlockWidth,
        float themeRawW,
        float themeRawH,
        float switchRawW,
        float switchRawH,
        float newsRawW,
        float newsRawH)
    {
        static float PositiveOr(float value, float fallback) =>
            float.IsFinite(value) && value > 0f ? value : fallback;

        float sw = PositiveOr(screenW, 800f);
        float sh = PositiveOr(screenH, 600f);
        float leftW = float.IsFinite(leftBlockWidth) && leftBlockWidth > 0f ? MathF.Min(leftBlockWidth, sw * 0.48f) : 0f;
        float tRawW = PositiveOr(themeRawW, 200f);
        float tRawH = PositiveOr(themeRawH, 24f);
        float sRawW = PositiveOr(switchRawW, 200f);
        float sRawH = PositiveOr(switchRawH, 24f);
        float nRawW = PositiveOr(newsRawW, 200f);
        float nRawH = PositiveOr(newsRawH, 24f);

        float maxRightW = MathF.Max(110f, MathF.Min(sw * 0.34f, MathF.Max(140f, (sw - leftW - 36f) * 0.44f)));
        float switchScale = Math.Clamp(MathF.Min(0.85f, maxRightW / MathF.Max(1f, sRawW)), 0.45f, 0.85f);
        float newsScale = Math.Clamp(MathF.Min(0.85f, maxRightW / MathF.Max(1f, nRawW)), 0.45f, 0.85f);

        float switchW = sRawW * switchScale;
        float switchH = sRawH * switchScale;
        var switchRect = new RectF(
            MathF.Max(0f, sw - 10f - switchW),
            MathF.Max(0f, sh - 2f - switchH),
            switchW,
            switchH);

        float newsBottomOffset = switchH + 8f;
        float newsW = nRawW * newsScale;
        float newsH = nRawH * newsScale;
        var newsRect = new RectF(
            MathF.Max(0f, sw - 10f - newsW),
            MathF.Max(0f, sh - newsBottomOffset - newsH),
            newsW,
            newsH);

        float slotLeft = leftW + 16f;
        float slotRight = switchRect.X - 16f;
        float availW = slotRight - slotLeft;

        float themeScale;
        float themeMaxW;
        float themeW;
        float themeH;
        float themeX;
        float themeY;

        if (availW >= 180f)
        {
            themeScale = Math.Clamp(MathF.Min(0.88f, availW / MathF.Max(1f, tRawW)), 0.50f, 0.88f);
            themeMaxW = availW;
            themeW = MathF.Min(availW, tRawW * themeScale);
            themeH = tRawH * themeScale;
            float centeredX = (sw - themeW) * 0.5f;
            themeX = (centeredX >= slotLeft && centeredX + themeW <= slotRight)
                ? centeredX
                : slotLeft + (availW - themeW) * 0.5f;
            themeY = MathF.Max(0f, sh - 2f - themeH);
        }
        else
        {
            float availNarrow = MathF.Max(120f, sw - 32f);
            themeScale = Math.Clamp(MathF.Min(0.82f, availNarrow / MathF.Max(1f, tRawW)), 0.45f, 0.82f);
            themeMaxW = availNarrow;
            themeW = MathF.Min(availNarrow, tRawW * themeScale);
            themeH = tRawH * themeScale;
            themeX = (sw - themeW) * 0.5f;
            themeY = MathF.Max(0f, MathF.Min(newsRect.Y, sh - 56f) - themeH - 6f);
        }

        return new MainMenuFooterLayout(
            new RectF(themeX, themeY, themeW, themeH),
            themeScale,
            themeMaxW,
            switchRect,
            switchScale,
            newsRect,
            newsScale,
            newsBottomOffset);
    }
}
