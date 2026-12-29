using tModMobile.Domain.Input;
using Xunit;

namespace tModMobile.Domain.Tests;

public class CoordinateMapperTests
{
    [Theory]
    [InlineData(1600f, 720f)]
    [InlineData(1800f, 810f)]
    [InlineData(2000f, 900f)]
    [InlineData(2200f, 990f)]
    [InlineData(2400f, 1080f)]
    public void ResponsiveScale_AndDpToPx_PreserveRelativeSizeAcrossFiveResolutions(float width, float height)
    {
        float scale = CoordinateMapper.ComputeResponsiveScale(height);
        Assert.Equal(height / 1080f, scale, 4);

        float dpPx = CoordinateMapper.DpToPx(120f, height);
        Assert.Equal(120f / 1080f, dpPx / height, 4);

        RectF safe = CoordinateMapper.ComputeSafeArea(width, height, 4f, 3f);
        Assert.Equal(width * 0.04f, safe.X, 3);
        Assert.Equal(height * 0.03f, safe.Y, 3);
        Assert.Equal(width * 0.92f, safe.Width, 3);
        Assert.Equal(height * 0.94f, safe.Height, 3);
        Assert.Equal(width - (safe.X + safe.Width), safe.X, 3);
        Assert.Equal(height - (safe.Y + safe.Height), safe.Y, 3);

        // Camera-side-only margin leaves zero margin on the system buttons side.
        RectF leftOnly = CoordinateMapper.ComputeSafeArea(width, height, 4f, 3f, CameraCutoutSide.Left);
        Assert.Equal(width * 0.04f, leftOnly.X, 3);
        Assert.Equal(width * 0.96f, leftOnly.Width, 3);
        Assert.Equal(width, leftOnly.X + leftOnly.Width, 3);

        RectF rightOnly = CoordinateMapper.ComputeSafeArea(width, height, 4f, 3f, CameraCutoutSide.Right);
        Assert.Equal(0f, rightOnly.X, 3);
        Assert.Equal(width * 0.96f, rightOnly.Width, 3);

        RectF none = CoordinateMapper.ComputeSafeArea(width, height, 4f, 3f, CameraCutoutSide.None);
        Assert.Equal(0f, none.X, 3);
        Assert.Equal(width, none.Width, 3);

        Assert.Equal(CameraCutoutSide.Right, CoordinateMapper.ResolveCameraCutoutSide(CameraSidePreference.Auto, CameraCutoutSide.Right));
        Assert.Equal(CameraCutoutSide.Left, CoordinateMapper.ResolveCameraCutoutSide(CameraSidePreference.Left, CameraCutoutSide.Right));
        Assert.Equal(CameraCutoutSide.Right, CoordinateMapper.ResolveCameraCutoutSide(CameraSidePreference.Right, CameraCutoutSide.Left));
    }

    [Theory]
    [InlineData(0.75f)]
    [InlineData(1.0f)]
    [InlineData(1.25f)]
    [InlineData(2.0f)]
    public void ScreenToUi_AndUiToScreen_RoundTrip(float uiScale)
    {
        var original = new PointF(1234.5f, 678.25f);
        PointF ui = CoordinateMapper.ScreenToUi(original, uiScale);
        PointF back = CoordinateMapper.UiToScreen(ui, uiScale);

        Assert.Equal(original.X, back.X, 3);
        Assert.Equal(original.Y, back.Y, 3);
    }

    [Theory]
    [InlineData(0.5f, 1f)]
    [InlineData(1.0f, 1f)]
    [InlineData(2.0f, 1f)]
    [InlineData(0.5f, -1f)]
    [InlineData(1.0f, -1f)]
    [InlineData(2.0f, -1f)]
    public void ScreenToWorld_AndWorldToScreen_RoundTrip_WithZoomAndGravity(float zoom, float gravDir)
    {
        var vp = new ViewportSnapshot(2400f, 1080f, 1.25f, zoom, 15000f, 8000f, gravDir);
        var original = new PointF(420f, 310f);

        PointF world = CoordinateMapper.ScreenToWorld(original, vp);
        PointF back = CoordinateMapper.WorldToScreen(world, vp);

        Assert.Equal(original.X, back.X, 3);
        Assert.Equal(original.Y, back.Y, 3);
    }

    [Fact]
    public void ScreenToWorld_FlipsYAroundCenter_WhenGravityInverted()
    {
        var normalVp = new ViewportSnapshot(2400f, 1080f, 1f, 1f, 0f, 0f, 1f);
        var invertedVp = normalVp with { GravDir = -1f };
        var screen = new PointF(1200f, 200f);

        PointF normalWorld = CoordinateMapper.ScreenToWorld(screen, normalVp);
        PointF invertedWorld = CoordinateMapper.ScreenToWorld(screen, invertedVp);

        Assert.Equal(normalWorld.X, invertedWorld.X, 3);
        Assert.Equal(200f, normalWorld.Y, 3);
        Assert.Equal(880f, invertedWorld.Y, 3);
    }

    [Fact]
    public void SanitizesInvalidInputs_AndClampsSafeAreaAndNorm()
    {
        Assert.Equal(1f, CoordinateMapper.ComputeResponsiveScale(float.NaN));
        Assert.Equal(1f, CoordinateMapper.ComputeResponsiveScale(0f));
        Assert.Equal(CoordinateMapper.MinResponsiveScale, CoordinateMapper.ComputeResponsiveScale(100f));
        Assert.Equal(CoordinateMapper.MaxResponsiveScale, CoordinateMapper.ComputeResponsiveScale(5000f));

        PointF normLow = CoordinateMapper.NormToScreen(-0.5f, float.NaN, 2400f, 1080f);
        Assert.Equal(0f, normLow.X);
        Assert.Equal(0f, normLow.Y);

        PointF normHigh = CoordinateMapper.NormToScreen(1.5f, float.PositiveInfinity, 2400f, 1080f);
        Assert.Equal(2400f, normHigh.X);
        Assert.Equal(0f, normHigh.Y);

        RectF clampedLow = CoordinateMapper.ComputeSafeArea(2400f, 1080f, -5f, -10f);
        Assert.Equal(0f, clampedLow.X);
        Assert.Equal(0f, clampedLow.Y);
        Assert.Equal(2400f, clampedLow.Width);
        Assert.Equal(1080f, clampedLow.Height);

        RectF clampedHigh = CoordinateMapper.ComputeSafeArea(2400f, 1080f, 50f, 50f);
        Assert.Equal(2400f * 0.15f, clampedHigh.X, 3);
        Assert.Equal(1080f * 0.15f, clampedHigh.Y, 3);
        Assert.Equal(2400f * 0.70f, clampedHigh.Width, 3);
        Assert.Equal(1080f * 0.70f, clampedHigh.Height, 3);

        var ui = CoordinateMapper.ScreenToUi(new PointF(200f, 100f), 0f);
        Assert.Equal(200f, ui.X);
        Assert.Equal(100f, ui.Y);

        var badZoomVp = new ViewportSnapshot(2400f, 1080f, 1f, -2f, 0f, 0f, 1f);
        var world = CoordinateMapper.ScreenToWorld(new PointF(300f, 400f), badZoomVp);
        Assert.Equal(300f, world.X);
        Assert.Equal(400f, world.Y);
    }

    [Fact]
    public void RectF_Contains_UsesInclusiveLeftTopAndExclusiveRightBottom()
    {
        var rect = new RectF(10f, 20f, 100f, 50f);
        Assert.True(rect.Contains(10f, 20f));
        Assert.True(rect.Contains(109.9f, 69.9f));
        Assert.False(rect.Contains(110f, 20f));
        Assert.False(rect.Contains(10f, 70f));
        Assert.False(rect.Contains(9.9f, 20f));
    }

    [Theory]
    [InlineData(1.0f, 1.0f, 1f)]
    [InlineData(1.25f, 1.5f, -1f)]
    [InlineData(0.75f, 2.0f, -1f)]
    public void NormScreenUiWorld_RoundTripsFourExtremes_WithRenderScaleZoomAndGravity(
        float uiScale,
        float zoom,
        float gravDir)
    {
        // Simulate renderscale (e.g. 1920x864 backbuffer on 2400x1080 surface) without applying UI scale twice.
        float screenW = 1920f;
        float screenH = 864f;
        var vp = new ViewportSnapshot(screenW, screenH, uiScale, zoom, 4200f, 1800f, gravDir);

        PointF[] normExtremes =
        {
            new(0f, 0f),
            new(1f, 0f),
            new(0f, 1f),
            new(1f, 1f)
        };

        foreach (PointF norm in normExtremes)
        {
            PointF screen = CoordinateMapper.NormToScreen(norm.X, norm.Y, screenW, screenH);
            PointF ui = CoordinateMapper.ScreenToUi(screen, uiScale);
            PointF screenFromUi = CoordinateMapper.UiToScreen(ui, uiScale);
            Assert.Equal(screen.X, screenFromUi.X, 2);
            Assert.Equal(screen.Y, screenFromUi.Y, 2);

            PointF world = CoordinateMapper.ScreenToWorld(screenFromUi, vp);
            PointF backToScreen = CoordinateMapper.WorldToScreen(world, vp);
            Assert.Equal(screen.X, backToScreen.X, 2);
            Assert.Equal(screen.Y, backToScreen.Y, 2);
        }
    }
}
