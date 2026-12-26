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
using tModMobile.Core.Assets;
using tModMobile.Core.Editor;
using tModMobile.Core.ModUi;
using tModMobile.Core.Screens;
using tModMobile.Core.Touch;
using tModMobile.Domain.Hud;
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
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int mouseTextIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Mouse Text", StringComparison.Ordinal));
        int insertIndex = mouseTextIndex >= 0 ? mouseTextIndex + 1 : layers.Count;

        layers.Insert(insertIndex, new LegacyGameInterfaceLayer(
            "tModMobile: Diagnostic Overlay",
            () =>
            {
                if (ModContent.GetInstance<MobileConfig>() is not { Enabled: true, ShowDiagnosticOverlay: true })
                    return true;

                DrawOverlay(Main.spriteBatch, uiScaled: true);
                return true;
            },
            InterfaceScaleType.UI));
    }

    private static void DrawMenuPostfix(On_Main.orig_DrawMenu orig, Main self, GameTime gameTime)
    {
        bool suppressLegacy = !Main.dedServ && MobileMainMenuSystem.ShouldSuppressLegacyDrawMenu();
        int savedMenuMode = Main.menuMode;
        if (suppressLegacy)
            Main.menuMode = 888;
        try
        {
            orig(self, gameTime);
        }
        finally
        {
            if (suppressLegacy && Main.menuMode == 888)
                Main.menuMode = savedMenuMode;
        }

        if (Main.dedServ)
            return;

        if (ModContent.GetInstance<MobileConfig>() is not { Enabled: true } config)
            return;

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
            MobileMainMenuSystem.DrawMenuContent(Main.spriteBatch);
            TouchControlsEditorSystem.DrawEditorContent(Main.spriteBatch);
            UniversalModUiSystem.DrawOverlayContent(Main.spriteBatch);
            if (config.ShowDiagnosticOverlay)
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

        if (HudAtlas.Texture is not { } atlas || FontAssets.MouseText?.Value is not { } font)
            return;

        float scale = TouchEngineSystem.CurrentResponsiveScale;
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float invUi = uiScaled && vp.MainUiScale > 0.01f ? 1f / vp.MainUiScale : 1f;

        Rectangle whiteSrc = new(
            HudAtlasMap.WhitePixel.X,
            HudAtlasMap.WhitePixel.Y,
            HudAtlasMap.WhitePixel.Width,
            HudAtlasMap.WhitePixel.Height);

        float textScale = Math.Clamp((16f / Math.Max(1f, font.LineSpacing)) * scale, 0.35f, 2.0f) * invUi;
        int lineHeight = Math.Max(1, (int)MathF.Round(MathF.Max(16f * 1.5f * scale * invUi, font.LineSpacing * textScale * 1.2f)));

        // 1. Safe-area inset border frame (2px scaled)
        int border = Math.Max(1, (int)MathF.Round(2f * scale * invUi));
        Rectangle safeRect = ToRect(safe, invUi);
        if (safeRect.Width <= 0 || safeRect.Height <= 0)
            return;

        DrawBorder(spriteBatch, atlas, whiteSrc, safeRect, border, new Color(80, 220, 255, 160));

        // 2. Deduplicated active fingers (E09 idempotency) and INPT-05 telemetry without typed text
        IReadOnlyCollection<ActiveFinger> fingers = TouchEngineSystem.ActiveFingers;
        var uniqueFingers = new List<ActiveFinger>(fingers.Count);
        var seenIds = new HashSet<long>();
        foreach (ActiveFinger f in fingers)
        {
            if (seenIds.Add(f.FingerId))
                uniqueFingers.Add(f);
        }

        var rawLines = new List<string>(4 + uniqueFingers.Count)
        {
            $"Mode: {TouchEngineSystem.CurrentMode} | SDLBridge: {(TouchEngineSystem.BridgeAvailable ? "OK" : "Fallback")}",
            $"Viewport: {vp.ScreenWidth:0}x{vp.ScreenHeight:0} | RespScale: {scale:0.000} | UIScale: {vp.MainUiScale:0.00}",
            $"Zoom: {vp.CameraZoom:0.00} | GravDir: {vp.GravDir:0.#} | Active: {uniqueFingers.Count}"
        };

        foreach (ActiveFinger f in uniqueFingers)
        {
            PointF ui = CoordinateMapper.ScreenToUi(f.CurrentScreen, vp.MainUiScale);
            PointF world = CoordinateMapper.ScreenToWorld(f.CurrentScreen, vp);
            rawLines.Add($"#{f.FingerId} [{f.Owner}] N({f.Norm.X:0.00},{f.Norm.Y:0.00}) S({f.CurrentScreen.X:0},{f.CurrentScreen.Y:0}) UI({ui.X:0},{ui.Y:0}) W({world.X:0},{world.Y:0})");
        }

        int pad = Math.Max(4, (int)MathF.Round(8f * scale * invUi));
        int maxPanelW = Math.Max(pad * 2 + 16, safeRect.Width);
        int maxPanelH = Math.Max(pad * 2 + lineHeight, safeRect.Height);
        float maxTextW = Math.Max(16f, maxPanelW - pad * 2f);

        var wrappedLines = new List<string>(rawLines.Count);
        foreach (string line in rawLines)
            WrapLine(font, line, textScale, maxTextW, wrappedLines);

        float maxMeasuredW = 0f;
        foreach (string line in wrappedLines)
        {
            float w = font.MeasureString(line).X * textScale;
            if (w > maxMeasuredW)
                maxMeasuredW = w;
        }

        int panelW = Math.Min(maxPanelW, (int)MathF.Ceiling(maxMeasuredW) + pad * 2);
        int panelH = Math.Min(maxPanelH, wrappedLines.Count * lineHeight + pad * 2);
        Rectangle panelRect = new(safeRect.X, safeRect.Y, panelW, panelH);

        Color panelBg = new Color(29, 37, 68) * 0.94f;
        Color ink = new(242, 246, 252);

        spriteBatch.Draw(atlas, panelRect, whiteSrc, panelBg);
        HudAtlas.DrawPanel(spriteBatch, panelRect, Color.White * 0.94f, borderScale: scale * invUi);

        int cursorY = panelRect.Y + pad;
        int maxBottom = panelRect.Bottom - pad;
        foreach (string line in wrappedLines)
        {
            if (cursorY + lineHeight > maxBottom)
                break;

            HudAtlas.DrawLabel(spriteBatch, font, line, new Vector2(panelRect.X + pad, cursorY), ink, textScale, outline: false);
            cursorY += lineHeight;
        }

        // 3. Crosshair reticle per unique active finger
        int arm = Math.Max(6, (int)MathF.Round(18f * scale * invUi));
        int thick = Math.Max(1, (int)MathF.Round(2f * scale * invUi));
        foreach (ActiveFinger f in uniqueFingers)
        {
            int fx = Math.Clamp((int)MathF.Round(f.CurrentScreen.X * invUi), safeRect.X, safeRect.Right - 1);
            int fy = Math.Clamp((int)MathF.Round(f.CurrentScreen.Y * invUi), safeRect.Y, safeRect.Bottom - 1);
            Color c = f.Owner switch
            {
                TouchLayer.Hud => Color.Orange,
                TouchLayer.Ui => Color.Cyan,
                TouchLayer.Editor => Color.Magenta,
                TouchLayer.Map => Color.Yellow,
                _ => Color.Lime
            };

            spriteBatch.Draw(atlas, new Rectangle(fx - arm, fy - thick / 2, arm * 2, thick), whiteSrc, c);
            spriteBatch.Draw(atlas, new Rectangle(fx - thick / 2, fy - arm, thick, arm * 2), whiteSrc, c);

            string tag = $"#{f.FingerId} {f.Owner}";
            Vector2 tagSize = font.MeasureString(tag) * textScale;
            int tx = (int)MathF.Round(Math.Clamp(fx + arm + 4f * invUi, safeRect.X, Math.Max(safeRect.X, safeRect.Right - tagSize.X)));
            int ty = (int)MathF.Round(Math.Clamp(fy - lineHeight * 0.5f, safeRect.Y, Math.Max(safeRect.Y, safeRect.Bottom - lineHeight)));
            HudAtlas.DrawLabel(spriteBatch, font, tag, new Vector2(tx, ty), c, textScale, outline: true);
        }
    }

    private static void WrapLine(DynamicSpriteFont font, string line, float textScale, float maxWidth, List<string> output)
    {
        if (string.IsNullOrEmpty(line))
        {
            output.Add(string.Empty);
            return;
        }

        if (font.MeasureString(line).X * textScale <= maxWidth)
        {
            output.Add(line);
            return;
        }

        string[] words = line.Split(' ');
        string current = string.Empty;
        foreach (string word in words)
        {
            string candidate = string.IsNullOrEmpty(current) ? word : $"{current} {word}";
            if (font.MeasureString(candidate).X * textScale <= maxWidth)
            {
                current = candidate;
            }
            else
            {
                if (!string.IsNullOrEmpty(current))
                {
                    output.Add(current);
                    current = string.Empty;
                }

                if (font.MeasureString(word).X * textScale <= maxWidth)
                {
                    current = word;
                }
                else
                {
                    // Hard-break long token
                    string chunk = string.Empty;
                    foreach (char ch in word)
                    {
                        string nextChunk = chunk + ch;
                        if (font.MeasureString(nextChunk).X * textScale > maxWidth && chunk.Length > 0)
                        {
                            output.Add(chunk);
                            chunk = ch.ToString();
                        }
                        else
                        {
                            chunk = nextChunk;
                        }
                    }
                    current = chunk;
                }
            }
        }

        if (!string.IsNullOrEmpty(current))
            output.Add(current);
    }

    private static Rectangle ToRect(RectF r, float invUi) => new(
        (int)MathF.Round(r.X * invUi),
        (int)MathF.Round(r.Y * invUi),
        Math.Max(0, (int)MathF.Round(r.Width * invUi)),
        Math.Max(0, (int)MathF.Round(r.Height * invUi)));

    private static void DrawBorder(SpriteBatch spriteBatch, Texture2D atlas, Rectangle whiteSrc, Rectangle rect, int thickness, Color color)
    {
        if (rect.Width <= 0 || rect.Height <= 0)
            return;

        int t = Math.Max(1, thickness);
        spriteBatch.Draw(atlas, new Rectangle(rect.X, rect.Y, rect.Width, t), whiteSrc, color);
        spriteBatch.Draw(atlas, new Rectangle(rect.X, rect.Bottom - t, rect.Width, t), whiteSrc, color);
        spriteBatch.Draw(atlas, new Rectangle(rect.X, rect.Y, t, rect.Height), whiteSrc, color);
        spriteBatch.Draw(atlas, new Rectangle(rect.Right - t, rect.Y, t, rect.Height), whiteSrc, color);
    }
}
