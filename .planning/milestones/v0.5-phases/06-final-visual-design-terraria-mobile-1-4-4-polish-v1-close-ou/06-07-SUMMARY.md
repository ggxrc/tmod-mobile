---
phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou
plan: "07"
subsystem: ui
tags: [menus, pause, settings, ime, virtual-keyboard, touch-routing, net8]

# Dependency graph
requires:
  - phase: 06-05
    provides: SetTextOwner, ResetContext, ImeTextOwnerState, and UniversalModUiSystem text/cursor routing
  - phase: 06-06
    provides: HudControlId.Pause command and gameplay HUD layout
provides:
  - SafeAreaViewportAdapter.LayoutRows and ImeTextTransfer.ComputeVisibleTextWindow
  - PauseMenuPlanner (6 ordered pause actions + in-world guard + ModConfig controls entry)
  - SettingsLayoutPlanner, SettingsReturnState (ReturnToSource), and SettingsApplyState
  - MobileMainMenuSystem.DrawPauseContent, DrawSettingsContent, ReturnToSource, and ModifyInterfaceLayers integration
affects: [06-verify-work, github-actions-ci, ral-device-test]

# Actuals (#2632)
actuals:
  tokens: 15073
  tasks: 3
  commits: 1
commits: 1
plan_head_before: 8bd44c230a98be29f0344d547174155cd42f0fc5
plan_head_after: 1ac429c5d8f8e1eedd35e627bbdc06092be43386

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "In-world Pause/Settings rendered via ModifyInterfaceLayers (InterfaceScaleType.None) with SamplerState.PointClamp, suppressing Vanilla: Ingame Options only when IsInWorldMenuActive"
    - "UIVirtualKeyboard in character/world creation bound to ImeTextOwnerKind.KnownModField without logging player/world names (T-06-14)"

key-files:
  created: []
  modified:
    - Core/Screens/MobileMainMenuSystem.cs
    - Domain/ModUi/ModUiDomain.cs
    - tests/tModMobile.Domain.Tests/ModUiDomainTests.cs
    - Core/Touch/TouchEngineSystem.cs
    - Core/HUD/HudRuntimeBridge.cs

key-decisions:
  - "Preserved native UICharacterCreation/UIWorldCreation states and bound UIVirtualKeyboard to KnownModField for accented IME input instead of reimplementing character/world appearance editors"
  - "Kept OpenTouchControlsEditor and VirtualCursorFallback exclusively in ModConfig; Pause 'Controles' opens MobileConfig via safe reflection on Terraria.ModLoader.UI.Interface with fallback to IngameOptions"

patterns-established:
  - "ReturnToSource restores origin (Title vs Pause), category index, and scroll offset while disarming pending IME/editor/tap state"

requirements-completed: [SCRN-04, MODU-03, MODU-04, EDIT-01, HUD-07, VISL-01]

# Metrics
duration: 3min
completed: 2026-12-25
status: complete
---

# Phase 06 Plan 07: Criação, Pausa e Ajustes Summary

**Fluxo de criação ligado ao teclado IME com suporte a acentos, menu de pausa V4 em mundo via `ModifyInterfaceLayers` e ajustes F2/V6 compartilhados entre título e partida com `ReturnToSource`**

## Performance

- **Duration:** 3 min
- **Started:** 2026-12-25T22:13:30Z
- **Completed:** 2026-12-25T22:16:54Z
- **Tasks:** 3
- **Files modified:** 5

## Accomplishments
- Adicionados `SafeAreaViewportAdapter.LayoutRows`, `ImeTextTransfer.ComputeVisibleTextWindow`, `PauseMenuPlanner`, `SettingsLayoutPlanner`, `SettingsReturnState` e `SettingsApplyState` em `Domain/ModUi/ModUiDomain.cs`, com cobertura xUnit em `tests/tModMobile.Domain.Tests/ModUiDomainTests.cs`.
- Ligado `UIVirtualKeyboard` durante criação de personagem/mundo ao proprietário conhecido `ImeTextOwnerKind.KnownModField` em `Core/Screens/MobileMainMenuSystem.cs` sem registrar nomes em logs (`T-06-14`).
- Implementados `DrawPauseContent`, `DrawSettingsContent`, `ReturnToSource` e camada `tModMobile: Pause & Settings Menu` (`InterfaceScaleType.None`, `SamplerState.PointClamp`), suprimindo `Vanilla: Ingame Options` apenas quando `IsInWorldMenuActive` está ativo.
- Atualizado `TouchEngineSystem` para rotear `MobileMainMenuSystem` também em mundo quando `IsInWorldMenuActive` é verdadeiro e incluir `Main.ingameOptionsWindow` na chave de contexto.

## Task Commits

1. **Tasks 06-07-1, 06-07-2, 06-07-3: Criação IME, Pausa em mundo e Ajustes com ReturnToSource** - `1ac429c` (feat)

## Files Created/Modified
- `Domain/ModUi/ModUiDomain.cs` - `SafeAreaViewportAdapter.LayoutRows`, `ImeTextTransfer.ComputeVisibleTextWindow`, `PauseMenuPlanner`, `SettingsLayoutPlanner`, `SettingsReturnState`, `SettingsApplyState`.
- `Core/Screens/MobileMainMenuSystem.cs` - `ModifyInterfaceLayers`, `DrawPauseContent`, `DrawSettingsContent`, `ReturnToSource`, vinculação IME para `UIVirtualKeyboard`, 10 categorias roláveis em ajustes e navegação segura de `Controles` ao `ModConfig`.
- `Core/Touch/TouchEngineSystem.cs` - Roteamento de toque em mundo para `MobileMainMenuSystem` quando `IsInWorldMenuActive` e inclusão de `Main.ingameOptionsWindow` em `CaptureContextKey`.
- `Core/HUD/HudRuntimeBridge.cs` - Inclusão de `Main.ingameOptionsWindow` em `HudVisibilityContext.InGameUiOpen` para ocultar a HUD de combate ao abrir a pausa.
- `tests/tModMobile.Domain.Tests/ModUiDomainTests.cs` - Casos de teste xUnit para `LayoutRows`, rolagem até cursor acentuado, `PauseMenuPlanner`, `SettingsLayoutPlanner`, `SettingsApplyState` e `SettingsReturnState`.

## Decisions Made
- Mantidos `UICharacterCreation` e `UIWorldCreation` nativos com integração IME em `UIVirtualKeyboard`, preservando validações, aparência e opções nativas do cliente.
- Mantido acesso a `OpenTouchControlsEditor` e `VirtualCursorFallback` exclusivamente no `ModConfig` do mod, acionado pela ação `Controles` do menu de pausa.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] Ocultar HUD de combate quando `Main.ingameOptionsWindow` está aberto**
- **Found during:** Task 06-07-2
- **Issue:** `HudRuntimeBridge` construía `HudVisibilityContext.InGameUiOpen` apenas com `Main.InGameUI?.CurrentState != null`, mantendo a HUD de combate visível e ativa sobre a pausa em mundo (`Main.ingameOptionsWindow`).
- **Fix:** Atualizado `InGameUiOpen` em `Core/HUD/HudRuntimeBridge.cs` para `Main.InGameUI?.CurrentState != null || Main.ingameOptionsWindow`.
- **Files modified:** `Core/HUD/HudRuntimeBridge.cs`
- **Verification:** `git diff --check` local; verificação funcional completa pendente no GitHub Actions e RAL.
- **Committed in:** `1ac429c`

---

**Total deviations:** 1 auto-fixed (1 blocking)
**Impact on plan:** Correção mínima de 1 linha essencial para impedir sobreposição de HUD durante a pausa.

## Issues Encountered
- Nenhum `.NET SDK` local disponível neste dispositivo Android (`ENVIRONMENT.md`); `dotnet test` e compilação do `.tmod` serão executados pelo orquestrador via GitHub Actions após a Onda 4, e os testes funcionais no aparelho (`SM-A736B`) permanecem pendentes de execução no RALauncher.

## Next Phase Readiness
- Pronto para execução da suíte `dotnet test` e build `.tmod` no GitHub Actions após conclusão da Onda 4, seguido de validação real no RALauncher (`SM-A736B`).

## Self-Check: PASSED
- Arquivos verificados: `Core/Screens/MobileMainMenuSystem.cs`, `Domain/ModUi/ModUiDomain.cs`, `tests/tModMobile.Domain.Tests/ModUiDomainTests.cs`, `Core/Touch/TouchEngineSystem.cs`, `Core/HUD/HudRuntimeBridge.cs`.
- Commit verificado em `master`: `1ac429c`.

---
*Phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou*
*Completed: 2026-12-25*
