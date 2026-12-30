---
phase: 07-mod-ui-polish-window-centering-integrated-layout-editor
plan: 03
subsystem: ui
tags: [layout-editor, icon-picker, lazy-load, modpack-profiles, nine-slice, hud-renderer]
requires:
  - "07-01"
  - "07-02"
provides:
  - "Dedicated full-screen 9-slice Layout Editor with toggleable 8/16/32px visual grid and gold-highlighted center guides"
  - "Compact top bar with profile dropdown (Switch/Create/Duplicate/Rename/Delete/Link to modpack) and grid/snap toggles"
  - "Collapsible side drawer (auto-hidden during drag, flippable left/right) with unified catalog (HUD/Vanilla/Mods), IME search, in-place rebind and full inspector sliders"
  - "Lazy visible-page runtime Icon Picker (Do Mod / Glifos HUD / Vanilla / Sigla+Cor) with <=128px safety filter and suggestion scoring"
  - "Clean custom button sprite rendering (no overlaid text when icon resolves) with optional initials + contrast fallback"
  - "Gameplay filtering of inactive-mod custom buttons via ProfileLayoutApplier.Apply(..., activeMods)"
affects:
  - "Core/Editor/TouchControlsEditorSystem.cs"
  - "Core/HUD/MobileHudRenderer.cs"
  - "Core/HUD/HudRuntimeBridge.cs"
tech-stack:
  added: []
  patterns:
    - "Metadata-only IconEntry indexing with lazy visible-page 6x4 texture loading and Width <= 128 && Height <= 128 guard"
    - "Shared TouchControlsEditorSystem.TryGetAtlasGlyph lookup across Icon Picker and MobileHudRenderer"
    - "Terraria 9-slice HudAtlas.DrawPanel + #1D2544 navy + #F5C542 gold active highlights"
key-files:
  created: []
  modified:
    - Core/Editor/TouchControlsEditorSystem.cs
    - Core/HUD/MobileHudRenderer.cs
    - Core/HUD/HudRuntimeBridge.cs
decisions:
  - "Placed TryGetAtlasGlyph (24 curated HudAtlasMap glyphs) on TouchControlsEditorSystem so Task 2 and Task 3 compile independently with zero duplication"
  - "Enforced Width <= 128 && Height <= 128 in both Icon Picker and MobileHudRenderer with square frame extraction (min(w, h)) for animated vertical sprites"
  - "Auto-selected best matching profile on LoadProfiles() and OnWorldLoad() without writing to disk"
status: complete
actuals:
  tasks: 3
  commits: 3
  plan_head_before: 2fc5745
  plan_head_after: 9f40e3c
completed: 2026-12-27
---

# Phase 07 Plan 03: Integrated Full-Screen Layout Editor & Lazy Icon Picker Summary

**Full-screen Terraria 9-slice Layout Editor with 8/16/32px visual grid, collapsible catalog/inspector drawer, lazy runtime Icon Picker (<=128px), clean sprite rendering with initials+contrast fallback, and inactive-mod filtering.**

## Completed Tasks

| Task | Name | Commit | Files |
| ---- | ---- | ------ | ----- |
| 1 | Refatorar TouchControlsEditorSystem para tela dedicada (grade visual, barra superior, gaveta retrátil e auto-seleção de perfil) | `b9ee6b0` | `Core/Editor/TouchControlsEditorSystem.cs` |
| 2 | Implementar Icon Picker lazy em runtime (Do Mod / Glifos HUD / Jogo Vanilla / Sigla+Cor) | `831acdb` | `Core/Editor/TouchControlsEditorSystem.cs` |
| 3 | Atualizar renderização de botões customizados em MobileHudRenderer e filtro de mod inativo em HudRuntimeBridge | `9f40e3c` | `Core/HUD/MobileHudRenderer.cs`, `Core/HUD/HudRuntimeBridge.cs` |

## Verification Results

- `git diff --check`: PASSED across all 3 tasks (0 whitespace/conflict errors).
- Zero occurrences of `MagicPixel` or `ModPacket` in `Core/`: PASSED.
- Required symbols verified:
  - `GetActiveModNames`, `SelectBestProfileIndex`, `"Mod inativo"` in `Core/Editor/TouchControlsEditorSystem.cs`: PASSED.
  - `Palette12Hex`, `ScoreSuggestion`, `Width <= 128` in `Core/Editor/TouchControlsEditorSystem.cs`: PASSED.
  - `ResolveEffective` in `Core/HUD/MobileHudRenderer.cs`: PASSED.
  - `GetActiveModNames` in `Core/HUD/HudRuntimeBridge.cs`: PASSED.
- Note: `.NET SDK` / `dotnet test` / `.tmod` build runs exclusively in GitHub Actions (`ubuntu-latest`) after push (not run locally on Android dev device per `ENVIRONMENT.md`).

## Deviations from Plan

None - plan executed as written.

## Threat Model Coverage

- **T-07-06 (DoS in Icon Picker):** Mitigated — metadata-only index built on open, lazy loading strictly for visible `6x4` page cells, `Width <= 128 && Height <= 128` filter rejects oversized textures.
- **T-07-07 (DoS in transient state):** Mitigated — `CloseTransientState()` resets `_activeSlider`, `_drawerSearchFocused`, `_profileMenuOpen`, `_rebindMode`, `_iconPickerOpen`, `_iconSearchText`, and texture caches on cancel, apply, or unload.
- **T-07-08 (Tampering in `ModKeybindBridge`):** Mitigated — `ReleaseOwnedKeys()` called on profile switch, apply, cancel, and `Unload()`.
- **T-07-SC (Supply chain):** Mitigated — zero external dependencies added.

## Known Stubs

None.

## Self-Check: PASSED

- All 3 modified files exist on disk.
- Commits `b9ee6b0`, `831acdb`, and `9f40e3c` are ancestors of `HEAD` on `master`.
- Branch remained `master`; no push performed (left to orchestrator).
