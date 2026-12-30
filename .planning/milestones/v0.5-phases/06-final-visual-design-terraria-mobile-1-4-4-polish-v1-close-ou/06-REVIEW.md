---
phase: "06"
status: complete
reviewed_range: "bb60fb0..c3c28c2"
findings_count: 7
critical: 0
high: 2
medium: 3
low: 2
---

# Revisão de Código — Fase 06 (`bb60fb0..c3c28c2`)

## Resumo

Revisão focada nas alterações da Fase 06 em `tmod-mobile` (`bb60fb0..c3c28c2`), cobrindo bugs de lógica, segurança de ciclo de vida/nulos, vazamentos de propriedade de toque (`fingerId`), contrato exclusivamente client-side e proibição de `MagicPixel`.

**Verificações de contrato:**
- **Contrato client-side (`side = Client`, zero `ModPacket`):** **APROVADO** — `build.txt` mantém `side = Client`, `Common/Config/MobileConfig.cs` usa `ConfigScope.ClientSide` e não há ocorrências de `ModPacket`, `NetMessage` ou `SendData` em `Common/`, `Core/` ou `Domain/`.
- **Proibição de `MagicPixel`:** **APROVADO** — zero ocorrências de `MagicPixel` em `Common/`, `Core/` ou `Domain/`.
- **Persistência atômica de perfis (`Domain/Editor/LayoutProfile.cs`) e `SdlTouchBridge` (`Initialize`/`Shutdown` + `SDL_EventFilter` estático):** **APROVADO**.

Foram identificados **7 achados** (0 `critical`, 2 `high`, 3 `medium`, 2 `low`).

---

## High

### F-01: `MobileConfig.OnChanged` sobrescreve a escolha de `HotbarOrientation` do usuário
- **Arquivo:** `Common/Config/MobileConfig.cs:125-130`
- **Problema:** `OnChanged()` executa `HotbarOrientation = ResolveEffectiveOrientation(null, LayoutsFileExistedAtLoad);` sempre que `HasLoadedProvenance` é `true`. Porém, `ConfigHadExplicitOrientationAtLoad` só é calculado uma vez em `OnLoaded()`. Se o jogador abrir o `ModConfig` em jogo e alterar `HotbarOrientation` (por exemplo, de `Horizontal` para `TwoColumns` em um perfil legado, ou de `TwoColumns` para `Horizontal` em uma instalação limpa), `ConfigHadExplicitOrientationAtLoad` permanece `false` e `ResolveEffectiveOrientation` reverte a escolha imediatamente ao salvar.
- **Correção sugerida:** Não reexecutar `ResolveEffectiveOrientation` em `OnChanged()`, ou atualizar `ConfigHadExplicitOrientationAtLoad = true` quando `HotbarOrientation` for alterado pelo usuário fora de `OnLoaded()`.

### F-02: Vazamento de propriedade de toque e deadlock no Editor ao chamar `TouchEngineSystem.CancelContext()`
- **Arquivo:** `Core/Touch/TouchEngineSystem.cs:54-67`, `Core/Editor/TouchControlsEditorSystem.cs:464-475`
- **Problema:** `TouchEngineSystem.CancelContext()` limpa `Router.CancelAll()`, `HudBridge`, `UniversalModUiSystem` e `MobileMainMenuSystem`, mas **não** reseta `TouchControlsEditorSystem` (`Session.ActiveDragFingerId`, `_panelDragFingerId`) nem `MobileInventorySystem` (`_downFingerId`, arrasto em `InventoryState`, `CraftHold`, `UseCommand`). Em `TouchControlsEditorSystem.ProcessTouchEvent`, a guarda `if (Session.ActiveDragFingerId.HasValue) return;` bloqueia novos toques enquanto houver um dedo ativo. Se `CancelContext()` disparar durante um arrasto (ex.: perda de foco, mudança de resolução ou `InputPreference`), `Router.CancelAll()` descarta o dedo sem enviar `TouchPhase.Cancel`, travando todos os próximos `TouchPhase.Down` no editor até ele ser fechado.
- **Correção sugerida:** Expor `ResetContext()` em `TouchControlsEditorSystem` (limpando `_panelDragFingerId` e encerrando `Session.EndDrag` se ativo) e em `MobileInventorySystem` (cancelando `InventoryState`, `UseCommand`, `CraftHold` e `_downFingerId`), e chamá-los em `TouchEngineSystem.CancelContext()`.

---

## Medium

### F-03: Sobrescrita de `fingerId` em múltiplos toques simultâneos (Inventory, MainMenu e ModUI)
- **Arquivos:**
  - `Core/Screens/MobileInventorySystem.cs:624-628`
  - `Core/Screens/MobileMainMenuSystem.cs:429, 780, 831`
  - `Core/ModUi/UniversalModUiSystem.cs:355-377`
- **Problema:**
  - `MobileInventorySystem.ProcessTouchEvent` atribui `_downFingerId = evt.FingerId` no `TouchPhase.Down` sem verificar `if (_downFingerId.HasValue) return;`. Um segundo dedo simultâneo sobrescreve `_downFingerId` e deixa órfão o estado do primeiro dedo (`InventoryState` drag, `CraftHold`, `UseCommand`).
  - O mesmo ocorre com `_dragFingerId = evt.FingerId` em `MobileMainMenuSystem.ProcessTouchEvent`.
  - Em `UniversalModUiSystem.ProcessTouchEvent` (`targetId == "modui:gesture"`), `_uiTouchHeld = true` não rastreia `FingerId`, permitindo que um segundo dedo corrompa `GestureTranslator`.
- **Correção sugerida:** Ignorar novos `TouchPhase.Down` enquanto `_downFingerId.HasValue` / `_dragFingerId.HasValue` estiver ativo, e rastrear `_uiTouchFingerId` em `UniversalModUiSystem`.

### F-04: `MobileInventorySystem` não implementa `Unload()`
- **Arquivo:** `Core/Screens/MobileInventorySystem.cs:25-48`
- **Problema:** `MobileInventorySystem` mantém estado estático mutável (`InventoryState`, `TradeGuard`, `UseCommand`, `CraftHold`, `CurrentLayout`, `_downFingerId`, `_housingQueryActive`, `_housingNpcWhoAmI`, `_selectedRecipeIndex`, `_craftPageOffset`, `_statusText`), mas não sobrescreve `ModSystem.Unload()`. Em recarregamento de mods, o estado anterior vaza entre sessões.
- **Correção sugerida:** Sobrescrever `Unload()` para chamar `ResetContext()` e limpar todos os campos estáticos de sessão.

### F-05: Hit-test de moradia (`inv:housing:world`) ignora zoom da câmera e `gravDir`
- **Arquivo:** `Core/Screens/MobileInventorySystem.cs:759-760`
- **Problema:** O cálculo `tileX = (int)MathF.Floor((Main.screenPosition.X + pos.X) / 16f)` e `tileY` usa `pos` (coordenada de tela) diretamente sobre `Main.screenPosition`, ignorando `CameraZoom` e `gravDir`. Com zoom diferente de `1.0f`, consultas de moradia e atribuição de NPC acertam o tile errado.
- **Correção sugerida:** Converter `pos` com `CoordinateMapper.ScreenToWorld(pos, TouchEngineSystem.CurrentViewport)` antes de dividir por `16f`.

---

## Low

### F-06: Condicionais `if` duplicadas em `UniversalModUiSystem.HitTest`
- **Arquivo:** `Core/ModUi/UniversalModUiSystem.cs:190-191, 217-218`
- **Problema:** Há duas declarações `if` consecutivas e redundantes sem bloco (`if (ImeDebouncer.MirrorBarVisible && TextOwner.ShouldMirror)` seguido de `if (ImeDebouncer.MirrorBarVisible)`, e `if (config.VirtualCursorFallback && HudAtlas.IsLoaded)` seguido de `if (config.VirtualCursorFallback)`).
- **Correção sugerida:** Remover o segundo `if` redundante em ambos os pontos.

### F-07: Ausência de `timeout-minutes` no job `build` do GitHub Actions
- **Arquivo:** `.github/workflows/build.yml:15`
- **Problema:** O job `build` não define `timeout-minutes`, mantendo o padrão de 360 minutos caso o passo headless do `tModLoader.dll` trave.
- **Correção sugerida:** Adicionar `timeout-minutes: 20` ao job `build`.
