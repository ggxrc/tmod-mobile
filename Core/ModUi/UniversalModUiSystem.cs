#nullable enable
using System;
using System.Collections.Generic;
using SDL2;
using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;
using Terraria.UI;
using tModMobile.Common.Config;
using tModMobile.Core.HUD;
using tModMobile.Core.Touch;
using tModMobile.Domain.ModUi;
using InputMode = tModMobile.Domain.Input.InputMode;

namespace tModMobile.Core.ModUi;

public sealed class UniversalModUiSystem : ModSystem
{
    public static ModUiGestureTranslator GestureTranslator { get; } = new();
    public static ImeFocusDebouncer ImeDebouncer { get; } = new();
    public static VirtualCursorState VirtualCursor { get; } = new();

    public override void Load()
    {
        if (Main.dedServ)
            return;

        MobileHudSystem.ForceShowVirtualCursor = false;
    }

    public override void Unload()
    {
        if (Main.dedServ)
            return;

        MobileHudSystem.ForceShowVirtualCursor = false;
        TrySetSdlTextInput(active: false);
    }

    public override void PostUpdateInput()
    {
        if (Main.dedServ)
            return;

        MobileConfig config = ModContent.GetInstance<MobileConfig>();
        bool touchActive = config.Enabled && TouchEngineSystem.CurrentMode == InputMode.Touch;

        MobileHudSystem.ForceShowVirtualCursor = touchActive && config.VirtualCursorFallback;

        bool wantsTextInput = touchActive && (Main.drawingPlayerChat || Main.editSign || Main.editChest);
        bool? transition = ImeDebouncer.Update(wantsTextInput, Environment.TickCount64);
        if (transition.HasValue)
            TrySetSdlTextInput(transition.Value);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        // MODU-01: Preserve all unknown/third-party GameInterfaceLayer entries intact.
        // Never mutate Main.UIScaleWanted destructively.
        if (Main.dedServ)
            return;

        int mouseTextIndex = layers.FindIndex(l => l.Name.Equals("Vanilla: Mouse Text", StringComparison.Ordinal));
        int insertIndex = mouseTextIndex >= 0 ? mouseTextIndex : layers.Count;

        layers.Insert(insertIndex, new LegacyGameInterfaceLayer(
            "tModMobile: Universal Mod UI Adapter",
            () => true,
            InterfaceScaleType.None));
    }

    public static void ToggleVirtualKeyboardManual()
    {
        ImeDebouncer.ForceToggle(Environment.TickCount64);
        TrySetSdlTextInput(ImeDebouncer.IsTextInputActive);
    }

    public static void ApplyUiScroll(float scrollDeltaY)
    {
        if (MathF.Abs(scrollDeltaY) > 0.01f)
            PlayerInput.ScrollWheelDeltaForUI += (int)MathF.Round(scrollDeltaY * 3f);
    }

    private static void TrySetSdlTextInput(bool active)
    {
        try
        {
            if (active)
                SDL.SDL_StartTextInput();
            else
                SDL.SDL_StopTextInput();
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or TypeLoadException)
        {
        }
    }
}
