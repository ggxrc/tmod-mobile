# Requirements: tmod-mobile v2.0 (ARM64, Mobile×PC & UI Polish)

**Defined:** 2026-12-30
**Core Value:** A player on a phone or touchscreen device can play tModLoader end-to-end — from title screens and Mod Browser through combat, bosses, inventory, crafting, and complex modded UIs — with authentic Terraria Mobile responsiveness, crisp ARM64 performance, and zero blocked or unusable interfaces.

## v2.0 Requirements

### Telemetry & Diagnostics (TELE)

- [ ] **TELE-01**: `DiagnosticOverlaySystem` uses zero-alloc ring buffers (`float[120]`), reusable static collections/buffers, and throttled `StringBuilder` formatting (2–4 Hz) so measurements never pollute GC or frame time.
- [ ] **TELE-02**: Optional lightweight overlay displays live frame time (avg/p95 ms), allocations per frame (`GC.GetAllocatedBytesForCurrentThread`), and Gen0/1/2 collection count deltas.
- [ ] **TELE-03**: `DiagnosticOverlaySystem.DrawMenuPostfix` short-circuits immediately when telemetry is disabled (zero extra `SpriteBatch.Begin`/`End` pass on menus).

### Mobile × PC Separation (MODE)

- [ ] **MODE-01**: Unified precomputed `TouchEngineSystem.IsTouchActive` and `IsTelemetryEnabled` fast gates are checked first in every runtime hook (`NativeUiAdaptationSystem`, `HudRuntimeBridge`, `MobileHudRenderer`, `UniversalModUiSystem`, `MobileInventorySystem`, `MobileMainMenuSystem`).
- [ ] **MODE-02**: In PC `MouseKeyboard` mode (including `InputPreference = Auto` with `Enabled = true`), the mod imposes near-zero CPU/allocation overhead and leaves vanilla/modded desktop UI scaling, footers, and config rendering untouched.
- [ ] **MODE-03**: Switching between Touch and Mouse/KB modes updates active HUD/UI adaptation instantaneously with consistent DPI and `renderscale` behavior; platform detection uses `InputMode.Touch` (never assuming `Arm64 == Mobile`).

### Modal Responsive Containment & Search Clearance (MODL)

- [ ] **MODL-01**: `UIAchievementsMenu` **`Limpar Conquistas`** button stays strictly inside the modal's right boundary across locales/aspect ratios (`MinWidth` neutralized regardless of `Width.Percent`, `MarginLeft`/`MarginRight` zeroed, wide-button skip bug fixed, single-item row centering preserved in `UiSiblingOverlapMath.ResolveHorizontalRow`).
- [ ] **MODL-02**: `ResolveSiblingOverlaps` re-runs *after* `ApplyUiScaleFields(fitScale)` + `RecalculateWithUiZoom` (fixed-point cap = 2) and re-triggers when `UITextPanel` text or width changes dynamically.
- [ ] **MODL-03**: `UISearchBar` / `UITextBox` adaptation enforces right-side clearance and truncation so localized placeholders (e.g., `"Digite p/ pesquisar"`) never collide with the clear `X` button.
- [ ] **MODL-04**: Shared cached text-fit/ellipsis helper replaces per-frame reflection in `FitOverflowingTextPanels`, with locale/long-label stress tests passing in `ModUiDomainTests.cs`.

### Zero-Alloc Hot Paths & UI Caching (PERF)

- [ ] **PERF-01**: `HudRuntimeBridge.UpdateLayoutAndVisibility()` caches results behind `readonly record struct HudLayoutKey` and rebuilds at most once per tick when dirty (no rebuild on every touch event).
- [ ] **PERF-02**: `NativeUiAdaptationSystem` caches tree state in `LayoutBackup` (`ConditionalWeakTable<UIState, LayoutBackup>`), eliminating per-frame recursive `CountChildren` and caching main menu footer / `BooleanElement` right-offset calculations.
- [ ] **PERF-03**: Bounded `TextMeasureCache` (`(fontId, text, scaleBucket)`, ~512 max entries, cleared on `Unload`/culture change) serves static/semi-static `MeasureString`/`GetStringSize` calls across `Core/`.
- [ ] **PERF-04**: Per-frame `List`/`HashSet`/`Split`/closure/string-interpolation allocations are eliminated in hot paths of `UniversalModUiSystem`, `MobileInventorySystem`, `TouchControlsEditorSystem`, `MobileMainMenuSystem`, and `SdlTouchBridge` (`Marshal.PtrToStructure` fast path).
- [ ] **PERF-05**: Redundant `PointClamp` `SpriteBatch.Begin`/`End` passes are consolidated and uncached `RightClick` reflection in `HudRuntimeBridge` is cached.

### ARM64 `.NET 10` Optimizations & Thermal Awareness (ARM)

- [ ] **ARM-01**: Measurable contiguous batch/layout math hot paths use portable `Vector<T>`/`Vector128<T>` (guarded by `IsHardwareAccelerated` + scalar fallback) and `SearchValues<char>` where applicable, without breaking desktop execution.
- [ ] **ARM-02**: Hot-path data structures use `readonly struct` and contiguous arrays for L1 cache locality and reduced branch mispredictions.
- [ ] **ARM-03**: Pure-BCL frame-budget EMA thermal/battery throttle (`Stopwatch.GetTimestamp` / `Stopwatch.GetElapsedTime`) with hysteresis degrades non-critical polish/animation/diagnostic cadence under sustained frame drops on mobile ARM64.
- [ ] **ARM-04**: Zero unguarded `AdvSimd` intrinsics, zero manual `GC.Collect()`, and unit tests covering both SIMD and scalar fallback paths pass locally under `.NET 10` `dotnet test` and in CI.

### Comprehensive UI Polish (POLI)

- [ ] **POLI-01**: Shared `UiVisualTokens` centralize typography scales, contrast pairs, spacing, and iconography rules across all mod UI surfaces.
- [ ] **POLI-02**: Combat HUD (`MobileHudRenderer`) and Inventory/Chests/Shops/Crafting (`MobileInventorySystem`) receive a visual/ergonomic polish pass (spacing, contrast, readability, tooltip clamping inside `CameraSafeSide`).
- [ ] **POLI-03**: Mod Browser, Config menus (`DrawFittedConfigLabel`), Touch Controls Editor/profiles (`TouchControlsEditorSystem`), and main menus (`MobileMainMenuSystem`) receive consistent visual/typography/spacing polish plus optional overflow wireframe under the diagnostic overlay.
- [ ] **POLI-04**: Live verification on `SM-A736B` confirms `UIAchievementsMenu` containment, visual polish, and measurable telemetry improvement vs Phase 8 baseline, alongside PC mode sanity verification.

## Traceability

| Requirement | Phase | Status |
|-------------|-------|--------|
| TELE-01, TELE-02, TELE-03 | Phase 8 | Pending |
| MODE-01, MODE-02, MODE-03 | Phase 8 | Pending |
| MODL-01, MODL-02, MODL-03, MODL-04 | Phase 9 | Pending |
| PERF-01, PERF-02, PERF-03, PERF-04, PERF-05 | Phase 10 | Pending |
| ARM-01, ARM-02, ARM-03, ARM-04 | Phase 11 | Pending |
| POLI-01, POLI-02, POLI-03, POLI-04 | Phase 12 | Pending |

**Coverage:** 22/22 v2.0 requirements mapped (100%).

---
*Requirements defined: 2026-12-30 for milestone v2.0*
