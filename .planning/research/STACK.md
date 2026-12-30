# Stack Research

**Domain:** Client-side tModLoader 1.4.4.9+ Terraria Mobile UI clone & universal touchscreen mod (desktop + Android ARM64 via RALauncher)
**Researched:** 2026-12-24 (updated 2026-12-30 for **v2.0 ARM64, Mobile×PC & UI Polish**)
**Confidence:** HIGH (local `.NET 10.0.405` SDK, RALauncher runtime versions, and actual codebase hot paths verified directly on repo & SM-A736B; `.NET 10` ARM64 JIT/GC features verified against official Microsoft docs/announcements)

---

## v2.0 Update: Build Environment & .NET 10 Runtime Reality

1. **Local `.NET 10` builds & tests are now enabled:** The installed `.NET 10 LTS` SDK (`10.0.405`, runtime `10.0.16`, `linux-arm64`) at `/opt/dotnet` (wrapper `/usr/local/bin/dotnet`) is **authorized** for local `dotnet build` and `dotnet test` of `tests/tModMobile.Domain.Tests/` and pure C# validation. GitHub Actions (`ubuntu-latest`) remains available for reproducible `.tmod` packaging and CI checks.
2. **tModLoader officially runs on `.NET 10`:** Runtime execution on both RALauncher (Android ARM64, `.NET 10.0.4`) and current tModLoader builds is now `.NET 10`.
   - **Current repo TFM note:** `tmod-mobile.csproj` and `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` still declare `<TargetFramework>net8.0</TargetFramework>`, and `.github/workflows/build.yml` currently pins `TML_VERSION: v2026.10.3.1` with `dotnet-version: '8.0.x'`.
   - **What this means in practice:** Any `AnyCPU` `net8.0` IL automatically receives all **.NET 10 RyuJIT & GC ARM64 improvements** at runtime on `.NET 10` without breaking older desktop hosts. Do **not** switch `<TargetFramework>` to `net10.0` until the pinned CI tModLoader release and desktop target also run on `.NET 10` (or multi-target if you need compile-time-only `.NET 10` APIs such as `TensorPrimitives` / newer `SearchValues` overloads). Guard any runtime-only features cleanly so both `.NET 8` desktop and `.NET 10` ARM64 stay green.

---

## Recommended Core Stack (v0.5 Baseline + v2.0 Additions)

| Technology | Version | Purpose | Why Recommended |
|------------|---------|---------|-----------------|
| **tModLoader** | `1.4.4.9+2026.10.3.1` (Stable, GoG mode) | Target modding platform & API surface | Verified on SM-A736B (RALauncher) and CI headless build. |
| **.NET Runtime / SDK** | Local SDK `10.0.405` (runtime `10.0.16`, `linux-arm64`); RALauncher `.NET 10.0.4` ARM64; repo TFM `net8.0` (`AnyCPU`) | Compilation, local xUnit testing, and ARM64 execution | tModLoader officially runs on `.NET 10`; `net8.0` IL runs forward-compatibly on `.NET 10` with full RyuJIT ARM64 optimizations while staying safe for any `.NET 8` desktop install. |
| **FNA + SDL2 (bundled)** | `SDL v2.32.10`, `FNA3D v25.11.0`, `FAudio v25.12.0` | Multi-touch (`SDL_FINGER*`), virtual keyboard (`SDL_StartTextInput`), `SpriteBatch` rendering | Native multi-touch forwarding (`sdl2->native-touch`) verified on RALauncher. |
| **MonoMod (`RuntimeDetour` & `Cil`)** | Bundled with tModLoader (`On_*` / `IL_*`) | Intercepting vanilla UI/input/render methods | `IL_*` preserves third-party mod compatibility better than full `On_*` replacements. |
| **xUnit (companion test project)** | `Microsoft.NET.Test.Sdk` `18.13.0`, `xunit` `2.9.3`, `xunit.runner.visualstudio` `4.0.2` | Fast local + CI unit tests of `Domain/` | Runs in seconds locally via `dotnet test` (note: wrapper exports `VSTestCLIRunSettings="RunConfiguration.DotNetHostPath=/opt/dotnet/dotnet"`). |
| **System.Text.Json** | Built-in BCL | Touch layout profile persistence | Zero extra DLL inside `.tmod`. |
| **GitHub Actions + Local `dotnet`** | `ubuntu-latest` + `/opt/dotnet` | Dual build/test loop | Iterate fast locally with `dotnet test` / `dotnet build`; use CI for reproducible release `.tmod` artifacts when needed. |

---

## v2.0 ARM64 (.NET 10) Performance & Optimization Stack

### What Actually Moves the Needle vs Placebo in a tModLoader Client Mod

Be honest about workload shape: a UI/touch mod spends its time on **allocations/GC, `DynamicSpriteFont.MeasureString`, reflection, redundant per-frame layout/overlap recomputation, and `SpriteBatch` draw calls** — **not** giant matrix multiplications. Apply optimizations in this strict ROI order:

#### Tier 1 — High ROI (Build These First)

| Area | API / Technique | Why It Matters on SM-A736B (ARM64) | Concrete Repo Hotspots Verified |
|------|-----------------|------------------------------------|---------------------------------|
| **Zero-alloc hot paths** | Reusable static scratch `List<T>` / `HashSet<T>`, `struct` DTOs, `Span<T>` / `stackalloc`, avoid LINQ/closures/string interpolation inside `Draw`/`PostUpdateInput` | Eliminates Gen0 churn that triggers GC pauses on mid-range ARM64 cores (Snapdragon 778G, big.LITTLE). On `.NET 10`, **precise ARM64 write barriers** (8–20%+ pause reduction) and **JIT escape analysis stack allocation of small arrays** help further, but only if objects don't escape into lists/fields. | `DiagnosticOverlaySystem.cs:134-161` (`new List`, `new HashSet`, `line.Split(' ')`, string concat per frame); `UniversalModUiSystem.cs:352,365,831,978,1109`; `HudRuntimeBridge.cs:1400`; `TouchControlsEditorSystem.cs:1240,1346,1472,1701,1765,1969,2058,2103`. |
| **Text measurement & layout caching** | Dictionary/ring cache keyed by `(text, scale)` or `(fontVersion, text)` + dirty-flag caching of `HudLayout` / sibling overlap resolution | `DynamicSpriteFont.MeasureString` iterates every glyph every frame. Caching eliminates thousands of glyph lookups and stops modal/HUD layout trees from recomputing every tick. | `MobileHudRenderer.cs:184,254,269,476,554,590,1131,1142,1322,1364`; `TouchControlsEditorSystem.cs:2805,2826,2829,3120`; `DiagnosticOverlaySystem.cs:168,214,229,240,252,263`; `UniversalModUiSystem.cs:925,1122`. |
| **Cache reflection lookups** | `Dictionary<Type, MethodInfo?>` (or `ConditionalWeakTable`) instead of per-call `GetMethod` | `Type.GetMethod` allocates parameter arrays (`new[] { typeof(int), typeof(int) }`) and walks metadata on every call. | `HudRuntimeBridge.cs:1788` (`modTile.GetType().GetMethod("RightClick", ...)`). |
| **Zero-overhead PC mode** | Hard early-return gate when `!config.Enabled \|\| CurrentMode == InputMode.MouseKeyboard` (before allocating buffers, querying SDL extras, resolving layouts, or drawing) | Guarantees PC/Mouse+KB users pay ~0 CPU and 0 bytes/frame outside listening for a touch event to trigger auto-switch. | `TouchEngineSystem.PostUpdateInput`, `MobileHudSystem.ModifyInterfaceLayers`, `DiagnosticOverlaySystem.DrawMenuPostfix`. |
| **.NET 10 JIT / GC defaults** | Release builds, Dynamic/Tiered PGO (on by default), GC DATAS (on by default in .NET 10) | Automatic wins on RALauncher `.NET 10.0.4` ARM64: better inlining, devirtualization, ARM64 precise write barrier, and smaller dynamic heap footprint on memory-constrained phones (~7.2 GB RAM shared with Android). | Enabled automatically at runtime — no extra code or packages needed. |

#### Tier 2 — Targeted / Conditional ROI (Use Only on Measurable Loops)

| API / Feature | Available In | Safe Guard Pattern | Where It Fits (and Where It Doesn't) |
|---------------|--------------|--------------------|--------------------------------------|
| **`Vector<T>`** (preferred) | `System.Numerics` (`net8.0` & `net10.0`) | `if (Vector.IsHardwareAccelerated && count >= Vector<float>.Count)` | Maps to 128-bit NEON on ARM64 today and scales automatically to SVE/SVE2 on future ARMv9 chips. Good for batch hit-testing/overlap sweeps over ≥8–16 controls/slots (SoA arrays of `float[]`). **Skip** for 1–4 control checks. |
| **`Vector128<T>`** | `System.Runtime.Intrinsics` (`net8.0` & `net10.0`) | `if (Vector128.IsHardwareAccelerated)` | Best for fixed 4-float math (e.g., packing `RectF(x, y, w, h)` or RGBA color tint math into one 128-bit register). Keep a clean scalar fallback path. |
| **`AdvSimd` (ARM64 NEON)** | `System.Runtime.Intrinsics.Arm` (`net8.0` & `net10.0`) | `if (AdvSimd.IsSupported)` | **Only** use when a specific NEON instruction cannot be expressed via `Vector<T>`/`Vector128<T>` (e.g., horizontal min/max/pairwise reductions in a hot benchmarked loop). Otherwise prefer portable `Vector<T>`/`Vector128<T>`. |
| **`SearchValues<char>` / `SearchValues<string>`** | `System.Buffers` (`net8.0` has `<char>`; `net9.0+`/`net10.0` adds `<string>`) | `SearchValues<char>` works on `net8.0` TFM; `<string>` requires `net9.0+` TFM or `#if NET9_0_OR_GREATER` | Vectorized lookup for repeated prefix/delimiter/filter scanning (e.g., icon search, word-wrap delimiter lookup, layer name filtering). On `net8.0` TFM, stick to `SearchValues<char>` + `ReadOnlySpan<char>.StartsWith("inv:", StringComparison.Ordinal)`. |
| **Branchless / low-branch math** | `Math.Clamp`, `MathF.FusedMultiplyAdd` (on ARM64 `fmadd`), ternary/conditional select | Standard BCL (`net8.0`+) | Joystick deadzone/response curves, coordinate mapping, and `RectF` clamping in `Domain/Input/` and `Domain/Hud/`. Keep it readable — RyuJIT already emits `csel`/`fcsel`/`fmin`/`fmax` on ARM64 for simple clamps. |
| **Memory locality (SoA + `readonly struct`)** | Pure C# | Use `readonly struct` + contiguous arrays for layout slot sweeps | Keeps `HudLayout`, `RectF`, and overlap solver working sets inside L1 data cache (32–64 KB on ARM64 Cortex-A78/A55). Avoid arrays of heap-allocated classes in tight layout passes. |

#### Tier 3 — Placebo / Avoid

| Avoid | Why | Use Instead |
|-------|-----|-------------|
| **Hand-rolled `AdvSimd` for single-stick or 10-slot hotbar math** | Overhead of packing/unpacking lanes exceeds scalar math; hurts maintainability and invites bugs. | Clean scalar `Math.Clamp` / `float` math (JIT optimizes to NEON scalar `fmadd`/`fcsel`). |
| **Calling `GC.Collect()` to "free RAM"** | Causes huge frame spikes on Android big.LITTLE cores. | Eliminate per-frame allocations so Gen0 stays tiny and rare. |
| **Manual `unsafe` pinning / cache-line padding on UI classes** | ARM64 handles unaligned vector reads well; unnecessary complexity and safety risk in a mod. | `Span<T>`, `readonly struct`, and contiguous arrays. |
| **Unprotected Android JNI P/Invoke for `PowerManager.getCurrentThermalStatus()`** | Fragile inside RALauncher's managed host; crashes or fails if JVM activity handle isn't exposed as expected. | **Frame-budget EMA throttling** (pure cross-platform BCL, see below). Treat JNI thermal queries as strictly optional and never required. |
| **Checking `ProcessArchitecture == Arm64` to mean "Mobile"** | Breaks on Apple Silicon Macs and Windows-on-ARM laptops with mouse/keyboard. | Gate mobile behavior on `InputMode.Touch` (plus `OperatingSystem.IsAndroid()` only for Android-specific defaults/diagnostics). |

---

## Thermal / Battery Throttling & Frame-Budget Awareness

In a pure C# tModLoader mod hosted by RALauncher, you do **not** control the Android swapchain (`libswappy` / `PowerManager` are owned by RALauncher/Android). The reliable, cross-platform, zero-P/Invoke strategy is **frame-budget awareness**:

1. **Track smoothed frame time (EMA)** using `Stopwatch.GetTimestamp()` / `Stopwatch.GetElapsedTime(...)`:
   - 60 FPS budget = `16.67 ms`
   - Sustained frame time `> 20 ms` (or heavy GC pause spike detected) → **Throttled/Constrained tier**
   - Sustained frame time `> 28 ms` → **Severe/Battery-Save tier**
   - Use hysteresis (e.g., require 2–3 seconds below `15 ms` before stepping back up) to prevent oscillation.
2. **Degrade only mod-owned non-essential work** (never break gameplay input responsiveness):
   - Throttle telemetry overlay text/GC sampling (`1–2 Hz` instead of every frame).
   - Skip secondary decorative HUD animations / glow pulses / preview dots while constrained.
   - Defer non-urgent UI adaptation rescans (`NativeUiAdaptationSystem`) to every Nth tick when no `UIState` or viewport change occurred.
   - Never lower touch polling frequency — input stays 1:1 every tick.
3. **Optional Android signal:** Expose `OperatingSystem.IsAndroid()` in telemetry/config defaults only; do **not** add brittle JNI bindings unless verified against RALauncher's Java bridge.

---

## Lightweight Frame-Time & GC Telemetry APIs (.NET 8/10 BCL)

Zero external packages, safe on both `.NET 8` desktop and `.NET 10.0.4` Android ARM64, negligible overhead when disabled (single `bool` branch):

| API | Allocation | Recommended Cadence | What It Measures |
|-----|------------|---------------------|------------------|
| `Stopwatch.GetTimestamp()` + `Stopwatch.GetElapsedTime(long start, long end)` | `0 B` | Every frame (start/end of mod tick & draw) | High-resolution frame time & per-system cost (ms) without allocating a `Stopwatch` instance. |
| `GC.GetAllocatedBytesForCurrentThread()` | `0 B` | Every frame (delta) | Exact managed bytes allocated by the mod/thread per frame — the #1 signal for verifying zero-alloc refactors on SM-A736B. |
| `GC.CollectionCount(0)` / `(1)` / `(2)` | `0 B` | Every frame (delta) | Detects Gen0/Gen1/Gen2 GC collections correlating with hitches. |
| `GC.GetTotalMemory(false)` | `0 B` | `1–2 Hz` | Managed heap size trend (MB) without forcing GC. |
| `GC.GetGCMemoryInfo()` | `0 B` (struct) | `1 Hz` | `PauseTimePercentage`, `HeapSizeBytes`, `HighMemoryLoadThresholdBytes`, `MemoryLoadBytes` (also shows memory pressure on Android). |
| `RuntimeInformation.ProcessArchitecture` | `0 B` | Once at load | Tag overlay with `Arm64` / `X64`. |
| `OperatingSystem.IsAndroid()` | `0 B` | Once at load | Tag overlay & pick safe Android defaults. |
| `Environment.Version` / `RuntimeInformation.FrameworkDescription` | `0 B` | Once at load | Verify `.NET 10.0.x` vs `.NET 8.0.x` live in screenshot/overlay. |

**Telemetry formatting tip:** Pre-allocate a fixed `char[]` buffer or reuse a single `StringBuilder` updated at **4 Hz** (not 60 Hz) so the diagnostic overlay itself doesn't pollute `GC.GetAllocatedBytesForCurrentThread()`!

---

## Platform Detection & Mobile × PC Separation

```csharp
// Once at Load() — never assume Arm64 == Android (Apple Silicon / Windows ARM exist)
public static readonly bool IsAndroid = OperatingSystem.IsAndroid();
public static readonly bool IsArm64 = RuntimeInformation.ProcessArchitecture == Architecture.Arm64;
public static readonly bool HasPortableSimd = Vector.IsHardwareAccelerated;
public static readonly bool HasVector128 = Vector128.IsHardwareAccelerated;
```

- **PC / Mouse+KB path:** When `InputMode == InputMode.MouseKeyboard`, `TouchEngineSystem`, `MobileHudSystem`, and `UniversalModUiSystem` skip layout rebuilds, font measurements, and draw passes on the very first line. Only the minimal pointer/touch mode switch listener remains active.
- **Instant mode switch:** Preserved via existing `InputModeManager` (`Auto` / `Touch` / `MouseKeyboard`). Switching clears active fingers/claims once via `CancelContext()` and triggers zero leftover HUD artifacts.
- **DPI / `renderscale` consistency:** Keep `NativeUiScaleMath` as the single source of truth shared across `TouchEngineSystem`, `MobileHudRenderer`, `NativeUiAdaptationSystem`, and `DiagnosticOverlaySystem`.

---

## Compatibility Matrix (.NET 8 TFM vs .NET 10 Runtime)

| Environment | SDK / Runtime | Compiled TFM | Status & Notes |
|-------------|---------------|--------------|----------------|
| **Local dev (`SM-A736B` proot)** | SDK `10.0.405` / Runtime `10.0.16` (`linux-arm64`) | `net8.0` (current) | ✅ Allowed & fast for `dotnet test` / `dotnet build`. Uses `VSTestCLIRunSettings="RunConfiguration.DotNetHostPath=/opt/dotnet/dotnet"`. |
| **RALauncher (`SM-A736B`)** | `.NET 10.0.4` Android ARM64 | `net8.0` IL running on `.NET 10` | ✅ Automatically gets `.NET 10` RyuJIT ARM64 optimizations, precise write barriers, escape analysis, and DATAS. |
| **GitHub Actions CI** | `ubuntu-latest`, `setup-dotnet@v4` (`8.0.x`), `tModLoader v2026.10.3.1` | `net8.0` | ✅ Current reproducible `.tmod` artifact pipeline. Upgrade CI `dotnet-version` to `10.0.x` when bumping `TML_VERSION` to a `.NET 10`-native release. |
| **Desktop PC (Windows/Linux/macOS)** | `.NET 8` or `.NET 10` | `net8.0` (`AnyCPU`) | ✅ Full backward/forward compatibility; scalar fallbacks protect non-ARM64/non-SIMD paths. |

---

## What NOT to Do in v2.0

| Avoid | Why | Use Instead |
|-------|-----|-------------|
| Hard-switching `tmod-mobile.csproj` to `net10.0` before CI `TML_VERSION` matches | Breaks `.github/workflows/build.yml` (`8.0.x` + `v2026.10.3.1`) and older `.NET 8` desktop installs. | Stay on `net8.0` IL (gets `.NET 10` runtime wins on RAL) or multi-target only if a compile-time `.NET 10` API is truly required. |
| Adding NuGet benchmarking/profiling packages into `tmod-mobile.csproj` | Inflates `.tmod`, risks conflicts on Android ARM64. | Built-in BCL (`Stopwatch.GetTimestamp`, `GC.GetAllocatedBytesForCurrentThread`, `GC.GetGCMemoryInfo`). |
| Formatting telemetry strings every frame | Adds fake GC pressure inside the very tool measuring GC pressure. | Reuse a `StringBuilder`/`char[]` refreshed at `2–4 Hz`. |
| Using `System.Linq` in `PostUpdateInput` or `Draw` | Hidden enumerator/closure allocations per tick. | Simple `for` / `foreach` over arrays or pooled `List<T>`. |

---

## Sources

- Local environment verification (`dotnet --info` -> SDK `10.0.405`, runtime `10.0.16`, `linux-arm64`; `ENVIRONMENT.md`) — **HIGH confidence**
- Repo static inspection (`tmod-mobile.csproj`, `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj`, `.github/workflows/build.yml`, `Core/Debug/DiagnosticOverlaySystem.cs`, `Core/HUD/MobileHudRenderer.cs`, `Core/HUD/HudRuntimeBridge.cs`, `Core/Touch/TouchEngineSystem.cs`, `Core/ModUi/NativeUiAdaptationSystem.cs`, `Core/Editor/TouchControlsEditorSystem.cs`, `Core/ModUi/UniversalModUiSystem.cs`) — **HIGH confidence**
- [What's new in .NET 10 runtime / ARM64 optimizations (Microsoft Learn)](https://learn.microsoft.com/) — ARM64 precise write barrier (8–20%+ GC pause improvement), stack allocation of small arrays via JIT escape analysis, `Vector<T>` / `Vector128<T>` / SVE direction, Dynamic PGO & DATAS — **HIGH confidence**
- [Android Thermal Status & ADPF (`PowerManager.getCurrentThermalStatus`, `getThermalHeadroom`)](https://developer.android.com/games/optimize/adpf) — context for why cross-platform frame-budget EMA is preferred over fragile JNI calls inside a `.tmod` host — **HIGH confidence**
- [tModLoader 1.4.4 Docs & Releases](https://github.com/tModLoader/tModLoader/releases) — `v2026.10.3.1` & SDL2/FNA API surface — **HIGH confidence**

---
*Stack research for: tmod-mobile v2.0 (ARM64, Mobile×PC & UI Polish)*
*Updated: 2026-12-30*
