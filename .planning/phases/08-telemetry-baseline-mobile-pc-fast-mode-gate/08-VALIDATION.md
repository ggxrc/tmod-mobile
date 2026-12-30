---
phase: "08"
slug: "telemetry-baseline-mobile-pc-fast-mode-gate"
status: draft
nyquist_compliant: false
wave_0_complete: false
created: "2026-12-30"
---

# Phase 08 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit `2.9.3` + `Microsoft.NET.Test.Sdk` `18.13.0` + `xunit.runner.visualstudio` `4.0.2` |
| **Config file** | `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` (`<RollForward>Major</RollForward>` added in `08-01` Task 1) |
| **Quick run command** | `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj --filter "FullyQualifiedName~FrameTelemetryTrackerTests\|FullyQualifiedName~InputModePolicyTests" --verbosity minimal` |
| **Full suite command** | `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj --verbosity minimal` |
| **Estimated runtime** | ~2 seconds |

---

## Sampling Rate

- **After every task commit:** Run `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj --verbosity minimal`
- **After every plan wave:** Run full Domain test suite + client-side purity & fast-gate grep checks
- **Before `/gsd-verify-work`:** Full suite green + GitHub Actions `.tmod` build green + live `SM-A736B` 4-scenario baseline saved in `08-BASELINE.md`
- **Max feedback latency:** 5 seconds (local `.NET 10` unit tests)

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---------|------|------|-------------|------------|-----------------|-----------|-------------------|-------------|--------|
| 08-01-01 | 01 | 1 | TELE-01, TELE-02, TELE-03, MODE-01, MODE-02, MODE-03 | T-08-01, T-08-02 | Non-finite/stall/negative telemetry inputs guarded; `Fallback.Poll` never hijacks PC mouse in `Auto`; flags reset on `Unload` | unit + static | `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj --verbosity minimal && grep -c 'RuntimeModeGate' Domain/Input/InputModePolicy.cs && grep -c 'SyncConfigFlags' Common/Config/MobileConfig.cs && grep -c 'IsTouchActive' Core/Touch/TouchEngineSystem.cs` | ✅ | ⬜ pending |
| 08-01-02 | 01 | 1 | TELE-01, TELE-02, TELE-03, MODE-01, MODE-02, MODE-03 | T-08-01 | Zero-alloc steady-state ring buffer verified via `GC.GetAllocatedBytesForCurrentThread() == 0`; `RuntimeModeGate` truth tables pass | unit | `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj --filter "FullyQualifiedName~FrameTelemetryTrackerTests\|FullyQualifiedName~InputModePolicyTests" --verbosity minimal` | ❌ W0 (`FrameTelemetryTrackerTests.cs`) | ⬜ pending |
| 08-02-01 | 02 | 2 | TELE-03, MODE-01, MODE-02 | T-08-05 | `UniversalModUiSystem`, `MobileInventorySystem`, `MobileMainMenuSystem`, and `TouchControlsEditorSystem` forward `orig(...)` / skip layer allocation when inactive | static | `grep -v '^[[:space:]]*//' Core/ModUi/UniversalModUiSystem.cs \| grep -c 'HasOverlayToDraw' && grep -v '^[[:space:]]*//' Core/ModUi/UniversalModUiSystem.cs \| grep -c 'IsTouchActive' && grep -v '^[[:space:]]*//' Core/Screens/MobileInventorySystem.cs \| grep -c 'IsTouchActive' && grep -v '^[[:space:]]*//' Core/Screens/MobileMainMenuSystem.cs \| grep -c 'IsTouchActive' && grep -v '^[[:space:]]*//' Core/Editor/TouchControlsEditorSystem.cs \| grep -c 'IsModEnabled'` | ✅ | ⬜ pending |
| 08-02-02 | 02 | 2 | TELE-01, TELE-02, TELE-03 | T-08-03, T-08-04 | Telemetry logs only numeric counters + fixed screen name (no PII/chat/IME); `FingerTagCache` bounded; `DrawMenuPostfix` opens zero `SpriteBatch` when disabled | unit + static | `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj --verbosity minimal && grep -v '^[[:space:]]*//' Core/Debug/DiagnosticOverlaySystem.cs \| grep -c 'FrameTelemetryTracker' && grep -v '^[[:space:]]*//' Core/Debug/DiagnosticOverlaySystem.cs \| grep -c 'ShouldOpenMenuSpriteBatch' && grep -v '^[[:space:]]*//' Core/Debug/DiagnosticOverlaySystem.cs \| grep -c 'GetAllocatedBytesForCurrentThread' && ! grep -v '^[[:space:]]*//' Core/Debug/DiagnosticOverlaySystem.cs \| grep -Eq 'new List<\|new HashSet<\|\.Split\('` | ✅ | ⬜ pending |
| 08-03-01 | 03 | 2 | MODE-01, MODE-02, MODE-03 | T-08-06 | All 14+ `NativeUiAdaptationSystem` hooks forward vanilla defaults in PC mode; `TouchModeChanged` restores `Main.UIScale` and `LayoutBackup` cleanly | static | `grep -v '^[[:space:]]*//' Core/ModUi/NativeUiAdaptationSystem.cs \| grep -c 'NotifyTouchModeChanged' && grep -v '^[[:space:]]*//' Core/ModUi/NativeUiAdaptationSystem.cs \| grep -c 'TouchEngineSystem.IsTouchActive' && grep -v '^[[:space:]]*//' Core/ModUi/NativeUiAdaptationSystem.cs \| grep -c '_adaptedStateCount'` | ✅ | ⬜ pending |
| 08-03-02 | 03 | 2 | MODE-01, MODE-02, MODE-03 | T-08-07 | HUD/Input hooks short-circuit on `!IsTouchActive`; `MobileHudSystem` restores native OS cursor on Touch → PC switch | unit + static | `grep -v '^[[:space:]]*//' Core/HUD/HudRuntimeBridge.cs \| grep -c 'IsTouchActive' && grep -v '^[[:space:]]*//' Core/HUD/MobileHudSystem.cs \| grep -c 'IsTouchActive' && grep -v '^[[:space:]]*//' Core/HUD/MobileHudRenderer.cs \| grep -c 'IsTouchActive' && grep -v '^[[:space:]]*//' Core/Input/MobileControlPlayer.cs \| grep -c 'IsTouchActive' && dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj --verbosity minimal` | ✅ | ⬜ pending |
| 08-04-01 | 04 | 3 | TELE-01, TELE-02, TELE-03, MODE-01, MODE-02, MODE-03 | T-08-SC | Full Domain test suite green, client-side purity (`side = Client`, zero `MagicPixel`/`ModPacket`), CI `.tmod` green and deployed with no stale build artifacts | unit + CI build | `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj --verbosity minimal && grep -c '^side = Client' build.txt && test "$(grep -rn 'MagicPixel\|ModPacket' Core/ Common/ Domain/ \| wc -l)" -eq 0 && test -f .planning/phases/08-telemetry-baseline-mobile-pc-fast-mode-gate/08-BASELINE.md` | ✅ | ⬜ pending |
| 08-04-02 | 04 | 3 | TELE-01, TELE-02, MODE-02, MODE-03 | T-08-08 | `08-BASELINE.md` stores only sanitized `[tModMobile][Perf]` telemetry lines and 4-scenario summaries (no device PII/paths); `ShowDiagnosticOverlay` restored to `false` | live device UAT + static | `grep -c '\[tModMobile\]\[Perf\]' .planning/phases/08-telemetry-baseline-mobile-pc-fast-mode-gate/08-BASELINE.md && grep -c 'UIAchievementsMenu' .planning/phases/08-telemetry-baseline-mobile-pc-fast-mode-gate/08-BASELINE.md` | ❌ W3 (`08-BASELINE.md`) | ⬜ pending |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [ ] `tests/tModMobile.Domain.Tests/FrameTelemetryTrackerTests.cs` — created in Plan `08-01` Task 2 (covers `TELE-01`, `TELE-02`, strict 0-alloc `GC.GetAllocatedBytesForCurrentThread()` loop assertion).
- [ ] `tests/tModMobile.Domain.Tests/InputModePolicyTests.cs` — extended in Plan `08-01` Task 2 (covers `TELE-03`, `MODE-01`, `MODE-02`, `MODE-03` `RuntimeModeGate` truth tables).
- [ ] `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` — add `<RollForward>Major</RollForward>` in Plan `08-01` Task 1 so bare `dotnet test` runs cleanly on local `.NET 10` as well as `.NET 8` CI.

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Live 4-scenario telemetry baseline on `SM-A736B` (`Menu principal`, `Gameplay`, `Inventário`, `UIAchievementsMenu`) | TELE-01, TELE-02, D-12, D-13 | Requires live `RALauncher` ARM64 `.NET 10.0.4` FNA/SDL2 render loop and real GPU/GC timing on hardware | Deploy CI `.tmod` to `RALauncher/Terraria/tModLoader/Mods/`, set `ShowDiagnosticOverlay = true`, hold each of the 4 scenarios ~15–20s, capture screenshots + `[tModMobile][Perf]` lines from `client.log`, record into `08-BASELINE.md`, reset `ShowDiagnosticOverlay = false`. |
| Visual confirmation of Touch ↔ MouseKeyboard `UIScale`, logo, footers, and overlay suppression | MODE-02, MODE-03, TELE-03, D-07, D-08 | Requires visual inspection of `Main.UIScale`, menu footer/logo rendering, and absence of overlay on live tModLoader runtime | Toggle `InputPreference = MouseKeyboard` in ModConfig (verify vanilla UI scale/logo/footers restore immediately and HUD hides), toggle `ShowDiagnosticOverlay = false` (verify overlay and 5s logs stop), restore `InputPreference = Auto`. |

---

## Validation Sign-Off

- [x] All tasks have `<automated>` verify or Wave 0 dependencies
- [x] Sampling continuity: no 3 consecutive tasks without automated verify
- [x] Wave 0 covers all MISSING references
- [x] No watch-mode flags
- [x] Feedback latency < 5s
- [ ] `nyquist_compliant: true` set in frontmatter (to be set after execution/validation pass)

**Approval:** pending
