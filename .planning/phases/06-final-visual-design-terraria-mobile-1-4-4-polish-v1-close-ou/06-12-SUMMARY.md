---
phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou
plan: "12"
subsystem: ui
tags: [inventory, crafting, chest, shop, trade-guard, tdd]

requires:
  - phase: 06-10
    provides: MobileInventorySystem slot grid, drag transfer, split/trash modals, and context token tracking
provides:
  - CraftingHoldState and TryCraft with 350ms/120ms hold repeat, category filters, and native Recipe.Create() execution
  - Chest/Bank slot grid (40 slots), TryApplyContainerTransfer, double-tap container quick-move, and validated ChestUI actions
  - TradeSelection full-offer identity and HighValueTradeGuard (>= 10,000 copper second-tap confirmation) with TryTrade Buy/Sell
affects: [06-13, verification, uat]

actuals:
  tokens: 16850
  tasks: 3
  commits: 3
plan_head_before: f81fb0a341c8542367617b07ad35061a523b6ffd
plan_head_after: 2937930a470cd661cb2a958c2358b1f6a97869f4

tech-stack:
  added: []
  patterns:
    - "CraftingHoldState shared domain state machine for 349ms/350ms/469ms/470ms craft timing"
    - "Full TradeSelection record struct comparison replacing slot-only HighValueTradeGuard"

key-files:
  created: []
  modified:
    - Core/Screens/MobileInventorySystem.cs
    - Domain/Screens/MobileScreensDomain.cs
    - tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs

key-decisions:
  - "Substituída a guarda por índice isolado (HighValueTradeGuard.RequiresSecondTap) por TradeSelection completa (vendedor, contexto, operação, slot, item, quantidade, moeda e preço total) com EvaluateTap/Revalidate/Reset."
  - "CraftingHoldState implementado no domínio para compartilhar exatamente os limites 349/350/469/470 ms entre testes xUnit e PostUpdateInput do cliente."

patterns-established:
  - "Delegar moedas especiais de loja (shopSpecialCurrency != -1) diretamente ao ItemSlot.LeftClick nativo sem débito customizado."

requirements-completed: [SCRN-01, SCRN-02, SCRN-03, HUD-07]

coverage:
  - id: D1
    description: "Aba Criação com filtros de categoria, toque único e repetição contínua após 350 ms a cada 120 ms sem acúmulo."
    requirement: SCRN-01
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs#CraftingHoldState_ShortTapAt349MsCraftsOnce_AndRepeatStartsAt350MsAnd120MsInterval"
        status: unknown
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs#CraftingHoldState_DroppedFramesDoNotAccumulate_AndInvalidationStopsRepeat"
        status: unknown
    human_judgment: true
    rationale: "Requer execução de dotnet test no GitHub Actions e prova real de fabricação no RAL (SM-A736B)."
  - id: D2
    description: "Grade de baú/banco 40 slots ao lado do inventário, transferência por arraste/duplo toque e quatro ações de ChestUI."
    requirement: SCRN-02
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs#ContainerTransfer_ContextChangedOrClosedInvalidatesDrag_AndPartialPreservesTotal"
        status: unknown
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs#MobileInventoryLayout_WithChest_Exposes40ChestSlotsAbove44s"
        status: unknown
    human_judgment: true
    rationale: "Requer execução de dotnet test no GitHub Actions e conferência de pilhas em baú de teste no RAL."
  - id: D3
    description: "Compra e venda em loja com preço efetivo, saldo visível e confirmação em 2º toque a partir de 10.000 cobres com TradeSelection completa."
    requirement: SCRN-03
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs#HighValueTradeGuard_Thresholds9999_10000_10001_AndRevalidatesFullOffer"
        status: unknown
    human_judgment: true
    rationale: "Requer execução de dotnet test no GitHub Actions e prova em loja descartável no RAL."

duration: 12min
completed: 2026-12-25
status: complete
---

# Phase 06 Plan 12: Crafting, Containers & High-Value Trade Summary

**Fabricação com toque único/repetição (350 ms / 120 ms), grade e ações de baú/banco e negociação de loja com confirmação por `TradeSelection` completa a partir de 10.000 cobres**

## Performance

- **Duration:** 12 min
- **Started:** 2026-12-25T22:56:15Z
- **Completed:** 2026-12-25T23:08:00Z
- **Tasks:** 3
- **Files modified:** 3

## Accomplishments
- **Criação (`06-12-1`)**: Adicionado `CraftingHoldState` no domínio e `TryCraft` + `PostUpdateInput` + painel da aba `Criação` em `MobileInventorySystem` com filtros de categoria (`Todas`, `Armas`, `Armaduras`, `Acessórios`, `Poções`, `Blocos`, `Estações`, `Outros`), estado vazio da UI-SPEC e execução nativa via `Recipe.Create()` / `player.GetItem`.
- **Baús e Bancos (`06-12-2`)**: Expandido `MobileInventoryLayout` com `ChestSlots` (40 slots `>= 44s`) e `TryApplyContainerTransfer`, ligado `ResolveChestItems` (baús de mundo e bancos `-2..-5`), duplo toque entre mochila e baú e ações `Empilhar`, `Depositar`, `Pegar` e `Reabast.` com revalidação e atualização de receitas.
- **Loja e Guarda de Alto Valor (`06-12-3`)**: Substituída a guarda por índice isolado pela `TradeSelection` completa em `HighValueTradeGuard` (`EvaluateTap`, `Revalidate`, `Reset`, `TryComputeTotalPriceCopper` sem overflow), implementado `TryTrade` (compra e venda via `ItemSlot.LeftClick` e `GetItemExpectedPrice`) e exibição de saldo e preço efetivo.

## Task Commits

1. **Task 1: 06-12-1 — Fabricar uma unidade e manter a pressão para repetir** - `a1ca954` (feat)
2. **Task 2: 06-12-2 — Transferir entre mochila e baú e executar as quatro ações** - `5e964db` (feat)
3. **Task 3: 06-12-3 — Comprar e vender com a oferta completa revalidada** - `2937930` (feat)

## Files Created/Modified
- `Domain/Screens/MobileScreensDomain.cs` - `CraftingHoldState`, `TryApplyContainerTransfer`, `ChestSlots`/`ShopSlots` em `MobileInventoryLayout`, `TradeSelection` e `HighValueTradeGuard` reestruturado.
- `Core/Screens/MobileInventorySystem.cs` - `TryCraft`, `PostUpdateInput`, aba `Criação`, `ResolveChestItems`, `TryQuickMoveContainerSlot`, ações de baú revalidadas, `TryTrade` e exibição de saldo/preço.
- `tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs` - Testes de `CraftingHoldState` (349/350/469/470 ms e quadros perdidos), `ContainerTransfer` / `ChestSlots` e `HighValueTradeGuard` (9.999 / 10.000 / 10.001 e mutações).

## Decisions Made
- Substituída a guarda por slot isolado por `TradeSelection` completa em `HighValueTradeGuard` (conforme `<interfaces>` do plano), atualizando `MobileInventorySystem` e `MobileScreensDomainTests`.
- Moedas especiais de loja (`shopSpecialCurrency != -1`) delegam ao `ItemSlot.LeftClick` nativo sem débito customizado.

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered
- `dotnet test` e compilação `.tmod` não executados localmente (proibido por `ENVIRONMENT.md` neste dispositivo Android proot sem `.NET SDK`); pendentes de execução no GitHub Actions após a onda e verificação no RAL (`SM-A736B`).

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness
- Pronto para compilação/testes no GitHub Actions e provas reais no RAL (`SM-A736B`) para fabricação, baú e loja.

## Self-Check: PASSED
- Files verified: `Core/Screens/MobileInventorySystem.cs`, `Domain/Screens/MobileScreensDomain.cs`, `tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs`, `.planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-12-SUMMARY.md`
- Commits verified: `a1ca954`, `5e964db`, `2937930`

---
*Phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou*
*Completed: 2026-12-25*
