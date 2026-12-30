---
phase: "06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou"
plan: "13"
subsystem: "ci-deployment-and-validation"
tags: ["ci", "github-actions", "tmod", "ral", "validation", "uat"]
requires: ["06-11", "06-12"]
provides: ["verified-client-tmod-artifact", "deployed-ral-mod", "execution-validation-ledger"]
affects: ["06-VALIDATION.md", "06-VERIFICATION.md"]
tech-stack:
  added: []
  patterns: ["ci-sha-provenance", "non-destructive-manual-uat-handoff"]
key-files:
  created:
    - ".planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-13-SUMMARY.md"
  modified:
    - ".planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-VALIDATION.md"
key-decisions:
  - "Corrigidos 4 testes unitários legados e ativado set -o pipefail no workflow de CI para garantir 186/186 casos aprovados antes da implantação."
  - "Implantado o artefato .tmod do RUN_ID 51862937886 (SHA c3c28c22b15b7fd39763575d60c6ed3b168533e4) no RAL sem executar toques automatizados no aparelho, atendendo à instrução explícita do usuário."
patterns-established:
  - "Separação explícita entre prova automatizada de CI e UAT manual do usuário em 06-VALIDATION.md."
requirements-completed: [BUILD-01, BUILD-02]
duration: "6 min"
completed: "2026-12-25"
---

# Phase 06 Plan 13: CI Artifact Provenance, RAL Deployment & Validation Ledger Summary

**Pacote cliente compilado e testado (`186/186` xUnit) no SHA `c3c28c22b15b7fd39763575d60c6ed3b168533e4` implantado no RAL (`tModMobile.tmod`), com trilha de UAT manual aberta ao usuário.**

## Performance

- **Duration:** 6 min
- **Tasks:** 2/2 (implantação e registro de validação sem toques automatizados no dispositivo)
- **Files modified:** `06-VALIDATION.md` (mais `c3c28c2` com correção de 4 testes e `set -o pipefail` na CI)

## Accomplishments

- **Proveniência e integridade da CI (`51862937886`):** Confirmado `headSha = c3c28c22b15b7fd39763575d60c6ed3b168533e4` e `conclusion = success`, com `186/186` testes aprovados nas 14 classes de domínio, `check_atlas` válido, `side = Client`, zero `ModPacket`/`MagicPixel` e `.tmod` com `42` entradas (`339797` bytes).
- **Implantação limpa no RAL:** Baixado `tmod-mobile-v2026.10.3.1` em diretório temporário isolado, verificado SHA256 `d41cd323e0e0753b5a871c784106ce33010a26c04f65639ca40d39d78b0e8895`, substituído apenas `/sdcard/RALauncher/Terraria/tModLoader/Mods/tModMobile.tmod` e removido o diretório temporário.
- **Registro honesto em `06-VALIDATION.md`:** Documentados os resultados automatizados de CI e marcadas as superfícies ao vivo (`F1`–`F6`, `V1`–`V9`, `U1`–`U13`, servidor privado) como pendentes para teste manual pelo próprio usuário no `SM-A736B`, sem mídia ou dados pessoais.

## Task Commits

1. **Pre-06-13 CI Fix:** `c3c28c2` (`fix(06): align 4 domain test assertions and enable pipefail in CI`)
2. **06-13-1 & 06-13-2:** Registrados em `06-VALIDATION.md` e `06-13-SUMMARY.md`

## Deviations from Plan

- **Diretriz explícita do usuário:** O usuário solicitou *"não teste por conta propria, isso é comigo pois pode ser que toques via comando cause erro"*. Portanto, nenhuma execução de `phone "input tap"`, `uiautomator` ou abertura automática do RALauncher foi realizada pelo agente; os itens de dispositivo ficaram registrados honestamente como pendentes de UAT manual.
- **Correção prévia de CI (`c3c28c2`):** Durante a inspeção do log da Wave 6 (`51861451098`), foram detectados 4 testes falhos mascarados pela ausência de `set -o pipefail` no pipe `dotnet test | tee`. Todos os 4 testes foram alinhados e `set -o pipefail` foi ativado em `.github/workflows/build.yml`, gerando a build limpa `51862937886` (`186/186` aprovados).

## Next Phase Readiness

- O pacote `tModMobile.tmod` está implantado no RAL e pronto para a bateria de testes manuais do usuário no `SM-A736B`.

## Self-Check: PASSED

- `git diff --check` limpo em `06-VALIDATION.md` e `06-13-SUMMARY.md`.
- SHA256 do artefato em `/sdcard/RALauncher/Terraria/tModLoader/Mods/tModMobile.tmod` idêntico ao artefato da execução `51862937886`.
