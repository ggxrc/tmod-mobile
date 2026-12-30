---
phase: 02-terraria-mobile-1-4-4-gameplay-hud-authorial-pixel-art-atlas
plan: 02
subsystem: domain-hud-behavior-and-input
tags: [domain-hud, movement-stick, item-classifier, cooldown-math, input-intent, pinch-isolation, nullable]
status: complete
requires:
  - phase: 01-ci-pipeline-pure-domain-core-native-multi-touch-engine
    provides: JoystickKinematics, InputIntent, GestureRecognizer, RawTouchEvent, xUnit test project
  - phase: 02-terraria-mobile-1-4-4-gameplay-hud-authorial-pixel-art-atlas
    provides: Domain/Hud/HudEnums.cs (AimUseMode, MovementStickMode) from 02-01
provides:
  - Domain/Hud/ItemUseClassifier.cs (ItemUseFacts with -1 sentinels, ResolveEffectiveMode ByItemType classifier)
  - Domain/Hud/MovementStickLogic.cs (Dynamic/Fixed anchors, swipe-up/down, 300ms neutral-break double-tap dash reusing JoystickKinematics.Evaluate)
  - Domain/Hud/CooldownMath.cs (CooldownState, float-cast normalized fraction, ceiling seconds, 0..7 radial frame mapping)
  - Domain/Input/InputIntent.cs (extended optional Phase 2 flags, InputIntent.Empty returning SelectedHotbarSlot: -1)
  - Domain/Input/GestureRecognizer.cs (#nullable enable, TouchLayer-isolated ComputePinchDelta with baseline reset on layer switch)
  - tests/tModMobile.Domain.Tests/{ItemUseClassifierTests,MovementStickLogicTests,CooldownMathTests,GestureRecognizerTests}.cs
affects: [02-03, 02-04]
tech-stack:
  added: []
  patterns:
    - "Explicit -1 sentinels for Terraria ID fields (CreateTile, CreateWall, MountType, SelectedHotbarSlot) so default/omitted values never select slot 0 or classify as mounts"
    - "2-tick double-tap lateral dash (InjectNeutralBreak=true -> DashPulseDir=-1/+1) strictly requiring neutral -> dir -> neutral -> dir inside 300ms"
    - "Explicit (float)remainingTicks / Math.Max(baselineTicks, remainingTicks) cast preventing integer truncation"
    - "Per-TouchLayer pinch isolation resetting baseline whenever targetLayer changes, plus #nullable enable eliminating CS8632 warnings"
key-files:
  created:
    - Domain/Hud/ItemUseClassifier.cs
    - Domain/Hud/MovementStickLogic.cs
    - Domain/Hud/CooldownMath.cs
    - tests/tModMobile.Domain.Tests/ItemUseClassifierTests.cs
    - tests/tModMobile.Domain.Tests/MovementStickLogicTests.cs
    - tests/tModMobile.Domain.Tests/CooldownMathTests.cs
  modified:
    - Domain/Input/InputIntent.cs
    - Domain/Input/GestureRecognizer.cs
    - tests/tModMobile.Domain.Tests/GestureRecognizerTests.cs
key-decisions:
  - "Checked item.Type <= 0 (rather than == 0) in ItemUseClassifier so negative invalid IDs also classify safely as AimOnly"
  - "Used _pendingDashDir alone (no redundant boolean flag) in MovementStickLogic to drive the 1-tick InjectNeutralBreak followed by DashPulseDir on the next move tick in the same direction"
  - "Recorded _lastActiveMoveMs via double.IsFinite on OnMove (initialized to double.NaN) so lift-and-retap double-taps work without adding a timestamp parameter to OnUp()"
  - "Cleared _hasLastTapRelease on direct lateral reversal (Right -> Left without visiting neutral) to enforce strict neutral -> dir -> neutral -> dir dash semantics"
  - "Added InputIntentEmpty_DoesNotSelectHotbarSlotZero assertion inside GestureRecognizerTests.cs to cover InputIntent.Empty in CI xUnit without creating an extra test file"
metrics:
  duration: ~7m
  completed: "2026-12-25"
actuals:
  tokens: 7389
  tasks: 2
  commits: 2
commits: 2
plan_head_before: f93b5e720dbbedff819c069920f698bb8f7884cb
plan_head_after: f164d057c6f15c074dcb6f04b590d5d60400ad27
---

# Phase 02 Plan 02: Pure Gameplay Math, Extended InputIntent & Layer-Isolated Pinch Summary

Implementados `ItemUseClassifier`, `MovementStickLogic` (reutilizando `JoystickKinematics.Evaluate`), `CooldownMath` (com cast `(float)` explícito), `InputIntent` estendido com `SelectedHotbarSlot: -1` em `Empty`, e `GestureRecognizer.ComputePinchDelta` isolado por `TouchLayer` com `#nullable enable`, junto com as 4 suítes xUnit (3 novas + `GestureRecognizerTests.cs` estendida) prontas para validação no CI.

## Task Commits

| Task | Name | Commit | Key Files |
|------|------|--------|-----------|
| 1 (`auto`, `tdd=true`) | Build `ItemUseClassifier`, `MovementStickLogic`, and `CooldownMath` with xUnit tests | `6bc889d` | `Domain/Hud/ItemUseClassifier.cs`, `Domain/Hud/MovementStickLogic.cs`, `Domain/Hud/CooldownMath.cs`, `tests/tModMobile.Domain.Tests/ItemUseClassifierTests.cs`, `tests/tModMobile.Domain.Tests/MovementStickLogicTests.cs`, `tests/tModMobile.Domain.Tests/CooldownMathTests.cs` |
| 2 (`auto`, `tdd=true`) | Extend `InputIntent` and add `TouchLayer` isolation plus `#nullable enable` in `GestureRecognizer` with xUnit tests | `f164d05` | `Domain/Input/InputIntent.cs`, `Domain/Input/GestureRecognizer.cs`, `tests/tModMobile.Domain.Tests/GestureRecognizerTests.cs` |

## Verification Results

- **Task 1 (`<verify>` checks):**
  - `TASK 1 VERIFY: PASS`
  - `float_cast_count=1` (`(float)remainingTicks` em `Domain/Hud/CooldownMath.cs`)
  - `kinematics_count=1` (`JoystickKinematics.Evaluate` em `Domain/Hud/MovementStickLogic.cs`)
  - `mount_sentinel_count=18` (`MountType: -1` em `tests/tModMobile.Domain.Tests/ItemUseClassifierTests.cs`)
  - Zero imports de `Terraria`, `Microsoft.Xna` ou `SDL2` em `Domain/Hud/`.
- **Task 2 (`<verify>` checks):**
  - `TASK 2 VERIFY: PASS`
  - Linha 1 de `Domain/Input/GestureRecognizer.cs`: `#nullable enable` (`nullable_count=1`)
  - `selected_slot_count=1` (`SelectedHotbarSlot: -1` em `Domain/Input/InputIntent.cs`)
  - `target_layer_count=1` (`TouchLayer targetLayer` em `Domain/Input/GestureRecognizer.cs`)
  - `map_layer_test_count=12` (`TouchLayer.Map` em `tests/tModMobile.Domain.Tests/GestureRecognizerTests.cs`)
  - Zero imports de `Terraria`, `Microsoft.Xna` ou `SDL2` em `Domain/Input/`.
  - Varredura de chamadores (`git grep`): apenas `Core/Input/MobileControlPlayer.cs` e `Core/Touch/TouchEngineSystem.cs` referenciam `InputIntent` (apenas `InputIntent.Empty` / tipo); apenas `GestureRecognizerTests.cs` chama `ComputePinchDelta` — zero quebra de compatibilidade.
- **Stub scan:** `STUB SCAN: CLEAN` (nenhum `TODO`, `FIXME`, `placeholder`, `coming soon` ou `not available` nos 9 arquivos).
- **Execução `dotnet test` / build `.tmod`:** pendente no GitHub Actions (`ubuntu-latest`) após o push consolidado da Wave 3 (`02-04-PLAN.md`), conforme `ENVIRONMENT.md` (zero `.NET SDK` local).

## Deviations from Plan

### Auto-fixed Issues

None - plan executed cleanly as written (apenas ajustes mínimos de higiene em código puro: `item.Type <= 0`, campo único `_pendingDashDir`, e `double.IsFinite` para timestamps `double`).

## Known Stubs

None — todos os arquivos criados/editados têm implementação completa e determinística.

## Deferred / Not Run Locally

- `dotnet test` (`ItemUseClassifierTests`, `MovementStickLogicTests`, `CooldownMathTests`, `GestureRecognizerTests`) e build `.tmod` não rodam localmente por proibição explícita de instalar `.NET SDK` (`ENVIRONMENT.md`); serão executados em GitHub Actions após o push da Wave 3 (`02-04`).
- Push para `origin` adiado para Wave 3 (`02-04`), conforme instrução do orquestrador.
- `STATE.md`, `ROADMAP.md` e `REQUIREMENTS.md` não foram alterados/commitados por este executor para respeitar o escopo estrito de commits de `02-02` e evitar conflito em Wave 1.

## Self-Check: PASSED

- All 9 created/modified files verified on disk (`FOUND`).
- Task commits `6bc889d` and `f164d05` verified as ancestors of `HEAD` (`FOUND_COMMIT`).
- Clean working tree relative to `02-02` scope (pre-existing `.planning/STATE.md`, `.planning/config.json`, `.planning/state.json`, and `01-PATTERNS.md` untouched).
