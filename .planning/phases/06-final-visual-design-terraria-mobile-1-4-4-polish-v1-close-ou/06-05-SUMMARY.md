---
phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou
plan: "05"
subsystem: ui
tags: [mod-ui, virtual-cursor, ime, chat, touch-gestures, xunit]

# Dependency graph
requires:
  - phase: 06-03
    provides: Lote único do menu em DiagnosticOverlaySystem.DrawMenuPostfix e padrões V9
  - phase: 06-04
    provides: Camadas de inventário e isolamento de toque em telas de jogo
provides:
  - UniversalModUiSystem.DrawOverlayContent no lote do menu e na camada de jogo
  - ModUiGestureTranslator.Cancel e limites LongPressMs [200..1000]
  - SafeAreaViewportAdapter.ProjectPoint e detecção de redimensionamento durante arraste
  - ModUiLayerPlanner preservando ordem relativa e camadas duplicadas/desconhecidas
  - Cursor virtual autoral sem duplicação de ponteiro e soltura limpa de DragLock
  - UniversalModUiSystem.SetTextOwner, ImeTextOwnerState e transferência segura por grafemas
affects: [06-07, verify-work, ci-actions]

actuals:
  tokens: 12297
  tasks: 3
  commits: 3
commits: 3
plan_head_before: e0c5aeeabbeb7722bb70aeac0fddbf538e6d17a9
plan_head_after: e5a15e3dfd4d2c33c5b963aa60d81ffb2eaeb5c3

tech-stack:
  added: []
  patterns:
    - "DrawOverlayContent separado do controle de SpriteBatch para reuso no lote do menu"
    - "Consumo explícito de modui:gesture evitando clique prematuro e inércia do menu"
    - "SetTextOwner com limpeza imediata em troca de foco ou campo desconhecido/sensível"

key-files:
  created: []
  modified:
    - "Domain/ModUi/ModUiDomain.cs"
    - "Core/ModUi/UniversalModUiSystem.cs"
    - "Core/Touch/TouchEngineSystem.cs"
    - "Core/Debug/DiagnosticOverlaySystem.cs"
    - "Core/HUD/MobileHudSystem.cs"
    - "tests/tModMobile.Domain.Tests/ModUiDomainTests.cs"

key-decisions:
  - "modui:gesture marcado como Consumed=true em TouchEngineSystem para impedir Main.mouseLeft prematuro e inércia de MobileMainMenuSystem em listas externas."
  - "MobileHudSystem.ShouldSuppressCursor suprime o cursor nativo quando ForceShowVirtualCursor e HudAtlas.IsLoaded estão ativos, mantendo apenas o ponteiro autoral HudAtlasMap.Cursor."
  - "Envio de chat em UniversalModUiSystem aciona Main.inputTextEnter uma vez somente para dono conhecido em foco sem composição ativa."

patterns-established:
  - "ModUiLayerPlanner.InsertPreservingOrder para inserção segura diante de âncoras com preservação de camadas desconhecidas."
  - "ImeTextTransfer.TruncateAtGraphemeBoundary usando StringInfo para preservar ã, é, ç e sequências combinadas."

requirements-completed: [MODU-01, MODU-02, MODU-03, MODU-04, MODU-05, INPT-02, VISL-01]

coverage:
  - id: D1
    description: "Roteamento de gestos externos (tap, duplo clique, HoldRing aos LongPressMs, rolagem) e renderização única via DrawOverlayContent sem alterar Main.UIScaleWanted ou camadas desconhecidas."
    requirement: "MODU-01"
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/ModUiDomainTests.cs#ModUiLayerPlanner_PreservesAdjacentLayersOnBothSidesOfAnchor"
        status: unknown
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/ModUiDomainTests.cs#ModUiGestureTranslator_UpWithoutDownIsNone_CancelInvalidates_AndLongPressRespects450ms"
        status: unknown
    human_judgment: true
    rationale: "Exige validação real no RAL (Mod Browser, Manage Mods, Mod Configs, janela de terceiro) e execução de dotnet test no GitHub Actions."
  - id: D2
    description: "Cursor virtual autoral sem duplicação, botões de ação >= 44px acima do rodapé e liberação limpa de DragLock ao desativar ou falhar atlas."
    requirement: "MODU-05"
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/ModUiDomainTests.cs#VirtualCursorState_IdempotentActivationAndReleasesDragLockOnDisable"
        status: unknown
    human_judgment: true
    rationale: "Exige validação visual de hover e arraste em mod real no RAL e execução de dotnet test no GitHub Actions."
  - id: D3
    description: "Vinculação de IME por SetTextOwner, painel de chat V9 à direita, barra espelho no topo apenas para dono conhecido não sensível e envio único sem cortar grafemas."
    requirement: "MODU-04"
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/ModUiDomainTests.cs#ImeTextOwnerState_AndTransfer_EnforcePrivacyCompositionAndGraphemes"
        status: unknown
    human_judgment: true
    rationale: "Exige teste com teclado real (ã, é, ç) em chat local e execução de dotnet test no GitHub Actions."

duration: 4min
completed: 2026-12-25
status: complete
---

# Phase 06 Plan 05: Universal Mod UI, Virtual Cursor & IME Summary

**Gestos únicos em telas externas no menu e no jogo, cursor virtual autoral sem duplicação e IME vinculado por campo com painel de chat V9**

## Performance

- **Duration:** 4 min
- **Started:** 2026-12-25T22:00:18Z
- **Completed:** 2026-12-25T22:04:23Z
- **Tasks:** 3
- **Files modified:** 6

## Accomplishments
- `UniversalModUiSystem.DrawOverlayContent` separado do controle de `SpriteBatch`, desenhado no lote do menu de `DiagnosticOverlaySystem.DrawMenuPostfix` antes do diagnóstico e na camada de jogo sem alterar `Main.UIScaleWanted` ou camadas externas.
- `modui:gesture` roteado como consumido em `TouchEngineSystem`, evitando `Main.mouseLeft` prematuro e inércia do menu, com `ModUiGestureTranslator.Cancel`, `LongPressMs` limitado a `[200, 1000]`, `HoldRing` e cancelamento em redimensionamento/mudança de margem.
- Cursor virtual autoral (`HudAtlasMap.Cursor`) com supressão do cursor nativo em `MobileHudSystem` para ponteiro único, botões de ação `>= 44px` acima do rodapé via `SafeAreaViewportAdapter.ClampActionBar` e liberação de `DragLock` antes de retomar toque direto.
- `UniversalModUiSystem.SetTextOwner` e `ImeTextOwnerState` restringindo a barra espelho a campos conhecidos, focados, encobertos e não sensíveis, painel de chat V9 à direita (`#1D2544` a 80%) com envio único via `Main.inputTextEnter`, e `ImeTextTransfer.TruncateAtGraphemeBoundary` para `ã`, `é`, `ç`.

## Task Commits

1. **Task 1: 06-05-1 — Rolar uma lista de mods até Voltar e tocar uma vez** - `2abe916` (feat)
2. **Task 2: 06-05-2 — Inspecionar uma dica e soltar um arraste virtual** - `6b56f4b` (feat)
3. **Task 3: 06-05-3 — Editar pelo IME e enviar uma mensagem local uma vez** - `e5a15e3` (feat)

## Files Created/Modified
- `Domain/ModUi/ModUiDomain.cs` - `ModUiGestureTranslator.Cancel`, `LongPressMs` clamp `[200, 1000]`, `SafeAreaViewportAdapter.ProjectPoint`, `ModUiLayerPlanner`, `VirtualCursorState.SyncEnabled`, `ImeTextOwnerState` e `ImeTextTransfer`.
- `Core/ModUi/UniversalModUiSystem.cs` - `ResetContext`, `DrawOverlayContent`, `SetTextOwner`, `HoldRing`, cursor autoral, botões `>= 44px`, chat V9 e fluxo de confirmação/cancelamento de IME.
- `Core/Touch/TouchEngineSystem.cs` - Consumo de `modui:gesture` e inclusão de dimensões/margens na chave de contexto para cancelar gestos em redimensionamento.
- `Core/Debug/DiagnosticOverlaySystem.cs` - Chamada de `UniversalModUiSystem.DrawOverlayContent` no lote do menu antes do diagnóstico.
- `Core/HUD/MobileHudSystem.cs` - Coordenação de `ForceShowVirtualCursor` e `HudAtlas.IsLoaded` evitando cursor duplicado.
- `tests/tModMobile.Domain.Tests/ModUiDomainTests.cs` - Casos xUnit para E35–E48, U11, U12, T-06-09 e T-06-10.

## Decisions Made
- Consumir `modui:gesture` diretamente em `TouchEngineSystem` para evitar duplo disparo de `Main.mouseLeft` no `Down` e inércia de `MobileMainMenuSystem`.
- Suprimir o cursor nativo em `MobileHudSystem.ShouldSuppressCursor` quando `ForceShowVirtualCursor && HudAtlas.IsLoaded` estiverem ativos, garantindo apenas o cursor autoral `HudAtlasMap.Cursor`.

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered
- Sem `.NET SDK` local (`ENVIRONMENT.md`): apenas `git diff --check` foi executado localmente; `dotnet test` e build `.tmod` serão validados no GitHub Actions após a Wave 3, e os checks visuais/IME serão validados no RAL.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness
- Pronto para `dotnet test` e empacotamento `.tmod` no GitHub Actions e para validação no aparelho RAL (`Mod Browser`, `Manage Mods`, `Mod Configs`, janela de terceiro, cursor virtual e chat/IME com `ã é ç`).

## Self-Check: PASSED
- Arquivos modificados verificados presentes no workspace.
- Commits `2abe916`, `6b56f4b` e `e5a15e3` verificados como ancestrais de `HEAD` em `master`.
- `git diff --check` executado com saída limpa.
