---
phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou
plan: "01"
subsystem: ui-atlas-ci
tags: [hud-atlas, nine-slice, diagnostic-overlay, ci-build, client-package]

requires:
  - phase: 02-terraria-mobile-1-4-4-gameplay-hud-authorial-pixel-art-atlas
    provides: "Base MobileHudAtlas.png generator and HudAtlasMap"
provides:
  - "HudAtlas.DrawPanel, DrawLabel, DrawGlyph and HudAtlasMap.ComputeNineSlice"
  - "Expanded 64-sprite MobileHudAtlas.png (Panel, Backpack, Pause, Chat, UseItem, Star, Cursor, Tabs, Actions, HoldRing) with check_atlas()"
  - "Passive DiagnosticOverlaySystem using WhitePixel + 9-slice Panel with safe-area wrapping/clipping"
  - "Git/buildIgnore exclusion for .codex-attachments/ and CI .tmod entry inspection"
affects: [06-02, 06-03, 06-04, 06-05, 06-06, 06-07, 06-08, 06-09, 06-10, 06-11, 06-12, 06-13]

actuals:
  tokens: 14338
  tasks: 3
  commits: 3
commits: 3
plan_head_before: c171dedab59a6fcece71f67c8f1f8d68bab01b04
plan_head_after: d5f8123ec694f78e8a8541f9feb51ab882a9101b

tech-stack:
  added: []
  patterns:
    - "9-slice panel rendering via HudAtlasMap.ComputeNineSlice and HudAtlas.DrawPanel"
    - "Deterministic PNG + C# HudAtlasMap verification via scripts/generate_hud_atlas.py:check_atlas()"
    - "Pre-upload .tmod binary entry inspection in GitHub Actions"

key-files:
  created: []
  modified:
    - "Core/Debug/DiagnosticOverlaySystem.cs"
    - "Core/Assets/HudAtlas.cs"
    - "Domain/Hud/HudAtlasMap.cs"
    - "tests/tModMobile.Domain.Tests/HudLayoutBuilderTests.cs"
    - "scripts/generate_hud_atlas.py"
    - "Assets/Textures/MobileHudAtlas.png"
    - ".gitignore"
    - "build.txt"
    - ".github/workflows/build.yml"

key-decisions:
  - "Kept MobileHudAtlas.png at 256x256 by packing Panel (24x24) and 20 new 16x16 glyphs into unused gutters while preserving >=2px transparent separation"
  - "Reused CooldownRadial_0..7 for HudAtlasMap.HoldRing to avoid duplicate radial frames"
  - "Removed interactive HudClaimTestRect box from DiagnosticOverlaySystem so diagnostic overlay is strictly passive"

patterns-established:
  - "HudAtlas.DrawPanel uses HudAtlasMap.Panel (sourceBorder=6) with PointClamp integer coordinates"
  - "HudAtlas.DrawLabel supports 400 shadow and 600 4-direction outline on MouseText"

requirements-completed: [VISL-01, INPT-05, BUILD-01, BUILD-02]

coverage:
  - id: D1
    description: "DiagnosticOverlaySystem passive 9-slice panel with WhitePixel, MouseText 16s/1.5, wrapping/clipping, and finger deduplication"
    requirement: "INPT-05"
    verification:
      - kind: unit
        ref: "tests/tModMobile.Domain.Tests/HudLayoutBuilderTests.cs#ComputeNineSlice_PreservesCornerThickness_AndStretchesCenterBand"
        status: unknown
    human_judgment: true
    rationale: "Local device has no .NET SDK (dotnet test runs in CI) and visual/touch passivity requires RAL SM-A736B verification"
  - id: D2
    description: "Expanded 64-sprite MobileHudAtlas.png with Panel, glyphs, Tabs, Actions, HoldRing, and check_atlas() verification"
    requirement: "VISL-01"
    verification:
      - kind: other
        ref: "python3 -B -c 'import scripts.generate_hud_atlas as a; a._assert_atlas_invariants(a._build_atlas_pixels()); a.check_atlas()'"
        status: pass
    human_judgment: false
  - id: D3
    description: "Excluded .codex-attachments/ from Git and .tmod buildIgnore, and added CI test-class + .tmod entry inspection"
    requirement: "BUILD-01"
    verification:
      - kind: other
        ref: "git check-ignore -q --no-index .codex-attachments/ensaio/imagem.png"
        status: pass
    human_judgment: true
    rationale: "GitHub Actions ubuntu-latest dotnet test, .tmod build, and entry inspection execute after push"

duration: 4min
completed: 2026-12-25
status: complete
---

# Phase 06 Plan 01: Atlas Autoral, Diagnóstico Passivo e Higiene do Pacote Summary

**Atlas autoral expandido para 64 recortes em 256×256 com verificação `check_atlas`, painel em nove partes (`DrawPanel` / `DrawLabel`), diagnóstico passivo sem `MagicPixel` e bloqueio de artefatos privados no Git e `.tmod`.**

## Performance

- **Duration:** 4 min
- **Started:** 2026-12-25T21:28:47Z
- **Completed:** 2026-12-25T21:32:49Z
- **Tasks:** 3
- **Files modified:** 9

## Accomplishments
- Implementado `HudAtlasMap.ComputeNineSlice`, `HudAtlas.DrawPanel`, `HudAtlas.DrawLabel` e `HudAtlas.DrawGlyph`; `DiagnosticOverlaySystem` agora usa `WhitePixel` do atlas, fundo `#1D2544` a 94%, tinta `#F2F6FC`, texto `16s` em linhas `1.5`, quebra/recorte na área segura, deduplicação por dedo e zero captura de toque (`HudClaimTestRect = default`).
- Expandido `scripts/generate_hud_atlas.py`, `Assets/Textures/MobileHudAtlas.png` e `Domain/Hud/HudAtlasMap.cs` de 43 para 64 recortes em 256×256 (`Panel`, `Backpack`, `Pause`, `Chat`, `UseItem`, `Star`, `Cursor`, `Tab*`, `Action*`, `HoldRing`), com `check_atlas()` validando dimensões, pixels RGBA e `HudAtlasMap.cs`.
- Bloqueado `.codex-attachments/` no `.gitignore` e `.codex-attachments/*` no `build.txt`; atualizado `.github/workflows/build.yml` para exigir casos por classe em `dotnet test`, proibir `MagicPixel` em todo código de entrega, rodar `check_atlas()` e inspecionar o índice binário do `.tmod` antes do upload.

## Task Commits

Each task was committed atomically on `master`:

1. **Task 06-01-1: Mostrar um dedo no diagnóstico sobre painel em nove partes** - `7a508b1` (feat)
2. **Task 06-01-2: Disponibilizar glifos originais e a moldura dos painéis** - `56002f6` (feat)
3. **Task 06-01-3: Bloquear artefatos privados e publicar o cliente testado** - `d5f8123` (chore)

## Files Created/Modified
- `Core/Debug/DiagnosticOverlaySystem.cs` - Diagnóstico passivo com `WhitePixel`, `DrawPanel`, `DrawLabel`, quebra/recorte e deduplicação por dedo
- `Core/Assets/HudAtlas.cs` - `DrawPanel`, `DrawLabel` (400 sombra / 600 contorno 4 direções) e `DrawGlyph`
- `Domain/Hud/HudAtlasMap.cs` - `NineSlicePatch`, `ComputeNineSlice`, e os 64 recortes (`Panel`, `Tabs`, `Actions`, `HoldRing`, etc.)
- `tests/tModMobile.Domain.Tests/HudLayoutBuilderTests.cs` - Testes de 9-slice (`ComputeNineSlice`) e invariantes dos 64 recortes
- `scripts/generate_hud_atlas.py` - Geração dos 64 recortes, `read_png_rgba` e `check_atlas()`
- `Assets/Textures/MobileHudAtlas.png` - Atlas RGBA8 256×256 regenerado
- `.gitignore` - Exclusão de `.codex-attachments/`
- `build.txt` - Exclusão de `.codex-attachments/*` no `buildIgnore`
- `.github/workflows/build.yml` - Verificação por classe de teste, `MagicPixel` global, `check_atlas()` e inspeção de entradas do `.tmod`

## Decisions Made
- Mantido o atlas em 256×256 aproveitando faixas livres com separação transparente >= 2 px e reutilizando `CooldownRadial_0..7` para `HoldRing`.
- Removida a caixa interativa `HudClaimTestRect` do `DiagnosticOverlaySystem` para garantir passividade estrita (U13 / INPT-05).

## Deviations from Plan
None - plan executed exactly as written.

## Issues Encountered
- `dotnet test`, build `.tmod` no GitHub Actions e teste ao vivo no RAL (`SM-A736B`) não foram executados localmente por restrição do ambiente (`ENVIRONMENT.md` proíbe `.NET SDK` local); ficam pendentes da execução de CI após push da Wave 1 e verificação no aparelho.

## User Setup Required
None - no external service configuration required.

## Next Phase Readiness
- Atlas 9-slice (`HudAtlas.DrawPanel`, `DrawLabel`, `DrawGlyph`) e novos glifos prontos para consumo pelos planos `06-02`..`06-12`.
- Pendente: rodar `dotnet test` + build `.tmod` no GitHub Actions após push da Wave 1 e validar visualmente no RAL (`SM-A736B`).

## Self-Check: PASSED
- All 9 modified files verified on disk.
- Commits `7a508b1`, `56002f6`, `d5f8123` verified on `master`.
- Local checks passed: `git diff --check`, `python3 -B -c '... check_atlas()'`, `git check-ignore -q --no-index .codex-attachments/ensaio/imagem.png`, zero `MagicPixel` in `Common/`, `Core/`, `Domain/`, `tModMobile.cs`.

---
*Phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou*
*Completed: 2026-12-25*
