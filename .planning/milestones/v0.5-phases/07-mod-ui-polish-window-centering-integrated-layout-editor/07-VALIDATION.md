---
phase: "07"
slug: "mod-ui-polish-window-centering-integrated-layout-editor"
status: complete
nyquist_compliant: true
wave_0_complete: true
created: "2026-12-27"
---

# Phase 07 — Validation Strategy

> Per-phase validation contract for feedback sampling during execution.
> **Nota de ambiente:** `.NET SDK` não está instalado localmente (`ENVIRONMENT.md`). Todos os comandos `dotnet test` e `dotnet tModLoader.dll -build` executam exclusivamente no GitHub Actions (`ubuntu-latest`) após push na branch `master`.

---

## Test Infrastructure

| Property | Value |
|----------|-------|
| **Framework** | xUnit `2.9.3` (`Microsoft.NET.Test.Sdk` `18.13.0`) |
| **Config file** | `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` (`net8.0`) |
| **Quick run command** | `gh run watch --exit-status` (após push) / `git diff --check` local |
| **Full suite command** | `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj -c Release --verbosity normal` (CI) |
| **Estimated runtime** | ~60-120 seconds (CI) |

---

## Sampling Rate

- **After every task commit:** Verificação estática local (`git diff --check`, checagens de higiene/invariantes)
- **After every plan wave:** Push para `origin/master` e validação completa no GitHub Actions (`dotnet test` + build `.tmod`)
- **Before `$gsd-verify-work`:** CI verde no último SHA e `.tmod` implantado em `/sdcard/RALauncher/Terraria/tModLoader/Mods/`
- **Max feedback latency:** 180 seconds

---

## Per-Task Verification Map

| Task ID | Plan | Wave | Requirement | Threat Ref | Secure Behavior | Test Type | Automated Command | File Exists | Status |
|---------|------|------|-------------|------------|-----------------|-----------|-------------------|-------------|--------|
| 07-01-01 | 01 | 1 | D-03 (`BUG-20`) | T-07-01 | Preserva painéis ancorados em cantos/laterais | unit | `ModUiDomainTests.cs` (CI `52048644928`) | ✅ | ✅ green |
| 07-01-02 | 01 | 1 | D-01, D-04, D-05 | T-07-02 | Sem `MagicPixel`/`ModPacket`; `side = Client` | CI build | `.github/workflows/build.yml` (CI `52048644928`) | ✅ | ✅ green |
| 07-02-01 | 02 | 1 | D-10..D-13 | T-07-03, T-07-05 | Migração retrocompatível sem perda de perfis/botões | unit | `LayoutProfileStoreTests.cs` + `ProfileMatcherTests.cs` (CI `52048644928`) | ✅ | ✅ green |
| 07-02-02 | 02 | 1 | D-14..D-16 | T-07-04 | Chaves estáveis, lazy loading e fallback seguro | unit | `CustomIconKeyTests.cs` (CI `52048644928`) | ✅ | ✅ green |
| 07-03-01 | 03 | 2 | D-06..D-09, D-17 | T-07-06..T-07-08 | Canvas com grade, gaveta retrátil, catálogo/rebind | unit + CI build | `EditorSessionStateTests.cs` + CI `52048644928` | ✅ | ✅ green |

*Status: ⬜ pending · ✅ green · ❌ red · ⚠️ flaky*

---

## Wave 0 Requirements

- [x] `tests/tModMobile.Domain.Tests/ProfileMatcherTests.cs` — match exato, subconjunto máximo, empate, mod extra de QoL e fallback global (`D-10`, `D-11`).
- [x] `tests/tModMobile.Domain.Tests/CustomIconKeyTests.cs` — parse/format de `CustomIconKey`, fallback `VanillaIconId`, sigla opcional (só sem ícone) e contraste da paleta de 12 cores (`D-14`, `D-15`, `D-16`).

---

## Manual-Only Verifications

| Behavior | Requirement | Why Manual | Test Instructions |
|----------|-------------|------------|-------------------|
| Centralização visual exata em `2400x1080` | D-03 (`BUG-20`) | Requer renderização real no aparelho | Abrir `UIWorldSelect`, `UICharacterSelect`, `UIModConfig`, `UIModConfigList` e `ConfigurationState` no RALauncher |
| Barra auxiliar PC 9-slice recolhível + botão Editor | D-04, D-05 | Interação real por toque | Testar recolher/expandir, modificadores dourados e abertura do Editor dentro do mundo |
| Editor fullscreen com grade, gaveta retrátil e picker | D-06..D-09, D-14..D-17 | Visual/RAM no `SM-A736B` | Arrastar controles com grade `8/16/32`, buscar keybinds com teclado virtual, testar picker lazy com sprites de mod |
| Auto-seleção de perfil e botões de mod inativo | D-10..D-13 | Requer restart com mods diferentes | Desativar/reativar mod e confirmar preservação no JSON e aviso `"Mod inativo"` no editor |

---

## Validation Sign-Off

- [x] All tasks have `<automated>` verify or Wave 0 dependencies (via GitHub Actions CI + static checks)
- [x] Sampling continuity: no 3 consecutive tasks without automated verify
- [x] Wave 0 covers all MISSING references
- [x] No watch-mode flags
- [x] Feedback latency < 180s
- [x] `nyquist_compliant: true` set in frontmatter

**Approval:** automated complete (pending SM-A736B UAT)
