# Phase 07: Mod UI Polish, Window Centering & Integrated Layout Editor - Research

**Researched:** 2026-12-27
**Domain:** tModLoader 1.4.4.9 Client UI / Native `UIElement` Layout Math / Full-Screen Touch Layout Editor / Per-Modpack Profiles / Runtime Sprite Icon Picker
**Confidence:** HIGH (codebase verified via direct file reads; tModLoader 1.4.4 APIs verified via official docs)

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions
- **D-01:** Priorizar melhoria visual no Editor de Layout, barra auxiliar de atalhos PC (`KB`, `ESC`, `Dir`, `Shift`, `Alt`, `Ctrl`, `Jogar`), `ModConfig` (organizado em seções/headers claros) e ajustes pontuais de acabamento na HUD sem regredir funcionalidades já validadas.
- **D-02:** Unificar painéis, modais e barra auxiliar na identidade visual estilo Terraria (painéis azul-marinho 9-slice via `HudAtlas.DrawPanel`/assets nativos em runtime, destaques dourados `#F5C542`, bordas `SamplerState.PointClamp`, glifos do atlas pixel-art), eliminando caixas simples `WhitePixel`.
- **D-03:** Corrigir `BUG-20` centralizando exatamente no centro da tela (horizontal e vertical equilibrados) com clamping dentro de `CurrentSafeArea`, aplicado às telas nativas (`UIWorldSelect`, `UICharacterSelect`, `UIModConfig`, `UIModConfigList`, `UICharacterCreation`, `UIWorldCreation`) e janelas centrais/modais de mods (como `ConfigurationState` do Terraria Overhaul), preservando painéis de mods ancorados propositalmente nos cantos/laterais.
- **D-04:** Evoluir a barra auxiliar de atalhos PC no topo direito para visual 9-slice estilo Terraria com destaque dourado para modificadores ativos e um botão compacto para recolher/expandir quando sobrepor algum botão de mod.
- **D-05:** Abrir a tela dedicada do Editor de Layout por dois caminhos: botão dedicado no `ModConfig` (substituindo o toggle booleano confuso) e atalho rápido na barra auxiliar recolhível dentro do mundo (sem poluir a HUD de combate).
- **D-06:** Estruturar a tela dedicada como canvas em tela cheia com grade visual de fundo + barra superior compacta (Perfil, Grade/Snap, Restaurar, Cancelar, Aplicar) + gaveta lateral retrátil (Catálogo de Controles/Keybinds e Inspetor de Propriedades), recolhível durante o arraste.
- **D-07:** Desenhar uma grade visual toggleável no canvas do editor com passo ajustável (`8` / `16` / `32` px) e linhas-guia de centro/alinhamento, sincronizada com o Snap to Grid.
- **D-08:** Unificar controles e keybinds num catálogo integrado com abas por origem (`HUD Mobile` / `Vanilla` / `Mods` agrupados por nome do mod), campo de busca (teclado virtual) e suporte a rebind de um botão existente sem precisar apagar e recriar.
- **D-09:** Inspetor completo para controle/botão selecionado: sliders táteis de escala e opacidade, ajuste fino de posição, Tap/Hold, rótulo, ícone/cor, ocultar/remover e gestos swipe dos sticks (`MoveStickSwipeUpJump`, `MoveStickSwipeDownDrop`).
- **D-10:** Modelo híbrido: manter perfis Globais (`Combate`, `Construção`, `Exploração`, `Custom`) + perfis vinculados a um Mod específico ou ao Modpack atual, com auto-seleção ao carregar a sessão e troca manual livre no editor ou via `Cycle Profile`.
- **D-11:** Match flexível na auto-seleção: priorizar correspondência exata e depois o perfil compatível com maior número de mods vinculados presentes nos mods ativos (todos os mods vinculados ativos), evitando perder o perfil do modpack ao instalar um mod extra de QoL.
- **D-12:** Botões customizados cujo mod não está ativo na sessão atual ficam ocultos em gameplay, preservados no JSON (`tModMobile_layouts.json`) para quando o mod voltar e marcados com aviso `"Mod inativo"` no editor.
- **D-13:** Salvar posições, escala/opacidade por controle, visibilidade, botões customizados, grade (`GridSizePx`, visibilidade e snap), swipes dos sticks, orientação base da hotbar e vínculo (`Scope` + lista de mods vinculados), com ações Criar / Duplicar / Renomear / Excluir / Vincular ao modpack atual; configs globais do aparelho (`SafeMargin`, `LongPressMs`, `VirtualCursorFallback`) seguem no `ModConfig`. — **Reversibility:** costly — altera o schema de `tModMobile_layouts.json` consumido por `LayoutProfileStore` e testes unitários, exigindo migração 100% retrocompatível de perfis antigos.
- **D-14:** Picker de ícones listando sprites em geral disponíveis em runtime (itens, buffs e sprites adequados para ícone do jogo e dos mods instalados), priorizando os sprites do respectivo mod quando o botão pertencer a um mod, além de glifos do atlas HUD e estilo Sigla + Cor. Persistir referências de ícone por chave estável (ex.: `ModName/ItemName`, `ModName/BuffName`, asset key ou `Atlas:Glyph` / `VanillaItem:id`) em vez de IDs numéricos voláteis de mods (mantendo compatibilidade com `VanillaIconId` legado). — **Reversibility:** costly — contrato de serialização em `CustomKeybindButtonSpec` (manter leitura/fallback compatível com `VanillaIconId` legado).
- **D-15:** Navegação em grade visual rolável com abas (`Do Mod` / `Glifos HUD` / `Jogo Vanilla` / `Sigla+Cor`), busca por nome (teclado virtual) e sugestão automática inicial baseada no nome do keybind/mod.
- **D-16:** Sigla opcional exibida **somente quando o botão não tiver ícone válido** (com sprite válido, exibir apenas o sprite limpo sem texto sobreposto). Sem ícone ou em fallback, gerar sigla automática de 1–3 letras (editável até 4 chars, podendo ficar vazia) + paleta de 12 cores com contraste automático.
- **D-17:** Picker de ícones aplicável aos botões customizados (keybinds vanilla + mods), mantendo os ícones padrão nos controles fixos da HUD (analógicos, Pular, Gancho, Poções, Hotbar).

### the agent's Discretion
- Heurística exata de filtragem de tamanho/segurança de sprites em runtime para evitar estourar RAM no `SM-A736B` (lazy load por página visível, exclusão de texturas gigantes de cenário/bosses).
- Esquema exato de ordenação da sugestão automática de ícones com base no nome da keybind/mod.
- Layout detalhado de colunas/tamanhos da gaveta retrátil e da grade de ícones dentro de `2400x1080`.
- Detalhes técnicos da correção de `BUG-20` em `NativeUiAdaptationSystem` após inspeção dos offsets reais de `UIElement` e `PlayerInput.SetZoom_UI()`.

### Deferred Ideas (OUT OF SCOPE)
- **`BUG-13` (Chat):** Abrir o chat levanta a tela, abre e fecha o teclado antes de digitar e não exibe o texto digitado — mantido adiado por pedido do usuário para sessão dedicada.
- **`BUG-15` (Flicker de sprites destacados na mira):** Cursor `+`, ícone da picareta e qualquer item destacado na mira piscam — documentado para corrigir separadamente.
- **Demais itens v2 em `REQUIREMENTS.md`:** `MODP-01` (tooltip card pinado), `MODP-02` (dock lateral de mods), `MODP-04` (escala/offset por mod), `MODP-05` (haptics/highlights de recursos), `MODP-06` (gamepad + touch híbrido). *(Nota: `MODP-03`, perfis por modpack, foi antecipado e absorvido nesta Fase 07.)*
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| **D-01 / D-02** | Visual Terraria unificado (9-slice, `#F5C542`, `PointClamp`) em `ModConfig`, barra auxiliar, Editor e acabamento HUD | `HudAtlas.DrawPanel` e `HudAtlasMap` existentes + paleta unificada; zero `WhitePixel` sólido como caixa de botão/painel |
| **D-03 (`BUG-20`)** | Centralização exata (H e V) com clamping em `CurrentSafeArea` para telas nativas e modais de mods | Causa raiz identificada em `NativeUiPanelLayoutPolicy` (`Top` vs `Height` assimétricos) e `ApplyBackupSpec` (não normaliza `HAlign`, `VAlign`, `Left`, `Margin*`) |
| **D-04 / D-05** | Barra auxiliar 9-slice recolhível com atalho para Editor + botão dedicado no `ModConfig` | `[Header]` + `[CustomModConfigItem(typeof(OpenLayoutEditorConfigElement))]` em `MobileConfig.cs`; toggle recolher/expandir e botão `Ed` em `UniversalModUiSystem.cs` |
| **D-06..D-09** | Tela dedicada do Editor (canvas + grade `8/16/32px` + barra superior + gaveta lateral retrátil + catálogo unificado + rebind + inspetor completo) | Refatoração de `TouchControlsEditorSystem.cs` preservando `EditorSessionState` transacional e `TextOwner`/IME existente |
| **D-10..D-13 (`MODP-03`)** | Perfis Globais + Mod/Modpack com match flexível, botões de mod inativo ocultos em gameplay e aviso no editor | Schema retrocompatível em `LayoutProfileStore`, `ProfileMatcher` puro em `Domain/Editor`, filtro por `ModLoader.Mods` |
| **D-14..D-17** | Picker de ícones em runtime com lazy loading, chaves estáveis (`item:`, `buff:`, `atlas:`), sigla opcional só sem ícone + paleta 12 cores com contraste automático | `CustomIconKey` + `CustomButtonVisuals` puros em `Domain/Editor`; carregamento sob demanda apenas da página visível via `LoadItem`/`LoadBuff`/`RequestIfExists` |
</phase_requirements>

## Summary

A Fase 07 consolida três frentes de alto impacto no `tmod-mobile` mantendo a arquitetura em 4 camadas (`Domain/*` puro testável no CI + `Core/*` adaptadores tModLoader) e o princípio Ponytail (menor mudança completa, reaproveitando `HudAtlas.DrawPanel`, `UniversalModUiSystem.TextOwner`, `ModKeybindBridge` e `LayoutProfileStore`):

1. **Causa raiz clara do `BUG-20`:** em `Domain/ModUi/NativeUiAdaptationDomain.cs:140-146`, `NativeUiPanelLayoutPolicy.ResolveForState` configura `Top = MaxTopPx` e `Height = -MaxHeightInsetPx`, produzindo margens verticais fortemente assimétricas (ex.: `64px` no topo vs **`10px`** embaixo em `UIWorldSelect`/`UICharacterSelect`, e `78px` vs **`12px`** em `UIModConfig`). Além disso, `Core/ModUi/NativeUiAdaptationSystem.cs:356-384` nunca zera/restaura `HAlign`, `VAlign`, `Left` nem `Margin*`, e `FindRootContainer` (`405-417`) ignora janelas modais de mods cuja `MaxWidth.Pixels` seja `0` ou `> 1000f`.
2. **UI unificada + Editor dedicado:** substituir caixas `WhitePixel` por `HudAtlas.DrawPanel` (9-slice, `SamplerState.PointClamp`, destaque dourado `#F5C542`), organizar `MobileConfig.cs` com `[Header]` e um botão `ConfigElement` real (`[CustomModConfigItem]`), adicionar colapso + botão `Ed` na barra auxiliar de `UniversalModUiSystem.cs`, e transformar `TouchControlsEditorSystem.cs` em um canvas em tela cheia com grade `8/16/32px`, guias centrais, barra superior compacta e gaveta lateral retrátil (Catálogo unificado com busca + rebind e Inspetor completo).
3. **Perfis por modpack + Picker de ícones seguro para RAM:** estender `LayoutProfile` e `CustomKeybindButtonSpec` de forma 100% retrocompatível (campos opcionais/defaulted + fallback de `VanillaIconId`), com matching flexível puro em `Domain/Editor`, ocultação em gameplay de botões de mods inativos (preservados no JSON com aviso `"Mod inativo"` no editor), e carregamento **lazy por página visível** de ícones de itens/buffs (priorizando o mod dono da keybind), com sigla opcional exibida exclusivamente quando não houver ícone válido.

**Primary recommendation:** Implementar toda a lógica pura (`BUG-20` math, `ProfileMatcher`, `CustomIconKey`, `CustomButtonVisuals`, extensão retrocompatível de `LayoutProfileStore` e `EditorSessionState`) em `Domain/*` com testes unitários xUnit no CI, mantendo as mudanças em `Core/*` finas e reaproveitando helpers já existentes.

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| Window centering math & safe-area clamping (`BUG-20`) | `Domain/ModUi` (`NativeUiAdaptationDomain.cs`) | `Core/ModUi` (`NativeUiAdaptationSystem.cs`) | Matemática pura de centralização/margens testável em xUnit; `Core` apenas aplica/restaura `UIElement` via `LayoutBackup`. |
| `ModConfig` headers & Editor launcher button | `Common/Config` (`MobileConfig.cs`) | `Core/Editor` (`TouchControlsEditorSystem.cs`) | Atributos tModLoader nativos (`[Header]`, `[CustomModConfigItem]`) sem toggle booleano confuso. |
| Collapsible PC shortcut bar (9-slice + `Ed`) | `Core/ModUi` (`UniversalModUiSystem.cs`) | `Core/Assets` (`HudAtlas.cs`) | Barra vive dentro de `UniversalModUiSystem.DrawOverlayContent` / `GetUiShortcutButtons`. |
| Full-screen Editor, Grid, Drawer, Catalog & Rebind | `Core/Editor` (`TouchControlsEditorSystem.cs`) | `Domain/Editor` (`EditorSessionState.cs`, `ProfileLayoutApplier.cs`) | Estado transacional, snap, drag e ações de perfil ficam em `Domain`; renderização 9-slice, toque e IME ficam em `Core`. |
| Per-mod / modpack profile matching & inactive mod handling | `Domain/Editor` (`LayoutProfile.cs`, `ProfileMatcher`) | `Core/Editor` (`TouchControlsEditorSystem.cs`), `Core/HUD` (`HudRuntimeBridge.cs`) | Algoritmo de matching e validação JSON são 100% puros; `Core` apenas consulta `ModLoader.Mods`. |
| Stable icon keys, initials fallback, 12-color contrast & suggestion ranking | `Domain/Editor` (`CustomIconKey`, `CustomButtonVisuals`) | `Core/Editor` (lazy icon picker), `Core/HUD` (`MobileHudRenderer.cs`) | Regras de parsing/fallback/contraste/ranking testáveis sem XNA/tModLoader; `Core` só carrega a página visível de `Texture2D`. |

## Standard Stack

### Core (Existing — Zero New Dependencies)
| Library / API | Version | Purpose | Why Standard |
|---------------|---------|---------|--------------|
| `tModLoader` | `1.4.4.9+2026.10.3.1` (`net8.0`) | Host API (`ModConfig`, `ConfigElement`, `ModLoader.Mods`, `ItemLoader`, `BuffLoader`, `TextureAssets`, `ModContent`) | Ambiente fixo do projeto (`ENVIRONMENT.md`) |
| `System.Text.Json` | `net8.0` built-in | Serialização atômica de `tModMobile_layouts.json` | Já usado por `LayoutProfileStore` `[VERIFIED: Domain/Editor/LayoutProfile.cs:5-6]` |
| `HudAtlas` / `HudAtlasMap` | In-repo (256x256, 64 sprites) | Painéis 9-slice (`DrawPanel`), glifos, bordas `PointClamp` | Já usado em HUD e modais `[VERIFIED: Core/Assets/HudAtlas.cs:148-179]` |
| `xUnit` | `2.9.3` | Testes unitários puros em `tests/tModMobile.Domain.Tests/` | Já configurado no CI `[VERIFIED: tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj:13-16]` |

### Restrições de CI / Empacotamento (verificadas em `.github/workflows/build.yml`)
- `side = Client` obrigatório em `build.txt` `[VERIFIED: build.txt:4]`.
- Zero uso de `ModPacket` em `Common/`, `Core/`, `Domain/`, `tModMobile.cs` `[VERIFIED: .github/workflows/build.yml:95-102]`.
- Zero uso de `TextureAssets.MagicPixel` em código de entrega `[VERIFIED: .github/workflows/build.yml:103-106]`. Para linhas da grade, bordas e fundo semi-transparente no editor, usar **sempre** `HudAtlasMap.WhitePixel`.
- Nenhum pacote NuGet novo é necessário (zero instalações).

## Detailed Research Findings

### 1. Causa Raiz de `BUG-20` (Centralização de Janelas Nativas e de Mods)

Inspeção direta de `Core/ModUi/NativeUiAdaptationSystem.cs` e `Domain/ModUi/NativeUiAdaptationDomain.cs`:

1. **Assimetria vertical severa em `NativeUiPanelLayoutPolicy.ResolveForState`** `[VERIFIED: Domain/ModUi/NativeUiAdaptationDomain.cs:138-146]`:
   ```csharp
   public static NativePanelLayoutSpec ResolveForState(string stateTypeName) => stateTypeName switch
   {
       "UICharacterSelect" or "UIWorldSelect" => new(0.96f, 2200f, 64f, 74f, true, false),
       "UIModConfig" or "UIModConfigList" => new(0.94f, 2000f, 78f, 90f, true, true),
       "UICharacterCreation" or "UIWorldCreation" => new(0.92f, 1100f, 72f, 84f, true, false),
       _ => new(0.92f, 1900f, 84f, 96f, true, false)
   };
   ```
   Em Terraria `UIElement`, `Height.Set(-inset, 1f)` significa `altura = alturaPai - inset`, ou seja, `topMargin + bottomMargin = inset`. Logo:
   - `UICharacterSelect` / `UIWorldSelect`: `Top = 64px`, `bottom = 74 - 64 = 10px` (desvio de `27px` para baixo!).
   - `UIModConfig` / `UIModConfigList`: `Top = 78px`, `bottom = 90 - 78 = 12px` (desvio de `33px` para baixo!).
   - `UICharacterCreation` / `UIWorldCreation`: `Top = 72px`, `bottom = 84 - 72 = 12px` (desvio de `30px` para baixo!).
   - Fallback (`_`): `Top = 84px`, `bottom = 96 - 84 = 12px` (desvio de `36px` para baixo!).

2. **`ApplyBackupSpec` e `LayoutBackup` ignoram alinhamento/offsets/margens** `[VERIFIED: Core/ModUi/NativeUiAdaptationSystem.cs:40-50, 356-367]`:
   - `LayoutBackup` salva apenas `OrigWidth`, `OrigMaxWidth`, `OrigTop`, `OrigHeight`.
   - Não salva/restaura `HAlign`, `VAlign`, `Left`, `MarginLeft`, `MarginRight`, `MarginTop`, `MarginBottom`.
   - Qualquer janela com `HAlign = 0.5f` + `Left.Pixels != 0` ou `MarginLeft != MarginRight` fica deslocada horizontalmente mesmo após `ApplyBackupSpec`.

3. **`FindRootContainer` perde modais de mods fora da faixa `400..1000px`** `[VERIFIED: Core/ModUi/NativeUiAdaptationSystem.cs:405-417]`:
   ```csharp
   if (MathF.Abs(child.HAlign - 0.5f) < 0.05f &&
       (isKnownState || (child.MaxWidth.Pixels >= 400f && child.MaxWidth.Pixels <= 1000f)))
   ```
   Modais como `ConfigurationState` do *Terraria Overhaul* podem usar `MaxWidth.Pixels == 0` (largura definida só por `Width.Pixels`/`Width.Percent`) ou `MaxWidth.Pixels > 1000f`, fazendo `FindRootContainer` retornar `null`.

4. **Sincronia `SetZoom_UI()` / `Viewport` / `CurrentSafeArea`** `[VERIFIED: Core/ModUi/NativeUiAdaptationSystem.cs:250-285]`:
   - `OnUserInterfaceUpdate` compara `self.CurrentState.GetDimensions()` com `origW / uiScale` e `origH / uiScale` (`GetLogicalScreenSize()`).
   - Se `Main.UIScale` muda ou há recorte/safe-area assimétrico (notch em `SM-A736B` `2400x1080`), o container pode ainda ficar colado na borda ou desalinhado do centro visual da safe area.

**Solução mínima recomendada (Ponytail):**
- Expandir `LayoutBackup` para salvar/restaurar também `OrigHAlign`, `OrigVAlign`, `OrigLeft`, `OrigMarginLeft`, `OrigMarginRight`, `OrigMarginTop`, `OrigMarginBottom`.
- Criar função pura em `Domain/ModUi/NativeUiAdaptationDomain.cs`:
  - `ComputeCenteredVerticalInsets(float topMarginPx, float safeTopPx, float safeBottomPx)` -> retorna `Top = max(topMarginPx, safeTopPx)` e `HeightInset = Top + max(topMarginPx, safeBottomPx)` (equilíbrio vertical exato; se safe area for assimétrica, respeita o maior recorte ou clampa dentro da safe area).
  - Na prática, para janelas centrais: definir `HAlign = 0.5f`, `VAlign = 0.5f`, `Left.Set(0f, 0f)`, `Top.Set(0f, 0f)`, `MarginLeft = 0f`, `MarginRight = 0f`, `MarginTop = 0f`, `MarginBottom = 0f`, e `Height.Set(-2f * safeVertInset, 1f)` (ou `Width`/`MaxWidth` limitados à largura útil da `CurrentSafeArea` em coordenadas UI).
- Ampliar `FindRootContainer` para também reconhecer modais de mods **centralizados** sem `HAlign` lateral: aceitar `|child.HAlign - 0.5f| < 0.05f` quando `(isKnownState || child.MaxWidth.Pixels >= 400f || child.Width.Pixels >= 360f || child.Width.Percent >= 0.5f)` e **rejeitar** explicitamente qualquer painel ancorado nos cantos/laterais (`HAlign <= 0.15f || HAlign >= 0.85f`, ou `VAlign <= 0.15f || VAlign >= 0.85f` quando `Height.Percent < 0.5f`).
- Para modais com `HAlign = 0.5f` e `VAlign = 0f` + `Top` explícito pequeno, usar `VAlign = 0.5f` e `Top.Set(0f, 0f)` com clamping da caixa final dentro de `CurrentSafeArea / Main.UIScale` (`CoordinateMapper.ScreenToUi`), garantindo centralização exata **sem** cortar conteúdo pelo notch.

### 2. `ModConfig` Polido & Botão Dedicado do Editor (D-01, D-05)

Estado atual `[VERIFIED: Common/Config/MobileConfig.cs:37-105, 145-149]`:
- 19 propriedades seguidas sem nenhum `[Header]`.
- `OpenTouchControlsEditor` é um `bool` que abre o editor e se auto-reseta em `OnChanged()`.

Padrão oficial tModLoader 1.4.4 `[CITED: docs.tmodloader.net]`:
- `[Header("...")]` (`Terraria.ModLoader.Config.HeaderAttribute`) para dividir em seções claras:
  1. **Geral** (`Enabled`, `InputPreference`, `ShowDiagnosticOverlay`)
  2. **Controles & Mira** (`ControlsScale`, `ControlsOpacity`, `MovementStickMode`, `AimUseMode`, `AutoSwingEnabled`, `GrappleMode`, `HotbarOrientation`, `ShowZoomButtons`)
  3. **Editor de Layout** (botão customizado `"Abrir Editor de Layout"` + `VirtualCursorFallback`)
  4. **Gestos de UI & Margens** (`LongPressMs`, `SafeMarginHorizontalPercent`, `SafeMarginVerticalPercent`, `UiLongPressGesture`, `UiTwoFingerTapGesture`, `UiDoubleTapGesture`)
- `[CustomModConfigItem(typeof(OpenLayoutEditorConfigElement))]` (`Terraria.ModLoader.Config.CustomModConfigItemAttribute`) com classe `OpenLayoutEditorConfigElement : ConfigElement` em `Core/Editor/` ou `Common/Config/` criando um `UITextPanel<string>("Abrir Editor de Layout", 0.8f, true)` com `OnLeftClick` que fecha a tela de config (`IngameFancyUI.Close()` ou `Main.menuMode = 0`) e chama `TouchControlsEditorSystem.OpenEditor()`.
- Remover o toggle booleano `OpenTouchControlsEditor` (Newtonsoft.Json ignora campos antigos desconhecidos ao desserializar `tModMobile_MobileConfig.json` existente).

### 3. Barra Auxiliar de Atalhos PC 9-Slice & Recolhível (D-04, D-05)

Estado atual `[VERIFIED: Core/ModUi/UniversalModUiSystem.cs:912-934, 968-1007]`:
- `GetUiShortcutButtons()` (linhas `968-1007`) monta os botões `kb` (`KB`), `esc` (`ESC`), e com inventário aberto: `dir` (`Dir`), `shift` (`Shift`), `alt` (`Alt`), `ctrl` (`Ctrl`), `drop` (`Jogar`).
- Renderização (linhas `912-934`) desenha `HudAtlasMap.BadgePill` / `BadgePillGold` + `BadgePillBorder`.

Evolução mínima recomendada:
- Adicionar estado estático `_shortcutBarCollapsed` (resetado apenas em `Unload()`, não precisa persistir em JSON global).
- Adicionar botão compacto de recolher/expandir (`«` / `»` usando `HudAtlasMap.GlyphChevron` rotacionado) sempre visível quando houver atalhos disponíveis.
- Quando expandido, desenhar os botões com `HudAtlas.DrawPanel(spriteBatch, rect, fillTint, borderScale: s)` (9-slice Terraria azul-marinho `#1D2544` / `#24325A` e borda dourada `#F5C542` quando `Active`).
- Dentro do mundo (`!Main.gameMenu`), incluir botão compacto `Ed` (ou ícone `HudAtlasMap.ActionEdit`) que fecha overlays abertos se necessário e chama `TouchControlsEditorSystem.OpenEditor()` — garantindo acesso rápido sem poluir a HUD de combate.
- Quando recolhido, renderizar apenas a pílula compacta de expansão no canto superior direito, liberando área para botões de outros mods.

### 4. Tela Dedicada do Editor de Layout (D-06..D-09)

Estado atual `[VERIFIED: Core/Editor/TouchControlsEditorSystem.cs:505-740, 920-1085]`:
- Painel flutuante móvel (`952s x 352s`) com 3 abas (`Simples`, `Avançado`, `Personaliz.`), barra inferior de propriedades (`BuildBottomBarButtons`) e paleta lateral paginada de 5 itens (`BuildPaletteButtons`).
- `DrawEditorButton` desenha fundo sólido com `WhitePixel` e borda manual de 4 retângulos `WhitePixel` (linhas `1034-1065`).

Nova arquitetura (mantendo `EditorSessionState` transacional e `ActiveDragFingerId`):
1. **Canvas em tela cheia + Grade visual (D-07):**
   - Fundo sutil escurecido (`WhitePixel` com alpha baixo) para destacar os controles sem esconder totalmente o jogo.
   - Se `WorkingCopy.ShowGrid` estiver ativo, desenhar grade de linhas 1px via `HudAtlasMap.WhitePixel` (nunca `MagicPixel`) com passo `GridSizePx` (`8` / `16` / `32` px) dentro de `CurrentSafeArea`.
   - Desenhar linhas-guia de centro vertical (`safe.X + safe.Width * 0.5f`) e horizontal (`safe.Y + safe.Height * 0.5f`) com destaque leve dourado quando o controle arrastado se aproxima do centro (tolerância `<= GridSizePx`).
2. **Barra superior compacta (D-06):**
   - 9-slice `HudAtlas.DrawPanel`, altura `~46s`, centralizada no topo de `CurrentSafeArea`.
   - Ações: `[Perfil: <nome> ▾]`, `[Grade: 16px / OFF]`, `[Snap: ON/OFF]`, `[Gaveta]`, `[Restaurar]`, `[Cancelar]`, `[Aplicar]`.
   - Menu dropdown/modal de Perfil permite: Trocar perfil, `Criar`, `Duplicar`, `Renomear`, `Excluir`, `Vincular ao modpack atual` (exibindo badge `Global` ou `Modpack (N)`).
3. **Gaveta lateral retrátil (D-06, D-08, D-09):**
   - Largura `~290-330s` em `2400x1080`, ancorada na direita (com opção automática ou botão de trocar lado `⇄` se estiver cobrindo um controle selecionado).
   - Recolhível com um toque (e pode auto-recolher opcionalmente enquanto `ActiveDragFingerId.HasValue`).
   - Duas abas principais na gaveta:
     - **Catálogo:** sub-abas `HUD Mobile` / `Vanilla` / `Mods` (agrupados por nome do mod), campo de busca (reutilizando `UniversalModUiSystem.SetTextOwner(ImeTextOwnerKind.KnownModField, "editor:search", ...)`).
       - Clicar em um item de `HUD Mobile` alterna visibilidade/seleciona o controle.
       - Clicar em uma keybind (`Vanilla`/`Mods`) cria um novo botão customizado **OU**, se o modo `Rebind` estiver ativo para o botão selecionado, atualiza `ModName`/`KeybindName` do botão existente in-place (preservando posição, escala, opacidade, ícone e cor!).
     - **Inspetor:** exibido ao selecionar um controle fixo ou botão customizado:
       - Sliders táteis (barra 9-slice + knob arrastável em `Move`/`Down`/`Up`) para **Escala** (`0.5–2.5`) e **Opacidade** (`0.1–1.0`).
       - Setas de ajuste fino (`← → ↑ ↓`, passo = `GridSizePx` quando snap ativo ou `2px` quando desligado).
       - Para **botão customizado**: `Rebind`, `Tap / Hold`, `Rótulo` (IME), `Ícone / Cor` (abre modal do Icon Picker), aviso `"Mod inativo"` se o mod não estiver em `ModLoader.Mods`, `Remover`.
       - Para **MoveStick**: toggles `Deslizar ↑ Pular` (`MoveStickSwipeUpJump`) e `Deslizar ↓ Descer` (`MoveStickSwipeDownDrop`).
       - Para **controle fixo**: `Ocultar / Mostrar`.
4. **Unificação visual (`D-02`):** substituir `DrawEditorButton` de `WhitePixel` por `HudAtlas.DrawPanel` (ou `BadgePill`/`BadgePillGold` com `PointClamp`).

### 5. Perfis por Mod / Modpack & Matching Flexível (D-10..D-13)

Extensões retrocompatíveis em `Domain/Editor/LayoutProfile.cs`:
```csharp
public enum ProfileScope
{
    Global = 0,
    Modpack = 1
}
```
Novas propriedades em `LayoutProfile` (todas com defaults seguros para JSONs legados):
- `public bool ShowGrid { get; set; } = true;`
- `public ProfileScope Scope { get; set; } = ProfileScope.Global;`
- `public List<string> LinkedMods { get; set; } = new();`

Regras de normalização em `LayoutProfileStore.Validate`:
- `GridSizePx` mantém clamp `4..64` (testes existentes em `LayoutProfileStoreTests.cs:111-118` verificam `3->4`, `4->4`, `64->64`, `65->64` — **preservar** esse clamp e usar ciclo `8 -> 16 -> 32` na UI do editor!).
- `LinkedMods ??= new List<string>()`, remover nulos/vazios, trim e deduplicar (`Ordinal`).
- Se `Scope == ProfileScope.Modpack && LinkedMods.Count == 0`, tratar como `Global` (fallback seguro).

Algoritmo puro `ProfileMatcher.SelectBestProfileIndex(IReadOnlyList<LayoutProfile> profiles, IReadOnlyCollection<string> activeMods, int currentIndex)`:
1. Normalizar `activeSet` (`HashSet<string>` com `StringComparer.Ordinal`).
2. Procurar entre perfis com `Scope == ProfileScope.Modpack` e `LinkedMods.Count > 0` onde **todos** os `LinkedMods` estão em `activeSet` (subconjunto compatível):
   - Prioridade 1: match exato (`LinkedMods.Count == activeSet.Count`).
   - Prioridade 2: maior `LinkedMods.Count` (se empate, manter `currentIndex` se empatado ou primeiro encontrado).
3. Se nenhum perfil `Modpack` compatível existir: usar `currentIndex` se for `Global`, senão o primeiro perfil `Global`, senão `0`.

Detecção de mods ativos em `Core/`:
- `ModLoader.Mods` `[CITED: docs.tmodloader.net]`, filtrando fora o mod interno `"ModLoader"` (`!string.Equals(mod.Name, "ModLoader", StringComparison.Ordinal)`).
- Botões customizados de mod inativo (D-12):
  - Em `ProfileLayoutApplier.Apply(...)`: adicionar parâmetro opcional `IReadOnlySet<string>? activeMods = null`.
  - Em **gameplay** (`HudRuntimeBridge`): passar o conjunto de mods ativos -> botões cujo `ModName` não seja `""`/`"Vanilla"` e não esteja em `activeMods` são **omitidos** de `AppliedHudLayout.CustomButtons` (mas permanecem intactos em `LayoutProfile.CustomButtons` no JSON!).
  - No **editor** (`TouchControlsEditorSystem`): passar `activeMods: null` -> todos os botões aparecem, permitindo editar/remover, e o renderer exibe um pequeno aviso/badge `"Mod inativo"` quando `activeMods` atual não contiver `spec.ModName`.

### 6. Runtime Icon Picker & Chaves Estáveis (D-14..D-17)

Extensões retrocompatíveis em `CustomKeybindButtonSpec` (`Domain/Editor/LayoutProfile.cs:29-42`):
- `public string? IconKey { get; set; }` (nullable; quando nulo/vazio e `VanillaIconId > 0`, migra logicamente para `"item:Vanilla/{VanillaIconId}"`).
- `public string? Initials { get; set; }` (nullable; `null` = auto-gerar 1–3 letras; `""` = sem sigla; non-empty = trim até 4 chars).

Esquema de chaves estáveis (`Domain/Editor/CustomIconKey.cs`):
- `""` / `"none"` -> sem ícone (usa Sigla + Cor se definida).
- `"item:Vanilla/{id}"` -> item vanilla (ID estável no Terraria 1.4.4.9).
- `"item:{ModName}/{ItemName}"` -> item de mod (`ModContent.TryFind<ModItem>(modName, itemName, out var mi)`).
- `"buff:Vanilla/{id}"` -> buff vanilla.
- `"buff:{ModName}/{BuffName}"` -> buff de mod (`ModContent.TryFind<ModBuff>(modName, buffName, out var mb)`).
- `"atlas:{GlyphName}"` -> glifo autoral de `HudAtlasMap` (ex.: `GlyphJump`, `GlyphGrapple`, `GlyphInteract`, `Star`, `ActionEdit`, `GlyphSmartCursor`, `GlyphLockOn`, etc.).

Carregamento **lazy** seguro para RAM (`SM-A736B`):
- **NÃO** chamar `Main.instance.LoadItem(id)` ou `Main.instance.LoadBuff(id)` em loop para todos os ~5000+ itens/buffs ao abrir o picker!
- Ao abrir o picker, montar apenas um índice leve de **metadados** (`IconEntry`: `Key`, `DisplayName`, `OwnerMod`, `Kind`, `LegacyOrVanillaId`).
  - Itens vanilla: `1 .. ItemID.Count - 1` (`ItemID.Search.GetName(id)` ou `Lang.GetItemNameValue(id)`).
  - Buffs vanilla: `1 .. BuffID.Count - 1` (`BuffID.Search.GetName(id)` ou `Lang.GetBuffName(id)`).
  - Conteúdo de cada mod em `ModLoader.Mods` (exceto `"ModLoader"`): `mod.GetContent<ModItem>()` e `mod.GetContent<ModBuff>()` `[CITED: docs.tmodloader.net]`.
  - Glifos HUD: lista curada de ~20 glifos úteis de `HudAtlasMap` (todos já em RAM no atlas 256×256).
- **Renderizar apenas a página visível** (ex.: grade 6×4 = 24 células): só nesse momento chamar `Main.instance.LoadItem(id)` / `Main.instance.LoadBuff(id)` ou `ModContent.RequestIfExists<Texture2D>(texturePath, out asset, AssetRequestMode.AsyncLoad)` `[CITED: docs.tmodloader.net]`.
- Filtro de segurança para evitar estourar layout/RAM: após carregar, ignorar sprites com `Width > 128 || Height > 128` (cenários/bosses/sheets gigantes). Para sprites animados (ex.: múltiplas frames em vertical), usar frame quadrado `min(w, h)` apenas se `h / w` for inteiro razoável (ou `Rectangle(0, 0, w, Math.Min(w, h))`).

Regra de exibição no botão customizado (`MobileHudRenderer.DrawCustomButton`, `Core/HUD/MobileHudRenderer.cs:189-231`):
- **Se houver ícone/glifo válido resolvido:** desenhar **APENAS o sprite limpo**, sem texto/sigla por cima (D-16).
- **Se não houver ícone válido:** exibir `Initials` (resolvida por `CustomButtonVisuals.ResolveInitials`: auto 1–3 letras se `Initials == null`, vazia se `Initials == ""`, ou até 4 chars se preenchida) sobre o fundo da cor escolhida na **paleta de 12 cores** com cor de texto automática por luminância relativa (escuro `#0A0D12` em fundos claros, claro `#F2F6FC` em fundos escuros).

Sugestão automática inicial (D-15):
- Rankear `IconEntry` em `Domain/Editor` dando prioridade para:
  1. `OwnerMod == selectedButton.ModName` (+100 pontos)
  2. Token exato do `KeybindName` presente em `DisplayName` (+50 pontos)
  3. Substring parcial (+20 pontos)

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Painéis e botões estilo Terraria | Retângulos sólidos `WhitePixel` com 4 bordas manuais | `HudAtlas.DrawPanel` (9-slice) + `HudAtlasMap.BadgePill*` | Já pronto em `Core/Assets/HudAtlas.cs:148-179` |
| Teclado virtual nos campos de busca / rótulo / sigla / renomear | Sistema paralelo de IME | `UniversalModUiSystem.SetTextOwner(ImeTextOwnerKind.KnownModField, ...)` + `Main.GetInputText` | Já testado e integrado ao `ImeDebouncer` |
| Disparo de keybinds de mods | Manipular `Main.keyState` manualmente | `ModKeybindBridge` (`BeginTick`/`FireKeybind`/`EndTick`/`ReleaseOwnedKeys`) | Evita travar teclas presas ao trocar perfil ou sair do mundo |
| Botão de ação no `ModConfig` | Toggle booleano que se auto-reseta | `[CustomModConfigItem(typeof(OpenLayoutEditorConfigElement))]` | Padrão oficial do tModLoader 1.4.4 |
| Serialização JSON atômica | `File.WriteAllText` direto | `LayoutProfileStore.TrySave` (`.tmp` + verify + `File.Move`) | Evita corromper perfis em caso de queda/falta de espaço |

## Common Pitfalls

### Pitfall 1: Usar `TextureAssets.MagicPixel`
- **What goes wrong:** O job de CI em `.github/workflows/build.yml:103-106` falha imediatamente se `MagicPixel` aparecer em `Common/`, `Core/`, `Domain/` ou `tModMobile.cs`.
- **How to avoid:** Sempre usar `HudAtlasMap.WhitePixel` com `HudAtlas.Texture` para grade, guias e sliders.

### Pitfall 2: Carregar todos os itens/buffs de uma vez no Icon Picker
- **What goes wrong:** Chamar `Main.instance.LoadItem(i)` para ~5.400 itens + mods grandes (ex.: Calamity/Overhaul) congela a UI thread e consome dezenas/centenas de MB de RAM no `SM-A736B`.
- **How to avoid:** Indexar apenas metadados (strings/IDs) e carregar `Texture2D` sob demanda **apenas** para os itens visíveis na página atual da grade.

### Pitfall 3: Regredir testes existentes de `LayoutProfileStore`
- **What goes wrong:** Alterar o clamp de `GridSizePx` (`4..64`) ou quebrar a desserialização de JSONs sem os campos novos quebra `LayoutProfileStoreTests.cs`.
- **How to avoid:** Manter clamp `4..64` no `Validate` (ciclar `8/16/32` apenas na UI) e dar defaults seguros/nullable a `ShowGrid`, `Scope`, `LinkedMods`, `IconKey`, `Initials`.

### Pitfall 4: Alterar `HAlign`/`VAlign`/`Left` em painéis de mods ancorados nos cantos
- **What goes wrong:** Centralizar cegamente todos os filhos de um `UIState` quebra HUDs/docks de mods ancorados no canto superior esquerdo ou lateral direita.
- **How to avoid:** Só centralizar containers onde `|HAlign - 0.5f| < 0.05f` (ou pertencentes aos `AlwaysAdaptStateNames`), rejeitando explícitamente `HAlign <= 0.15f || HAlign >= 0.85f`.

### Pitfall 5: Perder o texto `VanillaIconId` legado
- **What goes wrong:** Perfis salvos antes da Fase 07 possuem apenas `VanillaIconId` (int).
- **How to avoid:** Se `IconKey` for null/vazio e `VanillaIconId > 0`, resolver como `"item:Vanilla/{VanillaIconId}"`. Ao selecionar novo ícone no picker, preencher `IconKey` (e opcionalmente zerar `VanillaIconId` se não for item vanilla).

### Pitfall 6: `EndTextEdit` ou `CancelContext` esquecendo o novo estado de busca/gaveta/slider
- **What goes wrong:** Ao cancelar o editor ou alternar Touch ↔ Mouse/KB, o dedo preso no slider ou o foco IME da busca podem ficar travados.
- **How to avoid:** Resetar `_activeSlider`, `_drawerSearchFocused`, `_iconPickerOpen` em `CloseTransientState()` e `ResetContext()`.

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|------------|------------|-----------|---------|----------|
| `git` / `gh` | Push & CI trigger | ✓ | `2.54.0` / `2.95.0` | — |
| `.NET SDK` (local) | Compile/test locally | ✗ | — | GitHub Actions (`ubuntu-latest`, `net8.0`, tML `v2026.10.3.1`) |
| `SM-A736B` + RALauncher | UAT em aparelho real | ✓ | Android 16 / `2400x1080` | — |

## Validation Architecture

> **Nota de ambiente:** `.NET SDK` **não** está instalado localmente (`ENVIRONMENT.md`). Todos os comandos `dotnet test` e `dotnet tModLoader.dll -build` executam exclusivamente via **GitHub Actions (`ubuntu-latest`)** após push na branch `master`.

### Test Framework
| Property | Value |
|----------|-------|
| Framework | xUnit `2.9.3` (`Microsoft.NET.Test.Sdk` `18.13.0`) |
| Project file | `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` (`net8.0`) |
| CI command | `dotnet test tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj -c Release --verbosity normal` |
| Build command | `dotnet tModLoader.dll -tmlsavedirectory "$TML_SAVE" -build "$TML_SAVE/ModSources/tModMobile"` |

### Phase Requirements → Test Map
| Req ID | Behavior | Test Type | Automated Test Suite | File Exists? |
|--------|----------|-----------|----------------------|-------------|
| `D-03` (`BUG-20`) | Cálculo de margens verticais/horizontais equilibradas + clamping em `CurrentSafeArea` + preservação de painéis de canto | unit | `ModUiDomainTests.cs` (estender) | ✅ (estender) |
| `D-07` / `D-09` | Snap de grade (`8`/`16`/`32`), toggle `ShowGrid`, rebind in-place sem perder posição/ícone/cor,Duplicate/Delete de perfil | unit | `EditorSessionStateTests.cs` (estender) | ✅ (estender) |
| `D-10..D-13` | Schema retrocompatível (`Scope`, `LinkedMods`, `ShowGrid`), match flexível (exato > subconjunto máximo > global), filtro de botões de mod inativo | unit | `LayoutProfileStoreTests.cs` (estender) + novo `ProfileMatcherTests.cs` | ✅ / ❌ Wave 0 |
| `D-14..D-16` | Parse/format de `CustomIconKey` (`item:`, `buff:`, `atlas:`, `none`), fallback de `VanillaIconId` legado, auto-sigla (1–3 chars, max 4, vazia), luminância/contraste da paleta de 12 cores, ranking de sugestão | unit | novo `CustomIconKeyTests.cs` | ❌ Wave 0 |
| `D-01/D-02/D-04/D-05` | Build headless `.tmod`, contrato `side = Client`, ausência de `ModPacket`/`MagicPixel`, validação do atlas | CI integration | `.github/workflows/build.yml` | ✅ |
| Visual / UAT | Centralização real no `SM-A736B` (`2400x1080`), barra recolhível, gaveta retrátil, lazy icon picker em runtime | manual-only | RALauncher após download do `.tmod` do CI | — |

### Wave 0 Gaps
- [ ] `tests/tModMobile.Domain.Tests/ProfileMatcherTests.cs` — cobre match exato, subconjunto máximo, empate, mod extra de QoL e fallback global (`D-10`, `D-11`).
- [ ] `tests/tModMobile.Domain.Tests/CustomIconKeyTests.cs` — cobre parse/format, fallback `VanillaIconId`, sigla opcional e contraste de 12 cores (`D-14`, `D-15`, `D-16`).

## Sources

### Primary (HIGH confidence)
- Repo source reads (this session):
  - `Common/Config/MobileConfig.cs`
  - `Core/ModUi/NativeUiAdaptationSystem.cs`
  - `Domain/ModUi/NativeUiAdaptationDomain.cs`
  - `Core/ModUi/UniversalModUiSystem.cs`
  - `Core/Editor/TouchControlsEditorSystem.cs`
  - `Domain/Editor/LayoutProfile.cs`
  - `Domain/Editor/EditorSessionState.cs`
  - `Domain/Editor/ProfileLayoutApplier.cs`
  - `Core/HUD/MobileHudRenderer.cs`
  - `Core/HUD/HudRuntimeBridge.cs`
  - `Core/Assets/HudAtlas.cs`
  - `Domain/Hud/HudAtlasMap.cs`
  - `Core/Touch/TouchEngineSystem.cs`
  - `.github/workflows/build.yml`
  - `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj`
  - `tests/tModMobile.Domain.Tests/LayoutProfileStoreTests.cs`
  - `tests/tModMobile.Domain.Tests/EditorSessionStateTests.cs`
- Official tModLoader docs (`docs.tmodloader.net`):
  - `Terraria.ModLoader.Config.HeaderAttribute`, `CustomModConfigItemAttribute`, `ConfigElement`
  - `Terraria.ModLoader.ModLoader`, `ItemLoader`, `BuffLoader`
  - `Terraria.GameContent.TextureAssets.Buff`, `ModContent.RequestIfExists<T>`, `Mod.Assets.RequestIfExists<T>`

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH — zero dependências novas; tudo já está no repo ou na API oficial tModLoader 1.4.4.9.
- Architecture (`BUG-20` + Editor + Profiles + Icons): HIGH — causa raiz do `BUG-20` comprovada diretamente em código.
- Pitfalls: HIGH — restrições de CI (`MagicPixel`, `ModPacket`, `.NET` só no CI) e RAM do `SM-A736B` verificadas.

**Research date:** 2026-12-27
**Valid until:** 2027-01-26 (estável para tModLoader 1.4.4.9)
