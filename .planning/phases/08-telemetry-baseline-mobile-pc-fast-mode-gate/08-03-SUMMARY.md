---
phase: 08-telemetry-baseline-mobile-pc-fast-mode-gate
plan: 03
subsystem: mode-gate-and-ui-restoration
tags: [mode-gate, native-ui, hud, cursor, pc-mode]
requires:
  - 08-01
provides:
  - NativeUiAdaptationSystem.NotifyTouchModeChanged
  - NativeUiAdaptationSystem.TryRestoreStateIfAdapted
  - NativeUiAdaptationSystem._adaptedStateCount
  - IsTouchActive first-branch gating across NativeUiAdaptationSystem, HudRuntimeBridge, MobileHudSystem, MobileHudRenderer, and MobileControlPlayer
affects:
  - Core/ModUi/NativeUiAdaptationSystem.cs
  - Core/HUD/HudRuntimeBridge.cs
  - Core/HUD/MobileHudSystem.cs
  - Core/HUD/MobileHudRenderer.cs
  - Core/Input/MobileControlPlayer.cs
tech-stack:
  added: []
  patterns:
    - First-branch TouchEngineSystem.IsTouchActive fast gate across MonoMod On_*/IL_* hooks and ModSystem/ModPlayer hot paths
    - Event-driven TouchModeChanged restoration with lazy _adaptedStateCount cleanup for third-party UserInterface instances
key-files:
  created: []
  modified:
    - Core/ModUi/NativeUiAdaptationSystem.cs
    - Core/HUD/HudRuntimeBridge.cs
    - Core/HUD/MobileHudSystem.cs
    - Core/HUD/MobileHudRenderer.cs
    - Core/Input/MobileControlPlayer.cs
key-decisions:
  - Tracked active adapted UIState instances with _adaptedStateCount so OnUserInterfaceUpdate/Draw lazily restore third-party UserInterface instances on Touch -> PC with zero steady-state PC overhead.
  - Kept SyncNativeCursor(ShouldSuppressCursor()) running in MobileHudSystem.PostUpdateInput() so the native OS cursor is immediately restored on Touch -> PC switches.
  - Left MobileHudRenderer.DrawPreview unguarded by IsTouchActive so manual Touch Controls Editor previews remain functional in PC mode.
status: complete
completed: 2026-12-30
commits: 2
---

# Phase 08 Plan 03: Native UI, HUD & Player Input Fast Mode Gate Summary

Gated all 14+ hooks in `NativeUiAdaptationSystem` as well as `HudRuntimeBridge`, `MobileHudSystem`, `MobileHudRenderer`, and `MobileControlPlayer` on `TouchEngineSystem.IsTouchActive` as their first branch, and wired instant Touch ↔ MouseKeyboard `UIScale`, `LayoutBackup`, and native cursor restoration via `TouchEngineSystem.TouchModeChanged`.

## Commits

- `7dfceb0`: `feat(08-03): gate NativeUiAdaptationSystem hooks on IsTouchActive`
- `bd38518`: `feat(08-03): gate HUD and player input hooks on IsTouchActive`

## Verification

- `Core/ModUi/NativeUiAdaptationSystem.cs` grep counts: `NotifyTouchModeChanged` = 3 (>= 3), `TouchEngineSystem.IsTouchActive` = 21 (>= 18), `_adaptedStateCount` = 8 (>= 4), `TouchEngineSystem.TouchModeChanged` = 2 (>= 2).
- `Core/HUD/HudRuntimeBridge.cs`: `IsTouchActive` = 2 (>= 2).
- `Core/HUD/MobileHudSystem.cs`: `IsTouchActive` = 3 (>= 3).
- `Core/HUD/MobileHudRenderer.cs`: `IsTouchActive` = 3 (>= 3).
- `Core/Input/MobileControlPlayer.cs`: `IsTouchActive` = 1 (>= 1).
- `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj --verbosity minimal` -> `Passed! - Failed: 0, Passed: 263, Skipped: 0, Total: 263, Duration: 1 s`.

## Deviations from Plan

None - plan executed as written.

## Self-Check: PASSED
- All modified files exist and commits `7dfceb0` and `bd38518` are on `master`.
