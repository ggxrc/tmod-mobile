# Phase 03: Touch Controls Editor, Layout Profiles & Custom ModKeybind Buttons - Context

**Gathered:** 2026-12-25
**Status:** Ready for planning

<domain>
## Phase Boundary

Deliver the in-game Terraria Mobile 1.4.4-style **Touch Controls Editor**, persistent JSON layout profiles, and customizable touch buttons bound to any installed mod's `ModKeybind`:
- Visual Touch Controls Editor opened from `ModConfig` (`EDIT-01`)
- 4+ persistent JSON layout profiles (`System.Text.Json`) with mid-combat switching (`EDIT-02`)
- Custom touch buttons bound to `KeybindLoader.Keybinds` grouped by mod name (`EDIT-03`)

Out of scope for Phase 3: Universal Mod UI Adapter, IME virtual keyboard, Virtual Cursor fallback, and Phase 2 `auto-use` live-test fix (Phase 4); Mobile Inventory, Chests/Shops, and Main Menus (Phase 5).

</domain>

<decisions>
## Implementation Decisions

### Acesso & Experiência do Editor (`EDIT-01`)
- **D-01:** O **Touch Controls Editor** é aberto **exclusivamente dentro de `ModConfig`** (`Settings → Mod Configuration`), sem botão extra poluindo a HUD de gameplay.
- **D-02:** A experiência do editor segue o padrão **Terraria Mobile 1.4.4**: arrastar controles diretamente na tela, selecionar controle para ajustar tamanho/opacidade via sliders, toggle de **Snap to Grid**, paleta categorizada para adicionar/remover controles, configuração de gestos swipe-up/down dos sticks, e barra **Apply / Cancel / Reset to Default**.

### Perfis de Layout (`EDIT-02`)
- **D-03:** **4 perfis padrão** persistidos em JSON (`System.Text.Json`, sobrevivendo a restart no `SM-A736B`): **Combate**, **Construção**, **Exploração** e **Custom**, com suporte a criar/renomear novos perfis.
- **D-04:** Troca de perfil disponível tanto dentro do Editor quanto em combate através de um botão **Cycle Profile** (posicionável/removível pelo próprio Editor).

### Botões Customizados de `ModKeybind` (`EDIT-03`)
- **D-05:** O **Keybind Picker** lista todos os `KeybindLoader.Keybinds` registrados **agrupados por nome do mod** (ex.: Calamity, Thorium, Fargo's).
- **D-06:** Cada botão customizado permite configurar **rótulo curto**, **cor**, **ícone vanilla `TextureAssets`** e modo de disparo **Tap** ou **Hold**.

### Carry-Forward das Fases 1 e 2
- Todos os visuais do Editor e botões customizados utilizam o atlas pixel-art autoral `Assets/Textures/MobileHudAtlas.png` (região reservada / sprites adicionais via `scripts/generate_hud_atlas.py`, Python 3 stdlib, `SamplerState.PointClamp`, zero `MagicPixel`).
- Estritamente `side = Client`, zero `ModPacket`, geometria confinada em `CurrentSafeArea` com `CoordinateMapper.ComputeResponsiveScale`.

### the agent's Discretion
- Formato exato do schema JSON em `Main.SavePath` (e validação/fallback contra arquivo corrompido).
- Tamanho da grade de Snap to Grid e layout interno da paleta categorizada.
- Estratégia para disparar `ModKeybind` em runtime (`PlayerInput.Triggers.Current.KeyStatus` / `ModKeybind.GetAssignedKeys`).

</decisions>

<canonical_refs>
## Canonical References

- `.planning/PROJECT.md`
- `.planning/REQUIREMENTS.md` (`EDIT-01`, `EDIT-02`, `EDIT-03`)
- `.planning/ROADMAP.md`
- `.planning/STATE.md`
- `.planning/phases/02-terraria-mobile-1-4-4-gameplay-hud-authorial-pixel-art-atlas/02-CONTEXT.md`
- `ENVIRONMENT.md` (local, untracked)

</canonical_refs>

<deferred>
## Deferred Ideas

None — Universal Mod UI Adapter, IME, Virtual Cursor, and Phase 2 `auto-use` bug investigation belong to Phase 4; Mobile Inventory/Chests/Shops/Menus belong to Phase 5.

</deferred>

---
*Phase: 03-Touch Controls Editor, Layout Profiles & Custom ModKeybind Buttons*
*Context gathered: 2026-12-25*
