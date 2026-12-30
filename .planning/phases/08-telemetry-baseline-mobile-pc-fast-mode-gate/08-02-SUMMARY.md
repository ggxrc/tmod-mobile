---
phase: 08-telemetry-baseline-mobile-pc-fast-mode-gate
plan: 02
subsystem: diagnostics-and-mode-gate
tags: [telemetry, zero-alloc, mode-gate, spritebatch, overlay]
requires:
  - "08-01"
provides:
  - UniversalModUiSystem.HasOverlayToDraw
  - Zero-alloc DiagnosticOverlaySystem with 4 Hz StringBuilder cache and 5s client.log summary
  - Fast mode gates across UniversalModUiSystem, MobileInventorySystem, MobileMainMenuSystem, and TouchControlsEditorSystem
affects:
  - Core/ModUi/UniversalModUiSystem.cs
  - Core/Screens/MobileInventorySystem.cs
  - Core/Screens/MobileMainMenuSystem.cs
  - Core/Editor/TouchControlsEditorSystem.cs
  - Core/Debug/DiagnosticOverlaySystem.cs
tech-stack:
  added: []
  patterns:
    - First-branch TouchEngineSystem.IsTouchActive / IsModEnabled / IsTelemetryEnabled short-circuits
    - Static reusable StringBuilder, List, HashSet, and bounded Dictionary caches for zero-alloc overlay rendering
    - Observer-bias subtraction using GC.GetAllocatedBytesForCurrentThread before/after overlay draw
key-files:
  created: []
  modified:
    - Core/ModUi/UniversalModUiSystem.cs
    - Core/Screens/MobileInventorySystem.cs
    - Core/Screens/MobileMainMenuSystem.cs
    - Core/Editor/TouchControlsEditorSystem.cs
    - Core/Debug/DiagnosticOverlaySystem.cs
key-decisions:
  - Reused static UniqueFingersBuffer, SeenIdsBuffer, FingerTagCache (capped at 32 entries), LineBuilder, and fixed string[8] CachedLines in DiagnosticOverlaySystem.
  - Added zero-alloc UniversalModUiSystem.HasOverlayToDraw() predicate so DrawMenuPostfix skips opening a SpriteBatch in PC mode or when no Touch overlay is active.
  - Kept TouchControlsEditorSystem gated on TouchEngineSystem.IsModEnabled && Session.IsOpen so manual ModConfig editor access continues to work in PC mode with zero closed-state overhead.
status: complete
completed: 2026-12-30
commits: 2
---

# Phase 08 Plan 02: Mode Gates & Zero-Alloc Telemetry Overlay Summary

Gated `UniversalModUiSystem`, `MobileInventorySystem`, `MobileMainMenuSystem`, and `TouchControlsEditorSystem` behind `TouchEngineSystem.IsTouchActive` / `IsModEnabled` as their first branch (zero PC-mode layer allocations), and upgraded `DiagnosticOverlaySystem` into a zero-alloc performance telemetry overlay with 4 Hz `StringBuilder` caching, 5s `[tModMobile][Perf]` `client.log` summaries, and a `RuntimeModeGate.ShouldOpenMenuSpriteBatch` guard on `DrawMenuPostfix`.

## Commits

- `c18651e`: `feat(08-02): gate UI, screen, and editor systems with fast mode flags`
- `c54bfe7`: `feat(08-02): upgrade DiagnosticOverlaySystem to zero-alloc telemetry`

## Verification

- Task 1 grep checks:
  - `UniversalModUiSystem.cs`: `HasOverlayToDraw` = 1 (`>= 1`), `IsTouchActive` = 7 (`>= 6`)
  - `MobileInventorySystem.cs`: `IsTouchActive` = 4 (`>= 3`)
  - `MobileMainMenuSystem.cs`: `IsTouchActive` = 6 (`>= 6`)
  - `TouchControlsEditorSystem.cs`: `IsModEnabled` = 4 (`>= 3`)
- Task 2 checks:
  - `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj --verbosity minimal` -> `Passed! - Failed: 0, Passed: 263, Skipped: 0, Total: 263, Duration: 1 s`
  - `DiagnosticOverlaySystem.cs`: `FrameTelemetryTracker` = 4 (`>= 1`), `ShouldOpenMenuSpriteBatch` = 1 (`>= 1`), `GetAllocatedBytesForCurrentThread` = 2 (`>= 1`)
  - Zero `new List<`, `new HashSet<`, or `.Split(` occurrences in non-comment lines of `DiagnosticOverlaySystem.cs`.

## Deviations from Plan

None - plan executed exactly as written.

## Self-Check: PASSED

- All modified files exist and commits `c18651e` and `c54bfe7` are on `master`.
