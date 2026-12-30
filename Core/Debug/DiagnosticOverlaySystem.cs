#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using tModMobile.Core.Assets;
using tModMobile.Core.Editor;
using tModMobile.Core.ModUi;
using tModMobile.Core.Screens;
using tModMobile.Core.Touch;
using tModMobile.Domain.Diagnostics;
using tModMobile.Domain.Hud;
using tModMobile.Domain.Input;

namespace tModMobile.Core.Debug;

public sealed class DiagnosticOverlaySystem : ModSystem
{
    private const int MaxCachedLines = 8;
    private const int MaxFingerTagCacheEntries = 32;

    private static readonly FrameTelemetryTracker Tracker = new(Stopwatch.Frequency);
    private static readonly StringBuilder LineBuilder = new(256);
    private static readonly List<ActiveFinger> UniqueFingersBuffer = new(16);
    private static readonly HashSet<long> SeenIdsBuffer = new(16);
    private static readonly Dictionary<(long, TouchLayer), (string Tag, float RawWidth)> FingerTagCache = new(16);
    private static readonly string[] CachedLines = new string[MaxCachedLines];

    private static int _cachedLineCount;
    private static float _cachedPanelWidth;
    private static float _cachedPanelHeight;
    private static long _lastAllocAfterOverlay;
    private static bool _hasLastAlloc;
    private static bool _wasGameMenu;
    private static bool _wasTelemetryEnabled;
    private static Mod? _cachedMod;

    public override void Load()
    {
        if (Main.dedServ)
            return;

        _cachedMod = Mod;
        On_Main.DrawMenu += DrawMenuPostfix;
    }

    public override void Unload()
    {
        if (!Main.dedServ)
            On_Main.DrawMenu -= DrawMenuPostfix;

        Tracker.Reset();
        LineBuilder.Clear();
        UniqueFingersBuffer.Clear();
        SeenIdsBuffer.Clear();
        FingerTagCache.Clear();
        Array.Clear(CachedLines, 0, CachedLines.Length);
        _cachedLineCount = 0;
        _cachedPanelWidth = 0f;
        _cachedPanelHeight = 0f;
        _lastAllocAfterOverlay = 0L;
        _hasLastAlloc = false;
        _wasGameMenu = false;
        _wasTelemetryEnabled = false;
        _cachedMod = null;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        if (!TouchEngineSystem.IsTelemetryEnabled)
        {
            _wasTelemetryEnabled = false;
            return;
        }

        int mouseTextIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Mouse Text", StringComparison.Ordinal));
        int insertIndex = mouseTextIndex >= 0 ? mouseTextIndex + 1 : layers.Count;

        layers.Insert(insertIndex, new LegacyGameInterfaceLayer(
            "tModMobile: Diagnostic Overlay",
            () =>
            {
                if (!TouchEngineSystem.IsTelemetryEnabled)
                {
                    _wasTelemetryEnabled = false;
                    return true;
                }

                DrawOverlay(Main.spriteBatch, uiScaled: true);
                return true;
            },
            InterfaceScaleType.UI));
    }

    private static void DrawMenuPostfix(On_Main.orig_DrawMenu orig, Main self, GameTime gameTime)
    {
        bool suppressLegacy = !Main.dedServ &&
                              TouchEngineSystem.IsTouchActive &&
                              MobileMainMenuSystem.ShouldSuppressLegacyDrawMenu();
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

        bool drawMenu = TouchEngineSystem.IsTouchActive && MobileMainMenuSystem.IsActive;
        bool drawEditor = TouchEngineSystem.IsModEnabled && TouchControlsEditorSystem.IsEditorOpen;
        bool drawModUi = TouchEngineSystem.IsTouchActive &&
                         !TouchControlsEditorSystem.IsEditorOpen &&
                         UniversalModUiSystem.HasOverlayToDraw();
        bool drawTelemetry = TouchEngineSystem.IsTelemetryEnabled;

        if (!drawTelemetry)
            _wasTelemetryEnabled = false;

        if (!RuntimeModeGate.ShouldOpenMenuSpriteBatch(
                TouchEngineSystem.IsModEnabled,
                TouchEngineSystem.IsTouchActive,
                drawTelemetry,
                drawMenu || drawModUi,
                TouchControlsEditorSystem.IsEditorOpen))
        {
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
            if (drawMenu)
                MobileMainMenuSystem.DrawMenuContent(Main.spriteBatch);
            if (drawEditor)
                TouchControlsEditorSystem.DrawEditorContent(Main.spriteBatch);
            if (drawModUi)
                UniversalModUiSystem.DrawOverlayContent(Main.spriteBatch);
            if (drawTelemetry)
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
        long allocBeforeOverlay = GC.GetAllocatedBytesForCurrentThread();
        long nowTicks = Stopwatch.GetTimestamp();

        try
        {
            if (!_wasTelemetryEnabled)
            {
                Tracker.Reset();
                _wasTelemetryEnabled = true;
                _wasGameMenu = Main.gameMenu;
                _hasLastAlloc = false;
            }
            else if (_wasGameMenu != Main.gameMenu)
            {
                Tracker.ResetTimestamp();
                _wasGameMenu = Main.gameMenu;
                _hasLastAlloc = false;
            }

            long gameFrameAlloc = _hasLastAlloc ? Math.Max(0L, allocBeforeOverlay - _lastAllocAfterOverlay) : 0L;
            Tracker.RecordFrame(
                nowTicks,
                gameFrameAlloc,
                GC.CollectionCount(0),
                GC.CollectionCount(1),
                GC.CollectionCount(2));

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

            // 2. Deduplicated active fingers (reusable buffers, zero per-frame collection alloc)
            UniqueFingersBuffer.Clear();
            SeenIdsBuffer.Clear();
            IReadOnlyCollection<ActiveFinger> fingers = TouchEngineSystem.ActiveFingers;
            foreach (ActiveFinger f in fingers)
            {
                if (SeenIdsBuffer.Add(f.FingerId))
                    UniqueFingersBuffer.Add(f);
            }

            int pad = Math.Max(4, (int)MathF.Round(8f * scale * invUi));
            bool hasSnapshot = false;
            TelemetrySnapshot snap = default;

            // 3. Throttled 4 Hz StringBuilder formatting + MeasureString cache
            if (Tracker.TryConsumeRefreshTick(nowTicks) || _cachedLineCount == 0)
            {
                snap = Tracker.ComputeSnapshot();
                hasSnapshot = true;

                int idx = 0;

                LineBuilder.Clear();
                FrameTelemetryTracker.FormatPerfLine1(LineBuilder, in snap);
                SetCachedLine(idx++, LineBuilder);

                LineBuilder.Clear();
                FrameTelemetryTracker.FormatPerfLine2(LineBuilder, in snap);
                SetCachedLine(idx++, LineBuilder);

                LineBuilder.Clear();
                LineBuilder.Append(CultureInfo.InvariantCulture, $"Mode: {TouchEngineSystem.CurrentMode} | SDL: {(TouchEngineSystem.BridgeAvailable ? "OK" : "FB")}");
                SetCachedLine(idx++, LineBuilder);

                LineBuilder.Clear();
                LineBuilder.Append(CultureInfo.InvariantCulture, $"VP: {vp.ScreenWidth:0}x{vp.ScreenHeight:0} | RS: {scale:0.00} | UI: {vp.MainUiScale:0.00}");
                SetCachedLine(idx++, LineBuilder);

                LineBuilder.Clear();
                LineBuilder.Append(CultureInfo.InvariantCulture, $"Zoom: {vp.CameraZoom:0.00} | Active: {UniqueFingersBuffer.Count}");
                SetCachedLine(idx++, LineBuilder);

                _cachedLineCount = idx;

                float maxMeasuredW = 0f;
                for (int i = 0; i < _cachedLineCount; i++)
                {
                    float w = font.MeasureString(CachedLines[i]).X * textScale;
                    if (w > maxMeasuredW)
                        maxMeasuredW = w;
                }

                _cachedPanelWidth = MathF.Ceiling(maxMeasuredW) + pad * 2f;
                _cachedPanelHeight = _cachedLineCount * lineHeight + pad * 2f;
            }

            // 4. Periodic ~5s client.log summary strictly while telemetry is enabled
            if (TouchEngineSystem.IsTelemetryEnabled && Tracker.TryConsumeLogTick(nowTicks))
            {
                if (!hasSnapshot)
                    snap = Tracker.ComputeSnapshot();

                LineBuilder.Clear();
                FrameTelemetryTracker.FormatLogLine(LineBuilder, in snap, TouchEngineSystem.CurrentMode, ResolveScreenLabel());
                _cachedMod?.Logger.Info(LineBuilder.ToString());
            }

            int maxPanelW = Math.Max(pad * 2 + 16, safeRect.Width);
            int maxPanelH = Math.Max(pad * 2 + lineHeight, safeRect.Height);
            int panelW = Math.Min(maxPanelW, (int)_cachedPanelWidth);
            int panelH = Math.Min(maxPanelH, (int)_cachedPanelHeight);
            Rectangle panelRect = new(safeRect.X, safeRect.Y, panelW, panelH);

            Color panelBg = new Color(29, 37, 68) * 0.94f;
            Color ink = new(242, 246, 252);

            spriteBatch.Draw(atlas, panelRect, whiteSrc, panelBg);
            HudAtlas.DrawPanel(spriteBatch, panelRect, Color.White * 0.94f, borderScale: scale * invUi);

            int cursorY = panelRect.Y + pad;
            int maxBottom = panelRect.Bottom - pad;
            for (int i = 0; i < _cachedLineCount; i++)
            {
                if (cursorY + lineHeight > maxBottom)
                    break;

                HudAtlas.DrawLabel(spriteBatch, font, CachedLines[i], new Vector2(panelRect.X + pad, cursorY), ink, textScale, outline: false);
                cursorY += lineHeight;
            }

            // 5. Crosshair reticle per unique active finger with bounded cached tag strings
            if (FingerTagCache.Count > MaxFingerTagCacheEntries)
                FingerTagCache.Clear();

            int arm = Math.Max(6, (int)MathF.Round(18f * scale * invUi));
            int thick = Math.Max(1, (int)MathF.Round(2f * scale * invUi));
            for (int i = 0; i < UniqueFingersBuffer.Count; i++)
            {
                ActiveFinger f = UniqueFingersBuffer[i];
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

                var tagKey = (f.FingerId, f.Owner);
                if (!FingerTagCache.TryGetValue(tagKey, out var cachedTag))
                {
                    LineBuilder.Clear();
                    LineBuilder.Append('#');
                    LineBuilder.Append(f.FingerId);
                    LineBuilder.Append(' ');
                    LineBuilder.Append(f.Owner);
                    string tagStr = LineBuilder.ToString();
                    cachedTag = (tagStr, font.MeasureString(tagStr).X);
                    FingerTagCache[tagKey] = cachedTag;
                }

                float tagWidth = cachedTag.RawWidth * textScale;
                int tx = (int)MathF.Round(Math.Clamp(fx + arm + 4f * invUi, safeRect.X, Math.Max(safeRect.X, safeRect.Right - tagWidth)));
                int ty = (int)MathF.Round(Math.Clamp(fy - lineHeight * 0.5f, safeRect.Y, Math.Max(safeRect.Y, safeRect.Bottom - lineHeight)));
                HudAtlas.DrawLabel(spriteBatch, font, cachedTag.Tag, new Vector2(tx, ty), c, textScale, outline: true);
            }
        }
        finally
        {
            _lastAllocAfterOverlay = GC.GetAllocatedBytesForCurrentThread();
            _hasLastAlloc = true;
        }
    }

    private static void SetCachedLine(int index, StringBuilder sb)
    {
        if (index < 0 || index >= CachedLines.Length)
            return;

        string? existing = CachedLines[index];
        if (existing != null && EqualsBuilder(existing, sb))
            return;

        CachedLines[index] = sb.ToString();
    }

    private static bool EqualsBuilder(string existing, StringBuilder sb)
    {
        if (existing.Length != sb.Length)
            return false;

        for (int i = 0; i < existing.Length; i++)
        {
            if (existing[i] != sb[i])
                return false;
        }

        return true;
    }

    private static string ResolveScreenLabel()
    {
        if (TouchControlsEditorSystem.IsEditorOpen)
            return "Editor";

        if (Main.gameMenu)
        {
            UIState? menuState = Main.MenuUI?.CurrentState;
            if (menuState == null)
                return "MainMenu";

            string typeName = menuState.GetType().Name;
            if (typeName == "UIAchievementsMenu")
                return "Achievements";
            if (typeName == "UIModBrowser")
                return "ModBrowser";
            if (typeName == "UIModConfig")
                return "ModConfig";
            return typeName;
        }

        if (Main.playerInventory)
            return "Inventory";

        UIState? inGameState = Main.InGameUI?.CurrentState;
        if (inGameState != null)
        {
            string typeName = inGameState.GetType().Name;
            if (typeName == "UIAchievementsMenu")
                return "Achievements";
            if (typeName == "UIModConfig")
                return "ModConfig";
            return typeName;
        }

        return "Gameplay";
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
