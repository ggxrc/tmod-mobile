# Phase 05: Faithful Mobile Inventory, Containers & Menus - Context

**Gathered:** 2026-12-25
**Status:** Ready for planning

<domain>
## Phase Boundary

Deliver the complete Terraria Mobile 1.4.4 experience across Inventory, Containers (Chests/Shops), Crafting, and Main Menus purely by touch while keeping vanilla `GameInterfaceLayer` anchor names intact:
- Tabbed Terraria Mobile 1.4.4 **Inventory Shell** (`SCRN-01`)
- Full touch item manipulation (`SCRN-02`)
- Touch-adapted **Chests**, **NPC Shops**, and crafting (`SCRN-03`)
- Touch-adapted **Main Menus** (`SCRN-04`)

Out of scope: server-side mechanics (`ModPacket`), ripping official APK assets, or per-mod hardcoded inventory clones.

</domain>

<decisions>
## Implementation Decisions

### Inventário Mobile em Abas (`SCRN-01`)
- **D-01:** Substituir a tela de inventário em Touch Mode por um **shell em abas fiel ao Terraria Mobile 1.4.4**: **Inventory/Backpack**, **Crafting** (com filtros de categoria), **Equipment & Loadouts 1–3**, **Housing** (query de quarto e alocação de NPC), **Bestiary** e **Journey Duplication**.
- **D-02:** Preservar intacta a âncora `"Vanilla: Inventory"` em `GameInterfaceLayer` para não quebrar mods adjacentes (ex.: Magic Storage, Recipe Browser).

### Manipulação de Itens por Toque (`SCRN-02`)
- **D-03:** **Tap** seleciona o item (destaque + painel de resumo/tooltip); **double-tap ou arraste** move/equipa/transfere.
- **D-04:** Incluir botões dedicados táteis: **Split Stack** com slider, **Trash** (bloqueado em itens Favoritos), **Favorite**, **Sort** e ações em massa de baú (**Quick Stack / Deposit All / Loot All / Restock**).

### Baús, Lojas de NPC & Crafting (`SCRN-03`)
- **D-05:** **Chests** e **NPC Shops** usam alvos táteis ampliados com **proteção contra toque acidental** (confirmação em dois toques) apenas em ações de **Compra/Venda de alto valor**.
- **D-06:** Crafting suporta **tap para craftar 1** e **hold para craftar vários**.

### Menus Principais (`SCRN-04`)
- **D-07:** Adaptar os **Menus Principais** (Título, Seleção/Criação de Player e Mundo com teclado virtual da Fase 4, e Settings) com **alvos de toque ampliados**, **scroll inercial por arraste** e **margens `CurrentSafeArea` em `2400x1080`**, permitindo jogar ponta a ponta sem o overlay externo do RALauncher.

### Carry-Forward
- Tudo renderizado com o atlas pixel-art autoral `Assets/Textures/MobileHudAtlas.png` (`SamplerState.PointClamp`, zero `MagicPixel`) + `TextureAssets` vanilla.
- Troca automática Touch ↔ Mouse/KB restaura instantaneamente o inventário e menus vanilla quando o usuário usa mouse/teclado.

### the agent's Discretion
- Limiar de valor (ex.: moedas de ouro/platina) para disparar proteção contra toque acidental em Compra/Venda.
- Velocidade de repetição do hold-to-craft-many e curva de desaceleração do scroll inercial.

</decisions>

<canonical_refs>
## Canonical References

- `.planning/PROJECT.md`
- `.planning/REQUIREMENTS.md` (`SCRN-01`..`SCRN-04`)
- `.planning/ROADMAP.md`
- `.planning/STATE.md`
- `.planning/phases/04-universal-mod-ui-adapter-virtual-keyboard-virtual-cursor-fallback/04-CONTEXT.md`
- `ENVIRONMENT.md` (local, untracked)

</canonical_refs>

<deferred>
## Deferred Ideas

None — v2 items (`MODP-01`..`MODP-06`) remain in `REQUIREMENTS.md` backlog.

</deferred>

---
*Phase: 05-Faithful Mobile Inventory, Containers & Menus*
*Context gathered: 2026-12-25*
