# Feature Research

**Domain:** Touchscreen UI & Controls Clone / Universal Mod UI Adapter for tModLoader (`1.4.4.9+`)
**Researched:** 2026-12-24
**Confidence:** HIGH

## Feature Landscape

### Table Stakes (Users Expect These)

Features players coming from official Terraria Mobile 1.4.4 (or using Android tModLoader launchers like RALauncher) assume exist on day one. Missing any of these makes the mod feel broken or unusable compared to official mobile or launcher overlays.

#### 1. Native Multi-Touch Input & Mode Switching

| Feature | Why Expected | Complexity | Notes |
|---------|--------------|------------|-------|
| Real multi-touch input (`SDL_FINGER*` / FNA touch) | Players must move, jump, aim/attack, grapple, and trigger quick-heal *simultaneously*. Single-pointer mouse emulation breaks combat. | MEDIUM | RALauncher already forwards native multi-touch (`sdl2->native-touch`) with finger IDs and normalized `0..1` coordinates. Requires per-finger tracking and ownership arbitration (HUD control vs world vs mod UI). |
| Auto/manual Touch ↔ Mouse/Keyboard switching | Touch PC/tablet users and Android users with Bluetooth keyboards/mice expect seamless fallback without restarting or editing config files. | LOW | Detect physical mouse movement/clicks or keyboard input vs finger touch; allow manual lock/override in settings. |
| Exclusive touch takeover (suppress external overlay conflicts) | Running `tmod-mobile` on top of RALauncher's overlay produces duplicate controls and swallowed touches. | LOW | Provide clean config/mode so players turn off launcher overlay while `tmod-mobile` handles 100% of touch input directly inside tModLoader. |

#### 2. Faithful Terraria Mobile 1.4.4 Gameplay HUD & Controls

| Feature | Why Expected | Complexity | Notes |
|---------|--------------|------------|-------|
| Virtual Movement Joystick (Fixed & Dynamic) | Core mobile locomotion. Supports left/right walk, swim, flight, and analog threshold. | MEDIUM | Configurable deadzone, fixed anchor vs dynamic spawn under thumb, swipe-up/hold-up to jump & fly, double-tap left/right to dash (when dash accessory/mod dash equipped), swipe-down to drop through platforms / trigger down-hold actions. |
| Virtual Aim/Use Joystick with Aim-Only vs Aim-and-Use toggle | Official 1.4.4 signature mechanic. Players toggle whether dragging the right stick merely aims or immediately swings/fires/places. | HIGH | Support per-item-type default (`By Item Type`, `Always Aim Only`, `Always Aim & Use`, `Global For All`) plus an on-screen toggle icon beside the stick. Must cooperate with melee auto-swing, ranged auto-fire, bow charge, and block placement. |
| Auto-Swing / Auto-Use support | Eliminates repetitive tapping fatigue on touchscreens during boss fights and mining. | LOW | Respect Terraria 1.4.4's built-in autofire behavior and extend cleanly via touch hold-to-use. |
| Dedicated Action Buttons (Jump, Interact, Smart Cursor, Lock-On) | Core buttons from Terraria Mobile 1.4.4 right-hand cluster. | MEDIUM | **Jump** (hold for wings/rocket boots), **Interact** (smart context: open chests/doors, talk NPCs, sleep, pylons, stations), **Smart Cursor** toggle (mining/walls/torches), **Target Lock-On** (cycles/locks nearest enemy for homing/ranged/magic weapons). |
| Grapple Stick / Button | Essential Terraria mobility; official 1.4.4 provides a dedicated directional grapple stick (or tap-button). | MEDIUM | Drag-to-aim & release-to-fire directional grapple stick (with aim preview line), or simple one-tap button firing toward target/movement vector. |
| Quick Action Buttons (Quick Heal, Quick Mana, Quick Buff, Mount) | Saves hotbar slots during boss fights — every mobile Terraria veteran relies on these. | LOW | Mirror vanilla hotkey/trigger logic (`QuickHeal`, `QuickMana`, `QuickBuff`, `QuickMount`) with visual cooldown/state feedback (e.g., Potion Sickness countdown on Quick Heal). |
| Touch-Friendly Hotbar (Horizontal & Vertical) | Official 1.4.4 lets players choose horizontal or vertical hotbar orientation and tap any slot directly. | MEDIUM | 10-slot quick access bar with large touch targets, active slot highlight, optional collapse/expand, and tap-to-select without triggering world attack underneath. |
| Pinch-to-Zoom & Camera Zoom Buttons | Seeing boss telegraphs on a small phone screen requires fluid zooming. | MEDIUM | Two-finger pinch gesture on open world viewport (ignored when fingers own HUD controls or UI panels) plus optional `+`/`-` zoom buttons from the mobile palette. |
| Touch Minimap & Fullscreen Map Gestures | Navigating biomes, pylons, and teammates by touch. | MEDIUM | Tap minimap corner to open fullscreen map; one-finger pan, two-finger pinch-to-zoom, tap to close/zoom buttons; preserve map icon rendering from mods (Boss Checklist, Pylons, Calamity biomes). |
| Safe-Area / Notch & Display Cutout Awareness | Modern Android phones (`2400x1080` punch-hole/rounded corners, gesture nav bars) clip edge buttons without inset margins. | LOW | Configurable safe-area padding (horizontal/vertical margin) applied to HUD anchors, hotbar, minimap, and adapted menus. |

#### 3. Faithful Terraria Mobile 1.4.4 Inventory, Menus & Item Manipulation

| Feature | Why Expected | Complexity | Notes |
|---------|--------------|------------|-------|
| Tabbed Mobile-Style Inventory Shell | Desktop Terraria's sprawling corner grid is cramped on phones. 1.4.4 organizes everything into clear, thumb-reachable tabbed panels. | HIGH | Clean tabs for **Backpack/Inventory**, **Crafting**, **Equipment & Loadouts (1–3)**, **Housing**, **Bestiary / Duplication (Journey Mode)**, and **Mod Tabs** (hook point for adapted mod panels). |
| Touch Item Manipulation (Select, Move, Split, Trash, Quick Stack, Equip, Favorite, Sort) | Complete parity with mobile item management. | HIGH | **Tap** = select item (highlights + shows compact info card); **Double-tap / Drag** = move or quick-equip/transfer; **Split Stack** button + slider for stacks > 1; **Trash** button (drag or tap-with-selected, respects Favorite lock); **Quick Stack / Deposit All / Loot All / Restock** buttons on chests & nearby storage; **Favorite** toggle (prevents sell/trash/quick-stack); **Sort Inventory** button. |
| Touch-Adapted Chest, NPC Shop & Crafting Interfaces | High-frequency screens in every session. | MEDIUM | Large tap targets, recipe category filters (All / Weapons / Armor / Blocks / Furniture / Potions), craft-one tap & craft-many hold, shop Buy/Sell with confirmation for high-value or accidental taps. |
| Touch-Adapted Housing Menu | Assigning NPCs and querying room validity by touch. | LOW | Dedicated Housing tab with Query Room button and large NPC banner icons (tap-to-select NPC, tap room to assign). |
| Touch-Adapted Main Menus (Title, Player/World Select & Creation, Settings) | First impression and entry point to the game — if a player can't create a character or enter a world cleanly, they quit immediately. | MEDIUM | Larger touch-friendly buttons, smooth drag-to-scroll lists, safe-area framing, and reliable virtual keyboard trigger for player/world names and seeds. |
| Authentic Pixel-Art Visuals (Original + Vanilla Runtime Assets) | Must *feel* like Terraria Mobile 1.4.4 without infringing copyright. | MEDIUM | Original Terraria-style beveled pixel-art frames/sticks/buttons combined with vanilla Terraria runtime icons (`TextureAssets`). Zero copyrighted APK assets. |

#### 4. Touch Controls Editor (Core 1.4.4 Parity)

| Feature | Why Expected | Complexity | Notes |
|---------|--------------|------------|-------|
| In-Game Touch Controls Editor | Signature Terraria Mobile 1.4.4 feature. Phone sizes and hand ergonomics vary wildly; a fixed layout fails most users. | HIGH | Drag any control to reposition, pinch/slider to resize, opacity slider per control or global, grid snap toggle, **add/remove** controls from a categorized palette (drag outside/to trash to remove), **Apply / Cancel / Reset to Default**. |
| Multiple Saved Layout Profiles (4+ presets) | Official 1.4.4 allows saving up to 4 profiles (e.g., Combat, Building, Exploration, Bosses) and hot-swapping via an on-screen **Cycle Profile** button. | MEDIUM | Persisted as JSON in tModLoader save/config path; supports switching inside the editor or mid-combat via a Cycle Profile touch button. |
| Configurable Swipe-Up / Swipe-Down Stick Behaviors | Players expect to toggle swipe-up-to-jump and swipe-down actions per profile (e.g., drop platforms vs armor set bonus activation). | LOW | Options panel inside the editor/settings for movement stick gestures (Jump on Swipe Up vs Stick-Only, Dash on Double-Tap vs Button, Swipe Down behavior). |

#### 5. Universal Adaptation of tModLoader Native & Third-Party Mod UIs

| Feature | Why Expected | Complexity | Notes |
|---------|--------------|------------|-------|
| Universal Touch Gesture Translation (`UIState` / `UIElement` / `LegacyGameInterfaceLayer`) | Every native tML screen and arbitrary mod UI expects mouse events (`LeftClick`, `RightClick`, `ScrollWheel`, hover). | HIGH | **Tap** → Left-click (synthetic hover + press + release); **Long-press** (with radial ring indicator) → Right-click; **Single-finger drag** on scrollable regions → Scroll wheel / drag-pan; **Double-tap** → Double-click or quick-action. Preserves *all* unknown `GameInterfaceLayer` entries untouched. |
| Native tModLoader Screens Usability (Mod Browser, Manage Mods, Mod Configs, Chat) | Players must download, enable, and configure mods directly on their phone without plugging in a mouse. | MEDIUM | Responsive scaling/framing + drag-to-scroll on long mod lists/config pages + enlarged touch hitboxes for checkboxes/sliders/tabs where needed + safe-area clamping so bottom action bars (Apply, Reload, Back) stay reachable. |
| Automatic Virtual Keyboard (`SDL_StartTextInput` / Android IME) | Without an automatic on-screen keyboard, players cannot search Mod Browser, search Magic Storage/Recipe Browser, enter world seeds, or chat. | HIGH | Trigger `SDL_StartTextInput()` (with `SDL_SetTextInputRect` / view hint) whenever vanilla, tML, or mod text input boxes gain focus (search bars, chat, signs, chests, character/world creation); auto-dismiss on blur/Enter/Escape. Include a manual Keyboard toggle button as a universal fallback for mods polling raw `Keyboard.GetState()`. |
| Responsive Scaling & Viewport Framing for Mod Windows | Desktop mods (Magic Storage, Recipe Browser, Boss Checklist) often hardcode 1920×1080 or fixed pixel sizes that overflow or turn microscopic on phones. | MEDIUM | Smart auto-scaling / safe-area clamping option per mod panel or global UI scale override so panels fit cleanly within `2400x1080` (with High DPI) and remain legible to tap. |
| Optional Cursor / Hover Fallback Mode (Trackpad / Virtual Mouse) | Some third-party mods pack tiny 16×16 icons or rely strictly on hover tooltips (e.g., complex Calamity/Fargo's items, Boss Checklist loot tables, Magic Storage filters). | MEDIUM | Toggleable floating **Virtual Cursor / Trackpad** mode: drag finger anywhere to glide a visible pixel cursor with hover tooltips, tap to left-click, dedicated right-click / drag-hold / scroll buttons beside it. Guarantees 100% usability even on the most desktop-centric mod UI. |

---

### Differentiators (Competitive Advantage)

Features that go beyond official Terraria Mobile 1.4.4 and launcher overlays (RALauncher / tML Pocket Launcher), specifically tailored to modded Terraria on touchscreens.

| Feature | Value Proposition | Complexity | Notes |
|---------|-------------------|------------|-------|
| Custom Touch Buttons Bound to Any `ModKeybind` | Official Terraria Mobile has zero mod support; launcher overlays force clunky generic keyboard keys (`Q`, `F`, `V`, `R`). Binding directly to registered `ModKeybind` entries (`KeybindLoader.Keybinds`) lets players add labeled/icon buttons for Calamity (Adrenaline, Rage, Normality Relocator, Stealth), Thorium, Fargo's (Toggle Effects), Magic Storage, Recipe Browser, and Boss Checklist directly in the editor. | MEDIUM | Reads live `ModKeybind` list grouped by mod name; triggers the keybind state cleanly without requiring physical keycode hacks. Supports Hold vs Tap toggle and custom icon/color/label. |
| Per-Modpack / Per-Class Touch Profiles | Modded players switch between Melee, Ranger, Mage, Summoner, Rogue (Calamity), and Bard/Healer (Thorium), or play totally different modpacks. Auto-tagging or quick-switching profiles per character/modpack eliminates constant re-editing. | LOW | Extends the 4-profile editor system with unlimited named profiles, export/import JSON snippet, and optional auto-load per character/modpack signature. |
| Mod-Aware Quick Tab Strip (Sidebar Mod Entry Points) | Heavy UI mods (Recipe Browser, Boss Checklist, Fargo's Mutant, Magic Storage terminal) scatter tiny toggle buttons around screen corners. Consolidating detected mod panels or letting players pin mod toggles to a collapsible edge dock keeps the screen clean. | MEDIUM | Purely additive opt-in dock; never hides or deletes the mod's own native button/layer. |
| Smart Combat / HUD Auto-Hide During UI Screens | Automatically fades or hides gameplay joysticks/action buttons whenever an inventory, chest, Mod Browser, Magic Storage, or Recipe Browser window is open — preventing accidental attacks while browsing items or reading tooltips. | LOW | Driven by central UI focus/arbitration state (`Main.playerInventory`, `Main.gameMenu`, open modal `UIState` detection). |
| Compact Touch-Friendly Item Tooltip Card | Hovering tooltips don't exist naturally under a finger. Showing a pinned, scrollable tooltip card when an item/recipe/boss entry is tapped solves tooltip inspection in both vanilla and modded UIs. | MEDIUM | Automatically useful in Inventory, Chests, Shops, Magic Storage, and Recipe Browser without forcing users into Virtual Cursor mode for routine inspection. |
| Context-Sensitive Dynamic Mod Controls | Optional mode where weapon/class-specific controls (e.g., Aim-Only, Quick Mana, Calamity Rage/Adrenaline) visually highlight when charged/ready or fade when unavailable. | LOW | Low risk, high combat polish for boss fights. |
| Touch-Friendly Mod Config Sliders & Lists | tModLoader's Mod Config UIs have narrow scrollbars and tiny toggle boxes. Enlarging effective touch hitboxes and adding inertial drag-scrolling makes configuring mods effortless. | MEDIUM | Implemented via non-destructive gesture layer rather than rewriting `ModConfig` UIs. |
| On-Screen Input Diagnostic Overlay (Dev / Troubleshooting Toggle) | Shows active touch finger IDs, normalized coordinates, current mode (Touch vs Mouse), and owning layer (HUD / World / Mod UI). Helps users and devs instantly diagnose overlay conflicts or stubborn mod UIs. | LOW | Off by default; toggleable in config. Invaluable during RALauncher validation. |

---

### Anti-Features (Commonly Requested, Often Problematic)

Features that sound appealing on paper but introduce severe maintenance burden, legal risk, multiplayer breakage, or poor UX on tModLoader.

| Anti-Feature | Why Requested | Why Problematic | Alternative |
|--------------|---------------|-----------------|-------------|
| Bundling / Ripping Terraria Mobile APK Assets | "To make it look *100%* identical to official Mobile." | Copyright violation; unusable for a public open-source mod and Steam Workshop / GitHub distribution. | Author original Terraria-style beveled pixel-art sprites + reuse Terraria's own built-in runtime `TextureAssets` icons. |
| Per-Mod Hardcoded Rewrites (Cloning Magic Storage / Recipe Browser / Calamity UI from scratch) | "Make every popular mod have a native bespoke mobile UI." | Unmaintainable across mod updates, breaks constantly, covers only 3–5 mods out of thousands, and violates compatibility expectations. | Build the **Universal Mod UI Adapter** (gesture translation + smart scaling + virtual keyboard + tooltip card + Virtual Cursor fallback) that works on *all* mods automatically. |
| Deleting or Replacing Unknown `GameInterfaceLayer` Entries | "Hide cluttered PC HUD layers so mobile looks cleaner." | Breaks content mods (Calamity Adrenaline/Rage bars, Thorium inspiration/music gauges, Boss Checklist overlays, custom boss health bars). | Preserve all unknown `GameInterfaceLayer` entries; optionally allow *user-controlled* offset/scale or hide-in-menus behavior. |
| Server-Side Packets or Gameplay Balance Tweaks (e.g., Auto-Aim Assist / Extra Damage / Extended Reach) | "Mobile controls are harder, give touch players stronger combat assists or server tweaks." | Violates `side = Client`; blocks players from joining vanilla/modded multiplayer servers and triggers anti-cheat distrust. | Keep strictly `side = Client` and replicate only legitimate vanilla client mechanics (Lock-On, Smart Cursor, Auto-Swing, Touch Aim). |
| Hardcoded Keycode-Only Emulation for Mod Keybinds | "Just inject `Keys.R` when pressing a custom button." | Collides when users rebind keys, fails with unbound `ModKeybind`s, and breaks when mods check `ModKeybind.JustPressed` / `Current`. | Integrate directly with tModLoader's `ModKeybind` / `TriggersSet` / keybind state where possible, reserving synthetic key fallback strictly for mods that poll raw `Keyboard.GetState()`. |
| Complex Multi-Finger Gesture Chords (3+ Finger Combat Combos) | "Save screen space with 3-finger swipes and pinches." | Conflicts with Android OS system gestures (3-finger screenshot, edge back swipe, notification shade) and fails on smaller phones. | Limit world gestures to **1-finger** (stick/tap/drag/long-press) and **2-finger pinch-to-zoom**; use customizable editor buttons for extra actions. |
| Built-in Full Android Launcher / Forking RALauncher | "Control the Android surface and soft keyboard at the OS level." | Ties the mod to one launcher fork, violates scope, and breaks Windows/Linux touch PCs and future RALauncher updates. | Stay a pure `.tmod` file using standard SDL2 / FNA APIs (`SDL_FINGER*`, `SDL_StartTextInput`). |

---

## Feature Dependencies

```
[Native Multi-Touch Engine (SDL_FINGER* + Pointer Fallback)]
    ├──requires──> [Input Mode Switching (Touch ↔ Mouse/KB)]
    ├──requires──> [Touch Ownership Arbiter (HUD vs World vs UI)]
    │                  ├──requires──> [Safe-Area / Display Cutout Layout]
    │                  ├──requires──> [Faithful 1.4.4 Gameplay HUD & Joysticks]
    │                  │                  ├──requires──> [Movement Stick (Swipe-Up Jump, Dash, Platform Drop)]
    │                  │                  ├──requires──> [Aim/Use Stick (Aim-Only vs Aim-and-Use + Auto-Swing)]
    │                  │                  ├──requires──> [Action Buttons (Jump, Grapple, Interact, Smart Cursor, Lock-On)]
    │                  │                  ├──requires──> [Quick Actions (Heal, Mana, Buff, Mount)]
    │                  │                  ├──requires──> [Touch Hotbar (Horizontal / Vertical)]
    │                  │                  ├──requires──> [Pinch-to-Zoom & Touch Minimap/Map]
    │                  │                  └──requires──> [Touch Controls Editor]
    │                  │                                     ├──requires──> [Layout Profiles (4+ presets & Cycle Button)]
    │                  │                                     └──requires──> [Custom ModKeybind Buttons]
    │                  │                                                        └──enhances──> [Per-Modpack/Class Profiles]
    │                  └──requires──> [Universal Mod UI Adapter]
    │                                     ├──requires──> [Gesture Translator (Tap/Long-Press/Drag/Scroll)]
    │                                     ├──requires──> [Responsive Scaling & Safe-Area Framing]
    │                                     ├──requires──> [Virtual Keyboard (SDL_StartTextInput + Manual Toggle)]
    │                                     ├──enhances──> [Virtual Cursor / Hover Fallback Mode]
    │                                     └──enhances──> [Compact Touch Tooltip Card]
    └──enhances──> [Faithful 1.4.4 Tabbed Inventory & Menus]
                       ├──requires──> [Touch Item Manipulation (Tap/Drag/Split/Trash/Quick Stack/Sort/Favorite)]
                       ├──requires──> [Chest / NPC Shop / Crafting / Equipment / Loadouts / Housing / Bestiary]
                       └──requires──> [Touch-Adapted Main Menus (Title, Player/World Select & Create, Settings)]

[Original Pixel-Art UI Atlas + Vanilla Runtime Icons]
    └──enhances──> [Gameplay HUD, Tabbed Inventory, Editor, Virtual Cursor]

[HUD Auto-Hide When UI Open] ──requires──> [Touch Ownership Arbiter]
[On-Screen Input Diagnostic Overlay] ──requires──> [Native Multi-Touch Engine]

[Real Multi-Touch Combat] ──conflicts──> [External Launcher Touch Overlay Active]
[3+ Finger World Gestures] ──conflicts──> [Android System Edge/Screenshot Gestures]
```

### Dependency Notes

- **Touch Ownership Arbiter requires Native Multi-Touch Engine:** Every feature that touches the screen depends on knowing *which finger ID* belongs to a HUD stick, a button, a pinch gesture, a mod UI window, or the open game world. Without finger ownership tracking, moving the left stick while tapping a button or scrolling Magic Storage will fire weapons or teleport the cursor.
- **Touch Controls Editor requires Gameplay HUD & Action Buttons:** Controls must exist as structured, addressable widgets (ID, normalized anchor, scale, opacity, visibility, gesture mode) before the editor can drag, resize, add/remove, and serialize them into profiles.
- **Custom ModKeybind Buttons require Touch Controls Editor:** Users need the editor to place, size, label, and bind `ModKeybind` actions onto their active profile.
- **Universal Mod UI Adapter requires Gesture Translator + Virtual Keyboard:** Adapting native tML screens (Mod Browser, Mod Configs) and third-party mods (Magic Storage, Recipe Browser) depends on translating touch gestures to mouse/scroll events *and* invoking `SDL_StartTextInput` on text box focus.
- **Virtual Cursor / Hover Fallback enhances Universal Mod UI Adapter:** It should be an optional toggle accessible on top of any adapted UI (not a replacement for direct touch) so common taps stay instant while tiny icons/hover tooltips stay 100% reachable.
- **Real Multi-Touch Combat conflicts with External Launcher Overlays:** Both try to consume screen touches and inject synthetic mouse/keyboard events. Users must disable RALauncher's overlay when using `tmod-mobile`.

---

## MVP Definition

### Launch With (v1)

Minimum viable product — everything required to validate the **Core Value** end-to-end on the Samsung SM-A736B (RALauncher, `2400x1080`) with vanilla, native tML screens, and heavy UI mods.

- [ ] **Real SDL2 Multi-Touch Engine + Finger Ownership Arbiter + Touch/Mouse Switching** — Foundation for everything; replaces RAL's overlay.
- [ ] **Faithful Terraria Mobile 1.4.4 Gameplay HUD & Core Controls** — Movement stick (jump-up / double-tap dash / swipe-down platform drop), Aim/Use stick (Aim-Only vs Aim-and-Use + auto-swing), Grapple stick/button, Jump, Interact, Smart Cursor, Lock-On, Quick Heal/Mana/Buff/Mount, Touch Hotbar (H/V), Pinch-to-Zoom, Touch Minimap/Fullscreen Map, Safe-Area insets.
- [ ] **Touch Controls Editor (v1) + 4 Layout Profiles + Custom `ModKeybind` Buttons** — Drag, resize, opacity, add/remove palette, Apply/Cancel/Reset, Cycle Profile button, and binding any installed `ModKeybind` (Calamity, Thorium, Fargo's, etc.) to custom touch buttons.
- [ ] **Universal Mod UI Adapter + Virtual Keyboard + Virtual Cursor Fallback** — Tap=left-click, long-press=right-click, drag=scroll/pan, `SDL_StartTextInput` on text focus + manual keyboard toggle, smart scaling/safe-area clamping for native tML screens (Mod Browser, Manage Mods, Mod Configs, Chat) and third-party UIs (Magic Storage, Recipe Browser, Boss Checklist), preservation of all unknown `GameInterfaceLayer`s, plus toggleable Virtual Cursor/Hover fallback mode.
- [ ] **Faithful Terraria Mobile 1.4.4 Inventory, Menus & Item Manipulation** — Tabbed Inventory / Crafting / Equipment & Loadouts / Housing / Bestiary, tap/double-tap/drag item manipulation, Split Stack, Trash, Quick Stack, Favorite, Sort, Chest/NPC Shop touch controls, and touch-adapted Main Menus (Title, Player/World Select & Creation, Settings).
- [ ] **Original Terraria-Style Pixel-Art Assets + Vanilla Runtime Icons** — Zero placeholder `MagicPixel` rectangles and zero copyrighted APK assets.
- [ ] **HUD Auto-Hide on UI Screens + Input Diagnostic Overlay (off by default)** — Essential for clean UX and rapid on-device verification in RALauncher.

### Add After Validation (v1.x)

Features to polish or add once v1 is proven solid on device with real modpacks.

- [ ] **Per-Modpack / Per-Class Named Profiles + JSON Export/Import** — Triggered once players start sharing layouts across Calamity/Thorium/Fargo's setups.
- [ ] **Collapsible Edge Mod Toggle Dock** — Consolidates scattered corner mod buttons (Recipe Browser, Boss Checklist, Fargo's, etc.) once real-world clutter patterns are observed.
- [ ] **Compact Pinned Touch Tooltip Card** — Enhanced scrollable tooltip drawer for inventory and modded UIs where long-press/hover feels slow.
- [ ] **Haptic Feedback (where SDL2/Android supports it) & Dynamic Cooldown/Charge Highlights** — Polish for boss fights (e.g., Calamity Rage/Adrenaline visual pulse).
- [ ] **Per-Mod Scale/Offset Override List** — Fine-grained saved zoom/position offsets for specific quirky modded panels.

### Future Consideration (v2+)

Defer until core v1 and v1.x adoption are solid.

- [ ] **Community Layout Preset Sharing** — Requires external hosting/schema standardization outside client-side core.
- [ ] **Gamepad + Touch Hybrid Mode** — Simultaneous Bluetooth controller with touch shortcuts for inventory/Magic Storage (nice for handhelds like Steam Deck/tablets, not required for v1).
- [ ] **Voice/Dictation or Custom In-Game On-Screen Keyboard Theme** — System Android IME (`SDL_StartTextInput`) is far better than maintaining a custom software keyboard, unless a specific desktop-touch environment lacks an OS keyboard.

---

## Feature Prioritization Matrix

| Feature | User Value | Implementation Cost | Priority |
|---------|------------|---------------------|----------|
| Native Multi-Touch Engine & Finger Arbiter | HIGH | MEDIUM | P1 |
| Auto/Manual Touch ↔ Mouse/KB Switching | HIGH | LOW | P1 |
| Movement Stick (Swipe-Up Jump, Dash, Drop) | HIGH | MEDIUM | P1 |
| Aim/Use Stick (Aim-Only / Aim-and-Use + Auto-Swing) | HIGH | HIGH | P1 |
| Core Action Buttons (Jump, Grapple, Interact, Smart Cursor, Lock-On) | HIGH | MEDIUM | P1 |
| Quick Actions (Heal, Mana, Buff, Mount) | HIGH | LOW | P1 |
| Touch Hotbar (Horizontal / Vertical) | HIGH | MEDIUM | P1 |
| Pinch-to-Zoom & Touch Minimap/Map | HIGH | MEDIUM | P1 |
| Safe-Area / Notch Padding | HIGH | LOW | P1 |
| Touch Controls Editor (Drag, Resize, Opacity, Add/Remove) | HIGH | HIGH | P1 |
| 4 Saved Layout Profiles + Cycle Button | HIGH | MEDIUM | P1 |
| Custom `ModKeybind` Touch Buttons | HIGH | MEDIUM | P1 |
| Tabbed Inventory, Crafting, Equipment, Housing, Bestiary | HIGH | HIGH | P1 |
| Touch Item Manipulation (Split, Trash, Quick Stack, Favorite, Sort) | HIGH | HIGH | P1 |
| Touch-Adapted Chest, NPC Shop & Main Menus | HIGH | MEDIUM | P1 |
| Universal UI Gesture Translator (Tap/Long-Press/Drag/Scroll) | HIGH | HIGH | P1 |
| Automatic Virtual Keyboard (`SDL_StartTextInput`) + Manual Toggle | HIGH | HIGH | P1 |
| Responsive Scaling for Native tML & Third-Party Mod UIs | HIGH | MEDIUM | P1 |
| Optional Virtual Cursor / Hover Fallback Mode | HIGH | MEDIUM | P1 |
| Original Pixel-Art Assets + Vanilla Runtime Icons | HIGH | MEDIUM | P1 |
| HUD Auto-Hide During UI Screens | MEDIUM | LOW | P1 |
| Input Diagnostic Overlay (Dev Toggle) | MEDIUM | LOW | P1 |
| Per-Modpack / Per-Class Named Profiles + Export/Import | MEDIUM | LOW | P2 |
| Collapsible Edge Mod Toggle Dock | MEDIUM | MEDIUM | P2 |
| Compact Pinned Touch Tooltip Card | MEDIUM | MEDIUM | P2 |
| Per-Mod Scale/Offset Override List | MEDIUM | LOW | P2 |
| Dynamic Mod Charge/Cooldown Visual Highlights | LOW | LOW | P2 |
| Gamepad + Touch Hybrid Mode | LOW | MEDIUM | P3 |
| Community Layout Preset Sharing | LOW | HIGH | P3 |

**Priority key:**
- P1: Must have for launch (v1)
- P2: Should have, add when possible (v1.x)
- P3: Nice to have, future consideration (v2+)

---

## Competitor Feature Analysis

| Feature | Official Terraria Mobile 1.4.4 | External Launcher Overlays (RALauncher / tML Pocket Launcher) | `tmod-mobile` Approach |
|---------|-------------------------------|------------------------------------------------------------------|------------------------|
| Multi-touch gameplay sticks & Aim-Only/Aim-and-Use | Native, gold standard | Generic virtual gamepad/keys; no true Aim-Only/Aim-and-Use awareness | Faithful 1.4.4 dual-stick clone wired directly into Terraria's item/use/aim state |
| Smart Cursor, Lock-On, Grapple Stick, Quick Buff/Heal | Native, integrated with game state | Mapped to keyboard hotkeys (`Ctrl`, `E`, `H`, `J`, `B`) | Native buttons reading live game state (cooldowns, ammo, grapple status) |
| Inventory, Crafting, Chests, Shops | Native mobile tabbed UI | Untouched PC UI (tiny slots, awkward mouse emulation) | Mobile-faithful tabbed UI with large targets & touch item manipulation |
| Touch Controls Editor | Full editor + 4 profiles + palette | Basic launcher overlay editor (global keys only) | Full in-game editor + 4+ profiles + Cycle Profile button + mod awareness |
| Mod Support (`ModKeybind`, Calamity, Thorium, Fargo's) | None | Manual keycode mapping only | Direct `ModKeybind` binding grouped by mod + per-modpack/class profiles |
| Universal Mod UIs (Magic Storage, Recipe Browser, Boss Checklist) | None | Raw pointer emulation; often microscopic or unscrollable | Universal gesture translator + smart scaling + virtual keyboard + Virtual Cursor fallback |
| Native tML Screens (Mod Browser, Configs) | None | Manual typing/scrolling workarounds | Automatic `SDL_StartTextInput` IME + drag-scroll + safe-area framing |
| Cross-Platform (Touch PC / Tablets / Android) | Mobile OS only | Android launcher only | Pure `.tmod` (`side = Client`), works on Android (RAL) and Windows/Linux touch devices |
| Legal / Distributable Visuals | Proprietary copyrighted assets | Generic semi-transparent circles | 100% original Terraria-style pixel art + vanilla runtime icons |

---

## Sources

- Official Terraria Mobile 1.4.4 Touch Controls & Customization documentation/forums — [terraria.org: Edit Touch Controls / Aim & Use / Control Profiles](https://forums.terraria.org/) (Confidence: HIGH)
- Terraria Wiki — Mobile Version / Touch Controls / Inventory & Hotbar / Quick Stack / Swipe Gestures (Confidence: HIGH)
- SDL2 Documentation — [`SDL_StartTextInput`](https://wiki.libsdl.org/SDL2/SDL_StartTextInput), `SDL_SetTextInputRect`, `SDL_HINT_ENABLE_SCREEN_KEYBOARD`, `SDL_FINGER*` touch events (Confidence: HIGH)
- Project Context & Verified Device Findings — [PROJECT.md](file:///root/repo/tmod-mobile/.planning/PROJECT.md) (RALauncher `sdl2->native-touch`, Samsung SM-A736B `2400x1080`, `tModLoader 1.4.4.9+2026.10.3.1`) (Confidence: HIGH)
- Community feedback on running Magic Storage, Recipe Browser, Boss Checklist, and Calamity on Android tModLoader loaders (e.g., tML Pocket Launcher / RALauncher discussions) (Confidence: MEDIUM)

---
*Feature research for: `tmod-mobile` (Terraria Mobile 1.4.4 clone & Universal Mod UI Adapter for tModLoader)*
*Researched: 2026-12-24*
