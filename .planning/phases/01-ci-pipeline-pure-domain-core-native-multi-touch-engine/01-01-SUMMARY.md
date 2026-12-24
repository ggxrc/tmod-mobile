---
phase: 01-ci-pipeline-pure-domain-core-native-multi-touch-engine
plan: 01
subsystem: input-domain
tags: [csharp, net8.0, xunit, multi-touch, coordinate-mapping, state-machine]
requires: []
provides:
  - Pure dependency-free Domain/Input/* core (RawTouchEvent, InputIntent, CoordinateMapper, FingerRouter, GestureRecognizer, JoystickKinematics, InputModePolicy)
  - Isolated tests/tModMobile.Domain.Tests/ xUnit suite source-linking ../../Domain/**/*.cs
affects:
  - 01-02 (GitHub Actions CI runs dotnet test against tests/tModMobile.Domain.Tests/)
  - 01-03 (Core/Touch/*, Core/Input/*, and Core/Debug/* consume Domain/Input/*)
  - Phases 2-5 (shared geometry, ownership, gesture, and stick kinematics contract)
tech-stack:
  added: [xunit 2.9.3, Microsoft.NET.Test.Sdk 18.13.0, xunit.runner.visualstudio 4.0.2 (test-only)]
  patterns: [pure-domain source-linking, per-finger ownership locking, resolution-independent dp scaling, anti-noise automatic mode policy]
key-files:
  created:
    - Domain/Input/RawTouchEvent.cs
    - Domain/Input/InputIntent.cs
    - Domain/Input/CoordinateMapper.cs
    - Domain/Input/FingerRouter.cs
    - Domain/Input/GestureRecognizer.cs
    - Domain/Input/JoystickKinematics.cs
    - Domain/Input/InputModePolicy.cs
    - tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj
    - tests/tModMobile.Domain.Tests/CoordinateMapperTests.cs
    - tests/tModMobile.Domain.Tests/FingerRouterTests.cs
    - tests/tModMobile.Domain.Tests/GestureRecognizerTests.cs
    - tests/tModMobile.Domain.Tests/JoystickKinematicsTests.cs
    - tests/tModMobile.Domain.Tests/InputModePolicyTests.cs
  modified: []
decisions:
  - Zero Terraria/Microsoft.Xna/SDL2 imports in Domain/Input/* for clean CI xUnit execution without tModLoader.targets
  - CoordinateMapper uses center-pivot zoom and flips relY when gravDir < 0 for exact Screen<->World inverse transforms
  - FingerRouter preserves fingerId owner on Move without re-hit-testing to prevent drag-out leaks to World
  - InputModePolicy ignores IsSyntheticTouchMouse and requires 12dp * responsiveScale motion within 250ms (or button/key press) to return to MouseKeyboard
status: complete
actuals:
  tokens: 10711
  tasks: 3
  commits: 3
plan_head_before: 93981ed8fb4f1ba4bbadaee847d6734fd4182969
plan_head_after: bca584673a942598374a7fdffa7d90346331cafc
completed: 2026-12-24
---

# Phase 01 Plan 01: Pure Domain Input Core & xUnit Suite Summary

Pure dependency-free `Domain/Input/` core (coordinate mapping, per-finger ownership routing, gesture recognition, joystick kinematics, and anti-noise mode switching) source-linked into an isolated `net8.0` xUnit test project.

## Tasks Completed

| Task | Name | Commit | Files |
|------|------|--------|-------|
| 1 | Create core domain models and CoordinateMapper with xUnit test project tracer | `c12e3ab` | `RawTouchEvent.cs`, `InputIntent.cs`, `CoordinateMapper.cs`, `tModMobile.Domain.Tests.csproj`, `CoordinateMapperTests.cs` |
| 2 | Implement FingerRouter, GestureRecognizer, and JoystickKinematics with unit tests | `75cc37b` | `FingerRouter.cs`, `GestureRecognizer.cs`, `JoystickKinematics.cs`, `FingerRouterTests.cs`, `GestureRecognizerTests.cs`, `JoystickKinematicsTests.cs` |
| 3 | Implement InputModePolicy pure state machine with unit tests | `bca5846` | `InputModePolicy.cs`, `InputModePolicyTests.cs` |

## Verification Outputs

- Task 1 static verification: `TASK1_VERIFY_OK` (all files present, zero `Terraria`/`Microsoft.Xna`/`SDL2` usings in `Domain/`, `Domain\**\*.cs` source link present in test `.csproj`).
- Task 2 static verification: `TASK2_VERIFY_OK` (all 3 domain files and 3 test files present, zero engine imports in `Domain/`).
- Task 3 static verification: `TASK3_VERIFY_OK` (both files present, zero engine imports in `Domain/`).
- Note: No local `.NET SDK` is installed on the Android dev device (`ENVIRONMENT.md`). Compilation and `dotnet test` execution run in GitHub Actions in Plan `01-02`.

## Deviations from Plan

None - plan executed exactly as written.

## Known Stubs

None.

## Self-Check: PASSED

- All 13 created files exist on disk.
- All 3 task commits (`c12e3ab`, `75cc37b`, `bca5846`) are ancestors of `master` (`HEAD`).
- Zero `Terraria`, `Microsoft.Xna`, or `SDL2` imports anywhere under `Domain/`.
