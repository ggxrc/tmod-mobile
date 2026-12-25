using System;

namespace tModMobile.Domain.Hud;

public readonly record struct AtlasRect(int X, int Y, int Width, int Height);

// Coordinates mirror scripts/generate_hud_atlas.py SPRITES (43 entries: 38 base/glyph/radial/pill + 5 white border masks).
public static class HudAtlasMap
{
    public const int AtlasSize = 256;

    // Row y=0 (6)
    public static readonly AtlasRect JoystickBase = new(0, 0, 64, 64);
    public static readonly AtlasRect JoystickThumb = new(66, 0, 32, 32);
    public static readonly AtlasRect JoystickThumbGold = new(100, 0, 32, 32);
    public static readonly AtlasRect CircleBtnBase = new(134, 0, 48, 48);
    public static readonly AtlasRect CircleBtnGoldRing = new(184, 0, 48, 48);
    public static readonly AtlasRect WhitePixel = new(248, 0, 4, 4);

    // Row y=66 (7)
    public static readonly AtlasRect HotbarSlot = new(0, 66, 40, 40);
    public static readonly AtlasRect HotbarSlotGold = new(42, 66, 40, 40);
    public static readonly AtlasRect SmallBtnBase = new(84, 66, 32, 32);
    public static readonly AtlasRect SmallBtnGoldRing = new(118, 66, 32, 32);
    public static readonly AtlasRect CooldownTrack = new(152, 66, 32, 8);
    public static readonly AtlasRect CooldownFill = new(152, 76, 32, 8);
    public static readonly AtlasRect StickCenterCross = new(186, 66, 16, 16);

    // Row y=108 (8)
    public static readonly AtlasRect CooldownRadial_0 = new(0, 108, 16, 16);
    public static readonly AtlasRect CooldownRadial_1 = new(18, 108, 16, 16);
    public static readonly AtlasRect CooldownRadial_2 = new(36, 108, 16, 16);
    public static readonly AtlasRect CooldownRadial_3 = new(54, 108, 16, 16);
    public static readonly AtlasRect CooldownRadial_4 = new(72, 108, 16, 16);
    public static readonly AtlasRect CooldownRadial_5 = new(90, 108, 16, 16);
    public static readonly AtlasRect CooldownRadial_6 = new(108, 108, 16, 16);
    public static readonly AtlasRect CooldownRadial_7 = new(126, 108, 16, 16);

    // Row y=128 (14)
    public static readonly AtlasRect GlyphJump = new(0, 128, 16, 16);
    public static readonly AtlasRect GlyphGrapple = new(18, 128, 16, 16);
    public static readonly AtlasRect GlyphInteract = new(36, 128, 16, 16);
    public static readonly AtlasRect GlyphSmartCursor = new(54, 128, 16, 16);
    public static readonly AtlasRect GlyphLockOn = new(72, 128, 16, 16);
    public static readonly AtlasRect GlyphAimOnly = new(90, 128, 16, 16);
    public static readonly AtlasRect GlyphAimAndUse = new(108, 128, 16, 16);
    public static readonly AtlasRect GlyphAutoSwing = new(126, 128, 16, 16);
    public static readonly AtlasRect GlyphChevron = new(144, 128, 16, 16);
    public static readonly AtlasRect GlyphZoomIn = new(162, 128, 16, 16);
    public static readonly AtlasRect GlyphZoomOut = new(180, 128, 16, 16);
    public static readonly AtlasRect GlyphMapClose = new(198, 128, 16, 16);
    public static readonly AtlasRect GrappleReticle = new(216, 128, 16, 16);
    public static readonly AtlasRect GrapplePreviewDot = new(234, 128, 6, 6);

    // Row y=148 (3)
    public static readonly AtlasRect LockOnReticle = new(0, 148, 32, 32);
    public static readonly AtlasRect BadgePill = new(34, 148, 48, 20);
    public static readonly AtlasRect BadgePillGold = new(84, 148, 48, 20);

    // Row y=184: pure white (#FFFFFF, alpha 255) 1px outer border masks (5)
    public static readonly AtlasRect JoystickBorder = new(0, 184, 64, 64);
    public static readonly AtlasRect CircleBtnBorder = new(66, 184, 48, 48);
    public static readonly AtlasRect HotbarSlotBorder = new(116, 184, 40, 40);
    public static readonly AtlasRect SmallBtnBorder = new(158, 184, 32, 32);
    public static readonly AtlasRect BadgePillBorder = new(192, 184, 48, 20);

    private static readonly AtlasRect[] CooldownRadials =
    {
        CooldownRadial_0,
        CooldownRadial_1,
        CooldownRadial_2,
        CooldownRadial_3,
        CooldownRadial_4,
        CooldownRadial_5,
        CooldownRadial_6,
        CooldownRadial_7
    };

    public static readonly AtlasRect[] AllSprites =
    {
        JoystickBase,
        JoystickThumb,
        JoystickThumbGold,
        CircleBtnBase,
        CircleBtnGoldRing,
        WhitePixel,
        HotbarSlot,
        HotbarSlotGold,
        SmallBtnBase,
        SmallBtnGoldRing,
        CooldownTrack,
        CooldownFill,
        StickCenterCross,
        CooldownRadial_0,
        CooldownRadial_1,
        CooldownRadial_2,
        CooldownRadial_3,
        CooldownRadial_4,
        CooldownRadial_5,
        CooldownRadial_6,
        CooldownRadial_7,
        GlyphJump,
        GlyphGrapple,
        GlyphInteract,
        GlyphSmartCursor,
        GlyphLockOn,
        GlyphAimOnly,
        GlyphAimAndUse,
        GlyphAutoSwing,
        GlyphChevron,
        GlyphZoomIn,
        GlyphZoomOut,
        GlyphMapClose,
        GrappleReticle,
        GrapplePreviewDot,
        LockOnReticle,
        BadgePill,
        BadgePillGold,
        JoystickBorder,
        CircleBtnBorder,
        HotbarSlotBorder,
        SmallBtnBorder,
        BadgePillBorder
    };

    public static AtlasRect GetCooldownRadial(int index) =>
        CooldownRadials[Math.Clamp(index, 0, CooldownRadials.Length - 1)];
}
