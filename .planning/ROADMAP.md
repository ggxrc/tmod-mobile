# Roadmap: tmod-mobile

## Overview

`tmod-mobile` is a pure client-side (`side = Client`) tModLoader `1.4.4.9+2026.10.3.1` mod delivered across **5 vertical-slice phases** (`mvp` mode). Each phase produces a CI-compiled `.tmod` artifact validated by automated xUnit tests on `ubuntu-latest` and tested live on **RALauncher (`SM-A736B`, Android 16, `2400x1080` High DPI)**.

The roadmap front-loads the highest technical risks — headless CI packaging, pure domain math, and native SDL2 multi-touch input — before layering the pixel-art gameplay HUD, touch controls editor with `ModKeybind` support, universal mod UI adaptation with virtual keyboard/cursor fallback, and full mobile inventory/menu replacements.

## Phases

**Phase Numbering:**
- Integer phases (1, 2, 3, 4, 5): Planned vertical-slice milestone work
- Decimal phases (e.g., 2.1): Urgent insertions (marked with INSERTED)

- [x] **Phase 1: CI Pipeline, Pure Domain Core & Native Multi-Touch Engine** - Headless GitHub Actions `.tmod` build + xUnit suite, client-side `buildIgnore` hygiene, pure input/coordinate domain logic, real SDL2 multi-touch bridge, auto/manual Touch ↔ Mouse/KB switching, and diagnostic overlay.
- [x] **Phase 2: Terraria Mobile 1.4.4 Gameplay HUD & Authorial Pixel-Art Atlas** - Original pixel-art UI atlas (`PointClamp`) + vanilla icons, dual virtual joysticks, mobile action/quick buttons, horizontal/vertical touch hotbar, pinch-to-zoom, touch minimap/fullscreen map, and HUD auto-hide.
- [x] **Phase 3: Touch Controls Editor, Layout Profiles & Custom ModKeybind Buttons** - In-game drag/resize/opacity editor with palette and Apply/Cancel/Reset, 4+ persisted JSON profiles with mid-combat cycling, and customizable touch buttons bound to any installed mod's `ModKeybind`.
- [x] **Phase 4: Universal Mod UI Adapter, Virtual Keyboard & Virtual Cursor Fallback** - Non-destructive `GameInterfaceLayer` preservation, universal tap/long-press/drag gesture translation, responsive safe-area framing for tML/mod UIs, automatic `SDL_StartTextInput` virtual keyboard with mirror bar, and optional Virtual Cursor/Hover fallback mode.
- [x] **Phase 5: Faithful Mobile Inventory, Containers & Menus** - Tabbed Terraria Mobile 1.4.4 inventory shell, full touch item manipulation, touch-adapted Chests & NPC Shops with high-value tap protection, and touch-adapted Main Menus with inertial scrolling and safe-area margins.
- [x] **Phase 6: Final Visual Design & Terraria Mobile 1.4.4 Polish (v1 Close-Out)** - Finalizar a interface de toque com base nas seis imagens e no vídeo, do título ao jogo e às telas dos mods.
- [x] **Phase 7: Mod UI Polish, Window Centering & Integrated Layout Editor**

## Phase Details

### Phase 1: CI Pipeline, Pure Domain Core & Native Multi-Touch Engine
**Goal**: Deliver a verified, CI-built client-side `.tmod` with genuine SDL2 multi-touch capture, accurate DPI/scale-aware coordinate mapping, clean Touch ↔ Mouse/KB switching, and an optional diagnostic overlay on `SM-A736B`.
**Mode:** mvp
**Depends on**: Nothing (first phase)
**Requirements**: BUILD-01, BUILD-02, INPT-01, INPT-02, INPT-03, INPT-04, INPT-05
**Success Criteria** (what must be TRUE):
  1. GitHub Actions (`ubuntu-latest`) compiles the mod for `net8.0` / `tModLoader v2026.10.3.1`, passes all xUnit domain tests (`CoordinateMapper`, `FingerRouter`, `GestureRecognizer`, `JoystickKinematics`), and publishes a clean `.tmod` artifact excluding `ENVIRONMENT.md`, `.planning/*`, `.github/*`, and `tests/*` (`side = Client`, zero local `.NET SDK` installed on the phone).
  2. Launching the `.tmod` in RALauncher on `SM-A736B` with the external launcher overlay off captures multiple simultaneous finger touches via `SDL_AddEventWatch` without GC crashes, dropped events, or `client.log` errors, and falls back cleanly to desktop mouse/pointer input when no touch occurs.
  3. Enabling Touch Mode suppresses duplicate synthetic mouse events (`SDL_HINT_TOUCH_MOUSE_EVENTS = "0"`, restored on `Unload()` and Mouse/KB mode), and per-`fingerId` ownership locking (`Editor > UI > HUD > Map > World`) prevents claimed touches from leaking clicks into the world.
  4. Moving a finger across the `2400x1080` High DPI screen (including under camera zoom, RALauncher `renderscale`, and inverted gravity) maps accurately across `Normalized → Screen → UI → World` coordinates when verified against the optional Input Diagnostic Overlay (off by default in `ModConfig`), showing active finger IDs, coordinates, input mode, and owning layer.
  5. Toggling manually or switching automatically between **Touch** and **Mouse/Keyboard** modes takes effect immediately without restarting the game, and joining a server or loading alongside vanilla clients succeeds as a pure `side = Client` mod.
**Plans**: 3 plans

Plans:
**Wave 1**
- [ ] 01-01-PLAN.md — Pure Domain Core (`Domain/Input/*`) + xUnit Test Suite (`tests/tModMobile.Domain.Tests/*`)

**Wave 2** *(blocked on Wave 1 completion)*
- [ ] 01-02-PLAN.md — Repo Hygiene, `0.1.0` Scaffold Cleanup, `ggxrc/tmod-mobile` & Headless CI Pipeline

**Wave 3** *(blocked on Wave 2 completion)*
- [ ] 01-03-PLAN.md — Native SDL2 Multi-Touch Bridge, Automatic Mode Switching, InputInjector, Diagnostic Overlay & Live `SM-A736B` Verification
**UI hint**: no

### Phase 2: Terraria Mobile 1.4.4 Gameplay HUD & Authorial Pixel-Art Atlas
**Goal**: Players can explore, fight bosses, mine, grapple, use quick items, zoom, and navigate the map entirely by touch using authentic Terraria Mobile 1.4.4 controls rendered with original pixel art.
**Mode:** mvp
**Depends on**: Phase 1
**Requirements**: VISL-01, HUD-01, HUD-02, HUD-03, HUD-04, HUD-05, HUD-06, HUD-07
**Success Criteria** (what must be TRUE):
  1. All HUD controls, joysticks, and buttons render using the original authorial Terraria-style pixel-art atlas (`SamplerState.PointClamp`) plus vanilla runtime `TextureAssets` icons, with zero placeholder `MagicPixel` rectangles and zero copyrighted Mobile APK assets.
  2. Player can walk, swim, fly, jump (swipe-up/hold-up), dash (double-tap lateral), and drop through platforms (swipe-down) with the movement joystick (fixed or dynamic) while debuffs (`Confused`, `Frozen`) behave identically to vanilla, and simultaneously aim/use items with the Aim/Use joystick in both `Aim Only` and `Aim & Use` modes (including mode toggle and auto-swing).
  3. Player can operate Jump, Grapple (aim-and-release stick with preview line or one-tap), Interact, Smart Cursor, Lock-On, Quick Heal/Mana/Buff/Mount (with visible Potion Sickness / cooldown feedback), and a 10-slot Horizontal or Vertical Touch Hotbar (collapsible, zero world click leakage).
  4. Two-finger pinch-to-zoom on open world space (and optional `+`/`-` buttons) smoothly zooms the camera; tapping the minimap opens the fullscreen map supporting one-finger pan and two-finger pinch-to-zoom while preserving third-party modded map icons.
  5. Opening menus, inventory, chests, or modal mod UIs hides combat controls and restores them on return. Phase 6 revises HUD-07 for movement and contextual actions in ordinary inventory. Verify via CI `.tmod` + xUnit tests and live play on `SM-A736B` (`2400x1080` safe-area layout).
**Plans**: TBD
**UI hint**: yes

### Phase 3: Touch Controls Editor, Layout Profiles & Custom ModKeybind Buttons
**Goal**: Players can customize every touch control's layout, manage 4+ persistent layout profiles, and bind any installed mod's `ModKeybind` to customizable on-screen touch buttons mid-session.
**Mode:** mvp
**Depends on**: Phase 2
**Requirements**: EDIT-01, EDIT-02, EDIT-03
**Success Criteria** (what must be TRUE):
  1. Player can open the in-game Touch Controls Editor, drag, resize, change opacity, toggle grid snap, add/remove controls from a categorized palette, toggle swipe-up/down stick behaviors, and cleanly confirm via **Apply**, **Cancel**, or **Reset to Default**.
  2. Player can create, edit, and persist 4 or more layout profiles in `System.Text.Json` (surviving game restart on `SM-A736B`) and switch between them inside the editor or mid-combat via an on-screen **Cycle Profile** button.
  3. With a content mod installed (e.g., Calamity, Thorium, or Fargo's), the editor's Keybind Picker lists all registered `KeybindLoader.Keybinds` grouped by mod name, and adding a custom button (custom label, icon, color, Tap or Hold trigger) fires that mod's keybind reliably during live combat.
  4. CI compiles the `.tmod` and passes xUnit tests covering `LayoutProfileStore` JSON round-trip, validation, and profile switching; verified live on RALauncher `SM-A736B`.
**Plans**: TBD
**UI hint**: yes

### Phase 4: Universal Mod UI Adapter, Virtual Keyboard & Virtual Cursor Fallback
**Goal**: Native tModLoader screens and arbitrary third-party modded UIs (e.g., Magic Storage, Recipe Browser, Boss Checklist, Calamity) are fully navigable, scrollable, typeable, and hover-inspectable by touch on `2400x1080` High DPI without breaking any unknown interface layers.
**Mode:** mvp
**Depends on**: Phase 1, Phase 2
**Requirements**: MODU-01, MODU-02, MODU-03, MODU-04, MODU-05
**Success Criteria** (what must be TRUE):
  1. With `tmod-mobile` active alongside third-party mods, all unknown/custom `GameInterfaceLayer` entries remain intact (no deleted/hidden mod HUDs) and global `Main.UIScaleWanted` is never destructively mutated.
  2. On native tML screens (Mod Browser, Manage Mods, Mod Configs, Chat) and modded `UIState`/`UIElement` panels, players can **tap** to left-click, **long-press** (with visible radial hold ring) to right-click, **drag** to scroll lists or pan panels, and **double-tap** to double-click, with bottom action bars (Apply, Reload, Back) reachable inside `2400x1080` safe-area insets.
  3. Tapping any vanilla, tML, or modded text input activates the OS virtual keyboard via debounced edge-triggered `SDL_StartTextInput` / `SDL_StopTextInput` + `SDL_SetTextInputRect`, displays a top-docked input mirror bar (with Confirm/Cancel) when the soft keyboard covers the field, handles accented characters without focus loops, and offers a manual Keyboard toggle button as fallback.
  4. Enabling **Virtual Cursor / Hover Fallback Mode** in `ModConfig` lets players drag anywhere to glide a visible pixel-art cursor that triggers hover tooltips and operate dedicated Left-Click, Right-Click, Drag-Lock, and Scroll buttons for tiny or hover-dependent mod UIs.
  5. CI builds the `.tmod` and passes xUnit gesture/viewport-adapter tests; verified live on `SM-A736B` across Mod Browser, Manage Mods, Mod Configs, Chat, and at least one heavy third-party mod UI.
**Plans**: TBD
**UI hint**: yes

### Phase 5: Faithful Mobile Inventory, Containers & Menus
**Goal**: Players complete the full Terraria Mobile 1.4.4 loop across tabbed inventory, crafting, equipment/loadouts, housing, bestiary, chests, NPC shops, and main menus purely by touch while preserving vanilla interface layer anchors.
**Mode:** mvp
**Depends on**: Phase 2, Phase 4
**Requirements**: SCRN-01, SCRN-02, SCRN-03, SCRN-04
**Success Criteria** (what must be TRUE):
  1. Opening inventory displays the Terraria Mobile 1.4.4-style **Tabbed Inventory Shell** (Inventory/Backpack, Crafting with category filters, Equipment & Loadouts 1–3, Housing with room query & NPC assignment, Bestiary, and Journey Duplication) while keeping the `"Vanilla: Inventory"` `GameInterfaceLayer` anchor intact for adjacent mods.
  2. Player can manipulate items entirely by touch: tap to select with item summary, double-tap or drag to move/equip/transfer, **Split Stack** with slider, **Trash** (blocked on Favorited items), **Favorite**, **Sort**, and chest bulk actions (**Quick Stack / Deposit All / Loot All / Restock**).
  3. **Chests** and **NPC Shops** expose large touch-friendly targets with accidental-tap protection for high-value Buy/Sell actions, tap-to-craft-one, and hold-to-craft-many.
  4. **Main Menus** (Title, Player/World Select & Creation with working virtual keyboard, and Settings) provide enlarged tap targets, inertial drag-to-scroll lists, and safe-area margins on `2400x1080` so a player can create a character and world and enter gameplay without external launcher overlays.
  5. CI compiles the `.tmod` and passes xUnit tests covering inventory/stack/shop domain rules; verified end-to-end live on RALauncher `SM-A736B`.
**Plans**: TBD
**UI hint**: yes

### Phase 6: Final Visual Design & Terraria Mobile 1.4.4 Polish (v1 Close-Out)
**Goal**: Finalize visual design, layout spacing, iconography, and pixel-art polish across all screens using the user's reference screenshots/photos to close out v1.
**Mode:** polish
**Depends on**: Phase 5
**Requirements**: VISL-01, INPT-01, INPT-02, INPT-03, INPT-04, INPT-05, HUD-01, HUD-02, HUD-03, HUD-04, HUD-05, HUD-06, HUD-07, EDIT-01, EDIT-02, EDIT-03, MODU-01, MODU-02, MODU-03, MODU-04, MODU-05, SCRN-01, SCRN-02, SCRN-03, SCRN-04, BUILD-01, BUILD-02
**Scope**: Visual close-out of v1, including the work deferred from Phases 3–5. IDs above identify the existing acceptance and regression checks. Original ownership remains in REQUIREMENTS.md.
**UI hint**: yes
**Success Criteria** (what must be TRUE):
  1. F1–F5 and V4–V6 guide title, player/world selection and creation, loading, pause, settings and controls. All visible actions operate on real client state. The tML theme, Mods options and original error paths remain available.
  2. F6 and V1/V7/V8 guide the default two-column hotbar, left-side potions, dual sticks, zoom and map. Existing configurations survive. Moving alone never uses an item.
  3. V2–V3 guide a 10×5 inventory with movement and deliberate contextual actions. Slot selection, item transfers, crafting, chests and shops preserve items, favorites and funds. Combat does not leak across screens.
  4. Editing, canceling, saving and reloading profiles work with mod keybinds. V9 guides chat, keyboard and focus. Native and third-party screens stay operable with touch and physical input.
  5. The original atlas, safe area, single-owner input and client-only package pass automated checks in CI and visual and functional checks on SM-A736B. Source media and private test data stay out of Git and the mod.

**Plans**: 12/13 plans executed

Plans:
**Onda 1**
- [x] 06-01-PLAN.md — Publicar o atlas autoral com diagnóstico legível e pacote limpo
- [x] 06-02-PLAN.md — Resolver o dono de cada toque antes de injetar comandos

**Onda 2**
- [x] 06-03-PLAN.md — Abrir uma única navegação do título até a entrada no mundo
- [x] 06-04-PLAN.md — Exibir a barra 2×5 sem deslocar perfis anteriores

**Onda 3**
- [x] 06-05-PLAN.md — Navegar em telas de mods, usar o cursor e editar texto sem duplicação
- [x] 06-06-PLAN.md — Jogar com dois analógicos, ações rápidas e zoom independente no mapa

**Onda 4**
- [x] 06-07-PLAN.md — Criar personagem e mundo, pausar e ajustar controles em ambas as origens
- [x] 06-08-PLAN.md — Selecionar na mochila 10×5, andar e usar somente por comando deliberado
- [x] 06-09-PLAN.md — Editar, cancelar e gravar a coleção de perfis sem perder preferências

**Onda 5**
- [x] 06-10-PLAN.md — Mover, dividir e equipar itens e navegar nas abas contextuais
- [x] 06-11-PLAN.md — Pré-visualizar controles e acionar atalhos reais de mods

**Onda 6**
- [x] 06-12-PLAN.md — Fabricar itens, operar baús e negociar com confirmação pelo preço real

**Onda 7**
- [x] 06-13-PLAN.md — Validar a build cliente do mesmo SHA no RAL e registrar evidência por tela

## Progress

**Execution Order:**
Phases execute in numeric order: 1 → 2 → 3 → 4 → 5 → 6 → 7

| Phase | Plans Complete | Status | Completed |
|-------|----------------|--------|-----------|
| 1. CI Pipeline, Pure Domain Core & Native Multi-Touch Engine | 3/3 | Complete | 2026-12-25 |
| 2. Terraria Mobile 1.4.4 Gameplay HUD & Authorial Pixel-Art Atlas | 4/4 | Complete | 2026-12-25 |
| 3. Touch Controls Editor, Layout Profiles & Custom ModKeybind Buttons | 1/1 | Complete (functional) | 2026-12-25 |
| 4. Universal Mod UI Adapter, Virtual Keyboard & Virtual Cursor Fallback | 1/1 | Complete (functional) | 2026-12-25 |
| 5. Faithful Mobile Inventory, Containers & Menus | 1/1 | Complete (functional) | 2026-12-25 |
| 6. Final Visual Design & Terraria Mobile 1.4.4 Polish (v1 Close-Out) | 13/13 | Complete | 2026-12-29 |
| 7. Mod UI Polish, Window Centering & Integrated Layout Editor | 3/3 | Complete (tech debt noted) | 2026-12-29 |

### Phase 7: Mod UI Polish, Window Centering & Integrated Layout Editor

**Goal:** Melhoria da interface do mod + correção de centralização de janelas nativas/modded (`BUG-20`), somadas à tela dedicada do Editor de Layout integrada à edição de controles/keybinds (vanilla + mods instalados), perfis de layout salvos por mod/modpack e picker de ícones usando texturas em runtime do jogo ou do respectivo mod (com sigla + cor de fallback).
**Requirements**: D-01..D-17 (ver `07-UAT.md` para dívida técnica anotada em `UIAchievementsMenu`)
**Depends on:** Phase 6
**Plans:** 3 plans

Plans:
- [x] 07-01-PLAN.md — Centralização de janelas e polimento visual da UI do mod
- [x] 07-02-PLAN.md — Perfis por mod/modpack e picker de ícones em runtime
- [x] 07-03-PLAN.md — Editor de Layout fullscreen integrado e validação UAT (`6e919b0`)

---
*Roadmap created: 2026-12-24*
*Mode: mvp (vertical slices)*
*Coverage: 27/27 v1 requirements mapped*
