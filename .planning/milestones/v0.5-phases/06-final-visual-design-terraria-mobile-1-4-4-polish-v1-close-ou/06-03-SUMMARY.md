---
phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou
plan: "03"
subsystem: ui
tags: [menus, f1, f4, f5, scroll-physics, touch-routing, tdd]

requires:
  - phase: 06-01
    provides: "Atlas de HUD 256x256, DrawPanel/DrawLabel e diagnóstico passivo"
  - phase: 06-02
    provides: "Arbitragem de toque no Down e limpeza de contexto no TouchEngineSystem"
provides:
  - "Composição de menu pós-original independente de ShowDiagnosticOverlay (DrawMenuPostfix -> DrawMenuContent)"
  - "Coluna F1 com passo 108s, painel F4 recortado (UICharacterSelect/UIWorldSelect) e tela F5 (UIWorldLoad) sem progresso simulado"
  - "Modelos puros MenuTapTracker, MobileMenuLayout e InertialScrollPhysics.Reset com testes xUnit"
affects: [06-04, 06-05, 06-09, verification, ral-uat]

actuals:
  tokens: 17842
  tasks: 3
  commits: 3
plan_head_before: 0006d9b953513c46457f99c2cef82d24fc72fc30
plan_head_after: 0b877e543d92cc662e41632651554e2c52da78ee

tech-stack:
  added: []
  patterns:
    - "DrawMenuPostfix abre PointClamp em finally sem End prévio e desenha menu antes do diagnóstico"
    - "MenuTapTracker valida contexto e alvo no Up com disparo único (T-06-05)"
    - "ClipToViewport aplicado tanto ao desenho quanto ao HitTest (E55)"

key-files:
  created: []
  modified:
    - "Core/Debug/DiagnosticOverlaySystem.cs"
    - "Core/Screens/MobileMainMenuSystem.cs"
    - "Core/Touch/TouchEngineSystem.cs"
    - "Domain/Screens/MobileScreensDomain.cs"
    - "tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs"

key-decisions:
  - "Delegar Voltar, Criar e Excluir nos menus nativos via árvore pública UIElement.Children/LeftClick sem reflexão privada"
  - "Aplicar recorte geométrico explícito via ClipToViewport em desenho e HitTest para evitar flush de SpriteBatch"
  - "Instrumentação A1 registra apenas tipo de tela, modo e contagens, limpa ao sair do menu (T-06-06)"

patterns-established:
  - "Single scroll emitter: MobileMainMenuSystem consome menu:* antes de UniversalModUiSystem"
  - "Zero simulated progress: F5 exibe barras apenas quando WorldGenerator.CurrentGenerationProgress está ativo"

requirements-completed: [SCRN-04, VISL-01, INPT-02, MODU-01, MODU-03]

coverage:
  - id: D1
    description: "Composição de título F1 com diagnóstico desligado e confirmação única no Up"
    requirement: SCRN-04
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs#MenuTapTracker_DownAndUpOnSameEntry_DeliversSingleAction"
        status: unknown
      - kind: manual_procedural
        ref: "RAL SM-A736B: abrir seleção pelo título com diagnóstico desligado e ligado"
        status: unknown
    human_judgment: true
    rationale: "Requer compilação no GitHub Actions (dotnet test) e validação tátil no RAL."
  - id: D2
    description: "Painéis F4 recortados (E55, E56, E57) e separação entre entrada e manutenção"
    requirement: SCRN-04
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs#MobileMenuLayout_SelectPanel_E55_TangentCardLosesClippedPartForTouch"
        status: unknown
      - kind: manual_procedural
        ref: "RAL SM-A736B: rolar fichas, alcançar Mods/Voltar/Criar e confirmar exclusão nativa"
        status: unknown
    human_judgment: true
    rationale: "Requer execução de xUnit no Actions e prova visual/tátil no aparelho."
  - id: D3
    description: "Tela F5 distinguindo geração, carregamento de mundo existente e erro/cancelamento"
    requirement: SCRN-04
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs#MobileMenuLayout_WorldLoad_ExistingWorldWithoutProgress_OmitsSimulatedBars"
        status: unknown
      - kind: manual_procedural
        ref: "RAL SM-A736B: gerar mundo descartável e reabrir mundo existente"
        status: unknown
    human_judgment: true
    rationale: "Requer execução no Actions e verificação real no RAL."

duration: 5min
completed: 2026-12-25
status: complete
---

# Phase 06 Plan 03: Título, Seleção e Carregamento (F1, F4, F5) Summary

**Rota completa do título clássico (F1) até a seleção de personagem/mundo (F4) e carregamento/geração (F5), independente do diagnóstico e com alvos recortados, inércia isolada por lista e confirmação única no Up.**

## Performance

- **Duration:** 5 min
- **Started:** 2026-12-25T21:42:15Z
- **Completed:** 2026-12-25T21:47:39Z
- **Tasks:** 3
- **Files modified:** 5

## Accomplishments
- Desacoplada a guarda de `ShowDiagnosticOverlay` em `DiagnosticOverlaySystem.DrawMenuPostfix`, desenhando `MobileMainMenuSystem.DrawMenuContent` antes do diagnóstico dentro de um único bloco `PointClamp` com `finally`.
- Implementado `MenuTapTracker` e `MobileMenuLayout` (F1 passo `108s`, F4 até `952s × 888s` com `ClipToViewport` para E55/E56/E57, F5 com barras de `55%` sem simulação de porcentagem) com 11 novos testes em `MobileScreensDomainTests.cs`.
- Roteado `menu:*` em `TouchEngineSystem.ResolveTouchTarget` antes de `UniversalModUiSystem.HitTestExternalUi`, garantindo emissor único de rolagem e reset de contexto ao trocar `Main.menuMode` ou `Main.MenuUI.CurrentState`.

## Task Commits

Each task was committed atomically on `master`:

1. **Task 06-03-1: Abrir a seleção pelo título com diagnóstico desligado** - `4d73d8c` (feat)
2. **Task 06-03-2: Navegar entre todas as opções e fichas em listas recortadas** - `46a3baa` (feat)
3. **Task 06-03-3: Distinguir geração, carga de mundo existente e erros** - `0b877e5` (feat)

## Files Created/Modified
- `Core/Debug/DiagnosticOverlaySystem.cs` - `DrawMenuPostfix` chama `MobileMainMenuSystem.DrawMenuContent` com diagnóstico desligado ou ligado.
- `Core/Screens/MobileMainMenuSystem.cs` - Apresentação F1/F4/F5, `HitTest`, `ProcessTouchEvent`, `ResetContext`, delegação nativa e log A1 sem dados pessoais.
- `Core/Touch/TouchEngineSystem.cs` - Prioridade `menu:*` antes do adaptador universal e reset de contexto na troca de `Main.menuMode`/`CurrentState`.
- `Domain/Screens/MobileScreensDomain.cs` - `InertialScrollPhysics.Reset`, `MenuScreenKind`, `MenuTapTracker` e `MobileMenuLayout`.
- `tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs` - Cobertura xUnit para `MenuTapTracker`, E55, E56, E57 e F5.

## Decisions Made
- Delegar botões nativos de rodapé e exclusão em `UICharacterSelect`/`UIWorldSelect` via `UIElement.Children` e `LeftClick` para preservar confirmações e fluxos nativos sem reflexão privada.
- Recortar cartões e botões internos via `ClipToViewport` tanto no desenho quanto no `HitTest`, evitando troca de `RasterizerState` no meio do `SpriteBatch`.

## Deviations from Plan

None - plan executed as written. Por restrição de `ENVIRONMENT.md` (sem `.NET SDK` local), `dotnet test`, build `.tmod` e provas no RAL ficam pendentes para a execução no GitHub Actions pós-onda.

## Issues Encountered
- Nenhum bloqueio local; todas as verificações `git diff --check` passaram antes de cada commit.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness
- Pronto para compilação e `dotnet test` no GitHub Actions após conclusão da Wave 2 e validação ao vivo de F1, F4 e F5 no RAL (SM-A736B).

## Self-Check: PASSED
- Arquivos verificados: `Core/Debug/DiagnosticOverlaySystem.cs`, `Core/Screens/MobileMainMenuSystem.cs`, `Core/Touch/TouchEngineSystem.cs`, `Domain/Screens/MobileScreensDomain.cs`, `tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs`.
- Commits verificados em `HEAD`: `4d73d8c`, `46a3baa`, `0b877e5`.

---
*Phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou*
*Completed: 2026-12-25*
