# Walking Skeleton — tmod-mobile

**Phase:** 1
**Generated:** 2026-12-24

## Capability Proven End-to-End

> A player running `tmod-mobile` in RALauncher on `SM-A736B` (`2400x1080`, High DPI) can launch a CI-compiled, pure `side = Client` `.tmod` with zero external launcher overlay, navigate Terraria's Title Screen and `ModConfig` by real SDL2 multi-touch (automatic silent Touch ↔ Mouse/KB switching), and toggle the off-by-default Input Diagnostic Overlay to verify multi-finger IDs, resolution-independent safe-area scaling (`720p–1080p`), and HUD-layer ownership locking live.

## Architectural Decisions

| Decision | Choice | Rationale |
|---|---|---|
| Target platform | `tModLoader 1.4.4.9+2026.10.3.1` (`net8.0`, `AnyCPU`, `side = Client`) | Exact version running on `SM-A736B` RALauncher (`.NET 10.0.4` ARM64); forward-compatible IL runs on desktop `.NET 8` and Android ARM64 without server-side hooks. |
| Build & CI pipeline | GitHub Actions (`ubuntu-latest`) with pinned `v2026.10.3.1` `tModLoader.zip` + `dotnet test` + headless `dotnet tModLoader.dll -build` | Android dev device has ~3.7 GB free and prohibits local `.NET SDK`; CI compiles, tests, and uploads `.tmod` artifact downloadable via `gh`. |
| Architecture layers | 4 strict layers: `Native Input Bridge` (`Core/Touch/`) → `Pure Domain Core` (`Domain/Input/`) → `Terraria Runtime Adapter` (`Core/Input/`) → `UI & Presentation` (`Core/Debug/`, Phases 2–5 UI) | Isolates pure math/routing logic from Terraria/FNA/SDL2 so xUnit verifies invariants in CI without launching a game window. |
| Native multi-touch & suppression | `SDL_AddEventWatch` (statically pinned `SDL_EventFilter` + `ConcurrentQueue<RawTouchEvent>`), `SDL_HINT_TOUCH_MOUSE_EVENTS = "0"` in Touch Mode (restored to `"1"` on `Unload()` and Mouse/KB mode), unclaimed primary finger mapped to cursor + left-click (`D-08`) | Delivers true simultaneous multi-finger input without GC crashes or synthetic mouse double-firing while keeping menus navigable immediately in Phase 1. |
| Input mode switching | 100% automatic silent Touch ↔ Mouse/Keyboard switching mirroring vanilla `PlayerInput.UsingGamepad`, zero manual toggle enum/keybind/button (`D-01..D-04`) | Matches user's mental model of vanilla Terraria Keyboard ↔ Gamepad switching and keeps `MobileConfig` minimal. |
| Coordinate & responsive layout | `CoordinateMapper` (`Norm 0..1 → Screen → UI → World`) with `ResponsiveScale = Clamp(viewportHeight / 1080f, 0.5f, 2.5f)` and symmetric `%` safe-area margins (`4%` H / `3%` V defaults for `20:9`) (`D-09`, `D-10`) | Guarantees identical physical visual size and accurate touch alignment across all 5 device resolutions (`1600x720..2400x1080`) for Phases 1–5. |
| Directory layout | `Domain/Input/*`, `Core/Touch/*`, `Core/Input/*`, `Core/Debug/*`, `Common/Config/*`, `tests/tModMobile.Domain.Tests/*`, `.github/workflows/build.yml` | Clean separation between pure domain source-linked into xUnit (`tests/` excluded from `tmod-mobile.csproj` and `buildIgnore`) and tML runtime code. |
| Test strategy | `xUnit 2.9.3` in `tests/tModMobile.Domain.Tests/` source-linking `../../Domain/**/*.cs`, executed in GitHub Actions only | Zero `tModLoader.targets` interference, fast (< 5s) pure C# test runs in CI, zero test DLLs inside `.tmod`. |
| Deployment target | Public GitHub repo `ggxrc/tmod-mobile` (`master` only) → CI `.tmod` artifact → `gh run download` → `/sdcard/RALauncher/Terraria/tModLoader/Mods/` | Reproducible artifact loop matching `ENVIRONMENT.md`. |

## Stack Touched in Phase 1

- [x] Project scaffold & hygiene (`build.txt`, `tmod-mobile.csproj`, trimmed `MobileConfig`, deleted `0.1.0` placeholder HUD/UI files)
- [x] Pure domain core & unit tests (`Domain/Input/*`, `tests/tModMobile.Domain.Tests/*`)
- [x] Automated CI build, test & packaging (`.github/workflows/build.yml`, `ggxrc/tmod-mobile`)
- [x] Native input bridge & runtime adapter (`SdlTouchBridge`, `PointerFallbackSource`, `InputModeManager`, `TouchEngineSystem`, `InputInjector`, `MobileControlPlayer`)
- [x] Interactive UI & live verification (`DiagnosticOverlaySystem` on both Title Menu and in-game, `"HUD Claim Test"` interactive box, RALauncher `SM-A736B` verification)

## Out of Scope (Deferred to Later Slices)

- Original authorial pixel-art UI atlas (`Assets/UI/*.png`), virtual joysticks, action/quick buttons, touch hotbar, pinch-to-zoom, minimap (Phase 2)
- In-game Touch Controls Editor, 4+ JSON layout profiles, custom `ModKeybind` touch buttons (Phase 3)
- Universal Mod UI Adapter, full gesture-to-UI scrolling/long-press right-click, `SDL_StartTextInput` IME virtual keyboard & mirror bar, Virtual Cursor/Hover fallback (Phase 4)
- Tabbed Mobile Inventory, crafting, equipment/loadouts, housing, bestiary, chests, NPC shops, and full mobile main menus (Phase 5)

## Subsequent Slice Plan

Each later phase adds one vertical slice on top of this skeleton without altering its architectural decisions:

- **Phase 2:** Terraria Mobile 1.4.4 Gameplay HUD & Authorial Pixel-Art Atlas (consumes `CoordinateMapper`, `FingerRouter`, `JoystickKinematics`, `GestureRecognizer`, `MobileControlPlayer`, and `InputIntent`)
- **Phase 3:** Touch Controls Editor, Layout Profiles & Custom ModKeybind Buttons (adds JSON profile store, editor overlay claiming `TouchLayer.Editor`, and `KeybindLoader.Keybinds` picker)
- **Phase 4:** Universal Mod UI Adapter, Virtual Keyboard & Virtual Cursor Fallback (expands `TouchLayer.Ui` gesture translation, safe-area framing, `SDL_StartTextInput` IME bridge, and floating hover cursor)
- **Phase 5:** Faithful Mobile Inventory, Containers & Menus (replaces vanilla inventory/containers/menus while preserving `"Vanilla: Inventory"` anchor and all unknown `GameInterfaceLayer` entries)
