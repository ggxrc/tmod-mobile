---
phase: 02-terraria-mobile-1-4-4-gameplay-hud-authorial-pixel-art-atlas
plan: 03
subsystem: runtime-input
tags: [hud, multi-touch, input-injection, mobile-config, asset-loading, map, zoom]
requires:
  - phase: 02
    provides: Domain/Hud contracts, ItemUseClassifier, MovementStickLogic, GestureRecognizer layer filter
provides:
  - Client-side Phase 2 MobileConfig settings (7 active fields)
  - Async HudAtlas loader with bounds-checked lazy item textures and cached counter strings
  - HudRuntimeBridge multi-finger runtime controller with UI-blocking claim separation
  - Non-blocking AimAndUse cursor/MouseLeft routing in InputInjector and MobileControlPlayer
  - TouchEngineSystem integration with Map-excluded NotifyQuickTap and idle resets
affects:
  - 02-04 (MobileHudRenderer, MobileHudSystem, cursor suppression, CI build, device verification)
tech-stack:
  added: []
  patterns:
    - Split suppressWorldClick (hard clear) from aimStickOwnsCursor (preserve AimStick cursor/MouseLeft)
    - Split HasUiBlockingClaim (20 UI-blocking IDs + _diagClaimFingers) from HasAnyHudClaim
    - Strict cursor priority GrappleFired > Interact > AimStick projected through CoordinateMapper.WorldToScreen
    - AssetRequestMode.AsyncLoad with single-shot missing atlas logging and zero MagicPixel fallback
key-files:
  created:
    - Core/Assets/HudAtlas.cs
    - Core/HUD/HudRuntimeBridge.cs
  modified:
    - Common/Config/MobileConfig.cs
    - Core/Input/InputInjector.cs
    - Core/Input/MobileControlPlayer.cs
    - Core/Touch/TouchEngineSystem.cs
decisions:
  - Keep HasUiBlockingClaim false for active MoveStick, AimStick, Jump, Grapple, Interact, SmartCursor, and LockOn so Player.ItemCheck is never blocked by mouseInterface.
  - Project Interact smart-interact tile center or facing offset through CoordinateMapper.WorldToScreen before writing Main.mouseX/Y and PlayerInput.MouseX/Y.
  - Apply Player.controlDown = true in MobileControlPlayer.SetControls when DropPlatformHeld && !frozen/stoned/webbed instead of forcing velocity or fallThrough directly while CCed.
  - Exclude TouchLayer.Map from DownThisTick and NotifyQuickTap, and clear pending world quick-taps whenever HudBridge.SuppressWorldClick is true.
metrics:
  tasks: 3
  files: 6
  completed: "2026-12-25"
status: complete
commits: 3
plan_head_before: 37cb2a01dc670740fabab2e5bd0be900b1e3ecc2
plan_head_after: 43f45b1d13289095874895d4ced9b82af7f6d049
actuals:
  tokens: 14539
  tasks: 3
  commits: 3
---

# Phase 02 Plan 03: Runtime HUD Bridge & Input Wiring Summary

Ponte de runtime multi-touch da Fase 2 implementada com `MobileConfig` client-side (7 campos ativos), `HudAtlas` assíncrono com strings pré-cacheadas, `HudRuntimeBridge` com separação `HasUiBlockingClaim` vs `HasAnyHudClaim`, prioridade de cursor `GrappleFired > Interact > AimStick`, projeção `WorldToScreen`, zoom por pinça isolado em `TouchLayer.World`, mapa fullscreen com pan/pinça isolado em `TouchLayer.Map` e desbloqueio total de `Player.ItemCheck` no `Aim & Use`.

## Tasks Completed

| Task | Name | Commit | Files |
| ---- | ---- | ------ | ----- |
| 1 | Extend MobileConfig and create Core/Assets/HudAtlas.cs | `3d8c0f0` | `Common/Config/MobileConfig.cs`, `Core/Assets/HudAtlas.cs` |
| 2 | Implement Core/HUD/HudRuntimeBridge.cs | `464f9a1` | `Core/HUD/HudRuntimeBridge.cs` |
| 3 | Wire InputInjector, MobileControlPlayer, and TouchEngineSystem | `43f45b1` | `Core/Input/InputInjector.cs`, `Core/Input/MobileControlPlayer.cs`, `Core/Touch/TouchEngineSystem.cs` |

## Key Invariants Verified (Static)

1. `suppressWorldClick` (hard clear `SetMouseLeft(false, false)` apenas durante pinça `World` ou drag/pinça `Map`) separado de `aimStickOwnsCursor` (preserva cursor e `MouseLeft` do `AimStick`).
2. `Interact` projeta `Main.SmartInteractX/Y * 16f + 8f` (ou ponto à frente de `player.Center`) via `CoordinateMapper.WorldToScreen(..., vp)` antes de gravar `Main.mouseX/Y` e `PlayerInput.MouseX/Y`; prioridade `GrappleFired > Interact > AimStick`.
3. `MobileControlPlayer.SetControls()` aplica `Player.selectedItem`, `Player.controlDown` (drop seguro de plataforma), `Player.controlUseItem` quando `UseItemHeld && !frozen && !stoned && !webbed`, e pulso `releaseUseItem` para itens sem `autoReuse`/`channel`.
4. `HudRuntimeBridge.HasUiBlockingClaim` inclui apenas os 20 IDs bloqueadores de UI + `_diagClaimFingers`, separado de `HasAnyHudClaim`.
5. `HudRuntimeBridge.Reset()` (guardado por `!Main.dedServ`) limpa `Main.mouseLeft`/`mouseLeftRelease`/`Triggers.Current/Old.MouseLeft` e `Main.mouseRight`/`mouseRightRelease`/`Triggers.Current/Old.MouseRight` quando os respectivos `_prevInjected*` estavam ativos antes de zerar os flags.
6. `DownThisTick` e `Injector.NotifyQuickTap` excluem estritamente `TouchLayer.Map` e são limpos quando `HudBridge.SuppressWorldClick` está ativo.
7. `HudRuntimeBridge` reseta `_sessionAimOverride` quando `config.AimUseMode` muda, `TouchEngineSystem` reseta `CurrentIntent = InputIntent.Empty` ao sair do Touch Mode ou com gamepad ocioso, e zero referências a `MagicPixel`, `ModPacket`, `ImmediateLoad`, `MobileHudSystem` ou `MobileHudRenderer`.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Desempate determinístico em `CycleLockOnTarget()` para NPCs equidistantes**
- **Found during:** Task 2
- **Issue:** Comparação `distSq >= currentDistSq` poderia alternar infinitamente entre dois NPCs equidistantes sem retornar a `-1` (destravar).
- **Fix:** Alterado para `(distSq > currentDistSq || (distSq == currentDistSq && i > _lockedNpcIndex))` em `Core/HUD/HudRuntimeBridge.cs`.
- **Files modified:** `Core/HUD/HudRuntimeBridge.cs`
- **Commit:** `464f9a1`

## Known Stubs

Nenhum stub encontrado (`TODO`/`FIXME`/`placeholder`/`coming soon`/`not available` ausentes nos 6 arquivos alterados).

## Verification Notes

- Compilação C# / `dotnet test` **não** executados localmente conforme `ENVIRONMENT.md` (proibido instalar `.NET SDK` no aparelho); verificação de build e xUnit ocorrerá no GitHub Actions após o push da Wave 3 (`02-04`).
- Assertions estáticas (`grep`/`test`) das Tasks 1, 2 e 3 passaram com código `0`.

## Self-Check: PASSED

- Arquivos criados/modificados presentes no disco e rastreados no Git:
  - `Common/Config/MobileConfig.cs`
  - `Core/Assets/HudAtlas.cs`
  - `Core/HUD/HudRuntimeBridge.cs`
  - `Core/Input/InputInjector.cs`
  - `Core/Input/MobileControlPlayer.cs`
  - `Core/Touch/TouchEngineSystem.cs`
- Commits ancestrais de `HEAD` (`master`): `3d8c0f0`, `464f9a1`, `43f45b1`.
- Zero deleções acidentais; zero alterações em `ENVIRONMENT.md`, `.planning/config.json`, `.planning/state.json` ou untracked da Fase 01.
