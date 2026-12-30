# Domain Pitfalls: Zero-Alloc, GC Pressure, ARM64 & tModLoader/FNA

**Domain:** Client-side tModLoader 1.4.4.9+ mod targeting `.NET 10` (both official tModLoader & Android ARM64 via RALauncher) and `.NET 8` desktop  
**Researched:** 2026-12-30  
**Scope:** Hot-path audit of `Common/`, `Core/`, and `Domain/` for `tmod-mobile` v2.0

---

## Executive Audit Summary

The codebase is surprisingly clean in two areas where mods usually suffer: there is **almost zero LINQ** in `Common/`, `Core/`, and `Domain/`, and `HudAtlas.cs` / `HudAtlasMap.cs` already use `stackalloc` and pre-cached cooldown/stack strings. However, the audit found **high-impact per-frame allocations**, **unnecessary SpriteBatch state flushes**, **reflection in input/UI hooks**, **expensive per-frame `UIElement` tree walks**, and **subtle UI dimension caching / `.NET 10` ARM64 hazards** that directly matter on a `SM-A736B` running at high DPI (`2400×1080`).

> **Environment Note (updated 2026-12-30):** Local build & test with the installed `.NET 10` SDK (`/opt/dotnet`, wrapper `/usr/local/bin/dotnet`) is now allowed in this environment, and tModLoader is officially on `.NET 10`. Domain tests (`dotnet test`) can run locally in addition to GitHub Actions CI.

---

## Critical Pitfalls

### Pitfall 1: Per-Frame Heap Allocations in Draw / Update Hot Paths (GC Pause Spikes on ARM64)

**What goes wrong:** Even small allocations inside 60 FPS `Draw` or `Update` loops accumulate tens of KB/s of Gen0 garbage, triggering frequent GC pauses and thermal/battery overhead on Android ARM64.

**Verified instances in the codebase:**

1. **`UniversalModUiSystem.cs:352–371`** — Per-tick keyboard injection allocates `new List<Keys>(Main.keyState.GetPressedKeys())`, `keys.ToArray()`, `new List<Keys>(Main.oldKeyState.GetPressedKeys())`, and `oldKeys.ToArray()` whenever `shiftNow || altNow || ctrlNow || _injectEscapePulse` is true (plus `GetPressedKeys()` itself allocates a fresh `Keys[]` array on every call).
2. **`UniversalModUiSystem.cs:923 & 978–1028`** — `GetUiShortcutButtons()` allocates a `new List<(string, string, Rectangle, bool, Action)>(8)` and **multiple closure/delegate allocations** (`() => _shortcutBarCollapsed = ...`, `() => Main.hideUI = ...`, `() => _modRightClickActive = ...`, etc.) **every single frame** inside `DrawOverlayContent`.
3. **`UniversalModUiSystem.cs:1109`** — `GetMirrorBarButtons()` returns a freshly allocated `List<(string, Rectangle, Action)>` on every draw/hit-test when the IME mirror bar is visible.
4. **`NativeUiAdaptationSystem.cs:1201–1242`** — `ResolveSiblingOverlaps` allocates `new List<(UIElement, CalculatedStyle)>()`, `new bool[candidates.Count]`, `new List<int>()`, and `new HorizontalSlot[row.Count]` for **every container** visited on every layout pass.
5. **`MobileInventorySystem.cs:918, 948, 989, 1322–1334`** — `Draw()` calls `BuildEquipmentSlots(layout)`, `BuildTopTabs(layout)`, and `BuildActionButtons(layout)` every frame, allocating new `List<...>` and lambda `Action` delegates.
6. **`MobileMainMenuSystem.cs:415–488, 735, 805, 823, 902, 945, 969, 975, 1791, 1843`** — Per-frame string interpolations (`$"menu:select:play:{slot.Index}"`, `$"menu:settings:row:{i}"`, etc.) allocated inside draw & hit-test loops for every list row and button.
7. **`DiagnosticOverlaySystem.cs:134–161, 213, 239`** — When `ShowDiagnosticOverlay` is enabled, allocates `List<ActiveFinger>`, `HashSet<long>`, `List<string>` (raw & wrapped), `line.Split(' ')`, and interpolated telemetry strings every frame. If used as the v2.0 frame-time/GC telemetry overlay, **its own allocations will pollute the GC measurements it is trying to display.**
8. **`Core/Touch/TouchEngineSystem.cs:385, 392`** — Allocates `$"hud:{invHudCtrl}"` / `$"hud:{hudCtrl}"` strings on touch routing.
9. **`Core/Editor/TouchControlsEditorSystem.cs:1240, 1346, 1472, 1701, 1765, 1969, 2058, 2103, 2850, 2871–2872, 3178`** — Allocates fresh button/slider/grid lists (plus closures and interpolated labels like `$"Escala: {scaleVal:0.00}x"`) every frame while the editor is open.

**Why it matters:** On `.NET 10` Android ARM64, the mobile SoC's memory bandwidth and smaller caches make Gen0 allocations and GC scans much more noticeable as micro-stutter than on desktop x64.

**Prevention:**
- Replace per-frame `List<T>` builders in draw/hit-test paths with **reusable `static readonly` scratch buffers** (`.Clear()` before filling) or `struct`-based value arrays keyed by dirty flags.
- **Zero closures in `Draw`/`Update`:** replace `(Label, Rect, Action)` tuples with a `readonly struct` containing a small enum command ID (`ShortcutActionId`), dispatching via `switch` on tap.
- Use integer-indexed target IDs or pre-allocated string tables (matching `HudAtlas`'s existing cooldown/stack cache pattern) instead of `$"menu:select:play:{i}"`.
- In `DiagnosticOverlaySystem` / the v2.0 telemetry overlay, format numbers into a reusable `char[]` buffer (`TryFormat`) or `StringBuilder`, and **never** use `Split(' ')` or per-frame `HashSet<long>` when measuring GC/frame times.

**Detection:** Run a live 60-second idle/combat/inventory session with `GC.GetTotalAllocatedBytes(precise: false)` delta per second shown in the telemetry overlay (baseline target: near `0 B/frame` during steady-state gameplay HUD and menus).

---

### Pitfall 2: `SpriteBatch.End()` / `Begin()` State Thrashing

**What goes wrong:** Every `spriteBatch.End()` followed by `spriteBatch.Begin(...)` forces FNA3D to flush the vertex buffer and submit a separate draw batch to OpenGL ES / Vulkan on Android.

**Verified instances in the codebase:**
- `Core/HUD/MobileHudRenderer.cs:63, 100, 120, 127, 153, 164` — `BeginPointClamp` / `RestoreVanillaBatch` switches between `SamplerState.PointClamp` (with `CullNone`) and `Main.SamplerStateForCursor` (with `CullCounterClockwise`) **up to 3 times** across separate HUD draw entry points.
- `Core/Editor/TouchControlsEditorSystem.cs:2158–2167` — Flushes `End`/`Begin` for the editor overlay.
- `Core/ModUi/UniversalModUiSystem.cs:857–866` — Flushes `End`/`Begin` for the shortcut bar/mirror bar/overlay.
- `Core/Screens/MobileInventorySystem.cs:1301–1405` — Flushes `End`/`Begin` for the mobile inventory.
- `Core/Screens/MobileMainMenuSystem.cs:310–322` — Flushes `End`/`Begin` for the mobile main menu.
- `Core/ModUi/NativeUiAdaptationSystem.cs:875–896` — Calls `End`/`Begin` twice with `Main.SamplerStateForCursor`.
- `Core/Debug/DiagnosticOverlaySystem.cs:82–98` — Wraps `MobileMainMenuSystem.DrawMenuContent`, `TouchControlsEditorSystem.DrawEditorContent`, `UniversalModUiSystem.DrawOverlayContent`, and `DrawOverlay` in a single `PointClamp` batch during `DrawMenuPostfix` — which is the **right pattern**!

**Prevention:**
- When multiple `tmod-mobile` overlays draw sequentially in the same `GameInterfaceLayer` pass (or `DrawMenuPostfix`), share **one** `PointClamp` `SpriteBatch` session instead of each subsystem ending and re-beginning the batch.
- Keep `RestoreVanillaBatch` strictly paired with the outer boundary where control returns to vanilla Terraria, and guard against redundant `End`/`Begin` when `SamplerState` is already `PointClamp`.
- On `PC` / `Mouse` mode (`CurrentMode != InputMode.Touch`), short-circuit before calling `spriteBatch.End()` / `Begin(...)` so zero extra flushes occur on desktop.

**Detection:** Count `SpriteBatch.Begin` calls per frame inside the telemetry overlay; aim for ≤1 extra `PointClamp` pass for all `tmod-mobile` overlays combined.

---

### Pitfall 3: Unguarded ARM64 SIMD Intrinsics & Cross-Platform Failures

**What goes wrong:** `.NET 10` on Android ARM64 supports `AdvSimd` (`System.Runtime.Intrinsics.Arm.AdvSimd`), while desktop dev/CI machines are typically `x86_64` (`Sse`/`Avx`). Calling `AdvSimd.*` without checking `AdvSimd.IsSupported` throws `PlatformNotSupportedException` on x64 (and breaks desktop tModLoader).

**Current codebase status:** Zero `AdvSimd` or `System.Runtime.Intrinsics` usages exist yet in `Common/`, `Core/`, or `Domain/`. This is a greenfield opportunity for v2.0 — so set the guardrails before introducing any SIMD code.

**Prevention:**
- Prefer **`System.Numerics.Vector<T>`** or **`Vector2`/`Vector4`** first — `.NET 10`'s RyuJIT lowers these automatically to NEON on ARM64 and SSE/AVX on x64 with **zero** platform-specific branches.
- Only use `AdvSimd` when benchmarks prove a measurable gain over `Vector<T>` (e.g., batch hit-testing many rects or layout transforms), and **always** guard with `if (AdvSimd.IsSupported)` backed by an identical scalar/portable fallback tested on x64 via `dotnet test`.
- Never use `System.Runtime.Intrinsics.X86.*` without an `IsSupported` guard either.
- Keep `tmod-mobile.csproj` strictly `AnyCPU` / platform-agnostic IL so a single `.tmod` runs cleanly on both ARM64 Android and x64 desktop.

**Detection:** Every SIMD helper must have an xUnit test asserting identical output to the scalar path on the CI/dev host.

---

### Pitfall 4: Unmanaged SDL2 Callback Overhead & Delegate GC Hazards

**What goes wrong:**
1. Passing an unrooted lambda to `SDL.SDL_AddEventWatch` causes GC collection of the managed delegate and native segfaults / `CallbackOnCollectedDelegate`.
2. Calling `Marshal.PtrToStructure<SDL.SDL_Event>(sdlevent)` on **every** SDL event (including window, render, text, and audio events the mod ignores) pays full struct-marshaling copy overhead on the native event thread.

**Verified status in `Core/Touch/SdlTouchBridge.cs`:**
- **GOOD:** `_eventWatch` is rooted in a `static` field (`line 13`) and properly unregistered via `SDL.SDL_DelEventWatch` in `Shutdown()` (`line 97`).
- **PITFALL (`line 125`):** `SDL.SDL_Event e = Marshal.PtrToStructure<SDL.SDL_Event>(sdlevent);` runs unconditionally before checking `e.type`. On mobile with high-rate touch/gyro/controller events, this copies the full ~56-byte `SDL_Event` union every time.

**Prevention:**
- Read the 4-byte `SDL_EventType` first via `Marshal.ReadInt32(sdlevent)` (or `unsafe` `*(SDL.SDL_EventType*)sdlevent`) and return `0` immediately for irrelevant event types before reading/copying the event payload.
- Keep the callback allocation-free and strictly lock-free (enqueue value-type `RawTouchEvent`/`RawPointerEvent` structs; never touch `Main`, `SpriteBatch`, or `Texture2D`).
- Keep `static SDL.SDL_EventFilter? _eventWatch` rooted for the entire lifetime between `Initialize()` and `Shutdown()`.

---

### Pitfall 5: Stale Bounds & Missed Invalidations When Caching UI Dimensions / Trees

**What goes wrong:** Caching `UIElement` dimensions, `MeasureString` results, or recursive layout bounds without the right invalidation key causes invisible clipping, stale hitboxes, or `UIAchievementsMenu`-style overflows when:
1. Screen resolution or orientation changes (`Main.screenWidth`, `Main.screenHeight`, `PlayerInput.RealScreenWidth/Height`, camera cutout side flip).
2. `Main.UIScale`, `Main.GameZoomTarget`, or `MobileConfig` scale/opacity/safe-area margins change.
3. A vanilla or third-party mod UI **replaces children in-place** (same `CountChildren` total, different element instances!).
4. A child element's `Width`/`Height`/`Left`/`Top` mutates dynamically (e.g., expanding panel, filter toggle, search text changing width).
5. `UIText` / `UITextPanel` text content or localization language changes.
6. The `UIState` instance is swapped while `Main.menuMode` stays the same.

**Verified instances in the codebase:**
- **`Core/ModUi/NativeUiAdaptationSystem.cs:1015–1017`** — Calls `CountChildren(backup.RootContainer)` recursively on **every frame** to detect changes. This has **both** problems: it burns CPU walking the tree every frame when nothing changed, AND it misses in-place child replacement (remove 1 + add 1 = same count) and property mutations.
- **`Core/ModUi/NativeUiAdaptationSystem.cs:677–694`** — `FitOverflowingTextPanels` uses `FieldInfo.GetValue` / `FieldInfo.SetValue` (boxing `float` and `Vector2`!) while recursively walking `root.Children`.
- **`Core/ModUi/NativeUiAdaptationSystem.cs:1005–1021`** — `EnsureStateAdaptedAndSized` only checks `dimsMismatch`, `layoutChanged`, and `childCountChanged` — it does not key a `SafeArea` / `Viewport` / `UIScale` generation stamp.

**Prevention:**
- Define a single `readonly record struct LayoutCacheKey` containing:
  - `ScreenWidth`, `ScreenHeight`, `SafeArea` (quantized or exact `RectF`), `UiScale`, `ResponsiveScale`, `CutoutSide`
  - `StateReference` (via `WeakReference<UIState>` or reference equality — never hold strong references to closed mod `UIState`s, which leaks memory!)
  - `LayoutRevision` (monotonically incremented on `OnScreenSizeChanged`, `MobileConfig.OnChanged`, `InputMode` switch, or `UIState` transition)
- For dynamic mod UIs where count isn't enough, throttle deep structural checks (e.g., re-verify every N ticks or immediately after `Recalculate` / mouse-up / click events) instead of running `CountChildren` + `ResolveSiblingOverlaps` on every frame.
- Cache `FontAssets.MouseText.Value.MeasureString(...)` in a bounded LRU/dictionary keyed by `(string Text, float Scale)` (or per-entry cached `(string LastText, Vector2 RawSize)` struct), clearing on font/language reload. **Always measure raw unscaled size** so changing `UIScale` or responsive scale only multiplies a cached `Vector2` instead of re-measuring glyphs.

**Detection:** Add xUnit tests covering resize, orientation flip (`Left` ↔ `Right` cutout), `UIScale` change, and in-place child swap for any new cache layer.

---

## Moderate Pitfalls

### Pitfall 6: Reflection & Boxing in Input / UI Hooks

**Verified instances:**
- **`Core/HUD/HudRuntimeBridge.cs:1622–1625`** — `FieldInfo.SetValue(null, wanted)` and `PropertyInfo.SetValue(null, wanted)` box a `bool` on every invocation. Replace with cached `Action<bool>` delegates (`Delegate.CreateDelegate`) or direct `Main.SmartCursorWanted_Mouse` access if public in `.NET 10` tModLoader.
- **`Core/ModUi/NativeUiAdaptationSystem.cs:680–688, 1645, 1668–1669`** — `GetValue`/`SetValue` box `float`, `Vector2`, and `Matrix` structs. Replace with compiled delegates (`DynamicMethod` / `Expression` / `CreateDelegate` once at `Load()`).
- **`Core/Screens/MobileMainMenuSystem.cs:1597–1614, 2117–2118`** — Calls `typeof(Main).GetField(...)` / `GetProperty(...)` inside helper methods instead of caching statically at `Load()`.
- **`Core/ModUi/NativeUiAdaptationSystem.cs:718–757`** — `DrawFittedConfigLabel` (called via IL hook on **every config row drawn**) runs `BooleanElementType?.IsInstanceOfType(element)` and walks `uiEl.Children` + calls `ChatManager.GetStringSize` every frame.

**Prevention:** Cache `FieldInfo`/`MethodInfo` once in `Load()`, convert hot-path static/instance getters & setters to typed delegates (`Func<..., T>`, `Action<..., T>`), and avoid `IsInstanceOfType` in draw loops where `type.IsAssignableFrom` or exact `ReferenceEquals(element.GetType(), ...)` suffices.

---

### Pitfall 7: Heavy Per-Frame `MeasureString` Calls

Over **35 call sites** invoke `font.MeasureString(...)` inside draw loops across `MobileHudRenderer.cs`, `MobileInventorySystem.cs`, `TouchControlsEditorSystem.cs`, `UniversalModUiSystem.cs`, `MobileMainMenuSystem.cs`, `NativeUiAdaptationSystem.cs`, and `DiagnosticOverlaySystem.cs`. Most notably:
- `TouchControlsEditorSystem.cs:2826` — Calls `font.MeasureString(display + "…")` in a `while` loop, allocating a new concatenated string on every iteration of truncation!
- `MobileMainMenuSystem.cs:2036` — Same pattern when wrapping text.
- `MobileInventorySystem.cs:1489` — Calls `WrapTextByWords(title, ..., s => font.MeasureString(s).X * textScale)` with a lambda every frame.

**Prevention:** Cache measured raw `Vector2` and truncated display strings per button/label using `(string Source, float MaxWidth)` or invalidate only when the source text or `MaxWidth` changes.

---

### Pitfall 8: Struct Copying Overhead & Defensive Copies

Large mutable or non-`readonly` structs passed by value or accessed through `readonly` fields cause silent defensive copies in .NET (`ldobj`/`cpobj`), especially noticeable on ARM64 register allocation.

**Prevention:**
- Mark pure data structs (`RectF`, `PointF`, `RawTouchEvent`, `RawPointerEvent`, `NineSlicePatch`, `HorizontalSlot`, `LayoutCacheKey`) as `readonly struct`.
- Pass structs larger than 16 bytes by `in` (`in RectF`, `in ViewportSnapshot`) on internal hot-path helpers.
- Avoid putting mutable structs inside `readonly` fields when calling instance methods on them.

---

### Pitfall 9: Mobile × PC Overhead & `.NET 10` ARM64 Thermal / Battery Behavior

- Running touch arbitration, UI adaptation checks, or `SpriteBatch` switches when `CurrentMode == InputMode.MouseKeyboard` wastes CPU/GPU on desktop PCs.
- Keep an **early-exit fast path** at the top of every `PostUpdateInput`, `ModifyInterfaceLayers` draw callback, and `UserInterface` hook when `!config.Enabled || CurrentMode != InputMode.Touch` (except the minimal listener needed to auto-switch back to `Touch` on the first real touch event).
- On `.NET 10` Android ARM64, sustained 60 FPS polling of heavy UI trees triggers CPU throttling on mid-range SoCs (Snapdragon 778G in `SM-A736B`). Eliminate idle tree walks and redundant `Recalculate()` calls first — they yield bigger thermal wins than micro-optimizing math.

---

## Minor Pitfalls

- **`NativeUiAdaptationSystem.cs:271, 455`**: One-shot resolution/IL setup allocations are fine (not per-frame), do not over-optimize them.
- **`MobileInventorySystem.cs:2074–2077`**: `FormatCoins` allocates strings/list — cache last formatted `(long balance)` string instead of recomputing every frame in shops.
- **Hard-coded `new` inside `Draw`**: `DiagnosticOverlaySystem.cs:261` (`string nextChunk = chunk + ch; chunk = ch.ToString();`) creates quadratic allocations when hard-breaking long tokens; replace with a `Span<char>` or index slicing.

---

## Phase-Specific Warnings

| Phase / Workstream | Likely Pitfall | Mitigation |
|--------------------|---------------|------------|
| **Modal Containment (`UIAchievementsMenu`, `NativeUiAdaptationSystem`)** | Re-introducing per-frame `ResolveSiblingOverlaps` or `Recalculate()` loops | Cache by `LayoutCacheKey`; throttle structural checks; keep `WeakReference<UIState>` |
| **UI Polish Pass (HUD, Inventory, Menus, Editor)** | Adding new `$"..."` labels, closures, or `MeasureString` truncation loops inside `Draw` | Use `readonly struct` command IDs, cached raw text sizes, and shared `PointClamp` `SpriteBatch` |
| **Zero-Alloc & Caching Pass** | Stale bounds after resize, orientation flip, `UIScale` change, or mod child swap | Test every cache invalidation path explicitly with `dotnet test` (local `.NET 10` + CI) |
| **ARM64 Optimization Pass (`.NET 10`)** | Unguarded `AdvSimd` crashing on desktop x64 | Prefer `Vector<T>` / `Vector2`; guard any `AdvSimd` with `IsSupported` + scalar fallback |
| **Telemetry Overlay** | Overlay allocating strings/lists every frame and corrupting its own GC readings | Zero-alloc `TryFormat` into pre-allocated `char[]` buffer; zero `Split`/LINQ/`HashSet` |
| **Mobile × PC Separation** | Running touch/adaptation hooks when on PC Mouse/KB mode | Single early-exit guard at top of every hook and `GameInterfaceLayer` draw lambda |

---

## Sources

- Direct static audit of `/root/repo/tmod-mobile/Common/`, `/root/repo/tmod-mobile/Core/`, and `/root/repo/tmod-mobile/Domain/` (HIGH confidence — verified line-by-line)
- `/root/repo/tmod-mobile/.planning/PROJECT.md` (device runtime facts: `SM-A736B`, `2400×1080`, `.NET 10` ARM64, RALauncher, SDL v2.32.10) — HIGH confidence
- `.NET 10` / `System.Runtime.Intrinsics` / `SpriteBatch` / `SDL_AddEventWatch` documented runtime behavior — HIGH confidence
