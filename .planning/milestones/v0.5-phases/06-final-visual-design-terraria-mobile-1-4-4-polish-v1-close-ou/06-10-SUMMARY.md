---
phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou
plan: "10"
subsystem: ui-inventory-screens
tags: [inventory, drag-drop, split-stack, trash-confirmation, equipment, housing, tdd]

requires:
  - phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou
    provides: "06-07 (layout base) e 06-08 (seleção, resumo ancorado e Usar item)"
provides:
  - "MobileInventorySystem.TryTransfer com validação de origem/destino/cursor e operação nativa ItemSlot.LeftClick"
  - "MobileInventorySystem.ShowSplit com slider 1..total-1 e confirmação conservando soma"
  - "Confirmação destrutiva #B53342 para descarte com bloqueio de favoritos antes e depois da confirmação"
  - "MobileInventorySystem.OpenTab, slots de equipamento (0..7), troca de conjuntos 1..3 e ações de moradia sem disparo de combate"
  - "MobileInventoryState.IsSelectionCurrent, CancelDrag, ReconcileAfterSort, TryOpenTab e TrySwitchLoadout"
affects: [06-validation, ci-wave-5, ral-live-verification]

actuals:
  tokens: 16944
  tasks: 3
  commits: 3
  plan_head_before: b57f3c36ab6ca7d81ebcc999fefec7392465da3e
  plan_head_after: 48c7008b2963c23d344ba12b5ecd64d40eaf7206

tech-stack:
  added: []
  patterns:
    - "Transferência confirmada no destino via ItemSlot.LeftClick sem clonar/apagar origem antecipadamente"
    - "Reconciliação pós-ordenação invalidando seleção ambígua de itens homônimos (E53)"
    - "Sessão modal de divisão e confirmação destrutiva #B53342 revalidada no momento da confirmação"

key-files:
  created: []
  modified:
    - "Domain/Screens/MobileScreensDomain.cs"
    - "Core/Screens/MobileInventorySystem.cs"
    - "tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs"

key-decisions:
  - "Transferências por arraste exigem cursor livre (Main.mouseItem.IsAir) e executam ItemSlot.LeftClick uma vez no destino confirmado."
  - "Ordenar cancela modais ativos e limpa seleção quando há múltiplos itens de mesmo tipo/prefixo (E53)."
  - "Abas Jornada e Jogadores só são expostas quando difficulty == 3 e Main.netMode != 0, respectivamente."

patterns-established:
  - "Validação pura no domínio (ValidateTransfer, ConfirmSplit, ConfirmTrash, TryOpenTab) antes de qualquer mutação de Player.inventory."

requirements-completed: [SCRN-01, SCRN-02, HUD-07, MODU-01]

coverage:
  - id: D1
    description: "Arraste entre slots com conservação de pilha, rejeição de cursor ocupado/destino cheio e cancelamento em vão/fora (E51)"
    requirement: "SCRN-02"
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs#MobileInventoryState_TryTransfer_ValidMoveAndSwapConservesTotal"
        status: unknown
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs#MobileInventoryLayout_E51_SharedBoundarySelectsSingleSlotAndGapCancelsTransfer"
        status: unknown
    human_judgment: true
    rationale: "dotnet test não roda localmente (sem .NET SDK no proot Android); execução via GitHub Actions + verificação visual no RAL pendente."
  - id: D2
    description: "Dividir pilha (E52), favoritar, ordenar (E53) e descartar sob confirmação #B53342 com proteção de favoritos"
    requirement: "SCRN-02"
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs#SplitStack_E52_DisabledForEmptyOrUnitStack_AndHandlesExtremesAndNonFinite"
        status: unknown
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs#TrashConfirmation_BlocksFavoritedBeforeAndAfterConfirmation"
        status: unknown
    human_judgment: true
    rationale: "dotnet test e validação visual/funcional de diálogo #B53342 no RAL pendentes após onda 5."
  - id: D3
    description: "Equipamento (duplo toque/arraste), conjuntos 1-3, verificação/atribuição de moradia sem combate e abas Bestiário/Jornada/Jogadores"
    requirement: "SCRN-01"
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs#MobileInventoryState_OpenTab_FiltersContextAndPreservesOnlyValidSelection"
        status: unknown
    human_judgment: true
    rationale: "Verificação de atributos, conjuntos, moradia e abas nativas requer execução real no cliente RAL."

duration: 9min
completed: 2026-12-25
status: complete
---

# Phase 06 Plan 10: Ações de Inventário, Equipamento, Moradia e Abas Summary

**Transferência por arraste com conservação de pilhas, divisão com slider, confirmação destrutiva `#B53342`, proteção de favoritos, equipamento, conjuntos 1–3, moradia sem disparo de combate e abas contextuais (`OpenTab`).**

## Performance

- **Duration:** 9 min
- **Started:** 2026-12-25T22:32:36Z
- **Completed:** 2026-12-25T22:41:50Z
- **Tasks:** 3
- **Files modified:** 3

## Accomplishments
- **06-10-1 (`TryTransfer` & `CancelDrag` & `IsSelectionCurrent`):** Rastreio de arraste por `fingerId` e `_contextToken`, validação de cursor livre, origem íntegra e destino válido (`ItemSlot.LeftClick`), cancelamento em vão (`inv:gap`) ou fora da grade, e testes de adjacência/vão (`E51`).
- **06-10-2 (`ShowSplit`, `Estrela`, `Ordenar`, `Descartar`):** `ComputeSplitAmount` protegido contra valores não finitos (`NaN`/`Infinity`), `Dividir` desativado para vazio ou pilha unitária (`E52`), slider `1..total-1` com confirmação conservando a soma, `ReconcileAfterSort` invalidando seleção ambígua (`E53`), e modal destrutivo `#B53342` (`"Descartar item"` / `"Manter item"`) bloqueando favoritos antes e depois da confirmação.
- **06-10-3 (`Equip`, `Conj 1..3`, `Moradia`, `OpenTab`):** Slots de equipamento (`InventorySlotSource.Equipment` 0..7) com duplo toque (`ItemSlot.SwapEquip`) e arraste, troca de conjuntos `1–3` (`TrySwitchingLoadout` + `TrySwitchLoadout`), verificação de moradia (`WorldGen.StartRoomCheck`) e atribuição de NPC (`WorldGen.moveRoom`) consumindo toque na faixa de mundo sem disparar combate, e abertura contextual de `Bestiário` (`IngameFancyUI`), `Jornada` (`Main.CreativeMenu`) e `Jogadores` (apenas multiplayer).

## Task Commits

1. **06-10-1: Arrastar uma pilha para um destino livre e cancelar fora da grade** - `96c6b41` (feat)
2. **06-10-2: Favoritar, dividir, ordenar e descartar sob confirmação** - `9c47146` (feat)
3. **06-10-3: Equipar, trocar conjuntos e abrir abas do cliente** - `48c7008` (feat)

## Files Created/Modified
- `Domain/Screens/MobileScreensDomain.cs` - `TransferRejectReason`, `InventorySlotSource.Equipment`, `BeginDrag`/`CancelDrag`/`IsSelectionCurrent`/`ValidateTransfer`/`TryApplyConservingTransfer`, `CanSplitStack`, `OpenSplit`/`UpdateSplitRatio`/`ConfirmSplit`/`CancelSplit`, `RequestTrash`/`ConfirmTrash`/`CancelTrash`, `ReconcileAfterSort`, `IsTabAvailable`/`TryOpenTab`/`TrySwitchLoadout`.
- `Core/Screens/MobileInventorySystem.cs` - `TryTransfer`, `ShowSplit`, `OpenTab`, `BuildEquipmentSlots`, ações de `Equipment` e `Housing` (`inv:housing:world`), modais de divisão e descarte `#B53342`.
- `tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs` - Testes unitários de transferência, conservação, `E51`, `E52`, `E53`, confirmação de descarte, `OpenTab` e `TrySwitchLoadout`.

## Decisions Made
- Manter `TryTransfer` estritamente bloqueado quando `Main.mouseItem` já está ocupado, evitando perda de item no cursor.
- Limpar seleção após `ItemSorting.SortInventory()` sempre que houver mais de um slot com o mesmo `ItemType`/`Prefix` (`E53`).
- Ocultar `Jornada` fora do modo Jornada e `Jogadores` em singleplayer, preservando abas e painel paginado.

## Deviations from Plan

None - plan executed as specified, respeitando a restrição de ambiente (`ENVIRONMENT.md`: sem `.NET SDK` local; `dotnet test` e build `.tmod` executados via GitHub Actions pelo orquestrador após a Wave 5).

## Issues Encountered
- `dotnet test` não foi executado localmente por ausência intencional do `.NET SDK` no dispositivo Android (`ENVIRONMENT.md`). Os casos de `MobileScreensDomainTests` foram verificados quanto a sintaxe/espaçamento (`git diff --check`) e aguardam execução na pipeline do GitHub Actions.

## Self-Check: PASSED
- Arquivos verificados: `Domain/Screens/MobileScreensDomain.cs`, `Core/Screens/MobileInventorySystem.cs`, `tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs`, `06-10-SUMMARY.md`.
- Commits verificados na `master`: `96c6b41`, `9c47146`, `48c7008`.
- `git diff --check` passou em todas as tarefas.
- Pendente fora deste nó: `dotnet test` no GitHub Actions e prova real no RAL (`SM-A736B`).

## Next Phase Readiness
- Pronto para execução do `dotnet test` e build `.tmod` no GitHub Actions após conclusão da Wave 5, seguido de validação real no RAL conforme `06-VALIDATION.md`.

---
*Phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou*
*Completed: 2026-12-25*
