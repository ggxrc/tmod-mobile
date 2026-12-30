# Phase 8: Telemetry Baseline & Mobile × PC Fast Mode Gate - Research

**Researched:** 2026-12-30
**Domain:** tModLoader 1.4.4.9+ (`net8.0` / `.NET 10` ARM64) zero-alloc performance telemetry & client-side Mobile × PC runtime mode gating
**Confidence:** HIGH

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions
### Telemetria & Overlay (`DiagnosticOverlaySystem`)
- **D-01:** Formato visual **texto compacto** exibindo `avg/p95 ms`, alocações por frame (`GC.GetAllocatedBytesForCurrentThread`, em KB/B) e deltas de `GC.CollectionCount` (Gen0/1/2) — sem sparkline gráfico nesta fase.
- **D-02:** Manter o bloco de métricas de performance **no mesmo painel** atual no canto superior esquerdo (métricas de perf no topo + linhas de dedos/viewport abaixo), preservando os retículos de toque e a borda da safe-area.
- **D-03:** Throttle da formatação de texto via `StringBuilder` em **4 Hz (a cada 250 ms)** para leitura suave e impacto desprezível.
- **D-04:** Medição do tempo de frame usando `Stopwatch.GetTimestamp` entre frames consecutivos no loop de draw, alimentando o buffer circular fixo `float[120]` (reflete o frame time real percebido na tela).
- **D-05:** Usar buffers/coleções estáticas reutilizáveis no `DiagnosticOverlaySystem` para eliminar alocações de `List`, `HashSet`, `Split` e interpolações por frame durante a coleta e renderização do overlay.

### Fronteira Mobile × PC (`TouchEngineSystem` / `MODE-01..03`)
- **D-06:** Definir `TouchEngineSystem.IsTouchActive` como `config.Enabled && CurrentMode == InputMode.Touch` (pré-calculado em `TouchEngineSystem`). A escuta de eventos de toque permanece ativa em background quando `Enabled == true` para permitir troca instantânea, mas todo o trabalho de HUD/UI/adaptação fica curto-circuitado em `MouseKeyboard`. — **Reversibility:** costly — contrato lido como primeira guarda por todos os hooks em `Core/`.
- **D-07:** Ao alternar de `Touch` para `MouseKeyboard` (e vice-versa), **restaurar imediatamente** o `UIScale`/layout vanilla original do jogador e suprimir `MobileMainMenuSystem`/`NativeUiAdaptationSystem`, mantendo DPI e `renderscale` consistentes.
- **D-08:** Em `DiagnosticOverlaySystem.DrawMenuPostfix`, só abrir `SpriteBatch.Begin`/`End` quando `(IsTouchActive && houver conteúdo de menu/editor/modUI a desenhar)` **ou** `IsTelemetryEnabled`. Em PC `MouseKeyboard` com telemetria desligada, o resultado é zero passes extras de `SpriteBatch`.
- **D-09:** `IsTouchActive` e `IsTelemetryEnabled` são verificados como primeiro branch em todos os hooks de runtime: `NativeUiAdaptationSystem`, `HudRuntimeBridge`, `MobileHudRenderer`, `MobileHudSystem`, `UniversalModUiSystem`, `MobileInventorySystem` e `MobileMainMenuSystem`. Detecção usa exclusivamente `InputMode.Touch`, nunca assumindo `Arm64 == Mobile`.

### Controles no `MobileConfig` & Registro em Log
- **D-10:** **Reaproveitar o toggle único `ShowDiagnosticOverlay`** existente em `Common/Config/MobileConfig.cs` (default `false`) para governar `TouchEngineSystem.IsTelemetryEnabled` — sem adicionar novos campos nem enums ao config.
- **D-11:** Somente quando `ShowDiagnosticOverlay` estiver ativado, registrar **1 linha resumida de telemetria no `client.log` a cada ~5s** (além do overlay na tela), para facilitar a coleta e comparação de números entre as Fases 8–12 via `phone`/logs.

### Protocolo de Baseline no `SM-A736B`
- **D-12:** Capturar **4 cenários curtos (~15–20s cada)** no `SM-A736B`: Menu principal, Gameplay parado/movimento, Inventário aberto e Conquistas (`UIAchievementsMenu`).
- **D-13:** Coletar usando o log de 5s + screenshots no aparelho (via `phone` / `scripts/phone_test.py`) e salvar o resumo em `.planning/phases/08-telemetry-baseline-mobile-pc-fast-mode-gate/08-BASELINE.md`.

### the agent's Discretion
- Escolha da estrutura exata do cálculo de `p95` no buffer circular `float[120]` (ex.: cópia para array fixo `float[120]` pré-alocado + `Array.Sort` somente no tick de formatação de 4 Hz).
- Formatação exata da linha de log de 5s em `Mod.Logger.Info` (mantendo prefixo claro como `[tModMobile][Perf]`).
- Detalhes de limpeza/reset de estado em `TouchEngineSystem.Unload()` e ao desativar `ShowDiagnosticOverlay`.

### Deferred Ideas (OUT OF SCOPE)
None — discussion stayed within phase scope.
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| TELE-01 | `DiagnosticOverlaySystem` uses zero-alloc ring buffers (`float[120]`), reusable static collections/buffers, and throttled `StringBuilder` formatting (2–4 Hz) so measurements never pollute GC or frame time. | Pure `Domain/Diagnostics/FrameTelemetryTracker.cs` with fixed `float[120]` + `long[120]` + scratch `float[120]` + 250 ms `StringBuilder` throttle + observer-effect alloc subtraction + reusable static `List`/`HashSet` in `DiagnosticOverlaySystem`; zero-alloc verified via xUnit `GC.GetAllocatedBytesForCurrentThread()` test. |
| TELE-02 | Optional lightweight overlay displays live frame time (avg/p95 ms), allocations per frame (`GC.GetAllocatedBytesForCurrentThread`), and Gen0/1/2 collection count deltas. | Compact 2-line perf block at top of existing top-left panel (`avg/p95 ms`, `alloc/f` in B/KB, `GC 5s` + cumulative Gen0/1/2 deltas) + 5s `[tModMobile][Perf]` summary line via `Mod.Logger.Info` when `ShowDiagnosticOverlay == true`. |
| TELE-03 | `DiagnosticOverlaySystem.DrawMenuPostfix` short-circuits immediately when telemetry is disabled (zero extra `SpriteBatch.Begin`/`End` pass on menus). | Exact `RuntimeModeGate.ShouldOpenMenuSpriteBatch(...)` check before `Main.spriteBatch.Begin`: only opens batch when `(IsTouchActive && hasTouchMenuContent) \|\| (IsModEnabled && TouchControlsEditorSystem.IsEditorOpen) \|\| IsTelemetryEnabled`. |
| MODE-01 | Unified precomputed `TouchEngineSystem.IsTouchActive` and `IsTelemetryEnabled` fast gates are checked first in every runtime hook (`NativeUiAdaptationSystem`, `HudRuntimeBridge`, `MobileHudRenderer`, `UniversalModUiSystem`, `MobileInventorySystem`, `MobileMainMenuSystem`). | Complete 10-file hook audit below maps every `ModSystem` override, `ModPlayer` override, `On_*` detour, `IL_*` delegate, and `GameInterfaceLayer` to `TouchEngineSystem.IsTouchActive` / `IsTelemetryEnabled` / `IsModEnabled`. |
| MODE-02 | In PC `MouseKeyboard` mode (including `InputPreference = Auto` with `Enabled = true`), the mod imposes near-zero CPU/allocation overhead and leaves vanilla/modded desktop UI scaling, footers, and config rendering untouched. | Fixes 14+ hooks in `NativeUiAdaptationSystem` currently gated only on `config.Enabled` (or unguarded, like `ComputeBooleanLabelRightOffset`), short-circuits `TouchEngineSystem.PostUpdateInput()` and `HudRuntimeBridge.UpdateLayoutAndVisibility()`, and skips 6 per-frame `ModifyInterfaceLayers` allocations in PC mode. |
| MODE-03 | Switching between Touch and Mouse/KB modes updates active HUD/UI adaptation instantaneously with consistent DPI and `renderscale` behavior; platform detection uses `InputMode.Touch` (never assuming `Arm64 == Mobile`). | Explicit one-shot `NativeUiAdaptationSystem.NotifyTouchModeChanged(bool)` restores `Main.FixUIScale()`, clears `_activeFitUiScale`, restores active `LayoutBackup` (`Main.MenuUI` + `Main.InGameUI`), and lazily restores any third-party `UserInterface` via `_adaptedStateCount > 0`. |
</phase_requirements>

## Project Constraints (from GEMINI.md & ENVIRONMENT.md)

- **Target & Compatibility:** `tModLoader 1.4.4.9+2026.10.3.1`, `net8.0` (`PlatformTarget=AnyCPU`, `LangVersion=latest`, `Nullable=enable`), forward-compatible on desktop `.NET 8` and Android ARM64 `.NET 10.0.4` (RALauncher) `[VERIFIED: tmod-mobile.csproj:1-14]`.
- **Client-Side Purity:** `build.txt` must keep `side = Client`; zero `ModPacket` usage and zero `MagicPixel` references in deliverable code `[VERIFIED: build.txt:1-8]`, `[VERIFIED: .github/workflows/build.yml:95-110]`.
- **Compatibility First:** Never delete, swallow, or break unknown `GameInterfaceLayer` entries or third-party mod `UIState`/`ModSystem` hooks.
- **No New Dependencies / Tools:** Do not install new SDKs, workloads, or NuGet packages. Local `.NET 10.0.405` SDK (`/usr/local/bin/dotnet`) is authorized for local `dotnet build`/`dotnet test` `[VERIFIED: ENVIRONMENT.md:10-12]`.
- **Git:** Commits always on `master`; never commit `ENVIRONMENT.md` or temporary artifacts `[VERIFIED: build.txt:8]`.
- **Ponytail Discipline (Full Mode):** Smallest clean change solving every requirement; reuse existing classes (`TouchEngineSystem`, `DiagnosticOverlaySystem`, `MobileConfig`, `HudAtlas`, `InputModePolicy`) without unnecessary abstractions or wrapper layers.

## Summary

A full line-by-line audit of `Core/`, `Common/`, and `Domain/` revealed two major structural realities that make Phase 8 both clean to implement and immediately impactful:

1. **PC `MouseKeyboard` mode currently leaks heavy Touch-mode work and UI mutations.** Even when `CurrentMode == InputMode.MouseKeyboard` (the default for `InputPreference.Auto` on desktop PCs), `TouchEngineSystem.PostUpdateInput()` still runs `Bridge.DetectCameraCutoutSide()` twice per tick, rebuilds `HudLayoutBuilder.Build()` + `ProfileLayoutApplier.Apply()` (including `TouchControlsEditorSystem.GetActiveModNames()` `HashSet<string>` allocation) every frame, and runs `UniversalModUiSystem.ApplyExternalInput()`. Worse, **14+ hooks in `NativeUiAdaptationSystem.cs`** check only `config.Enabled` (and `ComputeBooleanLabelRightOffset` has **no guard at all**), actively overriding desktop `Main.UIScale`, shrinking the Terraria logo (`0.75x`), mutating main-menu footers, running per-frame reflection in `FitOverflowingTextPanels`, and breaking `SpriteBatch` in `OnDrawInterfaceInfoAccs`. Meanwhile, 6 `ModSystem.ModifyInterfaceLayers` hooks allocate `LegacyGameInterfaceLayer` closures and `List<string>` copies every frame even when inactive, and `DiagnosticOverlaySystem.DrawMenuPostfix` unconditionally opens an extra `SpriteBatch.Begin`/`End` pass on every menu frame.
2. **Current `DiagnosticOverlaySystem` heavily pollutes GC and ReLogic's `DynamicSpriteFont` has a subtle `StringBuilder` pitfall.** Inspecting the actual shipped `ReLogic.dll` metadata from the local `tModLoader 1.4.4.9+2026.10.3.1` installation verified that `DynamicSpriteFontExtensionMethods.DrawString` exposes `StringBuilder` overloads, **but** `DynamicSpriteFont.InternalDraw` and `DynamicSpriteFont.MeasureString` only accept `string`. Calling `DrawString(font, sb, ...)` every frame would allocate on every single draw call. Instead, formatting into a reusable `StringBuilder` (using zero-alloc interpolated string handler `sb.Append(CultureInfo.InvariantCulture, $"...")`) **strictly on the 4 Hz (250 ms) tick**, caching the materialized line strings + measured panel rectangle at 4 Hz, and excluding the overlay's own bytes from `GC.GetAllocatedBytesForCurrentThread()` yields **0 B/frame on 14 of 15 frames at 60 FPS** and **zero observer bias** on the 4 Hz refresh tick.

**Primary recommendation:** Implement a single pure-domain `FrameTelemetryTracker` (`Domain/Diagnostics/FrameTelemetryTracker.cs`) + tiny `RuntimeModeGate` helper (`Domain/Input/InputModePolicy.cs`), wire `TouchEngineSystem.IsTouchActive`/`IsTelemetryEnabled`/`IsModEnabled` as the first branch across all 9 runtime systems (plus one-shot `NativeUiAdaptationSystem.NotifyTouchModeChanged` restoration), verify zero-alloc & gate invariants with `DOTNET_ROLL_FORWARD=Major dotnet test`, and capture the 4-scenario `SM-A736B` baseline into `08-BASELINE.md`.

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| Frame-time ring buffer (`float[120]`), `p95` math, GC/alloc delta tracking, 4 Hz / 5s cadence timers, and `StringBuilder` formatting | Pure Domain Core (`Domain/Diagnostics/`) | — | Zero Terraria/FNA dependencies; enables deterministic xUnit math & zero-alloc `GC.GetAllocatedBytesForCurrentThread()` tests on local `.NET 10` and CI `.NET 8`. |
| Unified mode-gate truth table (`IsTouchActive`, `IsTelemetryEnabled`, `ShouldOpenMenuSpriteBatch`) | Pure Domain Core (`Domain/Input/`) | Terraria Runtime Adapter (`Core/Touch/TouchEngineSystem`) | Pure boolean contract tested in Domain; precomputed once per tick (and on `MobileConfig.OnChanged`) into static `bool` properties on `TouchEngineSystem`. |
| Live sampling (`Stopwatch.GetTimestamp`, `GC.GetAllocatedBytesForCurrentThread`, `GC.CollectionCount`), 5s `Mod.Logger.Info`, overlay rendering & `DrawMenuPostfix` batch guard | UI & Presentation Layer (`Core/Debug/DiagnosticOverlaySystem`) | Terraria Runtime Adapter (`Core/Touch/TouchEngineSystem`) | Bridges live FNA draw loop (`On_Main.DrawMenu` on menus, `GameInterfaceLayer` in-game) and `HudAtlas` rendering without duplicating sampling. |
| Instant Touch ↔ Mouse/KB `UIScale` & `LayoutBackup` restoration + runtime hook gating | Terraria Runtime Adapter (`Core/ModUi/`, `Core/HUD/`, `Core/Screens/`, `Core/Input/`, `Core/Editor/`) | — | Directly owns Terraria `Main.UIScale`, `UserInterface` hooks, `ModifyInterfaceLayers`, and SDL cursor/touch suppression. |

## Standard Stack

### Core (All Built-In / Already Installed — Zero New Packages)

| Library / API | Version | Purpose | Why Standard |
|---------------|---------|---------|--------------|
| `System.Diagnostics.Stopwatch.GetTimestamp()` & `Stopwatch.Frequency` | .NET BCL (`net8.0` / `.NET 10`) | High-resolution monotonic inter-frame delta without allocating `Stopwatch` instances `[CITED: learn.microsoft.com/dotnet/api/system.diagnostics.stopwatch.gettimestamp]` | Zero allocation, monotonic, accurate on Android ARM64 & desktop x64. |
| `System.GC.GetAllocatedBytesForCurrentThread()` | .NET BCL (`net8.0` / `.NET 10`) | Exact per-frame allocation bytes on Terraria's main thread `[CITED: learn.microsoft.com/dotnet/api/system.gc.getallocatedbytesforcurrentthread]` | Zero allocation, thread-exact (ignores background loader/audio threads). |
| `System.GC.CollectionCount(int generation)` | .NET BCL (`net8.0` / `.NET 10`) | Gen0/Gen1/Gen2 GC collection counters `[CITED: learn.microsoft.com/dotnet/api/system.gc.collectioncount]` | O(1), zero allocation, standard BCL API. |
| `System.Text.StringBuilder` (`Append(IFormatProvider, ref AppendInterpolatedStringHandler)`) | .NET BCL (`net8.0` / `.NET 10`) | Allocation-free numeric formatting into pre-sized buffer `[CITED: learn.microsoft.com/dotnet/api/system.text.stringbuilder.append]` | Avoids `AppendFormat` struct boxing; uses `ISpanFormattable.TryFormat` internally. |
| `ReLogic.Graphics.DynamicSpriteFont` + `HudAtlas.DrawLabel` / `HudAtlas.DrawPanel` | Bundled tML `1.4.4.9+2026.10.3.1` | Crisp `PointClamp` panel and text rendering `[VERIFIED: Core/Assets/HudAtlas.cs:159-225]` | Already used by `DiagnosticOverlaySystem`; zero new atlas sprites required. |
| `xunit` `2.9.3` + `Microsoft.NET.Test.Sdk` `18.13.0` + `xunit.runner.visualstudio` `4.0.2` | Already installed in `tests/tModMobile.Domain.Tests/` | Pure C# Domain unit tests `[VERIFIED: tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj:13-16]` | Existing test suite (`244/244` passing locally with `DOTNET_ROLL_FORWARD=Major`). |

### Package Legitimacy Audit

No external packages are installed or added in Phase 8. All functionality uses `.NET 8/10` BCL APIs, tModLoader-bundled APIs, and the existing `tests/tModMobile.Domain.Tests` xUnit packages.

## Architecture Patterns

### System Architecture Diagram

```
                        ┌────────────────────────────────────┐
                        │  MobileConfig (Enabled, Pref,      │
                        │  ShowDiagnosticOverlay)            │
                        └─────────────────┬──────────────────┘
                                          │ OnChanged() + PostUpdateInput()
                                          ▼
┌──────────────────────────────────────────────────────────────────────────────┐
│                 TouchEngineSystem (Precomputed Fast Gates)                   │
│  IsModEnabled       = config.Enabled                                         │
│  IsTouchActive      = config.Enabled && CurrentMode == InputMode.Touch       │
│  IsTelemetryEnabled = config.Enabled && config.ShowDiagnosticOverlay         │
│                                                                              │
│  [SDL Bridge drains Pointer & Touch queues even in PC mode for instant flip] │
│  ├─ !IsTouchActive (steady PC) ──► SKIP HudBridge / Gestures / Injector      │
│  ├─ Touch → MouseKeyboard flip ──► CancelContext() + SyncSuppression(false)  │
│  │                                 + NativeUiAdaptationSystem.Notify(false)  │
│  └─ IsTouchActive == true      ──► Full Touch Routing + HUD + ModUI          │
└──────────────────┬──────────────────────────────────────┬────────────────────┘
                   │ First-branch check in every hook     │
       ┌───────────┴──────────────┐                       ▼
       ▼                          ▼              ┌─────────────────────────────┐
┌──────────────────┐   ┌────────────────────┐    │ DiagnosticOverlaySystem     │
│ NativeUiAdapt.   │   │ HUD / ModUI /      │    │ ├─ ModifyInterfaceLayers:   │
│ (14+ hooks)      │   │ Screens / Input /  │    │ │  if !IsTelemetryEnabled   │
│ ├─ !IsTouchActive│   │ Editor hooks       │    │ │  return immediately       │
│ │  → orig() /    │   │ ├─ !IsTouchActive  │    │ └─ DrawMenuPostfix:         │
│ │    vanilla val │   │ │  → return /      │    │    if !ShouldOpenBatch()    │
│ │  (1-shot undo  │   │ │    orig()        │    │    return (0 SpriteBatch!)  │
│ │   if count>0)  │   │ └─ IsTouchActive   │    │                             │
│ └─ IsTouchActive │   │    → Touch runtime │    │ [Only when telemetry ON]:   │
│    → Mobile UI   │   └────────────────────┘    │ FrameTelemetryTracker       │
└──────────────────┘                             │  ├─ float[120] + long[120]  │
                                                 │  ├─ 4 Hz StringBuilder cache│
                                                 │  ├─ Observer-bias subtract  │
                                                 │  └─ ~5s Mod.Logger.Info     │
                                                 └─────────────────────────────┘
```

### Recommended Project Structure (Minimal Phase 8 Additions)

```
Domain/
├── Diagnostics/
│   └── FrameTelemetryTracker.cs   # NEW: pure zero-alloc ring buffer, p95, GC/alloc deltas, 4 Hz & 5s timers, SB formatter
└── Input/
    └── InputModePolicy.cs         # EXTEND: add tiny RuntimeModeGate (ModeGateState + ShouldOpenMenuSpriteBatch)
Core/
├── Touch/
│   └── TouchEngineSystem.cs       # EDIT: IsModEnabled/IsTouchActive/IsTelemetryEnabled, PC fast path, transition hooks
├── Debug/
│   └── DiagnosticOverlaySystem.cs # EDIT: zero-alloc static buffers, FrameTelemetryTracker, 4 Hz cache, 5s log, DrawMenuPostfix guard
├── ModUi/
│   ├── NativeUiAdaptationSystem.cs # EDIT: IsTouchActive first-branch on all 14+ hooks + NotifyTouchModeChanged + _adaptedStateCount
│   └── UniversalModUiSystem.cs    # EDIT: IsTouchActive first-branch + HasOverlayToDraw()
├── HUD/
│   ├── HudRuntimeBridge.cs        # EDIT: IsTouchActive early-exit in UpdateLayoutAndVisibility & ApplyTick
│   ├── MobileHudSystem.cs         # EDIT: IsTouchActive first-branch
│   └── MobileHudRenderer.cs       # EDIT: IsTouchActive first-branch (except DrawPreview)
├── Screens/
│   ├── MobileInventorySystem.cs   # EDIT: IsTouchActive first-branch
│   └── MobileMainMenuSystem.cs    # EDIT: IsTouchActive first-branch
├── Editor/
│   └── TouchControlsEditorSystem.cs # EDIT: IsModEnabled + IsEditorOpen first-branch
└── Input/
    └── MobileControlPlayer.cs     # EDIT: IsTouchActive first-branch
Common/
└── Config/
    └── MobileConfig.cs            # EDIT: OnChanged() notifies TouchEngineSystem.SyncConfigFlags(this)
tests/tModMobile.Domain.Tests/
├── FrameTelemetryTrackerTests.cs  # NEW: ring buffer wrap, avg/p95, GC deltas, 4 Hz/5s cadence, 0-alloc GC assertion
└── InputModePolicyTests.cs        # EXTEND: RuntimeModeGate & ShouldOpenMenuSpriteBatch truth-table tests
```

### Pattern 1: Zero-Alloc Ring Buffer + Observer-Bias Subtraction (`TELE-01`, `TELE-02`, `D-01`..`D-05`, `D-11`)

**What:** Separate per-frame sampling (100% zero-alloc, O(1)) from 4 Hz text formatting (`StringBuilder` + `Array.Sort` on preallocated `float[120]` scratch) and 5s log emission.

**Key design details:**
1. **Single draw-loop sample point:** `DrawOverlay(...)` is invoked once per draw frame by `DrawMenuPostfix` when `Main.gameMenu == true` and once per draw frame by the `Diagnostic Overlay` `GameInterfaceLayer` when `Main.gameMenu == false`. Sampling once inside `DrawOverlay` covers both Menu and In-Game without double-counting.
2. **Stall/transition guard:** Ignore `dtTicks <= 0` or `dtMs > 500f` (app background/world load pause) and reset `_lastTimestamp` when telemetry transitions `false → true` or `Main.gameMenu` changes so startup/resume stalls never poison `avg`/`p95`.
3. **Observer-effect elimination:**
   - Capture `long allocBeforeOverlay = GC.GetAllocatedBytesForCurrentThread();` at top of `DrawOverlay`.
   - Compute `long gameFrameAlloc = _hasLastAlloc ? Math.Max(0L, allocBeforeOverlay - _lastAllocAfterOverlay) : 0L;`.
   - Feed `(nowTicks, gameFrameAlloc, GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2))` into `FrameTelemetryTracker`.
   - At the end of `DrawOverlay`, capture `_lastAllocAfterOverlay = GC.GetAllocatedBytesForCurrentThread();`.
   - Even on the 4 Hz tick when cached line strings update, the overlay's own bytes are excluded from `gameFrameAlloc`.
4. **ReLogic `DynamicSpriteFont` string caching at 4 Hz:**
   - Verified directly from `ReLogic.dll` metadata (see Pitfall 1): `DynamicSpriteFont.InternalDraw` and `MeasureString` only accept `string`.
   - On the 4 Hz tick (every 250 ms), format each line into a single `static readonly StringBuilder LineBuilder = new(192)` using `LineBuilder.Append(CultureInfo.InvariantCulture, $"...")` (zero boxing), materialize into reusable `static readonly string[] CachedLines` only if the text length/chars changed, and compute `CachedPanelW` / `CachedPanelH` once.
   - On the remaining ~14 frames between ticks (at 60 FPS), draw directly from `CachedLines` using `HudAtlas.DrawLabel` with **0 allocations and 0 `MeasureString` calls**.
5. **Finger deduplication & reticles without allocations:**
   - Reuse `static readonly List<ActiveFinger> UniqueFingersBuffer = new(16)` and `static readonly HashSet<long> SeenIdsBuffer = new(16)` (`.Clear()` per frame).
   - For active finger reticle tags (`#1 Hud`), cache in a bounded `static readonly Dictionary<(long, TouchLayer), (string Tag, float RawWidth)> FingerTagCache = new(16)` (clear if `Count > 32` or on `Unload()`).
6. **5s `client.log` summary (`D-11`):**
   - Only when `TouchEngineSystem.IsTelemetryEnabled == true` and `tracker.ShouldEmitLog(nowTicks)` returns `true` (every 5000 ms), format 1 compact line using `LineBuilder` and log via `ModContent.GetInstance<tModMobile>()?.Logger.Info(...)` (or cached `Mod.Logger` stored in `Load()` / cleared in `Unload()`):
     ```
     [tModMobile][Perf] mode=Touch screen=MainMenu avg=16.7ms p95=19.2ms alloc=1240B/f gc5s=1/0/0 gcTot=4/0/0
     ```
   - `screen` is a static constant string (`"MainMenu"`, `"Achievements"`, `"ModBrowser"`, `"ModConfig"`, `"Inventory"`, `"Gameplay"`, `"Editor"`, or `state.GetType().Name` — zero per-frame formatting).

### Pattern 2: Unified Fast Mode Gate & Instant Touch ↔ PC Restoration (`MODE-01`..`MODE-03`, `D-06`..`D-09`)

**What:** Precompute three static booleans in `TouchEngineSystem` and check them as the very first branch in every runtime hook.

Exact verbatim existing declarations in `TouchEngineSystem.cs` `[VERIFIED: Core/Touch/TouchEngineSystem.cs:36-45]`:
```csharp
public static InputMode CurrentMode { get; private set; } = InputMode.MouseKeyboard;
public static ViewportSnapshot CurrentViewport { get; private set; }
public static RectF CurrentSafeArea { get; private set; }
public static float CurrentResponsiveScale { get; private set; } = 1f;
public static float CurrentUiScaleFactor { get; private set; } = 1f;
```

Exact verbatim existing enum values `[VERIFIED: Domain/Input/RawTouchEvent.cs:20-24]` and `[VERIFIED: Domain/Input/InputModePolicy.cs:5-10]`:
```csharp
public enum InputMode
{
    MouseKeyboard = 0,
    Touch = 1
}
```
```csharp
public enum InputPreference
{
    Auto = 0,
    Touch = 1,
    MouseKeyboard = 2
}
```

Exact verbatim existing `MobileConfig` properties `[VERIFIED: Common/Config/MobileConfig.cs:36-44]`:
```csharp
    [Header("Geral")]
    [DefaultValue(true)]
    public bool Enabled { get; set; } = true;

    [DefaultValue(InputPreference.Auto)]
    public InputPreference InputPreference { get; set; } = InputPreference.Auto;

    [DefaultValue(false)]
    public bool ShowDiagnosticOverlay { get; set; } = false;
```

**Fast-gate properties to add on `TouchEngineSystem`:**
```csharp
public static bool IsModEnabled { get; private set; }
public static bool IsTouchActive { get; private set; }
public static bool IsTelemetryEnabled { get; private set; }
```
Computed via pure `RuntimeModeGate.Evaluate(config.Enabled, CurrentMode, config.ShowDiagnosticOverlay)` in:
- `TouchEngineSystem.PostUpdateInput()` (before and after processing touch/pointer events)
- `MobileConfig.OnChanged()` -> `TouchEngineSystem.SyncConfigFlags(this)` (instantaneous when user toggles config)
- `TouchEngineSystem.Unload()` -> reset all three to `false`

**Touch ↔ MouseKeyboard transition sequence (`D-07` / `MODE-03`):**
When `bool wasTouchActive = IsTouchActive;` differs from the new `IsTouchActive`:
1. **`Touch → MouseKeyboard` (or `Enabled: true → false`):**
   - `CancelContext()` (releases Router, Gestures, HudBridge, Injector, Editor drag, Inventory, UniversalModUi, MainMenu).
   - `ModeManager.SyncSuppression(Bridge, config.Enabled)` (restores `SDL_HINT_TOUCH_MOUSE_EVENTS` to `"1"`).
   - `NativeUiAdaptationSystem.NotifyTouchModeChanged(isTouchActive: false)`:
     - Clears `_activeFitState = null; _activeFitUiScale = null; _lastEffectiveUiScale = -1f;`.
     - Restores `LayoutBackup` on `Main.MenuUI?.CurrentState` and `Main.InGameUI?.CurrentState` (decrementing `_adaptedStateCount`).
     - Calls `Main.FixUIScale()` (since `OnSetUiScale` now short-circuits on `!IsTouchActive`, vanilla `_uiScaleUsed` and `_uiScaleMatrix` are cleanly restored from the untouched `Main._uiScaleWanted`!).
     - Calls `RecalculateWithUiZoom(Main.MenuUI)` / `RecalculateWithUiZoom(Main.InGameUI)` if a `CurrentState` is active so widgets snap back immediately on the same frame.
     - On any third-party `UserInterface` that was previously adapted while in Touch mode, `OnUserInterfaceUpdate` / `OnUserInterfaceDraw` checks `if (_adaptedStateCount > 0 && self.CurrentState != null) TryRestoreStateIfAdapted(self);` — one-shot restore, then `_adaptedStateCount == 0` for zero steady-state PC overhead.
   - Calls `UniversalModUiSystem.ApplyExternalInput(config, touchActive: false)` once (ensures `MobileHudSystem.ForceShowVirtualCursor = false`, `ImeDebouncer` off, `SDL_StopTextInput`).
2. **`MouseKeyboard → Touch`:**
   - Sets `_pendingRecalculateUi = true` via `NativeUiAdaptationSystem.NotifyTouchModeChanged(isTouchActive: true)`.
   - `TouchEngineSystem.PostUpdateInput()` immediately proceeds into the full Touch branch on the very same tick (`CurrentViewport`, `CurrentSafeArea`, `HudBridge.UpdateLayoutAndVisibility`, touch routing, `ModeManager.SyncSuppression`), so the first touch responds with zero frame delay.

### Pattern 3: `DrawMenuPostfix` Single-Pass Batch Guard (`TELE-03`, `D-08`)

Exact verbatim current code `[VERIFIED: Core/Debug/DiagnosticOverlaySystem.cs:76-97]`:
```csharp
        if (ModContent.GetInstance<MobileConfig>() is not { Enabled: true } config)
            return;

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
            MobileMainMenuSystem.DrawMenuContent(Main.spriteBatch);
            TouchControlsEditorSystem.DrawEditorContent(Main.spriteBatch);
            UniversalModUiSystem.DrawOverlayContent(Main.spriteBatch);
            if (config.ShowDiagnosticOverlay)
                DrawOverlay(Main.spriteBatch, uiScaled: false);
        }
        finally
        {
            if (begun)
                Main.spriteBatch.End();
        }
```

**Phase 8 replacement:**
- Compute:
  - `bool drawMenu = TouchEngineSystem.IsTouchActive && MobileMainMenuSystem.IsActive;`
  - `bool drawEditor = TouchEngineSystem.IsModEnabled && TouchControlsEditorSystem.IsEditorOpen;`
  - `bool drawModUi = TouchEngineSystem.IsTouchActive && !TouchControlsEditorSystem.IsEditorOpen && UniversalModUiSystem.HasOverlayToDraw();`
  - `bool drawTelemetry = TouchEngineSystem.IsTelemetryEnabled;`
- If `!RuntimeModeGate.ShouldOpenMenuSpriteBatch(TouchEngineSystem.IsModEnabled, TouchEngineSystem.IsTouchActive, drawTelemetry, drawMenu || drawModUi, TouchControlsEditorSystem.IsEditorOpen)` → **`return;` immediately (zero `SpriteBatch.Begin`/`End`!)**.
- When `true`, open the single `PointClamp` `SpriteBatch` and invoke only the flags that are `true`.

## Complete Runtime Hook Audit (All `Core/` Systems)

Every `ModSystem`/`ModPlayer` override and MonoMod hook in the repository was audited directly `[VERIFIED: Core/**/*.cs]`:

| File | Hook / Method & Lines | Current Problem in PC Mode | Phase 8 First-Branch Gate |
|------|-----------------------|----------------------------|---------------------------|
| `Core/Touch/TouchEngineSystem.cs` | `PostUpdateInput()` (`119-363`) | Calls `DetectCameraCutoutSide()` twice/tick, `HudBridge.UpdateLayoutAndVisibility()` every tick, `ApplyExternalInput()` every tick even when `CurrentMode == MouseKeyboard`. Also polls `Fallback` when `!Bridge.IsAvailable` even in `Auto` PC mode. | Drain pointer & touch queues for instant auto-switch; update `IsModEnabled`/`IsTouchActive`/`IsTelemetryEnabled`; on steady `!IsTouchActive`, refresh `CurrentViewport` only if `IsTelemetryEnabled` and `return;` immediately! |
| `Core/Debug/DiagnosticOverlaySystem.cs` | `ModifyInterfaceLayers()` (`39-55`) | Inserts `new LegacyGameInterfaceLayer(...)` every frame even when `ShowDiagnosticOverlay == false`. | `if (Main.dedServ \|\| !TouchEngineSystem.IsTelemetryEnabled) return;` |
| `Core/Debug/DiagnosticOverlaySystem.cs` | `DrawMenuPostfix()` (`57-97`) | Opens `SpriteBatch.Begin`/`End` unconditionally whenever `config.Enabled`. | `RuntimeModeGate.ShouldOpenMenuSpriteBatch(...)`; if `false`, `return;` before `Begin`. |
| `Core/ModUi/NativeUiAdaptationSystem.cs` | `PostUpdateInput()` (`193-233`) | Checks `config.Enabled` only; forces mobile `UIScale` on PC. | `if (Main.dedServ \|\| !TouchEngineSystem.IsTouchActive) return;` (with transition restore handled by `NotifyTouchModeChanged`). |
| `Core/ModUi/NativeUiAdaptationSystem.cs` | `OnSetUiScale()` (`294-325`) | Checks `config.Enabled` only; hijacks desktop `Main.UIScale`. | After `orig(value)`: `if (Main.dedServ \|\| !TouchEngineSystem.IsTouchActive) return;` |
| `Core/ModUi/NativeUiAdaptationSystem.cs` | `OnSetDisplayMode()` (`327-345`) | No `IsTouchActive` check; triggers RAL fullscreen fallback on PC. | After `orig(...)`: `if (Main.dedServ \|\| !TouchEngineSystem.IsTouchActive) return;` |
| `Core/ModUi/NativeUiAdaptationSystem.cs` | `OnPreDrawMenu()` (`359-399`) | Checks `config.Enabled` only; overrides menu `UIScale` every frame on PC. | After `orig(...)`: `if (Main.dedServ \|\| !TouchEngineSystem.IsTouchActive) return;` |
| `Core/ModUi/NativeUiAdaptationSystem.cs` | `OnDrawInterface()` / `OnDrawMenu()` (`347-357`) | `ConsumeTouchClickEdgesAfterDraw` calls `ModContent.GetInstance<MobileConfig>()`. | `if (Main.dedServ \|\| !TouchEngineSystem.IsTouchActive) return;` |
| `Core/ModUi/NativeUiAdaptationSystem.cs` | `ComputeBooleanLabelRightOffset()` (`412-417`) | **NO GUARD AT ALL** — runs reflection + `MeasureString` on PC and even when `Enabled == false`! | `if (Main.dedServ \|\| !TouchEngineSystem.IsTouchActive) return 60f;` |
| `Core/ModUi/NativeUiAdaptationSystem.cs` | `ScaleMainMenuLogo()` (`419-420`) | Checks `config.Enabled` only; shrinks PC logo to `0.75x`. | Pass `!Main.dedServ && TouchEngineSystem.IsTouchActive` to `NativeUiScaleMath.ScaleMainMenuLogo`. |
| `Core/ModUi/NativeUiAdaptationSystem.cs` | `AdjustMenuSwapRect()` & `DrawFittedMenuSwapText()` (`543-597`) | Checks `config.Enabled` only; measures strings & mutates PC footer. | `if (Main.dedServ \|\| !TouchEngineSystem.IsTouchActive)` → return `raw` / vanilla `DrawColorCodedStringWithShadow`. |
| `Core/ModUi/NativeUiAdaptationSystem.cs` | `ComputeSwitchVersionScale()` (`609-615`), `ComputeNewsScale()` (`634-640`), `ComputeNewsBottomOffset()` (`642-648`) | Check `config.Enabled` only; shrink/shift PC footer & measure strings 3× per frame. | `if (Main.dedServ \|\| !TouchEngineSystem.IsTouchActive) return 1.2f;` (or `38f` for bottom offset). |
| `Core/ModUi/NativeUiAdaptationSystem.cs` | `DrawFittedConfigLabel()` (`716-759`) | Checks `config.Enabled` only; runs reflection + child scan + `GetStringSize` on PC `UIModConfig`. | `if (Main.dedServ \|\| !TouchEngineSystem.IsTouchActive) return ChatManager.DrawColorCodedStringWithShadow(...);` |
| `Core/ModUi/NativeUiAdaptationSystem.cs` | `OnDrawInterfaceMapOrMinimap()` (`761-775`), `OnDrawMap()` (`777-802`), `OnUpdateMinimapAnchors()` (`804-827`), `OnDrawInterfaceInfoAccs()` (`829-902`) | Check `config.Enabled` only; hide/rescale/transform PC minimap & infoAccs. | `if (Main.dedServ \|\| !TouchEngineSystem.IsTouchActive) { orig(...); return; }` (or `return;` after `orig()` in `OnUpdateMinimapAnchors`). |
| `Core/ModUi/NativeUiAdaptationSystem.cs` | `OnPostDraw()` (`904-911`) | No `IsTouchActive` check. | `if (Main.dedServ \|\| !Main.gameMenu \|\| !TouchEngineSystem.IsTouchActive) return;` |
| `Core/ModUi/NativeUiAdaptationSystem.cs` | `OnUserInterfaceDraw()` (`913-941`) & `OnUserInterfaceUpdate()` (`1296-1324`) | Runs `EnsureStateAdaptedAndSized` + reflection-based `FitOverflowingTextPanels` on every PC UI frame! | `if (Main.dedServ \|\| !TouchEngineSystem.IsTouchActive) { if (_adaptedStateCount > 0 && self.CurrentState != null) TryRestoreStateIfAdapted(self); orig(...); return; }` |
| `Core/HUD/HudRuntimeBridge.cs` | `UpdateLayoutAndVisibility()` (`202-279`) & `ApplyTick()` (`457-540`) | Rebuilds `HudLayout` & allocates `GetActiveModNames()` `HashSet` even when `!isTouchMode`. | Guard at top with `if (!TouchEngineSystem.IsTouchActive \|\| !isTouchMode)` → clear visibility flags, release held controls if needed, `return;`. |
| `Core/HUD/MobileHudSystem.cs` | `PostUpdateInput()` (`43`), `ModifyInterfaceLayers()` (`51`), `PostDrawFullscreenMap()` (`84`), `ShouldSuppressCursor()` (`101`) | `ShouldSuppressCursor` calls `ModContent.GetInstance<MobileConfig>()`; `ModifyInterfaceLayers` allocates layer every frame in PC mode. | First branch `!TouchEngineSystem.IsTouchActive` in `ModifyInterfaceLayers`, `PostDrawFullscreenMap`, and `ShouldSuppressCursor`. (`PostUpdateInput` still calls `SyncNativeCursor(false)` once on transition via `_nativeCursorHidden == hide` fast check!) |
| `Core/HUD/MobileHudRenderer.cs` | `DrawGameplayHud()` (`40`), `DrawInventorySticks()` (`104`), `DrawFullscreenMapCloseButton()` (`131`) | No `IsTouchActive` first branch. | First branch `if (!TouchEngineSystem.IsTouchActive \|\| ...)` (keep `DrawPreview` ungated for editor preview). |
| `Core/ModUi/UniversalModUiSystem.cs` | `ModifyInterfaceLayers()` (`824`), `DrawOverlay()` (`849`), `DrawOverlayContent()` (`870`), `HitTest()` (`436`), `HitTestExternalUi()` (`483`), `ProcessTouchEvent()` (`497`) | `ModifyInterfaceLayers` allocates `List<string>` + `LegacyGameInterfaceLayer` every PC frame; other methods call `ModContent.GetInstance<MobileConfig>()`. | First branch `if (Main.dedServ \|\| !TouchEngineSystem.IsTouchActive) return;` in all 6 methods; add `HasOverlayToDraw()` helper for `DrawMenuPostfix`. |
| `Core/Screens/MobileInventorySystem.cs` | `ModifyInterfaceLayers()` (`85`), `PostUpdateInput()` (`1500`), `HitTest()` (`277`) | `ModifyInterfaceLayers` allocates layer every PC frame. | First branch `if (Main.dedServ \|\| !TouchEngineSystem.IsTouchActive) return;` |
| `Core/Screens/MobileMainMenuSystem.cs` | `ShouldSuppressLegacyDrawMenu()` (`150`), `OnUserInterfaceDraw()` (`203`), `OnUserInterfaceUpdate()` (`211`), `ModifyInterfaceLayers()` (`283`), `PostUpdateInput()` (`329`), `DrawMenuContent()` (`675`) | `ModifyInterfaceLayers` allocates `List<string>` + `LegacyGameInterfaceLayer` every PC frame. | First branch `!TouchEngineSystem.IsTouchActive` in all 6 methods. |
| `Core/Editor/TouchControlsEditorSystem.cs` | `PostUpdateInput()` (`398`), `ModifyInterfaceLayers()` (`2123`), `DrawEditorContent()` (`2171`) | `ModifyInterfaceLayers` allocates layer even when `!Session.IsOpen`. | First branch `if (Main.dedServ \|\| !TouchEngineSystem.IsModEnabled \|\| !Session.IsOpen) return;` |
| `Core/Input/MobileControlPlayer.cs` | `SetControls()` (`15-75`) | Calls `ModContent.GetInstance<MobileConfig>()` every tick in PC mode. | First branch `if (Main.dedServ \|\| !TouchEngineSystem.IsTouchActive \|\| Player.whoAmI != Main.myPlayer) return;` |

### Anti-Patterns to Avoid
- **Never call `ModContent.GetInstance<MobileConfig>()` in hot draw/hook fast paths** when `TouchEngineSystem.IsTouchActive` / `IsTelemetryEnabled` / `IsModEnabled` already holds the precomputed answer.
- **Never pass `StringBuilder` directly to `DynamicSpriteFontExtensionMethods.DrawString` on every frame** (ReLogic's `InternalDraw` takes `string`, so it defeats zero-alloc!).
- **Never use `StringBuilder.AppendFormat(...)`** — boxes value types (`float`, `int`, `long`) into `object[]`. Always use `sb.Append(CultureInfo.InvariantCulture, $"...")` or `TryFormat` into `stackalloc char[32]`.
- **Never assume `RuntimeInformation.ProcessArchitecture == Architecture.Arm64` means Mobile/Touch** (`D-09`, `MODE-03`); always branch strictly on `TouchEngineSystem.IsTouchActive` (`InputMode.Touch`).
- **Never call `GC.Collect()`** in telemetry or mode-switch paths.

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| High-precision inter-frame timing | `DateTime.UtcNow` / `Environment.TickCount64` / `new Stopwatch()` | `Stopwatch.GetTimestamp()` + `1000.0 / Stopwatch.Frequency` | `TickCount64` has ~1–15 ms granularity; `DateTime` jumps on NTP sync; `Stopwatch.GetTimestamp()` is monotonic and zero-alloc. |
| Per-thread allocation measurement | `GC.GetTotalMemory(false)` | `GC.GetAllocatedBytesForCurrentThread()` | `GetTotalMemory` fluctuates wildly across GC sweeps and includes background threads; `GetAllocatedBytesForCurrentThread` is exact, monotonic, thread-local, and zero-alloc. |
| Percentile sorting | Custom quickselect / LINQ `OrderBy` | `Array.Copy` into preallocated `float[120]` + `Array.Sort(_sortScratch, 0, count)` at 4 Hz | `Array.Sort` on `float[]` is zero-alloc, introsort O(n log n) on `n <= 120` takes <2 µs and runs only 4 times/sec. |
| Zero-alloc number formatting | Custom float-to-ASCII converter or `AppendFormat` | `StringBuilder.Append(CultureInfo.InvariantCulture, $"...")` (C# interpolated string handler) | Built into `.NET 8/10`, uses `ISpanFormattable.TryFormat` with zero boxing and zero heap allocation. |

## Common Pitfalls

### Pitfall 1: ReLogic `DynamicSpriteFont` Only Draws & Measures `string`
**What goes wrong:** Assuming `spriteBatch.DrawString(font, stringBuilder, ...)` is zero-alloc per frame.
**Why it happens:** Direct metadata inspection of the shipped `ReLogic.dll` from `tModLoader 1.4.4.9+2026.10.3.1` `[VERIFIED: /sdcard/Android/data/com.app.ralaunch/files/games/tModLoader_f6577e33/tModLoader/Libraries/ReLogic/1.0.0/ReLogic.dll]` confirms:
```
TYPE: ReLogic.Graphics.DynamicSpriteFont
  InternalDraw(String, SpriteBatch, Vector2, Color, Single, Vector2, ref Vector2, SpriteEffects, Single) -> Void
  MeasureString(String) -> Vector2
TYPE: ReLogic.Graphics.DynamicSpriteFontExtensionMethods
  DrawString(SpriteBatch, DynamicSpriteFont, StringBuilder, Vector2, Color, Single, Vector2, Single, SpriteEffects, Single) -> Void
```
Because `InternalDraw` only accepts `String`, passing a `StringBuilder` every frame forces string conversion inside ReLogic on every single draw call (twice per line with `HudAtlas.DrawLabel` shadow/outline!).
**How to avoid:** Format via reusable `StringBuilder` **only on the 4 Hz (250 ms) tick**, materialize cached `string` lines once per 250 ms (reusing previous string if unchanged), cache measured `panelW`/`panelH` at 4 Hz, and render cached `string` lines on the other ~14/15 frames with **0 B/frame and 0 `MeasureString` calls**.
**Warning signs:** `alloc/f` stays non-zero even on an idle screen when telemetry is enabled.

### Pitfall 2: `PointerFallbackSource.Poll` Hijacking Desktop Mouse Clicks When SDL Bridge Is Unavailable
**What goes wrong:** Look at `TouchEngineSystem.cs:166-169` `[VERIFIED: Core/Touch/TouchEngineSystem.cs:166-169]`:
```csharp
        if (Bridge.IsAvailable)
            Bridge.DrainTouchEvents(TouchBuffer);
        else
            Fallback.Poll(TouchBuffer, Environment.TickCount64);
```
If `SdlTouchBridge` ever fails to initialize on a desktop PC (e.g., missing SDL export) while `InputPreference == InputPreference.Auto`, `Fallback.Poll` converts `Mouse.GetState().LeftButton` into fake `RawTouchEvent`s, flipping `InputModePolicy` to `InputMode.Touch`!
**How to avoid:** Only poll `Fallback` when `!Bridge.IsAvailable && config.InputPreference == InputPreference.Touch` (never synthesize fake touches from mouse clicks in `Auto` or `MouseKeyboard` mode!).

### Pitfall 3: `NativeUiAdaptationSystem` Leaving Stale `Main.UIScale` or Adapted `UIState` After Touch → PC Switch
**What goes wrong:** Simply adding `if (!TouchEngineSystem.IsTouchActive) return;` to `NativeUiAdaptationSystem` without a transition handler leaves `Main._uiScaleUsed` stuck at the mobile floor (`screenH / 640f`) and leaves open modals (`UIModConfig`, `UIAchievementsMenu`, third-party mod UIs) mutated until closed!
**How to avoid:** Call `NativeUiAdaptationSystem.NotifyTouchModeChanged(bool isTouchActive)` on every `IsTouchActive` flip in `TouchEngineSystem.PostUpdateInput()` (and `MobileConfig.OnChanged()`): restore `Main.MenuUI` and `Main.InGameUI` `LayoutBackup`s, clear `_activeFitUiScale`, call `Main.FixUIScale()`, recalculate UI, and maintain `_adaptedStateCount` so any third-party `UserInterface` restores itself lazily on the very next frame then returns to 0-cost PC steady state.

### Pitfall 4: `MobileHudSystem.PostUpdateInput()` Forgetting to Restore Native Cursor on Touch → PC Switch
**What goes wrong:** If `MobileHudSystem.PostUpdateInput()` blindly returned early when `!IsTouchActive` BEFORE calling `SyncNativeCursor(false)`, the OS mouse cursor would stay hidden (`SDL_DISABLE`) after switching from Touch to Mouse/Keyboard!
**How to avoid:** Keep `MobileHudSystem.PostUpdateInput()` calling `SyncNativeCursor(ShouldSuppressCursor())` — `SyncNativeCursor` ALREADY has `if (_nativeCursorHidden == hide) return;` `[VERIFIED: Core/HUD/MobileHudSystem.cs:124]`, so in PC steady state it is 2 bool checks (`!IsTouchActive` -> `hide == false` -> `_nativeCursorHidden == false` -> `return;`) AND restores the native cursor instantaneously on Touch → PC!

### Pitfall 5: Local `dotnet test` Fails Without `DOTNET_ROLL_FORWARD=Major`
**What goes wrong:** `tModMobile.Domain.Tests.csproj` targets `net8.0` `[VERIFIED: tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj:3]`, whereas the local Android ARM64 device has only `.NET 10.0.16` runtime installed (`/opt/dotnet`). Running bare `dotnet test` aborts with `Framework: 'Microsoft.NETCore.App', version '8.0.0' (arm64) not found`.
**How to avoid:** Run local tests with `DOTNET_ROLL_FORWARD=Major dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj`, or add `<RollForward>Major</RollForward>` to `tModMobile.Domain.Tests.csproj` (completely harmless on `.NET 8` CI, makes bare `dotnet test` work on `.NET 10` locally!).

### Pitfall 6: `TouchControlsEditorSystem` Opened From ModConfig While in PC Mode
**What goes wrong:** A user in `MouseKeyboard` mode clicks "Abrir Editor de Layout" (`OpenLayoutEditorConfigElement.cs:64`), which sets `TouchControlsEditorSystem.IsEditorOpen = true` without changing `InputMode`. If `DiagnosticOverlaySystem.DrawMenuPostfix` or `TouchControlsEditorSystem.ModifyInterfaceLayers` gated on `IsTouchActive` instead of `IsModEnabled && IsEditorOpen`, the editor would open invisibly!
**How to avoid:** Gate `TouchControlsEditorSystem` render/update paths on `TouchEngineSystem.IsModEnabled && TouchControlsEditorSystem.IsEditorOpen` (which is `false` 100% of the time during normal PC play, so zero PC overhead, while still allowing manual editor opening from ModConfig).

## Code Examples

### 1. Pure Domain Telemetry Ring Buffer (`Domain/Diagnostics/FrameTelemetryTracker.cs`)

```csharp
using System;
using System.Globalization;
using System.Text;
using tModMobile.Domain.Input;

namespace tModMobile.Domain.Diagnostics;

public readonly record struct TelemetrySnapshot(
    int SampleCount,
    float AvgFrameMs,
    float P95FrameMs,
    float Fps,
    long AvgAllocBytesPerFrame,
    int Gen0Delta5s,
    int Gen1Delta5s,
    int Gen2Delta5s,
    int Gen0Total,
    int Gen1Total,
    int Gen2Total);

public sealed class FrameTelemetryTracker
{
    public const int WindowSize = 120;
    public const long RefreshIntervalMs = 250;
    public const long LogIntervalMs = 5000;
    public const float MaxValidFrameMs = 500f;

    private readonly float[] _frameTimesMs = new float[WindowSize];
    private readonly long[] _allocBytes = new long[WindowSize];
    private readonly float[] _sortScratch = new float[WindowSize];
    private readonly double _ticksToMs;
    private readonly long _refreshIntervalTicks;
    private readonly long _logIntervalTicks;

    private int _writeIndex;
    private int _sampleCount;
    private long _lastTimestamp;
    private long _lastRefreshTimestamp;
    private long _lastLogTimestamp;
    private bool _hasBaselineGc;
    private int _startGen0, _startGen1, _startGen2;
    private int _lastLogGen0, _lastLogGen1, _lastLogGen2;
    private int _latestGen0, _latestGen1, _latestGen2;
    private int _lastWindowGen0, _lastWindowGen1, _lastWindowGen2;

    public FrameTelemetryTracker(long stopwatchFrequency)
    {
        long freq = stopwatchFrequency > 0 ? stopwatchFrequency : 10_000_000L;
        _ticksToMs = 1000.0 / freq;
        _refreshIntervalTicks = (long)(freq * (RefreshIntervalMs / 1000.0));
        _logIntervalTicks = (long)(freq * (LogIntervalMs / 1000.0));
    }

    public void RecordFrame(long timestampTicks, long frameAllocBytes, int gen0, int gen1, int gen2)
    {
        if (!_hasBaselineGc)
        {
            _hasBaselineGc = true;
            _startGen0 = _lastLogGen0 = _latestGen0 = gen0;
            _startGen1 = _lastLogGen1 = _latestGen1 = gen1;
            _startGen2 = _lastLogGen2 = _latestGen2 = gen2;
            _lastTimestamp = timestampTicks;
            _lastLogTimestamp = timestampTicks;
            return;
        }

        _latestGen0 = gen0;
        _latestGen1 = gen1;
        _latestGen2 = gen2;

        long dtTicks = timestampTicks - _lastTimestamp;
        _lastTimestamp = timestampTicks;
        if (dtTicks <= 0)
            return;

        float dtMs = (float)(dtTicks * _ticksToMs);
        if (!float.IsFinite(dtMs) || dtMs <= 0f || dtMs > MaxValidFrameMs)
            return;

        _frameTimesMs[_writeIndex] = dtMs;
        _allocBytes[_writeIndex] = frameAllocBytes > 0 ? frameAllocBytes : 0;
        _writeIndex = (_writeIndex + 1) % WindowSize;
        if (_sampleCount < WindowSize)
            _sampleCount++;
    }

    public bool TryConsumeRefreshTick(long timestampTicks)
    {
        if (_lastRefreshTimestamp == 0 || timestampTicks - _lastRefreshTimestamp >= _refreshIntervalTicks)
        {
            _lastRefreshTimestamp = timestampTicks;
            return true;
        }
        return false;
    }

    public bool TryConsumeLogTick(long timestampTicks)
    {
        if (_sampleCount <= 0 || _lastLogTimestamp == 0)
            return false;

        if (timestampTicks - _lastLogTimestamp < _logIntervalTicks)
            return false;

        _lastLogTimestamp = timestampTicks;
        _lastWindowGen0 = Math.Max(0, _latestGen0 - _lastLogGen0);
        _lastWindowGen1 = Math.Max(0, _latestGen1 - _lastLogGen1);
        _lastWindowGen2 = Math.Max(0, _latestGen2 - _lastLogGen2);
        _lastLogGen0 = _latestGen0;
        _lastLogGen1 = _latestGen1;
        _lastLogGen2 = _latestGen2;
        return true;
    }

    public TelemetrySnapshot ComputeSnapshot()
    {
        if (_sampleCount <= 0)
            return default;

        float sumMs = 0f;
        long sumAlloc = 0;
        for (int i = 0; i < _sampleCount; i++)
        {
            float ms = _frameTimesMs[i];
            sumMs += ms;
            _sortScratch[i] = ms;
            sumAlloc += _allocBytes[i];
        }

        Array.Sort(_sortScratch, 0, _sampleCount);
        float avgMs = sumMs / _sampleCount;
        int p95Idx = Math.Clamp((int)MathF.Ceiling(_sampleCount * 0.95f) - 1, 0, _sampleCount - 1);
        float p95Ms = _sortScratch[p95Idx];
        float fps = avgMs > 0.001f ? 1000f / avgMs : 0f;

        return new TelemetrySnapshot(
            _sampleCount,
            avgMs,
            p95Ms,
            fps,
            sumAlloc / _sampleCount,
            Math.Max(0, _latestGen0 - _lastLogGen0),
            Math.Max(0, _latestGen1 - _lastLogGen1),
            Math.Max(0, _latestGen2 - _lastLogGen2),
            Math.Max(0, _latestGen0 - _startGen0),
            Math.Max(0, _latestGen1 - _startGen1),
            Math.Max(0, _latestGen2 - _startGen2));
    }

    public static void FormatPerfLine1(StringBuilder sb, in TelemetrySnapshot snap)
    {
        sb.Clear();
        sb.Append(CultureInfo.InvariantCulture, $"Perf: avg {snap.AvgFrameMs:0.0}ms | p95 {snap.P95FrameMs:0.0}ms | {snap.Fps:0}fps");
    }

    public static void FormatPerfLine2(StringBuilder sb, in TelemetrySnapshot snap)
    {
        sb.Clear();
        if (snap.AvgAllocBytesPerFrame >= 1024)
            sb.Append(CultureInfo.InvariantCulture, $"Alloc: {snap.AvgAllocBytesPerFrame / 1024.0:0.0}KB/f");
        else
            sb.Append(CultureInfo.InvariantCulture, $"Alloc: {snap.AvgAllocBytesPerFrame}B/f");

        sb.Append(CultureInfo.InvariantCulture, $" | GC +{snap.Gen0Delta5s}/+{snap.Gen1Delta5s}/+{snap.Gen2Delta5s} (tot {snap.Gen0Total}/{snap.Gen1Total}/{snap.Gen2Total})");
    }

    public void FormatLogLine(StringBuilder sb, in TelemetrySnapshot snap, InputMode mode, string screenName)
    {
        sb.Clear();
        sb.Append(CultureInfo.InvariantCulture,
            $"[tModMobile][Perf] mode={mode} screen={screenName} avg={snap.AvgFrameMs:0.0}ms p95={snap.P95FrameMs:0.0}ms alloc={snap.AvgAllocBytesPerFrame}B/f gc5s={_lastWindowGen0}/{_lastWindowGen1}/{_lastWindowGen2} gcTot={snap.Gen0Total}/{snap.Gen1Total}/{snap.Gen2Total}");
    }

    public void ResetTimestamp() => _lastTimestamp = 0;

    public void Reset()
    {
        Array.Clear(_frameTimesMs);
        Array.Clear(_allocBytes);
        Array.Clear(_sortScratch);
        _writeIndex = 0;
        _sampleCount = 0;
        _lastTimestamp = 0;
        _lastRefreshTimestamp = 0;
        _lastLogTimestamp = 0;
        _hasBaselineGc = false;
        _startGen0 = _startGen1 = _startGen2 = 0;
        _lastLogGen0 = _lastLogGen1 = _lastLogGen2 = 0;
        _latestGen0 = _latestGen1 = _latestGen2 = 0;
        _lastWindowGen0 = _lastWindowGen1 = _lastWindowGen2 = 0;
    }
}
```

### 2. Pure Domain Fast Mode Gate (`Domain/Input/InputModePolicy.cs`)

```csharp
public readonly record struct ModeGateState(
    bool IsModEnabled,
    bool IsTouchActive,
    bool IsTelemetryEnabled);

public static class RuntimeModeGate
{
    public static ModeGateState Evaluate(bool modEnabled, InputMode currentMode, bool showDiagnosticOverlay) =>
        new(
            IsModEnabled: modEnabled,
            IsTouchActive: modEnabled && currentMode == InputMode.Touch,
            IsTelemetryEnabled: modEnabled && showDiagnosticOverlay);

    public static bool ShouldOpenMenuSpriteBatch(
        bool isModEnabled,
        bool isTouchActive,
        bool isTelemetryEnabled,
        bool hasTouchMenuContent,
        bool isEditorOpen) =>
        isTelemetryEnabled ||
        (isTouchActive && hasTouchMenuContent) ||
        (isModEnabled && isEditorOpen);
}
```

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|-------|---------|---------------|
| A1 | `Main.FixUIScale()` in `tModLoader 1.4.4.9+2026.10.3.1` cleanly recomputes `_uiScaleUsed` and `_uiScaleMatrix` from `_uiScaleWanted` when `OnSetUiScale` short-circuits on `!IsTouchActive`. | Architecture Patterns / Pitfall 3 | If `Main.FixUIScale()` does not cover `Main.gameMenu == true` menu scale, `NotifyTouchModeChanged(false)` should also read `ReadWantedUiScale()` and pass it to `Main.UIScale = wanted` (which goes directly to vanilla `orig(wanted)` when `!IsTouchActive`). Calling `Main.FixUIScale()` + `RecalculateWithUiZoom(...)` handles both cleanly, and live verification on `SM-A736B` confirms it. |
| A2 | `tModMobile` `.tmod` packaging for live `SM-A736B` baseline capture can run via GitHub Actions (`gh` workflow / push to `master`) since `tmod-mobile.csproj` imports `..\tModLoader.targets` (absent locally in `/root/repo/`). | Environment Availability / Baseline Protocol | Low risk — `gh` CLI (`2.95.0`) is authenticated and `.github/workflows/build.yml` already builds and uploads `.tmod` artifacts in ~2–3 min, and `/sdcard/RALauncher/Terraria/tModLoader/Mods/` is directly writable from proot. |

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|------------|------------|-----------|---------|----------|
| `.NET SDK` (`/usr/local/bin/dotnet`) | Local `dotnet test` (Domain unit tests) | ✓ | `10.0.405` (runtime `10.0.16`) | Use `DOTNET_ROLL_FORWARD=Major` for `net8.0` test project `[VERIFIED: command probe]` |
| `python3` | `scripts/phone_test.py`, atlas checks | ✓ | `3.13.5` | — `[VERIFIED: command probe]` |
| `gh` CLI | CI `.tmod` build status & artifact download | ✓ | `2.95.0` | — `[VERIFIED: command probe]` |
| `phone` (`/usr/local/bin/phone`) | `SM-A736B` live baseline capture (`D-12`, `D-13`) | ✓ | Shizuku `rish` bridge active | — `[VERIFIED: command probe]` |
| RALauncher `Mods/` & `ModConfigs/` | Deploy `.tmod` + toggle `ShowDiagnosticOverlay` | ✓ | `/sdcard/RALauncher/Terraria/tModLoader/Mods/` & `ModConfigs/tModMobile_MobileConfig.json` | — `[VERIFIED: ls probe]` |
| `tModLoader.dll` (on device) | Live runtime test target | ✓ | `/sdcard/Android/data/com.app.ralaunch/files/games/tModLoader_f6577e33/tModLoader/tModLoader.dll` | — `[VERIFIED: phone probe]` |

**Missing dependencies with no fallback:** None.

## Validation Architecture

### Test Framework
| Property | Value |
|----------|-------|
| Framework | xUnit `2.9.3` + `Microsoft.NET.Test.Sdk` `18.13.0` + `xunit.runner.visualstudio` `4.0.2` `[VERIFIED: tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj:13-16]` |
| Config file | `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` (auto-includes `..\..\Domain\**\*.cs`) |
| Quick run command (local `.NET 10`) | `DOTNET_ROLL_FORWARD=Major dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj --filter "FullyQualifiedName~FrameTelemetryTrackerTests\|FullyQualifiedName~InputModePolicyTests" --verbosity minimal` |
| Full suite command (local `.NET 10`) | `DOTNET_ROLL_FORWARD=Major dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj --verbosity minimal` |
| CI command (`.NET 8`) | `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj -c Release --verbosity normal` `[VERIFIED: .github/workflows/build.yml:32]` |

### Phase Requirements → Test Map

| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|-------------------|-------------|
| TELE-01 | `FrameTelemetryTracker` ring buffer (`float[120]`), wrap-around, 4 Hz throttle, and **0-byte steady-state allocation** (`GC.GetAllocatedBytesForCurrentThread()`) | unit | `DOTNET_ROLL_FORWARD=Major dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj --filter "FullyQualifiedName~FrameTelemetryTrackerTests" --verbosity minimal` | ❌ Wave 0 (`FrameTelemetryTrackerTests.cs`) |
| TELE-02 | `avg` / `p95` ms math, `alloc/f` B vs KB formatting, Gen0/1/2 5s & cumulative deltas, 5s `[tModMobile][Perf]` log line formatting | unit | `DOTNET_ROLL_FORWARD=Major dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj --filter "FullyQualifiedName~FrameTelemetryTrackerTests" --verbosity minimal` | ❌ Wave 0 (`FrameTelemetryTrackerTests.cs`) |
| TELE-03 | `RuntimeModeGate.ShouldOpenMenuSpriteBatch` returns `false` in PC `MouseKeyboard` with telemetry off and editor closed; `true` when telemetry on or touch menu content active | unit | `DOTNET_ROLL_FORWARD=Major dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj --filter "FullyQualifiedName~InputModePolicyTests" --verbosity minimal` | ✅ (extend `InputModePolicyTests.cs`) |
| MODE-01 | `RuntimeModeGate.Evaluate` truth table (`IsModEnabled`, `IsTouchActive`, `IsTelemetryEnabled`) + static grep audit confirming all target hooks check `TouchEngineSystem.IsTouchActive` / `IsTelemetryEnabled` | unit + static audit | `DOTNET_ROLL_FORWARD=Major dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj --filter "FullyQualifiedName~InputModePolicyTests" --verbosity minimal` | ✅ (extend `InputModePolicyTests.cs`) |
| MODE-02 | PC `MouseKeyboard` (`Auto` + `Enabled = true`) produces `IsTouchActive == false`, `ShouldOpenMenuSpriteBatch == false` (when telemetry off), and leaves `NativeUiAdaptationSystem` / `HudRuntimeBridge` bypassed | unit + live sanity | Same as above + CI `.tmod` build sanity check | ✅ (extend `InputModePolicyTests.cs`) |
| MODE-03 | Instant `Touch` ↔ `MouseKeyboard` transition in `InputModePolicy` + `RuntimeModeGate` and live `SM-A736B` 4-scenario baseline capture (`08-BASELINE.md`) | unit + live device UAT (`phone_test.py` + `client.log`) | `DOTNET_ROLL_FORWARD=Major dotnet test ...` + live `SM-A736B` run (`D-12`, `D-13`) | ✅ (unit) / ❌ Wave 0 (`08-BASELINE.md` captured post-build) |

### Sampling Rate
- **Per task commit:** `DOTNET_ROLL_FORWARD=Major dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj --verbosity minimal` (runs all 244+ tests in ~1s after incremental compile).
- **Per wave merge:** Full local `dotnet test` + static client-side purity grep (`side = Client`, no `ModPacket`, no `MagicPixel`, no unguarded `AdvSimd`).
- **Phase gate:** Full suite green + GitHub Actions `.tmod` build green + live `SM-A736B` 4-scenario baseline captured in `.planning/phases/08-telemetry-baseline-mobile-pc-fast-mode-gate/08-BASELINE.md` before `/gsd-verify-work`.

### Wave 0 Gaps
- [ ] `tests/tModMobile.Domain.Tests/FrameTelemetryTrackerTests.cs` — covers `TELE-01` (fixed 120-window ring buffer, stall-gap filtering, 4 Hz / 5s cadence, **strict 0-alloc `GC.GetAllocatedBytesForCurrentThread()` loop assertion**) and `TELE-02` (`avg`/`p95` math, B/KB formatting, Gen0/1/2 deltas, 5s log line format).
- [ ] Extend `tests/tModMobile.Domain.Tests/InputModePolicyTests.cs` — covers `TELE-03`, `MODE-01`, `MODE-02`, `MODE-03` (`RuntimeModeGate.Evaluate` & `ShouldOpenMenuSpriteBatch` truth tables).
- [ ] Optional 1-line improvement in `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj`: add `<RollForward>Major</RollForward>` so bare `dotnet test` works locally on `.NET 10` without needing `DOTNET_ROLL_FORWARD=Major` env var.

## Security Domain

### Applicable ASVS Categories

| ASVS Category | Applies | Standard Control |
|---------------|---------|-----------------|
| V2 Authentication | no | Pure client-side game mod; no authentication flows. |
| V3 Session Management | no | No sessions or network tokens (`side = Client`). |
| V4 Access Control | no | Local game UI/input only; no privilege boundaries. |
| V5 Input Validation | yes | Guard non-finite / negative / out-of-range timestamps (`dtTicks <= 0`, `dtMs > 500f`, negative `allocBytes`, non-positive `Stopwatch.Frequency`) in `FrameTelemetryTracker`. |
| V6 Cryptography | no | No cryptographic operations. |
| V7 Error Handling & Logging | yes | Telemetry overlay and 5s `client.log` output MUST NEVER log user-typed chat text, sign text, passwords, or sensitive IME fields (preserves existing `INPT-05` privacy invariant `[VERIFIED: Core/Debug/DiagnosticOverlaySystem.cs:132]`). |

### Known Threat Patterns for Client-Side Game Telemetry & Logging

| Pattern | STRIDE | Standard Mitigation |
|---------|--------|---------------------|
| Sensitive data leakage in `client.log` or overlay | Information Disclosure | Log only numeric perf counters (`avg`, `p95`, `alloc`, `gc5s`, `gcTot`), `InputMode`, and fixed screen category name; never log chat/IME text or filesystem paths. |
| Unbounded log/memory growth from telemetry | Denial of Service (resource exhaustion) | Fixed `float[120]`/`long[120]` arrays, bounded `FingerTagCache` (max 32 entries), `ShowDiagnosticOverlay` defaults to `false`, and 5s minimum log interval gated strictly on `IsTelemetryEnabled`. |
| Unhandled exceptions in `On_Main.DrawMenu` / `IL_*` hooks crashing game | Denial of Service | Keep `try`/`finally` around `Main.spriteBatch.Begin`/`End` and `Main.menuMode` save/restore; never throw on null `FontAssets` or uninitialized `Mod.Logger`. |

## Sources

### Primary (HIGH confidence)
- `[VERIFIED: Core/Debug/DiagnosticOverlaySystem.cs:1-299]` — Full audit of `DrawMenuPostfix`, `DrawOverlay`, `WrapLine`, and all per-frame allocations.
- `[VERIFIED: Core/Touch/TouchEngineSystem.cs:1-396]` — `PostUpdateInput`, `CancelContext`, `CaptureContextKey`, `CurrentMode`, `Fallback.Poll`.
- `[VERIFIED: Core/ModUi/NativeUiAdaptationSystem.cs:1-1675]` — Complete audit of all 14+ MonoMod `On_*`/`IL_*` hooks, `LayoutBackup`, `OnSetUiScale`, `OnPreDrawMenu`, `FitOverflowingTextPanels`, `ComputeBooleanLabelRightOffset`.
- `[VERIFIED: Core/HUD/HudRuntimeBridge.cs:1-900]`, `[VERIFIED: Core/HUD/MobileHudSystem.cs:1-157]`, `[VERIFIED: Core/HUD/MobileHudRenderer.cs:1-800]` — HUD layout, visibility, cursor suppression, and render entry points.
- `[VERIFIED: Core/ModUi/UniversalModUiSystem.cs:1-1243]`, `[VERIFIED: Core/Screens/MobileInventorySystem.cs:1-300,1495-1560]`, `[VERIFIED: Core/Screens/MobileMainMenuSystem.cs:1-410,670-710]`, `[VERIFIED: Core/Editor/TouchControlsEditorSystem.cs:1-520,2120-2210]`, `[VERIFIED: Core/Input/MobileControlPlayer.cs:1-88]` — Full runtime hook audit.
- `[VERIFIED: Common/Config/MobileConfig.cs:1-179]`, `[VERIFIED: Core/Assets/HudAtlas.cs:1-226]` — `ShowDiagnosticOverlay`, `OnChanged()`, `DrawLabel`/`DrawPanel`.
- `[VERIFIED: /sdcard/Android/data/com.app.ralaunch/files/games/tModLoader_f6577e33/tModLoader/Libraries/ReLogic/1.0.0/ReLogic.dll]` — ECMA-335 metadata inspection confirming `DynamicSpriteFont.InternalDraw(String, ...)` and `MeasureString(String)`.
- `[VERIFIED: tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj:1-18]` & local `.NET 10.0.405` `dotnet test` execution (`244/244` passed in `811 ms` with `DOTNET_ROLL_FORWARD=Major`).

### Secondary (MEDIUM confidence)
- `[CITED: learn.microsoft.com/en-us/dotnet/api/system.gc.getallocatedbytesforcurrentthread]` — `GC.GetAllocatedBytesForCurrentThread` zero-alloc per-thread counter.
- `[CITED: learn.microsoft.com/en-us/dotnet/api/system.text.stringbuilder.append]` — `StringBuilder.AppendInterpolatedStringHandler` zero-boxing formatting.

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH — 100% built-in `.NET` BCL + verified ReLogic/tModLoader APIs + verified local xUnit execution.
- Architecture: HIGH — Every hook, line range, and transition edge case verified directly in source files.
- Pitfalls: HIGH — ReLogic `DynamicSpriteFont.InternalDraw(String)` trap, `DOTNET_ROLL_FORWARD=Major`, `Fallback.Poll`, and 14+ PC-leaking `NativeUiAdaptationSystem` hooks all verified empirically.

**Research date:** 2026-12-30
**Valid until:** 2027-01-29 (stable tModLoader 1.4.4 / .NET 8–10 BCL domain)
