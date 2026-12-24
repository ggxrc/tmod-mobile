# tmod-mobile

## What This Is

`tmod-mobile` is a 100% client-side **tModLoader (1.4.4.9+ / 2026.10+)** mod that faithfully clones the **Terraria Mobile 1.4.4** interface and touchscreen gameplay experience, extends it with mod-friendly controls (custom touch buttons for any mod keybind and an in-game Touch Controls Editor), and universally adapts every vanilla, native tModLoader, and third-party modded UI for touchscreen devices. It is built for players running tModLoader on Android phones (via RALauncher) as well as touch-enabled PCs, tablets, and handhelds.

## Core Value

A player on a phone or touchscreen device can play tModLoader end-to-end — from title screens and Mod Browser through combat, bosses, inventory, crafting, and complex modded UIs — with authentic Terraria Mobile responsiveness and zero blocked or unusable interfaces.

## Requirements

### Validated

(None yet — ship to validate. An uncompiled 6-file `0.1.0` placeholder scaffold currently exists in the repository and has not been built or tested on device.)

### Active

- [ ] **Native Multi-Touch & Input Engine**: Read real SDL2 multi-touch (`SDL_FINGER*` / FNA touch events) with pointer fallback, completely replacing external launcher overlays (such as RALauncher's overlay) when active, and supporting automatic/manual switching between Touch and Mouse/Keyboard modes across Android (RALauncher) and touch PCs/tablets.
- [ ] **Faithful Terraria Mobile 1.4.4 Gameplay HUD & Controls**: Implement authentic Terraria Mobile 1.4.4 dual virtual joysticks (movement + aim/use with aim-only / aim-and-use modes, auto-swing, smart cursor, lock-on), action buttons (jump, grapple, mount, quick heal/mana/buff, interact), touch-friendly hotbar, pinch-to-zoom, and touch minimap/fullscreen map.
- [ ] **In-Game Touch Controls Editor & Mod Keybind Buttons**: Provide an in-game Terraria Mobile-style layout editor (drag, resize, opacity, add/remove controls, multiple saved profiles) where players can also bind any installed mod's `ModKeybind` actions (e.g., Calamity, Thorium, Fargo's) to customizable touch buttons.
- [ ] **Faithful Terraria Mobile 1.4.4 Inventory, Menus & Game Screens**: Deliver mobile-faithful tabbed inventory, crafting, equipment, housing, chests, NPC shops, and touch-adapted main menus (title, player/world select and creation, settings).
- [ ] **Universal Adaptation of Vanilla, tML Native & Modded UIs**: Automatically make tModLoader native screens (Mod Browser, Manage Mods, Mod Configs) and arbitrary third-party mod UIs (`UIState`/`UIElement` and `LegacyGameInterfaceLayer`, e.g., Magic Storage, Recipe Browser, Boss Checklist, Calamity UIs) usable via responsive scaling/framing, universal touch gestures (tap = left click, long-press = right click, drag = drag/scroll), automatic virtual keyboard on any text input, preservation of all unknown interface layers, and an optional cursor/hover fallback mode for tiny or hover-dependent UIs.
- [ ] **Authentic Pixel-Art Visuals & Pure Client-Side Multiplayer**: Use original Terraria-matching pixel-art UI textures combined with vanilla Terraria runtime icons/assets (no copyrighted Terraria Mobile APK assets) and strictly enforce `side = Client` so players can join any vanilla or modded server.
- [ ] **Automated CI Build & RAL Device Verification Loop**: Provide a GitHub Actions workflow (`ubuntu-latest` x86_64) that compiles `net8.0`, runs automated unit tests, and packages a valid `.tmod` artifact for `tModLoader 1.4.4.9+2026.10.3.1`, supporting the `commit → push → CI build → download .tmod → deploy to RAL Mods → test on device` workflow.

### Out of Scope

- **Redistributing copyrighted Terraria Mobile APK assets** — Legally unacceptable for an open/distributable mod; use authorial Terraria-matching pixel art + Terraria's own built-in runtime icons instead.
- **Server-side mechanics or gameplay balance changes** — The mod must stay strictly `side = Client` so users can join any unmodified vanilla or modded multiplayer server.
- **Local `.NET SDK` / x86_64 emulation setup on the Android dev device** — Device storage is tight (~3.7 GB free); compilation, unit testing, and `.tmod` packaging run on GitHub Actions (`0 MB` local toolchain).
- **Forking or modifying RALauncher itself** — `tmod-mobile` must work as a standard `.tmod` file across any tModLoader 1.4.4+ installation (Android via RALauncher, Windows/Linux touch devices).

## Context

- **Primary Test Environment (Verified on Device)**: Samsung SM-A736B (Android 16, `2400x1080`, ~367 DPI, High DPI active) running **RALauncher (`com.app.ralaunch`)**, which executes **tModLoader `1.4.4.9+2026.10.3.1` (Stable, GoG mode)** natively on Android ARM64 over `.NET 10.0.4`, `SDL v2.32.10`, `FNA3D v25.11.0`, and `FAudio v25.12.0`.
- **Verified Native Touch Path in RALauncher**: RAL's `touch-android.log` confirms it forwards genuine multi-touch events directly to SDL2 (`sdl2->native-touch`, finger IDs + normalized `0..1` coordinates on the `2400x1080` surface) whenever its overlay does not consume the touch.
- **Existing Codebase**: Repository contains an initial 6-file C# scaffold (`0.1.0`, ~250 lines: `tModMobile.cs`, `Common/Config/MobileConfig.cs`, `Core/Touch/TouchInputSystem.cs`, `Core/HUD/MobileHudSystem.cs`, `Core/HUD/MobileHudState.cs`, `Core/UI/ModdedUiAdapter.cs`). It currently uses single-pointer `Mouse.GetState()` and placeholder `MagicPixel` rectangles, and has never been compiled or run.
- **Target Validation Scenarios**: Full vanilla gameplay loop (menus, character/world creation, bosses, inventory/chests/NPCs/crafting/map/zoom), native tML screens (Mod Browser, Manage Mods, Mod Configs + virtual keyboard), heavy-UI mods (Magic Storage, Recipe Browser, Boss Checklist), and large content mods with extra HUD elements and keybinds (Calamity, Thorium, Fargo's).
- **Development Workflow**: Commit on `master` → push to `origin` (authorized without asking) → build `.tmod` via GitHub Actions → download artifact via `gh` → deploy to `/sdcard/RALauncher/Terraria/tModLoader/Mods/` → test live in RALauncher and inspect `client.log` / `touch-android.log`.

## Constraints

- **Platform & Runtime**: Must target `tModLoader 1.4.4.9+2026.10.3.1` (`net8.0`, FNA/SDL2) and run cleanly on both `.NET 8` desktop runtimes and `.NET 10.0.4` Android ARM64 (RALauncher).
- **Client-Side Only**: `build.txt` must remain `side = Client`; zero `ModPacket` requirements or server-side hooks that block joining vanilla/modded servers.
- **Compatibility First**: Never delete, swallow, or break unknown `GameInterfaceLayer` entries or third-party mod `UIState`/`ModSystem` hooks.
- **Storage & Build**: Zero local `.NET SDK` installation on the dev device; all compilation/packaging happens in GitHub Actions (`ubuntu-latest`).
- **Git**: Commits always on `master`. Never commit `ENVIRONMENT.md`.
- **Visual Assets**: 100% original pixel art + vanilla Terraria runtime assets only.

## Key Decisions

| Decision | Rationale | Outcome |
|----------|-----------|---------|
| Faithful Terraria Mobile 1.4.4 clone + mod keybind extras | Gives players the proven Terraria Mobile ergonomics while solving modded Terraria's extra keybind needs | — Pending |
| Universal mod UI adaptation + optional cursor/hover fallback mode | Generic gestures/scaling cover most mod UIs, while a toggleable cursor/hover fallback guarantees even tiny or hover-dependent mod UIs stay 100% usable | — Pending |
| Real SDL2 multi-touch + in-game Controls Editor + Touch/Mouse switching | Multi-touch is essential for simultaneous move + aim + jump + mod keybinds; editor + auto/manual switching serves both RAL phones and touch PCs/tablets | — Pending |
| Authorial Terraria-style pixel art + vanilla internal icons | Achieves authentic Terraria Mobile look without redistributing copyrighted APK assets | — Pending |
| Option 2 build via GitHub Actions (`ubuntu-latest`) | Dev phone has ~3.7 GB free; CI compiles, tests, and produces official `.tmod` with 0 MB local toolchain | — Pending |

## Evolution

This document evolves at phase transitions and milestone boundaries.

**After each phase transition** (via `/gsd-transition`):
1. Requirements invalidated? → Move to Out of Scope with reason
2. Requirements validated? → Move to Validated with phase reference
3. New requirements emerged? → Add to Active
4. Decisions to log? → Add to Key Decisions
5. "What This Is" still accurate? → Update if drifted

**After each milestone** (via `/gsd-complete-milestone`):
1. Full review of all sections
2. Core Value check — still the right priority?
3. Audit Out of Scope — reasons still valid?
4. Update Context with current state

---
*Last updated: 2026-12-24 after initialization*
