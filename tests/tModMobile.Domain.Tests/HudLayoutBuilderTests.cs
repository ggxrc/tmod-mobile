using System;
using System.Linq;
using tModMobile.Domain.Hud;
using tModMobile.Domain.Input;
using Xunit;

namespace tModMobile.Domain.Tests;

public class HudLayoutBuilderTests
{
    public static TheoryData<float, float> Resolutions => new()
    {
        { 1600f, 720f },
        { 1800f, 810f },
        { 2000f, 900f },
        { 2200f, 990f },
        { 2400f, 1080f }
    };

    private static HudLayout BuildAt(
        float width,
        float height,
        MovementStickMode moveMode = MovementStickMode.Dynamic,
        HotbarOrientation orientation = HotbarOrientation.Horizontal,
        bool hotbarExpanded = true,
        int selectedSlot = 0,
        bool showZoom = false,
        RectF minimap = default)
    {
        var vp = new ViewportSnapshot(width, height, 1f, 1f, 0f, 0f, 1f);
        RectF safe = CoordinateMapper.ComputeSafeArea(width, height, 4f, 3f);
        float scale = CoordinateMapper.ComputeResponsiveScale(height);
        return HudLayoutBuilder.Build(vp, safe, scale, moveMode, orientation, hotbarExpanded, selectedSlot, showZoom, minimap);
    }

    private static void AssertInsideSafe(RectF rect, RectF safe)
    {
        Assert.True(rect.X >= safe.X - 0.01f, $"Left {rect.X} < {safe.X}");
        Assert.True(rect.Y >= safe.Y - 0.01f, $"Top {rect.Y} < {safe.Y}");
        Assert.True(rect.X + rect.Width <= safe.X + safe.Width + 0.01f, $"Right {rect.X + rect.Width} > {safe.X + safe.Width}");
        Assert.True(rect.Y + rect.Height <= safe.Y + safe.Height + 0.01f, $"Bottom {rect.Y + rect.Height} > {safe.Y + safe.Height}");
    }

    private static void AssertCircleInsideSafe(CircleControl c, RectF safe)
    {
        AssertInsideSafe(
            new RectF(c.Center.X - c.HitRadius, c.Center.Y - c.HitRadius, c.HitRadius * 2f, c.HitRadius * 2f),
            safe);
    }

    private static bool CirclesOverlap(CircleControl a, CircleControl b)
    {
        float dx = a.Center.X - b.Center.X;
        float dy = a.Center.Y - b.Center.Y;
        float sum = a.HitRadius + b.HitRadius;
        return dx * dx + dy * dy < sum * sum;
    }

    private static bool CircleRectOverlap(CircleControl c, RectF r)
    {
        float closestX = Math.Clamp(c.Center.X, r.X, r.X + r.Width);
        float closestY = Math.Clamp(c.Center.Y, r.Y, r.Y + r.Height);
        float dx = c.Center.X - closestX;
        float dy = c.Center.Y - closestY;
        return dx * dx + dy * dy < c.HitRadius * c.HitRadius;
    }

    private static bool RectsOverlap(RectF a, RectF b) =>
        a.X < b.X + b.Width && a.X + a.Width > b.X &&
        a.Y < b.Y + b.Height && a.Y + a.Height > b.Y;

    [Theory]
    [MemberData(nameof(Resolutions))]
    public void AllControlsFitSafeArea_AndActionArcHasZeroHitOverlap(float width, float height)
    {
        float s = CoordinateMapper.ComputeResponsiveScale(height);
        var minimap = new RectF(width - 260f * s, 40f * s, 200f * s, 200f * s);
        HudLayout layout = BuildAt(width, height, showZoom: true, minimap: minimap);
        RectF safe = layout.SafeArea;

        AssertCircleInsideSafe(layout.MoveStick, safe);
        AssertCircleInsideSafe(layout.AimStick, safe);
        AssertCircleInsideSafe(layout.Jump, safe);
        AssertCircleInsideSafe(layout.Grapple, safe);
        AssertCircleInsideSafe(layout.Interact, safe);
        AssertCircleInsideSafe(layout.SmartCursor, safe);
        AssertCircleInsideSafe(layout.LockOn, safe);
        AssertInsideSafe(layout.AimModeToggle.HitRect, safe);
        AssertInsideSafe(layout.AutoSwingToggle.HitRect, safe);
        AssertInsideSafe(layout.HotbarCollapseToggle.HitRect, safe);
        foreach (RectControl slot in layout.HotbarSlots)
            AssertInsideSafe(slot.HitRect, safe);
        AssertInsideSafe(layout.QuickHeal.HitRect, safe);
        AssertInsideSafe(layout.QuickMana.HitRect, safe);
        AssertInsideSafe(layout.QuickBuff.HitRect, safe);
        AssertInsideSafe(layout.Mount.HitRect, safe);
        AssertInsideSafe(layout.ZoomIn.HitRect, safe);
        AssertInsideSafe(layout.ZoomOut.HitRect, safe);
        AssertInsideSafe(layout.MapCloseX.HitRect, safe);
        Assert.True(layout.MapCloseX.HitRect.Width >= 44f * s - 0.01f);
        Assert.Equal(safe.X + safe.Width - 48f * s, layout.MapCloseX.VisualRect.X, 2);
        Assert.Equal(safe.Y, layout.MapCloseX.VisualRect.Y, 2);

        // Quick Actions sit 24dp below minimap; Zoom sits 24dp below Quick Actions.
        Assert.Equal(minimap.Y + minimap.Height + 24f * s, layout.QuickHeal.VisualRect.Y, 2);
        Assert.Equal(layout.QuickHeal.VisualRect.Y + layout.QuickHeal.VisualRect.Height + 24f * s, layout.ZoomIn.VisualRect.Y, 2);

        // Pairwise non-overlap across entire Action Arc (6 circles + 2 toggle rects).
        CircleControl[] circles =
        {
            layout.AimStick, layout.Jump, layout.Grapple,
            layout.Interact, layout.SmartCursor, layout.LockOn
        };
        RectF[] toggles = { layout.AimModeToggle.HitRect, layout.AutoSwingToggle.HitRect };

        for (int i = 0; i < circles.Length; i++)
        {
            for (int j = i + 1; j < circles.Length; j++)
                Assert.False(CirclesOverlap(circles[i], circles[j]), $"{circles[i].Id} overlaps {circles[j].Id}");
            foreach (RectF t in toggles)
                Assert.False(CircleRectOverlap(circles[i], t), $"{circles[i].Id} overlaps toggle");
        }
        Assert.False(RectsOverlap(toggles[0], toggles[1]));
    }

    [Theory]
    [InlineData(HotbarOrientation.Horizontal)]
    [InlineData(HotbarOrientation.Vertical)]
    public void HotbarSlots_AreOrderedWith4DpGaps_AndCollapseToSelectedPlusChevron(HotbarOrientation orientation)
    {
        HudLayout expanded = BuildAt(2400f, 1080f, orientation: orientation, hotbarExpanded: true);
        Assert.Equal(10, expanded.HotbarSlots.Length);
        Assert.All(expanded.HotbarSlots, slot => Assert.True(slot.IsVisible));

        for (int i = 0; i < 9; i++)
        {
            RectF a = expanded.HotbarSlots[i].VisualRect;
            RectF b = expanded.HotbarSlots[i + 1].VisualRect;
            if (orientation == HotbarOrientation.Horizontal)
            {
                Assert.Equal(4f, b.X - (a.X + a.Width), 2);
                Assert.Equal(a.Y, b.Y, 2);
            }
            else
            {
                Assert.Equal(4f, b.Y - (a.Y + a.Height), 2);
                Assert.Equal(a.X, b.X, 2);
            }
        }

        HudLayout collapsed = BuildAt(2400f, 1080f, orientation: orientation, hotbarExpanded: false, selectedSlot: 99);
        Assert.Equal(10, collapsed.HotbarSlots.Length);
        Assert.Equal(9, collapsed.SelectedSlot);
        Assert.Equal(1, collapsed.HotbarSlots.Count(s => s.IsVisible));
        Assert.True(collapsed.HotbarSlots[9].IsVisible);
        Assert.True(collapsed.HotbarCollapseToggle.IsVisible);

        // HitTest matches the single visible collapsed slot and chevron (2 visible items total).
        RectF sel = collapsed.HotbarSlots[9].HitRect;
        Assert.Equal(HudControlId.HotbarSlot9, HudLayoutBuilder.HitTestGameplay(collapsed, new PointF(sel.X + 4f, sel.Y + 4f)));
        RectF chev = collapsed.HotbarCollapseToggle.HitRect;
        Assert.Equal(HudControlId.HotbarCollapseToggle, HudLayoutBuilder.HitTestGameplay(collapsed, new PointF(chev.X + 4f, chev.Y + 4f)));
    }

    [Fact]
    public void EmptyMinimap_OptionalZoom_FixedMoveStick_AndInvalidScale_WorkCleanly()
    {
        HudLayout hiddenZoom = BuildAt(2400f, 1080f, moveMode: MovementStickMode.Fixed, showZoom: false, minimap: default);
        Assert.Equal(hiddenZoom.SafeArea.Y + 16f, hiddenZoom.QuickHeal.VisualRect.Y, 2);
        Assert.False(hiddenZoom.ZoomIn.IsVisible);
        Assert.False(hiddenZoom.ZoomOut.IsVisible);

        var zoomPt = new PointF(hiddenZoom.ZoomIn.HitRect.X + 4f, hiddenZoom.ZoomIn.HitRect.Y + 4f);
        Assert.Equal(HudControlId.None, HudLayoutBuilder.HitTestGameplay(hiddenZoom, zoomPt));

        var mapClosePt = new PointF(hiddenZoom.MapCloseX.HitRect.X + 4f, hiddenZoom.MapCloseX.HitRect.Y + 4f);
        Assert.Equal(HudControlId.None, HudLayoutBuilder.HitTestGameplay(hiddenZoom, mapClosePt));

        Assert.Equal(HudControlId.MoveStick, HudLayoutBuilder.HitTestGameplay(hiddenZoom, hiddenZoom.MoveStick.Center));

        var vp = new ViewportSnapshot(2400f, 1080f, 1f, 1f, 0f, 0f, 1f);
        RectF safe = CoordinateMapper.ComputeSafeArea(2400f, 1080f, 4f, 3f);
        HudLayout nanLayout = HudLayoutBuilder.Build(vp, safe, float.NaN, MovementStickMode.Dynamic, HotbarOrientation.Horizontal, true, -3, true, new RectF(0, 0, float.NaN, 50));
        HudLayout zeroLayout = HudLayoutBuilder.Build(vp, safe, 0f, MovementStickMode.Dynamic, HotbarOrientation.Horizontal, true, 0, false, default);
        Assert.Equal(1f, nanLayout.Scale);
        Assert.Equal(1f, zeroLayout.Scale);
        Assert.Equal(0, nanLayout.SelectedSlot);
        Assert.Equal(safe.Y + 16f, nanLayout.QuickHeal.VisualRect.Y, 2);
        Assert.Equal(HudControlId.None, HudLayoutBuilder.HitTestGameplay(nanLayout, new PointF(float.NaN, 10f)));
    }

    [Fact]
    public void HudAtlasMap_HasAllInBoundsSprites_With2PxGutters_AndMonotonicRadials()
    {
        AtlasRect[] all = HudAtlasMap.AllSprites;
        Assert.Equal(HudAtlasMap.ExpectedSpriteCount, all.Length);
        Assert.True(all.Length > 43);
        Assert.Equal(6, HudAtlasMap.Tabs.Length);
        Assert.Equal(8, HudAtlasMap.Actions.Length);
        Assert.Equal(8, HudAtlasMap.HoldRing.Length);

        for (int i = 0; i < all.Length; i++)
        {
            AtlasRect a = all[i];
            Assert.InRange(a.X, 0, HudAtlasMap.AtlasSize - 1);
            Assert.InRange(a.Y, 0, HudAtlasMap.AtlasSize - 1);
            Assert.True(a.Width > 0 && a.X + a.Width <= HudAtlasMap.AtlasSize);
            Assert.True(a.Height > 0 && a.Y + a.Height <= HudAtlasMap.AtlasSize);

            for (int j = i + 1; j < all.Length; j++)
            {
                AtlasRect b = all[j];
                bool sepX = a.X + a.Width + 2 <= b.X || b.X + b.Width + 2 <= a.X;
                bool sepY = a.Y + a.Height + 2 <= b.Y || b.Y + b.Height + 2 <= a.Y;
                Assert.True(sepX || sepY, $"Atlas rects {i} and {j} overlap or violate 2px gutter");
            }
        }

        // Monotonic frame ordering for CooldownRadial_0..7 and clamp behavior.
        Assert.Equal(HudAtlasMap.CooldownRadial_0, HudAtlasMap.GetCooldownRadial(-5));
        Assert.Equal(HudAtlasMap.CooldownRadial_7, HudAtlasMap.GetCooldownRadial(99));
        for (int i = 0; i < 7; i++)
        {
            AtlasRect cur = HudAtlasMap.GetCooldownRadial(i);
            AtlasRect next = HudAtlasMap.GetCooldownRadial(i + 1);
            Assert.Equal(cur.Y, next.Y);
            Assert.True(next.X >= cur.X + cur.Width + 2);
        }
    }

    [Fact]
    public void ComputeNineSlice_PreservesCornerThickness_AndStretchesCenterBand()
    {
        NineSlicePatch[] small = new NineSlicePatch[9];
        NineSlicePatch[] large = new NineSlicePatch[9];

        HudAtlasMap.ComputeNineSlice(HudAtlasMap.Panel, 6, 10, 20, 120, 80, 6, small);
        HudAtlasMap.ComputeNineSlice(HudAtlasMap.Panel, 6, 10, 20, 240, 160, 6, large);

        int[] cornerIndices = { 0, 2, 6, 8 };
        foreach (int idx in cornerIndices)
        {
            Assert.Equal(6, small[idx].DestWidth);
            Assert.Equal(6, small[idx].DestHeight);
            Assert.Equal(6, large[idx].DestWidth);
            Assert.Equal(6, large[idx].DestHeight);
        }

        Assert.Equal(108, small[4].DestWidth);
        Assert.Equal(68, small[4].DestHeight);
        Assert.Equal(228, large[4].DestWidth);
        Assert.Equal(148, large[4].DestHeight);

        for (int row = 0; row < 3; row++)
        {
            int rowW = large[row * 3].DestWidth + large[row * 3 + 1].DestWidth + large[row * 3 + 2].DestWidth;
            Assert.Equal(240, rowW);
        }
        for (int col = 0; col < 3; col++)
        {
            int colH = large[col].DestHeight + large[3 + col].DestHeight + large[6 + col].DestHeight;
            Assert.Equal(160, colH);
        }
    }

    [Fact]
    public void ResolveOrientation_DistinguishesFreshInstallFromLegacyAndExplicitChoices()
    {
        // No config file and no legacy layouts file -> TwoColumns
        Assert.Equal(
            HotbarOrientation.TwoColumns,
            HudLayoutBuilder.ResolveOrientation(
                hasConfigFile: false,
                hasExplicitConfigOrientation: false,
                configOrientation: HotbarOrientation.TwoColumns,
                profileBaseOrientation: null,
                hasLegacyLayoutsFile: false));

        // Legacy config file without HotbarOrientation field (e.g. empty {}) -> Horizontal
        Assert.Equal(
            HotbarOrientation.Horizontal,
            HudLayoutBuilder.ResolveOrientation(
                hasConfigFile: true,
                hasExplicitConfigOrientation: false,
                configOrientation: HotbarOrientation.TwoColumns,
                profileBaseOrientation: null,
                hasLegacyLayoutsFile: false));

        // Legacy layouts file without config file -> Horizontal
        Assert.Equal(
            HotbarOrientation.Horizontal,
            HudLayoutBuilder.ResolveOrientation(
                hasConfigFile: false,
                hasExplicitConfigOrientation: false,
                configOrientation: HotbarOrientation.TwoColumns,
                profileBaseOrientation: null,
                hasLegacyLayoutsFile: true));

        // Explicit Vertical preserved
        Assert.Equal(
            HotbarOrientation.Vertical,
            HudLayoutBuilder.ResolveOrientation(
                hasConfigFile: true,
                hasExplicitConfigOrientation: true,
                configOrientation: HotbarOrientation.Vertical,
                profileBaseOrientation: null,
                hasLegacyLayoutsFile: true));

        // Reopen after saving another option (explicit field persisted) preserves TwoColumns
        Assert.Equal(
            HotbarOrientation.TwoColumns,
            HudLayoutBuilder.ResolveOrientation(
                hasConfigFile: true,
                hasExplicitConfigOrientation: true,
                configOrientation: HotbarOrientation.TwoColumns,
                profileBaseOrientation: null,
                hasLegacyLayoutsFile: false));
    }

    [Fact]
    public void TwoColumnsHotbar_PlacesPairs01AtBottomAnd89AtTop_AndHitTestsAllTenSlots()
    {
        HudLayout layout = BuildAt(2400f, 1080f, orientation: HotbarOrientation.TwoColumns, hotbarExpanded: true);
        Assert.Equal(10, layout.HotbarSlots.Length);
        Assert.Equal(0, HudLayoutBuilder.SlotIndex(0, 0));
        Assert.Equal(1, HudLayoutBuilder.SlotIndex(1, 0));
        Assert.Equal(8, HudLayoutBuilder.SlotIndex(0, 4));
        Assert.Equal(9, HudLayoutBuilder.SlotIndex(1, 4));

        // Pair 8/9 is at top row; pair 0/1 is at bottom row.
        Assert.True(layout.HotbarSlots[8].VisualRect.Y < layout.HotbarSlots[0].VisualRect.Y);
        Assert.True(layout.HotbarSlots[9].VisualRect.Y < layout.HotbarSlots[1].VisualRect.Y);
        Assert.Equal(layout.HotbarSlots[8].VisualRect.Y, layout.HotbarSlots[9].VisualRect.Y, 2);
        Assert.Equal(layout.HotbarSlots[0].VisualRect.Y, layout.HotbarSlots[1].VisualRect.Y, 2);
        Assert.True(layout.HotbarSlots[0].VisualRect.X < layout.HotbarSlots[1].VisualRect.X);
        Assert.True(layout.HotbarSlots[8].VisualRect.X < layout.HotbarSlots[9].VisualRect.X);

        for (int i = 0; i < 10; i++)
        {
            RectF r = layout.HotbarSlots[i].HitRect;
            var center = new PointF(r.X + r.Width * 0.5f, r.Y + r.Height * 0.5f);
            Assert.Equal(HudControlId.HotbarSlot0 + i, HudLayoutBuilder.HitTestGameplay(layout, center));
        }
    }
}
