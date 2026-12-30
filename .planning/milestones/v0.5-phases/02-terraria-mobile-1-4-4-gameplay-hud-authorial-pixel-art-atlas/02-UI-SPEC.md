---
phase: "02"
slug: "terraria-mobile-1-4-4-gameplay-hud-authorial-pixel-art-atlas"
status: approved
reviewed_at: "2026-12-25T12:06:24Z"
shadcn_initialized: false
preset: none
created: "2026-12-25"
---

# Phase 02 — UI Design Contract

> Contrato visual e de interação para a HUD de gameplay estilo Terraria Mobile 1.4.4 e o atlas pixel-art autoral do mod `tmod-mobile` (`tModLoader 1.4.4.9+2026.10.3.1`, `net8.0` / FNA / SDL2). Gerado por `gsd-ui-researcher` com base em [02-CONTEXT.md](file:///root/repo/tmod-mobile/.planning/phases/02-terraria-mobile-1-4-4-gameplay-hud-authorial-pixel-art-atlas/02-CONTEXT.md), [02-RESEARCH.md](file:///root/repo/tmod-mobile/.planning/phases/02-terraria-mobile-1-4-4-gameplay-hud-authorial-pixel-art-atlas/02-RESEARCH.md) e [REQUIREMENTS.md](file:///root/repo/tmod-mobile/.planning/REQUIREMENTS.md). Todas as decisões `D-01`..`D-17` estão travadas; nenhuma pergunta pendente.

---

## Design System

| Property | Value |
|----------|-------|
| Tool | `none` (mod de jogo `tModLoader 1.4.4` / FNA / SDL2 — não é aplicação web/React/Tailwind/shadcn) |
| Preset | `not applicable` |
| Component library | Sprites autorais em `Assets/Textures/MobileHudAtlas.png` + `Core/HUD/MobileHudRenderer.cs` (batch único `SamplerState.PointClamp`) |
| Icon library | `Terraria.GameContent.TextureAssets` em runtime (itens, poções, montaria, gancho, `SmartDig`) + glifos pixel-art autorais `16x16` no atlas |
| Font | `Terraria.GameContent.FontAssets.MouseText.Value` (fonte bitmap nativa do Terraria, com sombra/outline escuro `#0A0D12`) |
| Render layer & scale | `LegacyGameInterfaceLayer` (`InterfaceScaleType.None`), inserido imediatamente antes de `"Vanilla: Mouse Text"` — opera direto em pixels de tela usando `CoordinateMapper.ComputeResponsiveScale` e `CurrentSafeArea` |
| Asset generation | `scripts/generate_hud_atlas.py` (Python 3 stdlib `struct` + `zlib`, zero Pillow, excluído do `.tmod` via `buildIgnore`) |

> Nota: `## Component Inventory` foi omitido porque `Tool: none` (sem pacote de design system instalado). O inventário factual de células do atlas autoral está em `## Atlas & Sprite Layout Contract` abaixo.

---

## Spacing Scale

Valores base em **dp** na resolução de referência `1080p` (`CoordinateMapper.ReferenceHeight = 1080f`), sempre múltiplos de `4`, multiplicados em runtime por `CoordinateMapper.ComputeResponsiveScale(viewportHeight)` (clamp `[0.5, 2.5]`) e confinados dentro de `CurrentSafeArea` (`SafeMarginHorizontalPercent = 4.0%`, `SafeMarginVerticalPercent = 3.0%` em `MobileConfig`, com foco no `SM-A736B` `2400x1080`, ~367 DPI):

| Token | Value | Usage |
|-------|-------|-------|
| xs | `4px` (`4dp`) | Gap entre slots da Hotbar (`D-09`), bordas internas de bisel, padding da barra de cooldown |
| sm | `8px` (`8dp`) | Gap entre botões da barra Quick Actions (`D-11`), gap entre `+`/`-` de zoom (`D-14`), offset de labels |
| md | `16px` (`16dp`) | Margem interna dos grupos de HUD em relação às bordas de `CurrentSafeArea`, gap alvo entre botões do arco (`D-12`; `15.4dp`–`25.6dp` nos offsets arredondados para múltiplos de `4dp`) |
| lg | `24px` (`24dp`) | Separação vertical entre clusters distintos (Quick Actions abaixo do minimapa, botões de zoom abaixo de Quick Actions) |
| xl | `32px` (`32dp`) | Separação mínima entre o botão `X` do mapa e indicadores no canto superior direito |
| 2xl | `48px` (`48dp`) | Tamanho base dos slots da Hotbar (`48dp`×`48dp`) e dos botões Quick Actions (`48dp`×`48dp`) |
| 3xl | `64px` (`64dp`) | Tamanho base do botão primário **Jump** (`64dp`, `r=32dp`) e do thumb do joystick de movimento |

**Exceptions (touch ergonomics & 1.4.4 arc fidelity):**
- **`44dp` minimum touch target floor** (escalado por `ResponsiveScale`) para botões primários e utilitários de toque único: botão `X` do mapa fullscreen (`48dp` visual / `>= 44dp` hit), chevron de recolher/expandir a Hotbar (`44dp` hit-rect centrado no ícone), botões opcionais `+`/`-` de zoom (`44dp`×`44dp`).
- **`36dp` minimum touch target floor** para toggles secundários compactos ao redor do joystick Aim/Use (`Aim Only` ↔ `Aim & Use` e `Auto`), com hit-rect expandido para `40dp` quando não houver conflito de vizinhança.
- **Hotbar pitch:** `48dp` de célula visual + `4dp` de gap = **`52dp` pitch** (10 slots + chevron `44dp` + `4dp` gap = `564dp` total linear).
- **Joysticks:** anel base de `168dp` (Movimento) e `144dp` (Aim/Use), mantendo `deadzoneFraction = 0.15f` via `JoystickKinematics.Evaluate`.

---

## Typography

A fonte `FontAssets.MouseText.Value` é uma fonte bitmap única do Terraria (sem variações TTF/weights múltiplos em disco). O contrato declara **3 tamanhos** (razão exata `px / 20px` em `1080p`, escalados por `ResponsiveScale` com clamp `[0.45f, 2.0f]`) e **2 tratamentos visuais de peso** equivalentes (`400` regular com sombra simples `1px` vs `600` ênfase com outline escuro `4-way` + contraste `#FFE07D` / `#FFFFFF`):

| Role | Size (at `1080p`) | Scale Factor | Weight Treatment | Line Height | Usage |
|------|-------------------|--------------|------------------|-------------|-------|
| Micro / Counter | `14px` | `0.70f` | `400` (sombra `1px` `#0A0D12` em `(+1,+1)`) | `1.2` | Contadores de stack na Hotbar (`> 1`), micro-badges de toggle (`AIM`, `USE`, `AUTO`) |
| Label / Cooldown | `16px` | `0.80f` | `600` (outline `4-way` `#0A0D12` + cor sólida) | `1.2` | Segundos restantes de Potion Sickness (`42s`), rótulo `X` fallback do mapa, indicadores curtos de `+`/`-` |
| Heading / Emphasis | `20px` | `1.00f` | `600` (outline `4-way` `#0A0D12` + cor sólida) | `1.2` | Cabeçalhos/dicas pontuais de HUD e fallback textual de status (nunca texto longo sobre gameplay) |

> Nota de clamp da fonte: o clamp tipográfico `[0.45f, 2.0f]` segue intencionalmente o padrão já adotado em `Core/Debug/DiagnosticOverlaySystem.cs:102` (em vez de `CoordinateMapper`'s `[0.5f, 2.5f]`) para preservar legibilidade dos micro-labels em `720p` (`0.70f * 0.667 ≈ 0.47f`) e evitar texto excessivamente grande acima de `200%` em telas ultra-high-DPI. A geometria da HUD continua usando `CoordinateMapper` `[0.5f, 2.5f]`.

> Nota para `ModConfig` (`Common/Config/MobileConfig.cs`): rótulos e descrições continuam renderizados pela tela nativa do tModLoader em line-height `1.5` (não alterada na Fase 2). Para evitar alocações no `.NET 10.0.4` ARM64 durante chefes, strings de stack e cooldown (`"0s"`..`"120s"`) devem ser pré-cacheadas na inicialização.

---

## Color

Estética travada por `D-05`, `D-07` e `D-08`: **translúcido escuro pixel-art** estilo Terraria Mobile 1.4.4, com borda clara fina, bisel interno escuro e **opacidade padrão `65%` em repouso / `90%` pressionado**.

| Role | Value | Alpha / Opacity Contract | Usage |
|------|-------|--------------------------|-------|
| Dominant (60%) | `#12161E` (`rgba(18, 22, 30, 255)` no PNG base) | Fill efetivo = `255 × opacity`: Idle `ControlsOpacity` (`0.65f` = `65%` literal); Pressed `Clamp(ControlsOpacity + 0.25f, ControlsOpacity, 1.0f)` (`0.90f` = `90%` literal) | Preenchimento de anéis de joystick, bases circulares de ação, slots da Hotbar, botões Quick Actions, toggles, zoom `+/-` e botão `X` do mapa |
| Secondary (30%) | `#D7E1F0` (`rgba(215, 225, 240, 255)` no PNG base) + bisel `#0A0D12` + glifos `#F2F6FC` | Borda/bisel em camada própria multiplicada por `min(1.0f, opacity + 0.20f)` (`0.85f` idle / `1.00f` pressed); glifos inativos usam `opacity` (`0.65f` / `0.90f`); outline de texto sempre `1.0f` alpha | Borda externa pixel-art `1px`, sombra de bisel interno `1px`, glifos autorais inativos, linha guia pontilhada do Grapple inativo e texto de labels/contadores |
| Accent (10%) | `#F5C542` (borda/anel) / `#FFE07D` (preenchimento/brilho/glifo ativo) | `0.95f`–`1.0f` quando estado ativo está ligado | **Exclusivamente** os elementos listados em *Accent reserved for* abaixo |
| Semantic — Cooldown | `#D94A4A` (sprite branco alpha `255` tintado `0.68f`, efetivo `rgba(217, 74, 74, 173)`) + texto `#FFFFFF` | Overlay radial `0.68f` alpha (independente de `ControlsOpacity`) com segundos em `#FFFFFF` + outline `#0A0D12` | Apenas cooldown bloqueante de **Potion Sickness** (`BuffID.PotionSickness`) no botão Quick Heal |
| Semantic — Debuff Info | `#4A90E2` (sprite branco alpha `255` tintado `0.45f`, efetivo `rgba(74, 144, 226, 115)`) | Barra inferior sutil `0.45f` alpha (independente de `ControlsOpacity`) | Apenas indicador não-bloqueante de **Mana Sickness** (`BuffID.ManaSickness`) no botão Quick Mana |

> **Fórmula inequívoca de alpha (`D-07`):** os sprites base do atlas armazenam o RGB cheio com **alpha `255`** (sem pré-multiplicar a opacidade de repouso no PNG). O renderer multiplica o preenchimento `#12161E` diretamente por `opacity` (`0.65f` idle / `0.90f` pressed) e a camada/overlay de borda `#D7E1F0` por `min(1.0f, opacity + 0.20f)` (`0.85f` idle / `1.00f` pressed) no mesmo `SpriteBatch`, garantindo que `ControlsOpacity` corresponda literalmente à opacidade efetiva em tela.

**Accent reserved for (`#F5C542` / `#FFE07D`):**
1. Moldura dourada do slot selecionado da Hotbar (`player.selectedItem`).
2. Thumb knob dourado do joystick Aim/Use quando operando em modo **`Aim & Use`** (`D-03`, `D-08`).
3. Thumb knob / linha guia / retícula dourada do **Grapple** durante arraste aim-and-release (`D-13`).
4. Anel dourado do botão **Mount** enquanto `player.mount.Active == true` (`D-08`).
5. Anel dourado do botão **Smart Cursor** enquanto `Main.SmartCursorIsUsed == true` (ou estado ativo `SmartCursorWanted`).
6. Anel dourado do botão **Lock-On** e retícula pixel-art no mundo sobre o NPC alvo travado.
7. Moldura/badge dourado dos toggles **`Aim & Use`** e **`Auto`** quando ativos (`D-03`, `D-04`).

> **Proibido:** usar dourado em botões ociosos, fundos de painel ou no joystick de movimento em repouso.
> **Contraste:** `#F2F6FC` sobre `#12161E` > `15:1`; `#FFE07D` sobre `#12161E` > `11:1`; `#FFFFFF` com outline `#0A0D12` sobre `#D94A4A` >= `4.5:1` mesmo sobre céu/neve.

---

## Copywriting Contract

Strings curtas em **inglês** para manter consistência com `Common/Config/MobileConfig.cs` da Fase 1 (labels de HUD são micro-etiquetas ou apenas ícones `TextureAssets` + glifo do atlas).

| Element | Copy |
|---------|------|
| Primary CTA / Action Labels | `Jump`, `Grapple`, `Interact`, `Smart Cursor`, `Lock-On`, `Quick Heal`, `Quick Mana`, `Quick Buff`, `Mount` (identificados visualmente por ícones; texto usado em acessibilidade/rótulos internos) |
| Aim Mode Quick Toggle | `Aim Only` ↔ `Aim & Use` (badge compacto: `AIM` / `USE`) |
| Auto-Swing Quick Toggle | `Auto-Swing` (badge compacto: `AUTO`; dourado quando ativo em `Aim & Use`) |
| Hotbar Collapse Toggle | `Collapse Hotbar` ↔ `Expand Hotbar` (fallback de acessibilidade/tooltip para `GlyphChevron`) |
| Map Close & Zoom Buttons | `X` (fechar mapa fullscreen), `+` (zoom in), `-` (zoom out) |
| `ModConfig` Labels (Phase 2) | `Controls Opacity` (`0.65f`, range `0.2f`–`1.0f`), `Movement Stick Mode` (`Dynamic` / `Fixed`), `Aim/Use Mode` (`By Item Type` / `Aim Only` / `Aim & Use`), `Auto-Swing / Auto-Use` (`true`), `Hotbar Orientation` (`Horizontal` / `Vertical`), `Grapple Mode` (`Aim & Release` / `One-Tap`), `Show Zoom +/- Buttons` (`false`) |
| Cooldown Format | `"{seconds}s"` (ex.: `42s`, teto de `remainingTicks / 60f`, string cacheada `0..120`) |
| Hotbar Stack Format | `"{stack}"` (ex.: `99`, exibido no canto inferior direito do slot somente quando `item.stack > 1`) |
| Empty state (slot vazio) | Slot translúcido escuro `#12161E` vazio com borda `#D7E1F0` (zero texto, zero `MagicPixel`) |
| Empty state (Quick Action indisponível) | Ícone vanilla preservado em opacidade reduzida (`idleAlpha * 0.54f`, ex.: `35%` no padrão `65%`); sem toast de erro bloqueante |
| Empty state (Lock-On sem alvo) | Botão permanece ocioso sem anel dourado e sem retícula no mundo; toque sem erro |
| Error state (atlas PNG ausente) | Log único em `client.log`: `"MobileHudAtlas failed to load — HUD sprites suspended. Verify Assets/Textures/MobileHudAtlas.png is packaged."` (sem crash e sem fallback `MagicPixel`) |
| Error state (`TextureAssets.Item` não carregado) | Chama `Main.instance.LoadItem(itemType)` com guarda de bounds; enquanto `!asset.IsLoaded`, renderiza slot vazio limpo |
| Destructive confirmation | `None — Phase 2 gameplay HUD performs no destructive data actions.` (Reset de layout pertence à Fase 3; Trash de item pertence à Fase 5) |

---

## Atlas & Sprite Layout Contract

- **Arquivo:** `Assets/Textures/MobileHudAtlas.png` (`256x256` RGBA 8-bit, filter `0`, commitado no git).
- **Gerador:** `scripts/generate_hud_atlas.py` (Python 3 stdlib `struct` + `zlib`, zero Pillow/ImageSharp). Excluído do `.tmod` via `buildIgnore = ..., scripts/*` em `build.txt`.
- **Carregamento:** `ModContent.Request<Texture2D>("tModMobile/Assets/Textures/MobileHudAtlas", AssetRequestMode.AsyncLoad)` (nunca `ImmediateLoad` em `Mod.Load()`). Verificar `asset.IsLoaded` antes de desenhar.
- **Regras de rendering (`D-06`):** `SpriteBatch.End()` → `Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity)` → desenhar toda a HUD em **um único batch** → restaurar estado vanilla no bloco `finally`. **Zero** referências a `TextureAssets.MagicPixel` em `Core/HUD/`. **Zero** assets de APK oficial.
- **Gutter:** mínimo `2px` transparentes entre sprites adjacentes para impedir texture bleed em escalas fracionárias.
- **Alpha no PNG:** fills (`#12161E`) e bordas (`#D7E1F0`) são gravados com **alpha `255`** (RGB puro) para que o tint em runtime aplique `ControlsOpacity` (`0.65f` idle / `0.90f` pressed) no fill e `min(1.0f, opacity + 0.20f)` (`0.85f` idle / `1.00f` pressed) na borda conforme `## Color`.

| Sprite ID (`HudAtlasMap`) | Rect `(x, y, w, h)` | Purpose |
|---------------------------|---------------------|---------|
| `JoystickBase` | `(0, 0, 64, 64)` | Anel base translúcido escuro com borda `#D7E1F0` `1px` e bisel interno `#0A0D12` |
| `JoystickThumb` | `(66, 0, 32, 32)` | Knob padrão (Movimento, Aim Only, Grapple em repouso) |
| `JoystickThumbGold` | `(100, 0, 32, 32)` | Knob dourado ativo (`Aim & Use`, Grapple arrastando) |
| `CircleBtnBase` | `(134, 0, 48, 48)` | Base circular para Jump, Grapple, Interact e Quick Actions |
| `CircleBtnGoldRing` | `(184, 0, 48, 48)` | Anel dourado `#F5C542` sobreposto para estado ativo |
| `WhitePixel` | `(248, 0, 4, 4)` | Texel branco sólido tintável para barras/retângulos sem `MagicPixel` |
| `HotbarSlot` | `(0, 66, 40, 40)` | Moldura quadrada arredondada para slot da Hotbar (`D-09`) |
| `HotbarSlotGold` | `(42, 66, 40, 40)` | Moldura dourada para `player.selectedItem` (`D-08`) |
| `SmallBtnBase` | `(84, 66, 32, 32)` | Base quadrada arredondada para Smart Cursor, Lock-On, toggles, chevron, Zoom `+/-`, Map `X` |
| `SmallBtnGoldRing` | `(118, 66, 32, 32)` | Anel dourado `#F5C542` para botões pequenos ativos |
| `CooldownTrack` | `(152, 66, 32, 8)` | Fundo da barra horizontal de cooldown / Mana Sickness |
| `CooldownFill` | `(152, 76, 32, 8)` | Preenchimento branco tintável da barra de cooldown |
| `StickCenterCross` | `(186, 66, 16, 16)` | Mira central sutil dentro da base do joystick |
| `CooldownRadial_0..7` | `(i * 18, 108, 16, 16)` (`i=0..7`) | 8 frames radiais pixel-art (`12.5%`..`100%`) para Potion Sickness |
| `GlyphJump` | `(0, 128, 16, 16)` | Seta/chevron duplo para cima |
| `GlyphGrapple` | `(18, 128, 16, 16)` | Garra de gancho (fallback quando item não carregado) |
| `GlyphInteract` | `(36, 128, 16, 16)` | Ícone de mão/interação contextual |
| `GlyphSmartCursor` | `(54, 128, 16, 16)` | Colchetes de cursor inteligente (fallback/sobreposição) |
| `GlyphLockOn` | `(72, 128, 16, 16)` | Mira losangular de travamento de alvo |
| `GlyphAimOnly` | `(90, 128, 16, 16)` | Retícula limpa (`Aim Only`) |
| `GlyphAimAndUse` | `(108, 128, 16, 16)` | Retícula + lâmina (`Aim & Use`) |
| `GlyphAutoSwing` | `(126, 128, 16, 16)` | Arco duplo contínuo (`Auto-Swing`, badge `AUTO`) |
| `GlyphChevron` | `(144, 128, 16, 16)` | Chevron de recolher/expandir Hotbar (rotacionado conforme orientação; fallback de acessibilidade: `Collapse Hotbar` / `Expand Hotbar`) |
| `GlyphZoomIn` | `(162, 128, 16, 16)` | Glifo pixel-art `+` |
| `GlyphZoomOut` | `(180, 128, 16, 16)` | Glifo pixel-art `-` |
| `GlyphMapClose` | `(198, 128, 16, 16)` | Glifo pixel-art `X` |
| `GrappleReticle` | `(216, 128, 16, 16)` | Retícula final da linha guia do Grapple (`D-13`) |
| `GrapplePreviewDot` | `(234, 128, 6, 6)` | Ponto pixelado com sombra para linha guia do Grapple |
| `LockOnReticle` | `(0, 148, 32, 32)` | Retícula dourada em cantos desenhada no mundo sobre o NPC travado |
| `BadgePill` | `(34, 148, 48, 20)` | Moldura pill compacta para indicador `AIM` / `USE` / `AUTO` |
| `BadgePillGold` | `(84, 148, 48, 20)` | Moldura pill dourada para estado ativo |
| *Reserved (Phases 3–5)* | `(0, 182, 256, 74)` | Espaço transparente reservado para Editor (Fase 3), Virtual Cursor / Long-Press Ring (Fase 4) e painéis 9-slice (Fase 5) |

---

## HUD Layout & Ergonomics Contract

Todas as coordenadas partem de `safe = TouchEngineSystem.CurrentSafeArea` e `s = TouchEngineSystem.CurrentResponsiveScale` (no `SM-A736B` `2400x1080`, `s = 1.0`, `safe = (96, 32.4, 2208, 1015.2)`). Cada retângulo é calculado em `Domain/Hud/HudLayoutBuilder.cs` (testável em xUnit com garantia de zero sobreposição e confinamento em `safe`).

### 0. Hierarquia Visual e Ancoragem Focal
- **Âncora focal primária:** centro aberto do mundo e personagem do jogador (máxima área visual livre durante combate e exploração).
- **Âncoras periféricas:** Action Arc no canto inferior direito e moldura dourada do slot selecionado na Hotbar no topo esquerdo.
- **Ordem de hierarquia visual (maior → menor destaque):**
  1. Estados ativos dourados (`#F5C542` / `#FFE07D`) e retículas no mundo (`Lock-On` e guia/retícula do `Grapple`);
  2. Contagem regressiva de **Potion Sickness** (`#D94A4A` radial + segundos `#FFFFFF` com outline `#0A0D12`);
  3. Controles ociosos em `65%` de opacidade (`ControlsOpacity`, borda em `85%`);
  4. Fantasma do joystick dinâmico de movimento em `35%` (`ControlsOpacity * 0.54f`).

### 1. Touch Hotbar (`D-09`, `D-10`)
- **Horizontal (padrão):** ancorada em `(safe.X, safe.Y)`. 10 slots `48dp`×`48dp` com gap `4dp` (`516dp` largura) + botão chevron `44dp`×`48dp` à direita com gap `4dp` = `564dp`×`48dp`.
- **Vertical (`MobileConfig`):** ancorada em `(safe.X, safe.Y)`. 10 slots `48dp`×`48dp` com gap `4dp` (`516dp` altura) + chevron `48dp`×`44dp` abaixo com gap `4dp` = `48dp`×`564dp`.
- **Estado inicial:** sempre **expandida** (10 slots visíveis). Quando recolhida, mostra apenas o slot selecionado (`player.selectedItem`, ou slot `0` se fora de `0..9`) + o chevron para expandir (`96dp` de largura/altura total).
- **Camada:** todo o bounding rect dos slots visíveis e do chevron reivindica `TouchLayer.Hud` (zero vazamento de clique para o mundo).

### 2. Joystick de Movimento (`D-01`, `D-02`)
- **Base visual:** `168dp` de diâmetro (`r = 84dp`); thumb `64dp`; raio efetivo de arraste `72dp`; `deadzone = 0.15f`.
- **Modo `Dynamic` (padrão):** a zona de captura é o quadrante inferior esquerdo aberto (`x ∈ [safe.X, vp.ScreenWidth * 0.45]`, ou `[safe.X + 56dp, vp.ScreenWidth * 0.45]` se Hotbar estiver `Vertical`; `y ∈ [vp.ScreenHeight * 0.42, vp.ScreenHeight]`). Enquanto nenhum dedo controla o movimento, renderiza a base fantasma em posição de repouso `(safe.X + 128dp, safe.Bottom - 128dp)` a **35% de opacidade** (hint sutil); ao tocar, o centro salta exatamente para o ponto do `Down` e sobe para `90%`.
- **Modo `Fixed` (`MobileConfig`):** centro fixo em `(safe.X + 128dp, safe.Bottom - 128dp)`, capturando dentro de raio `104dp`.

### 3. Joystick Aim/Use & Action Arc (`D-03`, `D-04`, `D-12`, `D-13`)
Seja `(Ax, Ay) = (safe.Right - 180dp, safe.Bottom - 108dp)` o centro do joystick **Aim/Use** (`144dp` de diâmetro, `r = 72dp`, thumb `60dp`, raio efetivo `64dp`, `deadzone = 0.15f`):

| Control | Anchor Offset from `(Ax, Ay)` | Visual Size | Hit Target | Gap to Aim Ring | Notes |
|---------|-------------------------------|-------------|------------|-----------------|-------|
| **Aim/Use Stick** | `(0, 0)` | `144dp` (`r=72dp`) | `r=80dp` | — | Thumb dourado quando `Aim & Use` ativo |
| **Jump** | `(+108dp, +56dp)` | `64dp` (`r=32dp`) | `r=36dp` (`72dp`) | `17.7dp` | Embaixo-direita; hold mantém asas/botas |
| **Grapple** | `(-104dp, -68dp)` | `60dp` (`r=30dp`) | `r=34dp` | `22.3dp` | Acima-esquerda; stick aim-and-release com linha guia (`D-13`) ou one-tap |
| **Interact** | `(+112dp, -28dp)` | `56dp` (`r=28dp`) | `r=32dp` | `15.4dp` | Ao lado (baús, portas, NPCs, pylons, estações) |
| **Smart Cursor** | `(-36dp, -112dp)` | `40dp` (`r=20dp`) | `r=22dp` (`44dp`) | `25.6dp` | Menor acima; ícone `TextureAssets.SmartDig` + anel dourado quando ativo |
| **Lock-On** | `(+36dp, -112dp)` | `40dp` (`r=20dp`) | `r=22dp` (`44dp`) | `25.6dp` | Menor acima; cicla/trava NPC hostil mais próximo |
| **Aim Mode Toggle** | `(-108dp, +8dp)` | `40dp`×`36dp` | `44dp`×`40dp` | `16.0dp` | Alterna `Aim Only` ↔ `Aim & Use` (`D-03`) |
| **Auto-Swing Toggle** | `(-96dp, +64dp)` | `40dp`×`36dp` | `44dp`×`40dp` | `16.8dp` | Liga/desliga auto-swing/auto-use em `Aim & Use` (`D-04`); canto mais próximo `(-76, +46)` → `sqrt(76² + 46²) - 72 ≈ 16.8dp` |

> **Verificação de margem inferior e zero sobreposição:** `Jump` bottom = `safe.Bottom - 108 + 56 + 32 = safe.Bottom - 20dp` (`-16dp` hit-rect). `Auto-Swing` bottom = `safe.Bottom - 108 + 64 + 18 = safe.Bottom - 26dp` (`-24dp` hit-rect). Zero sobreposição visual ou de hit-rect entre quaisquer pares do Action Arc (menores folgas: `Interact ↔ Aim Ring` com `15.4dp` visual / `3.4dp` hit-rect; `Jump ↔ Aim Ring` com `17.7dp` visual / `5.7dp` hit-rect). Todos os controles permanecem inteiramente dentro de `CurrentSafeArea`.

### 4. Quick Actions Bar & Optional Zoom Buttons (`D-11`, `D-14`)
- **Quick Actions (`Quick Heal`, `Quick Mana`, `Quick Buff`, `Mount`):** barra horizontal compacta `1×4` (`4 * 48dp + 3 * 8dp = 216dp` × `48dp`), alinhada à direita em `safe.Right`, posicionada `24dp` (`lg`) abaixo da borda inferior do minimapa (`Main.miniMapY + Main.miniMapHeight + 24dp * s` quando `Main.mapEnabled && Main.mapReady && Main.mapStyle == 1`; caso contrário, `safe.Y + 16dp * s`).
- **Botões Zoom `+`/`-` (`ShowZoomButtons`, padrão `false`):** par horizontal `44dp`×`44dp` com gap `8dp` (`96dp`×`44dp`), alinhado à direita em `safe.Right`, `24dp` (`lg`) abaixo da barra Quick Actions. Passo de `±0.25f` em `Main.GameZoomTarget` (clamp `[1.0f, 2.0f]`).
- **Folga vertical verificada em `1280x720` (`s = 0.667`, `safe.Height = 676.8px`):** minimapa + Quick Actions (`24dp`) + Zoom opcional (`24dp`) encerram perto de `y ≈ 296px`; o topo visual do Action Arc (`Smart Cursor` / `Lock-On` em `safe.Bottom - 240dp * 0.667 ≈ 538.4px`) deixa **`≈ 242px` livres** sem sobreposição (e `≈ 241px` até o topo do hit-rect em `537.1px`).

### 5. Minimap & Fullscreen Map (`D-15`)
- **Minimapa (gameplay):** retângulo `(Main.miniMapX, Main.miniMapY, Main.miniMapWidth, Main.miniMapHeight)` quando `Main.mapEnabled && Main.mapReady && Main.mapStyle == 1` reivindica `TouchLayer.Map`.
- **Mapa Fullscreen (`Main.mapFullscreen == true`):**
  - Botão `X` de fechar: `48dp`×`48dp` (`>= 44dp` hit), posicionado em `(safe.Right - 48dp, safe.Y)`, reivindicado em `TouchLayer.Hud` e desenhado via `ModSystem.PostDrawFullscreenMap` (preservando `100%` dos `ModMapLayer`).
  - Restante da tela: reivindicado em `TouchLayer.Map` (`1` dedo = pan; `2` dedos = pinch-to-zoom).

---

## Interaction & Gesture State Contract

Cobrindo integralmente `D-01`..`D-17` e os contratos herdados da Fase 1:

1. **Prioridade e Posse Multi-Touch (`INPT-02` + `HudControlId`):**
   - `FingerRouter` mantém posse exclusiva por `fingerId` (`Editor > UI > HUD > Map > World`).
   - `HudRuntimeBridge` mantém mapa adicional `Dictionary<long, HudControlId>` para permitir uso simultâneo real (ex.: Movimento + Aim/Use + Jump + Hotbar) sem cross-talk entre controles.
   - `hasHudClaim` inclui `TouchLayer.Hud || TouchLayer.Editor || TouchLayer.Map` → garante `Main.LocalPlayer.mouseInterface = true` e bloqueia cliques acidentais no mundo.
   - Quando `ShowDiagnosticOverlay == true`, `HudClaimTestRect` é mantido apenas se não conflitar com o botão `X` / Quick Actions (ou posicionado abaixo de Quick Actions).

2. **Movimento (`D-01`, `D-02`):**
   - Injeta direção em `PlayerInput.Triggers.Current.{Left, Right, Up, Down, Jump}` dentro de `ModSystem.PostUpdateInput()` (antes de `doubleTapCardinalTimer` e da inversão nativa de `Confused`), preservando `Triggers.Old` para detecção fiel de bordas.
   - **Swipe-up / Hold-up:** cruzar limiar vertical negativo (`y <= -0.60f` ou velocidade de swipe-up) aciona `Jump` (pular/voar).
   - **Swipe-down:** cruzar limiar vertical positivo (`y >= 0.70f`) aciona `Down` (cair de plataformas via comportamento nativo; respeita `Frozen`/`Stoned`/`Webbed`).
   - **Double-tap lateral (dash):** dois toques/inclinações laterais rápidas na mesma direção dentro da janela de `300ms` (em `MovementStickLogic`) pulsam `neutral → dir → neutral → dir` em `Triggers.Current`, disparando `Player.doubleTapCardinalTimer[2/3]` tanto para dashes vanilla quanto de mods.
   - **Debuffs:** nunca inverter `MoveX` manualmente nem forçar `velocity`/`fallThrough` quando `Player.frozen || Player.stoned || Player.webbed`.

3. **Aim/Use Stick (`D-03`, `D-04`):**
   - Modo padrão `By Item Type` via `ItemUseClassifier` puro:
     - `AimAndUse`: `pick > 0 || axe > 0 || hammer > 0 || damage > 0 || fishingPole > 0 || channel || ((createTile >= 0 || createWall >= 0) && !isTorch)`.
     - `AimOnly`: `type == 0 || isTorch || healLife > 0 || healMana > 0 || mountType >= 0 || (buffType > 0 && consumable && damage <= 0) || (consumable && damage <= 0 && createTile < 0 && createWall < 0)` (fallback seguro para desconhecidos).
   - Toggle rápido no HUD alterna override de sessão entre `Aim Only` ↔ `Aim & Use`.
   - `Auto-Swing` vem ligado em `Aim & Use`; itens com `!autoReuse && !channel` recebem pulso `releaseUseItem = true` + `controlUseItem = true` em `MobileControlPlayer.SetControls()` quando `itemAnimation == 0 && reuseDelay == 0`.
   - Direção do stick é projetada com `CoordinateMapper.WorldToScreen` (respeitando `CameraZoom` e `gravDir == -1`) para `Main.mouseX/Y` e `PlayerInput.MouseX/Y`.

4. **Grapple (`D-13`):**
   - **`AimAndRelease` (padrão):** `Down` trava `HudControlId.Grapple`; arrastar fora da deadzone desenha **linha guia pontilhada pixel-art** (`GrapplePreviewDot` + `GrappleReticle`) do jogador até o alcance estimado; `Up` posiciona `Main.mouseX/Y` na direção arrastada (ou na última direção de mira/movimento caso seja toque rápido sem arraste) e pulsa `Triggers.Current.Grapple = true`.
   - **`OneTap` (`MobileConfig`):** dispara imediatamente no `Down` na direção atual de mira/movimento.

5. **Pinch-to-Zoom em `World` (`D-14`):**
   - Usa `GestureRecognizer.ComputePinchDelta(ActiveFingers, CurrentResponsiveScale, TouchLayer.World)` (filtro por `TouchLayer` isolando `World` de `Map`).
   - Sempre que `worldFingerCount >= 2` (até todos os dedos de mundo levantarem), **`InputInjector` suprime `Main.mouseLeft`** para que o jogador não mine nem dispare durante o zoom.
   - `Main.GameZoomTarget` é clamped em `[1.0f, 2.0f]`.

6. **Minimap & Fullscreen Map (`D-15`):**
   - `Tap` rápido no minimapa define `Main.mapFullscreen = true` (inicializando `Main.mapFullscreenPos = player.Center / 16f` se inválido `< 0`).
   - No mapa fullscreen: `1` dedo faz pan (`mapFullscreenPos -= delta / Max(0.5f, mapFullscreenScale)`, clamped em `[10, maxTiles - 10]`); `2` dedos fazem pinch-to-zoom (`mapFullscreenScale` clamped em `[1f, 16f]`).
   - `Main.mouseLeft`, `Main.mouseRight` e scroll sintéticos são suprimidos durante pan/pinch em `TouchLayer.Map`.
   - Botão `X` (`TouchLayer.Hud`) fecha `Main.mapFullscreen = false`. `Main.DrawMap` nunca é substituído, preservando `ModMapLayer`.

7. **Auto-Hide (`D-16`):**
   - Fonte única de verdade: `HudVisibilityPolicy.ShouldShowGameplayHud(ctx)` usada tanto por `MobileHudRenderer` quanto por `TouchEngineSystem.HitTest()`.
   - Oculta a HUD de gameplay se **qualquer** condição for verdadeira:
     1. `!config.Enabled` ou `CurrentMode != InputMode.Touch`
     2. `Main.gameMenu`
     3. `Main.playerInventory`
     4. `Main.mapFullscreen` (exibe apenas o botão `X` via `PostDrawFullscreenMap`)
     5. `Main.drawingPlayerChat`
     6. `Main.LocalPlayer.talkNPC >= 0` ou `Main.LocalPlayer.chest != -1`
     7. `Main.InGameUI?.CurrentState != null`
   - Mantém a HUD visível durante HUDs passivas de mods (ex.: barras de Rage/Adrenaline do Calamity).

8. **Ocultação do Cursor em Touch Mode (`D-17`):**
   - Enquanto `TouchEngineSystem.CurrentMode == InputMode.Touch && config.Enabled && !ForceShowVirtualCursor`:
     - `On_Main.DrawCursor` não chama `orig`.
     - `On_Main.DrawThickCursor` retorna `Vector2.Zero`.
     - Sincronização por borda define `Main.instance.IsMouseVisible = false` e `SDL.SDL_ShowCursor(SDL.SDL_DISABLE)` (em `try/catch`).
   - Ao voltar automaticamente para `InputMode.MouseKeyboard`, ao desativar `config.Enabled`, ou em `Unload()`, restaura `Main.instance.IsMouseVisible` e `SDL.SDL_ShowCursor` ao estado prévio.
   - `Main.mouseX`/`Main.mouseY` continuam sendo atualizados normalmente (tooltips `Vanilla: Mouse Text`, cliques de menu e mira não quebram).
   - Propriedade pública `public static bool ForceShowVirtualCursor { get; set; } = false;` preparada para o Virtual Cursor/Hover Fallback da Fase 4.

---

## Opacity & Visual State Matrix

| Control State | Fill / Border Opacity (default `ControlsOpacity = 0.65f`) | Ring / Frame Tint | Icon / Glyph Treatment |
|---------------|-----------------------------------------------------------|-------------------|------------------------|
| Idle (default) | Fill `ControlsOpacity` (`65%`) / Borda `min(1.0f, ControlsOpacity + 0.20f)` (`85%`) | `#D7E1F0` (borda padrão) | `#F2F6FC` / `TextureAssets` `1.0` tint |
| Pressed / Held | Fill `Clamp(ControlsOpacity + 0.25f, ControlsOpacity, 1.0f)` (`90%`) / Borda `min(1.0f, pressedOpacity + 0.20f)` (`100%`) | `#D7E1F0` ou `#F5C542` se ativo | Escala sutil `0.94f` (feedback tátil visual sem blur) |
| Active Toggle / Selected Slot / Mount | `min(1.0f, ControlsOpacity + 0.20f)` (`85%`) — enquanto pressionado usa `90%` fill / `100%` borda | `#F5C542` (anel/moldura dourada) | `#FFE07D` glifo ou `TextureAssets` em brilho pleno |
| Movement Dynamic Ghost (sem toque) | `ControlsOpacity * 0.54f` (`35%`) | `#D7E1F0` suave | Base + thumb centrados como pista visual discreta |
| Quick Action sem item disponível | `ControlsOpacity` (`65%` base) / `ControlsOpacity * 0.54f` (`35%` ícone) | `#D7E1F0` | Ícone esmaecido (mantém slot clicável) |
| Potion Sickness Ativo (Quick Heal) | Base normal + radial `CooldownRadial_0..7` (`#D94A4A` @ `68%`, efetivo `rgba(217, 74, 74, 173)`) | `#D94A4A` sutil na barra | Segundos `"{n}s"` em `#FFFFFF` com outline `#0A0D12` |
| Mana Sickness Ativo (Quick Mana) | Base normal + barra inferior `4dp` (`#4A90E2` @ `45%`, efetivo `rgba(74, 144, 226, 115)`) | `#D7E1F0` | Ícone normal (não bloqueante) |
| Disabled / Auto-Hidden | `0%` (não desenhado e não reivindicado no `HitTest`) | — | — |

---

## Registry Safety

| Registry | Blocks Used | Safety Gate |
|----------|-------------|-------------|
| shadcn official | `none` (`Tool: none` — mod `tModLoader 1.4.4` / FNA) | not applicable |
| Third-party registries | `none` (zero pacotes NuGet/npm/pip adicionados na Fase 2) | not applicable |

---

## UI Considerations

> Derived from `ui-consideration-probe.cjs` (9 elements `E1`..`E9`, 45 applicable considerations, 0 unclassified). Under `--auto`, contract-backed rules are promoted to `resolved (explicit)` and visual/on-device runtime states remain `resolved (backstop)` (never auto-dismissed).

### Resolved (`verification: explicit`)
- **E1 / E2 / E3 / E4 / E5 / E6 / E7 / E8 / E9 — loading:** While `MobileHudAtlas.png` is still loading via `AssetRequestMode.AsyncLoad`, `MobileHudRenderer` skips drawing cleanly without `MagicPixel` fallback or exceptions; while an item icon (`TextureAssets.Item[type]`) is unloaded, `HudAtlas.GetItemTexture` calls `Main.instance.LoadItem(type)` once and renders the empty slot frame until loaded.
- **E1 / E2 / E3 / E4 / E5 / E6 / E7 / E8 / E9 — error:** If `MobileHudAtlas` fails to load or throws during draw, `MobileHudSystem` logs a single error (`MobileHudAtlas failed to load. Verify Assets/Textures/MobileHudAtlas.png is packaged.`), restores `SpriteBatch` in `finally`, and never leaves the OS cursor stuck hidden (`Unload()` / `MouseKeyboard` restores `IsMouseVisible` and `SDL_ShowCursor`).
- **E4 — empty / partial:** When a Quick Action has no usable potion or mount in inventory (or `QuickHeal_GetItemToUse()` returns null), the button renders the fallback vanilla icon (e.g., `HealingPotion`, `ManaPotion`, `IronskinPotion`, `SlimySaddle`) at reduced opacity and does not crash on click.
- **E5 — empty / populated:** Empty hotbar slots (`item.type == 0`) render the translucent slot frame with no icon or stack label; populated slots (`item.stack > 1`) show the cached stack string and golden border frame when `i == player.selectedItem`.
- **E7 — empty / populated:** If `Main.mapEnabled` or `Main.mapReady` is false (or `Main.mapStyle != 1`), minimap hit-testing stays inactive; when fullscreen map opens, `Main.mapFullscreenPos` initializes to `player.Center / 16f` (never `(-1, -1)`) and clamps within `[10, maxTiles - 10]`, preserving all third-party `ModMapLayer` icons.
- **E8 — overflow:** Auto-hide policy `HudVisibilityPolicy.ShouldShowGameplayHud` applies identically in both `ModifyInterfaceLayers` and `TouchEngineSystem.HitTest()`, preventing hidden controls from intercepting touches when menus, inventory, map, chat, NPC dialogue, chests, or `Main.InGameUI.CurrentState` open.
- **E9 — empty / partial:** Every Phase 2 `MobileConfig` field has a valid default (`ControlsOpacity = 0.65f`, `MovementStickMode = Dynamic`, `AimUseMode = ByItemType`, `AutoSwingEnabled = true`, `HotbarOrientation = Horizontal`, `GrappleMode = AimAndRelease`, `ShowZoomButtons = false`) with `[Range]` clamps.

### Backstop Checks (`verification: backstop`)
- **E1 — long-text:** Dynamic/fixed movement stick has no prose label; verify no overlap with safe-area edges at `720p`–`1080p`.
- **E2 — overflow / long-text:** Compact HUD mode badges (`AIM`, `USE`, `AUTO`) stay contained inside `36dp`–`40dp` toggle buttons at `2400x1080` and `1280x720`.
- **E3 — long-text:** Action Arc glyphs (`Jump`, `Grapple`, `Interact`, `Smart Cursor`, `Lock-On`) fit inside circular bases without clipping; grapple preview dots terminate cleanly at range/edge.
- **E4 — populated / partial / overflow / long-text:** Quick Actions bar fits right side below minimap without clipping `Potion Sickness` countdown text (`"{seconds}s"`), including 3-digit seconds or mod-extended durations (`999s`).
- **E5 — overflow / long-text:** 10-slot Horizontal (`564dp`) and Vertical (`516dp`) hotbars stay strictly inside `CurrentSafeArea` from `1280x720` to `2400x1080`, and large stack counts (`9999`) do not overflow slot bounds.
- **E6 — populated / long-text:** Pinch-to-zoom remains smooth within `[1.0f, 2.0f]` without accidental weapon swings; optional `+`/`-` buttons align cleanly below Quick Actions without clipping.
- **E7 — long-text:** Accessibility fallback labels for symbolic glyphs (`GlyphMapClose` = `Close Map`, `GlyphZoomIn` = `Zoom In`, `GlyphZoomOut` = `Zoom Out`, `GlyphChevron` = `Collapse Hotbar` / `Expand Hotbar`) remain consistent across code/docs and the `X` close button remains reachable in `CurrentSafeArea`.
- **E8 — long-text:** Cursor suppression (`On_Main.DrawCursor`, `On_Main.DrawThickCursor`, `IsMouseVisible`, `SDL_ShowCursor`) does not clip or hide tooltips (`"Vanilla: Mouse Text"`) or dragged `Main.mouseItem` when active.
- **E9 — long-text:** Phase 2 `ModConfig` labels and tooltips wrap cleanly inside tModLoader's ModConfig panel on `2400x1080` without overlapping sliders.

---

## Checker Sign-Off

- [x] Dimension 1 Copywriting: PASS
- [ ] Dimension 2 Visuals: FLAG (non-blocking — accessibility fallback labels `Close Map`, `Zoom In`, `Zoom Out` recorded in `## UI Considerations`)
- [x] Dimension 3 Color: PASS
- [x] Dimension 4 Typography: PASS
- [x] Dimension 5 Spacing: PASS
- [x] Dimension 6 Registry Safety: PASS
- [x] Dimension 7 Inventory Provenance: PASS

**Approval:** approved (`2026-12-25T12:06:24Z`, revision pass 1/2)
