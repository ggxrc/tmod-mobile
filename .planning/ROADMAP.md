# Roadmap: tmod-mobile v2.0 (ARM64, Mobile×PC & UI Polish)

**Milestone:** v2.0 — ARM64, Mobile×PC & UI Polish
**Previous Milestone:** [v0.5 Archive](milestones/v0.5-ROADMAP.md) (Phases 1–7, 26/26 plans shipped)
**Current Phase Range:** Phases 8–12 (5 phases)

## Phase Overview

- [ ] **Phase 8: Telemetry Baseline & Mobile × PC Fast Mode Gate** — Zero-alloc frame-time/GC overlay + unified `IsTouchActive`/`IsTelemetryEnabled` short-circuiting so PC pays ~0 overhead.
- [ ] **Phase 9: Modal Responsive Containment Overhaul & `UISearchBar` Fix** — Fix `UIAchievementsMenu` (`Limpar Conquistas` overflow & `"Digite p/ pesquisar"` collision) and harden universal modal/sibling containment.
- [ ] **Phase 10: Zero-Alloc Hot Paths & UI/Text/Layout Caching** — `HudLayoutKey`, `LayoutBackup` caching, bounded `TextMeasureCache`, elimination of per-frame allocations/reflection, and `SpriteBatch` consolidation.
- [ ] **Phase 11: ARM64 `.NET 10` Optimizations & Thermal Frame-Budget Throttling** — Portable SIMD (`Vector<T>`/`Vector128<T>`), `SearchValues<char>`, cache-friendly `readonly struct` layouts, and EMA frame-budget throttling.
- [ ] **Phase 12: Comprehensive UI Polish & v2.0 Verification** — Shared `UiVisualTokens`, HUD/inventory/editor/menu polish, optional overflow wireframe, and live `SM-A736B` vs PC verification.

---

## Phase Details

### Phase 8: Telemetry Baseline & Mobile × PC Fast Mode Gate
**Goal**: Establish a trustworthy, zero-alloc performance telemetry baseline and cleanly separate Mobile and PC runtime paths so PC `MouseKeyboard` mode incurs near-zero overhead.
**Requirements**: `TELE-01`, `TELE-02`, `TELE-03`, `MODE-01`, `MODE-02`, `MODE-03`
**Plans:** 4 plans

Plans:
**Wave 1**
- [ ] 08-01-PLAN.md — Pure Domain `FrameTelemetryTracker`, `RuntimeModeGate`, unit tests (incl. 0-alloc GC test), and `TouchEngineSystem` / `MobileConfig` fast mode gate

**Wave 2** *(blocked on Wave 1 completion)*
- [ ] 08-02-PLAN.md — Zero-alloc `DiagnosticOverlaySystem` (4 Hz panel, 5s log, `DrawMenuPostfix` batch guard) and ModUI/Screens/Editor fast gates
- [ ] 08-03-PLAN.md — `NativeUiAdaptationSystem` (14+ hooks + instant Touch↔PC restoration) and HUD/Input fast mode gates

**Wave 3** *(blocked on Wave 2 completion)*
- [ ] 08-04-PLAN.md — Full test/purity verification, CI `.tmod` build & deploy, and live `SM-A736B` 4-scenario baseline capture (`08-BASELINE.md`)

**Success Criteria**:
1. `DiagnosticOverlaySystem` uses a fixed `float[120]` frame-time ring buffer, `GC.GetAllocatedBytesForCurrentThread`, `GC.CollectionCount`, and throttled `StringBuilder` formatting with zero per-frame allocations.
2. `DiagnosticOverlaySystem.DrawMenuPostfix` adds zero `SpriteBatch` passes when telemetry is disabled.
3. Every runtime hook checks `TouchEngineSystem.IsTouchActive` (or `IsTelemetryEnabled`) as its first branch; PC `MouseKeyboard` mode preserves untouched vanilla/modded UI and instant Touch ↔ Mouse/KB switching works cleanly.
4. Baseline telemetry numbers are capturable on `SM-A736B` before Phases 9–11.

### Phase 9: Modal Responsive Containment Overhaul & `UISearchBar` Fix
**Goal**: Permanently resolve the `v0.5` `UIAchievementsMenu` containment debt and make modal/sibling layout containment reliable across vanilla, tML native, and third-party modded UIs in all locales.
**Requirements**: `MODL-01`, `MODL-02`, `MODL-03`, `MODL-04`
**Success Criteria**:
1. `UIAchievementsMenu` `Limpar Conquistas` button stays strictly inside the right modal boundary across aspect ratios and locales (including post-`fitScale` re-run and single-item row centering).
2. `UISearchBar` / `UITextBox` localized placeholders (e.g., `"Digite p/ pesquisar"`) have guaranteed right-side clearance and truncation so they never collide with the clear `X` button.
3. `FitOverflowingTextPanels` uses a shared cached text-fit/ellipsis helper instead of per-frame reflection.
4. Locale/long-label stress tests in `ModUiDomainTests.cs` pass locally under `.NET 10` `dotnet test` and in CI.

### Phase 10: Zero-Alloc Hot Paths & UI/Text/Layout Caching
**Goal**: Eliminate recurring per-frame heap allocations, redundant tree walks, reflection calls, text re-measurements, and extra `SpriteBatch` flushes across all active runtime systems.
**Requirements**: `PERF-01`, `PERF-02`, `PERF-03`, `PERF-04`, `PERF-05`
**Success Criteria**:
1. `HudRuntimeBridge.UpdateLayoutAndVisibility()` rebuilds only when `HudLayoutKey` is dirty (at most once per tick, never per touch event).
2. `NativeUiAdaptationSystem` caches state in `LayoutBackup`, removes per-frame recursive `CountChildren`, and caches footer/`BooleanElement` offset calculations.
3. Bounded `TextMeasureCache` (~512 entries) serves static/semi-static labels across `Core/`.
4. Per-frame `List`/`HashSet`/`Split`/closure/string-interpolation allocations are removed from hot paths in `UniversalModUiSystem`, `MobileInventorySystem`, `TouchControlsEditorSystem`, `MobileMainMenuSystem`, and `SdlTouchBridge`.
5. Redundant `PointClamp` `SpriteBatch.Begin`/`End` passes are consolidated and `HudRuntimeBridge` `RightClick` reflection is cached.

### Phase 11: ARM64 `.NET 10` Optimizations & Thermal Frame-Budget Throttling
**Goal**: Apply genuine, measurable `.NET 10` ARM64 optimizations and pure-BCL thermal/frame-budget throttling while preserving 100% compatibility with desktop builds.
**Requirements**: `ARM-01`, `ARM-02`, `ARM-03`, `ARM-04`
**Success Criteria**:
1. Measurable batch/layout loops use portable `Vector<T>`/`Vector128<T>` (guarded by `IsHardwareAccelerated` + scalar fallback) and `SearchValues<char>` where applicable.
2. Hot-path data structures use `readonly struct` and contiguous arrays for L1 cache locality.
3. Pure-BCL frame-budget EMA throttle (`Stopwatch.GetTimestamp` / `Stopwatch.GetElapsedTime`) with hysteresis smoothly reduces non-critical polish/animation/diagnostic cadence under sustained frame drops.
4. Both SIMD and scalar fallback paths pass local `.NET 10` `dotnet test` and CI; zero unguarded `AdvSimd` or manual `GC.Collect()`.

### Phase 12: Comprehensive UI Polish & v2.0 Verification
**Goal**: Unify visual design tokens and polish every major interface surface, then verify all v2.0 fixes and performance gains live on `SM-A736B` and PC.
**Requirements**: `POLI-01`, `POLI-02`, `POLI-03`, `POLI-04`
**Success Criteria**:
1. Shared `UiVisualTokens` drive consistent typography, contrast, spacing, and iconography across HUD, inventory/containers/shops/crafting, Mod Browser/Config, editor/profiles, and main menus.
2. Tooltips stay clamped inside `CameraSafeSide`; optional overflow wireframe works inside the diagnostic overlay.
3. Local `.NET 10` `dotnet test` and GitHub Actions `.tmod` build are green.
4. Live `SM-A736B` UAT confirms `UIAchievementsMenu` fix, visual polish, and improved frame-time/GC telemetry vs Phase 8 baseline, plus PC `MouseKeyboard` sanity check.

## Progress

| Phase | Plans Complete | Status | Completed |
|-------|----------------|--------|-----------|
| 8. Telemetry Baseline & Mobile × PC Fast Mode Gate | 0/4 | Planned | - |
| 9. Modal Responsive Containment Overhaul & `UISearchBar` Fix | 0/? | Not started | - |
| 10. Zero-Alloc Hot Paths & UI/Text/Layout Caching | 0/? | Not started | - |
| 11. ARM64 `.NET 10` Optimizations & Thermal Frame-Budget Throttling | 0/? | Not started | - |
| 12. Comprehensive UI Polish & v2.0 Verification | 0/? | Not started | - |

---
*Roadmap created: 2026-12-30 for milestone v2.0*
