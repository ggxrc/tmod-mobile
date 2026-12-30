---
phase: 07-mod-ui-polish-window-centering-integrated-layout-editor
plan: 02
subsystem: domain-editor
tags: [domain, layout-profile, profile-matcher, icon-key, xunit, backward-compat]
requires: []
provides:
  - "Backward-compatible ProfileScope, ShowGrid, LinkedMods, IconKey and Initials schema in LayoutProfile"
  - "Pure flexible modpack matching in ProfileMatcher"
  - "Stable icon key parsing/formatting, legacy VanillaIconId fallback, initials generation, 12-color contrast palette and suggestion scoring in CustomIconKey"
  - "Inactive-mod button filtering in ProfileLayoutApplier.Apply"
  - "Transactional profile CRUD, grid presets (8/16/32), in-place rebind and custom button visual helpers in EditorSessionState"
affects:
  - "Core/Editor/TouchControlsEditorSystem.cs (Plan 07-03)"
  - "Core/HUD/MobileHudRenderer.cs (Plan 07-03)"
  - "Core/HUD/HudRuntimeBridge.cs (Plan 07-03)"
tech-stack:
  added: []
  patterns:
    - "Pure C# domain logic in Domain/Editor/* with zero Terraria/FNA dependencies"
    - "Backward-compatible JSON serialization via JsonIgnore(WhenWritingNull) and safe validation defaults"
key-files:
  created:
    - Domain/Editor/CustomIconKey.cs
    - Domain/Editor/ProfileMatcher.cs
    - tests/tModMobile.Domain.Tests/CustomIconKeyTests.cs
    - tests/tModMobile.Domain.Tests/ProfileMatcherTests.cs
  modified:
    - Domain/Editor/LayoutProfile.cs
    - Domain/Editor/ProfileLayoutApplier.cs
    - Domain/Editor/EditorSessionState.cs
    - tests/tModMobile.Domain.Tests/LayoutProfileStoreTests.cs
    - tests/tModMobile.Domain.Tests/EditorSessionStateTests.cs
key-decisions:
  - "Committed CustomIconKey.cs before LayoutProfile.cs so every commit on master compiles independently"
  - "Normalized LinkedMods with Ordinal deduplication and deterministic sorting; Scope.Modpack with empty LinkedMods degrades safely to Scope.Global"
  - "Preserved legacy VanillaIconId fallback in ParsedIconKey.ResolveEffective while keeping IconKey/Initials null-omitted when unset"
  - "Added optional activeMods parameter to ProfileLayoutApplier.Apply so existing callers compile unchanged"
status: complete
actuals:
  tasks: 3
  commits: 3
completed: 2026-12-27
---

# Phase 07 Plan 02: Pure Domain & Persistence Contracts Summary

Implemented backward-compatible modpack profile schema, flexible `ProfileMatcher`, stable `CustomIconKey` + `CustomButtonVisuals` (12-color contrast palette, optional initials, suggestion scoring), inactive-mod button filtering in `ProfileLayoutApplier`, and transactional profile CRUD / rebind / grid presets in `EditorSessionState`, with full xUnit test coverage (including Wave 0 suites).

## Completed Tasks

| Task | Name | Commit | Key Files |
| ---- | ---- | ------ | --------- |
| 2 (first for clean compile order) | Create `CustomIconKey` and `CustomButtonVisuals` + `CustomIconKeyTests` | `76a2e03` | `Domain/Editor/CustomIconKey.cs`, `tests/tModMobile.Domain.Tests/CustomIconKeyTests.cs` |
| 1 | Extend backward-compatible `LayoutProfile` schema and create `ProfileMatcher` + tests | `de4ff73` | `Domain/Editor/LayoutProfile.cs`, `Domain/Editor/ProfileMatcher.cs`, `tests/tModMobile.Domain.Tests/ProfileMatcherTests.cs`, `tests/tModMobile.Domain.Tests/LayoutProfileStoreTests.cs` |
| 3 | Extend `ProfileLayoutApplier` and `EditorSessionState` for inactive-mod filter, profile CRUD, grid presets and in-place rebind | `3cf986d` | `Domain/Editor/ProfileLayoutApplier.cs`, `Domain/Editor/EditorSessionState.cs`, `tests/tModMobile.Domain.Tests/EditorSessionStateTests.cs` |

## Verification Results

All local static checks passed:
- `git diff --check`: PASSED (no whitespace/conflict errors)
- Zero occurrences of `MagicPixel` or `ModPacket` in `Domain/Editor/`: PASSED
- `ProfileMatcher.cs` and `ProfileMatcherTests.cs` present: PASSED
- `CustomIconKey.cs` and `CustomIconKeyTests.cs` present: PASSED
- `RebindCustomButton` present in `Domain/Editor/EditorSessionState.cs`: PASSED
- `activeMods` parameter present in `Domain/Editor/ProfileLayoutApplier.cs`: PASSED
- Existing callers of `ProfileLayoutApplier.Apply` remain compatible (optional parameter).
- Note: xUnit execution runs exclusively in GitHub Actions (`ubuntu-latest`) after push; no local `.NET SDK` or `dotnet` command was installed or run on the Android dev device.

## Deviations from Plan

### Execution Order Adjustment
- **Task 2 committed before Task 1:** `LayoutProfileStore.NormalizeCustomButton` in Task 1 calls `ParsedIconKey.NormalizeOrNull` from `CustomIconKey.cs` (Task 2). Writing and committing `CustomIconKey.cs` first ensured every individual commit on `master` compiles independently.

## Known Stubs

None.

## Threat Model Coverage

- **T-07-03 (Tampering in `LayoutProfileStore`):** Mitigated — safe defaults for missing legacy fields (`ShowGrid = true`, `Scope = Global`, `LinkedMods = []`, `IconKey = null`, `Initials = null`), `Scope.Modpack` with empty `LinkedMods` degrades to `Global`, atomic save preserved, inactive-mod buttons retained in JSON.
- **T-07-04 (Tampering in `CustomIconKey.Parse`):** Mitigated — rejects `..`, `\`, control chars, invalid `Vanilla` IDs (`<= 0`), slashes inside tokens, and keys longer than 160 chars; invalid keys degrade to `CustomIconKind.None`.
- **T-07-05 (DoS in `NormalizeCustomButton`):** Mitigated — finite guards and clamping for `Scale` (`0.5..2.5`), `Opacity` (`0.1..1.0`), `NormalizedX/Y` (`0..1`), `GridSizePx` (`4..64`), and `Initials` length capped at 4 chars.
- **T-07-SC (Supply chain):** Mitigated — zero external dependencies added.

## Self-Check: PASSED

- Created/modified files verified on disk.
- Commits `76a2e03`, `de4ff73`, and `3cf986d` verified on `master`.
- Branch remained `master`; no push performed (left to orchestrator).
