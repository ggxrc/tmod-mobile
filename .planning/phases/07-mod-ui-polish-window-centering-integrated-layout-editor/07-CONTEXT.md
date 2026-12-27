# Phase 07: Mod UI Polish, Window Centering & Integrated Layout Editor - Context

**Gathered:** 2026-12-27
**Status:** Ready for planning

<domain>
## Phase Boundary

Deliver visual polish of the mod's own UI, fix native/modded window centering (`BUG-20`), replace the floating controls editor panel with a dedicated full-screen Layout Editor integrated with unified vanilla + installed-mod controls/keybinds editing, add per-mod / modpack persistent layout profiles with flexible auto-selection, and provide a runtime icon picker (vanilla + mod sprites prioritizing the owning mod, HUD atlas glyphs, and optional initials + color fallback).

**Carry-forward constraints:**
- Strictly `side = Client` (zero `ModPacket` requirements or server-side mechanics).
- Zero ripped/redistributed copyrighted Terraria Mobile APK assets (only authorial pixel-art atlas + runtime vanilla/mod textures).
- Keep native Terraria/tModLoader UI active (`MobileMainMenuSystem` and `MobileInventorySystem` remain deactivated) and preserve all unknown/third-party `GameInterfaceLayer` entries.
- Automatic/manual Touch ↔ Mouse/Keyboard switching restores native PC behavior.
- Build/test loop runs exclusively in GitHub Actions (`ubuntu-latest`); never install `.NET SDK` or run local `dotnet`/`./gradlew` on the Android dev device.

**Out of scope:**
- `BUG-13` (chat) — explicitly deferred by the user for a dedicated session later.
- `BUG-15` (flicker on highlighted aim sprites) — documented separately for later.
- v2 items not pulled into Phase 7 (e.g., tooltip card, edge mod toggle dock, per-mod UI scale override list, haptics, hybrid gamepad+touch).

</domain>

<decisions>
## Implementation Decisions

### Visual da Interface do Mod & Centralização (`BUG-20`)
- **D-01:** Priorizar melhoria visual no Editor de Layout, barra auxiliar de atalhos PC (`KB`, `ESC`, `Dir`, `Shift`, `Alt`, `Ctrl`, `Jogar`), `ModConfig` (organizado em seções/headers claros) e ajustes pontuais de acabamento na HUD sem regredir funcionalidades já validadas.
- **D-02:** Unificar painéis, modais e barra auxiliar na identidade visual estilo Terraria (painéis azul-marinho 9-slice via `HudAtlas.DrawPanel`/assets nativos em runtime, destaques dourados `#F5C542`, bordas `SamplerState.PointClamp`, glifos do atlas pixel-art), eliminando caixas simples `WhitePixel`.
- **D-03:** Corrigir `BUG-20` centralizando exatamente no centro da tela (horizontal e vertical equilibrados) com clamping dentro de `CurrentSafeArea`, aplicado às telas nativas (`UIWorldSelect`, `UICharacterSelect`, `UIModConfig`, `UIModConfigList`, `UICharacterCreation`, `UIWorldCreation`) e janelas centrais/modais de mods (como `ConfigurationState` do Terraria Overhaul), preservando painéis de mods ancorados propositalmente nos cantos/laterais.
- **D-04:** Evoluir a barra auxiliar de atalhos PC no topo direito para visual 9-slice estilo Terraria com destaque dourado para modificadores ativos e um botão compacto para recolher/expandir quando sobrepor algum botão de mod.

### Tela Dedicada do Editor de Layout & Controles/Keybinds Integrados
- **D-05:** Abrir a tela dedicada do Editor de Layout por dois caminhos: botão dedicado no `ModConfig` (substituindo o toggle booleano confuso) e atalho rápido na barra auxiliar recolhível dentro do mundo (sem poluir a HUD de combate).
- **D-06:** Estruturar a tela dedicada como canvas em tela cheia com grade visual de fundo + barra superior compacta (Perfil, Grade/Snap, Restaurar, Cancelar, Aplicar) + gaveta lateral retrátil (Catálogo de Controles/Keybinds e Inspetor de Propriedades), recolhível durante o arraste.
- **D-07:** Desenhar uma grade visual toggleável no canvas do editor com passo ajustável (`8` / `16` / `32` px) e linhas-guia de centro/alinhamento, sincronizada com o Snap to Grid.
- **D-08:** Unificar controles e keybinds num catálogo integrado com abas por origem (`HUD Mobile` / `Vanilla` / `Mods` agrupados por nome do mod), campo de busca (teclado virtual) e suporte a rebind de um botão existente sem precisar apagar e recriar.
- **D-09:** Inspetor completo para controle/botão selecionado: sliders táteis de escala e opacidade, ajuste fino de posição, Tap/Hold, rótulo, ícone/cor, ocultar/remover e gestos swipe dos sticks (`MoveStickSwipeUpJump`, `MoveStickSwipeDownDrop`).

### Perfis de Layout por Mod / Modpack
- **D-10:** Modelo híbrido: manter perfis Globais (`Combate`, `Construção`, `Exploração`, `Custom`) + perfis vinculados a um Mod específico ou ao Modpack atual, com auto-seleção ao carregar a sessão e troca manual livre no editor ou via `Cycle Profile`.
- **D-11:** Match flexível na auto-seleção: priorizar correspondência exata e depois o perfil compatível com maior número de mods vinculados presentes nos mods ativos (todos os mods vinculados ativos), evitando perder o perfil do modpack ao instalar um mod extra de QoL.
- **D-12:** Botões customizados cujo mod não está ativo na sessão atual ficam ocultos em gameplay, preservados no JSON (`tModMobile_layouts.json`) para quando o mod voltar e marcados com aviso `"Mod inativo"` no editor.
- **D-13:** Salvar posições, escala/opacidade por controle, visibilidade, botões customizados, grade (`GridSizePx`, visibilidade e snap), swipes dos sticks, orientação base da hotbar e vínculo (`Scope` + lista de mods vinculados), com ações Criar / Duplicar / Renomear / Excluir / Vincular ao modpack atual; configs globais do aparelho (`SafeMargin`, `LongPressMs`, `VirtualCursorFallback`) seguem no `ModConfig`. — **Reversibility:** costly — altera o schema de `tModMobile_layouts.json` consumido por `LayoutProfileStore` e testes unitários, exigindo migração 100% retrocompatível de perfis antigos.

### Picker de Ícones em Runtime (Jogo/Mod + Sigla e Cor)
- **D-14:** Picker de ícones listando sprites em geral disponíveis em runtime (itens, buffs e sprites adequados para ícone do jogo e dos mods instalados), priorizando os sprites do respectivo mod quando o botão pertencer a um mod, além de glifos do atlas HUD e estilo Sigla + Cor. Persistir referências de ícone por chave estável (ex.: `ModName/ItemName`, `ModName/BuffName`, asset key ou `Atlas:Glyph` / `VanillaItem:id`) em vez de IDs numéricos voláteis de mods (mantendo compatibilidade com `VanillaIconId` legado). — **Reversibility:** costly — contrato de serialização em `CustomKeybindButtonSpec` (manter leitura/fallback compatível com `VanillaIconId` legado).
- **D-15:** Navegação em grade visual rolável com abas (`Do Mod` / `Glifos HUD` / `Jogo Vanilla` / `Sigla+Cor`), busca por nome (teclado virtual) e sugestão automática inicial baseada no nome do keybind/mod.
- **D-16:** Sigla opcional exibida **somente quando o botão não tiver ícone válido** (com sprite válido, exibir apenas o sprite limpo sem texto sobreposto). Sem ícone ou em fallback, gerar sigla automática de 1–3 letras (editável até 4 chars, podendo ficar vazia) + paleta de 12 cores com contraste automático.
- **D-17:** Picker de ícones aplicável aos botões customizados (keybinds vanilla + mods), mantendo os ícones padrão nos controles fixos da HUD (analógicos, Pular, Gancho, Poções, Hotbar).

### the agent's Discretion
- Heurística exata de filtragem de tamanho/segurança de sprites em runtime para evitar estourar RAM no `SM-A736B` (lazy load por página visível, exclusão de texturas gigantes de cenário/bosses).
- Esquema exato de ordenação da sugestão automática de ícones com base no nome da keybind/mod.
- Layout detalhado de colunas/tamanhos da gaveta retrátil e da grade de ícones dentro de `2400x1080`.
- Detalhes técnicos da correção de `BUG-20` em `NativeUiAdaptationSystem` após inspeção dos offsets reais de `UIElement` e `PlayerInput.SetZoom_UI()`.

</decisions>

<canonical_refs>
## Canonical References

**Downstream agents MUST read these before planning or implementing.**

### Project & Roadmap
- `.planning/PROJECT.md` — Visão, valor central, restrições `side = Client` e ambiente `SM-A736B`
- `.planning/REQUIREMENTS.md` — Requisitos v1 e backlog v2 (`MODP-01`..`MODP-06`)
- `.planning/ROADMAP.md` — Escopo e objetivo da Fase 7
- `.planning/STATE.md` — Estado atual, decisões acumuladas e quick tasks concluídas
- `ENVIRONMENT.md` — Regras locais (não rastreado no Git): build exclusivamente via GitHub Actions, `phone`, paths RALauncher

### Bugs & Prior Phase Context
- `.planning/debug/uat-bugs-backlog.md` — Histórico de UAT (Levas 3/4), definição de `BUG-20` e itens adiados (`BUG-13`, `BUG-15`)
- `.planning/phases/03-touch-controls-editor-layout-profiles-custom-modkeybind-buttons/03-CONTEXT.md` — Decisões base do Editor e perfis JSON (`EDIT-01`..`EDIT-03`)
- `.planning/phases/04-universal-mod-ui-adapter-virtual-keyboard-virtual-cursor-fallback/04-CONTEXT.md` — Decisões do adaptador universal de UI e teclado IME (`MODU-01`..`MODU-05`)

</canonical_refs>

<code_context>
## Existing Code Insights

### Reusable Assets
- `Core/Assets/HudAtlas.cs` (`HudAtlas.DrawPanel`, `HudAtlas.DrawLabel`, `HudAtlas.GetItemTexture`) e `Domain/Hud/HudAtlasMap.cs` — Atlas pixel-art autoral (`SamplerState.PointClamp`) com painéis 9-slice, bordas, glifos e itens em runtime.
- `Domain/Editor/LayoutProfile.cs` (`LayoutProfileStore`) — Serialização JSON em `System.Text.Json`, validação, normalização e gravação atômica (`.tmp` + verify + move).
- `Core/Editor/TouchControlsEditorSystem.cs` (`ModKeybindBridge`) — Agrupamento e disparo seguro (`BeginTick` / `FireKeybind` / `EndTick` / `ReleaseOwnedKeys`) de `PlayerInput.CurrentProfile.InputModes[Keyboard].KeyStatus`.
- `Core/ModUi/UniversalModUiSystem.cs` (`TextOwner`, `ImeDebouncer`, `SetTextOwner`) — Integração existente de foco e teclado virtual IME reutilizável nos campos de busca e edição de rótulo/sigla/perfil.

### Established Patterns
- Arquitetura em 4 camadas com `Domain/*` (C# puro testado via xUnit no CI) separado de `Core/*` (adaptadores Terraria/tModLoader).
- `Core/ModUi/NativeUiAdaptationSystem.cs` usa `ConditionalWeakTable<UIState, LayoutBackup>` para adaptar e restaurar layouts nativos/modded ao alternar Touch ↔ Mouse/KB, além de `RecalculateWithUiZoom`.
- `Common/Config/MobileConfig.cs` é `ConfigScope.ClientSide` e mantém proveniência de carregamento (`HotbarOrientation`) para não sobrescrever preferências do usuário.

### Integration Points
- `Common/Config/MobileConfig.cs` — Organização em seções/headers claros e abertura dedicada do Editor de Layout.
- `Domain/Editor/LayoutProfile.cs`, `Domain/Editor/EditorSessionState.cs`, `Domain/Editor/ProfileLayoutApplier.cs` — Schema retrocompatível por mod/modpack, match flexível, grade visual (`8`/`16`/`32` px), chave estável de ícone, sigla opcional e preservação de botões de mods inativos.
- `Core/Editor/TouchControlsEditorSystem.cs` — Substituição do painel flutuante pela tela dedicada em tela cheia com grade visual, barra superior compacta, gaveta lateral retrátil, catálogo unificado e picker de ícones.
- `Core/HUD/MobileHudRenderer.cs` — Renderização dos botões customizados com sprite em runtime (sem texto sobreposto) ou sigla opcional + cor com contraste automático, e acabamento visual pontual.
- `Core/ModUi/NativeUiAdaptationSystem.cs` & `Domain/ModUi/NativeUiAdaptationDomain.cs` — Correção de centralização exata (`BUG-20`) preservando painéis ancorados nos cantos/laterais.
- `Core/ModUi/UniversalModUiSystem.cs` — Barra auxiliar de atalhos PC (`KB`, `ESC`, `Dir`, `Shift`, `Alt`, `Ctrl`, `Jogar`, atalho do Editor) em estilo 9-slice Terraria com botão compacto de recolher/expandir.

</code_context>

<specifics>
## Specific Ideas

- **Grade visual no editor (pedido explícito do usuário):** *"adicionar também grade ao editor pra melhor edição"* — linhas de grade visuais toggleáveis no canvas (`8`/`16`/`32` px) + guias de centro/alinhamento.
- **Sprites em geral priorizando o mod dono (pedido explícito do usuário):** *"sprites no geral: itens, buffs. Se o botão for de um mod, priorizar mostrar os sprites desse mod"*.
- **Sigla somente sem ícone (pedido explícito do usuário):** *"sigla opcional, somente se não tiver icone"*.

</specifics>

<deferred>
## Deferred Ideas

- **`BUG-13` (Chat):** Abrir o chat levanta a tela, abre e fecha o teclado antes de digitar e não exibe o texto digitado — mantido adiado por pedido do usuário para sessão dedicada.
- **`BUG-15` (Flicker de sprites destacados na mira):** Cursor `+`, ícone da picareta e qualquer item destacado na mira piscam — documentado para corrigir separadamente.
- **Demais itens v2 em `REQUIREMENTS.md`:** `MODP-01` (tooltip card pinado), `MODP-02` (dock lateral de mods), `MODP-04` (escala/offset por mod), `MODP-05` (haptics/highlights de recursos), `MODP-06` (gamepad + touch híbrido). *(Nota: `MODP-03`, perfis por modpack, foi antecipado e absorvido nesta Fase 07.)*

</deferred>

---

*Phase: 07-Mod UI Polish, Window Centering & Integrated Layout Editor*
*Context gathered: 2026-12-27*
