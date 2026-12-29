using System;

namespace tModMobile.Domain.Input;

public enum CameraCutoutSide
{
    None = 0,
    Left = 1,
    Right = 2,
    Both = 3
}

public enum CameraSidePreference
{
    Auto = 0,
    Left = 1,
    Right = 2
}

public readonly record struct ViewportSnapshot(
    float ScreenWidth,
    float ScreenHeight,
    float MainUiScale,
    float CameraZoom,
    float ScreenPosX,
    float ScreenPosY,
    float GravDir);

public static class CoordinateMapper
{
    public const float ReferenceHeight = 1080f;
    public const float MinResponsiveScale = 0.5f;
    public const float MaxResponsiveScale = 2.5f;
    public const float MaxSafeMarginPercent = 15f;

    public static float ComputeResponsiveScale(float viewportHeight)
    {
        if (!float.IsFinite(viewportHeight) || viewportHeight <= 0f)
            return 1f;

        return Math.Clamp(viewportHeight / ReferenceHeight, MinResponsiveScale, MaxResponsiveScale);
    }

    public static float DpToPx(float dpAt1080p, float viewportHeight)
    {
        if (!float.IsFinite(dpAt1080p))
            return 0f;

        return dpAt1080p * ComputeResponsiveScale(viewportHeight);
    }

    public static CameraCutoutSide ResolveCameraCutoutSide(CameraSidePreference preference, CameraCutoutSide detected) => preference switch
    {
        CameraSidePreference.Left => CameraCutoutSide.Left,
        CameraSidePreference.Right => CameraCutoutSide.Right,
        _ => detected is CameraCutoutSide.Left or CameraCutoutSide.Right ? detected : CameraCutoutSide.Left
    };

    public static RectF ComputeSafeArea(
        float viewportWidth,
        float viewportHeight,
        float marginHorizontalPercent,
        float marginVerticalPercent) =>
        ComputeSafeArea(viewportWidth, viewportHeight, marginHorizontalPercent, marginVerticalPercent, CameraCutoutSide.Both);

    public static RectF ComputeSafeArea(
        float viewportWidth,
        float viewportHeight,
        float marginHorizontalPercent,
        float marginVerticalPercent,
        CameraCutoutSide cutoutSide)
    {
        float w = float.IsFinite(viewportWidth) && viewportWidth > 0f ? viewportWidth : 0f;
        float h = float.IsFinite(viewportHeight) && viewportHeight > 0f ? viewportHeight : 0f;
        float hPct = float.IsFinite(marginHorizontalPercent)
            ? Math.Clamp(marginHorizontalPercent, 0f, MaxSafeMarginPercent)
            : 0f;
        float vPct = float.IsFinite(marginVerticalPercent)
            ? Math.Clamp(marginVerticalPercent, 0f, MaxSafeMarginPercent)
            : 0f;

        float marginX = w * hPct / 100f;
        float marginY = h * vPct / 100f;
        float leftMargin = cutoutSide is CameraCutoutSide.Left or CameraCutoutSide.Both ? marginX : 0f;
        float rightMargin = cutoutSide is CameraCutoutSide.Right or CameraCutoutSide.Both ? marginX : 0f;
        float innerW = MathF.Max(0f, w - leftMargin - rightMargin);
        float innerH = MathF.Max(0f, h - 2f * marginY);

        return new RectF(leftMargin, marginY, innerW, innerH);
    }

    public static PointF NormToScreen(float normX, float normY, float screenWidth, float screenHeight)
    {
        float nx = float.IsFinite(normX) ? Math.Clamp(normX, 0f, 1f) : 0f;
        float ny = float.IsFinite(normY) ? Math.Clamp(normY, 0f, 1f) : 0f;
        float w = float.IsFinite(screenWidth) && screenWidth > 0f ? screenWidth : 0f;
        float h = float.IsFinite(screenHeight) && screenHeight > 0f ? screenHeight : 0f;

        return new PointF(nx * w, ny * h);
    }

    public static PointF ScreenToUi(PointF screen, float mainUiScale)
    {
        float scale = SanitizePositiveScale(mainUiScale);
        return new PointF(SanitizeFinite(screen.X) / scale, SanitizeFinite(screen.Y) / scale);
    }

    public static PointF UiToScreen(PointF ui, float mainUiScale)
    {
        float scale = SanitizePositiveScale(mainUiScale);
        return new PointF(SanitizeFinite(ui.X) * scale, SanitizeFinite(ui.Y) * scale);
    }

    public static PointF ScreenToWorld(PointF screen, ViewportSnapshot vp)
    {
        float zoom = SanitizePositiveScale(vp.CameraZoom);
        float halfW = SanitizeNonNegative(vp.ScreenWidth) * 0.5f;
        float halfH = SanitizeNonNegative(vp.ScreenHeight) * 0.5f;

        float relX = (SanitizeFinite(screen.X) - halfW) / zoom;
        float relY = (SanitizeFinite(screen.Y) - halfH) / zoom;
        if (vp.GravDir < 0f)
            relY = -relY;

        return new PointF(
            SanitizeFinite(vp.ScreenPosX) + halfW + relX,
            SanitizeFinite(vp.ScreenPosY) + halfH + relY);
    }

    public static PointF WorldToScreen(PointF world, ViewportSnapshot vp)
    {
        float zoom = SanitizePositiveScale(vp.CameraZoom);
        float halfW = SanitizeNonNegative(vp.ScreenWidth) * 0.5f;
        float halfH = SanitizeNonNegative(vp.ScreenHeight) * 0.5f;

        float relX = SanitizeFinite(world.X) - (SanitizeFinite(vp.ScreenPosX) + halfW);
        float relY = SanitizeFinite(world.Y) - (SanitizeFinite(vp.ScreenPosY) + halfH);
        if (vp.GravDir < 0f)
            relY = -relY;

        return new PointF(halfW + relX * zoom, halfH + relY * zoom);
    }

    private static float SanitizePositiveScale(float value) =>
        float.IsFinite(value) && value > 0.01f ? value : 1f;

    private static float SanitizeNonNegative(float value) =>
        float.IsFinite(value) && value > 0f ? value : 0f;

    private static float SanitizeFinite(float value) =>
        float.IsFinite(value) ? value : 0f;
}
