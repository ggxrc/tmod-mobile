using System;
using System.Collections.Generic;
using System.Linq;
using tModMobile.Domain.Editor;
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

        // Unified HUD geometry keeps QuickHeal/Mana/Buff in the left cluster and Zoom in the bottom center strip across all hotbar styles.
        Assert.True(layout.QuickHeal.VisualRect.Y > layout.SafeArea.Y);
        Assert.True(layout.ZoomIn.VisualRect.Y + layout.ZoomIn.VisualRect.Height <= safe.Y + safe.Height + 0.01f);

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
        Assert.True(hiddenZoom.QuickHeal.VisualRect.Y > hiddenZoom.SafeArea.Y);
        Assert.False(hiddenZoom.ZoomIn.IsVisible);
        Assert.False(hiddenZoom.ZoomOut.IsVisible);

        var zoomPt = new PointF(hiddenZoom.ZoomIn.HitRect.X + 4f, hiddenZoom.ZoomIn.HitRect.Y + 4f);
        Assert.Equal(HudControlId.None, HudLayoutBuilder.HitTestGameplay(hiddenZoom, zoomPt));

        var mapClosePt = new PointF(hiddenZoom.MapCloseX.HitRect.X + 4f, hiddenZoom.MapCloseX.HitRect.Y + 4f);
        Assert.NotEqual(HudControlId.MapCloseX, HudLayoutBuilder.HitTestGameplay(hiddenZoom, mapClosePt));

        Assert.Equal(HudControlId.MoveStick, HudLayoutBuilder.HitTestGameplay(hiddenZoom, hiddenZoom.MoveStick.Center));

        var vp = new ViewportSnapshot(2400f, 1080f, 1f, 1f, 0f, 0f, 1f);
        RectF safe = CoordinateMapper.ComputeSafeArea(2400f, 1080f, 4f, 3f);
        HudLayout nanLayout = HudLayoutBuilder.Build(vp, safe, float.NaN, MovementStickMode.Dynamic, HotbarOrientation.Horizontal, true, -3, true, new RectF(0, 0, float.NaN, 50));
        HudLayout zeroLayout = HudLayoutBuilder.Build(vp, safe, 0f, MovementStickMode.Dynamic, HotbarOrientation.Horizontal, true, 0, false, default);
        Assert.Equal(1f, nanLayout.Scale);
        Assert.Equal(1f, zeroLayout.Scale);
        Assert.Equal(0, nanLayout.SelectedSlot);
        Assert.True(nanLayout.QuickHeal.VisualRect.Y > safe.Y);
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
    public void TwoColumnsHotbar_Places1To5LeftAnd6To0Right_TopToBottom_AndHitTestsAllTenSlots()
    {
        HudLayout layout = BuildAt(2400f, 1080f, orientation: HotbarOrientation.TwoColumns, hotbarExpanded: true);
        Assert.Equal(10, layout.HotbarSlots.Length);
        // Left column top-to-bottom: 0,1,2,3,4 (1..5); right column top-to-bottom: 5,6,7,8,9 (6..0).
        Assert.Equal(0, HudLayoutBuilder.SlotIndex(0, 4));
        Assert.Equal(4, HudLayoutBuilder.SlotIndex(0, 0));
        Assert.Equal(5, HudLayoutBuilder.SlotIndex(1, 4));
        Assert.Equal(9, HudLayoutBuilder.SlotIndex(1, 0));

        Assert.True(layout.HotbarSlots[0].VisualRect.Y < layout.HotbarSlots[4].VisualRect.Y);
        Assert.True(layout.HotbarSlots[5].VisualRect.Y < layout.HotbarSlots[9].VisualRect.Y);
        Assert.Equal(layout.HotbarSlots[0].VisualRect.Y, layout.HotbarSlots[5].VisualRect.Y, 2);
        Assert.Equal(layout.HotbarSlots[4].VisualRect.Y, layout.HotbarSlots[9].VisualRect.Y, 2);
        Assert.True(layout.HotbarSlots[0].VisualRect.X < layout.HotbarSlots[5].VisualRect.X);

        for (int i = 0; i < 10; i++)
        {
            RectF r = layout.HotbarSlots[i].HitRect;
            var center = new PointF(r.X + r.Width * 0.5f, r.Y + r.Height * 0.5f);
            Assert.Equal(HudControlId.HotbarSlot0 + i, HudLayoutBuilder.HitTestGameplay(layout, center));
        }

        // Corners move the entire hotbar block together.
        var vp = new ViewportSnapshot(2400f, 1080f, 1f, 1f, 0f, 0f, 1f);
        RectF safe = CoordinateMapper.ComputeSafeArea(2400f, 1080f, 4f, 3f);
        HudLayout tr = HudLayoutBuilder.Build(vp, safe, 1.3f, MovementStickMode.Dynamic, HotbarOrientation.TwoColumns, true, 0, false, default, HotbarCorner.TopRight);
        HudLayout br = HudLayoutBuilder.Build(vp, safe, 1.3f, MovementStickMode.Dynamic, HotbarOrientation.TwoColumns, true, 0, false, default, HotbarCorner.BottomRight);
        Assert.True(HudLayoutBuilder.GetHotbarBounds(tr).X > safe.X + safe.Width * 0.5f);
        Assert.True(HudLayoutBuilder.GetHotbarBounds(br).Y > safe.Y + safe.Height * 0.4f);
        Assert.Equal(HotbarCorner.BottomRight, HudLayoutBuilder.ResolveCornerFromPoint(new PointF(2200f, 900f), safe));
        Assert.Equal(HotbarCorner.TopLeft, HudLayoutBuilder.ResolveCornerFromPoint(new PointF(200f, 150f), safe));
    }

    [Fact]
    public void SwitchingHotbarStyleOrCorner_NeverMovesAnyOtherHudControl()
    {
        var vp = new ViewportSnapshot(2400f, 1080f, 1f, 1f, 0f, 0f, 1f);
        RectF safe = CoordinateMapper.ComputeSafeArea(2400f, 1080f, 4f, 3f, CameraCutoutSide.Left);
        RectF minimap = HudLayoutBuilder.ComputeDefaultMinimapAnchor(safe, 1f);
        HudLayout baseline = HudLayoutBuilder.Build(vp, safe, 1.3f, MovementStickMode.Dynamic, HotbarOrientation.Horizontal, true, 0, true, minimap, HotbarCorner.TopLeft);

        HotbarOrientation[] orientations = { HotbarOrientation.Horizontal, HotbarOrientation.Vertical, HotbarOrientation.TwoColumns };
        HotbarCorner[] corners = { HotbarCorner.TopLeft, HotbarCorner.TopRight, HotbarCorner.BottomLeft, HotbarCorner.BottomRight };

        foreach (HotbarOrientation orientation in orientations)
        {
            foreach (HotbarCorner corner in corners)
            {
                HudLayout other = HudLayoutBuilder.Build(vp, safe, 1.3f, MovementStickMode.Dynamic, orientation, true, 0, true, minimap, corner);
                Assert.Equal(baseline.MoveStick, other.MoveStick);
                Assert.Equal(baseline.AimStick, other.AimStick);
                Assert.Equal(baseline.Jump, other.Jump);
                Assert.Equal(baseline.Grapple, other.Grapple);
                Assert.Equal(baseline.Interact, other.Interact);
                Assert.Equal(baseline.SmartCursor, other.SmartCursor);
                Assert.Equal(baseline.LockOn, other.LockOn);
                Assert.Equal(baseline.UseItem, other.UseItem);
                Assert.Equal(baseline.AimModeToggle, other.AimModeToggle);
                Assert.Equal(baseline.AutoSwingToggle, other.AutoSwingToggle);
                Assert.Equal(baseline.QuickHeal, other.QuickHeal);
                Assert.Equal(baseline.QuickMana, other.QuickMana);
                Assert.Equal(baseline.QuickBuff, other.QuickBuff);
                Assert.Equal(baseline.Mount, other.Mount);
                Assert.Equal(baseline.ZoomIn, other.ZoomIn);
                Assert.Equal(baseline.ZoomOut, other.ZoomOut);
                Assert.Equal(baseline.Backpack, other.Backpack);
                Assert.Equal(baseline.Pause, other.Pause);
                Assert.Equal(baseline.Chat, other.Chat);
                Assert.Equal(baseline.MoveDynamicZone, other.MoveDynamicZone);
            }
        }
    }

    [Fact]
    public void SlotIndex_Produces50UniqueIndices_AndFirst10CoincideWithTwoColumnsHotbar()
    {
        var seen = new HashSet<int>();
        var vp = new ViewportSnapshot(2400f, 1080f, 1f, 1f, 0f, 0f, 1f);
        RectF safe = CoordinateMapper.ComputeSafeArea(2400f, 1080f, 4f, 3f);
        float s = CoordinateMapper.ComputeResponsiveScale(1080f);
        float h = s * 1.30f;

        GridMetrics grid = HudLayoutBuilder.ComputeGridMetrics(vp, safe, h);
        HudLayout hud = HudLayoutBuilder.Build(vp, safe, h, MovementStickMode.Dynamic, HotbarOrientation.TwoColumns, true, 0, false, default);

        for (int col = 0; col < 10; col++)
        {
            for (int row = 0; row < 5; row++)
            {
                int idx = HudLayoutBuilder.SlotIndex(col, row);
                Assert.InRange(idx, 0, 49);
                Assert.True(seen.Add(idx), $"Duplicate slot index {idx}");

                if (col < 2)
                {
                    float gx = grid.OriginX + col * grid.Pitch;
                    float gy = grid.OriginY + (4 - row) * grid.Pitch;
                    RectF slotRect = hud.HotbarSlots[idx].VisualRect;
                    Assert.Equal(gx, slotRect.X, 2);
                    Assert.Equal(gy, slotRect.Y, 2);
                    Assert.Equal(grid.CellSize, slotRect.Width, 2);
                    Assert.Equal(grid.CellSize, slotRect.Height, 2);
                }
            }
        }

        Assert.Equal(50, seen.Count);
    }

    [Fact]
    public void ResolutionMarginScaleOrientationMatrix_RespectsTactileMinimumAndSafeArea()
    {
        float[] margins = { 0f, 4f, 15f };
        float[] vMargins = { 0f, 3f, 15f };
        float[] factors = { 0.75f, 1.30f, 1.75f };
        HotbarOrientation[] orientations = { HotbarOrientation.Horizontal, HotbarOrientation.Vertical, HotbarOrientation.TwoColumns };

        RectF default1080 = CoordinateMapper.ComputeSafeArea(2400f, 1080f, 4f, 3f);
        Assert.Equal(96f, default1080.X, 2);
        Assert.Equal(32.4f, default1080.Y, 2);
        Assert.Equal(2208f, default1080.Width, 2);
        Assert.Equal(1015.2f, default1080.Height, 2);

        foreach (object[] res in Resolutions)
        {
            float width = (float)res[0];
            float height = (float)res[1];
            float s = CoordinateMapper.ComputeResponsiveScale(height);
            float minTactile = MathF.Ceiling(44f * s);

            for (int m = 0; m < margins.Length; m++)
            {
                RectF safe = CoordinateMapper.ComputeSafeArea(width, height, margins[m], vMargins[m]);
                foreach (float factor in factors)
                {
                    float h = s * factor;
                    foreach (HotbarOrientation orientation in orientations)
                    {
                        var vp = new ViewportSnapshot(width, height, 1f, 1f, 0f, 0f, 1f);
                        HudLayout layout = HudLayoutBuilder.Build(vp, safe, h, MovementStickMode.Fixed, orientation, true, 0, true, default);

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
                        AssertInsideSafe(layout.QuickHeal.HitRect, safe);
                        AssertInsideSafe(layout.QuickMana.HitRect, safe);
                        AssertInsideSafe(layout.QuickBuff.HitRect, safe);
                        AssertInsideSafe(layout.Mount.HitRect, safe);
                        AssertInsideSafe(layout.ZoomIn.HitRect, safe);
                        AssertInsideSafe(layout.ZoomOut.HitRect, safe);
                        AssertInsideSafe(layout.Backpack.HitRect, safe);
                        AssertInsideSafe(layout.Pause.HitRect, safe);
                        AssertInsideSafe(layout.Chat.HitRect, safe);
                        foreach (RectControl slot in layout.HotbarSlots)
                        {
                            AssertInsideSafe(slot.HitRect, safe);
                            Assert.True(slot.HitRect.Width >= minTactile - 0.01f);
                            Assert.True(slot.HitRect.Height >= minTactile - 0.01f);
                        }

                        Assert.True(layout.Jump.HitRadius * 2f >= minTactile - 0.01f);
                        Assert.True(layout.SmartCursor.HitRadius * 2f >= minTactile - 0.01f);
                        Assert.True(layout.LockOn.HitRadius * 2f >= minTactile - 0.01f);
                        Assert.True(layout.HotbarCollapseToggle.HitRect.Width >= minTactile - 0.01f);
                        Assert.True(layout.HotbarCollapseToggle.HitRect.Height >= minTactile - 0.01f);

                        if (orientation == HotbarOrientation.TwoColumns)
                        {
                            var profile = new LayoutProfile { ShowCycleProfileButton = false };
                            AppliedHudLayout applied = ProfileLayoutApplier.Apply(layout, profile, safe, h);
                            Assert.Empty(ProfileLayoutApplier.FindConflicts(applied));
                        }
                    }
                }
            }
        }
    }

    [Fact]
    public void ProfileLayoutApplier_SanitizesNonFinite_ClampsSafeArea_AndDetectsConflicts()
    {
        HudLayout baseLayout = BuildAt(2400f, 1080f, orientation: HotbarOrientation.TwoColumns);
        RectF safe = baseLayout.SafeArea;

        var profile = new LayoutProfile { ShowCycleProfileButton = false };
        ControlLayoutOverride jumpOv = profile.GetOrCreateOverride(HudControlId.Jump);
        jumpOv.OffsetX = float.NaN;
        jumpOv.OffsetY = -10000f;
        jumpOv.Scale = float.PositiveInfinity;
        jumpOv.Opacity = float.NegativeInfinity;

        AppliedHudLayout applied = ProfileLayoutApplier.Apply(baseLayout, profile, safe, 1f);
        AssertCircleInsideSafe(applied.Layout.Jump, safe);
        Assert.InRange(applied.OpacityMultipliers[HudControlId.Jump], 0.1f, 1.0f);

        // Move Jump directly onto AimStick to verify conflict detection.
        jumpOv.OffsetX = applied.Layout.AimStick.Center.X - baseLayout.Jump.Center.X;
        jumpOv.OffsetY = applied.Layout.AimStick.Center.Y - baseLayout.Jump.Center.Y;
        jumpOv.Scale = 1f;
        AppliedHudLayout colliding = ProfileLayoutApplier.Apply(baseLayout, profile, safe, 1f);
        IReadOnlyList<(HudControlId A, HudControlId B)> conflicts = ProfileLayoutApplier.FindConflicts(colliding);
        Assert.Contains(conflicts, c =>
            (c.A == HudControlId.AimStick && c.B == HudControlId.Jump) ||
            (c.A == HudControlId.Jump && c.B == HudControlId.AimStick));
    }

    [Fact]
    public void LayoutProfile_BaseOrientation_IsOptionalAndTakesPriorityOverLegacyFallback()
    {
        // Legacy profile without BaseOrientation preserves null on deserialize.
        LayoutProfileCollection legacy = LayoutProfileStore.DeserializeOrDefault("{\"activeIndex\":0,\"profiles\":[{\"name\":\"Custom\"}]}");
        Assert.Null(legacy.ActiveProfile.BaseOrientation);

        // Profile with BaseOrientation = TwoColumns resolves before legacy Horizontal fallback.
        Assert.Equal(
            HotbarOrientation.TwoColumns,
            HudLayoutBuilder.ResolveOrientation(
                hasConfigFile: true,
                hasExplicitConfigOrientation: false,
                configOrientation: HotbarOrientation.Horizontal,
                profileBaseOrientation: HotbarOrientation.TwoColumns,
                hasLegacyLayoutsFile: true));
    }

    [Theory]
    [InlineData(HotbarOrientation.Horizontal)]
    [InlineData(HotbarOrientation.Vertical)]
    [InlineData(HotbarOrientation.TwoColumns)]
    public void Hotbar_ConsumesInternalGaps_AndPreservesSelectionOnCollapseAcrossAllOrientations(HotbarOrientation orientation)
    {
        HudLayout expanded = BuildAt(2400f, 1080f, orientation: orientation, hotbarExpanded: true, selectedSlot: 5);
        Assert.Equal(10, expanded.HotbarSlots.Count(s => s.IsVisible));
        Assert.True(expanded.HotbarCollapseToggle.IsVisible);

        // Internal gap between adjacent slot 0 and slot 1 (vertical in Vertical/TwoColumns, horizontal in Horizontal) is consumed.
        RectF s0 = expanded.HotbarSlots[0].HitRect;
        RectF s1 = expanded.HotbarSlots[1].HitRect;
        PointF gapPoint = orientation is HotbarOrientation.Vertical or HotbarOrientation.TwoColumns
            ? new PointF(s0.X + s0.Width * 0.5f, s0.Y + s0.Height + (s1.Y - (s0.Y + s0.Height)) * 0.5f)
            : new PointF(s0.X + s0.Width + (s1.X - (s0.X + s0.Width)) * 0.5f, s0.Y + s0.Height * 0.5f);

        Assert.Equal(HudControlId.None, HudLayoutBuilder.HitTestGameplay(expanded, gapPoint));
        Assert.True(HudLayoutBuilder.IsHotbarInternalGap(expanded, gapPoint));

        // Clicking a slot itself is NOT treated as an internal gap.
        Assert.False(HudLayoutBuilder.IsHotbarInternalGap(expanded, new PointF(s0.X + s0.Width * 0.5f, s0.Y + s0.Height * 0.5f)));

        // Collapsing preserves SelectedSlot and shows only 1 slot + chevron.
        HudLayout collapsed = BuildAt(2400f, 1080f, orientation: orientation, hotbarExpanded: false, selectedSlot: 5);
        Assert.Equal(5, collapsed.SelectedSlot);
        Assert.Equal(1, collapsed.HotbarSlots.Count(s => s.IsVisible));
        Assert.True(collapsed.HotbarSlots[5].IsVisible);
        Assert.True(collapsed.HotbarCollapseToggle.IsVisible);
    }

    [Fact]
    public void TwoColumns_PlacesUseItemBackpackPauseChat_AndLegacyModesHideThem()
    {
        Assert.Equal((int)AimUseMode.ByItemType, (int)AimUseMode.Global);
        Assert.Equal((int)AimUseMode.AimOnly, (int)AimUseMode.AlwaysAimOnly);
        Assert.Equal((int)AimUseMode.AimAndUse, (int)AimUseMode.AlwaysAimAndUse);
        Assert.True(HudControlId.UseItem > HudControlId.CycleProfile);
        Assert.True(HudControlId.Backpack > HudControlId.CycleProfile);
        Assert.True(HudControlId.Pause > HudControlId.CycleProfile);
        Assert.True(HudControlId.Chat > HudControlId.CycleProfile);

        float s = CoordinateMapper.ComputeResponsiveScale(1080f);
        var minimap = new RectF(2400f - 260f * s, 40f * s, 200f * s, 200f * s);
        HudLayout twoCol = BuildAt(2400f, 1080f, orientation: HotbarOrientation.TwoColumns, showZoom: true, minimap: minimap);

        Assert.True(twoCol.UseItem.HitRadius > 0f);
        Assert.True(twoCol.Backpack.IsVisible);
        Assert.True(twoCol.Pause.IsVisible);
        Assert.True(twoCol.Chat.IsVisible);
        AssertCircleInsideSafe(twoCol.UseItem, twoCol.SafeArea);
        AssertInsideSafe(twoCol.Backpack.HitRect, twoCol.SafeArea);
        AssertInsideSafe(twoCol.Pause.HitRect, twoCol.SafeArea);
        AssertInsideSafe(twoCol.Chat.HitRect, twoCol.SafeArea);

        // UseItem sits between Grapple and LockOn in the left column around AimStick.
        Assert.Equal(twoCol.Grapple.Center.X, twoCol.UseItem.Center.X, 1);
        Assert.Equal(twoCol.LockOn.Center.X, twoCol.UseItem.Center.X, 1);
        Assert.True(twoCol.Grapple.Center.Y < twoCol.UseItem.Center.Y);
        Assert.True(twoCol.UseItem.Center.Y < twoCol.LockOn.Center.Y);
        Assert.False(CirclesOverlap(twoCol.UseItem, twoCol.Grapple));
        Assert.False(CirclesOverlap(twoCol.UseItem, twoCol.LockOn));
        Assert.False(CirclesOverlap(twoCol.UseItem, twoCol.AimStick));

        // Backpack and Pause sit to the right of the 2x5 hotbar without overlapping Chat.
        Assert.True(twoCol.Backpack.HitRect.X >= twoCol.HotbarSlots[1].HitRect.X + twoCol.HotbarSlots[1].HitRect.Width - 0.01f);
        Assert.True(twoCol.Pause.HitRect.Y >= twoCol.Backpack.HitRect.Y + twoCol.Backpack.HitRect.Height - 0.01f);
        Assert.False(RectsOverlap(twoCol.Backpack.HitRect, twoCol.Pause.HitRect));
        Assert.False(RectsOverlap(twoCol.Chat.HitRect, minimap));
        Assert.False(RectsOverlap(twoCol.Chat.HitRect, twoCol.ZoomIn.HitRect));

        // HitTestGameplay resolves each new control cleanly.
        Assert.Equal(HudControlId.UseItem, HudLayoutBuilder.HitTestGameplay(twoCol, twoCol.UseItem.Center));
        Assert.Equal(HudControlId.Backpack, HudLayoutBuilder.HitTestGameplay(twoCol, new PointF(twoCol.Backpack.HitRect.X + 4f, twoCol.Backpack.HitRect.Y + 4f)));
        Assert.Equal(HudControlId.Pause, HudLayoutBuilder.HitTestGameplay(twoCol, new PointF(twoCol.Pause.HitRect.X + 4f, twoCol.Pause.HitRect.Y + 4f)));
        Assert.Equal(HudControlId.Chat, HudLayoutBuilder.HitTestGameplay(twoCol, new PointF(twoCol.Chat.HitRect.X + 4f, twoCol.Chat.HitRect.Y + 4f)));

        // All orientations share the exact same unified HUD including UseItem, Backpack, Pause, and Chat.
        HudLayout horiz = BuildAt(2400f, 1080f, orientation: HotbarOrientation.Horizontal, minimap: minimap);
        Assert.True(horiz.Backpack.IsVisible);
        Assert.True(horiz.Pause.IsVisible);
        Assert.True(horiz.Chat.IsVisible);
        AssertInsideSafe(horiz.Backpack.HitRect, horiz.SafeArea);
        AssertInsideSafe(horiz.Pause.HitRect, horiz.SafeArea);
        AssertInsideSafe(horiz.Chat.HitRect, horiz.SafeArea);
        Assert.Equal(twoCol.UseItem, horiz.UseItem);
        Assert.Equal(twoCol.Backpack, horiz.Backpack);
        Assert.Equal(twoCol.Pause, horiz.Pause);
        Assert.Equal(twoCol.Chat, horiz.Chat);

        HudLayout vert = BuildAt(2400f, 1080f, orientation: HotbarOrientation.Vertical, minimap: minimap);
        Assert.True(vert.Backpack.IsVisible);
        Assert.True(vert.Pause.IsVisible);
        Assert.True(vert.Chat.IsVisible);
        AssertInsideSafe(vert.Backpack.HitRect, vert.SafeArea);
        AssertInsideSafe(vert.Pause.HitRect, vert.SafeArea);
        AssertInsideSafe(vert.Chat.HitRect, vert.SafeArea);
        Assert.Equal(twoCol.UseItem, vert.UseItem);
        Assert.Equal(twoCol.Backpack, vert.Backpack);
        Assert.Equal(twoCol.Pause, vert.Pause);
        Assert.Equal(twoCol.Chat, vert.Chat);
    }

    [Fact]
    public void Build_AndProfileApply_DoNotThrow_OnDefaultOrTinySafeArea()
    {
        var profile = new LayoutProfile
        {
            Name = "Regression",
            BaseOrientation = HotbarOrientation.TwoColumns,
            CustomButtons =
            {
                new CustomKeybindButtonSpec
                {
                    Id = "custom_1",
                    KeybindName = "TestMod/Ability",
                    Label = "Ab",
                    NormalizedX = 0.5f,
                    NormalizedY = 0.5f,
                    Scale = 1.5f
                }
            }
        };

        var tinyVp = new ViewportSnapshot(80f, 60f, 1f, 1f, 0f, 0f, 1f);
        var tinySafe = new RectF(4f, 4f, 72f, 52f);

        foreach (HotbarOrientation orientation in Enum.GetValues<HotbarOrientation>())
        {
            foreach (bool expanded in new[] { false, true })
            {
                HudLayout defaultLayout = HudLayoutBuilder.Build(
                    default,
                    default,
                    1f,
                    MovementStickMode.Dynamic,
                    orientation,
                    expanded,
                    0,
                    true,
                    default);

                Assert.True(float.IsFinite(defaultLayout.MoveStick.Center.X));
                Assert.True(float.IsFinite(defaultLayout.MoveStick.Center.Y));
                Assert.True(float.IsFinite(defaultLayout.AimStick.Center.X));
                Assert.True(float.IsFinite(defaultLayout.AimStick.Center.Y));

                AppliedHudLayout appliedDefault = ProfileLayoutApplier.Apply(defaultLayout, profile, default, 1f);
                _ = ProfileLayoutApplier.FindConflicts(appliedDefault);

                HudLayout tinyLayout = HudLayoutBuilder.Build(
                    tinyVp,
                    tinySafe,
                    1.5f,
                    MovementStickMode.Dynamic,
                    orientation,
                    expanded,
                    0,
                    true,
                    default);

                Assert.True(float.IsFinite(tinyLayout.MoveStick.Center.X));
                Assert.True(float.IsFinite(tinyLayout.MoveStick.Center.Y));
                Assert.True(float.IsFinite(tinyLayout.AimStick.Center.X));
                Assert.True(float.IsFinite(tinyLayout.AimStick.Center.Y));

                AppliedHudLayout appliedTiny = ProfileLayoutApplier.Apply(tinyLayout, profile, tinySafe, 1.5f);
                _ = ProfileLayoutApplier.FindConflicts(appliedTiny);
            }
        }
    }

    [Fact]
    public void ButtonVisualSizeRatio_IsConstantAcrossResolutionsAndUiScales()
    {
        (float W, float H)[] sizes =
        {
            (1280f, 720f),
            (1600f, 720f),
            (1920f, 1080f),
            (2400f, 1080f),
            (2560f, 1440f)
        };
        float[] uiScales = { 1.0f, 1.52f, 2.0f };
        const float controlsScale = 1.30f;

        float? refMove = null;
        float? refJump = null;
        float? refQuick = null;
        float? refCustom = null;

        var profile = new LayoutProfile
        {
            CustomButtons =
            {
                new CustomKeybindButtonSpec { Id = "c1", NormalizedX = 0.5f, NormalizedY = 0.5f, Scale = 1.0f }
            }
        };

        foreach (var (w, h) in sizes)
        {
            float baseScale = CoordinateMapper.ComputeResponsiveScale(h);
            RectF safe = CoordinateMapper.ComputeSafeArea(w, h, 4f, 3f);
            RectF minimapAnchor = HudLayoutBuilder.ComputeDefaultMinimapAnchor(safe, baseScale);

            foreach (float uiScale in uiScales)
            {
                float hudScale = tModMobile.Domain.ModUi.NativeUiScaleMath.ComputeUnifiedHudScale(baseScale, uiScale, controlsScale);
                var vp = new ViewportSnapshot(w, h, uiScale, 1f, 0f, 0f, 1f);
                HudLayout baseLayout = HudLayoutBuilder.Build(vp, safe, hudScale, MovementStickMode.Dynamic, HotbarOrientation.Horizontal, true, 0, false, minimapAnchor);
                AppliedHudLayout applied = ProfileLayoutApplier.Apply(baseLayout, profile, safe, hudScale);

                float moveRatio = applied.Layout.MoveStick.VisualRadius / h;
                float jumpRatio = applied.Layout.Jump.VisualRadius / h;
                float quickRatio = applied.Layout.QuickHeal.VisualRect.Height / h;
                float customRatio = applied.CustomButtons[0].VisualRect.Height / h;

                refMove ??= moveRatio;
                refJump ??= jumpRatio;
                refQuick ??= quickRatio;
                refCustom ??= customRatio;

                Assert.InRange(MathF.Abs(moveRatio - refMove.Value), 0f, 0.003f);
                Assert.InRange(MathF.Abs(jumpRatio - refJump.Value), 0f, 0.003f);
                Assert.InRange(MathF.Abs(quickRatio - refQuick.Value), 0f, 0.003f);
                Assert.InRange(MathF.Abs(customRatio - refCustom.Value), 0f, 0.003f);
            }
        }
    }

    [Fact]
    public void QuickActions_WithStableDefaultMinimapAnchor_KeepExactPositionBetweenEditorAndGameplay()
    {
        var vp = new ViewportSnapshot(2400f, 1080f, 1.52f, 1f, 0f, 0f, 1f);
        RectF safe = CoordinateMapper.ComputeSafeArea(vp.ScreenWidth, vp.ScreenHeight, 4f, 3f);
        float baseScale = CoordinateMapper.ComputeResponsiveScale(vp.ScreenHeight);
        float hudScale = tModMobile.Domain.ModUi.NativeUiScaleMath.ComputeUnifiedHudScale(baseScale, vp.MainUiScale, 1.30f);
        RectF anchor = HudLayoutBuilder.ComputeDefaultMinimapAnchor(safe, baseScale);

        var profile = new LayoutProfile
        {
            Minimap = new VanillaUiElementOverride { Enabled = false, UseCustomPosition = true, NormalizedX = 0.2f, NormalizedY = 0.3f, Scale = 0.5f }
        };
        profile.GetOrCreateOverride(HudControlId.QuickHeal).OffsetX = -320f;
        profile.GetOrCreateOverride(HudControlId.QuickHeal).OffsetY = 200f;
        profile.GetOrCreateOverride(HudControlId.QuickMana).OffsetX = -260f;
        profile.GetOrCreateOverride(HudControlId.QuickMana).OffsetY = 200f;
        profile.GetOrCreateOverride(HudControlId.QuickBuff).OffsetX = -200f;
        profile.GetOrCreateOverride(HudControlId.QuickBuff).OffsetY = 200f;
        profile.GetOrCreateOverride(HudControlId.Mount).OffsetX = -140f;
        profile.GetOrCreateOverride(HudControlId.Mount).OffsetY = 200f;

        HudLayout editorBase = HudLayoutBuilder.Build(vp, safe, hudScale, MovementStickMode.Dynamic, HotbarOrientation.Horizontal, true, 0, false, anchor);
        AppliedHudLayout editorApplied = ProfileLayoutApplier.Apply(editorBase, profile, safe, hudScale);

        // Even when live minimap is hidden or moved, passing ComputeDefaultMinimapAnchor keeps identical placement.
        var gameplayVp = vp with { MainUiScale = 1.9f };
        float gameplayHudScale = tModMobile.Domain.ModUi.NativeUiScaleMath.ComputeUnifiedHudScale(baseScale, gameplayVp.MainUiScale, 1.30f);
        HudLayout gameplayBase = HudLayoutBuilder.Build(gameplayVp, safe, gameplayHudScale, MovementStickMode.Dynamic, HotbarOrientation.Horizontal, true, 0, false, anchor);
        AppliedHudLayout gameplayApplied = ProfileLayoutApplier.Apply(gameplayBase, profile, safe, gameplayHudScale);

        Assert.Equal(editorApplied.Layout.QuickHeal.VisualRect, gameplayApplied.Layout.QuickHeal.VisualRect);
        Assert.Equal(editorApplied.Layout.QuickMana.VisualRect, gameplayApplied.Layout.QuickMana.VisualRect);
        Assert.Equal(editorApplied.Layout.QuickBuff.VisualRect, gameplayApplied.Layout.QuickBuff.VisualRect);
        Assert.Equal(editorApplied.Layout.Mount.VisualRect, gameplayApplied.Layout.Mount.VisualRect);
    }

    [Fact]
    public void MoveStickActivationArea_MatchesCustomRadius_PrioritizesButtons_AndRespectsLockFlags()
    {
        var vp = new ViewportSnapshot(2400f, 1080f, 1f, 1f, 0f, 0f, 1f);
        RectF safe = CoordinateMapper.ComputeSafeArea(2400f, 1080f, 4f, 3f);
        float s = CoordinateMapper.ComputeResponsiveScale(1080f);
        HudLayout baseLayout = HudLayoutBuilder.Build(vp, safe, s, MovementStickMode.Dynamic, HotbarOrientation.Horizontal, true, 0, false, default);

        var profile = new LayoutProfile { MoveStickActivationScale = 1.50f };
        profile.CustomButtons.Add(new CustomKeybindButtonSpec { Id = "c", NormalizedX = 0.5f, NormalizedY = 0.5f });
        AppliedHudLayout applied = ProfileLayoutApplier.Apply(baseLayout, profile, safe, s);
        HudLayout layout = applied.Layout;

        float aoeR = HudLayoutBuilder.GetEffectiveMoveStickActivationRadius(layout);
        Assert.Equal(layout.MoveStick.HitRadius * 1.50f, aoeR, 2);

        // Inside custom AoE (beyond stick base HitRadius, straight up clear of left/right button columns) hits MoveStick
        var insideAoe = new PointF(layout.MoveStick.Center.X, layout.MoveStick.Center.Y - layout.MoveStick.HitRadius * 1.25f);
        Assert.True(HudLayoutBuilder.IsPointInMoveStickActivationArea(layout, insideAoe));
        Assert.Equal(HudControlId.MoveStick, HudLayoutBuilder.HitTestGameplay(layout, insideAoe));

        // Outside custom AoE returns None (acts as normal world tap)
        var outsideAoe = new PointF(layout.MoveStick.Center.X, layout.MoveStick.Center.Y - aoeR - 24f);
        Assert.False(HudLayoutBuilder.IsPointInMoveStickActivationArea(layout, outsideAoe));
        Assert.Equal(HudControlId.None, HudLayoutBuilder.HitTestGameplay(layout, outsideAoe));

        // Buttons inside AoE still win over MoveStick
        var withBtn = baseLayout with
        {
            Jump = new CircleControl(HudControlId.Jump, insideAoe, 32f, 36f),
            MoveStickActivationRadius = aoeR
        };
        Assert.Equal(HudControlId.Jump, HudLayoutBuilder.HitTestGameplay(withBtn, insideAoe));

        // Lock flags prevent re-claiming an active stick
        Assert.Equal(HudControlId.None, HudLayoutBuilder.HitTestGameplay(layout, insideAoe, allowMoveStick: false));
        Assert.Equal(HudControlId.None, HudLayoutBuilder.HitTestGameplay(layout, layout.AimStick.Center, allowAimStick: false));
    }
}
