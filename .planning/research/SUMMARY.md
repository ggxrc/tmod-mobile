# Research Summary — v2.0 (ARM64, Mobile×PC & UI Polish)

*Synthesized: 2026-12-30 from STACK.md, FEATURES.md, ARCHITECTURE.md, and PITFALLS.md*

## Key Decisions & Realities

1. **Build & Runtime:** Local `.NET 10` SDK (`/usr/local/bin/dotnet`) is now allowed for local `dotnet build`/`dotnet test` in addition to GitHub Actions (`ubuntu-latest`). **tModLoader officially runs on `.NET 10`**, so `net8.0` CI artifacts run forward-compatibly on `.NET 10` and automatically gain RyuJIT ARM64 improvements (precise write barrier, escape-analysis stack allocation, Dynamic/Tiered PGO, GC DATAS). Keep `TargetFramework` aligned with CI's pinned tModLoader release until upgraded.
2. **Root Causes of `UIAchievementsMenu` Debt (`07-UAT.md`):**
   - `Limpar Conquistas` overflows right edge because `MinWidth` is only neutralized when `Width.Percent > 0.05f`, `MarginLeft`/`MarginRight` aren't zeroed, wide buttons are skipped (`Height >= parentInner.Height * 0.95f`), `UiSiblingOverlapMath.ResolveHorizontalRow` resets single-item rows to `cursor = 0f`, and `ResolveSiblingOverlaps` runs *before* `fitScale` (never re-run after).
   - `"Digite p/ pesquisar"` touches `X` because `NativeUiAdaptationSystem` has zero `UISearchBar`/`UITextBox` clearance/truncation handling.
3. **Highest-ROI Performance Wins (Before Micro-Optimizing):**
   - Unified `TouchEngineSystem.IsTouchActive` / `IsTelemetryEnabled` fast gate (PC `MouseKeyboard` currently still runs `NativeUiAdaptationSystem` hooks when `Enabled = true` and `InputPreference = Auto`).
   - Fix `DiagnosticOverlaySystem` allocations first (so v2.0 telemetry doesn't pollute its own GC/frame-time numbers).
   - Cache `HudRuntimeBridge.UpdateLayoutAndVisibility()` behind `HudLayoutKey` (currently rebuilds every tick and every touch event).
   - Cache `NativeUiAdaptationSystem` tree state, footer layout, `BooleanElement` offsets, and persistent text-fit overrides (eliminating per-frame recursive `CountChildren` and `FieldInfo` reflection).
   - Bounded `TextMeasureCache` (`(fontId, text, scaleBucket)`, ~512 max) for static/semi-static labels.
   - Eliminate per-frame `List`/`HashSet`/`Split`/closure/string-interpolation allocations across `UniversalModUiSystem`, `MobileInventorySystem`, `TouchControlsEditorSystem`, `MobileMainMenuSystem`, and `SdlTouchBridge`.
   - Consolidate redundant `PointClamp` `SpriteBatch.Begin`/`End` passes.
4. **ARM64 Optimizations (Real vs Placebo):**
   - Prefer portable `Vector<T>`/`Vector128<T>` (guarded by `IsHardwareAccelerated` with scalar fallback) over raw `AdvSimd` (only use `AdvSimd` if a NEON instruction is strictly needed).
   - Use pure-BCL frame-budget EMA throttling (`Stopwatch.GetTimestamp` / `Stopwatch.GetElapsedTime`) with hysteresis for thermal/battery comfort rather than fragile Android JNI calls.
   - Never assume `ProcessArchitecture == Arm64` means Android/Mobile; use `InputMode.Touch`, and `OperatingSystem.IsAndroid()` only for defaults/diagnostics.

## Recommended Phase Ordering

1. **Phase 8:** Telemetry Baseline & Mobile × PC Fast Mode Gate
2. **Phase 9:** Modal Responsive Containment Overhaul & `UISearchBar` Fix
3. **Phase 10:** Zero-Alloc Hot Paths & UI/Text/Layout Caching
4. **Phase 11:** ARM64 `.NET 10` Optimizations & Thermal Frame-Budget Throttling
5. **Phase 12:** Comprehensive UI Polish & v2.0 Verification

## Open Risks

- Exact runtime `UIElement` nesting of `UIAchievementsMenu` (`Limpar Conquistas` and `UISearchBar`) must be verified live on `SM-A736B` after the Phase 9 fix.
- Baseline vs post-optimization `GC.GetAllocatedBytesForCurrentThread` and frame-time delta must be captured live on `SM-A736B` using the Phase 8 zero-alloc telemetry overlay.
