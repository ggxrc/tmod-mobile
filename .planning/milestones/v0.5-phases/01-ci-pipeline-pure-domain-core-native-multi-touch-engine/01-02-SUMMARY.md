---
phase: 01-ci-pipeline-pure-domain-core-native-multi-touch-engine
plan: 02
subsystem: ci-packaging-and-config
tags: [github-actions, tmodloader, xunit, build-txt, mobile-config]
requires:
  - phase: 01-ci-pipeline-pure-domain-core-native-multi-touch-engine
    plan: 01
    provides: Pure domain input core and xUnit test suite in tests/tModMobile.Domain.Tests/
provides:
  - Clean 0.1.0 mod scaffold (obsolete stubs removed)
  - Hardened build.txt (TmodMobile, ggxrc, side=Client, full buildIgnore)
  - tmod-mobile.csproj excluding tests/** from MSBuild
  - Trimmed MobileConfig with 5 Phase 1 active ClientSide fields
  - Headless GitHub Actions CI pipeline (.github/workflows/build.yml)
  - Public GitHub repository ggxrc/tmod-mobile configured as origin
affects:
  - 01-03 (runtime SDL2 bridge, input injection, and diagnostic overlay)
  - All future phases relying on automated .tmod CI artifacts
tech-stack:
  added:
    - GitHub Actions (ubuntu-latest, .NET 8 SDK, tModLoader v2026.10.3.1 headless build)
  patterns:
    - Least-privilege CI workflow (permissions: contents: read)
    - Pinned tModLoader release archive cached via actions/cache@v4
    - Automated side=Client, ModPacket absence, and buildIgnore hygiene gates
key-files:
  created:
    - .github/workflows/build.yml
  modified:
    - build.txt
    - tmod-mobile.csproj
    - Common/Config/MobileConfig.cs
  deleted:
    - Core/HUD/MobileHudState.cs
    - Core/HUD/MobileHudSystem.cs
    - Core/UI/ModdedUiAdapter.cs
    - Core/Touch/TouchInputSystem.cs
key-decisions:
  - Kept ModPacket grep in CI resilient to missing Core/ directory during scaffold cleanup by scanning only existing paths.
  - Enabled exact default metadata and buildIgnore per D-14; kept tmod-mobile.csproj importing ..\tModLoader.targets when present.
metrics:
  duration: ~3m
  completed: 2026-12-24
status: complete
actuals:
  tasks: 3
  commits: 2
plan_head_before: b661a3505edf99e30b04dbc417acf2290aacd4ec
plan_head_after: ef3e93ebf42d417e6c1adfaa5c24cae913e106b9
---

# Phase 01 Plan 02: Clean Scaffold, Trimmed MobileConfig & Headless CI Pipeline Summary

Deleted the 4 uncompiled `0.1.0` placeholder files, trimmed `MobileConfig` to the 5 active Phase 1 `ClientSide` fields, hardened `build.txt` and `tmod-mobile.csproj`, created public `ggxrc/tmod-mobile`, and verified the first green GitHub Actions run (`51652792034`) passing **39/39** xUnit tests and uploading `tmod-mobile.tmod` (31K).

## Tasks Completed

| Task | Description | Commit |
|------|-------------|--------|
| 1 (tracer) | Delete 4 obsolete `0.1.0` stubs, trim `MobileConfig`, harden `build.txt` + `tmod-mobile.csproj` | `c14c328` |
| 2 | Create `.github/workflows/build.yml` headless CI pipeline | `ef3e93e` |
| 3 | Create public `ggxrc/tmod-mobile`, push `master`, verify first green CI run | N/A (remote/CI) |

## Verification & CI Evidence

- **GitHub Repository:** `https://github.com/ggxrc/tmod-mobile` (public, configured as `origin` tracking `master`)
- **ENVIRONMENT.md tracking check:** `git ls-files ENVIRONMENT.md` returned empty before and after push.
- **CI Workflow Run:** `51652792034` (`Build & Test tModMobile` on `master`, event `push`)
  - **Conclusion:** `success` (34s)
  - **xUnit Tests:** `Total tests: 39`, `Passed: 39`, `Failed: 0` (2.64s)
  - **Headless Build:** `tmod-mobile.tmod` (31K) compiled & packaged via `tModLoader v2026.10.3.1` with zero errors (no `xvfb-run` needed, NuGet versions restored cleanly on first try)
  - **Client-Side Hygiene Checks:** Passed (`side = Client`, zero `ModPacket`, `buildIgnore` covers `ENVIRONMENT.md`, `.planning/*`, `.github/*`, `tests/*`)
  - **Uploaded Artifact:** `tmod-mobile-v2026.10.3.1` (ID `17795766562`, 29,355 bytes zipped)
  - **URL:** `https://github.com/ggxrc/tmod-mobile/actions/runs/51652792034`

## Deviations from Plan

### Minor Implementation Note
- In `.github/workflows/build.yml`, the `ModPacket` grep builds its target list from whichever of `Common Core Domain tModMobile.cs` exist on disk so the step does not fail when `Core/` is temporarily empty between Plan 01-02 and Plan 01-03.

## Out-of-Scope Notes (Observed in CI Log)
- Two non-blocking `CS8632` warnings in `Domain/Input/GestureRecognizer.cs` (lines 77, 115) because tModLoader's Roslyn compile runs without `#nullable enable` unless declared per file.
- GitHub Actions annotation warning about Node.js 20 deprecation on `actions/*@v4` (non-blocking).

## Self-Check: PASSED

- Created/modified files verified on disk (`build.txt`, `tmod-mobile.csproj`, `Common/Config/MobileConfig.cs`, `.github/workflows/build.yml`).
- Deleted files confirmed absent (`Core/HUD/MobileHudState.cs`, `Core/HUD/MobileHudSystem.cs`, `Core/UI/ModdedUiAdapter.cs`, `Core/Touch/TouchInputSystem.cs`).
- Commits `c14c328` and `ef3e93e` verified on `master` and pushed to `origin/master`.
- CI run `51652792034` concluded `success` with artifact uploaded.
