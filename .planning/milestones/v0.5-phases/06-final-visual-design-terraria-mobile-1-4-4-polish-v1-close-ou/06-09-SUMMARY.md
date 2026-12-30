---
phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou
plan: "09"
subsystem: editor-persistence
tags: [editor, profiles, atomic-save, ime, tdd, xunit]

requires:
  - phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou
    provides: UniversalModUiSystem.SetTextOwner (06-05), MobileConfig provenance (06-06)
provides:
  - EditorSessionState.WorkingProfiles e ActiveIndex com rascunho transacional da coleção inteira
  - LayoutProfileStore.TryLoad, TryDeserialize, CanSafelyOverwrite e TrySave com gravação atômica
  - TouchControlsEditorSystem.TryCommitProfiles com proteção de leitura ilegível, modal de restauração e renomeação via SetTextOwner
affects: [06-11, 06-13, verification, ral-uat]

actuals:
  tokens: 10957
  tasks: 2
  commits: 2
plan_head_before: 1c4edc600a788e83f80e41e1c211868f18e5d964
plan_head_after: 549248f44a35793465c31fb58e92002cb370e7c0

tech-stack:
  added: []
  patterns:
    - "Deep-cloned LayoutProfileCollection draft in EditorSessionState with PeekWorkingCollection + CompleteApply"
    - "Same-directory unique temp file + read-back TryDeserialize validation + File.Move atomic replace in LayoutProfileStore.TrySave"
    - "Unreadable-file write lock (_hasProtectedReadError) preventing CycleActiveProfile or ApplyEditor from overwriting corrupt files"

key-files:
  created: []
  modified:
    - Domain/Editor/LayoutProfile.cs
    - Domain/Editor/EditorSessionState.cs
    - Core/Editor/TouchControlsEditorSystem.cs
    - tests/tModMobile.Domain.Tests/EditorSessionStateTests.cs
    - tests/tModMobile.Domain.Tests/LayoutProfileStoreTests.cs

key-decisions:
  - "EditorSessionState mantém WorkingProfiles (cópia profunda da coleção) e ActiveIndex, preservando Open(LayoutProfile) para compatibilidade com testes existentes."
  - "LayoutProfileStore.TrySave grava em arquivo temporário único no mesmo diretório, valida via TryDeserialize e substitui atomicamente com File.Move(..., overwrite: true)."
  - "Falha de leitura (Empty, InvalidJson, EmptyCollection, IoError) ativa _hasProtectedReadError sem gravar automaticamente, bloqueando TryCommitProfiles e CycleActiveProfile."

patterns-established:
  - "TryCommitProfiles como ponto único de validação e persistência atômica de perfis de toque."

requirements-completed: [EDIT-01, EDIT-02, HUD-05, MODU-04]

coverage:
  - id: D1
    description: "Edição transacional da coleção inteira (criar, renomear via IME SetTextOwner, alternar, restaurar com confirmação e cancelar sem alterar o ativo)."
    requirement: EDIT-01
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/EditorSessionStateTests.cs#CreateRenameSwitchResetAndCancel_LeavesOriginalCollectionUnchanged"
        status: unknown
    human_judgment: true
    rationale: "Fluxo completo de UI no editor e suíte xUnit ainda dependem de execução no GitHub Actions e validação tátil no RALauncher."
  - id: D2
    description: "Persistência atômica com TryLoad/TrySave/TryCommitProfiles, proteção de arquivo ilegível, idempotência em Aplicar e limpeza de dedos/teclas em CycleActiveProfile."
    requirement: EDIT-02
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/LayoutProfileStoreTests.cs#TrySave_WhenAtomicReplaceFails_PreservesOriginalFileAndCleansTempFile"
        status: unknown
    human_judgment: true
    rationale: "dotnet test não executado localmente (sem .NET SDK no ambiente Android proot); aguardando GitHub Actions."

duration: 4min
completed: 2026-12-25
status: complete
---

# Phase 06 Plan 09: Edição Transacional e Persistência Atômica de Perfis Summary

**Coleção inteira em rascunho no `EditorSessionState`, renomeação via `SetTextOwner`, confirmação de restauração e persistência atômica em `LayoutProfileStore.TrySave` com proteção contra sobrescrita de arquivo ilegível.**

## Performance

- **Duration:** 4 min
- **Started:** 2026-12-25T22:22:49Z
- **Completed:** 2026-12-25T22:26:28Z
- **Tasks:** 2
- **Files modified:** 5

## Accomplishments
- `EditorSessionState` passou a manter `WorkingProfiles` (cópia profunda de `LayoutProfileCollection`) e `ActiveIndex`, com `WorkingCopy` apontando para o perfil ativo do rascunho, `PeekWorkingCollection`/`CompleteApply` para fechar o editor somente após gravação válida, e acumulador de arrasto/nudge antes do `Snap` com empate para o par (`MidpointRounding.ToEven`).
- `TouchControlsEditorSystem` passou a encaminhar `<`, `>`, `+New` e renomeação via `UniversalModUiSystem.SetTextOwner` (`editor:profile_name`) para o rascunho da sessão, exibindo modal de confirmação `"Restaurar os controles deste perfil?"` (`"Restaurar controles"` / `"Manter controles"`).
- `LayoutProfileStore` ganhou `TryLoad`, `TryDeserialize`, `CanSafelyOverwrite` e `TrySave` (temporário único no mesmo diretório, leitura de validação e substituição atômica via `File.Move`), além de `TouchControlsEditorSystem.TryCommitProfiles` que impede sobrescrita sobre arquivo ilegível, mantém a sessão aberta com mensagem de erro em falhas e limpa dedos/teclas em `CycleActiveProfile`.

## Task Commits

1. **Task 1: 06-09-1 — Criar e nomear um perfil pelo editor, depois cancelar** - `b82d622` (feat)
2. **Task 2: 06-09-2 — Aplicar, reabrir e proteger o último arquivo válido** - `549248f` (feat)

## Files Created/Modified
- `Domain/Editor/LayoutProfile.cs` - `LayoutLoadStatus`, `LayoutProfileCollection.Clone`, `TryDeserialize`, `CanSafelyOverwrite`, `TryLoad`, `TrySave` e sanitização de finitos/nulos em `Validate`.
- `Domain/Editor/EditorSessionState.cs` - `WorkingProfiles`, `ActiveIndex`, `PeekWorkingCollection`, `CompleteApply`, operações de perfil no rascunho e acumulação de offsets em `NudgeSelectedControl`.
- `Core/Editor/TouchControlsEditorSystem.cs` - `TryCommitProfiles`, bloqueio `_hasProtectedReadError`, `ApplyEditor` idempotente, renomeação via `SetTextOwner`, modal de confirmação de `Reset` e limpeza de entrada em `CycleActiveProfile`.
- `tests/tModMobile.Domain.Tests/EditorSessionStateTests.cs` - Casos para criação/renomeação/troca/restauração/cancelamento, acúmulo de snap (`E28`), normalização de índice (`E25`) e idempotência/recuperação (`E29`/`E30`).
- `tests/tModMobile.Domain.Tests/LayoutProfileStoreTests.cs` - Casos em pasta temporária isolada para `E25`, `E26`, `E27`, `E28` e `E30` (falha simulada em `atomicReplace`).

## Decisions Made
- Mantido `Open(LayoutProfile)` como sobrecarga em `EditorSessionState` para preservar compatibilidade com os testes unitários existentes enquanto o fluxo principal usa `Open(LayoutProfileCollection)`.
- Adicionado parâmetro opcional `Action<string, string>? atomicReplace = null` em `LayoutProfileStore.TrySave` para permitir testar falha de substituição atômica de forma determinística no xUnit sem depender de permissões de sistema de arquivos.

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered
- `dotnet test` não foi executado localmente porque o dispositivo Android proot não possui `.NET SDK` (conforme `ENVIRONMENT.md`); apenas `git diff --check` foi validado localmente. A suíte xUnit e o empacotamento `.tmod` ficam pendentes de execução no GitHub Actions após a Wave 4.

## Self-Check: PASSED
- Arquivos verificados em disco: `Domain/Editor/LayoutProfile.cs`, `Domain/Editor/EditorSessionState.cs`, `Core/Editor/TouchControlsEditorSystem.cs`, `tests/tModMobile.Domain.Tests/EditorSessionStateTests.cs`, `tests/tModMobile.Domain.Tests/LayoutProfileStoreTests.cs`
- Commits verificados em `master`: `b82d622`, `549248f`
- `git diff --check` entre `1c4edc6` e `549248f` sem erros.

## Next Phase Readiness
- Pronto para `06-11` (integração e fluxo completo do editor) e validação de `dotnet test` no GitHub Actions.

---
*Phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou*
*Completed: 2026-12-25*
