---
phase: "07"
slug: "mod-ui-polish-window-centering-integrated-layout-editor"
status: fixes_implemented_pending_device_retest
date: "2026-12-29"
device: "SM-A736B (2400x1080, RALauncher)"
build_sha: "28b57db"
---

# Phase 07 — UAT Feedback & Resoluções (`SM-A736B`)

> Feedback coletado em 2026-12-29 sobre o build `28b57db`. Decisões confirmadas pelo usuário e implementadas para novo teste no aparelho.

## Decisões Confirmadas pelo Usuário
1. **Logo em modais:** o logo fica atrás do modal (modal não tem relação com a tela da logo).
2. **Hotbar:** **Vertical 2×5** (`1,2,3,4,5` na coluna esquerda e `6,7,8,9,0` na coluna direita, de cima para baixo) ou **Horizontal 1×10**, com troca de canto movendo a **hotbar inteira** como bloco único.
3. **Configurações no Editor:** incluir todas as opções do `ModConfig` que fazem sentido no Editor (fixar analógico, formato/canto da hotbar, mira, ataque automático, gancho, swipes, escala, opacidade, margens seguras, tempo de segurar UI, botões de zoom, cursor virtual e diagnóstico).
4. **Toque direto em mobília/NPC:**
   - **Martelos e paredes:** nunca interagem por toque.
   - **Ferramentas (picareta/machado) e blocos:** interagem por toque apenas na mira `+` (`PrecisionTile`).
   - **Qualquer outro contexto (armas, consumíveis, mão vazia etc.):** interagem em qualquer mira.
5. **Automação via `phone`:** script `scripts/phone_test.py` criado para automatizar abertura do RAL → Terraria (superior esquerdo) → Abrir (baixo) → Jogar (superior direito) → aguardar 30s → validar menu inicial e capturar telas.

## Correções Implementadas
- **UI Responsiva Universal (`NativeUiAdaptationDomain.cs`, `NativeUiAdaptationSystem.cs`):**
  - `AlwaysAdaptStateNames` expandido (`UIWorkshopHub`, `UIAchievementsMenu`, `UIManageMods`, `UIModBrowser`, `UIModSources`, `UIModPacks`, `UIResourcePacks`, `UIInfoMessage`, `UIErrorMessage`).
  - `IsCenteredModalCandidate` aceita modais centralizados horizontalmente mesmo com `VAlign = 0` e altura fixa (corrige `UIWorkshopHub`).
  - `UiViewportFitMath.ComputeFitScale` mede o bounding box recursivo completo do `UIState` e reduz proporcionalmente a `UIScale` (`_activeFitUiScale`) sem cortar rodapé ou achatar filhos.
  - `UiSiblingOverlapMath.ResolveHorizontalRow` detecta e separa irmãos sobrepostos na mesma faixa horizontal (corrige `Voltar` vs `Limpar Conquistas` e `"Digite p/ pesquisar"` vs `X`).
  - Clamp automático para UIs flutuantes não-modais e centralização real de `Alterar o Tema do Menu` no rodapé da tela inicial.
- **Hotbar 2×5 / Cantos (`HudEnums.cs`, `LayoutProfile.cs`, `HudLayoutBuilder.cs`, `MobileHudRenderer.cs`, `TouchControlsEditorSystem.cs`):**
  - `SlotIndex` alterado para `1..5` (col. esq.) e `6..0` (col. dir.) de cima para baixo.
  - Adicionado `HotbarCorner` e `HudControlId.HotbarGroup` para arraste/troca de canto em bloco único.
- **Configurações Rápidas no Editor (`TouchControlsEditorSystem.cs`):**
  - Novo modal `Config` em 2 páginas com snapshot/restore no **Cancelar** e persistência via `ConfigManager.Save` no **Salvar**.
- **Toque Direto em Mobílias e NPCs (`ItemUseClassifier.cs`, `HudRuntimeBridge.cs`):**
  - `WorldTapInteractionPolicy.CanTapInteractWorld` + `TryFindWorldInteractTarget` / `IsInteractiveTile` (inclui `ModTile` com `RightClick` sobrescrito via cache).
- **Automação `phone` (`scripts/phone_test.py`):**
  - Subcomandos `launch`, `smoke`, `tap`, `shot`, `logs`.
