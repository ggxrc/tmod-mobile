# Project Research Summary

**Project:** tmod-mobile
**Domain:** Client-side tModLoader 1.4.4.9+ Terraria Mobile UI clone & universal touchscreen mod (desktop + Android ARM64 via RALauncher)
**Researched:** 2026-12-24
**Confidence:** HIGH

## Executive Summary

`tmod-mobile` is a pure client-side (`side = Client`, `ConfigScope.ClientSide`) tModLoader `1.4.4.9+` mod that replicates Terraria Mobile 1.4.4's dual-stick HUD, controls editor, tabbed inventory, and menus while universally adapting native tModLoader screens and third-party modded UIs (Magic Storage, Recipe Browser, Boss Checklist, Calamity, Thorium, Fargo's) for touchscreens. Because the Android test device (`SM-A736B`, `2400x1080`, ~367 DPI, RALauncher running `.NET 10.0.4` and `SDL v2.32.10`) has tight local storage and no local `.NET SDK`, the recommended workflow compiles, tests, and packages `.tmod` artifacts headlessly in GitHub Actions (`ubuntu-latest`) pinned to the official `tModLoader v2026.10.3.1` release.

The core architectural recommendation is a strict **four-layer split**: (1) an allocation-free **Native Input Bridge** using `SDL_AddEventWatch` to capture genuine multi-touch `SDL_FINGER*` events forwarded by RALauncher (`sdl2->native-touch`), (2) a **Pure Domain Core** (`Domain/`) with zero Terraria/FNA/SDL2 references so finger routing, gesture recognition, joystick math, coordinate mapping, and layout serialization are fully unit-tested via xUnit in CI, (3) a **Terraria Runtime Adapter** that injects resolved `InputIntent` snapshots through `PostUpdateInput`, `ModPlayer.SetControls`, and `PlayerInput.Triggers.Current.KeyStatus` without mutating global `Main.UIScaleWanted`, and (4) a **UI & Asset Layer** built from original Terraria-style pixel art (`SamplerState.PointClamp`) plus vanilla runtime `TextureAssets`.

The highest technical risks are all at the native/input boundary: SDL2 touch-to-mouse double-firing (`SDL_HINT_TOUCH_MOUSE_EVENTS`), GC collection or off-thread crashes on `SDL_AddEventWatch` delegates, High DPI coordinate mismatches across RALauncher's `renderscale`/`fullscreen` patches, input execution order bugs in `PostUpdateInput` vs `SetControls`, Android IME focus loops / keyboard occlusion during `SDL_StartTextInput`, and breaking third-party mods by clearing `GameInterfaceLayer` entries or hijacking `Main.UIScaleWanted`. Addressing the CI pipeline, pure math layer, and SDL2 multi-touch contract in Phase 1 eliminates the costliest rework before any UI widgets are built.

## Key Findings

### Recommended Stack

See [STACK.md](file:///root/repo/tmod-mobile/.planning/research/STACK.md) for full details, alternatives, and version matrix.

**Core technologies:**
- **tModLoader `1.4.4.9+2026.10.3.1` (GoG mode)** — Matches the exact runtime verified on the target Android test device (RALauncher) and ships as a headless `tModLoader.zip` release for CI without Steam.
- **.NET `net8.0` (`AnyCPU`, `LangVersion=latest`, `Nullable=enable`)** — Required target framework for `tModLoader.targets`; compiled IL runs forward-compatibly on RALauncher's `.NET 10.0.4` ARM64 runtime.
- **Bundled FNA + SDL2 (`SDL v2.32.10`, `FNA3D v25.11.0`, `FAudio v25.12.0`)** — Captures true multi-touch finger IDs (`SDL_FINGERDOWN`/`MOTION`/`UP`) and drives the OS virtual keyboard (`SDL_StartTextInput` / `SDL_StopTextInput`) cross-platform.
- **MonoMod (`On_*` / `IL_*` HookGen bundled in tML 1.4.4)** — Preferred for targeted vanilla UI replacements (`On_*`) while keeping unknown third-party mod hooks intact.
- **GitHub Actions (`ubuntu-latest`) + `gh` CLI** — Runs `dotnet test` on pure C# logic and headless `dotnet tModLoader.dll -build` to produce `.tmod` artifacts with `0 MB` extra local SDK overhead.
- **`System.Text.Json` (built-in) + `xUnit` (`2.9.3`)** — Zero-dependency layout profile persistence inside the mod and isolated unit testing in `tests/tModMobile.Domain.Tests/` (excluded via `buildIgnore`).

**Avoid:** Unpinned lambda delegates in `SDL_AddEventWatch`, local `.NET SDK`/Gradle installs, ripped Terraria Mobile APK assets, `side = Both` / `ModPacket`, `Mouse.GetState()` as primary input, `SamplerState.LinearClamp` on pixel-art UI, and bundled third-party NuGet DLLs inside `.tmod`.

### Expected Features

See [FEATURES.md](file:///root/repo/tmod-mobile/.planning/research/FEATURES.md) for the complete matrix and dependency graph.

**Must have (table stakes — v1):**
- **Native multi-touch engine + auto/manual Touch ↔ Mouse/KB switching** — Simultaneous move + aim + jump + mod keybinds with clean takeover when RALauncher's overlay is disabled.
- **Faithful Terraria Mobile 1.4.4 Gameplay HUD** — Fixed/dynamic movement stick (swipe-up jump, double-tap dash, swipe-down drop), Aim/Use stick (`Aim Only` vs `Aim & Use` + auto-swing), Jump, Grapple stick/button, Interact, Smart Cursor, Lock-On, Quick Heal/Mana/Buff/Mount, horizontal/vertical Touch Hotbar, pinch-to-zoom, touch minimap/fullscreen map, and safe-area/cutout padding.
- **In-game Touch Controls Editor + 4+ layout profiles** — Drag, resize, opacity, add/remove palette, Apply/Cancel/Reset, Cycle Profile button, and configurable swipe behaviors.
- **Universal Mod UI Adapter + Virtual Keyboard + Virtual Cursor fallback** — Tap=left-click, long-press=right-click, drag=scroll/pan, automatic `SDL_StartTextInput` + manual keyboard toggle, non-destructive scaling/safe-area clamping, preservation of all unknown `GameInterfaceLayer` entries, and toggleable Virtual Cursor/Hover mode.
- **Faithful Mobile Inventory, Menus & Item Manipulation** — Tabbed Inventory / Crafting / Equipment & Loadouts / Housing / Bestiary, tap/double-tap/drag item manipulation (Split, Trash, Quick Stack, Favorite, Sort), touch-adapted Chests, NPC Shops, and Main Menus (Title, Player/World Select & Creation, Settings).
- **Original Terraria-style pixel-art UI + vanilla runtime `TextureAssets`** — Zero placeholder `MagicPixel` rectangles and zero copyrighted APK assets.
- **HUD auto-hide during UI screens + optional Input Diagnostic Overlay (off by default)** — Clean UX and fast on-device verification.

**Should have (competitive differentiators):**
- **Custom touch buttons bound directly to any `ModKeybind` (`KeybindLoader.Keybinds`)** — Include in v1 editor; eliminates brittle keycode hacks for Calamity, Thorium, Fargo's, etc.
- **Per-modpack / per-class named profiles + JSON export/import** — Defer to v1.x after core validation.
- **Collapsible edge mod toggle dock & compact pinned touch tooltip card** — Defer to v1.x once real modpack clutter is tested on device.
- **Dynamic cooldown/charge highlights & per-mod scale/offset overrides** — Defer to v1.x.

**Defer (v2+ / Anti-features):**
- Community preset sharing backend, Gamepad + Touch hybrid mode, custom in-game software keyboard theme.
- **Never build:** ripped APK assets, per-mod hardcoded UI rewrites (Magic Storage/Calamity clones), deleting unknown `GameInterfaceLayer`s, server-side combat tweaks/`ModPacket`, or 3+ finger combat gesture chords that collide with Android OS gestures.

### Architecture Approach

See [ARCHITECTURE.md](file:///root/repo/tmod-mobile/.planning/research/ARCHITECTURE.md) for diagrams, exact coordinate transform formulas, and code patterns.

The mod uses a strict **four-layer vertical architecture** separating native SDL2 glue, pure testable logic, Terraria runtime adapters, and UI presentation:

1. **`Native Input Bridge` (`Core/Touch/`)** — `SdlTouchBridge` registers a static GC-pinned `SDL_EventFilter` via `SDL_AddEventWatch`, disables duplicate synthetic mouse events (`SDL_HINT_TOUCH_MOUSE_EVENTS = "0"`) in Touch Mode, and pushes value-type `RawTouchEvent` structs into a `ConcurrentQueue`. `PointerFallbackSource` handles desktop Mouse/KB fallback.
2. **`Pure Domain Core` (`Domain/`)** — Zero Terraria/FNA/SDL2 dependencies; source-linked into `tests/tModMobile.Domain.Tests/`. Houses `CoordinateMapper`, `FingerRouter` (per-`fingerId` ownership lock across Editor > UI > HUD > Map > World), `GestureRecognizer` (tap, long-press, drag/scroll, pinch), `JoystickKinematics`, `LayoutProfileStore`, and `ViewportBoundsAdapter`.
3. **`Terraria Runtime Adapter` (`Core/Input/`, `Core/UI/`)** — `InputInjector` and `MobileControlPlayer` drain the queue in `PostUpdateInput()`, set `mouseInterface = true` on HUD claims, and inject movement/actions inside `ModPlayer.SetControls()` plus arbitrary `ModKeybind` states via `PlayerInput.Triggers.Current.KeyStatus`. `TextInputBridge` edge-triggers `SDL_StartTextInput` / `SDL_StopTextInput`.
4. **`UI & Presentation Layer` (`Core/HUD/`, `Core/Editor/`, `Core/Screens/`, `Core/UI/`, `Core/Assets/`)** — `MobileHudSystem`, `ControlsEditorSystem`, `MobileScreensSystem`, `ModdedUiAdapter` + `VirtualCursorOverlay`, and `AssetAtlas`. Always keeps unknown `GameInterfaceLayer` entries intact and preserves named vanilla anchors (e.g., `"Vanilla: Inventory"`, `"Vanilla: Mouse Text"`).

### Critical Pitfalls

See [PITFALLS.md](file:///root/repo/tmod-mobile/.planning/research/PITFALLS.md) for full warning signs, recovery steps, and the verification checklist.

1. **SDL2 touch-to-mouse double-firing** — Suppress `SDL_HINT_TOUCH_MOUSE_EVENTS = "0"` while in Touch Mode (restore to `"1"` on `Unload()` and Mouse/KB mode), filter `SDL_TOUCH_MOUSEID` as defense-in-depth, and lock each `fingerId` from `DOWN` through `UP` so HUD touches never leak into the world.
2. **`SDL_AddEventWatch` GC collection & thread-safety crashes** — Store `SDL_EventFilter` in a `static` field, unregister with `SDL_DelEventWatch` in `Unload()`, keep the callback allocation-free writing only structs to `ConcurrentQueue`, and drain strictly on the main thread in `PostUpdateInput()`.
3. **Coordinate space & High DPI mismatches** — Centralize all transforms in one unit-tested `CoordinateMapper` (`Normalized 0..1 → Screen → UI → World`), never manually multiply by `Main.UIScale` inside `InterfaceScaleType.UI` layers, and verify against RALauncher's `renderscale`, camera zoom, `gravDir == -1`, and SM-A736B safe-area insets.
4. **Input execution order bugs** — Hit-test HUD controls in `PostUpdateInput()` against cached layout rects, apply player controls in `ModPlayer.SetControls()` (respecting debuffs like Confused/Frozen), use explicit pulse flags for one-shot actions, and pass real `GameTime` instead of `new GameTime()`.
5. **Breaking third-party mods (`Main.UIScaleWanted` & layer removal)** — Remove the existing scaffold's global mutation of `Main.UIScaleWanted` in `ModdedUiAdapter.cs`; never delete or rename vanilla `GameInterfaceLayer` strings; rely on gesture translation, non-destructive scaling, and the optional Virtual Cursor fallback.
6. **Android IME focus loops & occluded text boxes** — Edge-trigger `SDL_StartTextInput` / `SDL_StopTextInput` with ~300 ms debounce, call `SDL_SetTextInputRect`, and display a top-docked input mirror bar (with Confirm/Cancel buttons) whenever the target field sits behind the soft keyboard.
7. **Headless CI `.tmod` packaging & version mismatch** — Pin `tModLoader v2026.10.3.1` in GitHub Actions, run `dotnet tModLoader.dll -build` (collecting `.tmod` from `$HOME/.local/share/Terraria/tModLoader/Mods/`), remove silent `Condition="Exists(...)"` traps, and expand `buildIgnore` immediately to exclude `ENVIRONMENT.md`, `.planning/*`, `.github/*`, and `tests/*`.

## Implications for Roadmap

Based on dependencies, architecture boundaries, and risk mitigation, a **5-phase vertical-slice roadmap** is recommended. Every phase delivers a CI-compiled `.tmod` artifact testable live on RALauncher (`SM-A736B`).

### Phase 1: CI Pipeline, Pure Domain Core & Native Multi-Touch Engine
**Rationale:** Fixes the broken 0.1.0 single-pointer foundation and establishes the automated headless build/test loop before any UI widgets depend on it.
**Delivers:** GitHub Actions workflow (`dotnet test` + pinned `tModLoader v2026.10.3.1` `-build` + `.tmod` artifact hygiene), `build.txt` `buildIgnore` cleanup, `Domain/Input/*` (`RawTouchEvent`, `CoordinateMapper`, `FingerRouter`, `GestureRecognizer`, `JoystickKinematics`, `InputIntent`) with xUnit tests, `SdlTouchBridge`, `InputModeManager` (Touch ↔ Mouse/KB auto/manual), `InputInjector` / `MobileControlPlayer`, and an off-by-default Input Diagnostic Overlay.
**Addresses:** Native multi-touch input, mode switching, exclusive takeover, diagnostic overlay.
**Uses:** `.NET 8.0`, `tModLoader v2026.10.3.1`, `SDL2.SDL` (`SDL_AddEventWatch`), `xUnit 2.9.3`, GitHub Actions.
**Avoids:** Pitfalls 1, 2, 3, 4, and 7 (double-firing, GC crashes, coordinate drift, execution order, CI packaging/leakage).

### Phase 2: Terraria Mobile 1.4.4 Gameplay HUD & Core Action Controls
**Rationale:** Core combat and exploration controls require the verified multi-touch engine and `CoordinateMapper` from Phase 1, and must exist as addressable widgets before the Controls Editor can manipulate them.
**Delivers:** `AssetAtlas` (original pixel-art UI textures with `SamplerState.PointClamp` + vanilla runtime `TextureAssets`), `MobileHudSystem` / `MobileHudState`, fixed/dynamic movement stick (swipe-up jump, double-tap dash, swipe-down drop), Aim/Use stick (`Aim Only` vs `Aim & Use` + auto-swing), Jump, Grapple stick/button, Interact, Smart Cursor, Lock-On, Quick Heal/Mana/Buff/Mount, horizontal/vertical Touch Hotbar, pinch-to-zoom, touch minimap/fullscreen map, safe-area insets, and HUD auto-hide when UI screens open.
**Addresses:** All faithful Terraria Mobile 1.4.4 gameplay HUD table stakes.
**Implements:** `Core/HUD/*`, `Core/Assets/AssetAtlas.cs`.
**Avoids:** Pitfall 3 (safe-area/DPI anchoring), Pitfall 4 (real `GameTime` & `SetControls` debuff safety), and unbatched draw-call / `MagicPixel` debt.

### Phase 3: Touch Controls Editor, Profiles & Custom `ModKeybind` Buttons
**Rationale:** Controls must be addressable descriptors first (Phase 2); layering the editor and `ModKeybind` discovery next unlocks full customization for modded combat (Calamity, Thorium, Fargo's) before tackling complex third-party windows.
**Delivers:** `Domain/Layout/*` (`ControlLayout`, `LayoutProfileStore` using strict `System.Text.Json`), `ControlsEditorSystem` (drag, resize, opacity, grid snap, add/remove palette, Apply/Cancel/Reset, swipe behavior toggles), 4+ saved layout profiles with on-screen Cycle Profile button, and `ModKeybindBridge` + `KeybindPickerState` reading `KeybindLoader.Keybinds`.
**Addresses:** Touch Controls Editor, multiple profiles, custom `ModKeybind` buttons.
**Avoids:** Hardcoded pixel offsets, unsafe JSON deserialization, and brittle raw-keycode emulation for mod keybinds.

### Phase 4: Universal Mod UI Adapter, Virtual Keyboard & Virtual Cursor Fallback
**Rationale:** Makes native tModLoader screens (Mod Browser, Manage Mods, Mod Configs, Chat) and arbitrary third-party UIs (Magic Storage, Recipe Browser, Boss Checklist) fully usable on touch without mutating global `Main.UIScaleWanted` or writing fragile per-mod clones.
**Delivers:** `ModdedUiAdapter` (removes global `Main.UIScaleWanted` mutation; preserves all unknown `GameInterfaceLayer`s; translates tap→left-click, long-press→right-click with hold ring, drag→scroll), `ViewportBoundsAdapter`, `TextInputBridge` (edge-triggered `SDL_StartTextInput` / `SDL_StopTextInput` + debounce + `SDL_SetTextInputRect` + top-docked input mirror overlay + manual keyboard toggle), and `VirtualCursorOverlay` (draggable cursor + hover + L/R/drag-lock buttons).
**Addresses:** Universal mod UI compatibility, native tML menus, automatic virtual keyboard, hover/cursor fallback.
**Avoids:** Pitfalls 5 and 6 (third-party mod breakage, IME focus loops & occluded inputs).

### Phase 5: Faithful Mobile Inventory, Crafting, Containers & Menus
**Rationale:** Builds the high-complexity screen replacements on top of the proven gesture translation, virtual keyboard, and pixel-art atlas from Phases 1–4, keeping `"Vanilla: Inventory"` and other layer anchors intact so adjacent mods continue working seamlessly.
**Delivers:** `MobileScreensSystem`, tabbed Mobile Inventory shell (Inventory, Crafting, Equipment & Loadouts 1–3, Housing, Bestiary/Journey, Mod tab hook), touch item manipulation (tap select, double-tap/drag move, Split Stack slider, Trash, Quick Stack/Deposit/Loot/Restock, Favorite lock, Sort), touch-adapted Chests & NPC Shops, and touch-adapted Main Menus (Title, Player/World Select & Creation, Settings).
**Addresses:** Remaining Terraria Mobile 1.4.4 UI parity table stakes.
**Avoids:** Pitfall 5 (never deletes/renames vanilla `GameInterfaceLayer` anchor names; preserves pure `side = Client`).

### Phase Ordering Rationale

- **Dependency chain:** Native multi-touch + pure math (Phase 1) → addressable HUD widgets (Phase 2) → editor/profiles/`ModKeybind` (Phase 3) → universal UI/IME adapter (Phase 4) → full inventory/menu replacements (Phase 5).
- **Risk front-loading:** Every critical hardware/CI/native-interop pitfall is tested and proven on `SM-A736B` inside Phase 1, avoiding wasted UI work on top of broken input or packaging.
- **Compatibility safety:** Removing the global `Main.UIScaleWanted` bug and enforcing non-destructive `GameInterfaceLayer` handling before Phase 5 prevents breaking third-party modpacks.

### Research Flags

Phases likely needing deeper research/verification during planning or early execution:
- **Phase 1:** Verify exact headless `dotnet tModLoader.dll -build` output behavior and PNG asset handling on `ubuntu-latest` (no GPU context; fallback `xvfb-run` if FNA3D complains). Also verify live on `SM-A736B` whether RALauncher's `renderscale`/`fullscreen` patches alter `Main.screenWidth/Height` relative to normalized `SDL_FINGER*` coordinates and whether `androidfix` injects synthetic mouse events upstream of `SDL_HINT_TOUCH_MOUSE_EVENTS`.
- **Phase 4:** Verify `UISearchBar` / mod text-box focus detection heuristics without heavy per-frame reflection, and validate Android Gboard/Samsung Keyboard IME behavior (including Portuguese accented chars `ã`, `é`, `ç`) with `SDL_SetTextInputRect` and the top input mirror overlay on `SM-A736B`.

Phases with standard patterns (skip deep research-phase):
- **Phase 2:** Well-documented Terraria Mobile 1.4.4 control behaviors and standard `ModPlayer.SetControls` / `TextureAssets` APIs.
- **Phase 3:** Standard `System.Text.Json` schema storage, drag/resize UI state machine, and documented `KeybindLoader.Keybinds` enumeration.
- **Phase 5:** Established Terraria inventory/recipe/chest/shop APIs (`Main.LocalPlayer.inventory`, `Recipe`, `Chest`, `NPC`), constrained mainly by clean UX and preserving layer anchor names.

## Confidence Assessment

| Area | Confidence | Notes |
|------|------------|-------|
| Stack | HIGH | Runtime versions verified on device (`tML 1.4.4.9+2026.10.3.1`, `.NET 10.0.4`, `SDL v2.32.10`, `FNA3D v25.11.0`); NuGet & SDL2 APIs confirmed from official docs. Minor caveat on headless Linux CI FNA3D graphics context. |
| Features | HIGH | Official Terraria Mobile 1.4.4 parity well documented; RALauncher overlay conflict and mod ecosystem needs clearly mapped. |
| Architecture | HIGH | Four-layer separation (`Domain` pure C# vs `Core` tML/SDL2) follows established FNA/SDL2 and tModLoader 1.4.4+ patterns. |
| Pitfalls | HIGH | Core SDL2/FNA/tML failure modes verified against official docs and current repo scaffold audit; RALauncher `renderscale` + `SDL_HINT_TOUCH_MOUSE_EVENTS` interaction rated MEDIUM until verified on device in Phase 1. |

**Overall confidence:** HIGH

### Gaps to Address

- **Headless CI PNG/tModLoader build:** Confirm exact `tModLoader.zip` release asset tag (`v2026.10.3.1`), CLI `-build` flags, and output path (`$HOME/.local/share/Terraria/tModLoader/Mods/`) on the first Phase 1 GitHub Actions run.
- **RALauncher `renderscale` & upstream synthetic mouse:** Measure live normalized `SDL_FINGER*` coordinates vs `Main.screenWidth/Height` vs `GraphicsDevice.Viewport` in Phase 1 using the diagnostic overlay and `touch-android.log`.
- **Android IME non-ASCII & resize loop:** Validate `SDL_StartTextInput` + `SDL_SetTextInputRect` + top-docked input mirror bar on `SM-A736B` with real Gboard/Samsung Keyboard input (`ã`, `é`, Backspace, Enter, Escape) in Phase 4.
- **Mods polling raw `Keyboard.GetState()`:** Document and optionally provide a lightweight manual key-event fallback for the small subset of mods that bypass `ModKeybind` and `Main.GetInputText`.

## Sources

### Primary (HIGH confidence)
- Local device & repo audit (`ENVIRONMENT.md`, `PROJECT.md`, `tmod-mobile.csproj`, `build.txt`, `Core/Touch/TouchInputSystem.cs`, `Core/HUD/MobileHudSystem.cs`, `Core/UI/ModdedUiAdapter.cs`) — RALauncher runtime, `sdl2->native-touch`, `SM-A736B` `2400x1080`
- [tModLoader GitHub Releases](https://github.com/tModLoader/tModLoader/releases) & [tModLoader Docs](https://docs.tmodloader.net/) — `v2026.10.3.1`, `ModSystem`, `ModPlayer.SetControls`, `ModifyInterfaceLayers`, `KeybindLoader`, `ModConfig`, `UIPanel`
- [SDL2 Official Wiki](https://wiki.libsdl.org/SDL2/SDL_AddEventWatch) — `SDL_AddEventWatch`, `SDL_TouchFingerEvent`, `SDL_HINT_TOUCH_MOUSE_EVENTS`, `SDL_StartTextInput`, `SDL_SetTextInputRect`
- [FNA GitHub](https://github.com/FNA-XNA/FNA) — `SDL2_FNAPlatform`, `TouchPanel`, `TextInputEXT`
- NuGet — `Microsoft.NET.Test.Sdk` (`18.13.0`), `xunit` (`2.9.3`), `xunit.v3` (`4.0.4`), `xunit.runner.visualstudio` (`4.0.2`)

### Secondary (MEDIUM confidence)
- tModLoader headless `-build` CLI workflow conventions on Linux CI (to be confirmed on first CI run)
- Terraria Mobile 1.4.4 forums & Wiki — Touch Controls Editor, Aim & Use modes, layout profiles, quick stack, swipe gestures
- Community reports on running Magic Storage, Recipe Browser, Boss Checklist, and Calamity on Android tModLoader launchers

---
*Research completed: 2026-12-24*
*Ready for roadmap: yes*
