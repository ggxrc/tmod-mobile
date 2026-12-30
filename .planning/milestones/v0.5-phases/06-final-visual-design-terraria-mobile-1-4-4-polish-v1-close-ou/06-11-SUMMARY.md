---
phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou
plan: "11"
subsystem: editor
tags: [editor, preview, modkeybind, profiles, validation, f3, v5]

requires:
  - phase: 06-07
    provides: "HUD 2x5 e acoes espelhadas aplicadas pelo ProfileLayoutApplier"
  - phase: 06-08
    provides: "Navegacao de menus F1-F5 e pausa F2"
  - phase: 06-09
    provides: "Adaptador universal de UI de mods e proprietario de texto IME"
provides:
  - "Painel movel F3/V5 do editor (Simples, Avancado, Personaliz.) no titulo e no jogo"
  - "Previa inferior sem necessidade de Main.LocalPlayer via MobileHudRenderer.DrawPreview"
  - "Arraste acumulado por dedo unico (BeginDrag, UpdateDrag, EndDrag) e deteccao de colisoes"
  - "Acionamento logico de ModKeybind sem tecla fisica atribuida e liberacao segura via ReleaseOwnedKeys"
affects: [06-verification, touch-controls-editor, mod-keybinds]

actuals:
  tokens: 25764
  tasks: 3
  commits: 3
  plan_head_before: 8aae03d4b55f5525b6f537e5520d697157663491
  plan_head_after: aba0ee42119bf07c9980d04c31d08588f12e038f

tech-stack:
  added: []
  patterns:
    - "Previa compartilhada no lote do menu (DiagnosticOverlaySystem.DrawMenuPostfix) e camada em jogo (TouchControlsEditorSystem.ModifyInterfaceLayers)"
    - "Arraste por dedo unico calculado a partir da origem antes do snap na grade"
    - "Disparo ordinal de KeyStatus pelo nome logico do atalho com rastreamento de posse sintetica"

key-files:
  created: []
  modified:
    - Core/Editor/TouchControlsEditorSystem.cs
    - Core/Debug/DiagnosticOverlaySystem.cs
    - Core/HUD/MobileHudRenderer.cs
    - Core/HUD/HudRuntimeBridge.cs
    - Domain/Editor/EditorSessionState.cs
    - Domain/Editor/ProfileLayoutApplier.cs
    - Domain/Editor/LayoutProfile.cs
    - tests/tModMobile.Domain.Tests/EditorSessionStateTests.cs
    - tests/tModMobile.Domain.Tests/LayoutProfileStoreTests.cs

key-decisions:
  - "Previa do editor reutiliza ProfileLayoutApplier.Apply e DrawPreview sem depender de Main.LocalPlayer, compartilhando o lote PointClamp do menu e a camada anterior ao adaptador IME/diagnostico em jogo."
  - "ModKeybindBridge compara chaves ordinais completas (StringComparer.Ordinal) e grava PlayerInput.Triggers.Current.KeyStatus[fullKey] diretamente mesmo quando assigned.Count == 0, preservando teclas fisicas concorrentes em ReleaseOwnedKeys."

patterns-established:
  - "EditorSessionState.BeginDrag/UpdateDrag/EndDrag calcula deslocamento total desde a origem por FingerId unico antes do arredondamento na grade."
  - "ProfileLayoutApplier.HasAnyConflict valida controles embutidos, CycleProfile e CustomButtons antes de ApplyEditor."

requirements-completed: [EDIT-01, EDIT-02, EDIT-03, VISL-01, INPT-02, MODU-04]

coverage:
  - id: D1
    description: "Painel F3/V5 movel (Simples, Avancado, Personaliz.) com previa funcional no titulo (sem jogador) e em jogo, sem injecao de jogabilidade."
    requirement: EDIT-01
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/EditorSessionStateTests.cs#SetTab_ChangesOnlyActiveTab_AndBackLeavesSessionIntact"
        status: unknown
    human_judgment: true
    rationale: "Validacao visual da previa no titulo e em partida no RAL requer execucao no cliente compilado pelo GitHub Actions."
  - id: D2
    description: "Arraste acumulado em grade 16px por dedo unico, cancelamento transacional, barra de propriedades e bloqueio de gravacao em colisao."
    requirement: EDIT-02
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/EditorSessionStateTests.cs#BeginUpdateEndDrag_IsIdempotentOnSamePosition_AccumulatesBeforeGridSnap_AndEnforcesSingleFinger"
        status: unknown
    human_judgment: true
    rationale: "Interacao de toque multi-dedo, movimentacao do painel e persistencia apos reinicio dependem do teste no RAL."
  - id: D3
    description: "Vinculacao de ModKeybind por nome logico ordinal sem tecla fisica, estilo/icone validados e liberacao de pressao sintetica ao sair."
    requirement: EDIT-03
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/LayoutProfileStoreTests.cs#CustomButtonValidation_EnforcesBoundsEncodingPrecisionAndConflicts"
        status: unknown
    human_judgment: true
    rationale: "Execucao da suite dotnet test ocorre no GitHub Actions e prova com mod real de atalhos ocorre no RAL."

duration: 6 min
completed: 2026-12-25
status: complete
---

# Phase 06 Plan 11: Editor F3/V5, Previa e Atalhos Logicos de Mods Summary

**Painel movel F3/V5 com previa sem jogador no titulo e em jogo, arraste por dedo unico com bloqueio de colisoes e disparo ordinal de atalhos de mods sem tecla fisica**

## Performance

- **Duration:** 6 min
- **Started:** 2026-12-25T22:43:28Z
- **Completed:** 2026-12-25T22:49:28Z
- **Tasks:** 3
- **Files modified:** 9

## Accomplishments
- Implementado o painel movel F3/V5 (`Simples`, `Avancado`, `Personaliz.`, `Voltar` e `Mover`/`Mover painel`) com `TouchControlsEditorSystem.DrawEditorContent` e `MobileHudRenderer.DrawPreview` operando inclusive no menu sem `Main.LocalPlayer`.
- Adicionados `EditorSessionState.BeginDrag`, `UpdateDrag` e `EndDrag` com posse por dedo unico, acumulacao desde a origem antes da grade, restauracao transacional no cancelamento e bloqueio de `ApplyEditor` via `ProfileLayoutApplier.HasAnyConflict`.
- Corrigido `ModKeybindBridge` para comparar chaves logicas ordinalmente e acionar `PlayerInput.Triggers.Current.KeyStatus[fullKey]` mesmo sem tecla fisica atribuida, disparando `Tap` no `Up` dentro do alvo, mantendo `Hold` ate soltar e liberando exclusivamente pressões sinteticas em `ReleaseOwnedKeys`.

## Task Commits

Each task was committed atomically on `master`:

1. **Task 1: Abrir a previa pelo ModConfig no titulo e no jogo** - `a072184` (feat)
2. **Task 2: Arrastar, ajustar e restaurar cada tipo de controle** - `16e5aa6` (feat)
3. **Task 3: Vincular um atalho sem tecla fisica e liberar ao encerrar** - `aba0ee4` (feat)

## Files Created/Modified
- `Core/Editor/TouchControlsEditorSystem.cs` - Painel F3/V5, paleta por categoria, edicao de propriedades, bloqueio de colisao e `ModKeybindBridge` com `ReleaseOwnedKeys`.
- `Core/Debug/DiagnosticOverlaySystem.cs` - Chamada de `TouchControlsEditorSystem.DrawEditorContent` no lote do menu antes do adaptador IME/diagnostico.
- `Core/HUD/MobileHudRenderer.cs` - `DrawPreview` sem depender de `Main.LocalPlayer` e `DrawCustomButton` com cor `#RRGGBB`, icone de item validado e estado esmaecido para vinculo ausente.
- `Core/HUD/HudRuntimeBridge.cs` - Disparo de `Tap` no `Up`, `Hold` continuo em `ApplyTick` e liberacao em `Reset` e trocas de contexto.
- `Domain/Editor/EditorSessionState.cs` - `EditorTab`, `SetTab`, `BeginDrag`, `UpdateDrag` e `EndDrag`.
- `Domain/Editor/ProfileLayoutApplier.cs` - Aplicacao de `UseItem`/`Backpack`/`Pause`/`Chat`, alvo minimo 44s e `HasAnyConflict` incluindo `CustomButtons`.
- `Domain/Editor/LayoutProfile.cs` - `NormalizeCustomButton`, `TryParseHexColor`, `IsValidVanillaIconId`, `BuildLogicalKeybindName` e `KeybindMatchesOrdinal`.
- `tests/tModMobile.Domain.Tests/EditorSessionStateTests.cs` - Casos para troca de guia, idempotencia de arraste (`E23`), concorrencia de dedo unico (`E24`) e cancelamento (`T-06-21`).
- `tests/tModMobile.Domain.Tests/LayoutProfileStoreTests.cs` - Casos para limites de icone (`E31`), comparacao ordinal e acentos (`E33`), precisao/nao-finitos (`E34`) e colisao de botoes customizados.

## Decisions Made
- Mantido o acesso ao editor exclusivamente via `MobileConfig.OpenTouchControlsEditor` (03 D-01/D-02).
- `ModKeybindBridge.ReleaseOwnedKeys` verifica se alguma tecla fisica vinculada esta pressionada em `Main.keyState` antes de limpar `Triggers.Current.KeyStatus[fullKey]`, preservando entradas fisicas concorrentes (`T-06-22`).

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered
- Conforme `ENVIRONMENT.md`, nao ha `.NET SDK` instalado no dispositivo Android; apenas `git diff --check` foi executado localmente (exit 0). A execucao de `dotnet test` e compilacao do `.tmod` ficam pendentes para o GitHub Actions apos a Wave 5, e a verificacao visual/funcional ao vivo no RAL (`SM-A736B`) permanece pendente.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness
- Pronto para `dotnet test` e build `.tmod` no GitHub Actions ao final da Wave 5, seguido pelos testes reais F3/V5 e de atalho de mod no RAL.

## Self-Check: PASSED
- Arquivos modificados existem no working tree.
- Commits `a072184`, `16e5aa6` e `aba0ee4` presentes em `master`.
- `git diff --check` passou com exit 0.

---
*Phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou*
*Completed: 2026-12-25*
