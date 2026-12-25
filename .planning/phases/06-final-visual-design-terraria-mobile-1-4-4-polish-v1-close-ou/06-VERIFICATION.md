---
phase: 06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou
verified: 2026-12-25T23:25:00Z
status: human_needed
score: 4/5 must-haves verified
covered_files:
  - .github/workflows/build.yml
  - .gitignore
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-01-PLAN.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-01-SUMMARY.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-02-PLAN.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-02-SUMMARY.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-03-PLAN.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-03-SUMMARY.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-04-PLAN.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-04-SUMMARY.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-05-PLAN.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-05-SUMMARY.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-06-PLAN.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-06-SUMMARY.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-07-PLAN.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-07-SUMMARY.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-08-PLAN.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-08-SUMMARY.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-09-PLAN.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-09-SUMMARY.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-10-PLAN.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-10-SUMMARY.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-11-PLAN.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-11-SUMMARY.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-12-PLAN.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-12-SUMMARY.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-13-PLAN.md
  - .planning/phases/06-final-visual-design-terraria-mobile-1-4-4-polish-v1-close-ou/06-13-SUMMARY.md
  - Assets/Textures/MobileHudAtlas.png
  - Common/Config/MobileConfig.cs
  - Core/Assets/HudAtlas.cs
  - Core/Debug/DiagnosticOverlaySystem.cs
  - Core/Editor/TouchControlsEditorSystem.cs
  - Core/HUD/HudRuntimeBridge.cs
  - Core/HUD/MobileHudRenderer.cs
  - Core/HUD/MobileHudSystem.cs
  - Core/Input/InputInjector.cs
  - Core/Input/MobileControlPlayer.cs
  - Core/ModUi/UniversalModUiSystem.cs
  - Core/Screens/MobileInventorySystem.cs
  - Core/Screens/MobileMainMenuSystem.cs
  - Core/Touch/InputModeManager.cs
  - Core/Touch/SdlTouchBridge.cs
  - Core/Touch/TouchEngineSystem.cs
  - Domain/Editor/EditorSessionState.cs
  - Domain/Editor/LayoutProfile.cs
  - Domain/Editor/ProfileLayoutApplier.cs
  - Domain/Hud/HudAtlasMap.cs
  - Domain/Hud/HudEnums.cs
  - Domain/Hud/HudLayoutBuilder.cs
  - Domain/Hud/HudVisibilityPolicy.cs
  - Domain/Hud/ItemUseClassifier.cs
  - Domain/Input/FingerRouter.cs
  - Domain/Input/GestureRecognizer.cs
  - Domain/Input/InputModePolicy.cs
  - Domain/Input/RawTouchEvent.cs
  - Domain/Input/WorldClickGate.cs
  - Domain/ModUi/ModUiDomain.cs
  - Domain/Screens/MobileScreensDomain.cs
  - build.txt
  - scripts/generate_hud_atlas.py
  - tests/tModMobile.Domain.Tests/CoordinateMapperTests.cs
  - tests/tModMobile.Domain.Tests/EditorSessionStateTests.cs
  - tests/tModMobile.Domain.Tests/FingerRouterTests.cs
  - tests/tModMobile.Domain.Tests/GestureRecognizerTests.cs
  - tests/tModMobile.Domain.Tests/HudLayoutBuilderTests.cs
  - tests/tModMobile.Domain.Tests/HudVisibilityPolicyTests.cs
  - tests/tModMobile.Domain.Tests/InputModePolicyTests.cs
  - tests/tModMobile.Domain.Tests/ItemUseClassifierTests.cs
  - tests/tModMobile.Domain.Tests/LayoutProfileStoreTests.cs
  - tests/tModMobile.Domain.Tests/MobileScreensDomainTests.cs
  - tests/tModMobile.Domain.Tests/ModUiDomainTests.cs
covered_digest: "v4:sha256:5d88a601fd50d542629d2eb5f1a209e4218fd77b80de5e81a0c91ce0ad90d579"
behavior_unverified: 1
overrides_applied: 0
behavior_unverified_items:
  - truth: "O atlas autoral, a área segura, a entrada de proprietário único e o pacote exclusivamente cliente passam nas verificações automatizadas da CI e nas verificações visuais e funcionais no SM-A736B."
    test: "Executar o roteiro manual no SM-A736B (RALauncher com overlay externo desligado) usando o tModMobile.tmod implantado (SHA c3c28c22b15b7fd39763575d60c6ed3b168533e4)."
    expected: "Todas as superfícies (menus F1/F2/F4/F5/V4/V6, gameplay HUD F6/V1/V7/V8, editor F3/V5, inventário/crafting/baús/loja V2/V3, Mod UI/IME/cursor V9 e entrada em servidor privado) funcionam sem bloqueios ou sobreposições visuais."
    why_human: "O usuário solicitou explicitamente conduzir os testes ao vivo no SM-A736B manualmente; automação de toque via comando pode causar erros no aparelho."
human_verification:
  - test: "Menus e Navegação (F1, F2, F4, F5, V4, V6 · SCRN-04, MODU-03, VISL-01)"
    expected: "Fluxo Título → Seleção → Criação descartável → Geração/Carga → Pausa → Ajustes → Voltar sem telas duplicadas, sem alvos desalinhados e preservando tema do tML, Mods e Configs."
    why_human: "Requer renderização real no SM-A736B (2400x1080) e toque físico no RALauncher."
  - test: "Gameplay HUD e Entrada Multi-Touch (F6, V1, V7, V8 · HUD-01..07, INPT-01..04)"
    expected: "Mover sozinho nunca dispara ataque residual; mira + uso simultâneos funcionam; hotbar padrão 2×5 (e perfis legados intactos); pinça de zoom independente no mundo e no mapa."
    why_human: "Validação de simultaneidade real de dedos, resposta do SDL_FINGER* e estética pixel-art em tela."
  - test: "Editor de Controles e Atalhos de Mods (F3, V5 · EDIT-01..03)"
    expected: "Prévia via ModConfig no título e no jogo, arraste curto, ajuste de opacidade, Cancelar sem persistir, Aplicar/Reiniciar persistindo 4+ perfis e acionamento de ModKeybind em Tap/Hold."
    why_human: "Requer interação visual de arraste no editor e verificação de persistência entre sessões no aparelho."
  - test: "Inventário 10×5, Crafting, Baús e Loja (V2, V3 · SCRN-01..03)"
    expected: "Seleção de slot sem clique no mundo, arraste/divisão/favorito/ordenação conservando itens, crafting 1x e hold-to-craft, 4 ações de baú e confirmação dupla em compra/venda de alto valor."
    why_human: "Requer conferência visual das grades, tooltips e proteção contra toque acidental no aparelho."
  - test: "Mod UI, Cursor Virtual, Teclado IME e Servidor Cliente (V9 · MODU-01..05, INPT-05, BUILD-02)"
    expected: "Chat/campo de nome com acentos (ã, é, ç) via teclado virtual sem envio duplo, long-press (450 ms) como clique direito, Cursor Virtual em mod de terceiro, Overlay Diagnóstico legível e entrada em servidor sem o mod instalado no servidor."
    why_human: "Requer IME real do Android, UI de terceiro carregada em runtime e conexão real a servidor."
---

# Fase 06: Verificação Final (`06-VERIFICATION.md`)

**Objetivo da Fase:** Finalize visual design, layout spacing, iconography, and pixel-art polish across all screens using the user's reference screenshots/photos to close out v1.
**Verificado:** 2026-12-25T23:25:00Z
**Status:** `human_needed`
**Re-verificação:** Não — verificação inicial (pós-execução dos planos `06-01` a `06-13`)

## Alcance do Objetivo

### Verdades Observáveis (Critérios de Sucesso do ROADMAP)

| # | Verdade / Critério de Sucesso | Status | Evidência |
|---|---|---|---|
| 1 | F1–F5 e V4–V6 guiam título, seleção/criação de personagem e mundo, carregamento, pausa, ajustes e controles; ações operam no estado real do cliente; tema do tML, Mods e erros originais preservados. | ✓ VERIFIED | `Core/Screens/MobileMainMenuSystem.cs` (1.818 linhas, `PointClamp`, delegação via `UIElement.Children`/`LeftClick` sem reflexão privada, `UIWorldLoad` apenas com progresso real) e `Domain/Screens/MobileScreensDomain.cs` (`MenuTapTracker`, `MobileMenuLayout`, `InertialScrollPhysics`); coberto por `MobileScreensDomainTests` (35/35) e `ModUiDomainTests` (16/16) na CI. |
| 2 | F6 e V1/V7/V8 guiam hotbar padrão 2×5, poções à esquerda, dois analógicos, zoom e mapa; configurações existentes sobrevivem; mover sozinho nunca usa item. | ✓ VERIFIED | `Domain/Hud/HudLayoutBuilder.cs` (`HotbarOrientation.TwoColumns = 2`, `GridMetrics`, `ResolveOrientation`), `Core/HUD/MobileHudRenderer.cs` (1.256 linhas, `PointClamp`), `Core/HUD/HudRuntimeBridge.cs` (1.435 linhas) e `Domain/Input/WorldClickGate.cs` (bloqueio de uso residual sem intenção explícita); coberto por `HudLayoutBuilderTests` (20/20), `ItemUseClassifierTests` (7/7), `MovementStickLogicTests` (6/6) e `GestureRecognizerTests` (8/8). |
| 3 | V2–V3 guiam inventário 10×5 com movimento e ações contextuais deliberadas; seleção, transferência, crafting, baús e lojas preservam itens, favoritos e moedas; combate não vaza entre telas. | ✓ VERIFIED | `Core/Screens/MobileInventorySystem.cs` (2.033 linhas: `TryTransfer`, `ShowSplit`, confirmação destrutiva `#B53342`, `OpenTab`, `CraftingHoldState` 350/120 ms, `TryApplyContainerTransfer`, `TradeSelection`/`TryTrade`) e `Domain/Hud/HudVisibilityPolicy.cs`; coberto por `MobileScreensDomainTests` (35/35) e `HudVisibilityPolicyTests` (23/23). |
| 4 | Edição, cancelamento, gravação e recarga de perfis funcionam com atalhos de mods; V9 guia chat, teclado e foco; telas nativas e de terceiros seguem operáveis com toque e entrada física. | ✓ VERIFIED | `Core/Editor/TouchControlsEditorSystem.cs` (1.100 linhas), `Domain/Editor/LayoutProfile.cs` (escrita atômica + proteção contra erro de leitura), `Domain/Editor/EditorSessionState.cs`, `Core/ModUi/UniversalModUiSystem.cs` (601 linhas: `GestureTranslator`, `ImeDebouncer`, `VirtualCursorFallback`) e `Core/Touch/InputModeManager.cs` (`InputPreference`); coberto por `EditorSessionStateTests` (9/9), `LayoutProfileStoreTests` (15/15) e `InputModePolicyTests` (8/8). |
| 5 | O atlas autoral, área segura, entrada de proprietário único e pacote cliente passam nas verificações da CI e nas verificações visuais e funcionais no SM-A736B; mídia privada fora do Git e do `.tmod`. | ⚠️ PRESENT_BEHAVIOR_UNVERIFIED | **CI e estático aprovados:** `RUN_ID=51862937886` (`headSha=c3c28c22b15b7fd39763575d60c6ed3b168533e4`, `conclusion=success`, `186/186` xUnit), `tModMobile.tmod` (`339797` bytes, SHA256 `d41cd323e0e0753b5a871c784106ce33010a26c04f65639ca40d39d78b0e8895`) implantado em `/sdcard/RALauncher/Terraria/tModLoader/Mods/tModMobile.tmod`, `ATLAS_OK` e `build.txt`/`side = Client` verificados. **Pendente:** UAT manual no `SM-A736B` pelo usuário. |

**Score:** `4/5` verdades verificadas (`1` presente e conectada, aguardando observação comportamental ao vivo no `SM-A736B`).

### Artefatos Obrigatórios e Conexões Críticas

| Artefato / Conexão | Papel | Status | Detalhes Verificados |
|---|---|---|---|
| `Assets/Textures/MobileHudAtlas.png` + `Core/Assets/HudAtlas.cs` + `scripts/generate_hud_atlas.py` | Atlas autoral 256×256 (64 recortes, `PointClamp`, 9-slice `Panel`) | ✓ VERIFIED | PNG de 3.6K presente; `_assert_atlas_invariants` retornou `ATLAS_OK`; zero `MagicPixel` em `Common/`, `Core/` ou `Domain/`. |
| `Core/Touch/SdlTouchBridge.cs` + `Core/Touch/TouchEngineSystem.cs` + `Domain/Input/FingerRouter.cs` | Captura SDL2 (`SDL_AddEventWatch`), supressão/restauração de `SDL_HINT_TOUCH_MOUSE_EVENTS` e arbitragem por `fingerId` | ✓ VERIFIED | `SdlTouchBridge.cs:31,36,53,81,90` implementa captura/restauração de hint e remoção do watcher no `Shutdown`; `FingerRouterTests` (5/5). |
| `Common/Config/MobileConfig.cs` + `Domain/Hud/HudLayoutBuilder.cs` | Configuração client-side (`ConfigScope.ClientSide`) e layout padrão 2×5 | ✓ VERIFIED | `HotbarOrientation.TwoColumns` e `ResolveOrientation`; nota aberta `CR-06-01` registrada abaixo. |
| `Core/Screens/MobileMainMenuSystem.cs` + `Core/Screens/MobileInventorySystem.cs` + `Core/ModUi/UniversalModUiSystem.cs` + `Core/Editor/TouchControlsEditorSystem.cs` | Telas móveis, inventário 10×5, crafting/baús/loja, adaptador universal de mod UI e editor de controles | ✓ VERIFIED | Todos implementados, conectados ao `TouchEngineSystem` e renderizados com `SamplerState.PointClamp`. |
| `build.txt` + `.gitignore` + `.github/workflows/build.yml` | Empacotamento `side = Client` e exclusões de segurança | ✓ VERIFIED | `side = Client`, `buildIgnore` exclui `ENVIRONMENT.md`, `GEMINI.md`, `.planning/*`, `.github/*`, `tests/*`, `scripts/*`, `.codex-attachments/*`. |

### Cobertura de Requisitos (`REQUIREMENTS.md`)

Todos os 27 requisitos v1 (`VISL-01`, `INPT-01..05`, `HUD-01..07`, `EDIT-01..03`, `MODU-01..05`, `SCRN-01..04`, `BUILD-01..02`) estão cobertos pelos planos `06-01` a `06-13` e verificados no nível automatizado/estático (`186/186` xUnit na CI `51862937886`), restando a validação funcional ao vivo no `SM-A736B` para fechar os cenários marcados como pendentes de UAT humana em `06-VALIDATION.md`.

### Verificações Automatizadas e Contratos

| Verificação | Comando / Origem | Resultado | Status |
|---|---|---|---|
| CI GitHub Actions (`ubuntu-latest`) | `gh run view 51862937886 --json headSha,conclusion,status` | `conclusion=success`, `headSha=c3c28c22b15b7fd39763575d60c6ed3b168533e4` | ✓ PASS |
| Suíte xUnit (`net8.0`, Release) | CI `RUN_ID=51862937886` (14 classes em `tests/tModMobile.Domain.Tests/`) | `186/186` aprovados (`0` falhas, `0` ignorados) | ✓ PASS |
| Artefato `.tmod` implantado no RAL | `sha256sum /sdcard/RALauncher/Terraria/tModLoader/Mods/tModMobile.tmod` | `339797` bytes, SHA256 `d41cd323e0e0753b5a871c784106ce33010a26c04f65639ca40d39d78b0e8895` | ✓ PASS |
| Invariantes do Atlas | `python3 -B -c 'import scripts.generate_hud_atlas as a; a._assert_atlas_invariants(a._build_atlas_pixels())'` | `ATLAS_OK` | ✓ PASS |
| Contrato `MagicPixel` / `ModPacket` / Dívida | `grep -rn` em `Common/`, `Core/`, `Domain/` | `0` `MagicPixel`, `0` `ModPacket`/`NetMessage`/`SendData`, `0` `TBD`/`FIXME`/`XXX`/`TODO`/`HACK`/`PLACEHOLDER` | ✓ PASS |

### Achados de Revisão de Código para Conhecimento (`06-REVIEW.md` / `06-REVIEW-DISPOSITION.md`)

A revisão de código (`bb60fb0..c3c28c2`) registrou **7 achados abertos** (0 `critical`, 2 `high`, 3 `medium`, 2 `low`), confirmados na leitura direta do código:

| ID | Severidade | Localização | Resumo | Disposição |
|---|---|---|---|---|
| `CR-06-01` | `high` | `Common/Config/MobileConfig.cs:125-130` | `OnChanged()` reexecuta `ResolveEffectiveOrientation(null, LayoutsFileExistedAtLoad)`, podendo reverter alterações manuais de `HotbarOrientation` feitas pelo usuário em jogo via `ModConfig`. | `open` (acompanhar após UAT) |
| `CR-06-02` | `high` | `Core/Touch/TouchEngineSystem.cs:54-67`, `Core/Editor/TouchControlsEditorSystem.cs:464-475` | `CancelContext()` não reseta o estado de arrasto ativo de `TouchControlsEditorSystem` (`Session.ActiveDragFingerId`, `_panelDragFingerId`) nem de `MobileInventorySystem` (`_downFingerId`, `InventoryState`, `UseCommand`, `CraftHold`). | `open` (acompanhar após UAT) |
| `CR-06-03` | `medium` | `Core/Screens/MobileInventorySystem.cs:624-628`, `MobileMainMenuSystem.cs`, `UniversalModUiSystem.cs` | Um segundo `TouchPhase.Down` simultâneo pode sobrescrever `_downFingerId` / `_dragFingerId` ativo. | `open` |
| `CR-06-04` | `medium` | `Core/Screens/MobileInventorySystem.cs:25-48` | `MobileInventorySystem` não sobrescreve `ModSystem.Unload()` para limpar estado estático em recarga de mods. | `open` |
| `CR-06-05` | `medium` | `Core/Screens/MobileInventorySystem.cs:759-760` | Hit-test de moradia (`inv:housing:world`) ignora `CameraZoom` e `gravDir`. | `open` |
| `CR-06-06` | `low` | `Core/ModUi/UniversalModUiSystem.cs:190-191,217-218` | Condicionais `if` consecutivas redundantes em `HitTest`. | `open` |
| `CR-06-07` | `low` | `.github/workflows/build.yml:15` | Job `build` sem `timeout-minutes` explícito. | `open` |

### Verificação Humana Necessária

Por solicitação explícita do usuário, nenhuma automação de toque ou abertura do RALauncher foi executada pelo agente. Os 5 blocos abaixo dependem da execução manual do roteiro no `SM-A736B` (`2400x1080`, overlay externo do RAL desligado):

1. **Menus e Navegação (`F1`, `F2`, `F4`, `F5`, `V4`, `V6`):** Fluxo Título → Seleção → Criação descartável → Geração/Carga → Pausa → Ajustes → Voltar sem duplicação de telas ou perda de `Mods`/`Config`.
2. **Gameplay HUD e Multi-Touch (`F6`, `V1`, `V7`, `V8`):** Movimento sem ataque residual, mira + uso simultâneos, hotbar padrão 2×5 (preservando perfis legados) e pinça de zoom independente no mundo e no mapa.
3. **Editor de Controles e ModKeybinds (`F3`, `V5`):** Prévia via `ModConfig`, arraste curto, opacidade, Cancelar vs Aplicar, persistência de 4+ perfis e acionamento de `ModKeybind` (Tap/Hold).
4. **Inventário 10×5, Crafting, Baús e Loja (`V2`, `V3`):** Seleção sem clique no mundo, transferência/divisão/favorito/ordenação conservando itens, crafting 1x e contínuo, 4 ações de baú e confirmação dupla em compra/venda cara.
5. **Mod UI, Cursor Virtual, IME e Servidor (`V9` + `BUILD-02`):** Chat/campo com acentos (`ã`, `é`, `ç`), long-press 450 ms, Cursor Virtual em mod de terceiro, Overlay Diagnóstico e entrada em servidor privado sem o mod no servidor.

---

_Verificado: 2026-12-25T23:25:00Z_
_Verificador: gsd-verifier_
