# Requirements: tmod-mobile

**Defined:** 2026-12-24
**Core Value:** A player on a phone or touchscreen device can play tModLoader end-to-end — from title screens and Mod Browser through combat, bosses, inventory, crafting, and complex modded UIs — with authentic Terraria Mobile responsiveness and zero blocked or unusable interfaces.

## v1 Requirements

Requirements for initial release. Each maps to exactly one roadmap phase.

### Build, CI & Client Compatibility

- [x] **BUILD-01**: GitHub Actions (`ubuntu-latest`) compiles the mod (`net8.0`, `side = Client`), runs xUnit unit tests for pure domain logic, and packages a valid `.tmod` artifact for `tModLoader 1.4.4.9+2026.10.3.1` with zero local `.NET SDK` installed on the Android dev device.
- [x] **BUILD-02**: `build.txt` (`buildIgnore`) excludes `ENVIRONMENT.md`, `.planning/*`, `.github/*`, and `tests/*` so `.tmod` artifacts stay clean, and the mod remains strictly `side = Client` (players can join any vanilla or modded multiplayer server without server-side installation).

### Native Multi-Touch Input Engine

- [ ] **INPT-01**: Mod captures real multi-touch events via SDL2 (`SDL_AddEventWatch` with a statically pinned `SDL_EventFilter` delegate, thread-safe queue drained on the main thread, and desktop pointer fallback) supporting simultaneous multi-finger input without crashes or GC delegate failures.
- [ ] **INPT-02**: In Touch Mode, mod suppresses duplicate SDL2 synthetic mouse events (`SDL_HINT_TOUCH_MOUSE_EVENTS = "0"`, restored on `Unload()` and Mouse/KB mode) and enforces per-`fingerId` ownership arbitration (`Editor > UI > HUD > Map > World`) so HUD touches never leak clicks into the world.
- [x] **INPT-03**: Coordinate conversions (`Normalized 0..1 → Screen → UI → World`) are centralized in a unit-tested `CoordinateMapper` respecting High DPI, RALauncher `renderscale`, `Main.UIScale`, camera zoom, and inverted gravity (`gravDir == -1`), with configurable safe-area/notch padding for `2400x1080`.
- [ ] **INPT-04**: User can switch automatically (upon detecting finger touch vs physical mouse/keyboard input) or manually between **Touch** and **Mouse/Keyboard** modes, cleanly replacing RALauncher's external touch overlay when Touch Mode is active.
- [x] **INPT-05**: User can toggle an optional Input Diagnostic Overlay (off by default in `ModConfig`) displaying active finger IDs, coordinates, current input mode, and owning layer for on-device verification.

### Terraria Mobile 1.4.4 Gameplay HUD & Controls

- [ ] **HUD-01**: User controls player movement with a virtual movement joystick (fixed or dynamic mode) supporting walk, swim, flight, swipe-up/hold-up jump & fly, double-tap lateral dash, and swipe-down platform drop, injected via `ModPlayer.SetControls` while respecting debuffs (`Confused`, `Frozen`).
- [ ] **HUD-02**: User aims and uses items with a virtual Aim/Use joystick faithfully matching Terraria Mobile 1.4.4 `Aim Only` vs `Aim & Use` modes (`By Item Type`, `Global`, `Always Aim Only`, `Always Aim & Use`), on-screen mode toggle, and auto-swing/auto-use support.
- [ ] **HUD-03**: User can operate dedicated mobile action buttons: **Jump** (hold for wings/boots), **Grapple** (directional aim-and-release grapple stick with preview line or one-tap button), **Interact** (context-sensitive chests/doors/NPCs/pylons/stations), **Smart Cursor** toggle, and **Lock-On** target cycle/lock.
- [x] **HUD-04**: User can trigger quick action buttons (**Quick Heal**, **Quick Mana**, **Quick Buff**, **Mount**) wired to vanilla trigger logic with visual cooldown/state feedback (such as Potion Sickness countdown).
- [x] **HUD-05**: The default for unconfigured players is the video layout with **two columns of five slots** and quick potions by the left stick. Preserve existing profiles and the horizontal and vertical options. Tap selects a slot without a world click. Collapse and expand remain available.
- [ ] **HUD-06**: User can zoom the game camera via two-finger **Pinch-to-Zoom** on open world space (plus optional `+`/`-` zoom buttons) and interact with the **Minimap & Fullscreen Map** via tap-to-open/close, one-finger pan, and two-finger pinch-to-zoom while preserving modded map icons.
- [x] **HUD-07**: Hide combat controls on menus, chests, shops, dialogs, map, chat and modal mod windows. With the ordinary inventory open, keep movement and contextual actions available as in the video. Cancel existing attacks on entry and prevent stray attacks and world clicks on either transition.

### Touch Controls Editor & Mod Keybind Buttons

- [ ] **EDIT-01**: User can open an in-game Terraria Mobile 1.4.4-style **Touch Controls Editor** to drag, resize, adjust opacity, toggle grid snap, add/remove controls from a categorized palette, configure swipe-up/down stick behaviors, and confirm via **Apply / Cancel / Reset to Default**.
- [x] **EDIT-02**: User can create, edit, and persist **4 or more layout profiles** in JSON (`System.Text.Json`) and switch between them in the editor or mid-combat via an on-screen **Cycle Profile** button.
- [ ] **EDIT-03**: User can add customizable touch buttons bound directly to any installed mod's `ModKeybind` (`KeybindLoader.Keybinds`, e.g., Calamity, Thorium, Fargo's), grouped by mod name, with custom label/icon/color and Tap or Hold trigger mode.

### Universal Mod UI Adaptation, Virtual Keyboard & Cursor Fallback

- [ ] **MODU-01**: Mod strictly preserves all unknown and third-party `GameInterfaceLayer` entries and removes destructive global `Main.UIScaleWanted` mutation so modded HUDs and windows (Magic Storage, Recipe Browser, Boss Checklist, Calamity, Thorium, Fargo's) remain intact.
- [ ] **MODU-02**: Universal touch gesture translator enables interaction with any `UIState`/`UIElement` or `LegacyGameInterfaceLayer` (native tModLoader screens and third-party mods): **tap** = left-click, **long-press** (with radial ring feedback) = right-click, **drag** = list scroll (`ScrollWheelDeltaForUI`) or drag-pan, and **double-tap** = double-click.
- [ ] **MODU-03**: Responsive viewport framing and safe-area hitbox adaptation keep native tModLoader screens (**Mod Browser**, **Manage Mods**, **Mod Configs**, **Chat**) and third-party mod windows usable on `2400x1080` High DPI with bottom action bars (Apply, Reload, Back) reachable inside safe-area insets.
- [ ] **MODU-04**: **Automatic virtual keyboard** activates via edge-triggered `SDL_StartTextInput` / `SDL_StopTextInput` (with focus debounce) + `SDL_SetTextInputRect` on any vanilla, tML, or modded text input field, renders a top-docked input mirror bar when the soft keyboard covers the target field, and provides a manual Keyboard toggle button as universal fallback.
- [ ] **MODU-05**: User can toggle an optional **Virtual Cursor / Hover Fallback Mode** exclusively via `ModConfig` (drag anywhere to glide a visible cursor triggering hover tooltips, paired with dedicated Left-Click, Right-Click, Drag-Lock, and Scroll buttons) so tiny or hover-dependent mod UIs stay 100% usable.

### Faithful Mobile Inventory, Containers & Menus

- [x] **SCRN-01**: User navigates a Terraria Mobile 1.4.4-style **Tabbed Inventory Shell** (Inventory/Backpack, Crafting with category filters, Equipment & Loadouts 1–3, Housing with room query & NPC assignment, Bestiary, and Journey Duplication) while preserving vanilla `GameInterfaceLayer` anchor names (`"Vanilla: Inventory"`).
- [x] **SCRN-02**: User performs full touch item manipulation: tap to select (highlight + item info summary), double-tap or drag to move/equip/transfer, **Split Stack** with slider, **Trash** (respecting Favorite lock), **Favorite**, **Sort**, and chest bulk actions (**Quick Stack / Deposit All / Loot All / Restock**).
- [x] **SCRN-03**: **Chests** and **NPC Shops** are touch-adapted with large tap targets, accidental-tap protection for high-value Buy/Sell actions, tap-to-craft-one, and hold-to-craft-many.
- [ ] **SCRN-04**: **Main Menus** (Title, Player/World Select & Creation with working virtual keyboard, and Settings) are adapted for touch with enlarged tap targets, inertial drag-to-scroll lists, and safe-area margins.

### Authorial Pixel-Art Visuals

- [x] **VISL-01**: All HUD, editor, cursor, and mobile screen visuals use an original Terraria-style **authorial pixel-art UI atlas** (9-slice panels, joysticks, action icons, virtual cursor, long-press ring) rendered with `SamplerState.PointClamp` plus vanilla runtime `TextureAssets` icons — zero placeholder `MagicPixel` rectangles and zero ripped copyrighted Mobile APK assets.

## v2 Requirements

Deferred to future release. Tracked here but excluded from the v1 roadmap.

### Modpack Ergonomics & Polish

- **MODP-01**: Compact pinned scrollable touch tooltip card for inspecting item/recipe/boss tooltips without opening Virtual Cursor mode.
- **MODP-02**: Collapsible edge mod toggle dock to organize scattered third-party mod panel toggle buttons.
- **MODP-03**: Per-modpack / per-class named profiles with JSON export/import sharing.
- **MODP-04**: Per-mod UI scale and screen-offset override list for idiosyncratic third-party windows.
- **MODP-05**: Dynamic cooldown/charge visual highlights for mod resource meters (e.g., Calamity Rage/Adrenaline) and optional SDL2 haptic feedback.
- **MODP-06**: Simultaneous Gamepad + Touch hybrid mode for handhelds and tablets.

## Out of Scope

Explicitly excluded to prevent scope creep, legal issues, and mod breakage.

| Feature | Reason |
|---------|--------|
| Ripping or redistributing copyrighted Terraria Mobile APK assets | Legal/copyright violation; use original Terraria-style pixel art + vanilla runtime `TextureAssets` instead |
| Server-side mechanics, combat buffs, or `ModPacket` sync | Violates strict `side = Client` requirement and blocks joining unmodified vanilla/modded servers |
| Per-mod hardcoded UI rewrites (custom Magic Storage / Calamity clones) | Unmaintainable across mod updates; Universal Mod UI Adapter + Virtual Cursor solves all mods generically |
| Deleting or hiding unknown `GameInterfaceLayer` entries | Breaks third-party mod HUDs (Calamity meters, Thorium gauges, Boss Checklist overlays) |
| Local `.NET SDK` or x86_64 emulation installed on the Android dev phone | Device has ~3.7 GB free; GitHub Actions (`ubuntu-latest`) handles all compilation, tests, and `.tmod` builds |
| 3+ finger combat gesture chords | Collides with Android OS system gestures (screenshot, back swipe, notification shade) |
| Forking or modifying RALauncher | Mod must remain a standard `.tmod` compatible across RALauncher and touch PCs/tablets |

## Traceability

Which phases cover which requirements. Updated during roadmap creation.

| Requirement | Phase | Status |
|-------------|-------|--------|
| BUILD-01 | Phase 1 | Complete |
| BUILD-02 | Phase 1 | Complete |
| INPT-01 | Phase 1 | Pending |
| INPT-02 | Phase 1 | Pending |
| INPT-03 | Phase 1 | Complete |
| INPT-04 | Phase 1 | Pending |
| INPT-05 | Phase 1 | Complete |
| HUD-01 | Phase 2 | Pending |
| HUD-02 | Phase 2 | Pending |
| HUD-03 | Phase 2 | Pending |
| HUD-04 | Phase 2 | Complete |
| HUD-05 | Phase 2 | Complete |
| HUD-06 | Phase 2 | Pending |
| HUD-07 | Phase 2 | Complete |
| VISL-01 | Phase 2 | Complete |
| EDIT-01 | Phase 3 | Pending |
| EDIT-02 | Phase 3 | Complete |
| EDIT-03 | Phase 3 | Pending |
| MODU-01 | Phase 4 | Pending |
| MODU-02 | Phase 4 | Pending |
| MODU-03 | Phase 4 | Pending |
| MODU-04 | Phase 4 | Pending |
| MODU-05 | Phase 4 | Pending |
| SCRN-01 | Phase 5 | Complete |
| SCRN-02 | Phase 5 | Complete |
| SCRN-03 | Phase 5 | Complete |
| SCRN-04 | Phase 5 | Pending |

**Coverage:**
- v1 requirements: 27 total
- Mapped to phases: 27
- Unmapped: 0 ✓

---
*Requirements defined: 2026-12-24*
*Last updated: 2026-12-24 after roadmap creation*
