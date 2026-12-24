using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using tModMobile.Common.Config;
using tModMobile.Core.Touch;
using tModMobile.Domain.Input;

namespace tModMobile.Core.Debug;

public sealed class DiagnosticOverlaySystem : ModSystem
{
    public override void Load()
    {
        if (Main.dedServ)
            return;

        On_Main.DrawMenu += DrawMenuPostfix;
    }

    public override void Unload()
    {
        if (Main.dedServ)
            return;

        On_Main.DrawMenu -= DrawMenuPostfix;
        TouchEngineSystem.HudClaimTestRect = default;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int mouseTextIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Mouse Text", StringComparison.Ordinal));
        int insertIndex = mouseTextIndex >= 0 ? mouseTextIndex + 1 : layers.Count;

        layers.Insert(insertIndex, new LegacyGameInterfaceLayer(
            "tModMobile: Diagnostic Overlay",
            () =>
            {
                MobileConfig config = ModContent.GetInstance<MobileConfig>();
                if (!config.Enabled || !config.ShowDiagnosticOverlay)
                {
                    TouchEngineSystem.HudClaimTestRect = default;
                    return true;
                }

                DrawOverlay(Main.spriteBatch, uiScaled: true);
                return true;
            },
            InterfaceScaleType.UI));
    }

    private static void DrawMenuPostfix(On_Main.orig_DrawMenu orig, Main self, GameTime gameTime)
    {
        orig(self, gameTime);

        if (Main.dedServ)
            return;

        MobileConfig config = ModContent.GetInstance<MobileConfig>();
        if (!config.Enabled || !config.ShowDiagnosticOverlay)
        {
            TouchEngineSystem.HudClaimTestRect = default;
            return;
        }

        bool begun = false;
        try
        {
            Main.spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.PointClamp,
                DepthStencilState.None,
                RasterizerState.CullNone);
            begun = true;
            DrawOverlay(Main.spriteBatch, uiScaled: false);
        }
        finally
        {
            if (begun)
                Main.spriteBatch.End();
        }
    }

    private static void DrawOverlay(SpriteBatch spriteBatch, bool uiScaled)
    {
        ViewportSnapshot vp = TouchEngineSystem.CurrentViewport;
        if (vp.ScreenWidth <= 0f || vp.ScreenHeight <= 0f)
            return;

        float scale = TouchEngineSystem.CurrentResponsiveScale;
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float invUi = uiScaled && vp.MainUiScale > 0.01f ? 1f / vp.MainUiScale : 1f;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float textScale = Math.Clamp(0.85f * scale, 0.45f, 2.0f) * invUi;

        // 1. Safe-area inset border frame (2px scaled)
        int border = Math.Max(1, (int)MathF.Round(2f * scale * invUi));
        Rectangle safeRect = ToRect(safe, invUi);
        DrawBorder(spriteBatch, pixel, safeRect, border, new Color(80, 220, 255, 160));

        // 2. Interactive "HUD Claim Test" box in top-right of safe area
        float boxW = MathF.Min(150f * scale, safe.Width);
        float boxH = MathF.Min(64f * scale, safe.Height);
        float boxX = safe.X + MathF.Max(0f, safe.Width - boxW);
        float boxY = safe.Y;
        var hudBoxScreen = new RectF(boxX, boxY, boxW, boxH);
        TouchEngineSystem.HudClaimTestRect = hudBoxScreen;

        bool hudActive = false;
        IReadOnlyCollection<ActiveFinger> fingers = TouchEngineSystem.ActiveFingers;
        foreach (ActiveFinger f in fingers)
        {
            if (f.Owner == TouchLayer.Hud)
            {
                hudActive = true;
                break;
            }
        }

        Rectangle hudDrawRect = ToRect(hudBoxScreen, invUi);
        Color hudBg = hudActive ? new Color(255, 165, 0, 200) : new Color(40, 40, 55, 180);
        Color hudBorder = hudActive ? Color.Yellow : Color.Orange;
        spriteBatch.Draw(pixel, hudDrawRect, hudBg);
        DrawBorder(spriteBatch, pixel, hudDrawRect, border, hudBorder);

        string hudLabel = hudActive ? "HUD CLAIMED" : "HUD Claim Test";
        Vector2 hudLabelSize = font.MeasureString(hudLabel) * textScale;
        Vector2 hudLabelPos = new(
            hudDrawRect.X + (hudDrawRect.Width - hudLabelSize.X) * 0.5f,
            hudDrawRect.Y + (hudDrawRect.Height - hudLabelSize.Y) * 0.5f);
        spriteBatch.DrawString(font, hudLabel, hudLabelPos, Color.White, 0f, Vector2.Zero, textScale, SpriteEffects.None, 0f);

        // 3. Compact translucent info panel in top-left of safe area
        var lines = new List<string>(6 + fingers.Count)
        {
            $"Mode: {TouchEngineSystem.CurrentMode} | SDLBridge: {(TouchEngineSystem.BridgeAvailable ? "OK" : "Fallback")}",
            $"Viewport: {vp.ScreenWidth:0}x{vp.ScreenHeight:0} | RespScale: {scale:0.000} | UIScale: {vp.MainUiScale:0.00}",
            $"Zoom: {vp.CameraZoom:0.00} | GravDir: {vp.GravDir:0.#} | Active: {fingers.Count}"
        };

        foreach (ActiveFinger f in fingers)
        {
            PointF ui = CoordinateMapper.ScreenToUi(f.CurrentScreen, vp.MainUiScale);
            PointF world = CoordinateMapper.ScreenToWorld(f.CurrentScreen, vp);
            lines.Add($"#{f.FingerId} [{f.Owner}] N({f.Norm.X:0.00},{f.Norm.Y:0.00}) S({f.CurrentScreen.X:0},{f.CurrentScreen.Y:0}) UI({ui.X:0},{ui.Y:0}) W({world.X:0},{world.Y:0})");
        }

        float lineHeight = font.LineSpacing * textScale;
        float pad = 8f * scale * invUi;
        float maxWidth = 0f;
        foreach (string line in lines)
        {
            float w = font.MeasureString(line).X * textScale;
            if (w > maxWidth)
                maxWidth = w;
        }

        Rectangle panelRect = new(
            (int)MathF.Round(safe.X * invUi),
            (int)MathF.Round(safe.Y * invUi),
            (int)MathF.Round(maxWidth + pad * 2f),
            (int)MathF.Round(lines.Count * lineHeight + pad * 2f));
        spriteBatch.Draw(pixel, panelRect, new Color(0, 0, 0, 175));
        DrawBorder(spriteBatch, pixel, panelRect, 1, new Color(255, 255, 255, 90));

        float cursorY = panelRect.Y + pad;
        foreach (string line in lines)
        {
            spriteBatch.DrawString(font, line, new Vector2(panelRect.X + pad, cursorY), Color.White, 0f, Vector2.Zero, textScale, SpriteEffects.None, 0f);
            cursorY += lineHeight;
        }

        // 4. Crosshair reticle per active finger
        int arm = Math.Max(6, (int)MathF.Round(18f * scale * invUi));
        int thick = Math.Max(1, (int)MathF.Round(2f * scale * invUi));
        foreach (ActiveFinger f in fingers)
        {
            int fx = (int)MathF.Round(f.CurrentScreen.X * invUi);
            int fy = (int)MathF.Round(f.CurrentScreen.Y * invUi);
            Color c = f.Owner switch
            {
                TouchLayer.Hud => Color.Orange,
                TouchLayer.Ui => Color.Cyan,
                TouchLayer.Editor => Color.Magenta,
                TouchLayer.Map => Color.Yellow,
                _ => Color.Lime
            };

            spriteBatch.Draw(pixel, new Rectangle(fx - arm, fy - thick / 2, arm * 2, thick), c);
            spriteBatch.Draw(pixel, new Rectangle(fx - thick / 2, fy - arm, thick, arm * 2), c);

            string tag = $"#{f.FingerId} {f.Owner}";
            spriteBatch.DrawString(font, tag, new Vector2(fx + arm + 4f * invUi, fy - lineHeight * 0.5f), c, 0f, Vector2.Zero, textScale, SpriteEffects.None, 0f);
        }
    }

    private static Rectangle ToRect(RectF r, float invUi) => new(
        (int)MathF.Round(r.X * invUi),
        (int)MathF.Round(r.Y * invUi),
        Math.Max(0, (int)MathF.Round(r.Width * invUi)),
        Math.Max(0, (int)MathF.Round(r.Height * invUi)));

    private static void DrawBorder(SpriteBatch spriteBatch, Texture2D pixel, Rectangle rect, int thickness, Color color)
    {
        if (rect.Width <= 0 || rect.Height <= 0)
            return;

        int t = Math.Max(1, thickness);
        spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, t), color);
        spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Bottom - t, rect.Width, t), color);
        spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Y, t, rect.Height), color);
        spriteBatch.Draw(pixel, new Rectangle(rect.Right - t, rect.Y, t, rect.Height), color);
    }
}
