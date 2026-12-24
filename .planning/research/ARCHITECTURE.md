# Architecture Research

**Domain:** Client-side tModLoader 1.4.4+ mod (SDL2 multi-touch engine, Terraria Mobile UI clone, controls editor, universal mod UI adapter)
**Researched:** 2026-12-24
**Confidence:** HIGH (tModLoader 1.4.4+, FNA, and SDL2 APIs verified against official docs and live RALauncher environment facts in `PROJECT.md`; minor on-device edge cases flagged where RALauncher/Android SDL2 behavior should be confirmed in Phase 1).

## Standard Architecture

### System Overview

`tmod-mobile` is split into **four strict layers**: a **Native Input Bridge** (SDL2/FNA glue), a **Pure Input & Layout Domain** (zero Terraria/FNA dependencies so it runs directly in `dotnet test` on headless CI), a **Terraria Runtime Adapter** (injects inputs, manages interface layers, hooks `DrawInventory` and text input), and a **UI & Asset Layer** (Mobile HUD, Controls Editor, Mobile Screens, Universal Mod UI Adapter, and Virtual Cursor).

```
┌──────────────────────────────────────────────────────────────────────┐
│                         UI & Presentation Layer                      │
├──────────────────────────────────────────────────────────────────────┤
│  ┌──────────────┐  ┌──────────────┐  ┌──────────────┐  ┌──────────┐  │
│  │  Mobile HUD  │  │  Controls    │  │  Mobile      │  │ Universal│  │
│  │  (Joysticks, │  │  Editor &    │  │  Inventory / │  │ Mod UI   │  │
│  │   Buttons,   │  │  Profiles    │  │  Menus / Map │  │ Adapter  │  │
│  │   Hotbar)    │  │  Overlay     │  │  Replacement │  │ & Cursor │  │
│  └──────┬───────┘  └──────┬───────┘  └──────┬───────┘  └────┬─────┘  │
│         └─────────────────┴─────────────────┴───────────────┘        │
├──────────────────────────────────────────────────────────────────────┤
│                     Terraria Runtime Adapter Layer                   │
├──────────────────────────────────────────────────────────────────────┤
│  ┌─────────────────┐  ┌──────────────────┐  ┌─────────────────────┐  │
│  │ InputInjector   │  │ InterfaceLayer   │  │ TextInputBridge     │  │
│  │ (ModPlayer +    │  │ Coordinator      │  │ (SDL_StartTextInput │  │
│  │  PlayerInput +  │  │ (ModifyInterface │  │  + Main.GetInputText│  │
│  │  ModKeybinds)   │  │  Layers + On_*)  │  │  + UISearchBar)     │  │
│  └────────▲────────┘  └────────▲─────────┘  └──────────▲──────────┘  │
├───────────┴────────────────────┴───────────────────────┴─────────────┤
│               Pure Domain Core (Headless / Zero-FNA)                 │
├──────────────────────────────────────────────────────────────────────┤
│  ┌──────────────┐  ┌──────────────┐  ┌──────────────┐  ┌──────────┐  │
│  │ FingerRouter │  │ Gesture      │  │ Joystick     │  │ Layout   │  │
│  │ (ownership,  │  │ Recognizer   │  │ Kinematics   │  │ Profile  │  │
│  │  z-order)    │  │ (tap, drag,  │  │ (deadzone,   │  │ Store &  │  │
│  │              │  │  long-press, │  │  aim/use,    │  │ Viewport │  │
│  │              │  │  pinch)      │  │  auto-swing) │  │ Adapter  │  │
│  └──────▲───────┘  └──────▲───────┘  └──────▲───────┘  └────▲─────┘  │
├─────────┴─────────────────┴─────────────────┴───────────────┴────────┤
│                    Native Input Bridge (SDL2 / FNA)                  │
├──────────────────────────────────────────────────────────────────────┤
│  ┌──────────────────────────────┐  ┌──────────────────────────────┐  │
│  │ SdlTouchBridge               │  │ PointerFallbackSource        │  │
│  │ (SDL_AddEventWatch, pinned   │  │ (Mouse.GetState / desktop    │  │
│  │  delegate, ConcurrentQueue,  │  │  auto-switch to Mouse/KB     │  │
│  │  SDL_HINT_TOUCH_MOUSE_EVENTS)│  │  mode)                       │  │
│  └──────────────────────────────┘  └──────────────────────────────┘  │
└──────────────────────────────────────────────────────────────────────┘
```

### Component Responsibilities

| Component | Responsibility | Typical Implementation |
|-----------|----------------|------------------------|
| **SdlTouchBridge** | Intercepts raw `SDL_FINGERDOWN`, `SDL_FINGERMOTION`, `SDL_FINGERUP` events via `SDL.SDL_AddEventWatch`, pins delegate against GC, disables duplicate SDL synthetic mouse events when Touch Mode is active, buffers normalized `(0..1)` events in a thread-safe queue. | `Core/Touch/SdlTouchBridge.cs` (`ModSystem` + static delegate + `ConcurrentQueue<RawTouchEvent>`) |
| **PointerFallbackSource** | Reads `Mouse.GetState()` / `Keyboard.GetState()` for desktop touchless play or when auto-switching between Touch and Mouse/KB mode. | `Core/Touch/PointerFallbackSource.cs` |
| **CoordinateMapper** *(pure)* | Converts normalized SDL2 touch coordinates `(0..1)` to backbuffer pixels (`Main.screenWidth/Height`), UI space (`/ Main.UIScale`), and world space (via camera offset + `Main.GameZoomTarget`). Handles High DPI / viewport scaling cleanly. | `Domain/Input/CoordinateMapper.cs` (pure struct/methods, zero XNA/tML refs) |
| **FingerRouter** *(pure)* | Tracks active fingers by `fingerId` (`long`). Routes each `Down` event to the highest-priority target (Modal/Editor > Open Menu/Mod UI > HUD Control > World/Map Gesture). Locks ownership until `Up` so sliding off a joystick never clicks the world. | `Domain/Input/FingerRouter.cs` |
| **GestureRecognizer** *(pure)* | Per-finger / multi-finger state machine producing discrete `Tap`, `LongPress` (right-click), `Drag` / `Scroll` deltas, and 2-finger `PinchZoom` scale factor. | `Domain/Input/GestureRecognizer.cs` |
| **JoystickKinematics** *(pure)* | Evaluates left (movement) and right (aim/use) virtual sticks: deadzone, radial clamping, normalized direction vector, aim-only vs aim-and-use modes, lock-on override, smart cursor bias, auto-swing trigger. | `Domain/Input/JoystickKinematics.cs` |
| **LayoutProfileStore** *(pure)* | Serializes/deserializes control layouts (position anchors, normalized offsets, scale, opacity, visibility, bound `ModKeybind.FullName`, multiple named profiles) to JSON with safe schema versioning and viewport clamping. | `Domain/Layout/LayoutProfileStore.cs` |
| **ViewportBoundsAdapter** *(pure)* | Computes safe responsive scale/offset bounds so oversized or tiny third-party mod panels fit within touch viewports without clipping off-screen. | `Domain/Layout/ViewportBoundsAdapter.cs` |
| **InputInjector** | Applies the resolved frame's `InputIntent` snapshot into Terraria: `Main.mouseX/Y`, `Main.mouseLeft/Right` + release flags, `PlayerInput.ScrollWheelDelta` / `ScrollWheelDeltaForUI`, `ModPlayer.SetControls`, and arbitrary `ModKeybind` triggers via `PlayerInput.Triggers.Current.KeyStatus`. | `Core/Input/InputInjector.cs` (`ModSystem` + `ModPlayer`) |
| **MobileHudSystem / State** | Renders and hit-tests the Terraria Mobile 1.4.4 gameplay HUD (dual joysticks, action buttons, touch hotbar, minimap toggle, custom mod keybind buttons). | `Core/HUD/MobileHudSystem.cs`, `MobileHudState.cs`, `Controls/` |
| **ControlsEditorSystem** | In-game overlay for dragging, resizing, toggling, setting opacity, creating/switching profiles, and picking any loaded `ModKeybind` from `KeybindLoader.Keybinds`. | `Core/Editor/ControlsEditorSystem.cs` |
| **MobileScreensSystem** | Replaces/augments vanilla inventory, crafting, equipment, housing, chests, NPC shops, and main menus via `ModifyInterfaceLayers` and targeted `On_Main.*` detours. | `Core/Screens/MobileScreensSystem.cs` |
| **ModdedUiAdapter** | Ensures unknown `GameInterfaceLayer`s and third-party `UIState`s remain intact, applies touch-friendly `UIScale` framing, translates touch gestures into hover/click/right-click/scroll events, and provides the optional **Virtual Cursor / Hover Overlay**. | `Core/UI/ModdedUiAdapter.cs`, `VirtualCursorOverlay.cs` |
| **TextInputBridge** | Detects active text inputs (`Main.chatRelease`, `Main.editSign`, `Main.editChest`, `UISearchBar`, mod text boxes) and invokes `SDL.SDL_StartTextInput()` / `SDL_StopTextInput()` plus clean `Main.GetInputText` handling. | `Core/UI/TextInputBridge.cs` |
| **AssetAtlas** | Loads original authorial Terraria-matching pixel-art UI textures (`Assets/UI/*.png`) and references vanilla Terraria runtime icons (`TextureAssets.Item`, `TextureAssets.Npc`, etc.). | `Core/Assets/AssetAtlas.cs` |

## Recommended Project Structure

```
tmod-mobile/
├── build.txt                          # side = Client, version, metadata
├── description.txt
├── tmod-mobile.csproj                 # tModLoader mod project (net8.0)
├── tModMobile.cs                      # Mod entrypoint (minimal Load/Unload)
├── .github/workflows/ci.yml           # Build net8.0 + dotnet test + package .tmod
├── Assets/
│   └── UI/                            # Original pixel-art sprites (joysticks, buttons, tabs, cursor)
├── Common/
│   └── Config/
│       └── MobileConfig.cs            # ModConfig (ClientSide): mode, long-press, scale, cursor toggle
├── Domain/                            # PURE C# — NO Terraria/tModLoader/FNA refs (CI-testable!)
│   ├── Input/
│   │   ├── RawTouchEvent.cs           # Immutable touch event struct
│   │   ├── CoordinateMapper.cs        # Normalized -> Backbuffer -> UI -> World
│   │   ├── FingerRouter.cs            # FingerId ownership & priority routing
│   │   ├── GestureRecognizer.cs       # Tap / LongPress / Drag / Scroll / Pinch
│   │   ├── JoystickKinematics.cs      # Stick math, deadzones, aim/use modes
│   │   └── InputIntent.cs             # Per-frame resolved actions passed to InputInjector
│   └── Layout/
│       ├── ControlLayout.cs           # Control descriptors + anchored coordinates
│       ├── LayoutProfileStore.cs      # JSON serialization, migrations, multi-profile
│       └── ViewportBoundsAdapter.cs   # Responsive fit & clamping for arbitrary UI rects
├── Core/                              # tModLoader / FNA / SDL2 Runtime Glue
│   ├── Touch/
│   │   ├── SdlTouchBridge.cs          # SDL_AddEventWatch + GC-pinned delegate + queue
│   │   ├── PointerFallbackSource.cs   # Mouse/KB fallback & auto mode switcher
│   │   └── InputModeManager.cs        # Touch vs Mouse/KB state (Auto/Manual)
│   ├── Input/
│   │   ├── InputInjector.cs           # PostUpdateInput -> Main.mouse*, PlayerInput, Scroll
│   │   ├── MobileControlPlayer.cs     # ModPlayer.SetControls & ProcessTriggers
│   │   └── ModKeybindBridge.cs        # KeybindLoader discovery + KeyStatus injection
│   ├── HUD/
│   │   ├── MobileHudSystem.cs         # Layer registration & lifecycle
│   │   ├── MobileHudState.cs          # Active gameplay HUD composition
│   │   └── Controls/                  # Joystick, ActionButton, Hotbar, Minimap widgets
│   ├── Editor/
│   │   ├── ControlsEditorSystem.cs    # Drag/resize/opacity/profile editor UI
│   │   └── KeybindPickerState.cs      # Searchable list of all loaded ModKeybinds
│   ├── Screens/
│   │   ├── MobileScreensSystem.cs     # On_Main.DrawInventory & layer orchestration
│   │   ├── MobileInventoryState.cs    # Tabbed Inventory / Equipment / Crafting / Housing
│   │   └── MobileMenuAdapter.cs       # Touch-friendly title, player/world select, settings
│   ├── UI/
│   │   ├── ModdedUiAdapter.cs         # Non-destructive scaling & gesture-to-mouse synth
│   │   ├── VirtualCursorOverlay.cs    # Optional draggable cursor + hover + L/R buttons
│   │   └── TextInputBridge.cs         # SDL_StartTextInput / StopTextInput auto-trigger
│   └── Assets/
│       └── AssetAtlas.cs              # Original textures + vanilla TextureAssets refs
└── tests/
    └── tModMobile.Domain.Tests/       # Standalone net8.0 xUnit project linking ../../Domain/**/*.cs
        ├── tModMobile.Domain.Tests.csproj
        ├── CoordinateMapperTests.cs
        ├── FingerRouterTests.cs
        ├── GestureRecognizerTests.cs
        ├── JoystickKinematicsTests.cs
        ├── LayoutProfileStoreTests.cs
        └── ViewportBoundsAdapterTests.cs
```

### Structure Rationale

- **`Domain/`:** Strictly pure C# (simple `float`, `long`, `struct`, `System.Text.Json`). Zero references to `Terraria`, `tModLoader`, or `Microsoft.Xna.Framework`. This lets `tests/tModMobile.Domain.Tests/` compile and run in seconds on `ubuntu-latest` CI without needing tModLoader DLLs, FNA, or a graphics context.
- **`Core/`:** All runtime integration lives here, separated by concern (`Touch/`, `Input/`, `HUD/`, `Editor/`, `Screens/`, `UI/`, `Assets/`). Keeping each `ModSystem` small and single-purpose avoids monolithic god-classes.
- **`Common/Config/`:** Follows tModLoader convention so `ModConfig` stays discoverable and client-scoped (`ConfigScope.ClientSide`).
- **`tests/tModMobile.Domain.Tests/`:** Source-links (or references a tiny shared `.projitems`) `Domain/**/*.cs` so the `.tmod` build stays a standard single-project tModLoader mod (`build.txt` doesn't need multi-DLL packaging) while still getting 100% real unit test coverage in CI. Make sure `buildIgnore` in `build.txt` excludes `tests/*`.

## Architectural Patterns

### Pattern 1: SDL2 Event Watch + Thread-Safe Drain Queue

**What:** Register a static GC-pinned `SDL.SDL_EventFilter` via `SDL.SDL_AddEventWatch` to capture `SDL_FINGERDOWN`, `SDL_FINGERMOTION`, and `SDL_FINGERUP` directly from SDL2 without replacing FNA's main loop. Push lightweight `RawTouchEvent` structs into a `ConcurrentQueue<RawTouchEvent>` and drain them deterministically on the main thread inside `ModSystem.PostUpdateInput()`.

**When to use:** Always for real multi-touch on FNA/SDL2 (both Android via RALauncher and Windows/Linux touchscreens). `TouchPanel.GetState()` in FNA is limited/inconsistent across SDL2 backends and provides less control over suppressing synthetic mouse events.

**Trade-offs:** Requires careful GC pinning (`static` field) and `SDL_DelEventWatch` in `ModSystem.Unload()`. In exchange, you get zero dropped fingers, real `fingerId` tracking, normalized `(0..1)` coordinates straight from RALauncher's `sdl2->native-touch` path, and zero risk of modifying UI state from an off-main thread.

```csharp
public sealed class SdlTouchBridge : ModSystem
{
    private static SDL.SDL_EventFilter? _eventWatch; // MUST stay rooted to prevent GC crash
    private static readonly ConcurrentQueue<RawTouchEvent> Queue = new();

    public override void Load()
    {
        if (Main.dedServ) return;

        _eventWatch = OnSdlEvent;
        SDL.SDL_AddEventWatch(_eventWatch, IntPtr.Zero);
        // Disable SDL's automatic touch->mouse synthesis while Touch Mode is active
        SDL.SDL_SetHint(SDL.SDL_HINT_TOUCH_MOUSE_EVENTS, "0");
    }

    public override void Unload()
    {
        if (_eventWatch is not null)
        {
            SDL.SDL_DelEventWatch(_eventWatch, IntPtr.Zero);
            _eventWatch = null;
        }
        SDL.SDL_SetHint(SDL.SDL_HINT_TOUCH_MOUSE_EVENTS, "1");
    }

    private static int OnSdlEvent(IntPtr userdata, ref SDL.SDL_Event e)
    {
        if (e.type is SDL.SDL_EventType.SDL_FINGERDOWN
                   or SDL.SDL_EventType.SDL_FINGERMOTION
                   or SDL.SDL_EventType.SDL_FINGERUP)
        {
            Queue.Enqueue(new RawTouchEvent(
                Type: e.type,
                FingerId: e.tfinger.fingerId,
                NormX: e.tfinger.x,
                NormY: e.tfinger.y,
                Pressure: e.tfinger.pressure,
                TimestampMs: e.tfinger.timestamp));
        }
        return 0; // Return value ignored by SDL_AddEventWatch
    }
}
```

### Pattern 2: Synthesized Mouse Suppression & Selective Forwarding

**What:** Because `SDL_HINT_TOUCH_MOUSE_EVENTS = "0"` disables SDL2's blunt touch-to-mouse translation (which breaks multi-touch and causes double clicks when a finger hits a virtual joystick), `InputInjector` becomes the **single source of truth** for Terraria's mouse state while in Touch Mode.
- Fingers owned by **HUD controls** (joysticks, action buttons, hotbar, editor) **never** touch `Main.mouseLeft`/`Main.mouseRight` and set `Main.LocalPlayer.mouseInterface = true` if needed, preventing accidental world clicks/swings underneath controls.
- Fingers owned by **UI / Mod UI / World interaction** synthesize clean mouse coordinates (`Main.mouseX`, `Main.mouseY`), click edges (`Main.mouseLeft`, `Main.mouseLeftRelease`), long-press right-click (`Main.mouseRight`, `Main.mouseRightRelease`), and scroll deltas (`PlayerInput.ScrollWheelDeltaForUI` / `ScrollWheelDelta`).
- When **Auto Mode Switching** detects a real hardware mouse click/move (not synthetic) or keyboard press, `InputModeManager` cleanly flips back to Mouse/KB mode and re-enables `SDL_HINT_TOUCH_MOUSE_EVENTS` only as appropriate (or passes through native mouse events untouched).

**When to use:** Any time HUD controls coexist with arbitrary vanilla and modded UIs.

**Trade-offs:** Slightly more explicit code in `InputInjector`, but completely eliminates phantom world clicks, stuck mouse buttons, and multi-touch conflicts.

### Pattern 3: Universal `ModKeybind` Discovery & Trigger Injection

**What:** Enumerate every installed mod's keybinds dynamically via `KeybindLoader.Keybinds` (giving each control a stable `FullName` key such as `"CalamityMod: Dash"`). When a custom touch button is pressed/held/released, `ModKeybindBridge` writes the state directly into `PlayerInput.Triggers.Current.KeyStatus[fullName]` (and handles `JustPressed` / `JustReleased` transitions cleanly across ticks) inside `PostUpdateInput()` **before** `ModPlayer.ProcessTriggers()` runs.

**When to use:** Custom touch buttons bound to arbitrary third-party mod keybinds.

**Trade-offs:** Zero per-mod hardcoding — works automatically with Calamity, Thorium, Fargo's, Magic Storage, Recipe Browser, Boss Checklist, and any future mod. Note: a small subset of mods poll `Main.keyState.IsKeyDown(...)` directly instead of `ModKeybind`; document that as a known edge case (optional future key-event fallback).

### Pattern 4: Non-Destructive Layering & Coexistence

**What:** In `ModifyInterfaceLayers(List<GameInterfaceLayer> layers)`, **never clear or remove unknown mod layers**.
- Insert `"tModMobile: Touch HUD"` right before `"Vanilla: Mouse Text"` (so tooltips/hover text stay readable above buttons).
- Insert `"tModMobile: Virtual Cursor"` *after* `"Vanilla: Mouse Text"` (or at the end) so the optional virtual cursor stays visible over every mod UI including tooltips.
- To replace vanilla Inventory (`"Vanilla: Inventory"`) with the Mobile Tabbed Inventory when `MobileInventoryEnabled` is true, **replace only the draw delegate (or toggle `.Active = false`) of `"Vanilla: Inventory"` specifically** — never touch adjacent mod layers.
- Keep `Main.InGameUI` (tML native menus: Mod Browser, Manage Mods, Mod Configs) rendered normally, enhanced with `ModdedUiAdapter` scaling + touch gestures + `TextInputBridge`.

**When to use:** Always — strict compatibility with third-party mods is a core requirement.

**Trade-offs:** Preserves 100% compatibility with unknown mod layers (Boss Checklist, Magic Storage, Recipe Browser, Calamity bars) at the cost of checking overlap/anchoring carefully during layout.

## Data Flow

### Per-Frame Touch-to-Terraria Flow

```
Android / Desktop OS Touchscreen
    ↓  (SDL_FINGERDOWN / MOTION / UP, normalized 0..1)
SdlTouchBridge [SDL_AddEventWatch callback]
    ↓  (ConcurrentQueue.Enqueue — zero allocations, thread-safe)
PostUpdateInput() on Main Thread
    ↓  (Drain queue + optional PointerFallbackSource)
CoordinateMapper
    ↓  (Normalized -> Backbuffer px -> UI px [/ Main.UIScale] -> World px [GameZoomTarget])
FingerRouter
    ↓  (Assigns/maintains fingerId owner: Editor | Modal/ModUI | HUD | Map | World)
GestureRecognizer + JoystickKinematics
    ↓  (Outputs pure InputIntent snapshot for this tick)
InputInjector + ModKeybindBridge
    ↓  (Writes Main.mouseX/Y/Left/Right, ScrollWheelDeltaForUI, Triggers.KeyStatus)
Terraria Engine (ModPlayer.SetControls → ProcessTriggers → UI Update → Draw)
```

### State & Profile Management

```
LayoutProfileStore (JSON on disk in Main.SavePath/ModConfigs/tModMobile/)
    ↓  (load on enter / profile switch)
MobileHudState & ControlsEditorSystem
    ↕  (drag, resize, opacity, add/remove ModKeybind buttons)
LayoutProfileStore (debounced atomic save)
```

### Key Data Flows

1. **Multi-touch Gameplay Flow:** Left thumb holds movement joystick (`fingerId = 1`), right thumb aims/uses aim-and-use joystick (`fingerId = 2`), index finger taps Jump (`fingerId = 3`) and a Calamity Dash button (`fingerId = 4`) simultaneously. `FingerRouter` locks each `fingerId` to its control. `JoystickKinematics` computes movement axes (applied in `MobileControlPlayer.SetControls`) and aim vector (applied to world aim / `Main.mouseX/Y` while `mouseLeft = true`). `ModKeybindBridge` sets `KeyStatus["CalamityMod: ..."] = true`. Zero synthetic mouse clicks leak to the world.
2. **Modded / Native UI Interaction Flow:** When `Main.playerInventory`, `Main.InGameUI.CurrentState != null`, or a mod UI panel is open, `FingerRouter` routes non-HUD fingers to the UI gesture path: single tap → hover + left-click pulse; long-press (`LongPressMs`) → right-click pulse; vertical drag → `PlayerInput.ScrollWheelDeltaForUI`; two-finger pinch (when world/map is active) → zoom delta. If the user toggles **Virtual Cursor Mode**, dragging anywhere moves a visible cursor sprite with dedicated L-Click / R-Click / Drag-Lock floating buttons for tiny or hover-dependent mod UIs (Magic Storage, Recipe Browser).
3. **Text Input / Virtual Keyboard Flow:** `TextInputBridge` monitors active text fields (`Main.chatRelease`, `Main.editSign`, `Main.editChest`, `Main.drawingPlayerChat`, focused `UISearchBar` via reflection/event check, or explicit "Keyboard" button on the HUD). When entering focus, it calls `SDL.SDL_StartTextInput()`; when leaving focus, it calls `SDL.SDL_StopTextInput()`. Text flows through SDL2 → FNA → `Main.GetInputText(...)` automatically.

## Coordinate Mapping Details (High DPI / Zoom / UI Scale)

Exact transform chain for normalized SDL2 touch coordinates `(nx, ny) ∈ [0, 1]²`:

1. **Backbuffer / Screen Pixels:**
   `sx = nx * Main.screenWidth`
   `sy = ny * Main.screenHeight`
   *(Note: on High DPI Android like SM-A736B `2400x1080`, verify on device in Phase 1 whether `Main.screenWidth/Height` matches the physical touch surface or a logical scaled size; apply `Viewport.Width/Height` if they ever differ.)*
2. **UI Coordinates (`InterfaceScaleType.UI`):**
   `ux = sx / Main.UIScale`
   `uy = sy / Main.UIScale`
   *(This matches `Main.MouseScreen` and `UIElement.GetDimensions()` space.)*
3. **World Coordinates (Aim / Lock-on / Tile Interaction):**
   Keep aim vectors relative to the player screen center when using the right joystick:
   `worldTarget = Main.LocalPlayer.Center + stickDir * aimRadiusWorld`
   Convert back to screen coords for `Main.mouseX/Y` accounting for `Main.GameZoomTarget`:
   `screenPos = (worldTarget - Main.screenPosition - centerOffset) * Main.GameZoomTarget + centerOffset`
   where `centerOffset = new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f`.

## Scaling Considerations (Complexity & Compatibility Growth)

| Scope | Architecture Adjustments |
|-------|--------------------------|
| **Single-mod / Vanilla Play** | Standard `Domain/` + `Core/` architecture; negligible per-frame overhead (< 0.1 ms for finger routing & gesture math). |
| **Heavy Modpacks (Calamity + Thorium + Fargo's + Magic Storage)** | Cache `KeybindLoader.Keybinds` list on `PostSetupContent` (rebuild only if requested); avoid per-frame reflection in `TextInputBridge` (check known flags first, throttle fallback scan); clamp `ModdedUiAdapter` viewport calculations only on resolution/`UIScale` change. |
| **Multi-resolution / Multi-device (Phone, Tablet, PC Touch)** | All `ControlLayout` positions store **anchor + normalized offset** (e.g., `BottomLeft + (0.04, -0.06)`), never hardcoded pixel coordinates. `ViewportBoundsAdapter` guarantees buttons stay inside visible bounds on aspect ratios from `4:3` to `21:9`. |

### Performance Priorities

1. **Zero allocations in `OnSdlEvent`:** Only enqueue value-type `RawTouchEvent` structs. Never allocate lists, strings, or call Terraria APIs inside the SDL event watch callback.
2. **Single-pass hit-testing:** Hit-test HUD controls once per `FINGERDOWN` (not every motion event, since `FingerRouter` locks ownership until `FINGERUP`).

## Anti-Patterns

### Anti-Pattern 1: Using `Mouse.GetState()` as Primary Touch Input

**What people do:** Poll `Mouse.GetState()` (as the current `0.1.0` placeholder `TouchInputSystem.cs` does) and assume one pointer equals one finger.
**Why it's wrong:** Breaks simultaneous movement + aiming + jumping + mod keybinds; causes OS synthetic mouse clicks to punch through virtual joysticks into the game world.
**Do this instead:** Use `SdlTouchBridge` (`SDL_AddEventWatch` + `SDL_HINT_TOUCH_MOUSE_EVENTS = "0"`) and keep `Mouse.GetState()` strictly as a fallback/desktop-mode source.

### Anti-Pattern 2: Unpinned Native Delegate in `SDL_AddEventWatch`

**What people do:** Pass a local method group or lambda directly to `SDL.SDL_AddEventWatch(...)`.
**Why it's wrong:** .NET GC collects the delegate wrapper while SDL2 still holds the function pointer → immediate native crash / `AccessViolationException`.
**Do this instead:** Store the `SDL.SDL_EventFilter` in a `static` field and call `SDL.SDL_DelEventWatch` on `ModSystem.Unload()`.

### Anti-Pattern 3: Clearing or Rebuilding `layers` in `ModifyInterfaceLayers`

**What people do:** Replace the entire `layers` list or filter to only `"Vanilla:*"` layers to build a clean Mobile UI.
**Why it's wrong:** Silently deletes Boss Checklist, Magic Storage, Recipe Browser, Calamity Rage/Adrenaline bars, and every other mod's UI.
**Do this instead:** Insert `tModMobile` layers relative to named vanilla anchors (`"Vanilla: Mouse Text"`) and only toggle `.Active = false` on the specific vanilla layer being replaced (e.g., `"Vanilla: Inventory"`).

### Anti-Pattern 4: Coupling Input Math Directly to `Terraria.Main`

**What people do:** Mix joystick trigonometry, gesture timers, and JSON serialization inside `ModSystem` / `UIElement` classes.
**Why it's wrong:** Impossible to unit-test in headless CI (`dotnet test` without tModLoader/FNA), leading to slow phone-only debugging for every tiny gesture tweak.
**Do this instead:** Keep `Domain/` completely pure C# and unit-test every state machine and coordinate transform in GitHub Actions.

### Anti-Pattern 5: Hardcoding `pixel` Offsets or Copyrighted Mobile Sprites

**What people do:** Place buttons at fixed `X=1800, Y=700` pixels or bundle ripped Terraria Mobile APK PNGs.
**Why it's wrong:** Fixed pixels break across aspect ratios/DPI; APK assets violate copyright and prevent public distribution.
**Do this instead:** Anchor-relative normalized layout (`Domain/Layout/`) + original pixel-art UI textures combined with vanilla runtime `TextureAssets`.

## Integration Points

### External Services & Platform APIs

| Boundary | Integration Pattern | Notes |
|----------|---------------------|-------|
| **SDL2 (via FNA)** | `SDL.SDL_AddEventWatch`, `SDL_SetHint(SDL_HINT_TOUCH_MOUSE_EVENTS, ...)`, `SDL_StartTextInput` / `SDL_StopTextInput` | Verified SDL v2.32.10 on RALauncher. Also check `SDL_ShowSimpleMessageBox` is never used. |
| **tModLoader 1.4.4+** | `ModSystem`, `ModPlayer`, `ModConfig`, `KeybindLoader.Keybinds`, `ModifyInterfaceLayers`, `On_Main.*` detours | Must remain `side = Client`. |
| **RALauncher (`com.app.ralaunch`)** | Standard `.tmod` loaded from `/sdcard/RALauncher/Terraria/tModLoader/Mods/` | RAL forwards native multi-touch to SDL2 (`sdl2->native-touch`) when its own overlay is disabled/unclaimed. |
| **GitHub Actions CI** | `ubuntu-latest` builds `Domain.Tests` (`dotnet test`), builds `tmod-mobile.csproj`, and packages `.tmod` artifact | Avoids installing `.NET SDK` on the phone. |

### Internal Boundaries

| Boundary | Communication | Notes |
|----------|---------------|-------|
| `SdlTouchBridge ↔ FingerRouter` | `RawTouchEvent` struct queue | Thread-safe handoff from SDL event pump to `PostUpdateInput()` |
| `Domain ↔ Core` | Immutable `InputIntent` snapshot | Pure logic outputs intent; `Core/Input/` mutates Terraria globals |
| `MobileHudState ↔ ControlsEditorSystem` | Shared `ControlLayout` / `LayoutProfileStore` | Editor edits live layout descriptors; HUD re-reads immediately |
| `ModdedUiAdapter ↔ TextInputBridge` | Active text-focus signal | Opens/closes Android/OS keyboard reliably on vanilla & mod search bars |

## Suggested Phased Build Order (Vertical Slices)

Each phase produces a **CI-compilable `.tmod` artifact** testable live on RALauncher while building cleanly on the previous layer's dependencies:

1. **Phase 1 — CI Pipeline, Pure Domain Core & Native Multi-Touch Engine**
   - *Builds:* GitHub Actions CI + `tests/tModMobile.Domain.Tests/` + `Domain/Input/*` + `SdlTouchBridge` + `CoordinateMapper` + `InputInjector` + basic debug touch overlay + auto/manual Touch↔Mouse mode switching.
   - *Unlocks:* Verified real multi-touch on SM-A736B (`touch-android.log` + `client.log`), High DPI coordinate accuracy, and zero synthetic mouse leaks.
2. **Phase 2 — Terraria Mobile 1.4.4 Gameplay HUD & Core Action Controls**
   - *Builds:* `MobileHudSystem`, `AssetAtlas` (original pixel art + vanilla icons), dual joysticks (`JoystickKinematics`), action buttons (jump, grapple, mount, quick heal/mana/buff, interact, smart cursor, lock-on), touch hotbar, pinch-to-zoom, minimap/fullscreen map touch.
   - *Unlocks:* Full playable combat and exploration on phone without RALauncher's overlay.
3. **Phase 3 — In-Game Controls Editor, Profiles & Arbitrary `ModKeybind` Buttons**
   - *Builds:* `Domain/Layout/*`, `ControlsEditorSystem`, `KeybindPickerState`, `ModKeybindBridge`.
   - *Unlocks:* Drag/resize/opacity/profile management + live touch buttons for Calamity, Thorium, Fargo's, etc.
4. **Phase 4 — Universal Mod UI Adapter, Virtual Keyboard & Cursor Fallback**
   - *Builds:* `ModdedUiAdapter`, `ViewportBoundsAdapter`, `TextInputBridge` (`SDL_StartTextInput`), `VirtualCursorOverlay`.
   - *Unlocks:* Usable Mod Browser, Manage Mods, Mod Configs, Magic Storage, Recipe Browser, Boss Checklist.
5. **Phase 5 — Faithful Mobile Inventory, Crafting, Containers & Menus**
   - *Builds:* `MobileScreensSystem`, tabbed Inventory/Equipment/Crafting/Housing, Chests, NPC Shops, touch-adapted title/player/world selection & creation screens.
   - *Unlocks:* End-to-end Terraria Mobile 1.4.4 UX from title screen to endgame bosses.

## Sources

- **SDL2 Official Docs:** `SDL_AddEventWatch`, `SDL_TouchFingerEvent` (`e.tfinger`), `SDL_HINT_TOUCH_MOUSE_EVENTS`, `SDL_StartTextInput` / `SDL_TEXTINPUT` — https://wiki.libsdl.org/SDL2/SDL_AddEventWatch , https://wiki.libsdl.org/SDL2/SDL_TouchFingerEvent , https://wiki.libsdl.org/SDL2/SDL_HINT_TOUCH_MOUSE_EVENTS , https://wiki.libsdl.org/SDL2/SDL_StartTextInput
- **FNA / SDL2 Integration:** `SDL2_FNAPlatform.cs` text input and event watch patterns — https://github.com/FNA-XNA/FNA
- **tModLoader 1.4.4+ Documentation & API:** `ModSystem.ModifyInterfaceLayers` (`"Vanilla: Inventory"`, `"Vanilla: Mouse Text"`), `ModSystem.PostUpdateInput`, `ModPlayer.SetControls`, `PlayerInput.ScrollWheelDelta` / `ScrollWheelDeltaForUI`, `KeybindLoader` / `ModKeybind` — https://docs.tmodloader.net/
- **Project Device Facts:** RALauncher `touch-android.log` (`sdl2->native-touch`, `2400x1080`, High DPI, SDL v2.32.10, FNA3D v25.11.0, .NET 10.0.4) — `.planning/PROJECT.md`

---
*Architecture research for: tmod-mobile (client-side tModLoader 1.4.4+ multi-touch & mobile UI mod)*
*Researched: 2026-12-24*
