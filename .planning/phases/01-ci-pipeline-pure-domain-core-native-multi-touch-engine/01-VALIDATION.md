---
phase: "01"
slug: "ci-pipeline-pure-domain-core-native-multi-touch-engine"
status: draft
nyquist_compliant: false
wave_0_complete: false
created: "2026-12-24"
---

# Phase 01 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | `xUnit 2.9.3` + `Microsoft.NET.Test.Sdk 18.13.0` + `xunit.runner.visualstudio 4.0.2` (CI only; zero local `.NET SDK` on Android dev device) |
| **Config file** | `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` (source-links `../../Domain/**/*.cs`) |
| **Quick run command** | `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj -c Release` (in GitHub Actions `ubuntu-latest`) |
| **Full suite command** | GitHub Actions workflow `.github/workflows/build.yml` (`dotnet test` + headless `tModLoader.dll -build` + `build.txt`/client-side hygiene checks) |
| **Estimated runtime** | ~90 seconds (CI build + unit tests with cached tModLoader archive) |

---

## Sampling Rate

- **After every task commit:** Static file/grep checks locally where applicable; push to `master` triggers GitHub Actions CI (`dotnet test` + `.tmod` build)
- **After every plan wave:** Full GitHub Actions workflow `.github/workflows/build.yml` green
- **Before `/gsd-verify-work`:** Green CI `.tmod` downloaded via `gh run download`, deployed to `/sdcard/RALauncher/Terraria/tModLoader/Mods/`, loaded cleanly in `client.log`, and verified live on `SM-A736B`
- **Max feedback latency:** ~120 seconds (CI run)

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---------|------|------|-------------|------------|-----------------|-----------|-------------------|-------------|--------|
| 01-01-01 | 01 | 1 | INPT-03 | T-01-01 | `Norm -> Screen -> UI -> World` round-trip, `gravDir == -1`, zoom, safe-area `%`, 5 resolutions (`1600x720..2400x1080`) | unit | `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj -c Release` | ❌ W0 | ⬜ pending |
| 01-01-02 | 01 | 1 | INPT-01, INPT-02 | T-01-02 | Multi-touch `FingerRouter`, `GestureRecognizer`, and `JoystickKinematics` pure domain invariants | unit | `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj -c Release` | ❌ W0 | ⬜ pending |
| 01-01-03 | 01 | 1 | INPT-04 | — | Silent 100% automatic `InputModePolicy` state machine, zero manual toggle | unit | `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj -c Release` | ❌ W0 | ⬜ pending |
| 01-02-01 | 02 | 2 | BUILD-02 | T-01-03 | Delete `0.1.0` scaffold, trim `MobileConfig`, harden `build.txt` (`side = Client`, clean `buildIgnore`) & `tmod-mobile.csproj` | static grep | `test ! -e Core/HUD/MobileHudState.cs && grep -q "^side = Client$" build.txt` | ❌ W0 | ⬜ pending |
| 01-02-02 | 02 | 2 | BUILD-01, BUILD-02 | T-01-04 | `.github/workflows/build.yml` pinned to `v2026.10.3.1`, runs xUnit + headless `.tmod` build + `ModPacket` check | static grep | `test -f .github/workflows/build.yml && grep -q "v2026.10.3.1" .github/workflows/build.yml` | ❌ W0 | ⬜ pending |
| 01-02-03 | 02 | 2 | BUILD-01, BUILD-02 | T-01-05 | Public repo `ggxrc/tmod-mobile`, push `master`, first green CI run | CI | `gh run list --repo ggxrc/tmod-mobile --branch master --limit 1 --json conclusion` | ❌ W0 | ⬜ pending |
| 01-03-01 | 03 | 3 | INPT-01, INPT-02, INPT-03, INPT-04 | T-01-06, T-01-07 | Statically pinned `SDL_EventFilter`, `SDL_HINT_TOUCH_MOUSE_EVENTS = "0"` in Touch, `InputInjector`, `TouchEngineSystem` | CI + live | `.github/workflows/build.yml` + 3+ fingers on `SM-A736B` | ❌ W0 | ⬜ pending |
| 01-03-02 | 03 | 3 | INPT-05 | T-01-08 | Off-by-default `DiagnosticOverlaySystem` (menu + in-game), safe-area frame, `"HUD Claim Test"`, green CI | CI + live | `gh run list --repo ggxrc/tmod-mobile --branch master --limit 1 --json conclusion` | ❌ W0 | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [ ] `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` — xUnit test project source-linking `../../Domain/**/*.cs`
- [ ] `tests/tModMobile.Domain.Tests/CoordinateMapperTests.cs` — round-trip, zoom, `gravDir == -1`, safe-area `%`, 5 resolutions (`1600x720..2400x1080`)
- [ ] `tests/tModMobile.Domain.Tests/FingerRouterTests.cs` — per-`fingerId` ownership locking (`Editor > UI > HUD > Map > World`), drag-out retention, multi-finger isolation
- [ ] `tests/tModMobile.Domain.Tests/GestureRecognizerTests.cs` — tap, long-press, drag, pinch thresholds
- [ ] `tests/tModMobile.Domain.Tests/JoystickKinematicsTests.cs` — deadzone, clamping, normalization
- [ ] `.github/workflows/build.yml` — headless `ubuntu-latest` CI workflow

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Live 3+ simultaneous finger capture & zero GC crash | INPT-01 | Requires real Android SDL2 `sdl2->native-touch` surface on `SM-A736B` | Deploy `.tmod` to RALauncher Mods, turn off RAL external overlay, enable `ShowDiagnosticOverlay`, touch screen with 3+ fingers simultaneously, confirm unique `fingerId`s and clean `client.log` |
| `"HUD Claim Test"` prevents world click leak | INPT-02 | Requires real touch surface + game loop | Hold 1st finger inside `"HUD Claim Test"` box and drag out while tapping world with 2nd finger; verify 1st finger keeps `HUD` owner and never clicks world |
| Physical size consistency across 5 resolutions (720p–1080p) | INPT-03 | Requires switching RALauncher/game display resolutions on device | Cycle through 720p to 1080p with `ShowDiagnosticOverlay` enabled; verify safe-area frame and overlay scale remain visually identical and touch reticles align accurately |
| Diagnostic Overlay on title menu and in-game | INPT-05 | Visual verification on device | Toggle `ShowDiagnosticOverlay` on/off in `MobileConfig`; verify hidden by default and visible on both Title Menu and in-game world |
| Pure client-side multiplayer load | BUILD-02 | Requires game launch / server join | Confirm `side = Client`, zero `ModPacket`, and clean load in `client.log` |

---

## Validation Sign-Off

- [ ] All tasks have `<automated>` verify or Wave 0 dependencies
- [ ] Sampling continuity: no 3 consecutive tasks without automated verify
- [ ] Wave 0 covers all MISSING references
- [ ] No watch-mode flags
- [ ] Feedback latency < 120s (CI)
- [ ] `nyquist_compliant: true` set in frontmatter

**Approval:** pending
