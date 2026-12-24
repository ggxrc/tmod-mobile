# tmod-mobile

Client-side **tModLoader (1.4.4+)** mod that brings the Terraria Mobile interface and touchscreen controls to tModLoader, while keeping vanilla and modded UIs usable on phones and touch devices.

## Goals
1. **Terraria Mobile UI & behavior** — Dual virtual joysticks (movement + aim/use), jump, quick heal/mana/buff, smart cursor, lock-on, and touch-friendly hotbar.
2. **Touchscreen input** — Tap, drag, and long-press (right-click) emulation, with clean separation between HUD controls and world/UI touches.
3. **Vanilla & modded UI adaptation** — Adjusts UI scale and preserves unknown/modded `GameInterfaceLayer` entries so mods like Calamity remain playable.

## Structure
- `tModMobile.cs` — Mod entry point.
- `Common/Config/MobileConfig.cs` — Client-side settings (enable HUD, scale, opacity, long-press timing).
- `Core/Touch/TouchInputSystem.cs` — Pointer/touch gesture state (tap, drag, long-press right-click).
- `Core/HUD/MobileHudSystem.cs` — `UserInterface` lifecycle and `ModifyInterfaceLayers` integration.
- `Core/HUD/MobileHudState.cs` — Virtual joysticks, action buttons, and mobile-style HUD layout.
- `Core/UI/ModdedUiAdapter.cs` — Mobile-friendly UI scaling for vanilla and modded interfaces.

## Building
Requires a tModLoader 1.4.4+ environment with .NET 8 SDK. Open this folder in tModLoader's Mod Sources and build from the in-game menu or via `dotnet build`.

## Status
Initial scaffold (`0.1.0`). Not yet compiled in this environment (`.NET SDK` is not installed here).
