using System;

namespace tModMobile.Domain.Hud;

public readonly record struct AtlasRect(int X, int Y, int Width, int Height);

public readonly record struct NineSlicePatch(AtlasRect Source, int DestX, int DestY, int DestWidth, int DestHeight);

// Coordinates mirror scripts/generate_hud_atlas.py SPRITES (64 entries).
public static class HudAtlasMap
{
    public const int AtlasSize = 256;
    public const int ExpectedSpriteCount = 64;

    // Row y=0 (6)
    public static readonly AtlasRect JoystickBase = new(0, 0, 64, 64);
    public static readonly AtlasRect JoystickThumb = new(66, 0, 32, 32);
    public static readonly AtlasRect JoystickThumbGold = new(100, 0, 32, 32);
    public static readonly AtlasRect CircleBtnBase = new(134, 0, 48, 48);
    public static readonly AtlasRect CircleBtnGoldRing = new(184, 0, 48, 48);
    public static readonly AtlasRect WhitePixel = new(248, 0, 4, 4);

    // Row y=66 (8)
    public static readonly AtlasRect HotbarSlot = new(0, 66, 40, 40);
    public static readonly AtlasRect HotbarSlotGold = new(42, 66, 40, 40);
    public static readonly AtlasRect SmallBtnBase = new(84, 66, 32, 32);
    public static readonly AtlasRect SmallBtnGoldRing = new(118, 66, 32, 32);
    public static readonly AtlasRect CooldownTrack = new(152, 66, 32, 8);
    public static readonly AtlasRect CooldownFill = new(152, 76, 32, 8);
    public static readonly AtlasRect StickCenterCross = new(186, 66, 16, 16);
    public static readonly AtlasRect Panel = new(204, 66, 24, 24);

    // Row y=108 (14)
    public static readonly AtlasRect CooldownRadial_0 = new(0, 108, 16, 16);
    public static readonly AtlasRect CooldownRadial_1 = new(18, 108, 16, 16);
    public static readonly AtlasRect CooldownRadial_2 = new(36, 108, 16, 16);
    public static readonly AtlasRect CooldownRadial_3 = new(54, 108, 16, 16);
    public static readonly AtlasRect CooldownRadial_4 = new(72, 108, 16, 16);
    public static readonly AtlasRect CooldownRadial_5 = new(90, 108, 16, 16);
    public static readonly AtlasRect CooldownRadial_6 = new(108, 108, 16, 16);
    public static readonly AtlasRect CooldownRadial_7 = new(126, 108, 16, 16);
    public static readonly AtlasRect Backpack = new(144, 108, 16, 16);
    public static readonly AtlasRect Pause = new(162, 108, 16, 16);
    public static readonly AtlasRect Chat = new(180, 108, 16, 16);
    public static readonly AtlasRect UseItem = new(198, 108, 16, 16);
    public static readonly AtlasRect Star = new(216, 108, 16, 16);
    public static readonly AtlasRect Cursor = new(234, 108, 16, 16);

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

    // Row y=148 (9)
    public static readonly AtlasRect LockOnReticle = new(0, 148, 32, 32);
    public static readonly AtlasRect BadgePill = new(34, 148, 48, 20);
    public static readonly AtlasRect BadgePillGold = new(84, 148, 48, 20);
    public static readonly AtlasRect TabBackpack = new(134, 148, 16, 16);
    public static readonly AtlasRect TabCrafting = new(152, 148, 16, 16);
    public static readonly AtlasRect TabEquipment = new(170, 148, 16, 16);
    public static readonly AtlasRect TabHousing = new(188, 148, 16, 16);
    public static readonly AtlasRect TabBestiary = new(206, 148, 16, 16);
    public static readonly AtlasRect TabDuplication = new(224, 148, 16, 16);

    // Row y=166 (6)
    public static readonly AtlasRect ActionSplit = new(134, 166, 16, 16);
    public static readonly AtlasRect ActionTrash = new(152, 166, 16, 16);
    public static readonly AtlasRect ActionSort = new(170, 166, 16, 16);
    public static readonly AtlasRect ActionQuickStack = new(188, 166, 16, 16);
    public static readonly AtlasRect ActionDepositAll = new(206, 166, 16, 16);
    public static readonly AtlasRect ActionLootAll = new(224, 166, 16, 16);

    // Row y=184: pure white (#FFFFFF, alpha 255) 1px outer border masks (5)
    public static readonly AtlasRect JoystickBorder = new(0, 184, 64, 64);
    public static readonly AtlasRect CircleBtnBorder = new(66, 184, 48, 48);
    public static readonly AtlasRect HotbarSlotBorder = new(116, 184, 40, 40);
    public static readonly AtlasRect SmallBtnBorder = new(158, 184, 32, 32);
    public static readonly AtlasRect BadgePillBorder = new(192, 184, 48, 20);

    // Row y=206 (2)
    public static readonly AtlasRect ActionRestock = new(192, 206, 16, 16);
    public static readonly AtlasRect ActionEdit = new(228, 206, 16, 16);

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

    public static readonly AtlasRect[] HoldRing = CooldownRadials;

    public static readonly AtlasRect[] Tabs =
    {
        TabBackpack,
        TabCrafting,
        TabEquipment,
        TabHousing,
        TabBestiary,
        TabDuplication
    };

    public static readonly AtlasRect[] Actions =
    {
        ActionSplit,
        ActionTrash,
        ActionSort,
        ActionQuickStack,
        ActionDepositAll,
        ActionLootAll,
        ActionRestock,
        ActionEdit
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
        Panel,
        CooldownRadial_0,
        CooldownRadial_1,
        CooldownRadial_2,
        CooldownRadial_3,
        CooldownRadial_4,
        CooldownRadial_5,
        CooldownRadial_6,
        CooldownRadial_7,
        Backpack,
        Pause,
        Chat,
        UseItem,
        Star,
        Cursor,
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
        TabBackpack,
        TabCrafting,
        TabEquipment,
        TabHousing,
        TabBestiary,
        TabDuplication,
        ActionSplit,
        ActionTrash,
        ActionSort,
        ActionQuickStack,
        ActionDepositAll,
        ActionLootAll,
        JoystickBorder,
        CircleBtnBorder,
        HotbarSlotBorder,
        SmallBtnBorder,
        BadgePillBorder,
        ActionRestock,
        ActionEdit
    };

    public static AtlasRect GetCooldownRadial(int index) =>
        CooldownRadials[Math.Clamp(index, 0, CooldownRadials.Length - 1)];

    public static void ComputeNineSlice(
        AtlasRect source,
        int sourceBorder,
        int destX,
        int destY,
        int destWidth,
        int destHeight,
        int destBorder,
        Span<NineSlicePatch> output)
    {
        if (output.Length < 9)
            throw new ArgumentException("Nine-slice output span must have length >= 9.", nameof(output));

        if (destWidth <= 0 || destHeight <= 0 || source.Width <= 0 || source.Height <= 0)
        {
            output.Slice(0, 9).Clear();
            return;
        }

        int sb = Math.Clamp(sourceBorder, 1, Math.Max(1, Math.Min(source.Width, source.Height) / 2));
        int db = Math.Max(1, destBorder);

        int dl0 = Math.Min(db, destWidth / 2);
        int dl2 = Math.Min(db, destWidth - dl0);
        int dl1 = Math.Max(0, destWidth - dl0 - dl2);

        int dt0 = Math.Min(db, destHeight / 2);
        int dt2 = Math.Min(db, destHeight - dt0);
        int dt1 = Math.Max(0, destHeight - dt0 - dt2);

        int swCenter = Math.Max(0, source.Width - sb * 2);
        int shCenter = Math.Max(0, source.Height - sb * 2);

        ReadOnlySpan<int> sx = stackalloc int[3] { source.X, source.X + sb, source.X + source.Width - sb };
        ReadOnlySpan<int> sw = stackalloc int[3] { sb, swCenter, sb };
        ReadOnlySpan<int> dx = stackalloc int[3] { destX, destX + dl0, destX + dl0 + dl1 };
        ReadOnlySpan<int> dw = stackalloc int[3] { dl0, dl1, dl2 };

        ReadOnlySpan<int> sy = stackalloc int[3] { source.Y, source.Y + sb, source.Y + source.Height - sb };
        ReadOnlySpan<int> sh = stackalloc int[3] { sb, shCenter, sb };
        ReadOnlySpan<int> dy = stackalloc int[3] { destY, destY + dt0, destY + dt0 + dt1 };
        ReadOnlySpan<int> dh = stackalloc int[3] { dt0, dt1, dt2 };

        for (int row = 0; row < 3; row++)
        {
            for (int col = 0; col < 3; col++)
            {
                output[row * 3 + col] = new NineSlicePatch(
                    new AtlasRect(sx[col], sy[row], sw[col], sh[row]),
                    dx[col],
                    dy[row],
                    dw[col],
                    dh[row]);
            }
        }
    }
}
