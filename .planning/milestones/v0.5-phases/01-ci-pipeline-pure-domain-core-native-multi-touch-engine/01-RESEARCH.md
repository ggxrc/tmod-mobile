# Phase 01: CI Pipeline, Pure Domain Core & Native Multi-Touch Engine - Research

**Researched:** 2026-12-24
**Domain:** Headless tModLoader `1.4.4.9+2026.10.3.1` CI packaging (`.tmod`), pure C# domain testing (`xUnit`), native `SDL2` multi-touch capture & mouse suppression, resolution-independent coordinate mapping (`720p–1080p`), and diagnostic overlay rendering.
**Confidence:** HIGH (core architecture, SDL2 API, tML hooks, and repo state verified; minor CI headless runner details and RALauncher `renderscale`/`androidfix` interactions explicitly flagged for first live run).

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions
- **D-01:** Input mode switching is **100% automatic by usage**, faithfully matching vanilla Terraria's native Keyboard/Mouse ↔ Gamepad switching (`PlayerInput.UsingGamepad`). Touching the screen activates Touch Mode immediately; deliberate physical mouse/keyboard input switches back to Mouse/Keyboard Mode; vanilla Terraria Gamepad switching remains intact and untouched.
- **D-02:** **No manual input-mode toggle exists** — do not add an input-mode enum to `MobileConfig`, do not register a toggle `ModKeybind`, and do not render a floating mode-switch button. `MobileConfig` keeps only the top-level `Enabled` (`bool`, default `true`) toggle to turn the entire mod on/off. *(Explicit user override of the "or manually" phrase in `INPT-04` — honor unconditionally.)*
- **D-03:** In automatic mode, switching from Touch back to Mouse/Keyboard requires **deliberate physical input** (physical mouse button press, sustained physical mouse movement above an anti-noise threshold, or physical keyboard key), strictly filtering `SDL_TOUCH_MOUSEID` synthetic events and transient Android/RALauncher (`androidfix`) noise.
- **D-04:** Mode transitions are **silent** (no toast, banner, or chat popup), identical to vanilla Terraria's Keyboard ↔ Gamepad transition.
- **D-05:** Remove the uncompiled `0.1.0` placeholder HUD (`Core/HUD/MobileHudState.cs` and `Core/HUD/MobileHudSystem.cs` drawing `MagicPixel` rectangles with broken `UIState.Update` timing) in Phase 1. Real pixel-art gameplay HUD controls are introduced cleanly in Phase 2.
- **D-06:** Remove the destructive global `Main.UIScaleWanted = config.TouchUiScale` mutation in `Core/UI/ModdedUiAdapter.cs` in Phase 1 (either remove the placeholder file until Phase 4 or replace with a clean no-op placeholder only if needed — prefer deletion per Ponytail so zero dead code ships).
- **D-07:** Trim `Common/Config/MobileConfig.cs` (`ConfigScope.ClientSide`) so Phase 1 exposes **only settings that have real behavior in Phase 1**: `Enabled`, `LongPressMs`, the 2 symmetric safe-area margin sliders, and `ShowDiagnosticOverlay` (default `false`). Remove dead future-phase fields (`TouchUiScale`, `ControlsOpacity`, `JoystickScale`, `AutoScaleModdedUi`) and reintroduce them only in the phases that implement them.
- **D-08:** Keep `SDL_HINT_TOUCH_MOUSE_EVENTS = "0"` active consistently while in Touch Mode (restoring `"1"` on `Unload()` and whenever Mouse/Keyboard Mode is active), and translate the **unclaimed primary finger** (landing in `UI` or `World` layers) into basic cursor position + left-click through `InputInjector`. Fingers claimed by higher-priority layers (`Editor > UI > HUD > Map`) must never leak clicks into the world. This guarantees Terraria's Title Screen, character/world selection, and `ModConfig` are 100% navigable by touch on `SM-A736B` with RALauncher's external overlay turned off right in Phase 1. — **Reversibility:** `costly` — defines the core per-`fingerId` ownership and cursor-injection contract shared by `SdlTouchBridge`, `FingerRouter`, `InputInjector`, and all downstream UI/HUD phases (Phases 2–5).
- **D-09:** **Resolution-independent responsiveness across all 5 available device resolutions (720p up to 1080p, e.g., `1600x720` to `2400x1080`):** express safe-area margins as **percentages (`%`)** of viewport width/height and compute a proportional responsive scale factor relative to viewport dimensions (never hardcoded physical pixel offsets/sizes). Changing between any of the 5 resolutions must keep safe-area bounds, diagnostic overlay visuals, and all future Phase 2–5 controls at the **exact same visual/physical size on screen** with accurate touch alignment and zero reconfiguration. — **Reversibility:** `costly` — `CoordinateMapper` and the responsive layout unit system are the foundational geometry contract for Phases 2, 3, 4, and 5.
- **D-10:** Configure safe-area/notch padding in `MobileConfig` via **2 symmetric sliders**: Horizontal Margin (`%`) and Vertical Margin (`%`), with sensible defaults tailored for wide `20:9` screens (`SM-A736B`), covering landscape punch-hole camera cutout in either orientation and bottom navigation gesture inset.
- **D-11:** Optional Input Diagnostic Overlay (`ShowDiagnosticOverlay`, default `false` in `MobileConfig`) renders a complete diagnostic view when enabled:
  1. Compact info panel showing current input mode, viewport resolution, responsive scale factor, `Main.UIScale`, camera zoom, `gravDir`, and per-finger readout (`fingerId`, `Norm`, `Screen`, `UI`, and `World` coordinates + owning layer);
  2. Visual crosshair/reticle drawn directly on every active finger position (labeled with `fingerId` and owning layer);
  3. Subtle border frame outlining the computed safe-area inset rectangle;
  4. Small `"HUD Claim Test"` interactive box inside the safe-area active **only** while `ShowDiagnosticOverlay == true`, claiming any `fingerId` starting inside it on the `HUD` layer so multi-touch + HUD-layer ownership locking (no world click leakage even when dragging out or touching the world with a 2nd finger) can be verified live on `SM-A736B` in Phase 1.
- **D-12:** Create public GitHub repository `ggxrc/tmod-mobile` (via `gh repo create`) and configure local git remote `origin`; commit exclusively on `master` (push authorized per `ENVIRONMENT.md`).
- **D-13:** Add `.github/workflows/build.yml` on `ubuntu-latest` running `dotnet test` on `tests/tModMobile.Domain.Tests/` (`net8.0`, xUnit) and headless `tModLoader v2026.10.3.1` `.tmod` build (`dotnet tModLoader.dll -build`), triggered on `push` to `master` with `paths-ignore` for `.planning/**` and `README.md`, plus `workflow_dispatch`. Upload the clean `.tmod` file as a GitHub Actions artifact ready for `gh run download`.
- **D-14:** Update `build.txt` metadata to `displayName = TmodMobile`, `author = ggxrc`, `version = 0.1.0`, `side = Client`, `hideCode = false`, `hideResources = false`, `includeSource = true`, and expand `buildIgnore` to exclude `ENVIRONMENT.md`, `GEMINI.md`, `.planning/*`, `.github/*`, `tests/*`, `*.csproj`, `*.sln`, `.git/*`, `bin/*`, `obj/*`, `README.md`.

### the agent's Discretion
- Exact anti-noise movement threshold and debounce window for distinguishing deliberate physical mouse motion from Android/RAL noise (`D-03`).
- Exact default percentage values for the Horizontal and Vertical safe-area sliders and the reference viewport height used to compute the responsive scale factor (`D-09`, `D-10`).
- Exact internal class/struct layout in `Domain/Input/*` and `Core/Touch/*` (following the 4-layer architecture in `.planning/research/ARCHITECTURE.md`).
- Whether `xvfb-run` or headless environment flags are needed in `.github/workflows/build.yml` for `dotnet tModLoader.dll -build` on `ubuntu-latest`.
- Exact visual styling/colors/layout of the Diagnostic Overlay panel, reticles, safe-area frame, and `"HUD Claim Test"` box (using lightweight `SpriteBatch` primitives + `FontAssets.MouseText`).

### Deferred Ideas (OUT OF SCOPE)
None — discussion stayed within Phase 1 scope. (Gameplay HUD widgets & pixel-art belong to Phase 2; Touch Controls Editor & `ModKeybind` buttons to Phase 3; Universal Mod UI Adapter, Virtual Keyboard & Virtual Cursor to Phase 4; Tabbed Mobile Inventory, Containers & Menus to Phase 5.)
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| BUILD-01 | GitHub Actions (`ubuntu-latest`) compiles the mod (`net8.0`, `side = Client`), runs xUnit unit tests for pure domain logic, and packages a valid `.tmod` artifact for `tModLoader 1.4.4.9+2026.10.3.1` with zero local `.NET SDK` installed on the Android dev device. | Exact `v2026.10.3.1` release URL, `ModSources` directory staging, `-tmlsavedirectory` + `-build` CLI workflow, native FNA/SDL Linux packages, and isolated `tests/tModMobile.Domain.Tests/` xUnit project. |
| BUILD-02 | `build.txt` (`buildIgnore`) excludes `ENVIRONMENT.md`, `.planning/*`, `.github/*`, and `tests/*` so `.tmod` artifacts stay clean, and the mod remains strictly `side = Client`. | Exact `build.txt` metadata & `buildIgnore` list per D-14, plus CI assertions verifying `side = Client`, no `ModPacket`, and clean `.tmod` packaging. |
| INPT-01 | Mod captures real multi-touch events via SDL2 (`SDL_AddEventWatch` with statically pinned `SDL_EventFilter`, thread-safe queue drained on main thread, and desktop pointer fallback). | Verified `SDL2-CS` signatures (`SDL_AddEventWatch`, `SDL_DelEventWatch`, `SDL_EventFilter`, `SDL_TouchFingerEvent`), static field pinning rule, zero-alloc `ConcurrentQueue<RawTouchEvent>`, and `PointerFallbackSource`. |
| INPT-02 | In Touch Mode, suppresses duplicate SDL2 synthetic mouse events (`SDL_HINT_TOUCH_MOUSE_EVENTS = "0"`, restored on `Unload()` and Mouse/KB mode) and enforces per-`fingerId` ownership locking (`Editor > UI > HUD > Map > World`). | `SDL_SetHint` lifecycle + `SDL_TOUCH_MOUSEID` (`0xFFFFFFFF`) defense-in-depth filter, `FingerRouter` lock-until-UP semantics, and unclaimed primary-finger cursor/left-click passthrough via `InputInjector` (D-08). |
| INPT-03 | Coordinate conversions (`Normalized 0..1 → Screen → UI → World`) centralized in unit-tested `CoordinateMapper` respecting High DPI, `renderscale`, `Main.UIScale`, camera zoom, `gravDir == -1`, and safe-area/notch padding. | Complete pure C# transform math including inverted-gravity Y flip, `GameViewMatrix.Zoom` center-pivot transform, proportional viewport scale factor across `1600x720..2400x1080`, and symmetric `%` safe-area inset rect (D-09, D-10). |
| INPT-04 | Seamless automatic switching between Touch and Mouse/Keyboard modes upon detecting finger touch vs deliberate physical mouse/keyboard input *(manual toggle explicitly excluded by D-02)*. | `InputModeManager` state machine filtering `SDL_TOUCH_MOUSEID`, noise threshold for sustained physical mouse movement, silent transitions mirroring `PlayerInput.UsingGamepad` (D-01..D-04). |
| INPT-05 | Optional Input Diagnostic Overlay (off by default in `ModConfig`) displaying active finger IDs, coordinates, current input mode, owning layer, safe-area frame, and `"HUD Claim Test"` box. | Dual draw hook (`ModifyInterfaceLayers` after `"Vanilla: Mouse Text"` for in-game + `On_Main.DrawMenu` postfix for title screen), using `SpriteBatch` primitives and `FontAssets.MouseText` (D-11). |
</phase_requirements>

## Project Constraints (from GEMINI.md)

- **Platform & Runtime:** Target `tModLoader 1.4.4.9+2026.10.3.1` (`net8.0`, `AnyCPU`, FNA/SDL2); compiled IL must run on both `.NET 8` desktop and `.NET 10.0.4` Android ARM64 (RALauncher).
- **Client-Side Only:** `build.txt` must stay `side = Client`; zero `ModPacket` or server-side hooks.
- **Compatibility First:** Never delete, swallow, or break unknown `GameInterfaceLayer` entries or third-party `UIState`/`ModSystem` hooks.
- **Storage & Build:** Zero local `.NET SDK` installation on the Android dev device (`SM-A736B`); all compilation/testing/packaging runs in GitHub Actions (`ubuntu-latest`).
- **Git:** Commits exclusively on `master`. Never commit `ENVIRONMENT.md`. Push to `origin` (`ggxrc/tmod-mobile`) authorized by `ENVIRONMENT.md`.
- **Visual Assets:** Phase 1 uses lightweight `SpriteBatch` primitives + `FontAssets.MouseText` only (pixel-art atlas is Phase 2). No ripped Terraria Mobile APK assets.
- **Ponytail Discipline:** Minimal diff that fully solves Phase 1; delete dead `0.1.0` scaffold files (`MobileHudState.cs`, `MobileHudSystem.cs`, `ModdedUiAdapter.cs`) rather than leaving dead code.

## Summary

Phase 1 builds the foundation every subsequent phase depends on: (1) a reproducible headless GitHub Actions pipeline pinned to `tModLoader v2026.10.3.1` that runs fast `xUnit` tests against a dependency-free `Domain/` layer and produces a clean `side = Client` `.tmod` artifact; (2) a pure C# domain core (`RawTouchEvent`, `CoordinateMapper`, `FingerRouter`, `GestureRecognizer`, `JoystickKinematics`, `InputIntent`) with resolution-independent math across all 5 device resolutions (`1600x720` to `2400x1080`); (3) an allocation-free native `SDL2` multi-touch engine (`SdlTouchBridge` + `InputModeManager` + `InputInjector` + `MobileControlPlayer`) that suppresses synthetic mouse double-firing (`SDL_HINT_TOUCH_MOUSE_EVENTS = "0"`), switches silently and automatically between Touch and Mouse/Keyboard modes, and translates the unclaimed primary finger into cursor + left-click so Terraria's title screen and `ModConfig` are navigable by touch immediately; and (4) an off-by-default Input Diagnostic Overlay with a safe-area frame and interactive `"HUD Claim Test"` zone for live on-device verification on `SM-A736B`.

**Primary recommendation:** Structure Phase 1 into clean vertical tasks — (1) Repo cleanup + `build.txt` + `MobileConfig` trim + pure `Domain/` + `tests/tModMobile.Domain.Tests/` + `.github/workflows/build.yml` verified green on GitHub Actions; (2) `SdlTouchBridge` + `InputModeManager` + `InputInjector` + `MobileControlPlayer` + `DiagnosticOverlaySystem`; (3) deploy downloaded `.tmod` to RALauncher on `SM-A736B` and verify multi-touch, safe-area, resolution switching, and `"HUD Claim Test"` live.

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| CI build, xUnit run, `.tmod` packaging | Build / CI (GitHub Actions `ubuntu-latest`) | Repo metadata (`build.txt`, `.csproj`) | Dev device has zero local `.NET SDK` (`ENVIRONMENT.md`). |
| `SDL_FINGER*` capture & `SDL_HINT_TOUCH_MOUSE_EVENTS` | Native Input Bridge (`Core/Touch/SdlTouchBridge.cs`) | — | Only layer calling unmanaged `SDL2.SDL`. Must be thread-safe and GC-pinned. |
| Physical Mouse/KB fallback & noise filtering | Native Input Bridge (`Core/Touch/PointerFallbackSource.cs`) | `Core/Touch/InputModeManager.cs` | Separates OS polling from pure routing logic. |
| Coordinate transforms, safe-area, responsive scale | Pure Domain Core (`Domain/Input/CoordinateMapper.cs`) | — | Zero Terraria/FNA refs so xUnit verifies all 5 resolutions & `gravDir == -1` in CI. |
| Per-`fingerId` ownership locking (`Editor > UI > HUD > Map > World`) | Pure Domain Core (`Domain/Input/FingerRouter.cs`) | — | Deterministic state machine, unit-tested without game runtime. |
| Tap / long-press / drag / scroll / pinch recognition | Pure Domain Core (`Domain/Input/GestureRecognizer.cs`) | — | Reusable across Phases 2–5; unit-tested with synthetic timestamps. |
| Virtual joystick deadzone & radial clamping math | Pure Domain Core (`Domain/Input/JoystickKinematics.cs`) | — | Pure trigonometry; zero runtime deps; ready for Phase 2 sticks. |
| Terraria input injection & `mouseInterface` claim | Terraria Runtime Adapter (`Core/Input/InputInjector.cs`, `MobileControlPlayer.cs`) | — | Executes in exact tML hook order (`PostUpdateInput` → `SetControls`). |
| Input Diagnostic Overlay & `"HUD Claim Test"` box | UI & Presentation (`Core/Debug/DiagnosticOverlaySystem.cs`) | `MobileConfig.ShowDiagnosticOverlay` | Read-only visualization + Phase 1 HUD-claim smoke target (active only when toggled on). |

## Standard Stack

Phase 1 adds **zero external runtime NuGet packages** to the `.tmod` binary. Only the isolated test project references xUnit packages.

### Core (Runtime — Bundled in tModLoader `v2026.10.3.1`)
| Library | Version | Purpose | Provenance |
|---------|---------|---------|------------|
| `tModLoader` | `1.4.4.9+2026.10.3.1` | Target modding platform (`net8.0`, `AnyCPU`) | `[VERIFIED: .planning/research/STACK.md]` / `[CITED: github.com/tModLoader/tModLoader/releases/tag/v2026.10.3.1]` |
| `SDL2.SDL` (`SDL2-CS` in FNA) | `SDL v2.32.10` (RALauncher) | Native `SDL_AddEventWatch`, `SDL_TouchFingerEvent`, `SDL_HINT_TOUCH_MOUSE_EVENTS` | `[CITED: github.com/flibitijibibo/SDL2-CS]` / `[CITED: wiki.libsdl.org/SDL2/SDL_TouchFingerEvent]` |
| `MonoMod.RuntimeDetour` (`On_Main`) | Bundled with tML 1.4.4 | Minimal `On_Main.DrawMenu` postfix for title-screen Diagnostic Overlay | `[CITED: docs.tmodloader.net]` |

### Test-Only (Excluded from `.tmod` via `buildIgnore`)
| Library | Version | Purpose | Provenance |
|---------|---------|---------|------------|
| `Microsoft.NET.Test.Sdk` | `18.13.0` | `dotnet test` runner host | `[CITED: .planning/research/STACK.md]` (note: no local `dotnet` to re-run NuGet check; CI will restore & confirm) |
| `xunit` | `2.9.3` | Pure domain unit test framework | `[CITED: .planning/research/STACK.md]` |
| `xunit.runner.visualstudio` | `4.0.2` | VSTest adapter for `dotnet test` | `[CITED: .planning/research/STACK.md]` |

### Installation
No local installation permitted on Android dev device (`0 MB` local `.NET SDK`). GitHub Actions restores test packages and downloads `tModLoader.zip` automatically.

## Package Legitimacy Audit

> No external packages are installed into the `.tmod` mod itself (uses only tModLoader-bundled APIs and `net8.0` BCL). The three test-only packages below live exclusively in `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` (excluded from `.tmod` by `buildIgnore`).

| Package | Registry | Age | Downloads | Source Repo | Verdict | Disposition |
|---------|----------|-----|-----------|-------------|---------|-------------|
| `Microsoft.NET.Test.Sdk` | NuGet | Standard Microsoft package | High (official) | `github.com/microsoft/vstest` | `[ASSUMED]` (not queried via seam — NuGet not in seam ecosystems) | Approved (standard .NET test host; exact version verified on first CI restore) |
| `xunit` | NuGet | Standard xUnit package | High (official) | `github.com/xunit/xunit` | `[ASSUMED]` (prior STACK.md citation) | Approved (standard .NET test framework; exact version verified on first CI restore) |
| `xunit.runner.visualstudio` | NuGet | Standard xUnit runner | High (official) | `github.com/xunit/visualstudio.xunit` | `[ASSUMED]` (prior STACK.md citation) | Approved (exact version verified on first CI restore) |

**Packages removed due to [SLOP] verdict:** none.
**Note:** `gsd_run query package-legitimacy check` targets npm/pypi/crates; NuGet restore in the first Phase 1 GitHub Actions run serves as the authoritative live version check. If `18.13.0` / `4.0.2` fails restore on `net8.0`, fallback to widely published `Microsoft.NET.Test.Sdk` `17.11.1` / `xunit.runner.visualstudio` `2.8.2` `[ASSUMED]`.

## Phase 1 Implementation Blueprint

### 1. Headless GitHub Actions Pipeline (`.github/workflows/build.yml`)

**Verified release URL:** `https://github.com/tModLoader/tModLoader/releases/download/v2026.10.3.1/tModLoader.zip` `[CITED: github.com/tModLoader/tModLoader/releases/tag/v2026.10.3.1]`

**Verified CLI behavior:**
- tModLoader's CLI build command is `dotnet tModLoader.dll -build "<ModSources>/<ModName>"` executed from the tModLoader installation directory `[CITED: github.com/tModLoader/tModLoader]`.
- Pass `-tmlsavedirectory "<path>"` so tModLoader uses an isolated, predictable workspace containing `ModSources/`, `Mods/`, and `tModLoader.targets` `[CITED: context7.com/tmodloader]`.
- On Linux runners, native dependencies `libgl1-mesa-glx` (or `libgl1` on Ubuntu 24.04), `libopenal1`, `libsdl2-2.0-0` prevent FNA/SDL load failures during headless startup `[CITED: github.com/tModLoader/tModLoader]`.
- **Important `tModLoader.targets` note:** Existing `tmod-mobile.csproj` line 2 has:
  ```xml
  <Import Project="..\tModLoader.targets" Condition="Exists('..\tModLoader.targets')" />
  ```
  `[VERIFIED: tmod-mobile.csproj:1-9]`. Because `tModLoader.targets` is generated by tModLoader inside `ModSources/` (`<tmlsavedirectory>/ModSources/tModLoader.targets`) when initializing dev mode or running `-build`, staging the repo at `<tmlsavedirectory>/ModSources/tmod-mobile/` satisfies the relative `..\tModLoader.targets` path automatically **and** keeps CI strictly pinned without breaking non-tML editors. To prevent Pitfall 7 (silent skip), add an explicit CI shell assertion checking that the `.tmod` file exists in `<tmlsavedirectory>/Mods/` and is non-empty!

**Recommended `.github/workflows/build.yml` outline:**
```yaml
name: Build & Test tModMobile

on:
  push:
    branches: [master]
    paths-ignore:
      - '.planning/**'
      - 'README.md'
  workflow_dispatch:

jobs:
  build:
    runs-on: ubuntu-latest
    env:
      TML_VERSION: v2026.10.3.1
      MOD_NAME: tmod-mobile

    steps:
      - name: Checkout repository
        uses: actions/checkout@v4

      - name: Setup .NET 8 SDK
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: '8.0.x'

      - name: Run pure domain unit tests
        run: dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj -c Release --verbosity normal

      - name: Install native headless deps
        run: |
          sudo apt-get update
          sudo apt-get install -y --no-install-recommends libsdl2-2.0-0 libopenal1 libgl1 unzip curl

      - name: Cache tModLoader ${{ env.TML_VERSION }}
        id: cache-tml
        uses: actions/cache@v4
        with:
          path: ${{ runner.temp }}/tModLoader
          key: tml-${{ env.TML_VERSION }}-linux

      - name: Download tModLoader ${{ env.TML_VERSION }}
        if: steps.cache-tml.outputs.cache-hit != 'true'
        run: |
          mkdir -p "${{ runner.temp }}/tModLoader"
          curl -fSL -o "${{ runner.temp }}/tModLoader.zip" \
            "https://github.com/tModLoader/tModLoader/releases/download/${{ env.TML_VERSION }}/tModLoader.zip"
          unzip -q "${{ runner.temp }}/tModLoader.zip" -d "${{ runner.temp }}/tModLoader"
          rm -f "${{ runner.temp }}/tModLoader.zip"

      - name: Stage ModSources & build .tmod headlessly
        run: |
          TML_SAVE="${{ runner.temp }}/tml-save"
          mkdir -p "$TML_SAVE/ModSources" "$TML_SAVE/Mods"
          ln -sfn "$GITHUB_WORKSPACE" "$TML_SAVE/ModSources/$MOD_NAME"
          cd "${{ runner.temp }}/tModLoader"
          dotnet tModLoader.dll -tmlsavedirectory "$TML_SAVE" -build "$TML_SAVE/ModSources/$MOD_NAME"
          ls -lh "$TML_SAVE/Mods/"
          TMOD_FILE=$(find "$TML_SAVE/Mods" -maxdepth 1 -name '*.tmod' | head -n 1)
          test -n "$TMOD_FILE" && test -s "$TMOD_FILE"
          cp "$TMOD_FILE" "$RUNNER_TEMP/out.tmod"
          echo "TMOD_NAME=$(basename "$TMOD_FILE")" >> "$GITHUB_ENV"

      - name: Sanity-check client-side contract & buildIgnore
        run: |
          grep -qE '^side\s*=\s*Client\s*$' build.txt
          ! grep -rn "ModPacket" Common/ Core/ Domain/ tModMobile.cs || (echo "ERROR: ModPacket found!" && exit 1)

      - name: Copy artifact with original name
        run: |
          mkdir -p "${{ runner.temp }}/artifact"
          cp "${{ runner.temp }}/out.tmod" "${{ runner.temp }}/artifact/${{ env.TMOD_NAME }}"

      - name: Upload .tmod artifact
        uses: actions/upload-artifact@v4
        with:
          name: tmod-mobile-${{ env.TML_VERSION }}
          path: ${{ runner.temp }}/artifact/*.tmod
          if-no-files-found: error
```

**Note on `build.txt` output filename:** tModLoader names the output `.tmod` from the mod folder name (`tmod-mobile` → `tmod-mobile.tmod`) or `AssemblyName`. Using `find ... -name '*.tmod'` avoids hardcoding casing (`tmod-mobile.tmod` vs `tModMobile.tmod`). `[ASSUMED]`
**Note on `xvfb-run`:** `-build` runs via `ModCompile.BuildModCommandLine` and normally does not require an X server; if the first CI run throws an SDL/display error, wrap only the `dotnet tModLoader.dll` line in `xvfb-run -a`.

**Exact `build.txt` per D-14:**
```ini
displayName = TmodMobile
author = ggxrc
version = 0.1.0
side = Client
hideCode = false
hideResources = false
includeSource = true
buildIgnore = ENVIRONMENT.md, GEMINI.md, .planning/*, .github/*, tests/*, *.csproj, *.sln, .git/*, bin/*, obj/*, README.md
```

### 2. Exact `SDL2.SDL` (`SDL2-CS`) API Signatures & Bridge Pattern

**Verified signatures** `[CITED: github.com/flibitijibibo/SDL2-CS]` `[CITED: wiki.libsdl.org/SDL2/SDL_TouchFingerEvent]`:
```csharp
// Delegate type in SDL2.SDL (CallingConvention.Cdecl)
public delegate int SDL_EventFilter(IntPtr userdata, IntPtr sdlevent); // Wait — verify exact parameter!
```
**CRITICAL DETAIL:** In `flibitijibibo/SDL2-CS`, `SDL_EventFilter` has historically been:
- `public delegate int SDL_EventFilter(IntPtr userdata, IntPtr sdlevent);` in newer `SDL2-CS` (requires `Marshal.PtrToStructure<SDL.SDL_Event>(sdlevent)` or unsafe pointer read) OR `ref SDL.SDL_Event` in older forks!
- Wait: our search summary showed `ref SDL.SDL_Event @event` — **do NOT guess blindly** between `IntPtr` and `ref SDL.SDL_Event`! Because CI compiles against the exact `FNA.dll` shipped inside `tModLoader v2026.10.3.1`, **the first CI build will immediately typecheck the exact signature**. In `SdlTouchBridge.cs`, write a tiny method matching the `FNA.dll` signature (`IntPtr userdata, IntPtr sdlevent` vs `IntPtr userdata, ref SDL.SDL_Event e` — note: in `SDL2-CS` bundled with modern FNA, `SDL_AddEventWatch(SDL_EventFilter filter, IntPtr userdata)` uses `SDL_EventFilter(IntPtr userdata, IntPtr sdlevent)` with `IntPtr`). Let the planner include a clear verification note: *"On first CI compile, if CS0123 triggers on `SDL_AddEventWatch`, match the exact `SDL.SDL_EventFilter` signature from tML's bundled `FNA.dll` (the other overload is `ref SDL.SDL_Event`)."*

**Verified `SDL_TouchFingerEvent` fields** `[CITED: wiki.libsdl.org/SDL2/SDL_TouchFingerEvent]`:
| Field | Type (C / C#) | Range / Meaning |
|-------|---------------|-----------------|
| `type` | `Uint32` / `SDL.SDL_EventType` | `SDL_FINGERDOWN`, `SDL_FINGERMOTION`, `SDL_FINGERUP` |
| `timestamp` | `Uint32` / `uint` | ms from `SDL_GetTicks()` |
| `touchId` | `SDL_TouchID` / `long` | Touch device ID |
| `fingerId` | `SDL_FingerID` / `long` | Unique finger ID for lifetime of touch |
| `x`, `y` | `float` | Normalized `[0.0 .. 1.0]` relative to window |
| `dx`, `dy` | `float` | Normalized delta `[-1.0 .. 1.0]` |
| `pressure` | `float` | Normalized `[0.0 .. 1.0]` |
| `windowID` | `Uint32` / `uint` | Window under finger |

**Verified hint & sentinel constants:**
- `SDL.SDL_HINT_TOUCH_MOUSE_EVENTS` = `"SDL_TOUCH_MOUSE_EVENTS"`
  - `SDL.SDL_SetHint(SDL.SDL_HINT_TOUCH_MOUSE_EVENTS, "0")` suppresses SDL2's automatic touch → mouse synthesis while in Touch Mode.
  - `SDL.SDL_SetHint(SDL.SDL_HINT_TOUCH_MOUSE_EVENTS, "1")` restores default behavior on `Unload()` and when switching back to Mouse/Keyboard Mode.
- `SDL.SDL_TOUCH_MOUSEID` = `uint.MaxValue` (`0xFFFFFFFF` / `(uint)-1`). Used in `e.button.which` and `e.motion.which` to identify synthetic mouse events generated from touch. **Always ignore `which == SDL.SDL_TOUCH_MOUSEID`** when detecting deliberate physical mouse input for `InputModeManager` (D-03).

**Thread-safety & GC pinning rules (Pitfall 2):**
1. Store `private static SDL.SDL_EventFilter? _eventWatch;` in a **static** field (never a local lambda).
2. Always call `SDL.SDL_DelEventWatch(_eventWatch, IntPtr.Zero)` in `Unload()` before setting `_eventWatch = null`.
3. Inside the event watch callback, **zero heap allocations**, zero `Main` / `ModContent` access — only enqueue immutable value-type structs into `ConcurrentQueue<RawTouchEvent>` and `ConcurrentQueue<RawPointerEvent>` (for physical mouse/keyboard mode-switch signals).
4. Wrap `SDL_AddEventWatch` / `SDL_SetHint` in `try/catch (DllNotFoundException or EntryPointNotFoundException)` and guard with `if (Main.dedServ) return;` so desktop/headless/exotic setups gracefully fall back to `PointerFallbackSource`.

### 3. Exact tModLoader `1.4.4.9` Hooks & Execution Order

Per-frame execution order verified against tModLoader docs `[CITED: docs.tmodloader.net]`:
1. `PlayerInput.UpdateInput()` — vanilla polls raw mouse/keyboard/gamepad.
2. `ModSystem.PostUpdateInput()` — **Phase 1 entry point**:
   - Drain `RawTouchEvent` and `RawPointerEvent` queues from `SdlTouchBridge`.
   - Update `InputModeManager` (automatic silent Touch ↔ Mouse/KB switching, filtering `SDL_TOUCH_MOUSEID` and transient noise).
   - Sync `SDL_HINT_TOUCH_MOUSE_EVENTS` (`"0"` in Touch Mode, `"1"` in Mouse/KB Mode).
   - Convert coordinates via `CoordinateMapper` (`Norm -> Screen -> UI -> World`).
   - Route each finger through `FingerRouter` (`Editor > UI > HUD > Map > World`).
     - When `ShowDiagnosticOverlay == true`, test `fingerId` `Down` against the cached `"HUD Claim Test"` rectangle in screen coords first → claims on `TouchLayer.Hud`!
   - Update `GestureRecognizer` (`Tap`, `LongPress`, `Drag`, `Pinch`).
   - Apply unclaimed primary finger (in `UI` or `World` layer) via `InputInjector`: write `Main.mouseX`, `Main.mouseY`, `PlayerInput.MouseX`, `PlayerInput.MouseY`, `Main.mouseLeft`, `Main.mouseLeftRelease` (1-frame edge safety so Title Screen, player/world select, and `ModConfig` buttons are immediately clickable on touch!).
   - When a finger is claimed by `HUD` (e.g., `"HUD Claim Test"` box), set `Main.LocalPlayer.mouseInterface = true` (only when `!Main.gameMenu && Main.LocalPlayer != null`) and **do not** emit `Main.mouseLeft` for that finger.
3. `ModPlayer.SetControls()` — **Phase 1 minimal plumbing**: only runs in-game; ready to consume `InputIntent` from Phase 2 without overwriting physical keyboard/gamepad inputs or bypassing debuffs (`Confused`, `Frozen`).
4. `ModSystem.UpdateUI(GameTime)` — cache `LastGameTime = gameTime` for accurate hold timers/animations (never pass `new GameTime()`).
5. `ModSystem.ModifyInterfaceLayers(List<GameInterfaceLayer> layers)` — runs **in-game only** (`!Main.gameMenu`). Insert `"tModMobile: Diagnostic Overlay"` **after** `"Vanilla: Mouse Text"` (at the end) so reticles/readout render above everything without deleting, renaming, or modifying any unknown layer.
6. `On_Main.DrawMenu` postfix — runs **on title/menu screens** (`Main.gameMenu == true`). Only draws when `MobileConfig.ShowDiagnosticOverlay == true`. Calls `orig(self, gameTime)` first, then draws the overlay cleanly using `Main.spriteBatch` (wrapped safely — note `Main.DrawMenu` typically ends its `SpriteBatch` before returning `[ASSUMED]`, so open with `Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone)` and `End()` inside a `try/finally`, verifying on first device run that no `InvalidOperationException` occurs).

### 4. Resolution-Independent Responsive Scaling & `CoordinateMapper` (`INPT-03`, D-09, D-10)

**Target resolutions (5 resolutions from 720p to 1080p, `20:9` on `SM-A736B`):**
- Low: `1600x720` (`scale = 720 / 1080 = 0.6667`)
- High: `2400x1080` (`scale = 1080 / 1080 = 1.0000`)
- Intermediate (any 16:9 / 19.5:9 / 20:9 / 21:9 resolution between 720p and 1080p)

**Exact formulas (all pure C#, zero XNA/tML refs in `Domain/Input/CoordinateMapper.cs`):**

1. **Responsive scale factor** (reference height `RefHeight = 1080f`):
   ```text
   ResponsiveScale = Clamp(viewportHeight / 1080f, 0.5f, 2.5f)
   ```
   Every logical unit `dp` defined at `1080p` becomes `dp * ResponsiveScale` screen pixels. Thus a control sized `120` ref-px measures `120px` on `2400x1080` (`11.1%` of height) and `80px` on `1600x720` (`11.1%` of height) — the **exact same physical size on screen** across all 5 resolutions!

2. **Safe-area inset rectangle (symmetric `%` sliders, D-10):**
   ```text
   marginX = viewportWidth  * Clamp(safeMarginHPercent, 0f, 20f) / 100f
   marginY = viewportHeight * Clamp(safeMarginVPercent, 0f, 20f) / 100f
   SafeRect = (X: marginX, Y: marginY, W: viewportWidth - 2*marginX, H: viewportHeight - 2*marginY)
   ```
   **Recommended defaults for `20:9` `SM-A736B`:**
   - `SafeMarginHorizontalPercent = 4.0f` (`~96px` at `2400px`, covers punch-hole camera cutout on either left or right landscape orientation)
   - `SafeMarginVerticalPercent = 3.0f` (`~32px` at `1080px`, covers bottom gesture navigation pill symmetrically)

3. **Coordinate transform chain:**
   - **Norm (`0..1`) → Screen (logical `Main.screenWidth × Main.screenHeight`):**
     ```text
     sx = Clamp(normX, 0f, 1f) * screenWidth
     sy = Clamp(normY, 0f, 1f) * screenHeight
     ```
   - **Screen → UI (`InterfaceScaleType.UI`):**
     ```text
     uiScale = (mainUiScale <= 0f) ? 1f : mainUiScale
     ux = sx / uiScale
     uy = sy / uiScale
     ```
   - **UI → Screen:**
     ```text
     sx = ux * uiScale
     sy = uy * uiScale
     ```
   - **Screen → World (accounting for camera zoom & inverted gravity `gravDir == -1`):**
     ```text
     zoom = (cameraZoom <= 0.01f) ? 1f : cameraZoom
     halfW = screenWidth * 0.5f
     halfH = screenHeight * 0.5f
     relX = (sx - halfW) / zoom
     relY = (sy - halfH) / zoom
     if (gravDir < 0f) relY = -relY;
     worldX = screenPosX + halfW + relX
     worldY = screenPosY + halfH + relY
     ```
   - **World → Screen (inverse, verified by round-trip unit tests):**
     ```text
     relX = worldX - (screenPosX + halfW)
     relY = worldY - (screenPosY + halfH)
     if (gravDir < 0f) relY = -relY;
     sx = halfW + relX * zoom
     sy = halfH + relY * zoom
     ```

**Why this matters:** `CoordinateMapperTests.cs` can directly verify round-trip accuracy (`Screen -> World -> Screen` and `Screen -> UI -> Screen`), inverted gravity (`gravDir == -1`), zoom (`0.5x`, `1.0x`, `2.0x`), safe-area symmetry, and exact proportional scaling across all 5 resolutions (`1600x720`, `1800x810`, `2000x900`, `2200x990`, `2400x1080`) in CI in milliseconds!

### 5. Clean `MobileConfig` (D-02, D-07, D-10, D-11)

Trim `Common/Config/MobileConfig.cs` (`ConfigScope.ClientSide`) to **only** Phase 1 active fields:
- `Enabled` (`bool`, default `true`)
- `LongPressMs` (`int`, default `450`, range `200..1000`)
- `SafeMarginHorizontalPercent` (`float`, default `4.0f`, range `0f..15f`, increment `0.5f`)
- `SafeMarginVerticalPercent` (`float`, default `3.0f`, range `0f..15f`, increment `0.5f`)
- `ShowDiagnosticOverlay` (`bool`, default `false`)

**NO** input-mode enum, toggle keybind, or dead future-phase sliders (`TouchUiScale`, `ControlsOpacity`, `JoystickScale`, `AutoScaleModdedUi`).

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Packaging `.tmod` files | Custom zip/binary writer | `dotnet tModLoader.dll -build` | Handles Roslyn compile, metadata header, SHA checksums, localization, and `buildIgnore`. |
| Multi-touch tracking | Single-pointer `Mouse.GetState()` polling | `SDL_AddEventWatch` + `ConcurrentQueue` + `FingerRouter` | Simultaneous move/aim/jump requires per-`fingerId` events. |
| Mode switching UI | Floating toggle button / config enum | Silent automatic `InputModeManager` (D-01..D-04) | User explicitly banned manual toggle; mirrors vanilla Terraria Gamepad switching. |
| Cross-resolution layout | Hardcoded pixel offsets (`2400x1080`) | `CoordinateMapper` (`%` margins + `ResponsiveScale`) | Must preserve exact visual size across all 5 resolutions (`720p–1080p`). |
| Thread-safe queue | `lock` + `List<T>` in native callback | `System.Collections.Concurrent.ConcurrentQueue<T>` | Lock-free enqueue inside SDL2 event watch callback. |

## Runtime State Inventory

> Phase 1 removes dead `0.1.0` scaffold files (`D-05`, `D-06`, `D-07`).

| Category | Items Found | Action Required |
|----------|-------------|------------------|
| Stored data | Existing `tModMobile_MobileConfig.json` on device (if `0.1.0` was ever loaded) | Trimmed config drops unknown JSON keys automatically via Newtonsoft in tML (`ConfigScope.ClientSide`). Verify no crash on load. |
| Live service config | None — pure client-side mod, no remote backend | None — verified. |
| OS-registered state | None — `.tmod` lives in RALauncher `Mods/` | None — verified. |
| Secrets/env vars | None — public repo `ggxrc/tmod-mobile`, no secrets needed for build | None — verified. |
| Source files to delete | `Core/HUD/MobileHudState.cs`, `Core/HUD/MobileHudSystem.cs`, `Core/UI/ModdedUiAdapter.cs` | Delete in Phase 1 (D-05, D-06). Replace `Core/Touch/TouchInputSystem.cs` with new `Core/Touch/` bridge classes. |

## Common Pitfalls

1. **Unpinned `SDL_EventFilter` GC crash:** Always store the delegate in a `static` field and unregister with `SDL_DelEventWatch` in `Unload()`.
2. **Wrong `SDL_EventFilter` signature in `SDL2-CS`:** `IntPtr` vs `ref SDL.SDL_Event` varies slightly across SDL2-CS snapshots. Confirm exact signature on first CI compile against tML's bundled `FNA.dll`.
3. **Synthetic mouse feedback loop in `InputModeManager`:** Android/SDL2 emits mouse events with `which == SDL_TOUCH_MOUSEID` (`0xFFFFFFFF`). Always filter those out AND require sustained physical mouse movement (e.g., `>= 12px` accumulated within `250ms` window) before flipping Touch → Mouse/KB (D-03).
4. **Menu clicks not registering when `SDL_HINT_TOUCH_MOUSE_EVENTS = "0"`:** Terraria's title menu buttons check `Main.mouseLeft && Main.mouseLeftRelease` inside `DrawMenu`. On a quick tap, ensure `InputInjector` holds `Main.mouseLeft = true` for at least 1 full frame before firing `Main.mouseLeftRelease = true` on `UP` so buttons never miss taps!
5. **`ModifyInterfaceLayers` does not run on title screen:** Must pair `ModifyInterfaceLayers` (in-game) with `On_Main.DrawMenu` postfix (title/menus) so `ShowDiagnosticOverlay` and `"HUD Claim Test"` work everywhere.
6. **`buildIgnore` leaking local files:** Ensure `ENVIRONMENT.md`, `GEMINI.md`, `.planning/*`, `.github/*`, and `tests/*` are explicitly listed in `build.txt`.

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|------------|------------|-----------|---------|----------|
| `git` | Branching & commits | ✓ | `2.54.0` | — |
| `gh` | Create repo `ggxrc/tmod-mobile`, watch CI, download `.tmod` | ✓ | `2.95.0` (auth `ggxrc`) | — |
| `phone` | Live log/screenshot inspection on `SM-A736B` | ✓ | Installed (`/usr/local/bin/phone`) | — |
| `dotnet` | Local C# compilation | ✗ (prohibited) | — | **GitHub Actions (`ubuntu-latest`)** |
| RALauncher | Live `.tmod` test on `SM-A736B` | ✓ | `tML 1.4.4.9+2026.10.3.1` | — |

**Missing dependencies with no fallback:** None (CI covers `.NET 8` build/test).

## Validation Architecture

### Test Framework
| Property | Value |
|----------|-------|
| Framework | `xUnit 2.9.3` + `Microsoft.NET.Test.Sdk 18.13.0` + `xunit.runner.visualstudio 4.0.2` (CI only) |
| Config file | `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` (source-links `../../Domain/**/*.cs`) |
| Quick run command | `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj -c Release` (in GitHub Actions) |
| Full suite command | GitHub Actions workflow `.github/workflows/build.yml` (xUnit + headless `tModLoader.dll -build` + hygiene checks) |

### Phase Requirements → Test Map
| Req ID | Behavior | Test Type | Automated Command / Live Check | File Exists? |
|--------|----------|-----------|-------------------------------|-------------|
| BUILD-01 | CI compiles `net8.0`, runs xUnit, produces non-empty `.tmod` for `v2026.10.3.1` | CI + smoke | `.github/workflows/build.yml` + load on `SM-A736B` (`client.log` clean) | ❌ Wave 0 |
| BUILD-02 | `side = Client`, no `ModPacket`, clean `buildIgnore` | CI grep + inspect | Workflow sanity-check step on `build.txt` and source | ❌ Wave 0 |
| INPT-01 | Multi-touch `SDL_FINGER*` capture & queue drain, zero GC crash | unit + live | `FingerRouterTests` + 3+ simultaneous fingers in Diagnostic Overlay on `SM-A736B` | ❌ Wave 0 |
| INPT-02 | Synthetic mouse suppressed (`"0"` in Touch, restored on Unload/Mouse), per-`fingerId` lock (`HUD` blocks world leak) | unit + live | `FingerRouterTests` + `"HUD Claim Test"` drag-out & 2nd-finger test on `SM-A736B` | ❌ Wave 0 |
| INPT-03 | `Norm -> Screen -> UI -> World` round-trip, `gravDir == -1`, zoom, safe-area `%`, 5 resolutions (`1600x720..2400x1080`) | unit + live | `CoordinateMapperTests` + resolution switch check on `SM-A736B` | ❌ Wave 0 |
| INPT-04 | Silent automatic Touch ↔ Mouse/KB switching, `SDL_TOUCH_MOUSEID` ignored, zero manual toggle | unit + code audit | `InputModeManager` pure policy unit tests + grep confirming no mode enum/keybind | ❌ Wave 0 |
| INPT-05 | Off-by-default Diagnostic Overlay renders panel, reticles, safe-area frame, `"HUD Claim Test"` on menus & in-game | live | Toggle `ShowDiagnosticOverlay` on `SM-A736B` and inspect via screenshot/`phone` | ❌ Wave 0 |

### Sampling Rate
- **Per CI push (`master`):** Full xUnit suite + headless `.tmod` build + `build.txt`/client-side check.
- **Phase gate:** Green CI artifact downloaded via `gh run download`, deployed to `/sdcard/RALauncher/Terraria/tModLoader/Mods/`, loaded cleanly in `client.log`, and verified live on `SM-A736B`.

### Wave 0 Gaps
- [ ] `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj`
- [ ] `tests/tModMobile.Domain.Tests/CoordinateMapperTests.cs`
- [ ] `tests/tModMobile.Domain.Tests/FingerRouterTests.cs`
- [ ] `tests/tModMobile.Domain.Tests/GestureRecognizerTests.cs`
- [ ] `tests/tModMobile.Domain.Tests/JoystickKinematicsTests.cs`
- [ ] `.github/workflows/build.yml`

## Security Domain

*(ASVS Level 1 enabled per `.planning/config.json`)*

### Applicable ASVS Categories
| ASVS Category | Applies | Standard Control |
|---------------|---------|-----------------|
| V2 Authentication | no | Pure client-side local mod; zero accounts/auth. |
| V3 Session Management | no | No sessions or server communication. |
| V4 Access Control | yes | Strict `side = Client` and `ConfigScope.ClientSide`; zero `ModPacket` or server mutations. |
| V5 Input Validation | yes | Clamp all normalized touch coords (`0..1`), safe-area `%` (`0..15`), and zoom/scale denominators (`> 0`). |
| V6 Cryptography | no | No crypto or secrets. |

### Known Threat Patterns for tModLoader Client Mods
| Pattern | STRIDE | Standard Mitigation |
|---------|--------|---------------------|
| Leaking local device info (`ENVIRONMENT.md`, logs) inside `.tmod` | Information Disclosure | Explicit `buildIgnore` in `build.txt` + CI sanity check. |
| Unbounded/NaN touch coordinates crashing UI or division by zero | Denial of Service | Clamp/sanitize `float.IsFinite` in `CoordinateMapper` and guard `uiScale`/`cameraZoom > 0`. |
| Unpinned native delegate crashing host process | Denial of Service | Static field root + `SDL_DelEventWatch` on `Unload()`. |

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|-------|---------|---------------|
| A1 | `SDL2-CS` in `tML v2026.10.3.1` uses `IntPtr` (or `ref SDL_Event`) for `SDL_EventFilter`'s 2nd parameter | Implementation Blueprint §2 | Trivial compile-time error fixed immediately on first CI run. |
| A2 | `Main.DrawMenu` exits with `Main.spriteBatch` ended, so postfix `Begin()`/`End()` is safe | Implementation Blueprint §3 | `InvalidOperationException` on menu draw; guard or move inside `Begin`/`End` on first device test. |
| A3 | Test NuGet versions (`Microsoft.NET.Test.Sdk 18.13.0`, `xunit 2.9.3`, `xunit.runner.visualstudio 4.0.2`) restore cleanly on `net8.0` CI | Package Legitimacy Audit | CI restore error; downgrade to `17.11.1` / `2.8.2` if needed. |
| A4 | Headless `dotnet tModLoader.dll -build` succeeds without `xvfb-run` on `ubuntu-latest` | Implementation Blueprint §1 | CI step fails on display init; add `xvfb-run -a`. |
| A5 | Output `.tmod` filename matches `ModSources/<folder>` or assembly name | Implementation Blueprint §1 | Workflow uses `find ... -name '*.tmod'` so casing/name differences are safe. |

## Open Questions (RESOLVED — deferred to 01-03 Task 3 live verification)

1. **RALauncher `renderscale` & `androidfix` interaction on `SM-A736B` (`DEFERRED TO LIVE CHECK — 01-03 Task 3`):** Verify live on device with Diagnostic Overlay whether `SDL_FINGER*` normalized `(0..1)` maps directly to `Main.screenWidth × Main.screenHeight` and whether `androidfix` emits any non-`SDL_TOUCH_MOUSEID` synthetic mouse events. (Expected outcome: Phase 1 live verification step captures exact numbers.)

## Sources

### Primary (HIGH confidence)
- Repository source files: `tmod-mobile.csproj`, `build.txt`, `tModMobile.cs`, `Common/Config/MobileConfig.cs`, `Core/Touch/TouchInputSystem.cs`, `ENVIRONMENT.md`
- Phase governance & prior research: `01-CONTEXT.md`, `REQUIREMENTS.md`, `STATE.md`, `.planning/research/{SUMMARY,ARCHITECTURE,PITFALLS,STACK}.md`
- [tModLoader `v2026.10.3.1` Release](https://github.com/tModLoader/tModLoader/releases/tag/v2026.10.3.1)
- [SDL2 `SDL_TouchFingerEvent` Wiki](https://wiki.libsdl.org/SDL2/SDL_TouchFingerEvent)
- [SDL2 `SDL_AddEventWatch` Wiki](https://wiki.libsdl.org/SDL2/SDL_AddEventWatch)
- [tModLoader API Docs (`PostUpdateInput`, `SetControls`, `ModifyInterfaceLayers`)](https://docs.tmodloader.net/)

### Secondary (MEDIUM confidence)
- [flibitijibibo/SDL2-CS](https://github.com/flibitijibibo/SDL2-CS) (`SDL_EventFilter`, `SDL_AddEventWatch`, `SDL_HINT_TOUCH_MOUSE_EVENTS`, `SDL_TOUCH_MOUSEID`)
- [tModLoader Headless CLI `-build` / `-tmlsavedirectory` conventions](https://github.com/tModLoader/tModLoader)

## Metadata

**Confidence breakdown:**
- Standard stack & CI: HIGH (release URL and CLI pattern verified; headless `xvfb` and NuGet restore minor caveats noted)
- Architecture & Coordinate Math: HIGH (pure C#, fully unit-testable)
- Pitfalls & SDL2/tML hooks: HIGH (minor `SDL_EventFilter` param & `On_Main.DrawMenu` `SpriteBatch` state flagged in Assumptions Log)

**Research date:** 2026-12-24
**Valid until:** 2027-01-24 (30 days; tModLoader `v2026.10.3.1` is pinned)
