# Architecture Patterns: UI Caching & Clean Mobile × PC Separation

**Project:** tmod-mobile v2.0 (ARM64, Mobile×PC & UI Polish)  
**Domain:** tModLoader 1.4.4 (`net8.0` / `.NET 10.0.4` ARM64) client-side UI adaptation & multi-touch HUD  
**Researched:** 2026-12-30  
**Overall confidence:** HIGH (mapped directly from live `Common/`, `Core/`, `Domain/` source files)

---

## 1. Current Per-Frame Architecture (Baseline Map)

Every client tick/frame currently flows through these `ModSystem` / `ModPlayer` entry points and MonoMod hooks:

```
┌────────────────────────────────────────────────────────────────────────────┐
│                              UPDATE PHASE                                  │
├────────────────────────────────────────────────────────────────────────────┤
│ TouchEngineSystem.PostUpdateInput()                                        │
│   ├─ CaptureContextKey(config) [16-tuple incl. DetectCameraCutoutSide()]   │
│   ├─ Bridge.DrainPointerEvents() -> ModeManager.OnPointerEvent()           │
│   ├─ Bridge.DrainTouchEvents() / Fallback.Poll()                           │
│   ├─ HudBridge.UpdateLayoutAndVisibility()  ◄── ALWAYS runs (even on PC)   │
│   │    ├─ HudLayoutBuilder.Build(...)       ◄── rebuilds layout every tick │
│   │    └─ ProfileLayoutApplier.Apply(..., GetActiveModNames())             │
│   ├─ foreach touchEvent: HudBridge.UpdateLayoutAndVisibility() AGAIN       │
│   ├─ if TouchMode: HudBridge.ApplyTick() + Injector.Update()               │
│   └─ UniversalModUiSystem.ApplyExternalInput(config, isTouchMode)          │
│                                                                            │
│ MobileHudSystem.PostUpdateInput() -> SyncNativeCursor()                    │
│ NativeUiAdaptationSystem.PostUpdateInput() -> UIScale check + Recalculate  │
│ MobileInventorySystem.PostUpdateInput() -> CraftHold stepping              │
│ TouchControlsEditorSystem.PostUpdateInput()                                │
│ MobileMainMenuSystem.PostUpdateInput()                                     │
│ MobileControlPlayer.SetControls() -> TouchMode short-circuit ✓             │
├────────────────────────────────────────────────────────────────────────────┤
│                               DRAW PHASE                                   │
├────────────────────────────────────────────────────────────────────────────┤
│ On_Main.PreDrawMenu (NativeUiAdaptationSystem) ◄── checks Enabled only!    │
│ On_Main.DrawMenu (DiagnosticOverlaySystem.DrawMenuPostfix)                 │
│   └─ ALWAYS SpriteBatch.Begin/End on menu when Enabled (even on PC)        │
│ On_Main.DrawMenu + IL_Main.DrawMenu (NativeUiAdaptationSystem)             │
│   ├─ OnMenuLoaderDrawIl -> ComputeCurrentMainMenuFooterLayout()            │
│   ├─ OnDrawVersionNumberIl -> MeasureString / GetStringSize per frame      │
│   └─ OnHandleNewsIl -> MeasureString / GetStringSize per frame             │
│ On_UserInterface.Update / On_UserInterface.Draw (NativeUiAdaptationSystem) │
│   ├─ EnsureStateAdaptedAndSized() -> CountChildren() recursive every frame │
│   └─ FitOverflowingTextPanels() -> reflection GetValue/SetValue every draw │
│ On_Main.DrawInterface_16_MapOrMinimap / DrawMap / UpdateMinimapAnchors     │
│ On_Main.DrawInterface_28_InfoAccs                                          │
│ GameInterfaceLayer inserts:                                                │
│   ├─ tModMobile: Gameplay HUD (MobileHudRenderer)                          │
│   ├─ tModMobile: Mobile Screens Shell                                      │
│   ├─ tModMobile: Universal Mod UI Adapter                                  │
│   └─ tModMobile: Diagnostic Overlay (allocates Lists/HashSet/strings)      │
└────────────────────────────────────────────────────────────────────────────┘
```

### Hotspots Identified in Baseline Code

| File | Current Hotspot | Impact on ARM64 / PC |
|------|-----------------|----------------------|
| `Core/HUD/HudRuntimeBridge.cs:251-263` | Calls `HudLayoutBuilder.Build()` and `ProfileLayoutApplier.Apply()` (plus `GetActiveModNames()`) every tick **and** after every touch event (`TouchEngineSystem.cs:171, 184, 232`). | Wasted layout rebuilds every frame even when viewport/profile/orientation are unchanged, and even in `MouseKeyboard` mode. |
| `Core/ModUi/NativeUiAdaptationSystem.cs:913-940` | `OnUserInterfaceDraw` runs `FitOverflowingTextPanels()` every frame using `FieldInfo.GetValue`/`SetValue` reflection across the entire `UIElement` tree. | High CPU & reflection overhead on every frame of every adapted menu/config/mod UI. |
| `Core/ModUi/NativeUiAdaptationSystem.cs:985-1015` | `EnsureStateAdaptedAndSized` runs `CountChildren(backup.RootContainer)` recursively on every `Update` and `Draw` call. | Two full tree walks per frame just to detect child-count changes. |
| `Core/ModUi/NativeUiAdaptationSystem.cs:492-516` | `ComputeCurrentMainMenuFooterLayout()` runs `font.MeasureString` + `ChatManager.GetStringSize` multiple times per menu draw frame inside 3 IL hooks. | Repeated text measurement on static localized strings every frame. |
| `Core/ModUi/NativeUiAdaptationSystem.cs:412-417` | `ComputeBooleanLabelRightOffset()` reflects `Value` property and calls `MeasureString` per toggle row per draw frame. | Per-row reflection + measurement inside `UIModConfig`. |
| `Core/ModUi/NativeUiAdaptationSystem.cs` (multiple hooks) | Checks `config.Enabled` only — **missing `IsTouchMode` gate** in `OnSetUiScale`, `OnPreDrawMenu`, `ScaleMainMenuLogo`, `AdjustMenuSwapRect`, `DrawFittedMenuSwapText`, `ComputeSwitchVersionScale`, `ComputeNewsScale`, `ComputeNewsBottomOffset`, `DrawFittedConfigLabel`, `FitOverflowingTextPanels`, `OnDrawInterfaceMapOrMinimap`, `OnDrawMap`, `OnUpdateMinimapAnchors`, `OnDrawInterfaceInfoAccs`. | Desktop PC players with `Enabled = true` and `InputPreference = Auto` still pay hook cost and get altered UI scaling/footer/config rendering. |
| `Core/Debug/DiagnosticOverlaySystem.cs:57-97` | `DrawMenuPostfix` unconditionally calls `SpriteBatch.Begin/End` and dispatches 3 overlay draw calls whenever `config.Enabled`. | Extra batch break and draw dispatch on every menu frame even on PC. |
| `Core/Debug/DiagnosticOverlaySystem.cs:135-275` | `DrawOverlay` allocates `List<ActiveFinger>`, `HashSet<long>`, `List<string>`, `string.Split(' ')`, and repeats `MeasureString` every frame. | Telemetry overlay pollutes the exact GC & frame-time numbers it is supposed to measure. |
| `Core/HUD/MobileHudRenderer.cs` (10 sites), `Core/Editor/TouchControlsEditorSystem.cs` (4 sites), `Core/Screens/MobileMainMenuSystem.cs` (5 sites), `Core/Screens/MobileInventorySystem.cs` (2 sites), `Core/ModUi/UniversalModUiSystem.cs` (2 sites) | 39 total `MeasureString` / `GetStringSize` / `.Recalculate()` call sites in `Core/`. | Repeated text measurements on invariant labels, button titles, initials, and wrapped strings. |

---

## 2. Recommended Target Architecture

Introduce three thin, domain-clean caching/gating primitives without over-abstracting existing systems:

```
┌────────────────────────────────────────────────────────────────────────────┐
│                    RUNTIME MODE GATE (Single Fast Path)                    │
│  TouchRuntimeState.IsTouchActive = config.Enabled && CurrentMode == Touch  │
│  (cached boolean updated once at top of TouchEngineSystem.PostUpdateInput) │
│  PC Fast Path: single static bool branch -> return / orig() immediately    │
└───────────────────────────────┬────────────────────────────────────────────┘
                                │ (only when IsTouchActive == true)
        ┌───────────────────────┼───────────────────────┐
        ▼                       ▼                       ▼
┌───────────────┐     ┌──────────────────┐     ┌──────────────────┐
│ HUD Layout    │     │ Native UI        │     │ Text Measurement │
│ Cache         │     │ Adaptation Cache │     │ Cache            │
│ (HudLayoutKey)│     │ (per UIState via │     │ (TextMeasureCache│
│ in HudRuntime │     │  LayoutBackup)   │     │  bounded LRU/    │
│ Bridge        │     │                  │     │  clear-on-unload)│
└───────────────┘     └──────────────────┘     └──────────────────┘
```

### Component Boundaries

| Component | Responsibility | Communicates With |
|-----------|---------------|-------------------|
| **`TouchRuntimeState` (static gate inside `TouchEngineSystem` or tiny helper)** | Exposes single precomputed `bool IsTouchActive` (`config.Enabled && ModeManager.IsTouchMode`) and `bool IsEditorOrMenuActive` so hooks never call `ModContent.GetInstance<MobileConfig>()` repeatedly in hot draw paths. | All `Core/` systems & hooks |
| **`HudRuntimeBridge` layout cache** | Stores `readonly record struct HudLayoutKey` and skips `HudLayoutBuilder.Build` + `ProfileLayoutApplier.Apply` when the key matches. Recomputes at most once per tick when dirty (not once per touch event). | `TouchEngineSystem`, `HudLayoutBuilder`, `ProfileLayoutApplier` |
| **`NativeUiAdaptationSystem` `LayoutBackup` cache** | Caches: (a) resolved root/siblings/overlap results, (b) recursive visual bounds & auto-fit scale, (c) pre-fitted `UITextPanel` scale overrides per `UIState` so `OnUserInterfaceDraw` performs zero reflection when unchanged, (d) cached `MainMenuFooterLayout` keyed by `(screenW, screenH, newsText, lang)`. | `NativeUiScaleMath`, `UiSiblingOverlapMath`, `UiViewportFitMath` |
| **`TextMeasureCache` (small pure utility in `Core/Assets/` or `Domain/Hud/`)** | Memoizes `(fontId, text, scaleBucket)` → `Vector2` and `(fontId, text, maxWidthBucket)` → truncated/wrapped display string. Bounded capacity (e.g., 512 entries, clear on overflow or `Unload()`/`LocaleChange`). | `MobileHudRenderer`, `NativeUiAdaptationSystem`, `UniversalModUiSystem`, `MobileMainMenuSystem`, `MobileInventorySystem`, `TouchControlsEditorSystem` |
| **`DiagnosticOverlaySystem` telemetry ring buffer** | Optional zero-alloc frame-time (`Stopwatch` delta) & GC (`GC.CollectionCount(0/1/2)`, `GC.GetTotalMemory(false)`) ring buffer sampled **only when `ShowDiagnosticOverlay == true`**. Reuses preallocated `List`/`HashSet`/string-building buffers. | `TouchEngineSystem`, `MobileConfig` |

---

## 3. Concrete Invalidation Strategies

### A. HUD Layout Cache (`HudRuntimeBridge`)

Cache key (`readonly record struct HudLayoutKey`):
- `ViewportWidth`, `ViewportHeight`, `UiScale` (quantized to `0.005f`)
- `SafeArea` (`X`, `Y`, `Width`, `Height` rounded to int)
- `HudScale` (quantized to `0.005f`)
- `MovementStickMode`, `HotbarOrientation`, `HotbarCorner`, `HotbarExpanded`
- `SelectedHotbarSlot` (if layout highlights/repositions slot; otherwise decouple visual selection from geometry!)
- `ShowZoomButtons`
- `ActiveProfileIndex` + `ProfileRevision` (incremented when editor saves/mutates a profile)
- `ActiveModsHash` (computed once on mod load / profile change, NOT per frame)
- `MinimapEnabled` + `MinimapStyle`

**Invalidation rules:**
1. Dirty flag set when any key field differs from `_lastLayoutKey`.
2. During `TouchEngineSystem.PostUpdateInput()`: compute visibility (`IsGameplayHudVisible`, `CanMoveInInventory`) cheaply from `HudVisibilityContext`, then rebuild `HudLayout` **only if dirty**.
3. Inside the `foreach (RawTouchEvent)` loop: do **not** call full `UpdateLayoutAndVisibility()` after every finger event. Only re-mark dirty if a touch event actually toggled `HotbarExpanded`, `InputMode`, or `ShowZoomButtons`.
4. When `!IsTouchActive`: skip `HudLayoutBuilder.Build()` and `ProfileLayoutApplier.Apply()` completely.

### B. `NativeUiAdaptationSystem` Layout, Overlap & Text-Fit Cache

Extend existing `LayoutBackup` (stored in `ConditionalWeakTable<UIState, LayoutBackup>` so closed `UIState`s are automatically GC-collected):

| Cached Item | Cache Key / Invalidator | Recompute Trigger |
|-------------|------------------------|-------------------|
| Root container adaptation & bottom buttons/scrollbars | `(origW, origH, uiScale, safeArea, isAdapted)` | Only on resize, UIScale change, safe area change, or Touch↔PC toggle |
| `ResolveSiblingOverlaps()` results | `(origW, origH, uiScale, safeArea, childTreeVersion)` | Only when container geometry changes or tree structure changes |
| Recursive visual bounds (`TryMeasureRecursiveBounds`) & auto-fit scale | Same as overlap cache | Same trigger; reuse cached `fitScale` across frames |
| `FitOverflowingTextPanels()` reflection results | List of `(UITextPanel, ScaleField, SizeField, OrigScale, OrigSize, LastInnerWidth, LastTextRef)` | Compute scale factor **once** on layout recalc / panel text change; apply cached scale directly or keep applied until `RestoreBackup()` instead of save/restore every draw call |
| `CountChildren()` change detection | Throttle to every N ticks (e.g., 15–30 ticks / ~250–500 ms) **or** invalidate on `UserInterface.SetState` / button click / `Recalculate` | Eliminates two full recursive tree walks per frame |
| `MainMenuFooterLayout` | `(Main.screenWidth, Main.screenHeight, rawNewsText, LanguageManager.ActiveCulture.Name)` | Only when resolution, news text, or language changes |
| `BooleanElement` On/Off label width | `(Lang.menu[126].Value, Lang.menu[124].Value)` | Only on language change; cache `bool` `PropertyInfo` instead of calling `GetType().GetProperty("Value")` every frame |

**Note on `FitOverflowingTextPanels`:** Keeping the fitted `_textScale`/`_textSize` applied while `IsAdapted == true` and restoring originals in `RestoreBackup()` removes per-frame `GetValue`/`SetValue` pairs completely when switching PC ↔ Touch or closing the menu.

### C. Text Measurement Cache (`TextMeasureCache`)

- **Key:** `readonly struct TextMeasureKey(int FontId, string Text, int ScaleBucket)` where `ScaleBucket = (int)MathF.Round(scale * 100f)`.
- **Data:** `Dictionary<TextMeasureKey, Vector2>` (bounded at e.g. `512` entries; clear when full to avoid unbounded memory from dynamic strings like timers/FPS).
- **Use for:** Static/semi-static labels (button captions, initials, mod keybind tags, stack counts `"1"`..`"999"`, menu options, config labels, footer strings).
- **Bypass for:** Volatile every-frame strings (raw frame-time readout, coordinates) — measure directly or format into a reusable `char[]`/`StringBuilder` and skip caching.
- **Invalidation:** Clear on `Unload()` and when `LanguageManager.ActiveCulture` changes (track last culture name).

---

## 4. Clean Mobile × PC Runtime Separation

### Design Rule: Single Fast Gate at Hook Entry

Today, `NativeUiAdaptationSystem` checks `config.Enabled` in ~14 places and misses `IsTouchMode` in most of them. Meanwhile `ModContent.GetInstance<MobileConfig>()` is called dozens of times per frame across systems.

**Standardize on one precomputed flag updated in `TouchEngineSystem.PostUpdateInput()` (and `MobileConfig.OnChanged()`):**

```csharp
// Single source of truth for hot-path short-circuiting
public static bool IsTouchActive { get; private set; }      // config.Enabled && CurrentMode == InputMode.Touch
public static bool IsModEnabled { get; private set; }       // config.Enabled
public static bool IsTelemetryEnabled { get; private set; } // config.Enabled && config.ShowDiagnosticOverlay
```

### Separation Matrix (What Runs in Each Mode)

| Subsystem / Hook | PC (`!IsTouchActive`) | Touch (`IsTouchActive`) |
|------------------|----------------------|------------------------|
| `TouchEngineSystem.PostUpdateInput()` | Drain pointer events (only in `InputPreference.Auto`), drain touch buffer to detect touch arrival, **skip** `HudBridge.UpdateLayoutAndVisibility()`, `Gestures`, `Injector`, `ApplyTick` | Full multi-touch routing, gestures, HUD layout (cached), input injection |
| `MobileHudSystem` (`DrawCursor`, `DrawThickCursor`, Gameplay HUD layer) | Immediate `orig()` / `return true;` (1 bool branch) | Suppress vanilla cursor, draw authorial HUD |
| `MobileControlPlayer.SetControls()` | Immediate `return;` (already does!) | Apply virtual stick/use/auto-swing intents |
| `NativeUiAdaptationSystem` (`OnSetUiScale`, `OnPreDrawMenu`, `OnDrawMenuIl`, `OnMenuLoaderDrawIl`, `OnDrawVersionNumberIl`, `OnHandleNewsIl`, `OnBooleanElementDrawSelfIl`, `OnConfigElementDrawSelfIl`, `OnUserInterfaceDraw`, `OnDrawInterface*`) | Immediate `orig()` / default vanilla constant (`1.2f`, `38f`, `60f`) / no `FitOverflowingTextPanels`, no `EnsureStateAdaptedAndSized` mutation (except one-shot `RestoreBackup()` on transition from Touch → PC!) | Full cached adaptation, auto-fit, overlap resolution, safe-area framing |
| `UniversalModUiSystem` (`ApplyExternalInput`, overlay layer) | Early `return;` on overlay draw; only release virtual cursor if transitioning out of Touch | Full overlay, shortcut bar, virtual cursor, scroll injection |
| `MobileMainMenuSystem` (`OnUserInterfaceDraw/Update`) | Already checks `ShouldReplaceCurrentMenuScreen` — ensure that starts with `TouchEngineSystem.IsTouchActive` | Mobile menu replacement |
| `DiagnosticOverlaySystem.DrawMenuPostfix` | Do **not** call `SpriteBatch.Begin/End` when no overlay has content to draw | Begin/End only if menu/editor/modui/telemetry actually draws |

### Instant Mode Switching (Touch ↔ PC)

When `CurrentMode` flips:
1. `TouchEngineSystem.CancelContext()` cancels fingers, gestures, and injected holds.
2. `TouchEngineSystem.IsTouchActive` flips immediately.
3. `NativeUiAdaptationSystem` detects the transition once and either applies cached `LayoutBackup` (PC → Touch) or executes `RestoreBackup()` and releases `_activeFitUiScale` (Touch → PC), triggering a single `RecalculateWithUiZoom()`.
4. `MobileHudSystem.SyncNativeCursor()` restores/hides the native OS cursor immediately.
5. `HudRuntimeBridge` skips rebuilds in PC mode and marks layout dirty when returning to Touch mode.

### DPI & `UIScale` / `renderscale` Consistency

- Keep `NativeUiScaleMath.ResolveTargetUiScale` active **only** in Touch mode (or when `config.Enabled && IsTouchActive`), so PC users get unmodified vanilla `Main.UIScale` and `Main.SettingDontScaleMainMenuUp` behavior.
- Store `origW`, `origH`, `uiScale`, and `safeArea` inside `LayoutBackup` and `HudLayoutKey` so switching resolution, Android split-screen, or RAL `renderscale` invalidates **both** caches in lockstep with zero stale coordinates.
- On PC → Touch or resolution change, always clear `TextMeasureCache` only if font/culture changed (pixel measurements are unscaled font units; `ScaleBucket` handles UI/DPI scale automatically).

---

## 5. Lightweight Frame-Time & GC Telemetry Overlay

To measure real gains on `SM-A736B` vs PC without polluting measurements:

- **Zero work when disabled:** Check `TouchEngineSystem.IsTelemetryEnabled` before calling `Stopwatch.GetTimestamp()`.
- **Ring buffer (fixed `float[120]`):** Track last 120 frame deltas (ms) for `avg / p95 / max` without any heap allocation.
- **GC counters (zero-alloc):** Track `GC.CollectionCount(0/1/2)` deltas per second and `GC.GetTotalMemory(false)` delta (KB/s).
- **Mod cache counters (optional single-line stats):** `HUD rebuilds/s`, `UI adapts/s`, `TextCache hit%`.
- **Preallocated scratch buffers** in `DiagnosticOverlaySystem`: reuse static `List<ActiveFinger>`, `HashSet<long>`, `List<string>`, and `StringBuilder` (clear, never `new`) so the overlay itself generates near-zero GC garbage.
- **Separate menu `SpriteBatch` guard:** Only call `Main.spriteBatch.Begin/End` in `DrawMenuPostfix` when `ShouldDrawAnyMenuOverlay()` is `true`.

---

## 6. Anti-Patterns to Avoid

| Anti-Pattern | Why Bad | Instead |
|--------------|---------|---------|
| Calling `HudBridge.UpdateLayoutAndVisibility()` inside the per-touch-event loop | Rebuilds entire HUD layout multiple times in a single frame during multi-touch drags. | Check/rebuild once per tick using `HudLayoutKey`, and only mark dirty on state-changing events. |
| Running `CountChildren()` and reflection-based `FitOverflowingTextPanels()` on every `UserInterface.Draw` | Guarantees O(N) tree walks + boxing/reflection every frame at 60 FPS on mobile ARM64. | Cache in `LayoutBackup` keyed by layout/state/inner-width; throttle dynamic child-count checks. |
| Gating `NativeUiAdaptationSystem` hooks on `config.Enabled` instead of `IsTouchActive` | Desktop PC users silently get altered scaling, footer layout, and per-frame hook cost. | Single `TouchEngineSystem.IsTouchActive` branch at the top of every hook. |
| Allocating `List`/`HashSet`/`string.Split` inside `DiagnosticOverlaySystem.DrawOverlay` | Observer effect — overlay distorts the GC & frame-time numbers being measured. | Preallocated reusable static buffers + fixed `float[120]` ring buffer. |
| Caching unbounded formatted strings (FPS, coordinates, timestamps) | Memory leak in `TextMeasureCache`. | Bound cache size (e.g., 512) and only cache static/semi-static labels. |
| Calling `ModContent.GetInstance<MobileConfig>()` inside inner loops / IL delegates | Repeated dictionary/array lookup on every draw call. | Cache `IsTouchActive` / `IsModEnabled` / `IsTelemetryEnabled` once per tick. |

---

## 7. Suggested Implementation Order

1. **Fast Mode Gate (`TouchEngineSystem.IsTouchActive` + `IsTelemetryEnabled`)** — Lowest risk, immediate PC zero-overhead win across `NativeUiAdaptationSystem`, `DiagnosticOverlaySystem`, and `HudRuntimeBridge`.
2. **`HudRuntimeBridge` `HudLayoutKey` Caching** — Eliminates unconditional per-tick and per-touch-event `HudLayoutBuilder.Build` + `ProfileLayoutApplier.Apply`.
3. **`NativeUiAdaptationSystem` Caching (`LayoutBackup` + Footer + `BooleanElement` + `FitOverflowingTextPanels`)** — Biggest frame-time win on menus/Mod Config/Mod Browser/Achievements; pairs directly with the v2.0 `UIAchievementsMenu` containment fix.
4. **`TextMeasureCache`** — Shared memoization helper rolled out to `MobileHudRenderer`, `NativeUiAdaptationSystem`, `UniversalModUiSystem`, `MobileMainMenuSystem`, `MobileInventorySystem`, `TouchControlsEditorSystem`.
5. **Lightweight Telemetry Overlay** — Upgrade `DiagnosticOverlaySystem` with ring buffer, GC deltas, cache hit-rate, and reusable buffers for live `SM-A736B` vs PC A/B verification.

---

## Sources

- [TouchEngineSystem.cs](file:///root/repo/tmod-mobile/Core/Touch/TouchEngineSystem.cs) — per-tick input flow, `CaptureContextKey`, `HudBridge.UpdateLayoutAndVisibility` call sites (lines 171, 184, 232), `ApplyExternalInput` (line 362) — **HIGH confidence**
- [HudRuntimeBridge.cs](file:///root/repo/tmod-mobile/Core/HUD/HudRuntimeBridge.cs) — `HudLayoutBuilder.Build` (line 251) and `ProfileLayoutApplier.Apply` (line 263) — **HIGH confidence**
- [NativeUiAdaptationSystem.cs](file:///root/repo/tmod-mobile/Core/ModUi/NativeUiAdaptationSystem.cs) — 11 MonoMod hooks/IL patches, `FitOverflowingTextPanels` reflection, `EnsureStateAdaptedAndSized` / `CountChildren`, `ComputeCurrentMainMenuFooterLayout`, `OnBooleanElementDrawSelfIl`, missing `IsTouchMode` gates — **HIGH confidence**
- [DiagnosticOverlaySystem.cs](file:///root/repo/tmod-mobile/Core/Debug/DiagnosticOverlaySystem.cs) — `DrawMenuPostfix` batch pass (line 57) and per-frame allocations in `DrawOverlay` (lines 135–275) — **HIGH confidence**
- [MobileHudSystem.cs](file:///root/repo/tmod-mobile/Core/HUD/MobileHudSystem.cs), [MobileControlPlayer.cs](file:///root/repo/tmod-mobile/Core/Input/MobileControlPlayer.cs), [MobileMainMenuSystem.cs](file:///root/repo/tmod-mobile/Core/Screens/MobileMainMenuSystem.cs), [MobileInventorySystem.cs](file:///root/repo/tmod-mobile/Core/Screens/MobileInventorySystem.cs), [UniversalModUiSystem.cs](file:///root/repo/tmod-mobile/Core/ModUi/UniversalModUiSystem.cs) — hook registrations & mode checks — **HIGH confidence**
