# Phase 04: Universal Mod UI Adapter, Virtual Keyboard & Virtual Cursor Fallback - Context

**Gathered:** 2026-12-25
**Status:** Ready for planning

<domain>
## Phase Boundary

Ensure native tModLoader screens (Mod Browser, Manage Mods, Mod Configs, Chat) and arbitrary third-party modded UIs (e.g., Magic Storage, Recipe Browser, Boss Checklist, Calamity, Thorium, Fargo's) work end-to-end by touch on `2400x1080` High DPI without breaking unknown interface layers:
- Preservation of all unknown `GameInterfaceLayer` entries and zero destructive `Main.UIScaleWanted` mutation (`MODU-01`)
- Universal touch gesture translator (`tap`, `long-press` with radial ring, `drag` scroll/pan, `double-tap`) (`MODU-02`)
- Responsive viewport framing & safe-area hitbox adaptation (`MODU-03`)
- Automatic `SDL_StartTextInput` virtual keyboard + top input mirror bar + manual fallback toggle (`MODU-04`)
- Optional Virtual Cursor / Hover Fallback Mode (`MODU-05`)
- Definitive root-cause investigation & fix for Phase 2 live-test bug (`auto-use` / item triggered while moving on `SM-A736B`)

Out of scope for Phase 4: Tabbed Mobile Inventory, Chests/Shops, and Main Menus (Phase 5).

</domain>

<decisions>
## Implementation Decisions

### Gestos Universais em UI (`MODU-01`, `MODU-02`, `MODU-03`)
- **D-01:** Tradutor universal de gestos em qualquer `UIState`/`UIElement` e `LegacyGameInterfaceLayer`: **Tap** = clique esquerdo, **Long-Press (450ms com anel radial pixel-art do atlas)** = clique direito, **Arraste** = scroll (`ScrollWheelDeltaForUI`) ou drag-pan, e **Double-tap** = duplo clique.
- **D-02:** Preservação absoluta de todas as camadas `GameInterfaceLayer` desconhecidas e de terceiros; nunca mutar `Main.UIScaleWanted` destrutivamente. Barras inferiores (`Apply`, `Reload`, `Back`) permanecem acessíveis dentro de `CurrentSafeArea`.

### Teclado Virtual IME (`MODU-04`)
- **D-03:** Ativar o teclado nativo do Android **automaticamente** por borda (`SDL_StartTextInput` / `SDL_StopTextInput` com debounce + `SDL_SetTextInputRect`) ao tocar em qualquer campo de texto vanilla, tML ou de mod.
- **D-04:** Exibir **barra espelho ancorada no topo** (com botões **Confirm** e **Cancel**) quando o teclado virtual cobrir o campo alvo, suportando caracteres acentuados (`ã`, `é`, `ç`) sem loops de foco, mais **botão manual de teclado** como fallback universal.

### Virtual Cursor / Hover Fallback Mode (`MODU-05`)
- **D-05:** O **Virtual Cursor / Hover Fallback Mode** é ativado/desativado **exclusivamente dentro de `ModConfig`** (sem botão flutuante permanente na tela).
- **D-06:** Quando ligado, arrastar em qualquer área move um cursor pixel-art visível (reaproveitando o hook `MobileHudSystem.ForceShowVirtualCursor` da Fase 2) disparando tooltips de hover, acompanhado de botões dedicados **Left-Click**, **Right-Click**, **Drag-Lock** e **Scroll**.

### Carry-Forward Bug da Fase 2 (Testes Reais `SM-A736B`)
- **D-07:** Incluir investigação e correção definitiva do bug relatado no `SM-A736B`: item sendo usado ao se movimentar mesmo após bloquear `TouchLayer.World` em `3b4728f` (investigar eventos sintéticos SDL/RALauncher `androidfix`, `SDL_HINT_TOUCH_MOUSE_EVENTS`, `Mouse.GetState()` e estado residual do `AimStick`).

### the agent's Discretion
- Heurísticas para detectar foco de input de texto em telas vanilla/tML/mod.
- Design exato do anel radial de 450ms e do sprite de cursor virtual no atlas `MobileHudAtlas.png` (gerado via Python 3 stdlib).

</decisions>

<canonical_refs>
## Canonical References

- `.planning/PROJECT.md`
- `.planning/REQUIREMENTS.md` (`MODU-01`..`MODU-05`)
- `.planning/ROADMAP.md`
- `.planning/STATE.md`
- `.planning/phases/02-terraria-mobile-1-4-4-gameplay-hud-authorial-pixel-art-atlas/02-CONTEXT.md`
- `ENVIRONMENT.md` (local, untracked)

</canonical_refs>

<deferred>
## Deferred Ideas

None — Tabbed Mobile Inventory, Chests/Shops, and Main Menus belong to Phase 5.

</deferred>

---
*Phase: 04-Universal Mod UI Adapter, Virtual Keyboard & Virtual Cursor Fallback*
*Context gathered: 2026-12-25*
