<!-- GSD:project-start source:PROJECT.md -->

## Project

**tmod-mobile**

`tmod-mobile` is a 100% client-side **tModLoader (1.4.4.9+ / 2026.10+)** mod that faithfully clones the **Terraria Mobile 1.4.4** interface and touchscreen gameplay experience, extends it with mod-friendly controls (custom touch buttons for any mod keybind and an in-game Touch Controls Editor), and universally adapts every vanilla, native tModLoader, and third-party modded UI for touchscreen devices. It is built for players running tModLoader on Android phones (via RALauncher) as well as touch-enabled PCs, tablets, and handhelds.

**Core Value:** A player on a phone or touchscreen device can play tModLoader end-to-end — from title screens and Mod Browser through combat, bosses, inventory, crafting, and complex modded UIs — with authentic Terraria Mobile responsiveness and zero blocked or unusable interfaces.

### Constraints

- **Platform & Runtime**: Must target `tModLoader 1.4.4.9+2026.10.3.1` (`net8.0`, FNA/SDL2) and run cleanly on both `.NET 8` desktop runtimes and `.NET 10.0.4` Android ARM64 (RALauncher).
- **Client-Side Only**: `build.txt` must remain `side = Client`; zero `ModPacket` requirements or server-side hooks that block joining vanilla/modded servers.
- **Compatibility First**: Never delete, swallow, or break unknown `GameInterfaceLayer` entries or third-party mod `UIState`/`ModSystem` hooks.
- **Storage & Build**: Zero local `.NET SDK` installation on the dev device; all compilation/packaging happens in GitHub Actions (`ubuntu-latest`).
- **Git**: Commits always on `master`. Never commit `ENVIRONMENT.md`.
- **Visual Assets**: 100% original pixel art + vanilla Terraria runtime assets only.

<!-- GSD:project-end -->

<!-- GSD:stack-start source:research/STACK.md -->

## Technology Stack

## Recommended Stack

### Core Technologies

| Technology | Version | Purpose | Why Recommended |
|------------|---------|---------|-----------------|
| **tModLoader** | `1.4.4.9+2026.10.3.1` (Stable, GoG mode) | Target modding platform & API surface (`Terraria.ModLoader`, `Terraria.UI`, `Terraria.GameInput`) | Exact version verified running on the target Android test device (RALauncher) and available as an official GitHub release archive (`tModLoader.zip`) for headless CI builds without Steam. |
| **.NET Target / SDK** | `net8.0` (CI SDK `8.0.x`); runs on `.NET 10.0.4` on Android ARM64 | Compilation target (`tmod-mobile.csproj`), `LangVersion=latest`, `Nullable=enable`, `PlatformTarget=AnyCPU` | Standard target framework required by tModLoader 1.4.4 (`tModLoader.targets`). Compiled `AnyCPU` `net8.0` IL runs cleanly on both desktop `.NET 8` and RALauncher's `.NET 10.0.4` ARM64 runtime. |
| **FNA + SDL2 (bundled)** | `SDL v2.32.10`, `FNA3D v25.11.0`, `FAudio v25.12.0` (RALauncher runtime) | Real multi-touch input (`SDL_FINGERDOWN` / `SDL_FINGERMOTION` / `SDL_FINGERUP`), OS virtual keyboard (`SDL_StartTextInput` / `SDL_StopTextInput`), and rendering (`SpriteBatch` / `Texture2D`) | RALauncher forwards genuine native multi-touch events directly to SDL2 (`sdl2->native-touch`, finger IDs + normalized `0..1` coordinates) whenever its overlay does not consume the touch. Using SDL2 directly gives true simultaneous multi-touch (move + aim + jump + mod keybinds) and works across desktop touch devices. |
| **MonoMod (`RuntimeDetour` & `Cil`)** | Bundled with tModLoader 1.4.4 (`On_*` / `IL_*` HookGen) | Intercepting vanilla Terraria UI, input, and rendering methods (`On_Player`, `On_Main`, `IL_*`) | First-class hooking framework in tModLoader 1.4.4 (.NET 8) updated to modern `MonoMod.Core`. `IL_*` hooks preserve compatibility with third-party mods far better than full `On_*` replacements. |
| **GitHub Actions (`ubuntu-latest`)** | `actions/checkout@v4`, `actions/setup-dotnet@v4`, `actions/upload-artifact@v4` | Headless CI compilation, unit testing, and `.tmod` packaging | Keeps local Android dev device at `0 MB` extra `.NET SDK` toolchain overhead while producing reproducible `.tmod` artifacts downloadable via `gh`. |

### Supporting Libraries & Built-In APIs

| Library / API | Version | Purpose | When to Use |
|---------------|---------|---------|-------------|
| **`Terraria.ModLoader.ModSystem` / `ModPlayer`** | Bundled (tML 1.4.4) | Lifecycle hooks (`Load`, `Unload`, `PostUpdateInput`, `ModifyInterfaceLayers`, `ProcessTriggers`) | Core orchestration for HUD layers, input injection, interface layer adaptation, and keybind dispatch. |
| **`Terraria.ModLoader.Config.ModConfig`** | Bundled (tML 1.4.4) | Player-facing settings (`ConfigScope.ClientSide`) | User toggles (Touch/Mouse mode, HUD scale, opacity, hover fallback, debug overlay). Always strictly `ConfigScope.ClientSide`. |
| **`KeybindLoader` / `ModKeybind`** | Bundled (tML 1.4.4) | Discovering and triggering third-party mod keybinds | Allows the Touch Controls Editor to enumerate installed mods' registered `ModKeybind` actions (e.g., Calamity, Thorium, Fargo's) and expose them as customizable touch buttons. |
| **`Terraria.GameInput.PlayerInput` & `TriggersSet`** | Bundled (tML 1.4.4) | Injecting virtual joystick movement, jump, grapple, quick heal/mana/buff, smart cursor, and lock-on | Injecting gameplay actions cleanly without bypassing chat/text-input lockouts or breaking other mods' input hooks. |
| **`ReLogic.Content.Asset<Texture2D>` + `ModContent.Request<Texture2D>`** | Bundled (tML 1.4.4) | Loading original authorial pixel-art UI textures (`Assets/UI/*.png`) | Replaces `MagicPixel` placeholder rectangles with sharp, Terraria-matching pixel art. Always draw with `SamplerState.PointClamp`. |
| **`Terraria.GameContent.TextureAssets`** | Bundled (tML 1.4.4) | Reusing vanilla Terraria runtime icons (items, buffs, equipment slots, map, UI glyphs) | Avoids duplicating vanilla sprites and guarantees zero copyrighted Terraria Mobile APK assets are redistributed. |
| **`Terraria.UI.UIPanel` (9-slice)** | Bundled (tML 1.4.4) | Crisp scalable pixel-art panels (`customBackground`, `customBorder`, `customCornerSize`, `customBarSize`) | Use for touch-friendly menus, tabbed inventory frames, and editor panels. Set `customCornerSize` to match the actual corner pixel thickness of the pixel-art asset (not the vanilla default `12` if the texture is smaller). |
| **`System.Text.Json`** | Built-in (`net8.0` BCL) | Saving/loading custom Touch Controls Editor layout profiles | Zero extra NuGet dependency, fast, strict schema handling, avoids bundling extra DLLs inside `.tmod`. |
| **`Microsoft.Xna.Framework.Input.Touch.TouchPanel`** | Bundled (FNA) | Secondary multi-touch fallback | Use as fallback if direct `SDL_AddEventWatch` is unavailable or filtered on a specific desktop touch driver. |
| **xUnit (companion test project)** | `Microsoft.NET.Test.Sdk` `18.13.0`, `xunit` `2.9.3` (or `xunit.v3` `4.0.4`), `xunit.runner.visualstudio` `4.0.2` | Automated unit tests for pure C# touch/gesture/layout/state-machine logic | Run via `dotnet test` in GitHub Actions without launching Terraria/FNA. Keep tests strictly isolated in `tests/tModMobile.Tests/` and excluded from `.tmod` packaging. |

### Development Tools

| Tool | Purpose | Notes |
|------|---------|-------|
| **GitHub CLI (`gh`)** | Trigger/inspect CI runs and download built `.tmod` artifacts | Installed locally (`2.95.0`, authenticated as `ggxrc`). Supports the `commit → push → CI build → download .tmod → deploy → test` loop. |
| **`phone` (`/usr/local/bin/phone`)** | Shizuku `rish` bridge for inspecting device logs (`client.log`, `touch-android.log`, `dotnet-output.log`), screenshots, and `uiautomator` | Used solely for live verification on the Samsung SM-A736B running RALauncher. |
| **Authorial PNG Assets (`Assets/UI/*.png`)** | Crisp RGBA pixel-art textures for joysticks, action buttons, hotbar slots, tabs, and 9-slice panels | Produced offline with any pixel-art editor; zero runtime asset-generation libraries required. |
| **`.github/workflows/build.yml`** | Automated CI pipeline: `dotnet test` + headless `tModLoader.dll -build` + artifact upload | Uses official `tModLoader.zip` release (`v2026.10.3.1`); no Steam client required. |

## Headless `.tmod` Build Pipeline (GitHub Actions `ubuntu-latest`)

## Pure C# Unit Testing Architecture

- Finger state tracker & touch ownership arbiter (`TouchPointerTracker`)
- Gesture recognizer (tap, long-press, drag, scroll, pinch-to-zoom)
- Virtual joystick math (deadzone, clamping, aim-only vs aim-and-use vectors)
- 9-slice & responsive viewport/DPI scaling math
- Touch Controls Editor layout serialization & profile validation

## Alternatives Considered

| Recommended | Alternative | When to Use Alternative |
|-------------|-------------|-------------------------|
| **`SDL2.SDL` (`SDL_AddEventWatch` + `SDL_FINGER*`)** | FNA `TouchPanel.GetState()` only | Only if targeting an exotic platform where SDL2 event watching is blocked. On RALauncher (`SDL v2.32.10`), direct SDL2 finger events provide full finger IDs, exact normalized `0..1` coordinates, and immediate event-level interception before mouse emulation. |
| **Pure `System.Text.Json`** | `Newtonsoft.Json` | Only if you need polymorphic type metadata matching tModLoader's internal `ModConfig` serialization. For custom touch control layout profiles, `System.Text.Json` is built into `net8.0` and keeps `.tmod` leaner. |
| **`xunit` `2.9.3` (v2)** | `xunit.v3` `4.0.4` | Use `xunit.v3` if you want native AOT / standalone executable test runners and the latest xUnit API. `xunit` `2.9.3` is simpler, ubiquitous on `net8.0`, and has fewer breaking template changes. |
| **Separate `tests/tModMobile.Tests/` project** | Single-project conditional `<Compile Exclude>` | Only for tiny 1–2 file mods. A separate test project avoids tModLoader's MSBuild targets interfering with `dotnet test` and keeps `.tmod` packaging clean. |
| **`IL_*` MonoMod hooks** | `On_*` full detours | Use `On_*` when wrapping a method's entry/exit cleanly or replacing an entire vanilla UI draw pass (e.g., mobile inventory). Use `IL_*` for surgical changes inside shared vanilla methods so third-party mods keep working. |
| **Official `tModLoader.zip` in GitHub Actions** | Third-party GitHub Actions (e.g., `ModLoaderTools`) | Only if you want a pre-wrapped action and accept external action maintenance risk. Direct `curl` + `unzip` + `dotnet tModLoader.dll -build` is transparent, pinned to `v2026.10.3.1`, and easy to debug. |

## What NOT to Use

| Avoid | Why | Use Instead |
|-------|-----|-------------|
| **Inline lambda delegates in `SDL_AddEventWatch`** | Unmanaged SDL2 has no visibility into the .NET GC. Unrooted delegates get collected, causing `CallbackOnCollectedDelegate` exceptions or native segfaults when `SDL_FINGERDOWN` fires. | Store `SDL_EventFilter` in a `static` field (or `GCHandle.Alloc`), enqueue events into a thread-safe queue for the main thread, and call `SDL_DelEventWatch` in `Unload()`. |
| **Local `.NET SDK` / Gradle / Android SDK on dev device** | Device has ~3.7 GB free storage; explicitly prohibited by project constraints. | Compile, test, and package `.tmod` headlessly on GitHub Actions (`ubuntu-latest`). |
| **Terraria Mobile APK textures / sprites** | Copyrighted assets; legally unacceptable for an open/distributable mod. | Original Terraria-style pixel art PNGs (`Assets/UI/*.png`) + runtime vanilla `TextureAssets`. |
| **`side = Both` / `ConfigScope.ServerSide` / `ModPacket`** | Breaks pure client-side compatibility — blocks players from joining unmodified vanilla or modded servers. | Strictly `side = Client` in `build.txt` and `ConfigScope.ClientSide` in `ModConfig`. |
| **Single-pointer `Mouse.GetState()` as primary input** | Cannot represent simultaneous movement + aim + jump + mod keybinds (the current 0.1.0 placeholder's core limitation). | Multi-touch finger tracking from SDL2 `SDL_FINGER*` events, with `Mouse.GetState()` only as desktop/fallback mode. |
| **Deleting/swallowing unknown `GameInterfaceLayer` entries** | Breaks third-party mods (Magic Storage, Recipe Browser, Boss Checklist, Calamity HUDs, etc.). | Preserve all unknown layers; apply non-destructive scaling, framing, and universal touch-to-mouse gesture translation. |
| **`SamplerState.LinearClamp` on pixel-art UI** | Makes crisp pixel-art borders and icons look blurry/muddy at high DPI (`2400x1080`). | Always render custom pixel-art UI with `SamplerState.PointClamp`. |
| **Legacy 1.3/1.4.0 APIs (`ModLoader.GetTexture`, `On.Terraria.*`)** | Removed/renamed in tModLoader 1.4.4 (`net8.0`). | Use `ModContent.Request<Texture2D>`, `TextureAssets`, and `On_*` / `IL_*` HookGen classes (e.g., `On_Player.Jump`). |
| **Unnecessary bundled NuGet DLLs inside `.tmod`** | Inflates `.tmod` size and risks version conflicts with other mods or `.NET 10.0.4` Android ARM64 runtime. | Rely on tModLoader-bundled APIs and `net8.0` BCL (`System.Text.Json`, etc.). |

## Stack Patterns by Variant

- Expect `.NET 10.0.4`, `SDL v2.32.10`, High DPI (`2400x1080`, ~367 DPI), and `sdl2->native-touch` forwarding.
- Avoid any Windows-only P/Invoke (`user32.dll`, `imm32.dll`). Use cross-platform `SDL2.SDL` (`SDL_StartTextInput` / `SDL_StopTextInput` + `SDL_HINT_ENABLE_SCREEN_KEYBOARD`) for virtual keyboard handling.
- Ensure `SDL_AddEventWatch` callbacks do minimal work (enqueue normalized `float x, y, long fingerId, TouchPhase`) and never touch `Main` / `SpriteBatch` / `Texture2D` off the main thread.
- Support automatic mode switching when touch events arrive vs mouse/keyboard input, plus a manual toggle in `ModConfig`.
- Keep all HUD overlays hidden or non-blocking when in Mouse/Keyboard mode.
- Keep core compatibility strictly reflection-free where possible (use `UserInterface.ActiveInstance`, `GameInterfaceLayer`, `UIElement.GetDimensions()`, and `PlayerInput` / mouse state emulation).
- Provide an optional virtual cursor/hover fallback mode so hover-dependent mod UIs (tooltips, tiny icon grids) remain 100% usable on touchscreens.

## Version Compatibility

| Package / Runtime A | Compatible With | Notes |
|---------------------|-----------------|-------|
| `tModLoader 1.4.4.9+2026.10.3.1` | `net8.0` (`AnyCPU` target) | Standard mod compile target via `tModLoader.targets`. |
| `net8.0` compiled `.tmod` | `.NET 10.0.4` (RALauncher Android ARM64) | Forward-compatible IL execution verified by RALauncher runtime info; avoid relying on runtime-internal undocumented APIs. |
| `SDL2.SDL` (`SDL2-CS` in FNA) | `SDL v2.32.10` (RALauncher) | Native touch events (`SDL_FINGER*`) and `SDL_StartTextInput` are stable across SDL 2.x; avoid SDL3-only APIs. |
| `Microsoft.NET.Test.Sdk 18.13.0` + `xunit.runner.visualstudio 4.0.2` | `xunit 2.9.3` or `xunit.v3 4.0.4` on `net8.0` | Keep test project isolated from `tModLoader.targets` so `dotnet test` does not attempt to load `Terraria.dll` or `FNA`. |

## Sources

- Local device verification (`ENVIRONMENT.md`, `PROJECT.md`) — RALauncher runtime (`tModLoader 1.4.4.9+2026.10.3.1`, `.NET 10.0.4`, `SDL v2.32.10`, `FNA3D v25.11.0`, `FAudio v25.12.0`, `sdl2->native-touch`) — **HIGH confidence**
- [tModLoader GitHub Releases](https://github.com/tModLoader/tModLoader/releases) — `v2026.10.3.1` official `tModLoader.zip` release asset — **HIGH confidence**
- [tModLoader CLI `-build` / `-eac` documentation & workflows](https://github.com/tModLoader/tModLoader) — headless `dotnet tModLoader.dll -build` build pipeline — **MEDIUM-HIGH confidence** (exact output path on `ubuntu-latest` to be verified on first CI run)
- [tModLoader 1.4.4 `On_` / `IL_` HookGen (`MonoMod.RuntimeDetour`)](https://github.com/tModLoader/tModLoader/wiki) — `net8.0` MonoMod detour & CIL patching conventions — **HIGH confidence**
- [tModLoader `KeybindLoader`, `ModPlayer.ProcessTriggers`, `ModConfig`](https://docs.tmodloader.net/) — official API docs — **HIGH confidence**
- [tModLoader `UIPanel` / `ModContent.Request<Texture2D>`](https://docs.tmodloader.net/) — 9-slice panel constructor & `Asset<Texture2D>` loading — **HIGH confidence**
- [SDL2 `SDL_AddEventWatch` & `SDL_StartTextInput`](https://wiki.libsdl.org/SDL2/SDL_AddEventWatch) — event watching & screen keyboard activation; GC rooting requirement for managed `SDL_EventFilter` delegates — **HIGH confidence**
- [FNA `TouchPanel` / `SDL2_FNAPlatform`](https://github.com/FNA-XNA/FNA) — underlying `SDL_GetTouchFinger` mapping — **HIGH confidence**
- [NuGet: `Microsoft.NET.Test.Sdk`](https://www.nuget.org/packages/Microsoft.NET.Test.Sdk) (`18.13.0`), [`xunit`](https://www.nuget.org/packages/xunit) (`2.9.3`), [`xunit.v3`](https://www.nuget.org/packages/xunit.v3) (`4.0.4`), [`xunit.runner.visualstudio`](https://www.nuget.org/packages/xunit.runner.visualstudio) (`4.0.2`) — **HIGH confidence**

<!-- GSD:stack-end -->

<!-- GSD:conventions-start source:CONVENTIONS.md -->

## Conventions

Conventions not yet established. Will populate as patterns emerge during development.
<!-- GSD:conventions-end -->

<!-- GSD:architecture-start source:ARCHITECTURE.md -->

## Architecture

Architecture not yet mapped. Follow existing patterns found in the codebase.
<!-- GSD:architecture-end -->

<!-- GSD:skills-start source:skills/ -->

## Project Skills

No project skills found. Add skills to any of: `.agents/skills/`, `.agents/skills/`, `.cursor/skills/`, `.github/skills/`, or `.codex/skills/` with a `SKILL.md` index file.
<!-- GSD:skills-end -->

<!-- GSD:workflow-start source:GSD defaults -->

## GSD Workflow Enforcement

Before using Edit, Write, or other file-changing tools, start work through a GSD command so planning artifacts and execution context stay in sync.

Use these entry points:
- `/gsd-fast` for a trivial task inline, with no subagents and no PLAN.md
- `/gsd-quick` for small fixes, doc updates, and ad-hoc tasks
- `/gsd-debug` for investigation and bug fixing
- `/gsd-execute-phase` for planned phase work

Do not make direct repo edits outside a GSD workflow unless the user explicitly asks to bypass it.
<!-- GSD:workflow-end -->

<!-- GSD:profile-start -->

## Developer Profile

> Profile not yet configured. Run `/gsd-profile-user` to generate your developer profile.
> This section is managed by `generate-claude-profile` -- do not edit manually.
<!-- GSD:profile-end -->
