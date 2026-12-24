# Pitfalls Research

**Domain:** tModLoader 1.4.4+ Terraria Mobile UI clone & universal touchscreen mod (FNA/SDL2 + Android ARM64 / RALauncher)
**Researched:** 2026-12-24
**Confidence:** HIGH (SDL2/FNA/tML mechanics verified against official docs & repo scaffold; RALauncher patch interactions MEDIUM — verify live on device via `touch-android.log` and `client.log`)

---

## Critical Pitfalls

### Pitfall 1: SDL2 Touch-to-Mouse Double-Firing (`SDL_HINT_TOUCH_MOUSE_EVENTS`)

**What goes wrong:**
Tapping a virtual joystick, action button, or HUD control triggers both a native `SDL_FINGERDOWN` event *and* a synthetic mouse click (`Mouse.GetState().LeftButton == Pressed` / `Main.mouseLeft == true`). Players simultaneously press a jump/attack button and swing their weapon, mine blocks, or interact with NPCs/chests underneath the HUD — or fire double clicks on inventory slots and menu buttons.

**Why it happens:**
By default SDL2 enables `SDL_HINT_TOUCH_MOUSE_EVENTS` (`"1"`), synthesizing mouse move and left-button events from every touch finger on Android and touch PCs. On top of that, RALauncher forwards genuine multi-touch events (`sdl2->native-touch`) directly to SDL2 v2.32.10 whenever its own overlay does not consume the touch. If the mod reads `Mouse.GetState()` (as the current `Core/Touch/TouchInputSystem.cs` scaffold does) *or* adds SDL2 finger tracking without suppressing synthetic mouse events, both input paths fire for the same tap.

**How to avoid:**
- Make a single unified `TouchInputEngine` the source of truth, reading raw `SDL_FINGERDOWN` / `SDL_FINGERMOTION` / `SDL_FINGERUP` via FNA/SDL2 (`SDL_AddEventWatch`) with an automatic pointer fallback when no touch events are active.
- Suppress synthetic mouse-from-touch events (`SDL.SDL_SetHint(SDL.SDL_HINT_TOUCH_MOUSE_EVENTS, "0")`) while Touch Mode is active — and **restore it to `"1"` on `Mod.Unload()` and when switching back to Mouse/Keyboard mode** so desktop/touch-PC users never lose normal mouse fallback.
- For touches claimed by virtual HUD controls (joysticks, hotbar, action buttons), track ownership by `fingerId` from `DOWN` through `UP`. Never let a finger that started on a HUD button leak into world aiming, item use, or `Main.mouseLeft` — even if the finger drags outside the button's bounds.
- On Android (RALauncher), also verify whether RAL's `androidfix` / `touch-android.log` already emits synthetic mouse events upstream of SDL2; if so, filter out synthetic `SDL_TOUCH_MOUSEID` mouse events (`which == SDL_TOUCH_MOUSEID`) inside the event watch as defense-in-depth.

**Warning signs:**
- Tapping a HUD button causes the player to swing a tool or place a block behind the button.
- Inventory item stacks immediately pick up and drop on a single tap (double-click).
- `touch-android.log` shows one finger ID while input handlers record both a finger down and a `Mouse.GetState()` press on the same frame.

**Phase to address:**
Phase 1 (Native Multi-Touch & Input Engine) — must be solved before any HUD buttons or gestures are built on top of it.

---

### Pitfall 2: `SDL_AddEventWatch` Delegate GC Collection & Thread-Safety Crashes

**What goes wrong:**
Random native crashes (`AccessViolationException` / `SIGSEGV`) or deadlocks occur minutes into gameplay when using raw SDL2 event watches (`SDL_AddEventWatch`) to read `SDL_TouchFingerEvent` in C#.

**Why it happens:**
Two classic .NET + native interop traps:
1. Passing a local or unpinned delegate to `SDL_AddEventWatch` lets the .NET GC collect the managed callback while native SDL2 still holds the function pointer.
2. SDL2 may invoke event watches on the thread pumping OS events rather than tModLoader's main update thread. Mutating `UIElement`, `Main`, `Player`, or non-thread-safe lists directly inside the callback causes race conditions and crashes.

**How to avoid:**
- Store the `SDL.SDL_EventFilter` delegate in a **`static` field** (never a local variable or instance field on a collectible object) and explicitly remove it via `SDL.SDL_DelEventWatch` inside `ModSystem.Unload()`.
- Keep the callback allocation-free and side-effect-free: marshal `SDL_Event`, copy only value-type finger structs (`fingerId`, `x`, `y`, `dx`, `dy`, `pressure`, `eventType`) into a `ConcurrentQueue<RawTouchEvent>`, and return `0`.
- Drain the queue strictly on the main game thread inside `ModSystem.PostUpdateInput()`.
- Guard native P/Invoke calls against `Main.dedServ` and missing native symbols (use `try/catch (DllNotFoundException | EntryPointNotFoundException)` fallback to `TouchPanel` / `Mouse.GetState()`).

**Warning signs:**
- Interop works immediately on boot, then crashes randomly with `SIGSEGV` during GC pressure (e.g., boss fights, Mod Browser scrolling).
- Unexplained `InvalidOperationException: Collection was modified` inside HUD touch tracking.
- Crash during mod reload (`Unload` → `Load`).

**Phase to address:**
Phase 1 (Native Multi-Touch & Input Engine).

---

### Pitfall 3: Coordinate Space & High DPI Mismatches (SDLSurface vs Viewport vs UIScale vs RAL Patches)

**What goes wrong:**
Virtual joysticks, tap targets, and adapted modded UIs appear visually in one place on the phone screen (`2400x1080`, ~367 DPI) while their hitboxes sit shifted, stretched, or shrunk by 1.25×–2.5×. Pinch-to-zoom and aim vectors drift off-center when changing resolution, orientation, or zoom.

**Why it happens:**
tModLoader + FNA + RALauncher on Android exposes **five distinct coordinate spaces** simultaneously:
1. **Normalized SDL2 touch (`0..1`)**: `SDL_TouchFingerEvent.x/y` relative to the window/touch surface (`2400x1080`).
2. **Backbuffer / `GraphicsDevice.Viewport`**: physical rendered pixels — **may differ from `2400x1080`** when RAL's `renderscale` patch downscales the internal render target or `fullscreen` adjusts letterboxing/insets.
3. **Screen/Mouse space (`Main.screenWidth` × `Main.screenHeight`)**: logical unscaled pixels where `Main.mouseX/Y` live.
4. **UI space (`Main.UIScaleMatrix` / `InterfaceScaleType.UI`)**: divided by `Main.UIScale` (`Main.screenWidth / Main.UIScale`).
5. **World/Game space (`Main.GameViewMatrix.ZoomMatrix`)**: camera position + zoom + gravity inversion (`Main.LocalPlayer.gravDir == -1`).

On top of this, multiplying positions by `Main.UIScale` inside a layer already marked `InterfaceScaleType.UI` **double-scales** both rendering and hitboxes.

**How to avoid:**
- Build **one centralized, unit-tested `CoordinateTransform` helper** with explicit named methods: `TouchNormToScreen(Vector2)`, `ScreenToUi(Vector2)`, `UiToScreen(Vector2)`, `ScreenToWorld(Vector2)`, and `GetSafeInsets()`. Never do ad-hoc `* Main.UIScale` or `* Main.screenWidth` math scattered across UI elements.
- Use `Main.screenWidth` / `Main.screenHeight` as the canonical bridge from normalized `0..1` SDL touch coordinates — and verify against `GraphicsDevice.Viewport` and `Window.ClientBounds` when RAL's `renderscale` or `fullscreen` patches are active.
- Keep all `UIState` / `UIElement` layout strictly in UI coordinates (`InterfaceScaleType.UI`) and do **not** manually multiply element dimensions or positions by `Main.UIScale`.
- Test hitboxes with camera zoom changed (`Main.GameZoomTarget`), gravity potion active (`gravDir == -1`), and RAL `renderscale != 1.0`.
- Account for Samsung SM-A736B punch-hole camera/edge safe-area insets on horizontal edges (`2400x1080` ultrawide 20:9) by keeping edge-anchored HUD controls configurable with a safe-margin offset.

**Warning signs:**
- Tapping the exact center of a button registers slightly to the left/right or up/down, with error growing linearly toward the bottom-right corner.
- Aim joystick points in the wrong direction when zoomed in/out or upside down.
- Buttons clip behind the punch-hole camera or Android gesture navigation bar.
- Works on a 16:9 desktop window at `100%` scale, breaks on `2400x1080` Android with High DPI active.

**Phase to address:**
Phase 1 (Coordinate transform core + unit tests) and Phase 2 (HUD anchoring & safe areas).

---

### Pitfall 4: Input Execution Order Bugs (`PostUpdateInput`, `SetControls`, `mouseLeft`, `mouseInterface`)

**What goes wrong:**
Virtual joystick movement gets ignored or fights with `controlLeft`/`controlRight`; pressing the Jump or Use button works inconsistently (or stops working during item use); tapping a HUD button still fires the held weapon; or `Main.mouseLeft` / `Main.mouseLeftRelease` resets before custom UI layers draw, making buttons appear unclickable.

**Why it happens:**
Terraria/tModLoader executes a strict per-frame order:
1. `PlayerInput.UpdateInput()` — polls raw keyboard/mouse/gamepad and resets trigger states.
2. `ModSystem.PostUpdateInput()` — runs **early**, before UI layers evaluate hover/claims. Notice the current `Core/Touch/TouchInputSystem.cs` resets `PointerClaimedByHud = false` here — if a UI element claimed the pointer in `UpdateUI` on frame N, `PostUpdateInput` on frame N+1 wipes it before `SetControls` or world clicks can read it reliably if ordering isn't intentional.
3. `ModPlayer.SetControls()` — maps controls onto `Player` (`controlLeft`, `controlRight`, `controlJump`, `controlUseItem`, `controlHook`, `controlQuickHeal`, etc.) for local player processing.
4. `ModSystem.UpdateUI(GameTime)` — updates `UserInterface` states and sets `Main.LocalPlayer.mouseInterface = true`.
5. `ItemCheck` / world interaction — skips world use only if `mouseInterface` was set `true` **before** this point.
6. Draw phase (`ModifyInterfaceLayers`) — `Main.spriteBatch` draws layers; reading `Main.mouseLeftRelease` or mutating controls here is **one frame too late** for `ItemCheck`.

Also, `MobileHudSystem.cs` currently calls `_hudInterface.Draw(Main.spriteBatch, new GameTime())` with an empty `new GameTime()`, breaking any elapsed-time animations or hold timers driven inside `Draw`.

**How to avoid:**
- **Separate raw input capture from player control application:**
  - Drain SDL touch queue and update gesture state machines (joysticks, tap, long-press, pinch, drag) in `ModSystem.PostUpdateInput()`.
  - Perform HUD hit-testing *during* `PostUpdateInput()` using the exact cached layout rects from the previous layout pass (not deferred only to `Draw`). Immediately set `Main.LocalPlayer.mouseInterface = true` and suppress `Main.mouseLeft` / `PlayerInput.Triggers.Current.MouseLeft` when a touch is claimed by HUD.
  - Inject movement/action intents (move vector, aim angle, jump, grapple, mount, quick heal/mana/buff, smart cursor, mod keybinds) inside **`ModPlayer.SetControls()`**, *not* by writing `Player.control*` inside `UpdateUI` or `Draw`.
  - Keep `ModPlayer.SetControls()` strictly idempotent and respectful of debuffs (e.g., Confused, Frozen, Stoned) — only apply virtual inputs when Touch Mode has an active value, never unconditionally overwriting `controlLeft = false` when a physical keyboard/gamepad might also be used.
- For one-shot actions (Jump edge, Interact, Grapple, Quick Heal, ModKeybind press), manage explicit press/release pulse flags consumed in `SetControls()` / `TriggersSet` rather than relying on `Main.mouseLeft` surviving until `Draw`.
- Cache the real `GameTime` from `UpdateUI(GameTime)` (or use `Main.gameTimeCache`) instead of passing `new GameTime()`.

**Warning signs:**
- Virtual movement joystick stutters or stops moving while holding another button.
- Confused debuff or Frozen/Webbed states are accidentally bypassed by virtual joystick overrides.
- Tapping a HUD button fires a single shot/swing on the frame you touch down, then ignores subsequent frames.
- Physical keyboard/mouse stops responding even when the player touches a key in auto-switch mode.

**Phase to address:**
Phase 1 (Input pipeline contract) and Phase 2 (Virtual joysticks & action buttons).

---

### Pitfall 5: Breaking Third-Party Mods (`Magic Storage`, `Recipe Browser`, `Boss Checklist`, `Calamity`)

**What goes wrong:**
Popular mods become unusable, visually corrupted, or throw `NullReferenceException`s when `tmod-mobile` is enabled:
- Panels spawn permanently off-screen or item-slot hitboxes drift away from icons.
- Scroll lists cannot be scrolled or right-click actions (favorite, split stack, quick transfer, Calamity toggles) are swallowed.
- Inventory replacement breaks mods that hook `Main.playerInventory` or inject adjacent panels (e.g., Magic Storage crafting tabs, Recipe Browser toggle button, Calamity accessory/lore buttons).
- Client-side `IL`/detour patches break on minor tModLoader updates or conflict with other UI mods.
- Multiplayer servers kick or desync the client.

**Why it happens:**
The existing `Core/UI/ModdedUiAdapter.cs` directly mutates global `Main.UIScaleWanted = config.TouchUiScale` inside `PostUpdateEverything()`. Forcing `Main.UIScaleWanted` globally breaks user settings, shrinks or explodes layouts of mods that cache `Main.UIScale` on window resize, and causes Magic Storage / Recipe Browser windows to drift off-screen. Likewise, replacing vanilla `GameInterfaceLayer` entries (instead of hiding/re-styling cleanly or keeping the layer slot alive) breaks mods that use `layers.FindIndex(l => l.Name == "Vanilla: Inventory")` to anchor their own layers.

**How to avoid:**
- **Never force `Main.UIScaleWanted` globally inside an update tick.** Keep the user's `Main.UIScaleWanted` untouched (or only offer an explicit one-time opt-in preset in settings). For per-mod touch adaptation, apply responsive framing/zoom via a scoped `SpriteBatch` transform or per-layer adapter rather than hijacking Terraria's global UI scale.
- **Never remove or rename vanilla `GameInterfaceLayer` names** (`"Vanilla: Inventory"`, `"Vanilla: Mouse Text"`, `"Vanilla: Resource Bars"`, `"Vanilla: Map / Minimap"`, etc.) — many mods insert relative to those exact strings. Keep the layer entry in place (optionally skipping its draw callback when a faithful mobile clone replaces it) and preserve **every unknown/modded layer** untouched.
- **Synthesize real tML mouse/wheel events cleanly for unknown UIs:**
  - Single tap = left click (`mouseLeft` + `mouseLeftRelease` with minimum 1-frame hold so `UIElement.LeftClick` fires reliably).
  - Long-press = right click (`mouseRight` + `mouseRightRelease`) without leaking a preceding left-click.
  - Drag inside scrollable/draggable regions = smooth `PlayerInput.ScrollWheelDelta` deltas rather than canceling click drags prematurely.
  - Provide the **optional Cursor/Hover Fallback Mode** so hover-only tooltips and tiny buttons in complex mods (Magic Storage search/filter icons, Recipe Browser crafting trees, Calamity indicators) remain 100% reachable.
- **Zero `IL` edits unless strictly unavoidable:** prefer official `ModSystem`, `ModPlayer`, `GlobalItem`, and `ModifyInterfaceLayers` hooks. If a specific vanilla behavior requires a hook, prefer a narrow `On_*` detour over fragile bytecode `IL_*` matching, wrap it safely, and fail soft with a logged warning rather than crashing mod load.
- **Strict `side = Client` hygiene:** never send `ModPacket`, register server `ModSystem` sync data, alter item/NPC stats, or call `NetMessage.SendData` for custom UI state. Only drive standard vanilla player inputs/actions that a normal keyboard/mouse client is allowed to trigger.

**Warning signs:**
- Magic Storage or Recipe Browser opens with its panel clipped past the right/bottom edge of the screen.
- Mods vanish from the HUD because `layers.FindIndex("Vanilla: Inventory")` returned `-1`.
- Clicking a modded button activates both the button and a drag/scroll simultaneously.
- Joining a vanilla or modded multiplayer server fails with a mod mismatch or disconnects mid-combat.

**Phase to address:**
Phase 3 (Universal Mod UI Adapter & Cursor/Hover Fallback) and Phase 4 (Mobile Inventory/Menus — preserving layer anchors).

---

### Pitfall 6: Android SDL2 Virtual Keyboard & IME Focus Loops

**What goes wrong:**
Tapping a text box (character name, world seed, Mod Browser search, Magic Storage search, chat) either fails to open the Android soft keyboard at all, causes the keyboard to rapidly flicker open/closed in an infinite loop, or opens the keyboard directly on top of the text box so the player cannot see what they are typing (or submit/cancel).

**Why it happens:**
- Calling `SDL_StartTextInput()` / `TextInputEXT.StartTextInput()` unconditionally every frame a text box is focused triggers repeated Android IME show/hide transitions.
- When the Android soft keyboard opens, it may resize the SDL window (`SDL_WINDOWEVENT_SIZE_CHANGED`), shifting UI layouts, dropping focus from the text box, triggering `SDL_StopTextInput()`, hiding the keyboard, restoring the size, regaining focus — an infinite loop.
- Terraria's `Main.GetInputText` reads typed chars pushed via FNA's `TextInputEXT.TextInput`. Some modded text boxes bypass `Main.GetInputText` and poll `Keyboard.GetState()` directly, which receives nothing from Android IME composition or predictive text.
- On landscape phones (`2400x1080`), a soft keyboard consumes **45%–60%** of the vertical height, covering centered/bottom input fields like chat, world/player creation inputs, and Mod Browser search bars.

**How to avoid:**
- **Edge-trigger `StartTextInput` / `StopTextInput` strictly on focus transitions**, guarded by an `_imeActive` flag and cooldown debounce (e.g., ignore resize-induced unfocus for ~300 ms after opening IME). Never call `StartTextInput()` per frame.
- Always call `SDL.SDL_SetTextInputRect(ref rect)` with the active text box's screen bounds right before starting text input so Android knows which area must stay visible.
- **Implement a keyboard-safe overlay / input mirror bar** near the top edge of the screen whenever the virtual keyboard is active and the target text box lies in the bottom half of the viewport (`rect.Y + rect.Height > Main.screenHeight * 0.45f`). Show the live string, cursor, Confirm (Enter), and Cancel (Escape) touch buttons above the keyboard so players can always see what they type in *any* mod's text box.
- Feed confirmed characters through both `TextInputEXT` / `Main.GetInputText` compatibility paths, and handle Backspace/Enter/Escape cleanly for non-ASCII IME text (e.g., Portuguese accents, CJK composition) — avoid sending raw `Keys` that drop composed characters.
- Test on device with Gboard / Samsung Keyboard on `SM-A736B` (`2400x1080`) using Mod Browser search, Magic Storage search, and character creation.

**Warning signs:**
- Soft keyboard flashes rapidly or closes immediately after tapping a text box.
- Typing works for ASCII letters but Backspace or accented characters (`ã`, `é`, `ç`) vanish or duplicate.
- The player types blindly because the keyboard covers the Magic Storage or chat bar.
- Text box remains "stuck" accepting keyboard input after tapping outside it.

**Phase to address:**
Phase 3 (Universal UI Adapter & Virtual Keyboard / IME).

---

### Pitfall 7: Headless GitHub Actions `.tmod` Packaging & Version Mismatch

**What goes wrong:**
CI succeeds with `dotnet build` yet produces no `.tmod` file (or an empty/corrupt `.tmod`), fails looking for `tModLoader.targets` / Steam / Terraria content assets, packs `ENVIRONMENT.md` or `.planning/*` inside the distributed `.tmod`, or compiles a `.tmod` whose embedded tML version refuses to load on RALauncher's `1.4.4.9+2026.10.3.1`.

**Why it happens:**
- In the existing `tmod-mobile.csproj`, `<Import Project="..\tModLoader.targets" Condition="Exists('..\tModLoader.targets')" />` **silently skips** the import when `tModLoader.targets` isn't present at `..`, hiding build errors until runtime.
- Compiling with plain `dotnet build` produces a `.dll`, **not** a packaged `.tmod` archive (tModLoader's `-build` CLI packages metadata, `build.txt`, textures, localization, and compiled assembly into `.tmod`).
- tModLoader's `-build` command writes the `.tmod` to `~/.local/share/Terraria/tModLoader/Mods/` on Linux runners rather than `bin/Release/`.
- Building against a mismatched tModLoader release tag produces a version header mismatch or missing API error when loaded on RALauncher (`tModLoader 1.4.4.9+2026.10.3.1` on `.NET 10.0.4` ARM64).
- `build.txt`'s `buildIgnore` currently ignores only `*.csproj, *.sln, .git/*, bin/*, obj/*, README.md` — meaning `ENVIRONMENT.md`, `.planning/*`, `.github/*`, and test projects would get packed into the `.tmod` archive if not explicitly ignored!

**How to avoid:**
- Pin the exact tModLoader release version in the GitHub Actions workflow matching the device (`v2026.10.3.1`, or verify exact release tag format from GitHub Releases) and download the official portable `tModLoader.zip` directly in CI with Actions caching.
- Run headless packaging with `dotnet <tML>/tModLoader.dll -build <modSourceDir> -eac <modSourceDir>` (or verify exact supported flags in CI logs) and collect the `.tmod` from `$HOME/.local/share/Terraria/tModLoader/Mods/` — failing the workflow loudly if `*.tmod` is missing or smaller than expected.
- Remove the silent `Condition="Exists(...)"` trap for CI or add an explicit CI validation step asserting `tModLoader.targets` exists at the passed path.
- Keep **pure logic** (coordinate math, gesture state machine, layout serialization, editor profile schema) testable in a standalone `net8.0` xUnit/NUnit test project that needs zero Terraria/Steam binaries, so unit tests run fast and deterministically in CI.
- Update `build.txt`'s `buildIgnore` immediately to exclude `ENVIRONMENT.md`, `.planning/*`, `.github/*`, `tests/*`, `*.md`, `*.log`, `*.tmod`, and any CI scratch folders.
- Remember the runtime gap: CI compiles for `net8.0` (`AnyCPU`), while RALauncher executes on **`.NET 10.0.4` Android ARM64**. Avoid Windows-only P/Invokes (`user32.dll`, `kernel32.dll`), x86/x64-only intrinsics, or APIs removed/deprecated in .NET 10. Always verify the downloaded `.tmod` actually loads cleanly in RALauncher's `client.log`.

**Warning signs:**
- CI turns green in 5 seconds without downloading tModLoader or running `-build`.
- Artifact zip contains only `.dll` instead of `.tmod`.
- RALauncher `client.log` shows `Mod tModMobile was built for a different tModLoader version` or `MissingMethodException` / `DllNotFoundException`.
- `.tmod` archive size unexpectedly bloats because `.planning/` or `.git` files leaked inside.

**Phase to address:**
Phase 0 / Phase 1 (CI Pipeline, `build.txt` hygiene, and verified `.tmod` smoke load on RALauncher).

---

## Technical Debt Patterns

| Shortcut | Immediate Benefit | Long-term Cost | When Acceptable |
|----------|-------------------|----------------|-----------------|
| Polling `Mouse.GetState()` instead of native SDL2 multi-touch | Faster 20-line prototype | Breaks dual joystick + jump + aim simultaneously; causes double-firing | Never (beyond the already-existing 0.1.0 scaffold) |
| Mutating `Main.UIScaleWanted` globally in `PostUpdateEverything` | Instant bigger buttons for modded UIs | Permanently alters user config, breaks Magic Storage & Recipe Browser panel coordinates | Never |
| Hardcoding `2400x1080` or magic pixel offsets | Looks good on SM-A736B | Breaks on tablets, touch PCs, 16:9 phones, and when RAL `renderscale` changes | Never |
| Drawing placeholder `MagicPixel` rectangles inline in `Draw()` | Fast UI prototyping | Hard to align with pixel-art hitboxes, GC churn, impossible to customize in Controls Editor | Acceptable only during Phase 1/2 gesture smoke tests |
| Skipping unit tests for coordinate/gesture math | Saves writing a separate test project | Every device deploy takes minutes via CI → download → RAL; untestable bugs waste huge iteration loops | Never for math/state machines |
| Copying Terraria Mobile APK sprites | Instant visual match | Copyright/licensing violation; cannot distribute mod legally | Never |
| Adding `IL_*` bytecode edits for minor UI tweaks | Can force any vanilla behavior | Breaks silently on tML updates and conflicts with other UI mods | Last resort only, with `On_*` or official hooks first |

## Integration Gotchas

| Integration | Common Mistake | Correct Approach |
|-------------|----------------|------------------|
| **RALauncher `renderscale` patch** | Assuming normalized `SDL_FINGER*` (`0..1`) maps directly to `GraphicsDevice.Viewport` pixels | Convert normalized touch through `Main.screenWidth`/`Main.screenHeight` and verify live against `Viewport` bounds on device |
| **RALauncher `fullscreen` / Android insets** | Anchoring joysticks/hotbar at literal `x=0` or `y=0` | Apply configurable safe-area margins so controls clear the punch-hole camera and gesture bar |
| **RALauncher overlay coexistence** | Leaving RAL's external touch overlay active alongside `tmod-mobile` HUD | Document/detect overlay usage; make `tmod-mobile` HUD complete enough to replace it cleanly when enabled |
| **FNA `TextInputEXT` vs `Main.GetInputText`** | Calling `StartTextInput()` every frame or polling `Keyboard.GetState()` | Edge-trigger `StartTextInput`/`StopTextInput` on focus change with debounce; render a top input bar if keyboard covers the field |
| **ModKeybinds (Calamity, Thorium, Fargo's)** | Triggering `ModKeybind` by synthesizing raw `Keys` presses | Inspect `KeybindLoader.Keybinds` and inject into `PlayerInput.Triggers.Current.KeyStatus[bind.UniqueName]` (or `JustPressed`) cleanly |
| **tML `ModConfig`** | Assuming `OnChanged()` runs on main thread with loaded world/player | Guard config reads/writes with `Main.dedServ`, null-check `Main.LocalPlayer`, and handle title-screen changes safely |

## Performance Traps

| Trap | Symptoms | Prevention | When It Breaks |
|------|----------|------------|----------------|
| Per-frame allocations in `Draw()` / `SDL_AddEventWatch` (LINQ, `new List<>()`, `new Texture2D`, string concatenation) | Periodic micro-stutters / GC hitches during boss fights on ARM64 | Pre-allocate buffers, reuse `List<T>` with `.Clear()`, cache formatted strings (HP/mana/ammo numbers only rebuild when value changes) | Immediately noticeable in Hardmode / Calamity boss fights on 7 GB RAM Android |
| Scanning all `UIState` trees via reflection every frame | Massive CPU spike when Magic Storage / Recipe Browser / Calamity UIs are open | Cache discovered text inputs / scrollable panels per active `UserInterface` reference and only refresh on state change or slow cadence (e.g., 10–15 Hz) | With 2+ heavy UI mods open simultaneously |
| Unbatched `SpriteBatch.End()` / `Begin()` per HUD button | Huge draw-call overhead on mobile GPU (FNA3D / OpenGL ES / Vulkan translation) | Batch all HUD textures/icons inside a single `SpriteBatch` pass; avoid switching `SamplerState` or `BlendState` per element | >25–30 custom buttons on screen (e.g., HUD + mod keybinds + hotbar) |
| Keeping all HUD/inventory pixel-art textures at oversized resolutions | Excess RAM/VRAM usage on ~3.7 GB free / mobile memory constraints | Author crisp 1×–2× pixel art drawn with `SamplerState.PointClamp` (nearest-neighbor) | When loading large content mods (Calamity + Thorium + Fargo's) alongside `tmod-mobile` |

## Security Mistakes

| Mistake | Risk | Prevention |
|---------|------|------------|
| Packing `ENVIRONMENT.md`, local logs, or tokens into `.tmod` | Leaks local device paths, account details, or workflow metadata into distributable mod archive | Explicitly list `ENVIRONMENT.md`, `.planning/*`, `.github/*`, `*.log`, `*.md` in `buildIgnore` and verify `.tmod` contents in CI |
| Bypassing client-side boundary (`side = Both`, custom `ModPacket`, mutating server state) | Allows cheating/desync or blocks players from joining legitimate servers | Enforce `side = Client` in `build.txt` and add a CI check asserting no `ModPacket` / `side = Both` creeps in |
| Untrusted deserialization when importing/exporting Controls Editor profiles | Crashes or arbitrary type instantiation if players share layout files | Use strict JSON (`System.Text.Json`) with strongly-typed DTOs, clamped numeric ranges (position `0..1`, scale `0.4..3.0`, opacity `0.1..1.0`), and schema versioning |

## UX Pitfalls

| Pitfall | User Impact | Better Approach |
|---------|-------------|-----------------|
| Tiny touch targets copied 1:1 from desktop PC UI | Frequent mis-taps on 367 DPI phone screens (especially hotbar, inventory close `X`, Mod Browser tabs) | Enforce minimum effective touch target size (equivalent to ~44–48 dp) via expanded invisible hit-padding even when the visual icon is smaller |
| Right-click / hover-only interactions with no touch path | Players cannot favorite items, split stacks, read Magic Storage tooltips, or trigger Calamity UI toggles | Provide universal long-press → right-click, visual hold-progress ring, **and** a quick-toggle Cursor/Hover Fallback Mode |
| No hysteresis / deadzone on dual virtual joysticks | Character jitters or stops attacking mid-boss when thumb slides slightly off joystick edge | Apply radial deadzone (~12–15%), clamp visual thumb knob to radius while keeping active `fingerId` captured across the entire screen until `UP` |
| Abrupt Touch ↔ Mouse switching | Flickering UI when a touch PC user bumps a mouse or uses a stylus | Use clear mode policy: `Auto` (switch on deliberate input with small debounce), `Force Touch`, and `Force Mouse/Keyboard` |
| Opaque HUD controls covering gameplay | Cannot see incoming boss projectiles on `2400x1080` screen | Default semi-transparent controls (~0.55–0.75 opacity) and expose per-control opacity, scale, and position in the in-game Controls Editor |
| Locking players out during Controls Editor or mod config errors | Unrecoverable HUD placed off-screen or zero opacity | Clamp saved positions strictly inside safe screen bounds and provide a one-tap "Reset Default Layout" / emergency hotkey recovery |

## "Looks Done But Isn't" Checklist

- [ ] **Multi-Touch Engine:** Tested *simultaneous* 3+ fingers (Move joystick + Aim/Use joystick + Jump button + ModKeybind button) — verify in `touch-android.log` and live gameplay that zero fingers drop or cross-talk.
- [ ] **Zero Double-Firing:** Tapping every HUD button over dirt/water/NPCs — verify no block is mined, no weapon swings, and no NPC dialogue opens underneath.
- [ ] **High DPI & RAL Patches:** Verified hitboxes with `renderscale` changed and camera zoom at `100%` and `200%`, plus `gravDir == -1` (Gravitation Potion).
- [ ] **Mode Switching & Unload:** Switched Touch → Mouse → Touch and ran Reload Mods — verify `SDL_HINT_TOUCH_MOUSE_EVENTS` is properly restored and no `SDL_AddEventWatch` delegate leaks or crashes.
- [ ] **Virtual Keyboard / IME:** Tested Mod Browser search, Magic Storage search, and character creation with **non-ASCII input** (e.g., `ã`, `é`) and Backspace — verify zero focus loop and visible typed text above the keyboard.
- [ ] **Third-Party Mod Compatibility:** Loaded Magic Storage, Recipe Browser, Boss Checklist, and Calamity together — verify zero panels spawn off-screen, all unknown `GameInterfaceLayer` entries remain intact, and scroll + right-click (long-press) work.
- [ ] **Pure Client-Side Multiplayer:** Joined a server without `tmod-mobile` installed — verify connection succeeds, zero desyncs, and Controls Editor profiles persist locally.
- [ ] **CI `.tmod` Hygiene:** Inspected the CI-built `.tmod` manifest/file list — verify `ENVIRONMENT.md` and `.planning/` are excluded, and the `.tmod` loads cleanly on RALauncher `1.4.4.9+2026.10.3.1` with zero errors in `client.log`.

## Recovery Strategies

| Pitfall | Recovery Cost | Recovery Steps |
|---------|---------------|----------------|
| SDL2 touch-to-mouse double-firing | LOW | Enable `SDL_HINT_TOUCH_MOUSE_EVENTS = "0"` in Touch Mode + filter `SDL_TOUCH_MOUSEID` in event watch; verify with a single diagnostic tap log |
| `SDL_AddEventWatch` GC / thread crash | MEDIUM | Move delegate to static field, queue structs via `ConcurrentQueue`, remove watch in `Unload()`; add `TouchPanel` fallback |
| Coordinate mismatch under High DPI / `renderscale` | MEDIUM | Centralize math in `CoordinateTransform` with unit tests + add an optional debug overlay drawing raw touch dots vs resolved UI hitboxes |
| Third-party mod UI broken by global `UIScaleWanted` | LOW | Remove `ModdedUiAdapter`'s mutation of `Main.UIScaleWanted` immediately; switch to non-destructive layer framing + Cursor/Hover Fallback |
| Android keyboard focus loop / hidden text box | MEDIUM | Edge-trigger `StartTextInput`/`StopTextInput` with 300 ms debounce + enable top-docked input mirror overlay when IME is active |
| CI `.tmod` fails to load on RALauncher | LOW | Check `client.log` for exact version/missing-member error, align CI tModLoader release tag with `v2026.10.3.1`, rebuild & redeploy |

## Pitfall-to-Phase Mapping

| Pitfall | Prevention Phase | Verification |
|---------|------------------|--------------|
| Headless CI `.tmod` packaging & version mismatch | Phase 1: CI & Foundation | CI downloads `tModLoader`, builds valid `.tmod` without `ENVIRONMENT.md`/`.planning/`, loads cleanly on RALauncher (`client.log` clean) |
| SDL2 touch-to-mouse double-firing | Phase 1: Native Multi-Touch Engine | Tapping HUD test target does not fire weapon/block break; `touch-android.log` matches single claimed `fingerId` |
| `SDL_AddEventWatch` GC & thread safety | Phase 1: Native Multi-Touch Engine | Repeated Reload Mods + 5-min active multi-touch stress test with zero crashes |
| Coordinate space & High DPI mismatches | Phase 1: Coordinate Core (validated in Phase 2) | Unit tests for `CoordinateTransform` + on-device hitbox debug overlay matches visual rects at `2400x1080` and multiple zoom levels |
| `PostUpdateInput` / `SetControls` / `mouseInterface` order | Phase 1–2: Input Pipeline & HUD | Simultaneous move + aim + jump + debuff (Confused) test; HUD clicks never leak to world |
| Virtual keyboard & IME focus loops | Phase 3: Universal UI Adapter | Mod Browser & character name input with accents (`ã`, `é`), Backspace, Enter, Escape on SM-A736B with zero flicker and visible text |
| Breaking third-party mods (`UIScale`, layers, scroll/right-click) | Phase 3: Universal UI Adapter & Phase 4: Mobile Inventory/Menus | Magic Storage, Recipe Browser, Boss Checklist, Calamity open on-screen, scroll, long-press right-click, and join unmodified server |

## Sources

- SDL2 Official Documentation: `SDL_HINT_TOUCH_MOUSE_EVENTS`, `SDL_TouchFingerEvent`, `SDL_AddEventWatch`, `SDL_SetTextInputRect`, `SDL_StartTextInput` / `SDL_StopTextInput` (libsdl.org) — **HIGH**
- FNA / SDL2-CS Documentation: `TextInputEXT`, `TouchPanel`, `SDL2_FNAPlatform` (fna-xna.github.io) — **HIGH**
- tModLoader 1.4.4 Modding API Docs: `ModSystem.PostUpdateInput`, `ModPlayer.SetControls`, `ModSystem.ModifyInterfaceLayers`, `InterfaceScaleType`, `Main.GetInputText`, `Main.UIScale` vs `Main.UIScaleWanted` (docs.tmodloader.net / GitHub) — **HIGH**
- Existing repository scaffold audit: `/root/repo/tmod-mobile/tmod-mobile.csproj`, `build.txt`, `Core/Touch/TouchInputSystem.cs`, `Core/HUD/MobileHudSystem.cs`, `Core/UI/ModdedUiAdapter.cs` — **HIGH**
- Device environment audit (`ENVIRONMENT.md`): Samsung SM-A736B (`2400x1080`, ~367 DPI, High DPI), RALauncher (`com.app.ralaunch`), `.NET 10.0.4`, `SDL v2.32.10`, `FNA3D v25.11.0`, active patches (`androidfix`, `fullscreen`, `renderscale`, etc.) — **HIGH** (specific `renderscale` + `SDL_HINT_TOUCH_MOUSE_EVENTS` interaction on device: **MEDIUM**, verify in Phase 1)

---
*Pitfalls research for: tModLoader 1.4.4+ Terraria Mobile UI clone & universal touchscreen mod (FNA/SDL2 + Android ARM64 / RALauncher)*
*Researched: 2026-12-24*
