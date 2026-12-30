---
phase: 08-telemetry-baseline-mobile-pc-fast-mode-gate
plan: 01
subsystem: diagnostics-and-mode-gate
tags: [telemetry, zero-alloc, mode-gate, domain, xunit]
requires: []
provides:
  - FrameTelemetryTracker
  - TelemetrySnapshot
  - RuntimeModeGate
  - ModeGateState
  - TouchEngineSystem.IsModEnabled
  - TouchEngineSystem.IsTouchActive
  - TouchEngineSystem.IsTelemetryEnabled
  - TouchEngineSystem.TouchModeChanged
  - TouchEngineSystem.SyncConfigFlags
affects:
  - Core/Debug/DiagnosticOverlaySystem.cs
  - Core/ModUi/NativeUiAdaptationSystem.cs
  - Core/HUD/HudRuntimeBridge.cs
  - Core/HUD/MobileHudRenderer.cs
  - Core/HUD/MobileHudSystem.cs
  - Core/ModUi/UniversalModUiSystem.cs
  - Core/Screens/MobileInventorySystem.cs
  - Core/Screens/MobileMainMenuSystem.cs
tech-stack:
  added: []
  patterns:
    - Fixed-size float[120]/long[120] ring buffer with stackalloc TryFormat zero-alloc StringBuilder formatters
    - Pure RuntimeModeGate truth-table evaluated centrally in TouchEngineSystem and MobileConfig.OnChanged
key-files:
  created:
    - Domain/Diagnostics/FrameTelemetryTracker.cs
    - tests/tModMobile.Domain.Tests/FrameTelemetryTrackerTests.cs
  modified:
    - Domain/Input/InputModePolicy.cs
    - tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj
    - Common/Config/MobileConfig.cs
    - Core/Touch/TouchEngineSystem.cs
    - tests/tModMobile.Domain.Tests/InputModePolicyTests.cs
key-decisions:
  - Used stackalloc char[] + TryFormat helpers in FrameTelemetryTracker instead of StringBuilder.Append(IFormatProvider, ref AppendInterpolatedStringHandler) to guarantee 0 bytes allocated across .NET 8 and .NET 10 Debug/Release runs.
  - Preserved _lastTimestamp when dtTicks <= 0 so backward/non-monotonic timestamps cannot distort the subsequent valid frame delta.
  - Reused MobileConfig.ShowDiagnosticOverlay as the single telemetry toggle with zero new config properties (per D-10).
status: complete
completed: 2026-12-30
commits: 2
---

# Phase 08 Plan 01: Telemetry Baseline & Fast Mode Gate Tracer Summary

Implemented the pure-domain zero-alloc `FrameTelemetryTracker` (120-frame ring buffer, p95/avg/FPS, GC deltas, 4 Hz / 5s cadence timers), the pure `RuntimeModeGate` truth-table helper, precomputed fast-gate flags in `TouchEngineSystem` wired to `MobileConfig.OnChanged()`, and passing xUnit suites including a strict 0-byte steady-state allocation assertion.

## Commits

- `f1b6485`: `feat(08-01): add FrameTelemetryTracker, RuntimeModeGate, and fast mode gate`
- `6e21888`: `test(08-01): add zero-alloc telemetry and RuntimeModeGate truth-table tests`

## Verification

- `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj --verbosity minimal` -> `Passed! - Failed: 0, Passed: 263, Skipped: 0, Total: 263, Duration: 1 s`
- Verified `FrameTelemetryTrackerTests.SteadyState_RecordRefreshComputeFormat_AllocatesZeroBytes` reports exactly `0L` allocated bytes via `GC.GetAllocatedBytesForCurrentThread()`.
- Verified zero new config fields added to `Common/Config/MobileConfig.cs`.
- Verified zero `Arm64` / `ProcessArchitecture` assumptions in `Core/Touch/TouchEngineSystem.cs`.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Backward timestamp updated `_lastTimestamp` before rejection**
- **Found during:** Task 2 (`InvalidAndStallFrames_AreIgnoredWithoutPoisoningMetrics`)
- **Issue:** `RecordFrame` assigned `_lastTimestamp = timestampTicks` before returning on `dtTicks <= 0`, turning the next valid 16ms frame into 21ms.
- **Fix:** Moved `_lastTimestamp = timestampTicks;` after the `if (dtTicks <= 0) return;` guard.
- **Files modified:** `Domain/Diagnostics/FrameTelemetryTracker.cs`
- **Commit:** `f1b6485`

**2. [Rule 1 - Bug] Interpolated `StringBuilder.Append` allocated 3840 bytes over 16 refresh ticks**
- **Found during:** Task 2 (`SteadyState_RecordRefreshComputeFormat_AllocatesZeroBytes`)
- **Issue:** `sb.Append(CultureInfo.InvariantCulture, $"...")` allocated in Debug under `.NET 10` (3840 bytes across 16 refresh ticks).
- **Fix:** Replaced interpolated string formatting with private `stackalloc char[]` + `TryFormat` helpers (`AppendFloat1`, `AppendFloat0`, `AppendInt`, `AppendLong`).
- **Files modified:** `Domain/Diagnostics/FrameTelemetryTracker.cs`
- **Commit:** `f1b6485`

## Self-Check: PASSED
- All created/modified files exist and commits `f1b6485` and `6e21888` are on `master`.
