# Phase 02: Terraria Mobile 1.4.4 Gameplay HUD & Authorial Pixel-Art Atlas - Research

**Researched:** 2026-12-25
**Domain:** tModLoader `1.4.4.9+2026.10.3.1` (`net8.0` / FNA / SDL2) Gameplay HUD, Pure Python 3 Stdlib Pixel-Art PNG Atlas, Multi-Touch Virtual Controls, Minimap/Fullscreen Map, Cursor Suppression
**Confidence:** MEDIUM-HIGH (in-repo contracts and core tML/FNA/SDL2 APIs verified/cited; a small set of vanilla internal member signatures/call-orders flagged in Assumptions Log for first CI compile + live `SM-A736B` verification)

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions
### Joysticks (Movimento & Aim/Use) (`HUD-01`, `HUD-02`)
- **D-01:** O joystick de **movimento** é **dinâmico por padrão** (aparece onde o dedo toca no quadrante inferior esquerdo), com opção para alternar para **Fixo** no `MobileConfig`.
- **D-02:** Gestos verticais/laterais ativos por padrão no joystick de movimento: **swipe-up/hold-up** (pular/voar), **swipe-down** (cair de plataformas) e **double-tap lateral** (dash). Debuffs vanilla (`Confused`, `Frozen`) devem continuar se comportando exatamente como no Terraria vanilla via `ModPlayer.SetControls`.
- **D-03:** O modo padrão do joystick **Aim/Use** é **`By Item Type`** (armas/ferramentas/blocos em `Aim & Use`; itens especiais/tochas/cura em `Aim Only`), fiel ao Terraria Mobile 1.4.4, com botão de toggle rápido no HUD para alternar `Aim Only` ↔ `Aim & Use`.
- **D-04:** **Auto-swing / auto-use** vem **ligado quando em `Aim & Use`** (segurar o stick ataca/minera continuamente), com toggle rápido no HUD.

### Estilo Visual & Atlas Pixel-Art Autoral (`VISL-01`)
- **D-05:** Estética visual: **translúcido escuro pixel-art** estilo Terraria Mobile 1.4.4 (borda clara fina, fundo escuro semi-transparente, bom contraste sem poluir o combate). — **Reversibility:** `costly` — define a linguagem visual e a estrutura do atlas reutilizada nas Fases 3, 4 e 5.
- **D-06:** O atlas pixel-art autoral é **gerado por script e commitado como PNG real** em `Assets/Textures/` (fácil de inspecionar, ajustar e empacotar no `.tmod`), carregado e desenhado exclusivamente com `SamplerState.PointClamp`. Zero `MagicPixel` placeholders e zero assets extraídos de APKs oficiais. — **Reversibility:** `costly` — define o pipeline de assets gráficos do mod para todas as fases de UI subsequentes.
- **D-07:** Opacidade padrão dos controles: **65% em repouso**, subindo para **90% ao tocar/pressionar**, ajustável via slider no `MobileConfig`.
- **D-08:** Ícones de ação/itens utilizam **ícones vanilla `TextureAssets`** (poções, smart cursor, gancho, etc.) renderizados sobre as bases do atlas autoral, acompanhados de **overlay radial/barra pixel-art de cooldown** (ex.: Potion Sickness) e **destaque dourado** quando o botão/toggle estiver ativo.

### Layout Padrão da HUD & Hotbar (`HUD-03`, `HUD-04`, `HUD-05`)
- **D-09:** **Hotbar tátil de 10 slots** é **Horizontal no topo-esquerdo por padrão** (mantendo a lateral esquerda livre para o joystick dinâmico), com opção **Vertical** no `MobileConfig`.
- **D-10:** A Hotbar começa **sempre expandida** (10 slots visíveis) com um botão discreto para recolher/expandir quando o jogador quiser mais visão. Toques na Hotbar são reivindicados na camada `HUD` e nunca vazam clique para o mundo.
- **D-11:** Botões **Quick Actions** (**Quick Heal**, **Quick Mana**, **Quick Buff**, **Mount**) ficam agrupados em uma **barra compacta na lateral direita, abaixo do minimapa**.
- **D-12:** Botões de ação ficam organizados em **arco ao redor do joystick Aim/Use** (fiel ao Terraria Mobile 1.4.4): **Jump** embaixo-direita, **Grapple** acima-esquerda do stick, **Interact** ao lado, e **Smart Cursor** / **Lock-On** em botões menores acima.

### Grapple, Zoom, Mapa & Auto-Hide (`HUD-03`, `HUD-06`, `HUD-07`)
- **D-13:** O botão **Grapple** opera por padrão como **stick direcional aim-and-release com linha guia pixel-art** (um toque rápido sem arrastar dispara na direção atual de mira/movimento), alternável para **one-tap puro** no `MobileConfig`.
- **D-14:** **Pinch-to-zoom** com 2 dedos em área livre do mundo (`World`) vem **ativo por padrão**. Botões `+`/`-` de zoom ficam **desligados por padrão**, ativáveis no `MobileConfig`.
- **D-15:** Tocar no **minimapa** abre o **mapa em tela cheia**; no mapa tela cheia, **1 dedo faz pan**, **2 dedos fazem pinch-to-zoom** e um botão `X` fecha, preservando ícones de mapa de outros mods.
- **D-16:** **Auto-hide da HUD de gameplay** dispara quando `Main.gameMenu`, `Main.playerInventory`, `Main.mapFullscreen`, chat aberto (`Main.drawingPlayerChat`), diálogo NPC / baú aberto (`Main.LocalPlayer.talkNPC >= 0` ou `chest != -1`) ou `Main.InGameUI.CurrentState != null` estiverem ativos — mantendo a HUD visível durante HUDs passivas de mods (ex.: medidores de Calamity).
- **D-17:** **Ocultação do cursor em modo Touch:** enquanto `TouchEngineSystem.CurrentMode == InputMode.Touch`, o cursor do Terraria/OS deve permanecer **oculto** (suprimindo a renderização do cursor vanilla / `DrawCursor` / `DrawThickCursor` e o cursor nativo da janela) para que ele não apareça nos toques na tela. Ao voltar automaticamente para **Mouse/Keyboard Mode** (ou quando o Virtual Cursor/Hover Fallback Mode da Fase 4 estiver explicitamente ligado), o cursor volta a ser exibido normalmente. — **Reversibility:** `reversible` — interceptação centralizada no render/lifecycle de cursor, fácil de ajustar sem afetar contratos de domínio.

### Carry-Forward da Fase 1 (`01-CONTEXT.md`)
- Troca Touch ↔ Mouse/Keyboard continua **100% automática e silenciosa** (sem toggle manual; `D-01`..`D-04` da Fase 1).
- Posse por `fingerId` (`Editor > UI > HUD > Map > World`) e supressão de mouse sintético (`SDL_HINT_TOUCH_MOUSE_EVENTS = "0"`) continuam sendo a base de todo clique/arraste (`D-08` da Fase 1).
- Toda geometria, tamanho e margem da HUD usa **`CoordinateMapper.ComputeResponsiveScale` e `CurrentSafeArea` em `%`** para preservar exatamente o mesmo tamanho visual/físico entre as 5 resoluções (720p–1080p) (`D-09`, `D-10` da Fase 1).
- `MobileConfig` só adiciona campos com efeito real na Fase 2 (ex.: `ControlsOpacity`, `MovementStickMode`, `AimUseMode`, `HotbarOrientation`, `GrappleMode`, `ShowZoomButtons`) (`D-07` da Fase 1).

### the agent's Discretion
- Dimensões exatas do atlas PNG, grade de sprites e layout de `Assets/Textures/` (ex.: `MobileHudAtlas.png` + mapeamento de `Rectangle` em código).
- Limiares numéricos de swipe-up, swipe-down, janela de double-tap lateral para dash e sensibilidade de pinch-to-zoom (definidos em classes puras testáveis em `Domain/`).
- Ordem exata dos `GameInterfaceLayer` inseridos para a HUD de gameplay, garantindo preservação integral de todas as camadas desconhecidas de outros mods.
- Script gerador do atlas PNG (ex.: `scripts/generate_hud_atlas.py` ou similar, excluído do `.tmod` via `buildIgnore` em `build.txt`).
- Regras exatas de classificação `By Item Type` (`Aim Only` vs `Aim & Use`) a partir de `Item.damage`, `Item.pick`/`axe`/`hammer`, `Item.createTile`/`createWall`, `Item.healLife`/`healMana`, `Item.useStyle`, etc.

### Deferred Ideas (OUT OF SCOPE)
None — discussion stayed within Phase 2 scope. (Touch Controls Editor, JSON layout profiles e `ModKeybind` buttons pertencem à Fase 3; Universal Mod UI Adapter, IME e Virtual Cursor à Fase 4; Inventário Mobile em abas, Baús/Lojas e Menus à Fase 5.)
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|------------------|
| **VISL-01** | Atlas pixel-art autoral (`SamplerState.PointClamp`) + ícones vanilla `TextureAssets`, zero `MagicPixel` placeholders e zero assets de APK oficial | Gerador Python 3 stdlib (`struct` + `zlib`) → `Assets/Textures/MobileHudAtlas.png` (`256x256` RGBA), `HudAtlas.cs` com `ModContent.Request<Texture2D>`, wrapper `SpriteBatch.End()/Begin(PointClamp)` com restauração em `finally`, `scripts/*` em `buildIgnore` |
| **HUD-01** | Joystick de movimento (fixo/dinâmico), walk/swim/flight, swipe-up/hold-up jump, double-tap lateral dash, swipe-down platform drop, debuffs (`Confused`, `Frozen`) preservados | Reuso de `JoystickKinematics` + nova classe pura `MovementStickLogic` em `Domain/Hud/`; injeção de `PlayerInput.Triggers.Current` em `PostUpdateInput` + `fallThrough`/`SetControls` com respeito a `Confused`/`Frozen`/`Stoned`/`Webbed` |
| **HUD-02** | Joystick Aim/Use (`By Item Type` / `Aim Only` / `Aim & Use`), toggle rápido no HUD e auto-swing/auto-use | Nova classe pura `ItemUseClassifier` em `Domain/Hud/` + `AimStickState`; mapeamento de direção via `CoordinateMapper.WorldToScreen` para `Main.mouseX/Y` + `PlayerInput.MouseX/Y`; pulso `releaseUseItem` para itens `autoReuse == false` |
| **HUD-03** | Botões Jump, Grapple (stick aim-and-release + linha guia pixel-art ou one-tap), Interact, Smart Cursor, Lock-On | Layout em arco ao redor do Aim/Use stick (`HudLayoutBuilder`); `controlJump`, `controlHook`/`QuickGrapple`, `controlUseTile`, `Main.SmartCursorWanted` / `controlSmart`, `LockOnHelper` |
| **HUD-04** | Botões Quick Heal, Quick Mana, Quick Buff, Mount com feedback de cooldown/Potion Sickness | Barra compacta à direita abaixo do minimapa; `controlQuickHeal`/`QuickMana`/`QuickBuff`/`Mount` (ou `Triggers.Current`); cooldown via `player.FindBuffIndex(BuffID.PotionSickness)` + `player.buffTime[idx]` e `player.potionDelayTime`, estado ativo via `player.mount.Active` |
| **HUD-05** | Hotbar tátil de 10 slots (Horizontal ou Vertical), expandida por padrão com collapse/expand, zero vazamento de clique | `player.selectedItem = 0..9`, `Main.instance.LoadItem(type)` seguro + `TextureAssets.Item[type]`, stack/ammo count, moldura dourada do atlas, claim `TouchLayer.Hud` |
| **HUD-06** | Pinch-to-zoom 2 dedos em `World` (+ botões `+`/`-` opcionais) e minimapa/mapa fullscreen (tap-to-open, pan 1 dedo, pinch 2 dedos, `X`, preserva `ModMapLayer`) | Fix de filtro por `TouchLayer` em `GestureRecognizer.ComputePinchDelta`; `Main.GameZoomTarget` clamp `[1f, 2f]`; `Main.miniMapX/Y/Width/Height`, `Main.mapFullscreen`, `Main.mapFullscreenPos`, `Main.mapFullscreenScale`, `ModSystem.PostDrawFullscreenMap` |
| **HUD-07** | Auto-hide da HUD em menus, inventário, baús, mapa, chat, NPC e modais (`Main.InGameUI.CurrentState != null`), mantendo HUDs passivas de mods | Função pura `HudVisibilityPolicy.ShouldShowGameplayHud(HudContext)` compartilhada entre renderização (`ModifyInterfaceLayers`) e `TouchEngineSystem.HitTest()` |
</phase_requirements>

## Project Constraints (from GEMINI.md)

- **Target Runtime:** `tModLoader 1.4.4.9+2026.10.3.1` (`net8.0`, `AnyCPU`, FNA/SDL2), compatível com `.NET 8` desktop e `.NET 10.0.4` Android ARM64 (RALauncher) [VERIFIED: `GEMINI.md:14`, `ENVIRONMENT.md:16`].
- **Client-Side Strict:** `build.txt` deve manter `side = Client`; zero `ModPacket` [VERIFIED: `GEMINI.md:15`, `build.txt:5`].
- **Compatibility First:** nunca deletar, engolir ou renomear camadas `GameInterfaceLayer` desconhecidas ou âncoras vanilla (`"Vanilla: Mouse Text"`, `"Vanilla: Inventory"`, etc.) [VERIFIED: `GEMINI.md:16`, `.planning/research/ARCHITECTURE.md`].
- **Storage & Toolchain:** proibido instalar `.NET SDK`, Gradle, Android SDK/NDK ou Pillow localmente no Android (~3,7 GB livres); builds e testes xUnit rodam somente no GitHub Actions (`ubuntu-latest`) [VERIFIED: `GEMINI.md:17`, `ENVIRONMENT.md:8,13`].
- **Git:** commits sempre em `master`; nunca commitar `ENVIRONMENT.md`; push para `origin` (`ggxrc/tmod-mobile`) autorizado [VERIFIED: `GEMINI.md:18`, `ENVIRONMENT.md:12`].
- **Visual Assets:** 100% pixel art original autoral + `TextureAssets` vanilla em runtime [VERIFIED: `GEMINI.md:19`].
- **Ponytail `full`:** menor arquitetura completa que reutiliza os arquivos da Fase 1 (`CoordinateMapper`, `JoystickKinematics`, `FingerRouter`, `GestureRecognizer`, `TouchEngineSystem`, `InputInjector`, `MobileControlPlayer`, `MobileConfig`).

## Summary

A Fase 2 constrói toda a HUD jogável estilo Terraria Mobile 1.4.4 diretamente sobre a fundação nativa SDL2 + domínio puro da Fase 1, **sem instalar nenhum pacote NuGet ou Python novo**. Todos os sprites autorais (anéis e thumbs de joystick, bases circulares/arredondadas, slots da hotbar, destaque dourado, segmentos de cooldown, chevron de recolher, `X` do mapa, glifos `+`/`-`, alvo/pontos do grapple e pips de toggle) serão gerados por `scripts/generate_hud_atlas.py` usando **apenas stdlib Python 3 (`struct` + `zlib`)** e commitados como `Assets/Textures/MobileHudAtlas.png` (256×256 RGBA).

Na análise do código da Fase 1 surgiram **quatro descobertas técnicas críticas** que o planejador precisa resolver na raiz:
1. **`FingerRouter` guarda apenas `TouchLayer`, não o controle específico** — é preciso um mapa `Dictionary<long, HudControlId>` em uma classe pura (`Domain/Hud/HudController.cs` ou `HudInputState`) para suportar múltiplos botões/sticks simultâneos sem cross-talk (ex.: polegar esquerdo no Move Stick, direito no Aim Stick, indicador em Jump).
2. **`GestureRecognizer.ComputePinchDelta` mistura dedos de `TouchLayer.World` e `TouchLayer.Map`** (`GestureRecognizer.cs:183-184`) — deve aceitar filtro `TouchLayer targetLayer` para que o pinch do mundo e o pinch do mapa fullscreen nunca colidam.
3. **Ordem de execução de `doubleTapCardinalTimer` e `Confused`** — `doubleTapCardinalTimer` é atualizado imediatamente antes de `ModPlayer.SetControls()` (`[CITED: docs.tmodloader.net]`). Logo, injetar movimento direcional em **`PlayerInput.Triggers.Current`** dentro de `ModSystem.PostUpdateInput()` garante que o Terraria vanilla execute `doubleTapCardinalTimer`, `Confused`, `Frozen`/`Stoned`/`Webbed`, `QuickHeal`/`QuickMana`/`QuickBuff`/`QuickMount`, `Grapple` e dashes de outros mods (ex.: Calamity) de forma **100% idêntica ao teclado**. `ModPlayer.SetControls()` fica responsável apenas por complementos como `Player.fallThrough` (platform drop), `Player.selectedItem`, e o pulso `releaseUseItem` de auto-swing em itens com `autoReuse == false`.
4. **Conflito de `InputInjector` com Pinch-to-Zoom e Mapa Fullscreen** — enquanto houver `>= 2` dedos em `World` ou qualquer dedo arrastando/pinçando `Map`, `InputInjector` **não pode** injetar `Main.mouseLeft = true`, ou o jogador vai atacar o ar ao dar zoom e brigar com o pan vanilla do mapa.

**Primary recommendation:** Separe toda lógica pura da Fase 2 em `Domain/Hud/` (`HudAtlasMap`, `HudVisibilityPolicy`, `HudLayoutBuilder`, `ItemUseClassifier`, `MovementStickLogic`, `HudState`), estenda minimamente `InputIntent`, `GestureRecognizer` (filtro por `TouchLayer`), `MobileConfig` e `build.txt` (`scripts/*`), gere `Assets/Textures/MobileHudAtlas.png` via Python 3 stdlib, e mantenha `Core/HUD/` fino e sem nenhum `MagicPixel`.

## Architectural Responsibility Map

| Capability | Primary Tier | Secondary Tier | Rationale |
|------------|-------------|----------------|-----------|
| Geração do atlas PNG autoral | Offline Script (`scripts/generate_hud_atlas.py`) | Git Repo (`Assets/Textures/MobileHudAtlas.png`) | Excluído do `.tmod` via `buildIgnore`; PNG commitado é carregado direto por `ModContent.Request<Texture2D>` |
| Mapeamento de células UV, layout responsivo, auto-hide, classificação `By Item Type`, gestos de movimento/dash/grapple | Pure Domain (`Domain/Hud/*`, `Domain/Input/*`) | xUnit CI (`tests/tModMobile.Domain.Tests/`) | Zero refs Terraria/FNA/SDL2; 100% testável em `dotnet test` no GitHub Actions |
| Hit-testing HUD/Map, pinça `World`/`Map`, ponte `PlayerInput.Triggers.Current`, ocultação de cursor | Runtime Adapter (`Core/Touch/TouchEngineSystem.cs`, `Core/Input/*`) | `Core/HUD/MobileHudSystem.cs` | Executa em `PostUpdateInput()` na main thread, antes de `Player.Update` e `ItemCheck` |
| `fallThrough`, `selectedItem`, pulso `releaseUseItem` (auto-swing), fallback de debuffs | Runtime Adapter (`Core/Input/MobileControlPlayer.cs`) | — | Hook `ModPlayer.SetControls()` por jogador local |
| Renderização `PointClamp` da HUD, ícones `TextureAssets`, overlay de cooldown, linha guia Grapple, botão `X` no mapa fullscreen | UI / Presentation (`Core/HUD/MobileHudRenderer.cs`, `MobileHudSystem.cs`, `HudAtlas.cs`) | — | `ModifyInterfaceLayers` + `PostDrawFullscreenMap`, preservando todas as camadas desconhecidas de mods |
| Preferências do jogador (`ControlsOpacity`, `MovementStickMode`, `AimUseMode`, `AutoSwingEnabled`, `HotbarOrientation`, `GrappleMode`, `ShowZoomButtons`) | Config (`Common/Config/MobileConfig.cs`) | — | Estritamente `ConfigScope.ClientSide` |

## Standard Stack

Nenhum pacote externo (NuGet, npm ou pip) é adicionado na Fase 2. Tudo reutiliza a stack já instalada/pinada na Fase 1.

### Core (Já Existentes / Bundled)
| Library / Tool | Version | Purpose | Why Standard |
|----------------|---------|---------|--------------|
| `tModLoader` | `1.4.4.9+2026.10.3.1` (`net8.0`) | `ModSystem`, `ModPlayer`, `ModConfig`, `ModContent.Request<Texture2D>`, `TextureAssets`, `On_Main.*`, `PlayerInput`, `LockOnHelper` | Pinado em `.github/workflows/build.yml:18` [VERIFIED: `.github/workflows/build.yml:18`] |
| `FNA` + `SDL2` | `FNA3D v25.11.0`, `SDL v2.32.10` (RALauncher) | `SpriteBatch` (`SamplerState.PointClamp`), `Texture2D`, `SDL.SDL_ShowCursor` | Bundled com tModLoader [VERIFIED: `ENVIRONMENT.md:16`] |
| `Python 3` stdlib (`struct`, `zlib`) | `3.13.5` (local) | Gerar `Assets/Textures/MobileHudAtlas.png` (RGBA 8-bit) sem Pillow | Confirmado instalado e funcional localmente; Pillow ausente [VERIFIED: probe local] |
| `xUnit` (CI only) | `2.9.3` (`Microsoft.NET.Test.Sdk` `18.13.0`) | Testar `Domain/Hud/*` e extensões de `Domain/Input/*` em `ubuntu-latest` | Já configurado em `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj:13-17` [VERIFIED] |

### Alternatives Considered
| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| Python 3 stdlib `struct` + `zlib` | `Pillow` (`PIL`) | Proibido instalar dependências no Android (`ENVIRONMENT.md`); `struct` + `zlib` gera PNG válido em ~30 linhas |
| Único atlas `MobileHudAtlas.png` (`256x256`) | Múltiplos PNGs soltos em `Assets/Textures/` | Atlas único reduz trocas de textura / draw calls no FNA3D mobile e simplifica `HudAtlasMap` |
| Injeção primária em `PlayerInput.Triggers.Current` (`PostUpdateInput`) + complemento em `SetControls` | Tudo apenas em `ModPlayer.SetControls` | `SetControls` roda **depois** de `doubleTapCardinalTimer` (`[CITED: docs.tmodloader.net]`) e corre risco de divergir de `Confused`/mods; `Triggers.Current` mantém fidelidade 100% ao teclado |
| `PostDrawFullscreenMap` para botão `X` | `On_Main.DrawMap` detour | `On_Main.DrawMap` aumenta risco de conflito com outros mods de mapa; `PostDrawFullscreenMap` é hook oficial tML |

**Installation:** nenhuma instalação necessária.

## Package Legitimacy Audit

Nenhum pacote externo (npm, PyPI, NuGet ou crates) será instalado nesta fase. Todas as dependências são stdlib do Python 3.13.5 (`struct`, `zlib`), BCL `.NET 8`, ou assemblies bundled do tModLoader `v2026.10.3.1`.

## Architecture Patterns

### System Architecture Diagram

```
SDL2 Finger Events (SdlTouchBridge queue)
        │
        ▼
ModSystem.PostUpdateInput()  [TouchEngineSystem]
        │
        ├─► HudVisibilityPolicy.ShouldShowGameplayHud(context)   ◄── D-16 (auto-hide)
        │       ├── false (menu/inv/map/chat/NPC/chest/InGameUI)
        │       │       ├── if Main.mapFullscreen:
        │       │       │     X-btn → TouchLayer.Hud (closes map)
        │       │       │     map area → TouchLayer.Map (1-finger pan, 2-finger pinch)
        │       │       └── else → TouchLayer.Ui (Phase 1 primary-finger click)
        │       └── true (gameplay ativo)
        │               ├── HitTest order: DiagBox (if on) → HudLayoutBuilder rects (Hud)
        │               │                  → Minimap rect (Map) → open space (World)
        │               ▼
        ├─► FingerRouter (locks fingerId → TouchLayer)
        │   + HudController (locks fingerId → HudControlId)
        │       ├── MoveStick (Dynamic/Fixed, swipe-up/down, double-tap dash)
        │       ├── AimStick (ByItemType / AimOnly / AimAndUse, auto-swing)
        │       ├── Arc Buttons (Jump, Grapple stick/tap, Interact, Smart, Lock-On)
        │       ├── Quick Actions (Heal, Mana, Buff, Mount)
        │       ├── Hotbar (10 slots H/V + collapse toggle)
        │       ├── HUD Toggles (Aim mode, Auto-swing, optional Zoom +/-)
        │       └── World Pinch-to-Zoom (2 fingers on World → Main.GameZoomTarget)
        │               │
        ▼               ▼
InputIntent + Triggers.Current + Main.mouseX/Y (suppressed during World pinch & Map pan)
        │
        ├──► CursorVisibilityController (D-17: On_Main.DrawCursor/DrawThickCursor + SDL_ShowCursor)
        ├──► Terraria Player.Update (Confused, Frozen, doubleTapCardinalTimer, Quick*, Hooks, Mods)
        ├──► MobileControlPlayer.SetControls (fallThrough, selectedItem, auto-swing releaseUseItem)
        └──► ModifyInterfaceLayers (before "Vanilla: Mouse Text") + PostDrawFullscreenMap
                 └── SpriteBatch End/Begin(SamplerState.PointClamp) + MobileHudAtlas.png + TextureAssets
```

### Recommended Project Structure (incremental sobre Fase 1)

```
scripts/
└── generate_hud_atlas.py          # Stdlib Python 3 (struct + zlib), excluído via buildIgnore
Assets/
└── Textures/
    └── MobileHudAtlas.png         # Atlas RGBA autoral 256x256 commitado no git
Domain/
├── Input/                         # Existente (Fase 1) — ajustes mínimos em InputIntent + GestureRecognizer
└── Hud/                           # NOVO — 100% puro C# (zero Terraria/FNA/SDL2), linkado no xUnit!
    ├── HudEnums.cs                # MovementStickMode, AimUseMode, HotbarOrientation, GrappleMode, HudControlId
    ├── HudAtlasMap.cs             # Constantes/RectF de cada célula no atlas 256x256 (0..255)
    ├── HudVisibilityPolicy.cs     # Regra D-16 pura (testável em xUnit)
    ├── HudLayoutBuilder.cs        # Layout responsivo (arco D-12, hotbar D-09, quick D-11, minimap)
    ├── ItemUseClassifier.cs       # Classificação pura By Item Type (ItemUseFacts -> AimOnly | AimAndUse)
    ├── MovementStickLogic.cs      # Dinâmico/fixo, swipe-up/hold-up, swipe-down, double-tap dash
    └── CooldownMath.cs            # Fração normalizada de cooldown + índice de frame radial/barra
Core/
├── Assets/
│   └── HudAtlas.cs                # ModContent.Request<Texture2D> + cache + LoadItem helper seguro
├── HUD/
│   ├── MobileHudSystem.cs         # ModifyInterfaceLayers + PostDrawFullscreenMap + Cursor suppression
│   ├── MobileHudRenderer.cs       # Desenho em batch único PointClamp (zero MagicPixel)
│   └── HudRuntimeBridge.cs        # Hit-test ativo, estado de fingers→HudControlId, Map pan/pinch, LockOn/Smart
├── Input/
│   ├── InputInjector.cs           # Existente — adicionar suppressClick para pinch World / pan Map
│   └── MobileControlPlayer.cs     # Existente — fallThrough, selectedItem, auto-swing releaseUseItem
└── Touch/
    └── TouchEngineSystem.cs       # Existente — integrar HudRuntimeBridge + D-17 cursor sync
Common/
└── Config/
    └── MobileConfig.cs            # Existente — adicionar apenas campos ativos da Fase 2
tests/
└── tModMobile.Domain.Tests/
    ├── HudVisibilityPolicyTests.cs
    ├── HudLayoutBuilderTests.cs
    ├── ItemUseClassifierTests.cs
    ├── MovementStickLogicTests.cs
    └── CooldownMathTests.cs
```

### Contratos Existentes do Repositório (Verificados com Leitura Direta)

- `build.txt:5-8` [VERIFIED: `build.txt:5-8`]:
  ```
  side = Client
  hideCode = false
  hideResources = false
  includeSource = true
  buildIgnore = ENVIRONMENT.md, GEMINI.md, .planning/*, .github/*, tests/*, *.csproj, *.sln, .git/*, bin/*, obj/*, README.md
  ```
  -> Adicionar `, scripts/*` ao final de `buildIgnore` (`D-06`).
- `Domain/Input/RawTouchEvent.cs:11-24` [VERIFIED: `Domain/Input/RawTouchEvent.cs:11-24`]:
  ```csharp
  public enum TouchLayer
  {
      Editor = 0,
      Ui = 1,
      Hud = 2,
      Map = 3,
      World = 4
  }

  public enum InputMode
  {
      MouseKeyboard = 0,
      Touch = 1
  }
  ```
- `Domain/Input/InputIntent.cs:3-13` [VERIFIED: `Domain/Input/InputIntent.cs:3-13`]:
  ```csharp
  public readonly record struct InputIntent(
      float MoveX,
      float MoveY,
      bool JumpHeld,
      bool JumpPressed,
      bool UseItemHeld,
      float AimX,
      float AimY)
  {
      public static InputIntent Empty => default;
  }
  ```
- `Domain/Input/CoordinateMapper.cs:17-20` [VERIFIED: `Domain/Input/CoordinateMapper.cs:17-20`]:
  ```csharp
  public const float ReferenceHeight = 1080f;
  public const float MinResponsiveScale = 0.5f;
  public const float MaxResponsiveScale = 2.5f;
  public const float MaxSafeMarginPercent = 15f;
  ```
- `Domain/Input/GestureRecognizer.cs:181-185` [VERIFIED: `Domain/Input/GestureRecognizer.cs:181-185`]:
  ```csharp
  foreach (ActiveFinger finger in worldFingers)
  {
      if (finger.Owner != TouchLayer.World && finger.Owner != TouchLayer.Map)
          continue;
  ```
  -> **Bug latente para Fase 2:** passar `TouchLayer targetLayer` (ex.: overload ou parâmetro opcional) para separar pinch de `World` vs `Map`.
- `Common/Config/MobileConfig.cs:10-28` [VERIFIED: `Common/Config/MobileConfig.cs:10-28`]:
  Campos atuais: `Enabled` (`true`), `LongPressMs` (`450`, `[Range(200, 1000)]`), `SafeMarginHorizontalPercent` (`4.0f`, `[Range(0f, 15f)]`), `SafeMarginVerticalPercent` (`3.0f`, `[Range(0f, 15f)]`), `ShowDiagnosticOverlay` (`false`).
- `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj:10` [VERIFIED: `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj:10`]:
  `<Compile Include="..\..\Domain\**\*.cs" Link="Domain\%(RecursiveDir)%(Filename)%(Extension)" />`
  -> Qualquer arquivo `.cs` novo em `Domain/Hud/` é **automaticamente** incluído nos testes xUnit sem alterar o `.csproj`!
- `Core/Touch/TouchEngineSystem.cs:93,132-135` [VERIFIED: `Core/Touch/TouchEngineSystem.cs:93,132-135`]:
  `float zoom = Main.GameViewMatrix?.Zoom.X ?? 1f;`
  `if (ModeManager.IsTouchMode && !(PlayerInput.UsingGamepad && TouchBuffer.Count == 0 && Router.ActiveFingers.Count == 0))`
  `bool hasHudClaim = Router.HasClaimedLayer(TouchLayer.Hud) || Router.HasClaimedLayer(TouchLayer.Editor);`
  -> Incluir `|| Router.HasClaimedLayer(TouchLayer.Map)` no `hasHudClaim` para que tocar no minimapa ou arrastar o mapa nunca clique no mundo.

---

### Verificação Detalhada dos 9 Pontos Técnicos de tModLoader `1.4.4.9+2026.10.3.1`

#### 1. Atlas PNG Stdlib Python 3 (`Assets/Textures/MobileHudAtlas.png`), `ModContent.Request<Texture2D>` e `SamplerState.PointClamp`
- **Geração do PNG:** `struct` + `zlib` gera PNG RGBA 8-bit (`color_type = 6`, `bit_depth = 8`, `filter = 0`, CRC32 via `zlib.crc32`) sem Pillow (`PIL` confirmado ausente localmente).
- **Layout sugerido `256x256` RGBA** (todas as células com 2 px de padding transparente para evitar bleed mesmo em escalas fracionárias):
  - `0..63, 0..63` (`64x64`): **Joystick Base Ring** (translúcido escuro `rgba(18,22,30,190)`, borda externa clara fina `rgba(215,225,240,220)` + bisel interno escuro 1 px)
  - `66..97, 0..31` (`32x32`): **Joystick Thumb Knob** (padrão)
  - `100..131, 0..31` (`32x32`): **Joystick Thumb Knob (Golden Active)** — para `Aim & Use` / Grapple ativo (`D-08`)
  - `134..181, 0..47` (`48x48`): **Circle Action Button Base** (Jump, Grapple, Interact, Quick Actions)
  - `184..231, 0..47` (`48x48`): **Circle Action Button Golden Ring** (highlight ativo: Mount, Smart Cursor, Lock-On, toggle)
  - `0..39, 68..107` (`40x40`): **Hotbar Slot Frame** (quadrado arredondado translúcido escuro + borda fina)
  - `42..81, 68..107` (`40x40`): **Hotbar Selected Golden Frame** (`D-08`)
  - `84..115, 68..99` (`32x32`): **Small Rounded Button Base** (Smart Cursor, Lock-On, toggles, collapse, Zoom `+/-`, Map `X`)
  - `118..149, 68..99` (`32x32`): **Small Rounded Button Active Golden Frame**
  - `152..183, 68..99` (`32x32`): **Cooldown Bar Track + Fill** (e/ou 8 frames `16x16` radiais/arcos pixel-art em `y=112..127` para overlay radial de Potion Sickness)
  - Linha de **Glifos Autorais Pixel-Art `16x16`** (`y=132..147`):
    - Jump (seta para cima), Interact (balão/mão simples), Lock-On (mira), Aim-Only (olho/mira), Aim-Use (espada/mira), Auto-Swing (arco duplo), Collapse Chevron (↑/↓/←/→ via `SpriteEffects` ou rotação), Zoom `+`, Zoom `-`, Map `X`, Grapple Target Reticle (`16x16`), Grapple Preview Dot (`4x4` / `6x6` branco/dourado pixelado para linha guia sem `MagicPixel`!).
  - `1x1` / `4x4` white texel dentro do próprio atlas (`250,250`) se precisar de barra de cooldown preenchida com `Color` — assim `TextureAssets.MagicPixel` **nunca** é referenciado em `Core/HUD/`!
- **Carregamento tML:** usar `ModContent.Request<Texture2D>("tModMobile/Assets/Textures/MobileHudAtlas", AssetRequestMode.AsyncLoad)` (`[CITED: docs.tmodloader.net]`), **nunca** `ImmediateLoad` dentro de `Mod.Load()` (gera warning no `client.log`: *"Avoid using AssetRequestMode.ImmediateLoad during mod loading where possible"*). Verificar `asset.IsLoaded` antes de desenhar em `MobileHudRenderer`.
  - *Nota de caminho:* em tModLoader, `ModContent.Request` usa `<RootNamespace/ModName>/<path-without-.png>`. Como o nome da pasta de origem no CI é `MOD_NAME: tModMobile` (`build.yml:19`) e `tModMobile.cs:3` usa `namespace tModMobile`, o asset path é `"tModMobile/Assets/Textures/MobileHudAtlas"`.
- **Batching `SamplerState.PointClamp`:** dentro de `LegacyGameInterfaceLayer` (`InterfaceScaleType.None`, operando direto em pixels de tela alinhados com `CoordinateMapper.CurrentSafeArea` e `CurrentResponsiveScale` — elimina `invUi`!), o `Main.spriteBatch` já está aberto por `Main.DrawInterface`. Logo, faça `End()` → `Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity)` → desenhe toda a HUD em **um único batch** → no `finally`, chame `End()` e restaure o batch vanilla (`Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.SamplerStateForCursor, DepthStencilState.None, RasterizerState.CullCounterClockwise, null, Matrix.Identity)` ou `Main.UIScaleMatrix` se `InterfaceScaleType.UI`).
  - *Caveat:* o estado exato de `RasterizerState`/`SamplerState` aberto antes de cada layer em `Main.DrawInterface` varia entre `InterfaceScaleType.UI` (`Main.UIScaleMatrix`) e `InterfaceScaleType.None` (`Matrix.Identity`) — ver `[ASSUMED]` no Assumptions Log. Inserir imediatamente **antes** de `"Vanilla: Mouse Text"` mantém tooltips acima dos botões.

#### 2. `ModPlayer.SetControls()` vs `PlayerInput.Triggers.Current`, `Confused`, `Frozen`, Platform Drop, Double-Tap Dash e Flight
- **Ordem verificada em `Player.Update` (`[CITED: docs.tmodloader.net]`):**
  1. `PlayerInput.UpdateInput()` (teclado/mouse/gamepad)
  2. `ModSystem.PostUpdateInput()` (nossa janela ideal para preencher `PlayerInput.Triggers.Current.*`!)
  3. `Player.Update()` lê `PlayerInput.Triggers.Current.*`, atualiza `controlLeft/Right/Up/Down/Jump/...`, `releaseLeft/Right/...`, e **`doubleTapCardinalTimer[0..3]`** (`0=Down, 1=Up, 2=Right, 3=Left`, começa em `15` ticks e decrementa até `0`) — **imediatamente antes de chamar `ModPlayer.SetControls()`**! (`[CITED: docs.tmodloader.net]`, `[CITED: github.com/tModLoader/tModLoader ExampleDashPlayer]`).
  4. `Player.confused` inverte `controlLeft`/`controlRight` (e historicamente `controlUp`/`controlDown` — `[CITED: terraria.org / Player.cs]`), e estados de crowd control (`frozen`, `stoned`, `webbed`, `SetCCed()`) bloqueiam ações.
  5. `ModPlayer.ProcessTriggers(TriggersSet)` (mods de conteúdo leem `ModKeybind` e `TriggersSet`).
  6. `Player.ItemCheck()` (uso de itens, mineração, etc.).
- **Estratégia recomendada (mais fiel e menor código):**
  - **Em `PostUpdateInput()` (Touch Mode apenas, sem sobrescrever quando `false` se teclado/gamepad estiver ativo? — em Touch Mode é o input primário):** escrever `PlayerInput.Triggers.Current.Left`, `.Right`, `.Up`, `.Down`, `.Jump`, `.Grapple`, `.QuickHeal`, `.QuickMana`, `.QuickBuff`, `.QuickMount`, `.SmartCursor` e preservar `Old` para bordas `JustPressed` / `JustReleased` (ex.: `Old.Right = _prevInjectedRight` → quando nosso `MovementStickLogic` emite `neutral → right → neutral → right`, `Player.doubleTapCardinalTimer[2]` dispara **automaticamente** tanto dashes vanilla — Shield of Cthulhu, Tabi, Solar Flare — quanto dashes de mods!).
  - **Importante sobre `Confused`:** **NÃO** inverta manualmente `MoveX` ao detectar `Player.confused` se estiver injetando em `PlayerInput.Triggers.Current` — o próprio Terraria inverte para nós! Se o teste ao vivo no `SM-A736B` mostrar que alguma ação em `SetControls()` pulou a inversão, verificar `if (Player.confused)` apenas nesse caminho.
  - **Importante sobre `Frozen` / `Stoned` / `Webbed`:** nunca forçar `Player.velocity` ou `Player.fallThrough` quando `Player.frozen || Player.stoned || Player.webbed`. O jogo continua congelando o jogador exatamente como no vanilla.
  - **Platform Drop (`swipe-down`):** injetar `Down` em `Triggers.Current.Down` (e, como reforço opcional em `SetControls()` quando `!Player.frozen && !Player.stoned && !Player.webbed`, manter `Player.controlDown = true` enquanto em swipe-down).
  - **Flight / Wings (`swipe-up` / `hold-up` / botão Jump):** manter `Triggers.Current.Jump = true` (e `Player.controlJump = true`). Para pulo inicial/double-jump em balões, a borda `!Old.Jump && Current.Jump` (garantida no 1º frame de toque/swipe) é essencial — `releaseJump` funciona automaticamente!
  - **Quick Actions (1-shot):** pulsar `QuickHeal`/`QuickMana`/`QuickBuff`/`QuickMount` por exatamente 1 tick com `Old = false`, `Current = true` (e na próxima tick `Old = true`, `Current = false`).

#### 3. Aim/Use `By Item Type` e Auto-Swing/Auto-Use (`HUD-02`)
- **Campos `Item` verificados (`[CITED: docs.tmodloader.net]`):**
  - Combate / ferramentas / blocos (`Aim & Use` por padrão):
    - `pick > 0 || axe > 0 || hammer > 0` (ferramentas)
    - `createTile >= 0 || createWall >= 0` (blocos, plataformas, móveis — **exceção opcional estilo Mobile:** tochas ou itens específicos? Ver abaixo)
    - `damage > 0` (armas corpo-a-corpo, arco, arma, magia, invocação, sentinela)
    - `fishingPole > 0` (varas de pesca)
    - `channel == true` (yoyos, flails, Last Prism)
  - Especiais / cura / consumíveis de suporte (`Aim Only` por padrão — evitar desperdiçar poção/item ao mirar!):
    - `type == 0` (mão vazia)
    - `healLife > 0 || healMana > 0` (poções de vida/mana)
    - `buffType > 0 && consumable && damage <= 0` (poções de buff, comida)
    - `mountType >= 0` (invocadores de montaria)
    - `consumable && damage <= 0 && createTile < 0 && createWall < 0` (teleporte, poção de retorno, boss summoners — **seguro por padrão** em `Aim Only`!)
    - Tochas (`createTile == TileID.Torches` ou `holdStyle` de segurar luz): `D-03` cita explicitamente *"itens especiais/tochas/cura em Aim Only"* — incluir `isTorch` em `ItemUseFacts` (verificando `TileID.Torches` / `ItemID.Sets.Torches[item.type]`, ou `[ASSUMED]` se verificar `TileID.Torches` apenas — `TileID.Torches` é constante clássica `[CITED]` mas cheque `ItemID.Sets.Torches` no compile CI!).
  - **Fallback seguro:** `AimOnly` para itens desconhecidos sem `damage`/`pick`/`axe`/`hammer`/`createTile`/`createWall`/`fishingPole`, e `AimAndUse` para todo item com `useStyle > 0` que seja arma/ferramenta/bloco.
  - **Toggles rápidos no HUD (`D-03`, `D-04`):** botão toggle alterna override de sessão (`ByItemType` → `AimOnly` ↔ `AimAndUse` conforme `D-03`), e botão toggle de **Auto-Swing** liga/desliga `autoSwingEnabled`.
- **Mapeamento Aim Vector → Cursor:**
  - Com o stick Aim/Use fora da deadzone (`StickOutput` com direção normalizada `(ax, ay)`):
    - `aimRadiusWorld = 160f` (ou distância proporcional para blocos/armas, ex.: `128f` ferramentas / `240f` armas — clamped dentro da viewport)
    - `worldTarget = playerCenter + (ax, ay) * aimRadiusWorld`
    - `screenTarget = CoordinateMapper.WorldToScreen(worldTarget, CurrentViewport)` (já respeita `Main.GameZoomTarget` e `gravDir == -1`! [VERIFIED: `Domain/Input/CoordinateMapper.cs:99-111`])
    - Escrever `Main.mouseX`, `Main.mouseY`, `PlayerInput.MouseX`, `PlayerInput.MouseY`.
- **Auto-Swing / Auto-Use (`D-04`):**
  - Se `mode == AimAndUse` e stick fora da deadzone:
    - Para itens `item.autoReuse || item.channel`: manter `Player.controlUseItem = true` continuamente.
    - Para itens `!item.autoReuse && !item.channel` e `autoSwingEnabled == true`: quando `player.itemAnimation == 0 && player.reuseDelay == 0`, pulsar `Player.releaseUseItem = true` + `Player.controlUseItem = true` (1 tick) para reiniciar o golpe/uso automaticamente (padrão conhecido de `Player.ItemCheck()` `[CITED: github.com]`).
    - Se `autoSwingEnabled == false`: disparar apenas na transição de saída da deadzone (edge press) e exigir retorno/novo gesto.

#### 4. Grapple Aim-and-Release + Preview Line, Interact, Smart Cursor, Lock-On (`HUD-03`)
- **Grapple (`D-13`):**
  - Modo `AimAndRelease` (padrão):
    - `Down` no botão Grapple captura o `fingerId` em `HudControlId.Grapple`.
    - Enquanto arrasta além da deadzone (`JoystickKinematics.Evaluate`), armazena vetor de mira `(gx, gy)` e **desenha linha guia pixel-art** do centro do jogador (`WorldToScreen(player.Center)`) até o alcance estimado (pontos pixelados + retícula `16x16` do atlas, **zero `MagicPixel`**).
    - No `Up`: posiciona `Main.mouseX/Y` na direção `(gx, gy)` (ou na última direção de mira/movimento caso seja um **toque rápido sem arrastar**!) e pulsa `Triggers.Current.Grapple = true` (ou chama `Player.QuickGrapple()` se `Player.controlHook` não consumir no mesmo frame — usar `Triggers.Current.Grapple` primeiro para respeitar hooks de outros mods e `Main.mouseX/Y`).
    - Modo `OneTap`: dispara imediatamente no `Down` na direção atual de mira ou movimento do jogador.
- **Interact:** pulsa `Triggers.Current.MouseRight = true` / `Player.controlUseTile = true` com o cursor posicionado em frente ao jogador ou no alvo `Main.SmartInteractX/Y` (`[CITED: docs.tmodloader.net]`), abrindo baús, portas, NPCs, pylons e estações de crafting próximas.
- **Smart Cursor:** alterna `Main.SmartCursorWanted` (`[CITED: docs.tmodloader.net]`) — nota: em Terraria 1.4.4, `Main.SmartCursorWanted` é propriedade derivada de `SmartCursorWanted_Mouse` / `SmartCursorWanted_GamePad` dependendo de `PlayerInput.UsingGamepad`, então alternar `Main.SmartCursorWanted_Mouse = !Main.SmartCursorWanted_Mouse` **ou** pulsar `Triggers.Current.SmartCursor = true` (preferível! É um único toggle nativo que respeita o modo de controle do Terraria — conferir se o botão alterna corretamente com `Main.SmartCursorIsUsed` `[CITED: docs.tmodloader.net]` para o destaque dourado!).
- **Lock-On:** `Terraria.GameInput.LockOnHelper` (`[CITED: docs.tmodloader.net / terraria.org]`) gerencia lock-on nativo (originalmente focado em gamepad). Verificar em compile CI se `LockOnHelper.CycleUseModes()` / `LockOnHelper.ForceUsability` / `LockOnHelper.Toggle(TriggersSet)` são `public static` em `v2026.10.3.1` (ver Assumptions Log!). **Fallback seguro e 100% client-side sem reflexão frágil:** se `LockOnHelper` não aceitar ativação fora de `UsingGamepad`, nosso próprio tracker leve em `Core/HUD/` seleciona o NPC hostil vivo mais próximo em tela (`npc.CanBeChasedBy()`) e sobrescreve a direção do Aim Stick (mantendo `Lock-On` dourado e desenhando a retícula pixel-art do atlas sobre o alvo!). Isso garante que o Lock-On funcione **em qualquer circunstância** no Touch Mode.

#### 5. Quick Actions & Cooldown / Potion Sickness (`HUD-04`)
- **Triggers verificados (`[CITED: docs.tmodloader.net]`):**
  - `Quick Heal` → `Triggers.Current.QuickHeal` / `player.controlQuickHeal`
  - `Quick Mana` → `Triggers.Current.QuickMana` / `player.controlQuickMana`
  - `Quick Buff` → `Triggers.Current.QuickBuff` / `player.controlQuickBuff`
  - `Mount` → `Triggers.Current.QuickMount` / `player.controlMount`
- **Ícones `TextureAssets` dinâmicos (`D-08`):**
  - `player.QuickHeal_GetItemToUse()` → fallback `ItemID.HealingPotion`
  - `player.QuickMana_GetItemToUse()` → fallback `ItemID.ManaPotion`
  - `QuickBuff`: sem `QuickBuff_GetItemToUse` documentado → usar `ItemID.IronskinPotion` (ou primeiro buff potion encontrado na mochila do jogador se quiser dinamismo — `IronskinPotion` é simples e claro, Ponytail!)
  - `player.QuickMount_GetItemToUse()` → fallback `ItemID.SlimySaddle`
  - `player.QuickGrapple_GetItemToUse()` → fallback `ItemID.GrapplingHook`
  - Smart Cursor → `TextureAssets.SmartDig.Value` (ou ícone do atlas se `SmartDig` for muito sutil)
- **Cooldown & Estado Ativo (`D-08`):**
  - Potion Sickness:
    ```csharp
    int idx = player.FindBuffIndex(BuffID.PotionSickness);
    int remaining = idx >= 0 ? player.buffTime[idx] : player.potionDelay;
    int baseline = Math.Max(player.potionDelayTime, remaining); // ex.: 3600 ticks (60s) ou 2700 com Philosopher's Stone
    ```
    (`FindBuffIndex`, `BuffID.PotionSickness`, `buffTime`, `potionDelay`, `potionDelayTime` `[CITED: docs.tmodloader.net]`).
    Também exibir o tempo restante em segundos (`(int)MathF.Ceiling(remaining / 60f)`) sobre o overlay radial/barra pixel-art.
  - Mana Sickness: opcionalmente exibir tint/barra sutil via `BuffID.ManaSickness` (`FindBuffIndex`). Note que Mana Sickness NÃO bloqueia usar mana potion (só reduz dano mágico) — mostrar apenas barra discreta se ativo.
  - Mount: destaque dourado do atlas quando `player.mount.Active == true` (`[CITED: docs.tmodloader.net]`).

#### 6. Hotbar Tátil de 10 Slots (`HUD-05`)
- **Seleção:** tocar em um slot `i` (`0..9`) define `player.selectedItem = i` (e `Main.LocalPlayer.inventory[i]` é o item exibido; `[CITED: docs.tmodloader.net]`). Reivindica `TouchLayer.Hud`, logo `mouseInterface = true` e zero vazamento de clique.
- **Ícones seguros:** antes de ler `TextureAssets.Item[item.type].Value`, chamar `Main.instance.LoadItem(item.type)` (`[CITED: docs.tmodloader.net]`) — apenas quando `item.type > 0 && TextureAssets.Item[item.type].State == AssetState.NotLoaded` (evita chamada repetida todo frame!).
- **Stack / Ammo:** exibir `item.stack` quando `> 1` e contagem de munição resumida opcional (cachear strings quando valor mudar para zero alocação por frame!).
- **Orientação e Collapse (`D-09`, `D-10`):**
  - `Horizontal` (padrão) no topo-esquerdo dentro de `CurrentSafeArea`, mantendo toda a metade inferior esquerda livre para o joystick dinâmico.
  - `Vertical` ao longo da borda esquerda dentro de `CurrentSafeArea` (quando escolhido no `MobileConfig`).
  - Começa **expandida** (10 slots) com botão discreto de chevron para recolher (recolhida mostra apenas slot ativo + chevron de expandir).

#### 7. Pinch-to-Zoom em `World` e Botões `+`/`-` (`HUD-06`)
- **Zoom target:** `Main.GameZoomTarget` (`[CITED: docs.tmodloader.net]`), clamped em `[1.0f, 2.0f]` (`MathHelper.Clamp`).
- **Pinch em `World`:** usar `GestureRecognizer.ComputePinchDelta(ActiveFingers, CurrentResponsiveScale, TouchLayer.World)` (corrigido para NÃO misturar dedos de `Map`!).
- **Regra crítica anti-tiro:** quando houver `>= 2` dedos com `Owner == TouchLayer.World`, **suprimir `Main.mouseLeft` no `InputInjector`** para que o jogador não mine blocos nem dispare armas ao fazer pinch-to-zoom.
- **Botões `+`/`-` opcionais (`D-14`):** `ShowZoomButtons = false` por padrão em `MobileConfig`. Quando ativado, exibe dois botões pequenos pixel-art (próximo ao minimapa ou canto superior direito) que ajustam `Main.GameZoomTarget ± 0.25f`.

#### 8. Minimap & Fullscreen Map (`HUD-06`)
- **Campos verificados (`[CITED: docs.tmodloader.net]`):**
  - `Main.mapEnabled` (`bool`), `Main.mapReady` (`bool`)
  - `Main.mapStyle` (`int`: `0` = oculto, `1` = minimapa no canto, `2` = overlay)
  - `Main.miniMapX`, `Main.miniMapY`, `Main.miniMapWidth`, `Main.miniMapHeight` (`int`, em pixels de tela!)
  - `Main.mapFullscreen` (`bool`), `Main.mapFullscreenPos` (`Vector2`, em **coordenadas de tile**), `Main.mapFullscreenScale` (`float`, default `4f`)
- **Hit-test do Minimapa:** quando `!Main.mapFullscreen && Main.mapEnabled && Main.mapReady && Main.mapStyle == 1`, a área `RectF(Main.miniMapX, Main.miniMapY, Main.miniMapWidth, Main.miniMapHeight)` retorna `TouchLayer.Map`. Um `Tap` rápido abre o mapa (`Main.mapFullscreen = true; SoundEngine.PlaySound(SoundID.MenuOpen);` — e inicializa `mapFullscreenPos` na posição do jogador se `< 0`, evitando o default `(-1, -1)`!).
- **Mapa Fullscreen:**
  - `X` close button (topo-direito dentro de `CurrentSafeArea`, tamanho `>= 44dp` escalado) reivindicado em `TouchLayer.Hud` → fecha `Main.mapFullscreen = false`.
  - Restante da tela reivindicado em `TouchLayer.Map`:
    - **1 dedo arrastando:** `Main.mapFullscreenPos -= new Vector2(dx, dy) / MathF.Max(0.5f, Main.mapFullscreenScale);` e clamp em `[10f, Main.maxTilesX - 10f]` × `[10f, Main.maxTilesY - 10f]`.
    - **2 dedos pinçando:** `Main.mapFullscreenScale = MathHelper.Clamp(Main.mapFullscreenScale * (1f + pinchDelta * sens), 1f, 16f);` (`[ASSUMED]` limite superior exato de zoom vanilla do mapa — `16f` é padrão seguro e funcional).
    - **Suprimir `Main.mouseLeft`/`mouseRight`/`ScrollWheelDelta` sintético** durante drag/pinch em `TouchLayer.Map` para que `Main.DrawMap` não lute contra o pan tátil nem coloque pings acidentais!
  - **Preservação de `ModMapLayer` (`D-15`):** **NÃO** substituir `Main.DrawMap`! Renderizar o botão `X` em `ModSystem.PostDrawFullscreenMap(ref string mouseText)` (`[CITED: docs.tmodloader.net]`), mantendo **100%** das camadas `ModMapLayer` e `PreDrawMapIconOverlay` intactas!

#### 9. Ocultação do Cursor em Touch Mode (`D-17`)
- **Hooks verificados (`[CITED: docs.tmodloader.net / github.com/FNA-XNA/FNA]`):**
  - `Main.DrawThickCursor(bool smart = false)` → **`static`**, retorna `Vector2`. Assinatura MonoMod 1.4.4: `On_Main.DrawThickCursor += (orig, smart) => ShouldHideCursor() ? Vector2.Zero : orig(smart);`
  - `Main.DrawCursor(Vector2 bonus, bool smart = false)` → **`static`**, retorna `void`. Assinatura MonoMod 1.4.4: `On_Main.DrawCursor += (orig, bonus, smart) => { if (!ShouldHideCursor()) orig(bonus, smart); };`
  - **Cursor nativo OS / FNA:** `FNA`'s `SDL2_FNAPlatform.OnIsMouseVisibleChanged(bool visible)` chama `SDL.SDL_ShowCursor(visible ? 1 : 0)` (`[CITED: github.com/FNA-XNA/FNA]`). Logo, sincronizar **por borda** (somente quando o estado `shouldHide` muda!):
    - Ao entrar em Touch Mode: salvar `_prevMouseVisible = Main.instance.IsMouseVisible`, definir `Main.instance.IsMouseVisible = false` e `SDL.SDL_ShowCursor(SDL.SDL_DISABLE)` (em `try/catch DllNotFoundException`).
    - Ao voltar para Mouse/Keyboard Mode ou em `Unload()`: restaurar `Main.instance.IsMouseVisible = _prevMouseVisible` e `SDL.SDL_ShowCursor(_prevMouseVisible ? SDL.SDL_ENABLE : SDL.SDL_DISABLE)`.
  - **NÃO tocar em `Main.mouseX`/`Main.mouseY`!** O posicionamento lógico continua sendo escrito por `InputInjector` e pelo Aim Stick para que cliques de menu, `Main.HoverItem`, `Vanilla: Mouse Text` (tooltips), Smart Cursor e mira continuem funcionando perfeitamente.
  - **Gancho futuro Fase 4:** centralizar o check em `public static bool ForceShowVirtualCursor { get; set; }` (default `false`) para que o Virtual Cursor/Hover Fallback da Fase 4 reative o cursor sem alterar os hooks.

---

### Anti-Patterns to Avoid
- **Usar `TextureAssets.MagicPixel` em `Core/HUD/`:** viola `D-06` / `VISL-01`. Use retângulos do `MobileHudAtlas.png` (inclusive para linha guia do grapple e barra de cooldown).
- **Esquecer `SpriteBatch.End()` + restauração no `finally`:** quebra todas as camadas subsequentes (`"Vanilla: Mouse Text"`, mods como Calamity/Magic Storage) com `InvalidOperationException` ou blur linear.
- **Chamar `Main.instance.LoadItem(id)` todo frame ou `AssetRequestMode.ImmediateLoad` em `Load()`:** gera warnings/stutters no ARM64.
- **Injetar apenas em `ModPlayer.SetControls()` esperando `doubleTapCardinalTimer` funcionar:** `doubleTapCardinalTimer` roda antes de `SetControls()`! Injete via `PlayerInput.Triggers.Current` em `PostUpdateInput()`.
- **Alocar `new List<>()`, LINQ ou concatenação de strings todo frame no `Draw()`:** causa micro-GC hitches no `.NET 10.0.4` ARM64 durante chefes.
- **Chamar `On_Main.DrawMap` quando `PostDrawFullscreenMap` resolve:** aumenta risco de quebrar mods de mapa (`ModMapLayer`).
- **Usar `Main.UIScaleWanted` ou escalar por `Main.UIScale` em cima de `CurrentResponsiveScale`:** quebra o contrato `D-09` da Fase 1 (dupla escala!). Desenhe a HUD em `InterfaceScaleType.None` usando `CurrentSafeArea` e `CurrentResponsiveScale` diretamente.
- **Esquecer `#nullable enable` no topo de arquivos novos com `?`:** gera warnings `CS8632` no compilador Roslyn do tModLoader (observado em `01-02-SUMMARY.md`).

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Debuffs `Confused`, `Frozen`, `Stoned`, `Webbed` | Lógica customizada de inversão/congelamento | `PlayerInput.Triggers.Current` em `PostUpdateInput()` | Terraria vanilla aplica exatamente todas as regras e sinergias (ex.: Gravitation Potion, Minecart) |
| Seleção de melhor poção/mount/hook | Varrer manualmente `player.inventory` | `player.QuickHeal()`, `QuickMana()`, `QuickBuff()`, `QuickMount()`, `QuickGrapple()` e `*_GetItemToUse()` | Já respeita acessórios, moedas/munição, Philosopher's Stone, mods que sobrescrevem poções |
| Renderização de ícones de mapa de mods | Parser customizado de `ModMapLayer` | `Main.DrawMap` intocado + `ModSystem.PostDrawFullscreenMap` | Preserva 100% dos ícones de mapa vanilla e de mods |
| Parser/encoder PNG com dependências | Instalar Pillow/ImageSharp | Função Python 3 stdlib de ~30 linhas (`struct` + `zlib`) | Zero instalações locais no Android (~3,7 GB livres) |
| Matemática de deadzone e escala responsiva | Novas fórmulas `Math.Sqrt`/`ScreenWidth` | `JoystickKinematics.Evaluate` e `CoordinateMapper.*` (Fase 1) | Já testados por 39 testes xUnit em CI |

## Common Pitfalls

### Pitfall 1: `GestureRecognizer.ComputePinchDelta` Misturando `World` e `Map`
**What goes wrong:** Um dedo no minimapa + um dedo no mundo gera um pinch zoom falso na câmera.
**Why it happens:** `GestureRecognizer.cs:183-184` aceita `TouchLayer.World && TouchLayer.Map` juntos.
**How to avoid:** Filtrar explicitamente por `TouchLayer targetLayer` (`World` durante gameplay; `Map` quando `Main.mapFullscreen`).

### Pitfall 2: Pinch-to-Zoom em `World` Atirando/Minerando com o 1º Dedo
**What goes wrong:** Ao aproximar dois dedos no mundo para dar zoom, o primeiro dedo aciona `InputInjector` e usa o item segurado.
**How to avoid:** Quando `worldFingerCount >= 2` (ou um pinch ocorreu até ambos os dedos levantarem), marcar `suppressWorldClick = true` no `InputInjector`.

### Pitfall 3: `doubleTapCardinalTimer` Não Dispara Dash por Timing
**What goes wrong:** Usuário faz double-tap lateral no joystick de movimento e nada acontece (nem Shield of Cthulhu nem dash de Calamity).
**Why it happens:** `Player.doubleTapCardinalTimer` é avaliado antes de `ModPlayer.SetControls()`.
**How to avoid:** Injetar `Left`/`Right`/`Up`/`Down` (e `Old` limpo) em `PlayerInput.Triggers.Current` dentro de `ModSystem.PostUpdateInput()`.

### Pitfall 4: `Main.mapFullscreenPos` Começando em `(-1, -1)` ou Pan Lutando com Vanilla
**What goes wrong:** Ao abrir o mapa fullscreen tocando no minimapa, a câmera pula para o canto superior esquerdo do mundo ou vibra durante o arraste.
**Why it happens:** O default de `Main.mapFullscreenPos` é `(-1, -1)`, e `Main.DrawMap` lê `Main.mouseLeft` / `ScrollWheelDelta` diretamente.
**How to avoid:** Inicializar `mapFullscreenPos` na posição de tile do jogador ao abrir (`player.Center / 16f`) e suprimir `Main.mouseLeft`/`mouseRight` enquanto `TouchLayer.Map` estiver arrastando/pinçando.

### Pitfall 5: `SpriteBatch` State Corrompido Entre Camadas UI
**What goes wrong:** Crash `Begin cannot be called again until End has been successfully called` ou UI inteira fica borrada/fora de escala.
**How to avoid:** Encapsular `End()` / `Begin(PointClamp)` em `try { ... } finally { End(); Begin(restoreVanillaState); }`.

### Pitfall 6: `DrawCursor` Oculto Mas `Main.mouseX/Y` Esquecido ou `IsMouseVisible` Preso
**What goes wrong:** Botões param de responder ou cursor do PC fica invisível depois de dar Reload Mods ou trocar para Mouse/KB.
**How to avoid:** Nunca parar de atualizar `Main.mouseX/Y` em Touch Mode; sempre restaurar `IsMouseVisible` e `SDL_ShowCursor` no retorno a `InputMode.MouseKeyboard` e em `Unload()`.

### Pitfall 7: `scripts/*` Vazando para o `.tmod`
**What goes wrong:** `.tmod` empacota scripts Python desnecessários.
**How to avoid:** Adicionar `scripts/*` a `buildIgnore` em `build.txt` e adicionar check no `.github/workflows/build.yml`.

### Pitfall 8: `Main.InGameUI` Null / Ordem de Auto-Hide Divergente do Hit-Test
**What goes wrong:** `NullReferenceException` no title screen ou botões invisíveis continuam bloqueando toques na tela de inventário/NPC.
**How to avoid:** Usar a **mesma** função pura `HudVisibilityPolicy.ShouldShowGameplayHud(...)` no `Draw` e no `HitTest`, sempre com null-guards (`Main.InGameUI?.CurrentState != null`, `Main.LocalPlayer != null`).

## Code Examples

### 1. Pure Python 3 Stdlib RGBA PNG Writer (`scripts/generate_hud_atlas.py`)
```python
import struct
import zlib

def write_png_rgba(path: str, width: int, height: int, pixels: bytearray) -> None:
    """pixels: len == width * height * 4 (RGBA byte order)."""
    assert len(pixels) == width * height * 4

    def chunk(chunk_type: bytes, data: bytes) -> bytes:
        crc = zlib.crc32(chunk_type + data) & 0xFFFFFFFF
        return struct.pack(">I", len(data)) + chunk_type + data + struct.pack(">I", crc)

    raw = bytearray()
    stride = width * 4
    for y in range(height):
        raw.append(0)  # filter type 0 (None)
        raw.extend(pixels[y * stride : (y + 1) * stride])

    ihdr = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)
    png = b"\x89PNG\r\n\x1a\n"
    png += chunk(b"IHDR", ihdr)
    png += chunk(b"IDAT", zlib.compress(bytes(raw), level=9))
    png += chunk(b"IEND", b"")
    with open(path, "wb") as f:
        f.write(png)
```

### 2. Pure Auto-Hide Policy (`Domain/Hud/HudVisibilityPolicy.cs`)
```csharp
namespace tModMobile.Domain.Hud;

public readonly record struct HudVisibilityContext(
    bool ModEnabled,
    bool IsTouchMode,
    bool GameMenu,
    bool PlayerInventory,
    bool MapFullscreen,
    bool DrawingPlayerChat,
    int TalkNpc,
    int Chest,
    bool InGameUiOpen);

public static class HudVisibilityPolicy
{
    public static bool ShouldShowGameplayHud(HudVisibilityContext ctx)
    {
        if (!ctx.ModEnabled || !ctx.IsTouchMode)
            return false;

        return !ctx.GameMenu
            && !ctx.PlayerInventory
            && !ctx.MapFullscreen
            && !ctx.DrawingPlayerChat
            && ctx.TalkNpc < 0
            && ctx.Chest == -1
            && !ctx.InGameUiOpen;
    }
}
```

### 3. Scoped `SamplerState.PointClamp` Draw Wrapper (`Core/HUD/MobileHudRenderer.cs`)
```csharp
// Inside LegacyGameInterfaceLayer(..., InterfaceScaleType.None)
spriteBatch.End();
try
{
    spriteBatch.Begin(
        SpriteSortMode.Deferred,
        BlendState.AlphaBlend,
        SamplerState.PointClamp,
        DepthStencilState.None,
        RasterizerState.CullNone,
        null,
        Matrix.Identity);

    // Draw entire HUD (atlas + vanilla TextureAssets + FontAssets.MouseText) in one batch
}
finally
{
    spriteBatch.End();
    spriteBatch.Begin(
        SpriteSortMode.Deferred,
        BlendState.AlphaBlend,
        Main.SamplerStateForCursor,
        DepthStencilState.None,
        RasterizerState.CullCounterClockwise,
        null,
        Matrix.Identity);
}
```

### 4. Cursor Hiding Hook Pattern (`D-17`)
```csharp
// Load():
On_Main.DrawCursor += OnDrawCursor;
On_Main.DrawThickCursor += OnDrawThickCursor;

// Static hooks (both methods are static in Terraria 1.4.4 — no `Main self` param):
private static void OnDrawCursor(On_Main.orig_DrawCursor orig, Vector2 bonus, bool smart)
{
    if (!ShouldSuppressCursor())
        orig(bonus, smart);
}

private static Vector2 OnDrawThickCursor(On_Main.orig_DrawThickCursor orig, bool smart)
{
    return ShouldSuppressCursor() ? Vector2.Zero : orig(smart);
}

private static bool ShouldSuppressCursor() =>
    !ForceShowVirtualCursor
    && ModContent.GetInstance<MobileConfig>().Enabled
    && TouchEngineSystem.CurrentMode == InputMode.Touch;

// Edge-triggered OS cursor sync in PostUpdateInput() + restore in Unload():
private void SyncNativeCursor(bool hide)
{
    if (_nativeCursorHidden == hide)
        return;

    if (hide && Main.instance != null)
    {
        _prevIsMouseVisible = Main.instance.IsMouseVisible;
        Main.instance.IsMouseVisible = false;
        try { SDL.SDL_ShowCursor(SDL.SDL_DISABLE); } catch { }
    }
    else if (Main.instance != null)
    {
        Main.instance.IsMouseVisible = _prevIsMouseVisible;
        try { SDL.SDL_ShowCursor(_prevIsMouseVisible ? SDL.SDL_ENABLE : SDL.SDL_DISABLE); } catch { }
    }
    _nativeCursorHidden = hide;
}
```

### 5. `Main.instance.LoadItem` Safe Cache (`Core/Assets/HudAtlas.cs`)
```csharp
public static Texture2D? GetItemTexture(int itemType)
{
    if (itemType <= 0 || itemType >= TextureAssets.Item.Length)
        return null;

    Asset<Texture2D> asset = TextureAssets.Item[itemType];
    if (asset == null)
        return null;

    if (!asset.IsLoaded)
    {
        Main.instance.LoadItem(itemType);
        asset = TextureAssets.Item[itemType];
    }

    return asset.IsLoaded ? asset.Value : null;
}
```

## Assumptions Log

| # | Claim | Section | Risk if Wrong |
|---|-------|---------|---------------|
| A1 | `LockOnHelper` possui métodos públicos estáticos (`CycleUseModes`, `Toggle`, `ForceUsability`, `Update`) utilizáveis fora do modo gamepad no tML `v2026.10.3.1` | Arch Pattern §4 | Baixo — CI falha rápido na compilação e há fallback simples client-side (`npc.CanBeChasedBy()`) |
| A2 | `Main.SmartCursorWanted_Mouse` existe e é `public static bool` (além de `Main.SmartCursorWanted`) no tML `v2026.10.3.1` | Arch Pattern §4 | Baixo — usar `PlayerInput.Triggers.Current.SmartCursor` evita depender do campo privado/variant |
| A3 | O estado exato do `SpriteBatch` restaurado ao fim de uma `LegacyGameInterfaceLayer` (`InterfaceScaleType.None`) usa `Main.SamplerStateForCursor` + `RasterizerState.CullCounterClockwise` + `Matrix.Identity` | Arch Pattern §1 / Code Example 3 | Médio — erro visual de blur ou culling em camadas posteriores; testar com overlays de mods no `SM-A736B` |
| A4 | Suprimir `On_Main.DrawCursor` + `On_Main.DrawThickCursor` não esconde tooltips (`"Vanilla: Mouse Text"`) nem o item arrastado (`Main.mouseItem`) | Arch Pattern §9 | Médio — verificar visualmente no `SM-A736B` ao passar/clicar em itens |
| A5 | `SDL.SDL_ShowCursor(SDL.SDL_DISABLE)` + `IsMouseVisible = false` funciona sem flicker/reset por frame no RALauncher (`SDL v2.32.10`, Android 16) | Arch Pattern §9 | Baixo — se FNA/RAL resetar, aplicar no frame em que `IsMouseVisible` voltar a `true` |
| A6 | `Main.mapFullscreenScale` tem faixa segura `[1f, 16f]` no Terraria 1.4.4 | Arch Pattern §8 | Baixo — ajustar clamp após teste no `SM-A736B` |
| A7 | `ModConfig` sem `Localization/en-US_Mods.tModMobile.hjson` compila limpo, mas adicionar `.hjson` gera labels amigáveis em inglês/português | Standard Stack / Config | Baixo — opcional incluir `en-US_Mods.tModMobile.hjson` no plano de config |
| A8 | `ItemID.Sets.Torches[item.type]` é a checagem canônica para tochas em `By Item Type` (`D-03`) | Arch Pattern §3 | Baixo — fallback seguro para `item.createTile == TileID.Torches` |
| A9 | `ModContent.Request<Texture2D>("tModMobile/Assets/Textures/MobileHudAtlas")` casa exatamente com o nome de pasta `MOD_NAME=tModMobile` usado no CI (`build.yml:19`) | Arch Pattern §1 | Baixo — verificado no primeiro load em RALauncher (`client.log`) |

## Open Questions (RESOLVED)

1. **RESOLVED — Behavior real do RALauncher com `SDL_ShowCursor` / `androidfix`:** Os planos adotam interceptação centralizada em `02-04-PLAN.md` / `MobileHudSystem.cs` (`On_Main.DrawCursor`/`On_Main.DrawThickCursor` estáticos + edge-sync de `Main.instance.IsMouseVisible` + `SDL.SDL_ShowCursor(SDL_DISABLE/SDL_ENABLE)` em `try/catch` tipado, restaurado em `MouseKeyboard`/disable/`Unload()`) e validam visualmente no checkpoint ao vivo no `SM-A736B` (`A5`).
2. **RESOLVED — Toque em espaço aberto `World` com Gameplay HUD visível:** Um toque rápido/dedo único não reclamado em `World` continua injetando `Main.mouseLeft` via `InputInjector`, enquanto `>= 2` dedos em `World` (pinch) e qualquer drag/pinch em `Map` acionam `suppressWorldClick` duro; além disso, `AimStickActive` usa um flag separado `aimStickOwnsCursor` para não apagar `Triggers.Current.MouseLeft`.
3. **RESOLVED — Ordem exata de `LockOnHelper` com Touch Mode:** `HudRuntimeBridge` usa diretamente um tracker client-side leve (`npc.CanBeChasedBy()` mais próximo na tela) com retícula pixel-art do atlas, evitando dependência de membros internos de `LockOnHelper` restritos a gamepad (`A1`).

## Environment Availability

| Dependency | Required By | Available | Version | Fallback |
|------------|------------|-----------|---------|----------|
| `python3` (`struct` + `zlib`) | Gerar `Assets/Textures/MobileHudAtlas.png` | ✓ | `3.13.5` | — |
| `Pillow` (`PIL`) | (NÃO usado) | ✗ | — | Stdlib `struct` + `zlib` (`D-06`) |
| `.NET SDK` (local) | (NÃO usado localmente) | ✗ | — | GitHub Actions `ubuntu-latest` (`net8.0`) |
| `gh` CLI | Inspecionar CI e baixar `.tmod` | ✓ | `2.95.0` (autenticado `ggxrc`) | — |
| `phone` (Shizuku) | Deploy e teste ao vivo no `SM-A736B` | ✓ | verificado em `ENVIRONMENT.md` | — |
| GitHub Actions CI (`ggxrc/tmod-mobile`) | xUnit + build `.tmod` `v2026.10.3.1` | ✓ | último run verde (~35s) | — |

**Missing dependencies with no fallback:** nenhuma.
**Missing dependencies with fallback:** `.NET SDK` local (CI no GitHub Actions) e `Pillow` (stdlib `struct` + `zlib`).

## Validation Architecture

> Ativada (`workflow.nyquist_validation` ausente em `.planning/config.json` → tratada como habilitada).

### Test Framework
| Property | Value |
|----------|-------|
| Framework | `xUnit 2.9.3` (`Microsoft.NET.Test.Sdk 18.13.0`, `xunit.runner.visualstudio 4.0.2`) |
| Config file | `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` (source-link `..\..\Domain\**\*.cs`) |
| Quick run command (CI only — proibido rodar `dotnet` localmente) | `gh workflow run build.yml` / push em `master` (`.github/workflows/build.yml`) |
| Local static & asset validation | `python3 scripts/generate_hud_atlas.py && python3 -c "import struct; d=open('Assets/Textures/MobileHudAtlas.png','rb').read(); assert d[:8]==b'\x89PNG\r\n\x1a\n'; print(struct.unpack('>II', d[16:24]))"` |

### Phase Requirements → Test Map
| Req ID | Behavior | Test Type | Automated Command | File Exists? |
|--------|----------|-----------|-------------------|-------------|
| VISL-01 | PNG válido 256×256 RGBA, zero `MagicPixel` em `Core/HUD/`, `scripts/*` em `buildIgnore` | static + python | `python3` PNG signature/IHDR check + `grep -rn "MagicPixel" Core/HUD/` (deve retornar vazio) + check CI `buildIgnore` | ❌ Wave 0 |
| HUD-01 | Deadzone, modo dinâmico/fixo, swipe-up/hold-up, swipe-down, double-tap lateral dash | unit (CI xUnit) | `dotnet test` in CI (`MovementStickLogicTests`) | ❌ Wave 0 |
| HUD-02 | Classificação `By Item Type` (arma, ferramenta, bloco, poção, tocha, mount, consumível) + override toggle + auto-swing | unit (CI xUnit) | `dotnet test` in CI (`ItemUseClassifierTests`) | ❌ Wave 0 |
| HUD-03 | Geometria em arco dentro de `CurrentSafeArea`, Grapple aim-and-release vs one-tap | unit (CI xUnit) | `dotnet test` in CI (`HudLayoutBuilderTests`) | ❌ Wave 0 |
| HUD-04 | Cálculo de fração/segundos de cooldown (`PotionSickness`) + bordas (`0`, `remaining > baseline`) | unit (CI xUnit) | `dotnet test` in CI (`CooldownMathTests`) | ❌ Wave 0 |
| HUD-05 | Layout 10 slots Horizontal vs Vertical, modo recolhido, não sobrepõe quadrante do stick | unit (CI xUnit) | `dotnet test` in CI (`HudLayoutBuilderTests`) | ❌ Wave 0 |
| HUD-06 | `GestureRecognizer.ComputePinchDelta` isolado por `TouchLayer` (`World` vs `Map`) | unit (CI xUnit) | `dotnet test` in CI (`GestureRecognizerTests` estendido) | ✅ (estender) |
| HUD-07 | Auto-hide para todas as 7 condições (`D-16`) e permanece visível durante HUDs passivas | unit (CI xUnit) | `dotnet test` in CI (`HudVisibilityPolicyTests`) | ❌ Wave 0 |
| D-17 | Cursor oculto em Touch Mode e restaurado em Mouse/KB + `Unload()` | live device | Teste manual no `SM-A736B` (`RALauncher`) | Manual-only (OS/FNA cursor) |

### Sampling Rate
- **Per task commit:** validação estática local (`python3` PNG check quando aplicável, `grep` zero refs Terraria em `Domain/`, zero `MagicPixel` em `Core/HUD/`, zero `ModPacket`).
- **Per wave merge / phase push:** push para `master` → aguardar `gh run list --repo ggxrc/tmod-mobile --limit 1` concluir `success` (`dotnet test` + build `.tmod` `v2026.10.3.1`).
- **Phase gate:** CI verde + `.tmod` baixado para `/sdcard/RALauncher/Terraria/tModLoader/Mods/` + validação ao vivo no `SM-A736B` (`2400x1080`, `client.log` sem erros):
  1. Visual pixel-art nítido (`PointClamp`), opacidade 65%→90%, zero cursor em Touch Mode (`D-17`) e cursor restaurado ao plugar mouse/teclado ou desligar mod.
  2. Multi-touch simultâneo: movimento + mira/uso + Jump + Grapple (com linha guia) + troca na Hotbar sem vazar clique para o mundo.
  3. Dash (double-tap lateral), cair de plataforma (swipe-down), voo (hold-up), `Confused`/`Frozen` idênticos ao vanilla.
  4. Quick Heal (Potion Sickness cooldown visível), Quick Mana, Quick Buff, Mount (destaque dourado), Smart Cursor, Lock-On.
  5. Pinch-to-zoom em `World` sem atacar, minimapa→mapa fullscreen (1 dedo pan, 2 dedos pinch, `X` fecha), auto-hide em inventário/baú/NPC/chat/Mod Configs.

### Wave 0 Gaps
- [ ] `scripts/generate_hud_atlas.py` + `Assets/Textures/MobileHudAtlas.png` (gerar localmente com Python 3 stdlib e validar IHDR/CRC)
- [ ] `tests/tModMobile.Domain.Tests/HudVisibilityPolicyTests.cs`, `HudLayoutBuilderTests.cs`, `ItemUseClassifierTests.cs`, `MovementStickLogicTests.cs`, `CooldownMathTests.cs`
- [ ] Estender `.github/workflows/build.yml` com checks: `scripts/*` em `buildIgnore` e zero `MagicPixel` em `Core/HUD/`.

## Security Domain

`security_enforcement` está habilitado por padrão.

### Applicable ASVS Categories

| ASVS Category | Applies | Standard Control |
|---------------|---------|-----------------|
| V2 Authentication | No | Mod 100% client-side offline/UI |
| V3 Session Management | No | Sem sessões ou tokens |
| V4 Access Control | No | Sem privilégios/servidor (`side = Client`, zero `ModPacket`) |
| V5 Input Validation | Yes | Clamps em `MobileConfig` (`[Range]`), `CoordinateMapper` (`IsFinite`, `Clamp`), `HudAtlasMap` bounds, `Main.GameZoomTarget` `[1f, 2f]`, `mapFullscreenPos` em `[10, maxTiles-10]` |
| V6 Cryptography | No | N/A |

### Known Threat Patterns for Client-Side tModLoader UI Mod
| Pattern | STRIDE | Standard Mitigation |
|---------|--------|---------------------|
| Vazamento de scripts/ferramentas no `.tmod` distribuível | Information Disclosure | `buildIgnore` com `scripts/*` + check automatizado em `.github/workflows/build.yml` |
| Violação de copyright (APK assets) | Legal / Compliance | Atlas 100% autoral gerado por `scripts/generate_hud_atlas.py` + `TextureAssets` em runtime |
| Quebra de cliente/servidor multiplayer | Tampering / DoS | Estritamente `side = Client`, zero `ModPacket`, CI grep check |
| Cursor nativo preso invisível após crash/unload | Availability | Restauração em `Unload()`, modo desativado (`!config.Enabled`) e retorno a `InputMode.MouseKeyboard` |
| Crashes por índice inválido (`Item[type]`, `buffTime[idx]`, `InGameUI == null`) | Availability | Bounds checks em `GetItemTexture`, `FindBuffIndex >= 0`, `Main.InGameUI?.CurrentState != null` |

## Sources

### Primary (HIGH confidence)
- Código-fonte do repositório lido nesta sessão: `build.txt`, `tmod-mobile.csproj`, `Common/Config/MobileConfig.cs`, `Domain/Input/*`, `Core/Touch/*`, `Core/Input/*`, `Core/Debug/DiagnosticOverlaySystem.cs`, `.github/workflows/build.yml`, `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj`
- Verificação local do ambiente: `python3 3.13.5` (`struct`, `zlib`), ausência de `PIL`, `gh 2.95.0`, histórico `gh run list` em `ggxrc/tmod-mobile`
- `.planning/phases/02-terraria-mobile-1-4-4-gameplay-hud-authorial-pixel-art-atlas/02-CONTEXT.md`, `.planning/REQUIREMENTS.md`, `ENVIRONMENT.md`, `GEMINI.md`

### Secondary (MEDIUM confidence)
- `docs.tmodloader.net` (via `search_web`): `ModContent.Request<Texture2D>` / `AssetRequestMode`, `Main.instance.LoadItem`, `TextureAssets.SmartDig`/`Cursors`/`HbLock`/`MapIcon`, `Main.GameZoomTarget`, `Main.mapStyle`/`miniMapX`/`miniMapY`/`miniMapWidth`/`miniMapHeight`/`mapFullscreen`/`mapFullscreenPos`/`mapFullscreenScale`/`mapEnabled`/`mapReady`, `ModMapLayer`, `ModSystem.PreDrawMapIconOverlay`/`PostDrawFullscreenMap`, `Main.DrawCursor`/`DrawThickCursor`, `Main.drawingPlayerChat`/`InGameUI`/`SmartCursorIsUsed`/`SmartCursorWanted`, `Player.selectedItem`/`talkNPC`/`chest`/`gravDir`/`control*`/`release*`/`fallThrough`/`reuseDelay`/`potionDelay`/`potionDelayTime`/`FindBuffIndex`/`buffTime`/`doubleTapCardinalTimer`/`QuickHeal`/`QuickMana`/`QuickBuff`/`QuickMount`/`QuickGrapple` (+ `*_GetItemToUse`)/`mount.Active`, `BuffID.PotionSickness`/`ManaSickness`, `Item.createTile`/`createWall`/`pick`/`axe`/`hammer`/`healLife`/`channel`/`autoReuse`, `TriggersSet`
- `github.com/tModLoader/tModLoader` (via `search_web`): `ExampleDashPlayer` (`DashDown=0, DashUp=1, DashRight=2, DashLeft=3`), ordem de `doubleTapCardinalTimer` antes de `ModPlayer.SetControls()`, `Main.DrawMap` método de instância
- `github.com/FNA-XNA/FNA` (via `search_web`): `SDL2_FNAPlatform.OnIsMouseVisibleChanged` → `SDL.SDL_ShowCursor(visible ? 1 : 0)`

### Tertiary (LOW confidence — marcado no Assumptions Log)
- Comportamento interno não-decompilado diretamente neste aparelho de `LockOnHelper`, `Main.SmartCursorWanted_Mouse`, `SpriteBatch` exato de `Main.DrawInterface`, `DrawCursor` vs `HoverItem`, `SDL_ShowCursor` sob RALauncher `androidfix`, e faixa exata de `Main.mapFullscreenScale`.

## Metadata

**Confidence breakdown:**
- Standard stack & tooling: HIGH — zero novos pacotes, CI verde e Python 3 stdlib confirmados
- Architecture & Phase 1 reuse: HIGH — todos os arquivos-fonte lidos diretamente nesta sessão
- tML 1.4.4 APIs & hooks: MEDIUM-HIGH — documentados em `docs.tmodloader.net`/GitHub, alguns membros internos marcados em Assumptions Log para o 1º compile CI
- On-device behavior (RALauncher `SDL_ShowCursor`, `DrawCursor` vs tooltips, mapa fullscreen): MEDIUM — requer teste ao vivo no `SM-A736B`

**Research date:** 2026-12-25
**Valid until:** 2027-01-24 (30 dias; tML pinado em `v2026.10.3.1`)
