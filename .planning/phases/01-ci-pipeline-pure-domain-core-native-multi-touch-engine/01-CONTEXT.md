# Phase 01: CI Pipeline, Pure Domain Core & Native Multi-Touch Engine - Context

**Gathered:** 2026-12-24
**Status:** Ready for planning

<domain>
## Phase Boundary

Deliver a verified, CI-built client-side `.tmod` (`side = Client`) for `tModLoader 1.4.4.9+2026.10.3.1` with:
- Automated headless GitHub Actions build + xUnit pure domain test suite + clean `buildIgnore` packaging (`BUILD-01`, `BUILD-02`)
- Pure, dependency-free domain core (`CoordinateMapper`, `FingerRouter`, `GestureRecognizer`, `JoystickKinematics`) with resolution-independent responsiveness across all 5 device resolutions (720p–1080p) (`INPT-03`)
- Real SDL2 multi-touch capture (`SDL_AddEventWatch` with statically pinned `SDL_EventFilter`, `ConcurrentQueue` drained on main thread, pointer fallback) (`INPT-01`)
- Synthetic mouse suppression (`SDL_HINT_TOUCH_MOUSE_EVENTS = "0"` in Touch Mode, restored on `Unload()` and Mouse/KB mode) + per-`fingerId` ownership locking (`Editor > UI > HUD > Map > World`) with basic unclaimed primary-finger click passthrough so menus work on touch immediately (`INPT-02`)
- Seamless automatic Touch ↔ Mouse/Keyboard switching (mirroring vanilla Terraria's Keyboard/Mouse ↔ Gamepad behavior) (`INPT-04`)
- Off-by-default Input Diagnostic Overlay with safe-area frame and HUD-claim test zone for live on-device verification on `SM-A736B` (`INPT-05`)

Out of scope for Phase 1: authorial pixel-art atlas and gameplay HUD widgets (Phase 2), Touch Controls Editor / profiles / `ModKeybind` buttons (Phase 3), full Universal Mod UI Adapter / IME virtual keyboard / Virtual Cursor fallback (Phase 4), and Mobile Inventory / Containers / Main Menu replacements (Phase 5).

</domain>

<decisions>
## Implementation Decisions

### Automatic Touch ↔ Mouse/Keyboard Switching (`INPT-04`)
- **D-01:** Input mode switching is **100% automatic by usage**, faithfully matching vanilla Terraria's native Keyboard/Mouse ↔ Gamepad switching (`PlayerInput.UsingGamepad`). Touching the screen activates Touch Mode immediately; deliberate physical mouse/keyboard input switches back to Mouse/Keyboard Mode; vanilla Terraria Gamepad switching remains intact and untouched.
- **D-02:** **No manual input-mode toggle exists** — do not add an input-mode enum to `MobileConfig`, do not register a toggle `ModKeybind`, and do not render a floating mode-switch button. `MobileConfig` keeps only the top-level `Enabled` (`bool`, default `true`) toggle to turn the entire mod on/off. *(Explicit user override of the "or manually" phrase in `INPT-04` — honor unconditionally.)*
- **D-03:** In automatic mode, switching from Touch back to Mouse/Keyboard requires **deliberate physical input** (physical mouse button press, sustained physical mouse movement above an anti-noise threshold, or physical keyboard key), strictly filtering `SDL_TOUCH_MOUSEID` synthetic events and transient Android/RALauncher (`androidfix`) noise.
- **D-04:** Mode transitions are **silent** (no toast, banner, or chat popup), identical to vanilla Terraria's Keyboard ↔ Gamepad transition.

### Phase 1 Disposition of `0.1.0` Scaffold & Synthetic Mouse Suppression (`INPT-02`)
- **D-05:** Remove the uncompiled `0.1.0` placeholder HUD (`Core/HUD/MobileHudState.cs` and `Core/HUD/MobileHudSystem.cs` drawing `MagicPixel` rectangles with broken `UIState.Update` timing) in Phase 1. Real pixel-art gameplay HUD controls are introduced cleanly in Phase 2.
- **D-06:** Remove the destructive global `Main.UIScaleWanted = config.TouchUiScale` mutation in `Core/UI/ModdedUiAdapter.cs` in Phase 1 (either remove the placeholder file until Phase 4 or replace with a clean no-op placeholder only if needed — prefer deletion per Ponytail so zero dead code ships).
- **D-07:** Trim `Common/Config/MobileConfig.cs` (`ConfigScope.ClientSide`) so Phase 1 exposes **only settings that have real behavior in Phase 1**: `Enabled`, `LongPressMs`, the 2 symmetric safe-area margin sliders, and `ShowDiagnosticOverlay` (default `false`). Remove dead future-phase fields (`TouchUiScale`, `ControlsOpacity`, `JoystickScale`, `AutoScaleModdedUi`) and reintroduce them only in the phases that implement them.
- **D-08:** Keep `SDL_HINT_TOUCH_MOUSE_EVENTS = "0"` active consistently while in Touch Mode (restoring `"1"` on `Unload()` and whenever Mouse/Keyboard Mode is active), and translate the **unclaimed primary finger** (landing in `UI` or `World` layers) into basic cursor position + left-click through `InputInjector`. Fingers claimed by higher-priority layers (`Editor > UI > HUD > Map`) must never leak clicks into the world. This guarantees Terraria's Title Screen, character/world selection, and `ModConfig` are 100% navigable by touch on `SM-A736B` with RALauncher's external overlay turned off right in Phase 1. — **Reversibility:** `costly` — defines the core per-`fingerId` ownership and cursor-injection contract shared by `SdlTouchBridge`, `FingerRouter`, `InputInjector`, and all downstream UI/HUD phases (Phases 2–5).

### Safe-Area, Resolution Responsiveness (720p–1080p) & Diagnostic Overlay (`INPT-03`, `INPT-05`)
- **D-09:** **Resolution-independent responsiveness across all 5 available device resolutions (720p up to 1080p, e.g., `1600x720` to `2400x1080`):** express safe-area margins as **percentages (`%`)** of viewport width/height and compute a proportional responsive scale factor relative to viewport dimensions (never hardcoded physical pixel offsets/sizes). Changing between any of the 5 resolutions must keep safe-area bounds, diagnostic overlay visuals, and all future Phase 2–5 controls at the **exact same visual/physical size on screen** with accurate touch alignment and zero reconfiguration. — **Reversibility:** `costly` — `CoordinateMapper` and the responsive layout unit system are the foundational geometry contract for Phases 2, 3, 4, and 5.
- **D-10:** Configure safe-area/notch padding in `MobileConfig` via **2 symmetric sliders**: Horizontal Margin (`%`) and Vertical Margin (`%`), with sensible defaults tailored for wide `20:9` screens (`SM-A736B`), covering landscape punch-hole camera cutout in either orientation and bottom navigation gesture inset.
- **D-11:** Optional Input Diagnostic Overlay (`ShowDiagnosticOverlay`, default `false` in `MobileConfig`) renders a complete diagnostic view when enabled:
  1. Compact info panel showing current input mode, viewport resolution, responsive scale factor, `Main.UIScale`, camera zoom, `gravDir`, and per-finger readout (`fingerId`, `Norm`, `Screen`, `UI`, and `World` coordinates + owning layer);
  2. Visual crosshair/reticle drawn directly on every active finger position (labeled with `fingerId` and owning layer);
  3. Subtle border frame outlining the computed safe-area inset rectangle;
  4. Small `"HUD Claim Test"` interactive box inside the safe-area active **only** while `ShowDiagnosticOverlay == true`, claiming any `fingerId` starting inside it on the `HUD` layer so multi-touch + HUD-layer ownership locking (no world click leakage even when dragging out or touching the world with a 2nd finger) can be verified live on `SM-A736B` in Phase 1.

### CI Pipeline, GitHub Repository & Package Metadata (`BUILD-01`, `BUILD-02`)
- **D-12:** Create public GitHub repository `ggxrc/tmod-mobile` (via `gh repo create`) and configure local git remote `origin`; commit exclusively on `master` (push authorized per `ENVIRONMENT.md`).
- **D-13:** Add `.github/workflows/build.yml` on `ubuntu-latest` running `dotnet test` on `tests/tModMobile.Domain.Tests/` (`net8.0`, xUnit) and headless `tModLoader v2026.10.3.1` `.tmod` build (`dotnet tModLoader.dll -build`), triggered on `push` to `master` with `paths-ignore` for `.planning/**` and `README.md`, plus `workflow_dispatch`. Upload the clean `.tmod` file as a GitHub Actions artifact ready for `gh run download`.
- **D-14:** Update `build.txt` metadata to `displayName = TmodMobile`, `author = ggxrc`, `version = 0.1.0`, `side = Client`, `hideCode = false`, `hideResources = false`, `includeSource = true`, and expand `buildIgnore` to exclude `ENVIRONMENT.md`, `GEMINI.md`, `.planning/*`, `.github/*`, `tests/*`, `*.csproj`, `*.sln`, `.git/*`, `bin/*`, `obj/*`, `README.md`.

### the agent's Discretion
- Exact anti-noise movement threshold and debounce window for distinguishing deliberate physical mouse motion from Android/RAL noise (`D-03`).
- Exact default percentage values for the Horizontal and Vertical safe-area sliders and the reference viewport height used to compute the responsive scale factor (`D-09`, `D-10`).
- Exact internal class/struct layout in `Domain/Input/*` and `Core/Touch/*` (following the 4-layer architecture in `.planning/research/ARCHITECTURE.md`).
- Whether `xvfb-run` or headless environment flags are needed in `.github/workflows/build.yml` for `dotnet tModLoader.dll -build` on `ubuntu-latest`.
- Exact visual styling/colors/layout of the Diagnostic Overlay panel, reticles, safe-area frame, and `"HUD Claim Test"` box (using lightweight `SpriteBatch` primitives + `FontAssets.MouseText`).

</decisions>

<canonical_refs>
## Canonical References

**Downstream agents MUST read these before planning or implementing.**

### Project & Phase Governance
- `.planning/PROJECT.md` — Core value, constraints, `SM-A736B` RALauncher runtime baseline, and key architectural decisions
- `.planning/REQUIREMENTS.md` — Formal v1 requirements (`BUILD-01`, `BUILD-02`, `INPT-01`, `INPT-02`, `INPT-03`, `INPT-04`, `INPT-05`)
- `.planning/ROADMAP.md` — Phase 1 goal, `mvp` vertical-slice mode, and 5 observable success criteria
- `.planning/STATE.md` — Current project state, accumulated decisions, and Phase 1 verification items

### Architecture, Stack & Pitfall Specs
- `.planning/research/SUMMARY.md` — Consolidated research findings and Phase 1 risk front-loading rationale
- `.planning/research/ARCHITECTURE.md` — 4-layer split (`Native Input Bridge` → `Pure Domain Core` → `Terraria Runtime Adapter` → `UI & Presentation Layer`), coordinate transform formulas, `SdlTouchBridge` / `FingerRouter` / `InputInjector` contracts
- `.planning/research/PITFALLS.md` — Critical failure modes to prevent in Phase 1 (Pitfalls 1, 2, 3, 4, 5, 7: SDL2 touch-mouse double-firing, GC-pinned delegates, High DPI / `renderscale` coordinates, `PostUpdateInput` vs `SetControls` order, `Main.UIScaleWanted` mutation, headless CI `.tmod` packaging & `buildIgnore`)
- `.planning/research/STACK.md` — Pinned `tModLoader v2026.10.3.1`, `net8.0`, xUnit `2.9.3`, and GitHub Actions headless build pattern

### Local Environment (Untracked)
- `ENVIRONMENT.md` — Local Android (`SM-A736B`) environment rules, `0 MB` local `.NET SDK` prohibition, `phone` CLI bridge, RALauncher mod/log paths, and authorized `origin` push workflow

</canonical_refs>

<code_context>
## Existing Code Insights

### Reusable Assets
- `Common/Config/MobileConfig.cs`: Existing `ModConfig` with `ConfigScope.ClientSide` — trim to Phase 1 active fields (`Enabled`, `LongPressMs`, Horizontal/Vertical safe-area `%` sliders, `ShowDiagnosticOverlay`).
- `tModMobile.cs`: Minimal `Mod` entrypoint class (`namespace tModMobile`) — keep minimal and clean.
- `tmod-mobile.csproj`: Already targets `net8.0`, `AnyCPU`, `LangVersion=latest`, `Nullable=enable` — inspect `<Import Project="..\tModLoader.targets" Condition="Exists('..\tModLoader.targets')" />` against Pitfall 7 so CI build validates tModLoader targets cleanly.
- `build.txt`: Already declares `side = Client` — update `displayName`, `author`, and `buildIgnore` per `D-14`.

### Established Patterns
- Pure `side = Client` and `ConfigScope.ClientSide` enforcement across all config/mod classes.
- Strict separation between pure testable C# domain code (`Domain/`, source-linked into `tests/tModMobile.Domain.Tests/` without `tModLoader.targets` or Terraria/FNA/SDL2 refs) and Terraria/SDL2 runtime adapters (`Core/`).
- Files to clean/replace from `0.1.0` scaffold:
  - Replace `Core/Touch/TouchInputSystem.cs` (single-pointer `Mouse.GetState()` stub) with the Phase 1 SDL2 multi-touch bridge + `FingerRouter` + `InputInjector` architecture.
  - Remove `Core/HUD/MobileHudState.cs` and `Core/HUD/MobileHudSystem.cs` (placeholder `MagicPixel` boxes, rebuilt in Phase 2).
  - Remove `Core/UI/ModdedUiAdapter.cs` (destructive `Main.UIScaleWanted` mutation, rebuilt cleanly in Phase 4).

### Integration Points
- `ModSystem.Load()` / `Unload()` — `SDL_AddEventWatch` / `SDL_DelEventWatch` lifecycle and `SDL_HINT_TOUCH_MOUSE_EVENTS` restoration.
- `ModSystem.PostUpdateInput()` — Drain `ConcurrentQueue<RawTouchEvent>` on main thread, update `InputModeManager`, route fingers through `FingerRouter`, inject basic unclaimed cursor/click.
- `ModPlayer.SetControls()` — Runtime adapter entry point for Phase 1 `InputIntent` plumbing (ready for Phase 2 gameplay controls, respecting debuffs).
- `ModSystem.ModifyInterfaceLayers()` (and menu draw hook if needed) — Render `DiagnosticOverlay` only when `MobileConfig.ShowDiagnosticOverlay == true`, preserving all unknown layers.
- `.github/workflows/build.yml` + `tests/tModMobile.Domain.Tests/` + GitHub remote `ggxrc/tmod-mobile`.

</code_context>

<specifics>
## Specific Ideas

- **Terraria-native seamless input switching:** User explicitly compared Touch ↔ Mouse/Keyboard switching to vanilla Terraria's Keyboard/Mouse ↔ Gamepad behavior ("não existe troca manual. Hoje no jogo você troca do teclado pro controle quando usa eles, isso não vai se perder aqui").
- **Exact visual size preservation across the 5 device resolutions (720p–1080p):** User highlighted that RALauncher/game offers 5 resolutions from 720p up to 1080p and wants responsiveness so every element preserves its exact physical/visual size when switching resolution ("com a mudança da resolução seja responsível a ponto de qualquer coisa ainda manter o seu exato tamanho").
- **Mod branding in `build.txt`:** `displayName = TmodMobile`, `author = ggxrc`, `version = 0.1.0`.

</specifics>

<deferred>
## Deferred Ideas

None — discussion stayed within Phase 1 scope. (Gameplay HUD widgets & pixel-art belong to Phase 2; Touch Controls Editor & `ModKeybind` buttons to Phase 3; Universal Mod UI Adapter, Virtual Keyboard & Virtual Cursor to Phase 4; Tabbed Mobile Inventory, Containers & Menus to Phase 5.)

</deferred>

---

*Phase: 01-ci-pipeline-pure-domain-core-native-multi-touch-engine*
*Context gathered: 2026-12-24*
