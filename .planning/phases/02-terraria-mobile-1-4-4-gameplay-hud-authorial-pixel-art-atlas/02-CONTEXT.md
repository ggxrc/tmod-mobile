# Phase 02: Terraria Mobile 1.4.4 Gameplay HUD & Authorial Pixel-Art Atlas - Context

**Gathered:** 2026-12-25
**Status:** Ready for planning

<domain>
## Phase Boundary

Deliver a complete, touch-playable Terraria Mobile 1.4.4 gameplay HUD rendered with an original authorial pixel-art atlas (`SamplerState.PointClamp`) plus vanilla runtime `TextureAssets` icons:
- Original authorial pixel-art UI atlas (`VISL-01`) with zero `MagicPixel` placeholders and zero copyrighted Mobile APK assets
- Dual virtual joysticks: Movement stick (dynamic/fixed, walk, swim, flight, swipe-up/hold-up jump, double-tap lateral dash, swipe-down platform drop, debuffs preserved) (`HUD-01`) and Aim/Use stick (`By Item Type` / `Aim Only` / `Aim & Use` modes, HUD toggle, auto-swing/auto-use) (`HUD-02`)
- Action buttons (Jump, Grapple aim-and-release stick or one-tap, Interact, Smart Cursor, Lock-On) (`HUD-03`)
- Quick action buttons (Quick Heal, Quick Mana, Quick Buff, Mount) with cooldown/Potion Sickness feedback (`HUD-04`)
- 10-slot Touch Hotbar (Horizontal or Vertical, collapsible, zero world click leakage) (`HUD-05`)
- Two-finger Pinch-to-Zoom on open world space (optional `+`/`-` buttons) and interactive Minimap / Fullscreen Map (tap-to-open, 1-finger pan, 2-finger pinch-to-zoom, modded map icons preserved) (`HUD-06`)
- Automatic gameplay HUD auto-hide when menus, inventory, chests, map, chat, or modal mod UIs are open (`HUD-07`)

Out of scope for Phase 2: Touch Controls Editor, drag/resize/grid snap, JSON layout profiles, and custom `ModKeybind` buttons (Phase 3); Universal Mod UI Adapter, IME virtual keyboard, and Virtual Cursor fallback (Phase 4); Tabbed Mobile Inventory, Chests/Shops, and Main Menus (Phase 5).

</domain>

<decisions>
## Implementation Decisions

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

</decisions>

<canonical_refs>
## Canonical References

**Downstream agents MUST read these before planning or implementing.**

### Project & Phase Governance
- `.planning/PROJECT.md` — Core value, constraints, `SM-A736B` RALauncher runtime baseline, pure `side = Client` rule
- `.planning/REQUIREMENTS.md` — Formal v1 requirements (`VISL-01`, `HUD-01`..`HUD-07`)
- `.planning/ROADMAP.md` — Phase 2 goal, `mvp` mode, and 5 observable success criteria
- `.planning/STATE.md` — Current project state and accumulated decisions
- `.planning/phases/01-ci-pipeline-pure-domain-core-native-multi-touch-engine/01-CONTEXT.md` — Locked Phase 1 contracts (`D-01`..`D-14`: auto mode switching, `fingerId` ownership, responsive scale & safe-area `%`, `MobileConfig` discipline)

### Architecture, Stack & Pitfall Specs
- `.planning/research/ARCHITECTURE.md` — 4-layer split, `InputIntent` / `ModPlayer.SetControls()` contract, HUD rendering layer guidelines
- `.planning/research/PITFALLS.md` — Pitfalls relevant to HUD, touch leakage, `ModPlayer.SetControls` timing, camera zoom, and `PointClamp` pixel-art rendering

### Local Environment (Untracked)
- `ENVIRONMENT.md` — Android `SM-A736B` environment rules, GitHub Actions `.tmod` build loop, RALauncher paths

</canonical_refs>

<code_context>
## Existing Code Insights

### Reusable Assets
- `Domain/Input/InputIntent.cs` — Existing record struct (`MoveX`, `MoveY`, `JumpHeld`, `JumpPressed`, `UseItemHeld`, `AimX`, `AimY`) — extend cleanly for Phase 2 actions (grapple aim/trigger, interact, smart cursor, lock-on, quick heal/mana/buff/mount, hotbar select, drop platform, dash).
- `Domain/Input/JoystickKinematics.cs` — Pure deadzone/magnitude math already unit-tested; reuse for Movement, Aim/Use, and Grapple directional sticks.
- `Domain/Input/CoordinateMapper.cs` — Centralized `NormToScreen`, `ComputeResponsiveScale`, and `ComputeSafeArea` used by all HUD layouts.
- `Domain/Input/FingerRouter.cs` — Per-`fingerId` ownership arbitration (`Editor > UI > HUD > Map > World`).
- `Core/Touch/TouchEngineSystem.cs` — Already drains SDL2 multi-touch events, computes `CurrentViewport`, `CurrentSafeArea`, `CurrentResponsiveScale`, and calls `HitTest(pos, ...)`. Hook Phase 2 HUD & Map hit-testing here before falling back to `World`.
- `Core/Input/MobileControlPlayer.cs` — Hook `InputIntent` injection inside `SetControls()`.
- `Core/Input/InputInjector.cs` — Already sets `Main.LocalPlayer.mouseInterface = true` when `hasHudClaim` is true and handles unclaimed primary finger clicks.
- `Common/Config/MobileConfig.cs` — `ConfigScope.ClientSide` config currently holding Phase 1 fields (`Enabled`, `LongPressMs`, safe-area `%` sliders, `ShowDiagnosticOverlay`).

### Established Patterns
- Pure, dependency-free domain logic under `Domain/` source-linked into `tests/tModMobile.Domain.Tests/` (xUnit, `net8.0`, run in GitHub Actions).
- `build.txt` (`side = Client`, `buildIgnore`) keeps `.tmod` clean — add any atlas generator script folder (e.g., `scripts/*`) to `buildIgnore` if created.
- Commits exclusively on `master`; push to `origin` authorized for CI build and live `SM-A736B` verification on RALauncher.

### Integration Points
- `TouchEngineSystem.HitTest()` — Expand to classify touches against active HUD controls (`TouchLayer.Hud`) and Minimap/Fullscreen Map (`TouchLayer.Map`), leaving open gameplay area as `TouchLayer.World` (eligible for pinch-to-zoom).
- `ModSystem.ModifyInterfaceLayers()` — Draw gameplay HUD with `SamplerState.PointClamp` using the authorial atlas PNG in `Assets/Textures/`, guarded by auto-hide (`D-16`) and `TouchEngineSystem.CurrentMode == InputMode.Touch`.
- `Core/Input/MobileControlPlayer.cs` — Consume `InputIntent` inside `SetControls()` (respecting `Confused`/`Frozen`).
- `ModConfig` (`Common/Config/MobileConfig.cs`) — Add Phase 2 active settings (`ControlsOpacity`, `MovementStickMode`, `AimUseMode`, `HotbarOrientation`, `GrappleMode`, `ShowZoomButtons`).

</code_context>

<specifics>
## Specific Ideas

- **Fidelidade ao Terraria Mobile 1.4.4:** controles em arco no lado direito, joystick de movimento dinâmico à esquerda, `By Item Type` no Aim/Use stick, visual translúcido escuro com borda fina e ícones vanilla sobre bases pixel-art autorais.
- **Cursor oculto no toque:** o usuário reportou que nos testes de toque no aparelho o cursor sempre apareceu; em Touch Mode o cursor deve ficar oculto (reaparecendo no Mouse/Keyboard Mode ou no futuro Virtual Cursor da Fase 4).
- **Pipeline de arte sustentável:** gerar o atlas PNG real via script e commitar em `Assets/Textures/` para facilitar ajustes finos mantendo `SamplerState.PointClamp`.

</specifics>

<deferred>
## Deferred Ideas

None — discussion stayed within Phase 2 scope. (Touch Controls Editor, JSON layout profiles e `ModKeybind` buttons pertencem à Fase 3; Universal Mod UI Adapter, IME e Virtual Cursor à Fase 4; Inventário Mobile em abas, Baús/Lojas e Menus à Fase 5.)

</deferred>

---

*Phase: 02-Terraria Mobile 1.4.4 Gameplay HUD & Authorial Pixel-Art Atlas*
*Context gathered: 2026-12-25*
