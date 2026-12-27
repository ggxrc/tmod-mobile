---
phase: 07-mod-ui-polish-window-centering-integrated-layout-editor
plan: 01
subsystem: ui
tags: [mod-ui, bug-20, centering, modconfig, nine-slice, shortcut-bar]
requires: []
provides:
  - "Symmetric BUG-20 centering math and corner/side panel exclusion in NativeUiPanelLayoutPolicy"
  - "Full LayoutBackup capturing and restoring alignment and margins in NativeUiAdaptationSystem"
  - "Organized MobileConfig with [Header] sections and dedicated OpenLayoutEditorConfigElement button"
  - "Collapsible 9-slice Terraria PC shortcut bar with #F5C542 gold active highlight and in-world Ed shortcut"
affects:
  - "Core/ModUi/NativeUiAdaptationSystem.cs"
  - "Common/Config/MobileConfig.cs"
  - "Core/ModUi/UniversalModUiSystem.cs"
tech-stack:
  added: []
  patterns:
    - "Pure domain math (ComputeCenteredVerticalInsets, IsCenteredModalCandidate) tested in xUnit"
    - "Terraria ConfigElement custom button via [CustomModConfigItem]"
    - "9-slice HudAtlas.DrawPanel + outlined HudAtlas.DrawLabel"
key-files:
  created:
    - Core/Editor/OpenLayoutEditorConfigElement.cs
  modified:
    - Domain/ModUi/NativeUiAdaptationDomain.cs
    - Core/ModUi/NativeUiAdaptationSystem.cs
    - Common/Config/MobileConfig.cs
    - Core/ModUi/UniversalModUiSystem.cs
    - tests/tModMobile.Domain.Tests/ModUiDomainTests.cs
decisions:
  - "Symmetric MaxHeightInsetPx == MaxTopPx * 2f in NativeUiPanelLayoutPolicy (36/72, 44/88, 40/80, 48/96) to keep top == bottom margins on phone screens"
  - "Keep OpenLayoutEditor decorated with [JsonIgnore] so legacy OpenTouchControlsEditor entries in existing JSON files deserialize silently"
  - "Include collapse/expand button at top-right edge whenever at least one shortcut is visible; default expanded, reset in Unload()"
metrics:
  completed: 2026-12-27
status: complete
actuals:
  tasks: 3
  commits: 3
---

# Phase 07 Plan 01: Mod UI Polish, BUG-20 Centering & Config/Shortcut Bar Summary

**Symmetric BUG-20 window centering inside CurrentSafeArea with full backup/restore, organized MobileConfig with dedicated ConfigElement button, and collapsible 9-slice Terraria PC shortcut bar with in-world Ed entry point.**

## Completed Tasks

| Task | Name | Commit | Files |
| ---- | ---- | ------ | ----- |
| 1 | Corrigir matemática de centralização BUG-20 e wiring em NativeUiAdaptationSystem | `c117d3e` | `Domain/ModUi/NativeUiAdaptationDomain.cs`, `Core/ModUi/NativeUiAdaptationSystem.cs`, `tests/tModMobile.Domain.Tests/ModUiDomainTests.cs` |
| 2 | Organizar MobileConfig com [Header] e criar botão dedicado OpenLayoutEditorConfigElement | `4407071` | `Core/Editor/OpenLayoutEditorConfigElement.cs`, `Common/Config/MobileConfig.cs` |
| 3 | Evoluir barra auxiliar de atalhos PC para 9-slice Terraria recolhível com atalho Ed | `1597dbd` | `Core/ModUi/UniversalModUiSystem.cs` |

## Verification Results

- `git diff --check`: passed across all 3 tasks (0 whitespace errors).
- `MagicPixel` / `ModPacket` grep: 0 matches in all modified/created files.
- `build.txt`: confirmed `side = Client`.
- Required symbols verified: `ComputeCenteredVerticalInsets`, `IsCenteredModalCandidate`, `CustomModConfigItem`, `ConfigElement`, `_shortcutBarCollapsed`, `TouchControlsEditorSystem.OpenEditor`.
- `dotnet test` / `.tmod` build: deferred to GitHub Actions (`ubuntu-latest`) per `ENVIRONMENT.md` (Android device has no local `.NET SDK`).

## Deviations from Plan

None - plan executed exactly as written.

## Known Stubs

None.

## Self-Check: PASSED

- All 6 created/modified files exist on disk.
- All 3 task commits (`c117d3e`, `4407071`, `1597dbd`) are ancestors of `HEAD` on `master`.
