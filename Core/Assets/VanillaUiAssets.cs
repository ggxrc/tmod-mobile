#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.IO;
using tModMobile.Domain.Hud;

namespace tModMobile.Core.Assets;

public static class VanillaUiAssets
{
    private static readonly Dictionary<string, Asset<Texture2D>?> Cache = new(StringComparer.Ordinal);

    public static Texture2D? PanelBackground => Get("Images/UI/PanelBackground");
    public static Texture2D? PanelBorder => Get("Images/UI/PanelBorder");
    public static Texture2D? InnerPanelBackground => Get("Images/UI/InnerPanelBackground");
    public static Texture2D? Divider => Get("Images/UI/Divider");
    public static Texture2D? PlayerBackground => Get("Images/UI/PlayerBackground");

    public static Texture2D? ButtonPlay => Get("Images/UI/ButtonPlay");
    public static Texture2D? ButtonDelete => Get("Images/UI/ButtonDelete");
    public static Texture2D? ButtonFavoriteActive => Get("Images/UI/ButtonFavoriteActive");
    public static Texture2D? ButtonFavoriteInactive => Get("Images/UI/ButtonFavoriteInactive");
    public static Texture2D? ButtonRename => Get("Images/UI/ButtonRename");
    public static Texture2D? ButtonCloudActive => Get("Images/UI/ButtonCloudActive");
    public static Texture2D? ButtonCloudInactive => Get("Images/UI/ButtonCloudInactive");
    public static Texture2D? ButtonSeed => Get("Images/UI/ButtonSeed");

    public static Texture2D? IconCorruption => Get("Images/UI/IconCorruption");
    public static Texture2D? IconCrimson => Get("Images/UI/IconCrimson");
    public static Texture2D? IconHallowCorruption => Get("Images/UI/IconHallowCorruption");
    public static Texture2D? IconHallowCrimson => Get("Images/UI/IconHallowCrimson");
    public static Texture2D? IconNormal => Get("Images/UI/IconNormal");
    public static Texture2D? IconEverything => Get("Images/UI/IconEverything");

    public static Texture2D? Get(string assetPath)
    {
        if (Main.dedServ || string.IsNullOrWhiteSpace(assetPath) || Main.Assets == null)
            return null;

        if (!Cache.TryGetValue(assetPath, out Asset<Texture2D>? asset))
        {
            try
            {
                asset = Main.Assets.Request<Texture2D>(assetPath, AssetRequestMode.ImmediateLoad);
            }
            catch (Exception)
            {
                try
                {
                    asset = Main.Assets.Request<Texture2D>(assetPath, AssetRequestMode.AsyncLoad);
                }
                catch (Exception)
                {
                    asset = null;
                }
            }

            Cache[assetPath] = asset;
        }

        return asset != null && asset.IsLoaded ? asset.Value : null;
    }

    public static void Unload()
    {
        Cache.Clear();
    }

    public static Texture2D? GetWorldBiomeIcon(WorldFileData? world)
    {
        if (world == null)
            return IconCorruption ?? IconNormal;

        if (world.ZenithWorld)
            return IconEverything ?? IconHallowCorruption ?? IconCorruption;

        if (world.IsHardMode)
        {
            if (world.HasCorruption)
                return IconHallowCorruption ?? IconCorruption;
            if (world.HasCrimson)
                return IconHallowCrimson ?? IconCrimson;
        }

        if (world.HasCrimson)
            return IconCrimson ?? IconNormal;
        if (world.HasCorruption)
            return IconCorruption ?? IconNormal;

        return IconNormal ?? IconCorruption;
    }

    public static Texture2D? GetWorldBiomeIcon(int evilOption) => evilOption switch
    {
        1 => IconCorruption ?? IconNormal,
        2 => IconCrimson ?? IconNormal,
        _ => IconNormal ?? IconCorruption
    };

    public static void DrawVanillaPanel(
        SpriteBatch spriteBatch,
        Rectangle dest,
        Color bgColor,
        Color borderColor,
        bool inner = false,
        float fallbackScale = 1f)
    {
        if (dest.Width <= 0 || dest.Height <= 0)
            return;

        Texture2D? bg = inner ? (InnerPanelBackground ?? PanelBackground) : PanelBackground;
        Texture2D? border = PanelBorder;

        if (bg != null)
        {
            DrawNineSlice(spriteBatch, bg, dest, bgColor, cornerSize: inner ? 8 : 12);
            if (!inner && border != null)
                DrawNineSlice(spriteBatch, border, dest, borderColor, cornerSize: 12);
            return;
        }

        if (HudAtlas.Texture is { } atlas)
        {
            Rectangle whiteSrc = new(HudAtlasMap.WhitePixel.X, HudAtlasMap.WhitePixel.Y, HudAtlasMap.WhitePixel.Width, HudAtlasMap.WhitePixel.Height);
            spriteBatch.Draw(atlas, dest, whiteSrc, bgColor);
            HudAtlas.DrawPanel(spriteBatch, dest, borderColor, borderScale: fallbackScale);
        }
    }

    public static void DrawDivider(SpriteBatch spriteBatch, Rectangle rect, Color color)
    {
        if (rect.Width <= 0 || rect.Height <= 0)
            return;

        if (Divider is { } div)
        {
            spriteBatch.Draw(div, rect, color);
            return;
        }

        if (HudAtlas.Texture is { } atlas)
        {
            Rectangle whiteSrc = new(HudAtlasMap.WhitePixel.X, HudAtlasMap.WhitePixel.Y, HudAtlasMap.WhitePixel.Width, HudAtlasMap.WhitePixel.Height);
            spriteBatch.Draw(atlas, new Rectangle(rect.X, rect.Y + rect.Height / 2, rect.Width, Math.Max(1, Math.Min(2, rect.Height))), whiteSrc, color);
        }
    }

    public static void DrawIconTexture(
        SpriteBatch spriteBatch,
        Texture2D? icon,
        Rectangle dest,
        Color tint,
        float padding = 4f)
    {
        if (icon == null || dest.Width <= 4 || dest.Height <= 4)
            return;

        float availW = MathF.Max(1f, dest.Width - padding * 2f);
        float availH = MathF.Max(1f, dest.Height - padding * 2f);
        float scale = MathF.Min(availW / MathF.Max(1f, icon.Width), availH / MathF.Max(1f, icon.Height));
        int drawW = Math.Max(1, (int)MathF.Round(icon.Width * scale));
        int drawH = Math.Max(1, (int)MathF.Round(icon.Height * scale));
        int drawX = dest.X + (dest.Width - drawW) / 2;
        int drawY = dest.Y + (dest.Height - drawH) / 2;
        spriteBatch.Draw(icon, new Rectangle(drawX, drawY, drawW, drawH), tint);
    }

    public static void DrawNineSlice(SpriteBatch spriteBatch, Texture2D tex, Rectangle dest, Color color, int cornerSize = 12)
    {
        if (dest.Width <= 0 || dest.Height <= 0 || tex.Width <= 0 || tex.Height <= 0)
            return;

        int srcCorner = Math.Clamp(cornerSize, 1, Math.Max(1, Math.Min(tex.Width / 3, tex.Height / 3)));
        int dstCorner = Math.Min(srcCorner, Math.Min(dest.Width / 2, dest.Height / 2));

        int srcMidW = Math.Max(1, tex.Width - srcCorner * 2);
        int srcMidH = Math.Max(1, tex.Height - srcCorner * 2);
        int dstMidW = Math.Max(0, dest.Width - dstCorner * 2);
        int dstMidH = Math.Max(0, dest.Height - dstCorner * 2);

        int sx0 = 0, sx1 = srcCorner, sx2 = tex.Width - srcCorner;
        int sy0 = 0, sy1 = srcCorner, sy2 = tex.Height - srcCorner;
        int dx0 = dest.X, dx1 = dest.X + dstCorner, dx2 = dest.Right - dstCorner;
        int dy0 = dest.Y, dy1 = dest.Y + dstCorner, dy2 = dest.Bottom - dstCorner;

        spriteBatch.Draw(tex, new Rectangle(dx0, dy0, dstCorner, dstCorner), new Rectangle(sx0, sy0, srcCorner, srcCorner), color);
        spriteBatch.Draw(tex, new Rectangle(dx2, dy0, dstCorner, dstCorner), new Rectangle(sx2, sy0, srcCorner, srcCorner), color);
        spriteBatch.Draw(tex, new Rectangle(dx0, dy2, dstCorner, dstCorner), new Rectangle(sx0, sy2, srcCorner, srcCorner), color);
        spriteBatch.Draw(tex, new Rectangle(dx2, dy2, dstCorner, dstCorner), new Rectangle(sx2, sy2, srcCorner, srcCorner), color);

        if (dstMidW > 0)
        {
            spriteBatch.Draw(tex, new Rectangle(dx1, dy0, dstMidW, dstCorner), new Rectangle(sx1, sy0, srcMidW, srcCorner), color);
            spriteBatch.Draw(tex, new Rectangle(dx1, dy2, dstMidW, dstCorner), new Rectangle(sx1, sy2, srcMidW, srcCorner), color);
        }

        if (dstMidH > 0)
        {
            spriteBatch.Draw(tex, new Rectangle(dx0, dy1, dstCorner, dstMidH), new Rectangle(sx0, sy1, srcCorner, srcMidH), color);
            spriteBatch.Draw(tex, new Rectangle(dx2, dy1, dstCorner, dstMidH), new Rectangle(sx2, sy1, srcCorner, srcMidH), color);
        }

        if (dstMidW > 0 && dstMidH > 0)
        {
            spriteBatch.Draw(tex, new Rectangle(dx1, dy1, dstMidW, dstMidH), new Rectangle(sx1, sy1, srcMidW, srcMidH), color);
        }
    }
}
