#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using SDL2;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;
using tModMobile.Common.Config;
using tModMobile.Core.Assets;
using tModMobile.Core.Touch;
using tModMobile.Domain.Hud;
using InputMode = tModMobile.Domain.Input.InputMode;

namespace tModMobile.Core.HUD;

public sealed class MobileHudSystem : ModSystem
{
    public static bool ForceShowVirtualCursor { get; set; } = false;

    private bool _nativeCursorHidden;
    private bool _prevIsMouseVisible = true;

    public override void Load()
    {
        if (Main.dedServ)
            return;

        On_Main.DrawCursor += OnDrawCursor;
        On_Main.DrawThickCursor += OnDrawThickCursor;
    }

    public override void Unload()
    {
        if (Main.dedServ)
            return;

        On_Main.DrawCursor -= OnDrawCursor;
        On_Main.DrawThickCursor -= OnDrawThickCursor;
        SyncNativeCursor(hide: false);
    }

    public override void PostUpdateInput()
    {
        if (Main.dedServ)
            return;

        SyncNativeCursor(ShouldSuppressCursor());
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!Main.dedServ && TouchEngineSystem.HudBridge.IsGameplayHudVisible)
        {
            for (int i = 0; i < layers.Count; i++)
            {
                string name = layers[i].Name;
                if (name.Equals("Vanilla: Hotbar", StringComparison.Ordinal) ||
                    name.Equals("Vanilla: Builder Accessories Bar", StringComparison.Ordinal))
                {
                    layers[i].Active = false;
                }
            }
        }

        int mouseTextIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Mouse Text", StringComparison.Ordinal));
        int insertIndex = mouseTextIndex >= 0 ? mouseTextIndex : layers.Count;

        layers.Insert(insertIndex, new LegacyGameInterfaceLayer(
            "tModMobile: Gameplay HUD",
            () =>
            {
                if (!Main.dedServ && TouchEngineSystem.HudBridge.IsGameplayHudVisible)
                {
                    MobileConfig config = ModContent.GetInstance<MobileConfig>();
                    MobileHudRenderer.DrawGameplayHud(Main.spriteBatch, TouchEngineSystem.HudBridge, config);
                }

                return true;
            },
            InterfaceScaleType.None));
    }

    public override void PostDrawFullscreenMap(ref string mouseText)
    {
        if (Main.dedServ || !Main.mapFullscreen)
            return;

        MobileConfig config = ModContent.GetInstance<MobileConfig>();
        if (!config.Enabled || TouchEngineSystem.CurrentMode != InputMode.Touch)
            return;

        MobileHudRenderer.DrawFullscreenMapCloseButton(
            Main.spriteBatch,
            TouchEngineSystem.HudBridge.CurrentLayout.MapCloseX,
            TouchEngineSystem.HudBridge.IsControlPressed(HudControlId.MapCloseX),
            config);
    }

    private static bool ShouldSuppressCursor()
    {
        if (!ModContent.GetInstance<MobileConfig>().Enabled ||
            TouchEngineSystem.CurrentMode != InputMode.Touch)
        {
            return false;
        }

        // When ForceShowVirtualCursor is active with the authorial atlas loaded,
        // suppress the vanilla cursor so only the single authorial pixel-art cursor renders.
        return ForceShowVirtualCursor ? HudAtlas.IsLoaded : true;
    }

    private static void OnDrawCursor(On_Main.orig_DrawCursor orig, Vector2 bonus, bool smart)
    {
        if (!ShouldSuppressCursor())
            orig(bonus, smart);
    }

    private static Vector2 OnDrawThickCursor(On_Main.orig_DrawThickCursor orig, bool smart) =>
        ShouldSuppressCursor() ? Vector2.Zero : orig(smart);

    private void SyncNativeCursor(bool hide)
    {
        if (_nativeCursorHidden == hide)
            return;

        if (hide)
        {
            if (Main.instance != null)
            {
                _prevIsMouseVisible = Main.instance.IsMouseVisible;
                Main.instance.IsMouseVisible = false;
            }

            SetSdlShowCursor(SDL.SDL_DISABLE);
            _nativeCursorHidden = true;
            return;
        }

        if (Main.instance != null)
            Main.instance.IsMouseVisible = _prevIsMouseVisible;

        SetSdlShowCursor(_prevIsMouseVisible ? SDL.SDL_ENABLE : SDL.SDL_DISABLE);
        _nativeCursorHidden = false;
    }

    private static void SetSdlShowCursor(int toggle)
    {
        try
        {
            SDL.SDL_ShowCursor(toggle);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or TypeLoadException)
        {
        }
    }
}
