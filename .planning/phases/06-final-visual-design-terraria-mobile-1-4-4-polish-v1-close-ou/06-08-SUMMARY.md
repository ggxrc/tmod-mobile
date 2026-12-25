---
phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou
plan: "08"
subsystem: ui
tags: [inventory, hud-visibility, touch-input, multi-touch, csharp, xunit]

requires:
  - phase: 06-04
    provides: GridMetrics e SlotIndex 10x5 com 0/1 embaixo e 8/9 em cima
  - phase: 06-05
    provides: Canais de entrada isolados e cancelamento de toque no roteamento
  - phase: 06-06
    provides: Analógico de movimento e salto na faixa inferior
provides:
  - Grade 10x5 de inventário com moedas/munição, seleção por identidade e resumo ancorado fora do dedo
  - Faixa inferior de movimento e salto isolada exclusivamente ao inventário comum (HudVisibilityPolicy.CanMoveInInventory)
  - Comando contextual explícito "Usar item" com revalidação no Up e consumo único em MobileControlPlayer.SetControls
affects: [06-09, 06-10, 06-11, 06-12, 06-13]

actuals:
  tokens: 18881
  tasks: 3
  commits: 3
commits: 3
plan_head_before: 7882e415a51d5946e77a4c6e53f0f177cc71efde
plan_head_after: 2d89bdf65c50f4c57ace095dd4a2e033be99facd

tech-stack:
  added: []
  patterns:
    - "Projeção compartilhada GridMetrics + HudLayoutBuilder.SlotIndex entre barra 2x5 e grade 10x5"
    - "Separação explícita entre ShouldShowGameplayHud (combate) e CanMoveInInventory (movimento/salto no inventário comum)"
    - "Consumo único de intenção de uso via InventoryUseCommand com restauração de Player.selectedItem após itemAnimation"

key-files:
  created: []
  modified:
    - Core/Screens/MobileInventorySystem.cs
    - Domain/Screens/MobileScreensDomain.cs
    - tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs
    - Domain/Hud/HudVisibilityPolicy.cs
    - tests/tModMobile.Domain.Tests/HudVisibilityPolicyTests.cs
    - Core/HUD/HudRuntimeBridge.cs
    - Core/HUD/MobileHudRenderer.cs
    - Core/Input/MobileControlPlayer.cs

key-decisions:
  - "Preservar a âncora Vanilla: Inventory na lista de camadas e desativar apenas o desenho substituído quando IsGridReplaced é verdadeiro."
  - "Estender HudVisibilityContext com parâmetros opcionais NpcShop e EditorOpen para diferenciar inventário comum de loja e editor sem quebrar chamadores."
  - "Restaurar Player.selectedItem em MobileControlPlayer após itemAnimation/reuseDelay em vez de mover pilhas ou simular cliques no mundo."

patterns-established:
  - "MobileInventoryLayout.Compute e HitTestGrid reutilizam HudLayoutBuilder.ComputeGridMetrics e SlotIndex."
  - "InventoryUseCommand revalida dono, contexto, origem, slot, identidade e usabilidade no TouchPhase.Up antes de armar uso único."

requirements-completed: [SCRN-01, SCRN-02, HUD-01, HUD-05, HUD-07, INPT-02, INPT-03, MODU-01, VISL-01]

coverage:
  - id: D1
    description: "Grade 10x5 com 50 índices únicos, moedas/munição, seleção por identidade no Up e resumo ancorado com quebra de palavras"
    requirement: SCRN-01
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs#MobileInventoryLayout_Covers50UniqueIndices_HitsCentersEdgesAndMissesGaps"
        status: unknown
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs#MobileInventoryState_SelectionUpdatesOrInvalidatesByIdentity"
        status: unknown
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs#MobileScreensDomain_WrapTextByWords_PreservesAccentsAndCounts"
        status: unknown
    human_judgment: true
    rationale: "dotnet test roda somente no GitHub Actions (sem .NET SDK local) e validação visual/tátil no RAL requer verificação em aparelho."
  - id: D2
    description: "Movimento e salto isolados exclusivamente no inventário comum via HudVisibilityPolicy.CanMoveInInventory e MobileHudRenderer.DrawInventorySticks"
    requirement: HUD-07
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/HudVisibilityPolicyTests.cs#CanMoveInInventory_AllowsOnlyCommonInventory_EvenWithPassiveModOverlays"
        status: unknown
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/HudVisibilityPolicyTests.cs#CanMoveInInventory_BlocksAllNonCommonOrModalContexts"
        status: unknown
    human_judgment: true
    rationale: "dotnet test roda somente no GitHub Actions e comportamento de transição sem ataque acidental requer validação no RAL."
  - id: D3
    description: "Comando contextual Usar item com confirmação única no Up e preservação do slot equipado em MobileControlPlayer"
    requirement: INPT-02
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs#InventoryUseCommand_CanOfferUseSelected_OnlyForUsableCommonInventorySelection"
        status: unknown
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs#InventoryUseCommand_TryConfirmUseOnUp_ConfirmsOnceAndBlocksInvalidTransitions"
        status: unknown
    human_judgment: true
    rationale: "dotnet test roda somente no GitHub Actions e consumo real de consumível no RAL requer verificação em aparelho."

duration: 4 min
completed: 2026-12-25
status: complete
---

# Phase 06 Plan 08: Mochila 10×5, Movimento Isolado e Uso Contextual Summary

**Grade 10×5 da mochila com seleção por identidade e resumo ancorado, faixa inferior de movimento/salto isolada ao inventário comum e comando contextual único "Usar item"**

## Performance

- **Duration:** 4 min
- **Started:** 2026-12-25T22:17:50Z
- **Completed:** 2026-12-25T22:21:48Z
- **Tasks:** 3
- **Files modified:** 8

## Accomplishments
- Implementada a grade 10×5 em `MobileInventoryLayout` (`Domain/Screens/MobileScreensDomain.cs`) e `MobileInventorySystem.DrawInventoryContent` (`Core/Screens/MobileInventorySystem.cs`) com os mesmos `GridMetrics` e `SlotIndex` de `06-04`, slots de moedas (`50..53`) e munição (`54..57`) ao lado, seleção por origem e identidade no `Up`, e resumo medido com quebra de palavras ancorado fora do dedo.
- Implementado `HudVisibilityPolicy.CanMoveInInventory` (`Domain/Hud/HudVisibilityPolicy.cs`), `HudRuntimeBridge` (`Core/HUD/HudRuntimeBridge.cs`) e `MobileHudRenderer.DrawInventorySticks` (`Core/HUD/MobileHudRenderer.cs`) para liberar apenas analógico esquerdo e salto na faixa inferior do inventário comum, mantendo analógico direito em repouso, ações indisponíveis esmaecidas, bloqueio de ataques/cliques de mundo e cancelamento de dedos nas transições.
- Implementado `InventoryUseCommand` (`Domain/Screens/MobileScreensDomain.cs`), `MobileInventorySystem.TryUseSelected` (`Core/Screens/MobileInventorySystem.cs`) e execução única em `MobileControlPlayer.SetControls`/`PostUpdate` (`Core/Input/MobileControlPlayer.cs`) preservando o índice equipado fora da operação.

## Task Commits

1. **Task 1: 06-08-1 — Selecionar uma pilha fora da barra e ler o resumo** - `50886ee` (feat)
2. **Task 2: 06-08-2 — Manter apenas movimento e salto na mochila comum** - `8e3bb8b` (feat)
3. **Task 3: 06-08-3 — Usar apenas a seleção confirmada no comando contextual** - `2d89bdf` (feat)

## Files Created/Modified
- `Domain/Screens/MobileScreensDomain.cs` - `InventorySlotSource`, `InventoryItemIdentity`, `MobileInventoryLayout`, `WrapTextByWords`, `AnchorSummaryRect`, `InventoryUseCommand`
- `Core/Screens/MobileInventorySystem.cs` - Grade 10×5, seleção por identidade no `Up`, resumo ancorado, chamada a `DrawInventorySticks` e `TryUseSelected`
- `tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs` - Casos para 50 índices, centros/bordas/vãos, identidade, quebra de palavras com acentos e `InventoryUseCommand`
- `Domain/Hud/HudVisibilityPolicy.cs` - `CanMoveInInventory` e campos opcionais `NpcShop`/`EditorOpen` em `HudVisibilityContext`
- `tests/tModMobile.Domain.Tests/HudVisibilityPolicyTests.cs` - Matriz de contextos para inventário comum vs baú, banco `-2`, loja, NPC, chat, mapa, pausa, editor e modal
- `Core/HUD/HudRuntimeBridge.cs` - Roteamento, `ApplyTick` e cancelamento de dedos na transição de `CanMoveInInventory`
- `Core/HUD/MobileHudRenderer.cs` - `DrawInventorySticks` com analógico direito em repouso e ações indisponíveis esmaecidas
- `Core/Input/MobileControlPlayer.cs` - Consumo único de `TryConsumePendingUse` e restauração do slot equipado

## Decisions Made
- Preservada a âncora `Vanilla: Inventory` na lista de `GameInterfaceLayer` (apenas `Active = false` quando `IsGridReplaced` está ativo e o atlas está carregado).
- Adicionados `NpcShop` e `EditorOpen` com valores padrão em `HudVisibilityContext` para manter compatibilidade com chamadores existentes.

## Deviations from Plan

None - plan executed as written, respeitando a restrição local de `ENVIRONMENT.md` (sem `.NET SDK` local).

## Issues Encountered & Gaps
- **Lacuna de execução local (`dotnet test`):** Conforme `ENVIRONMENT.md`, `dotnet` não está instalado no dispositivo Android proot; apenas `git diff --check` foi validado localmente. A execução de `dotnet test` e build `.tmod` ocorre no GitHub Actions após a onda, e a verificação tátil/visual completa (`06-VALIDATION.md`) depende do teste no RAL (`SM-A736B`).

## Self-Check: PASSED
- Arquivos modificados existem no repositório e foram verificados com `git diff --check`.
- Commits `50886ee`, `8e3bb8b` e `2d89bdf` presentes em `master`.
