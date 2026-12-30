---
phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou
plan: "06"
subsystem: hud-and-gameplay-input
tags: [hud, two-columns, multi-touch, item-use, pinch-zoom, minimap, tdd]

requires:
  - phase: 06-03
    provides: "Expanded pixel-art atlas and border masks"
  - phase: 06-04
    provides: "TwoColumns 2x5 hotbar, mirrored sticks, and safe-area layout matrix"
provides:
  - "HudControlId.Backpack, Pause, Chat, UseItem and matching HudLayout fields"
  - "AimUseMode.Global, AlwaysAimOnly, AlwaysAimAndUse aliases preserving enum values 0..2"
  - "HudRuntimeBridge.CommitTap with Up-confirmation, item revalidation, and context pulse cleanup"
  - "MobileHudRenderer.DrawStatusLabel, TwoColumns stick/button rendering, and per-control CurrentOpacities"
  - "Per-layer pinch baseline isolation in GestureRecognizer.ComputePinchDelta and bottom-center TwoColumns zoom buttons"
affects: [phase-06-verification, ral-live-testing, ci-dotnet-test]

actuals:
  tokens: 14401
  tasks: 3
  commits: 3
  plan_head_before: 7ce84eb610203050b7fa932c60b16508f6ac8a41
  plan_head_after: 913b1a46356187b941b3e4c14fc826ed5b0dcd96

tech-stack:
  added: []
  patterns:
    - "Tap confirmations routed through HudRuntimeBridge.CommitTap on Up inside control hit bounds"
    - "Per-TouchLayer pinch baseline dictionary in GestureRecognizer so World and Map queries in the same tick do not reset each other"

key-files:
  created: []
  modified:
    - "Domain/Hud/HudEnums.cs"
    - "Domain/Hud/HudLayoutBuilder.cs"
    - "Domain/Hud/ItemUseClassifier.cs"
    - "Domain/Input/GestureRecognizer.cs"
    - "Core/HUD/HudRuntimeBridge.cs"
    - "Core/HUD/MobileHudRenderer.cs"
    - "tests/tModMobile.Domain.Tests/HudLayoutBuilderTests.cs"
    - "tests/tModMobile.Domain.Tests/ItemUseClassifierTests.cs"
    - "tests/tModMobile.Domain.Tests/GestureRecognizerTests.cs"

key-decisions:
  - "Preserved legacy Horizontal and Vertical layouts by hiding Backpack, Pause, Chat, and UseItem outside TwoColumns"
  - "Placed TwoColumns optional ZoomOut/ZoomIn buttons along the bottom edge facing center between the left and right action columns"
  - "Enforced empty-item AimOnly in ItemUseClassifier and guarded AimStick/UseItem mouse injection on valid heldItem.type > 0"

patterns-established:
  - "All tap-based HUD actions confirm on Up via CommitTap and clear one-tick pulses on gameplay release"
  - "Per-control opacity multipliers from ProfileLayoutApplier (CurrentOpacities) scale idle/pressed/unavailable alpha in MobileHudRenderer"

requirements-completed: [HUD-01, HUD-02, HUD-03, HUD-04, HUD-05, HUD-06, HUD-07, INPT-02, INPT-03, VISL-01]

coverage:
  - id: D1
    description: "TwoColumns HUD layout with UseItem, Backpack, Pause, Chat, CommitTap, and preserved legacy orientations"
    requirement: "HUD-01"
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/HudLayoutBuilderTests.cs#TwoColumns_PlacesUseItemBackpackPauseChat_AndLegacyModesHideThem"
        status: unknown
      - kind: other
        ref: "git diff --check HEAD -- Domain/Hud/HudEnums.cs Domain/Hud/HudLayoutBuilder.cs Core/HUD/MobileHudRenderer.cs Core/HUD/HudRuntimeBridge.cs tests/tModMobile.Domain.Tests/HudLayoutBuilderTests.cs"
        status: pass
    human_judgment: true
    rationale: "dotnet test runs in GitHub Actions after Wave 3 (no local .NET SDK on Android proot), and live HUD/cooldown/label checks require RALauncher verification."
  - id: D2
    description: "Item-use classification, empty-item AimOnly guard, per-control opacities, and grapple/combat pulse cleanup"
    requirement: "HUD-02"
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/ItemUseClassifierTests.cs#EmptyItem_AlwaysResolvesToAimOnly_AndAliasesMatchBaseOrdering"
        status: unknown
      - kind: other
        ref: "git diff --check HEAD -- Core/HUD/HudRuntimeBridge.cs Core/HUD/MobileHudRenderer.cs Domain/Hud/ItemUseClassifier.cs tests/tModMobile.Domain.Tests/ItemUseClassifierTests.cs Core/Input/MobileControlPlayer.cs"
        status: pass
    human_judgment: true
    rationale: "dotnet test runs in GitHub Actions after Wave 3, and dual-finger release ordering, Confused/Frozen debuffs, and grapple preview require RALauncher verification."
  - id: D3
    description: "Per-layer pinch baseline isolation, bottom-center TwoColumns zoom buttons, and clean fullscreen map close"
    requirement: "HUD-06"
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/GestureRecognizerTests.cs#ComputePinchDelta_IsolatesMapPinchFromWorldFingers_AndResetsBaselineOnLayerSwitch"
        status: unknown
      - kind: other
        ref: "git diff --check HEAD -- Domain/Input/GestureRecognizer.cs tests/tModMobile.Domain.Tests/GestureRecognizerTests.cs Core/HUD/HudRuntimeBridge.cs Core/HUD/MobileHudRenderer.cs Domain/Hud/HudLayoutBuilder.cs"
        status: pass
    human_judgment: true
    rationale: "dotnet test runs in GitHub Actions after Wave 3, and map pan/pinch, minimap absence, and ModMapLayer preservation require RALauncher verification."

duration: 5 min
completed: 2026-12-25
status: complete
---

# Phase 06 Plan 06: Gameplay Two-Stick HUD, Item Use & Independent World/Map Zoom Summary

**TwoColumns `UseItem`, `Backpack`, `Pause`, and `Chat` controls wired through `CommitTap`, empty-item `AimOnly` guards, per-control opacities, and per-layer pinch baseline isolation**

## Performance

- **Duration:** 5 min
- **Started:** 2026-12-25T22:05:22Z
- **Completed:** 2026-12-25T22:10:33Z
- **Tasks:** 3
- **Files modified:** 9

## Accomplishments
- Added `HudControlId.Backpack`, `Pause`, `Chat`, `UseItem` and `AimUseMode.Global`, `AlwaysAimOnly`, `AlwaysAimAndUse` aliases while preserving all existing enum values and legacy `Horizontal`/`Vertical` layouts.
- Implemented `HudRuntimeBridge.CommitTap` for Up-confirmed tap actions with hit/context revalidation, wired `Backpack`/`Pause`/`Chat` to native Terraria commands, and added `MobileHudRenderer.DrawStatusLabel` and `TwoColumns` stick/button visuals.
- Enforced empty-item `AimOnly` in `ItemUseClassifier` and `HudRuntimeBridge.ApplyTick`, applied `CurrentOpacities` across HUD controls in `MobileHudRenderer`, and cleared one-tick pulses on `ReleaseGameplayControls`.
- Fixed `GestureRecognizer.ComputePinchDelta` to isolate pinch baselines per `TouchLayer` (preventing same-tick `TouchLayer.Map` queries from resetting `TouchLayer.World` pinch), cleared baselines on `Cancel`, and placed `TwoColumns` zoom buttons at the bottom facing center.

## Task Commits

Each task was committed atomically on `master`:

1. **Task 1: 06-06-1 — Andar e acionar cura pela esquerda no novo layout** - `c994182` (feat)
2. **Task 2: 06-06-2 — Combinar salto, mira, uso, gancho e efeitos nativos** - `c72f5d0` (feat)
3. **Task 3: 06-06-3 — Ampliar mundo e mapa sem misturar as câmeras** - `913b1a4` (fix)

## Files Created/Modified
- `Domain/Hud/HudEnums.cs` - Appended `Backpack`, `Pause`, `Chat`, `UseItem` and `AimUseMode` aliases (`Global`, `AlwaysAimOnly`, `AlwaysAimAndUse`).
- `Domain/Hud/HudLayoutBuilder.cs` - Added `UseItem`, `Backpack`, `Pause`, `Chat` to `HudLayout` and `TwoColumns` layout/hit-test; moved `TwoColumns` `ZoomIn`/`ZoomOut` to bottom-center opposite sides.
- `Domain/Hud/ItemUseClassifier.cs` - Enforced `AimOnly` whenever `item.Type <= 0` before checking overrides.
- `Domain/Input/GestureRecognizer.cs` - Replaced shared `_hasPinchBaseline`/`_lastPinchLayer` with per-layer `_pinchBaselines` dictionary and `Cancel` cleanup.
- `Core/HUD/HudRuntimeBridge.cs` - Added `CommitTap`, `StatusLabelText`, `UseItem` hold/cursor projection, empty-item use guard, map-close capture cleanup, and finite zoom clamping.
- `Core/HUD/MobileHudRenderer.cs` - Rendered `Backpack`, `Pause`, `Chat`, `UseItem`, `TwoColumns` stick chevrons/cardinals/held-item thumb, `DrawStatusLabel`, and `CurrentOpacities` scaling.
- `tests/tModMobile.Domain.Tests/HudLayoutBuilderTests.cs` - Added `TwoColumns_PlacesUseItemBackpackPauseChat_AndLegacyModesHideThem`.
- `tests/tModMobile.Domain.Tests/ItemUseClassifierTests.cs` - Added `EmptyItem_AlwaysResolvesToAimOnly_AndAliasesMatchBaseOrdering`.
- `tests/tModMobile.Domain.Tests/GestureRecognizerTests.cs` - Updated pinch isolation test for per-layer baseline retention and `Cancel` cleanup.

## Decisions Made
- Preserved legacy `Horizontal` and `Vertical` HUD layouts by keeping `Backpack`, `Pause`, `Chat`, and `UseItem` hidden (`IsVisible = false` / `HitRadius = 0f`) outside `TwoColumns`.
- Placed `TwoColumns` optional `ZoomOut`/`ZoomIn` buttons at the bottom edge between the left and right action columns facing the center, keeping top-right clear for `Chat` and the minimap.

## Deviations from Plan

None - plan executed as specified (noting `Core/Input/MobileControlPlayer.cs` already preserved `Frozen` via `canAct` and native `Confused` via `PlayerInput.Triggers`, so no edits were needed there).

## Issues Encountered & Deferred Verification

- **No local `.NET SDK` (`ENVIRONMENT.md`):** `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj -c Release --verbosity normal` was not executed locally; it runs in GitHub Actions after Wave 3 completes. Local `git diff --check` passed for all three tasks.
- **Live RALauncher verification pending (`SM-A736B`):** Visual/functional checks (`06-VALIDATION.md` / U7 / E11–E19 / E21) await the Wave 3 CI `.tmod` build and device test.

## Self-Check: PASSED

- Verified all 9 modified files exist on disk.
- Verified commits `c994182`, `c72f5d0`, `913b1a4` are ancestors of `HEAD` on `master`.
- Verified `git diff --check` exited 0 across all task file scopes.

## Next Phase Readiness

- Ready for Wave 3 GitHub Actions `dotnet test` + `.tmod` build and live verification on `SM-A736B`.

---
*Phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou*
*Completed: 2026-12-25*
