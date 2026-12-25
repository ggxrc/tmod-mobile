---
phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou
plan: "04"
subsystem: ui
tags: [hotbar, layout, two-columns, config-provenance, coordinate-mapper, csharp]

requires:
  - phase: 06-01
    provides: Atlas 256x256 e recortes para barra e diagnóstico
  - phase: 06-02
    provides: FingerRouter e invariantes de captura/cancelamento
provides:
  - HotbarOrientation.TwoColumns (2x5) com padrão apenas em instalação sem arquivos prévios
  - HudLayoutBuilder.SlotIndex e GridMetrics compartilhados entre barra e inventário 10x5
  - ProfileLayoutApplier.FindConflicts, sanitização não finita e limitação na área segura
  - Seleção de hotbar e alternância de recolhimento no Up, consumo de vãos internos e fundo dourado #F5C542
affects: [06-06, 06-09, 06-13]

actuals:
  tokens: 16191
  tasks: 3
  commits: 3
plan_head_before: 346bb8828e5a0cc6057591deb844255b9b5c8b36
plan_head_after: c50e90582521e10657f3b70a64ee85073db34ef8
commits: 3

tech-stack:
  added: []
  patterns:
    - "Proveniência de MobileConfig resolvida em OnLoaded via System.Text.Json sem gravação em disco"
    - "GridMetrics compartilhado entre barra 2x5 e grade 10x5 com mínimo tátil ceil(44s)"
    - "Consumo de vãos internos da barra sem selecionar slot nem vazar toque para TouchLayer.World"

key-files:
  created: []
  modified:
    - "Domain/Hud/HudEnums.cs"
    - "Common/Config/MobileConfig.cs"
    - "Domain/Hud/HudLayoutBuilder.cs"
    - "Domain/Editor/LayoutProfile.cs"
    - "Domain/Editor/ProfileLayoutApplier.cs"
    - "Core/HUD/HudRuntimeBridge.cs"
    - "Core/HUD/MobileHudRenderer.cs"
    - "tests/tModMobile.Domain.Tests/HudLayoutBuilderTests.cs"
    - "tests/tModMobile.Domain.Tests/CoordinateMapperTests.cs"

key-decisions:
  - "Manter Horizontal=0 e Vertical=1 intactos; TwoColumns=2 ativado por padrão apenas quando nem config nem tModMobile_layouts.json existem na carga"
  - "Usar JsonProperty(DefaultValueHandling = Include) em MobileConfig.HotbarOrientation para persistir explicitamente a orientação ao salvar qualquer outra preferência"
  - "Tratar vãos internos da hotbar via HudLayoutBuilder.IsHotbarInternalGap retornando TouchLayer.Hud + HudControlId.None, evitando alteração extra no enum HudControlId"

patterns-established:
  - "Seleção de slot da barra e alternância da seta confirmadas somente no Up dentro de HitRect"
  - "Ícone de item pendente protegido com moldura e rótulo curto de até 3 caracteres"

requirements-completed: [HUD-05, INPT-03, EDIT-02, VISL-01, HUD-04]

coverage:
  - id: D1
    description: "HotbarOrientation.TwoColumns (2x5) como padrão exclusivo de instalação nova, preservando Horizontal/Vertical e arquivos legados sem regravação na leitura."
    requirement: HUD-05
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/HudLayoutBuilderTests.cs#ResolveOrientation_DistinguishesFreshInstallFromLegacyAndExplicitChoices"
        status: unknown
    human_judgment: true
    rationale: "dotnet test executa apenas no GitHub Actions (sem .NET SDK local no Android) e seleção de 0/1/8/9 requer validação no RAL."
  - id: D2
    description: "GridMetrics, SlotIndex (50 índices únicos), grupos espelhados de TwoColumns, limitação na área segura e FindConflicts."
    requirement: EDIT-02
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/HudLayoutBuilderTests.cs#ResolutionMarginScaleOrientationMatrix_RespectsTactileMinimumAndSafeArea"
        status: unknown
    human_judgment: true
    rationale: "Suíte xUnit aguarda execução no GitHub Actions após Wave 2."
  - id: D3
    description: "Recolhimento e seleção no Up, consumo de vãos internos, seleção #F5C542, proteção de ícone pendente e round-trip de CoordinateMapper."
    requirement: INPT-03
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/CoordinateMapperTests.cs#NormScreenUiWorld_RoundTripsFourExtremes_WithRenderScaleZoomAndGravity"
        status: unknown
    human_judgment: true
    rationale: "Suíte xUnit aguarda execução no GitHub Actions e validação de gravidade invertida/pilha 9999 no RAL."

duration: 6min
completed: 2026-12-25
status: complete
---

# Phase 06 Plan 04: Barra 2x5, Proveniência e Alvos Táteis Summary

**Barra 2×5 (`TwoColumns`) com `GridMetrics` compartilhado, proveniência de configuração sem escrita na leitura, detecção de conflitos e seleção/recolhimento seguros no `Up`**

## Performance

- **Duration:** 6 min
- **Started:** 2026-12-25T21:48:51Z
- **Completed:** 2026-12-25T21:53:52Z
- **Tasks:** 3
- **Files modified:** 9

## Accomplishments
- Adicionado `HotbarOrientation.TwoColumns = 2` preservando `Horizontal = 0` e `Vertical = 1`, com resolução de proveniência em `MobileConfig.OnLoaded()` (via `System.Text.Json`, somente leitura) e persistência explícita ao salvar preferências (`DefaultValueHandling.Include`).
- Implementados `HudLayoutBuilder.SlotIndex`, `GridMetrics`, `ComputeGridMetrics`, posicionamento espelhado dos dois analógicos e quatro colunas de ações em `TwoColumns`, além de `LayoutProfile.BaseOrientation` opcional e `ProfileLayoutApplier.FindConflicts` com sanitização de valores não finitos e contenção na área segura.
- Movida a seleção de slots da barra e a alternância de recolhimento/expansão para o `Up` dentro de `HitRect`, adicionado consumo de vãos internos (`IsHotbarInternalGap`), destaque `#F5C542` com contorno escuro, fallback de ícone pendente em `MobileHudRenderer` e testes de round-trip em `CoordinateMapperTests`.

## Task Commits

1. **Task 06-04-1: Selecionar o slot inferior esquerdo da barra nova e conservar a base anterior** - `f7bb1cd` (feat)
2. **Task 06-04-2: Acomodar todo o grupo de controles e reservar a grade maior** - `338fb94` (feat)
3. **Task 06-04-3: Recolher a barra e selecionar sem vazar clique** - `c50e905` (feat)

## Files Created/Modified
- `Domain/Hud/HudEnums.cs` - Adicionado `HotbarOrientation.TwoColumns = 2`.
- `Common/Config/MobileConfig.cs` - Rastreamento de proveniência em `OnLoaded()`, `ResolveEffectiveOrientation` e inclusão explícita na serialização.
- `Domain/Hud/HudLayoutBuilder.cs` - `SlotIndex`, `ResolveOrientation`, `GridMetrics`, `ComputeGridMetrics`, layout `TwoColumns`, compactação tátil e `IsHotbarInternalGap`.
- `Domain/Editor/LayoutProfile.cs` - Propriedade opcional `BaseOrientation` (`WhenWritingNull`).
- `Domain/Editor/ProfileLayoutApplier.cs` - Sanitização de não finitos, contenção em `safeArea` e `FindConflicts`.
- `Core/HUD/HudRuntimeBridge.cs` - Resolução da orientação efetiva, seleção/recolhimento no `Up` e consumo de vãos internos da barra.
- `Core/HUD/MobileHudRenderer.cs` - Fundo `#F5C542` com contorno escuro na seleção, rotação da seta para `TwoColumns` e fallback de ícone pendente.
- `tests/tModMobile.Domain.Tests/HudLayoutBuilderTests.cs` - Testes de proveniência, 50 índices únicos, matriz de resoluções/margens/escalas/orientações, conflitos e vãos internos.
- `tests/tModMobile.Domain.Tests/CoordinateMapperTests.cs` - Round-trip dos 4 extremos com `renderscale`, `zoom` e `gravDir = -1`.

## Decisions Made
- Mantidos `Horizontal = 0` e `Vertical = 1` intactos; `TwoColumns` só vira padrão quando nem arquivo de configuração nem `tModMobile_layouts.json` existiam na carga.
- `IsHotbarInternalGap` retorna `TouchLayer.Hud` com `HudControlId.None` em `HudRuntimeBridge.HitTest`, consumindo o toque nos vãos sem alterar `HudControlId`.

## Deviations from Plan
None - plan executed exactly as written.

## Issues Encountered
- `dotnet test` não pôde ser executado localmente porque não há `.NET SDK` instalado neste dispositivo Android (`ENVIRONMENT.md`). Os checks locais (`git diff --check`) passaram em todas as tarefas; a execução da suíte xUnit e do empacotamento `.tmod` fica a cargo do GitHub Actions após a Wave 2, e a verificação visual/tátil no RAL (`SM-A736B`) permanece pendente conforme `06-VALIDATION.md`.

## Next Phase Readiness
- Base `TwoColumns`, `GridMetrics` e `SlotIndex` prontas para uso pelo inventário `10×5` (`06-09`) e validação integrada no dispositivo (`06-13`).

## Self-Check: PASSED
- Todos os 9 arquivos modificados existem no repositório e os commits `f7bb1cd`, `338fb94` e `c50e905` estão presentes em `master`.
- `git diff --check` passou sem erros em todas as tarefas.

---
*Phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou*
*Completed: 2026-12-25*
