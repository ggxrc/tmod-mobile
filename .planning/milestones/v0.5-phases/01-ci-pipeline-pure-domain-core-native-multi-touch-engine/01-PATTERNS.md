# Phase 01: CI Pipeline, Pure Domain Core & Native Multi-Touch Engine - Pattern Map

**Mapped:** 2026-12-24
**Files analyzed:** 23 (2 modified, 4 deleted, 17 created — plus 5 xUnit files grouped below)
**Analogs found:** 10 / 23 (greenfield domain, SDL2 bridge, CI, and test suite have no repo analogs yet)

> **Note on greenfield repo state:** The existing `0.1.0` repository contains only 8 tracked code/config files (`build.txt`, `tmod-mobile.csproj`, `tModMobile.cs`, `Common/Config/MobileConfig.cs`, `Core/Touch/TouchInputSystem.cs`, `Core/HUD/MobileHudState.cs`, `Core/HUD/MobileHudSystem.cs`, `Core/UI/ModdedUiAdapter.cs`). Of those, `MobileHudState.cs`, `MobileHudSystem.cs`, and `ModdedUiAdapter.cs` are scheduled for deletion (`D-05`, `D-06`), and `TouchInputSystem.cs` is replaced by the new `Core/Touch/` bridge stack. All analogs listed below are git-tracked source files verified via `git ls-files`.

## File Classification

| New/Modified/Deleted File | Role | Data Flow | Closest Analog | Match Quality |
|---------------------------|------|-----------|----------------|---------------|
| `build.txt` *(modify)* | config | static metadata | `build.txt` | exact |
| `Common/Config/MobileConfig.cs` *(modify)* | config | CRUD (tML JSON config) | `Common/Config/MobileConfig.cs` | exact |
| `Core/HUD/MobileHudState.cs` *(delete)* | component | UI render | — (D-05 deletion) | n/a |
| `Core/HUD/MobileHudSystem.cs` *(delete)* | service | event-driven | — (D-05 deletion) | n/a |
| `Core/UI/ModdedUiAdapter.cs` *(delete)* | middleware | transform | — (D-06 deletion) | n/a |
| `Core/Touch/TouchInputSystem.cs` *(delete/replace)* | service | event-driven | `Core/Touch/TouchInputSystem.cs` | exact |
| `.github/workflows/build.yml` *(new)* | config | batch (CI pipeline) | — (no workflows yet) | none |
| `Domain/Input/RawTouchEvent.cs` *(new)* | model | value-type struct | — (no `Domain/` yet) | none |
| `Domain/Input/InputIntent.cs` *(new)* | model | value-type struct | — (no `Domain/` yet) | none |
| `Domain/Input/CoordinateMapper.cs` *(new)* | utility | transform | — (no `Domain/` yet) | none |
| `Domain/Input/FingerRouter.cs` *(new)* | service | event-driven (state machine) | — (no `Domain/` yet) | none |
| `Domain/Input/GestureRecognizer.cs` *(new)* | service | event-driven (state machine) | `Core/Touch/TouchInputSystem.cs` | role-match (gesture math only) |
| `Domain/Input/JoystickKinematics.cs` *(new)* | utility | transform | — (no `Domain/` yet) | none |
| `Domain/Input/InputModePolicy.cs` *(new)* | service | event-driven (state machine) | — (no `Domain/` yet) | none |
| `Core/Touch/SdlTouchBridge.cs` *(new)* | service | event-driven (native queue) | — (no SDL2 bridge yet) | none |
| `Core/Touch/PointerFallbackSource.cs` *(new)* | service | polling (request-response) | `Core/Touch/TouchInputSystem.cs` | role-match |
| `Core/Touch/InputModeManager.cs` *(new)* | service | event-driven | — | none |
| `Core/Touch/TouchEngineSystem.cs` *(new)* | service (`ModSystem`) | event-driven | `Core/Touch/TouchInputSystem.cs` | exact |
| `Core/Input/InputInjector.cs` *(new)* | service | request-response (state write) | `Core/Touch/TouchInputSystem.cs` | role-match |
| `Core/Input/MobileControlPlayer.cs` *(new)* | controller (`ModPlayer`) | event-driven | `Core/Touch/TouchInputSystem.cs` | role-match (`ModContent.GetInstance` guard) |
| `Core/Debug/DiagnosticOverlaySystem.cs` *(new)* | component (`ModSystem`) | event-driven (UI render) | `Core/HUD/MobileHudSystem.cs` | exact (`ModSystem` + `ModifyInterfaceLayers`) |
| `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` *(new)* | config | build | `tmod-mobile.csproj` | role-match |
| `tests/tModMobile.Domain.Tests/*Tests.cs` *(5 new files)* | test | batch (xUnit) | — (no tests yet) | none |

---

## Pattern Assignments

### `build.txt` *(modify)* (config, static metadata)

**Analog:** `build.txt` (lines 1-8)

**Existing format:**
```ini
displayName = Terraria Mobile UI
author = tmod-mobile contributors
version = 0.1.0
side = Client
hideCode = false
hideResources = false
includeSource = true
buildIgnore = *.csproj, *.sln, .git/*, bin/*, obj/*, README.md
```

**Phase 1 change:** Update `displayName = TmodMobile`, `author = ggxrc`, keep `side = Client`, and expand `buildIgnore` per `D-14` (`ENVIRONMENT.md, GEMINI.md, .planning/*, .github/*, tests/*, *.csproj, *.sln, .git/*, bin/*, obj/*, README.md`).

---

### `Common/Config/MobileConfig.cs` *(modify)* (config, CRUD)

**Analog:** `Common/Config/MobileConfig.cs` (lines 1-34)

**Imports & class header pattern** (lines 1-11):
```csharp
using System.ComponentModel;
using Terraria.ModLoader.Config;

namespace tModMobile.Common.Config;

public class MobileConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ClientSide;

    [DefaultValue(true)]
    public bool Enabled { get; set; } = true;
```

**Slider attribute pattern** (lines 13-16, 28-30):
```csharp
    [DefaultValue(1.25f)]
    [Range(0.75f, 2.5f)]
    [Increment(0.05f)]
    public float TouchUiScale { get; set; } = 1.25f;

    [DefaultValue(450)]
    [Range(200, 1000)]
    public int LongPressMs { get; set; } = 450;
```

**Phase 1 change:** Keep `ConfigScope.ClientSide`, `Enabled`, and `LongPressMs`; remove dead fields (`TouchUiScale`, `ControlsOpacity`, `JoystickScale`, `AutoScaleModdedUi`); add `SafeMarginHorizontalPercent` (`float`, `4.0f`, `[Range(0f, 15f)]`, `[Increment(0.5f)]`), `SafeMarginVerticalPercent` (`float`, `3.0f`, `[Range(0f, 15f)]`, `[Increment(0.5f)]`), and `ShowDiagnosticOverlay` (`bool`, default `false`). **Do NOT add any input-mode enum (`D-02`).**

---

### `Core/Touch/TouchEngineSystem.cs` *(new — replaces `Core/Touch/TouchInputSystem.cs`)* (service, event-driven)

**Analog:** `Core/Touch/TouchInputSystem.cs` (lines 1-68)

**Imports & namespace convention** (lines 1-13):
```csharp
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.ModLoader;
using tModMobile.Common.Config;

namespace tModMobile.Core.Touch;

public class TouchInputSystem : ModSystem
```

**Config + dedicated-server guard pattern** (lines 26-35):
```csharp
    public override void PostUpdateInput()
    {
        PointerClaimedByHud = false;

        var config = ModContent.GetInstance<MobileConfig>();
        if (!config.Enabled || Main.dedServ)
        {
            ResetGesture();
            return;
        }
```

**Adapt for Phase 1:** Keep the `ModSystem` + `PostUpdateInput()` + `if (!config.Enabled || Main.dedServ)` guard pattern. Add `Load()`/`Unload()` for `SdlTouchBridge` lifecycle and `UpdateUI(GameTime)` to cache `LastGameTime`. Replace `Mouse.GetState()` primary input with `SdlTouchBridge` queue draining, `InputModeManager`, `CoordinateMapper`, `FingerRouter`, `GestureRecognizer`, and `InputInjector`.

---

### `Domain/Input/GestureRecognizer.cs` *(new)* (service, event-driven state machine)

**Analog:** `Core/Touch/TouchInputSystem.cs` (lines 21-22, 40-58 — gesture state logic only)

**Long-press detection logic to preserve as pure C#** (lines 22, 42-55):
```csharp
    private const float DragThresholdPx = 14f;
    // ...
        if (isDown && !_wasDown)
        {
            _downTimeMs = nowMs;
            _downPos = PointerPosition;
            IsLongPressActive = false;
        }
        else if (isDown && _wasDown)
        {
            float moved = Vector2.Distance(PointerPosition, _downPos);
            if (!IsLongPressActive && moved < DragThresholdPx && nowMs - _downTimeMs >= config.LongPressMs)
            {
                IsLongPressActive = true;
            }
        }
```

**Adapt for Phase 1:** Strip `Microsoft.Xna.Framework` (`Vector2`) and `Terraria` / `MobileConfig` references. Track per-`fingerId` state using pure `float`/`double` math (`longPressMs` passed in as parameter), scaling drag threshold via `ResponsiveScale`, and add tap/drag/scroll/pinch recognition.

---

### `Core/Touch/PointerFallbackSource.cs` *(new)* (service, polling)

**Analog:** `Core/Touch/TouchInputSystem.cs` (lines 37-39)

```csharp
        var mouse = Mouse.GetState();
        bool isDown = mouse.LeftButton == ButtonState.Pressed;
        double nowMs = Main.gameTimeCache.TotalGameTime.TotalMilliseconds;
```

**Adapt for Phase 1:** Use only as a desktop fallback when `SdlTouchBridge` cannot register `SDL_AddEventWatch`.

---

### `Core/Input/InputInjector.cs` *(new)* (service, request-response)

**Analog:** `Core/Touch/TouchInputSystem.cs` (lines 17, 24)

```csharp
    public static Vector2 PointerPosition => new(Main.mouseX, Main.mouseY);
    public static void ClaimPointer() => PointerClaimedByHud = true;
```

**Adapt for Phase 1:** Write `Main.mouseX`, `Main.mouseY`, `PlayerInput.MouseX`, `PlayerInput.MouseY`, `Main.mouseLeft`, `Main.mouseLeftRelease` with 1-frame edge safety (`D-08` / Pitfall 4). Set `Main.LocalPlayer.mouseInterface = true` only when `!Main.gameMenu && Main.LocalPlayer != null` for HUD-claimed fingers.

---

### `Core/Input/MobileControlPlayer.cs` *(new)* (controller, event-driven)

**Analog:** `Core/Touch/TouchInputSystem.cs` (lines 30-35 — guard convention)

**Pattern to copy:** `ModPlayer.SetControls()` with early return when `!ModContent.GetInstance<MobileConfig>().Enabled || Main.dedServ` and zero mutation of physical keyboard/gamepad flags when idle.

---

### `Core/Debug/DiagnosticOverlaySystem.cs` *(new)* (component, event-driven UI render)

**Analog:** `Core/HUD/MobileHudSystem.cs` (lines 19-60) — *read before deleting `MobileHudSystem.cs`!*

**`Load()` / `Unload()` + `Main.dedServ` guard** (lines 19-34):
```csharp
    public override void Load()
    {
        if (Main.dedServ)
            return;
        // initialize overlay state / hook On_Main.DrawMenu
    }

    public override void Unload()
    {
        // unhook On_Main.DrawMenu and release any refs
    }
```

**Non-destructive `ModifyInterfaceLayers` pattern** (lines 42-60):
```csharp
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!ModContent.GetInstance<MobileConfig>().Enabled || _hudInterface is null)
            return;

        int insertIndex = layers.FindIndex(l => l.Name.Equals("Vanilla: Mouse Text"));
        if (insertIndex == -1)
            insertIndex = layers.Count;

        layers.Insert(insertIndex, new LegacyGameInterfaceLayer(
            "tModMobile: Touch HUD",
            () =>
            {
                _hudInterface.Draw(Main.spriteBatch, new GameTime());
                return true;
            },
            InterfaceScaleType.UI));
    }
```

**Important fixes vs analog (per `01-RESEARCH.md`):**
1. Guard on `config.Enabled && config.ShowDiagnosticOverlay`.
2. Insert **after** `"Vanilla: Mouse Text"` (`insertIndex + 1` when found, else `layers.Count`) so reticles render above tooltips.
3. Pass cached `GameTime` (never `new GameTime()`).
4. Pair with `On_Main.DrawMenu` postfix so the overlay and `"HUD Claim Test"` box also render on the Title Screen (`Main.gameMenu == true`).
5. Never delete, swallow, or rename unknown `GameInterfaceLayer` entries.

---

### `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` *(new)* (config, build)

**Analog:** `tmod-mobile.csproj` (lines 1-9)

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <Import Project="..\tModLoader.targets" Condition="Exists('..\tModLoader.targets')" />
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <PlatformTarget>AnyCPU</PlatformTarget>
    <LangVersion>latest</LangVersion>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
```

**Adapt for test project:** Keep `<TargetFramework>net8.0</TargetFramework>`, `<LangVersion>latest</LangVersion>`, `<Nullable>enable</Nullable>`, `<IsPackable>false</IsPackable>`. **OMIT** `<Import Project="..\tModLoader.targets" />` completely so `dotnet test` runs without Terraria/FNA. Source-link domain files via `<Compile Include="..\..\Domain\**\*.cs" Link="Domain\%(RecursiveDir)%(Filename)%(Extension)" />`.

---

## Shared Patterns

### Namespace & C# Style
**Source:** `tModMobile.cs`, `Common/Config/MobileConfig.cs`, `Core/Touch/TouchInputSystem.cs`
**Apply to:** All `.cs` files
- File-scoped namespaces matching folder path: `namespace tModMobile.Common.Config;`, `namespace tModMobile.Domain.Input;`, `namespace tModMobile.Core.Touch;`, `namespace tModMobile.Core.Input;`, `namespace tModMobile.Core.Debug;`.
- `<Nullable>enable</Nullable>` and `<LangVersion>latest</LangVersion>` enabled project-wide.

### Client-Side & Dedicated Server Guard
**Source:** `Common/Config/MobileConfig.cs` (line 8), `Core/Touch/TouchInputSystem.cs` (line 31), `Core/HUD/MobileHudSystem.cs` (line 21)
**Apply to:** All `ModConfig` and `ModSystem` / `ModPlayer` files
- `public override ConfigScope Mode => ConfigScope.ClientSide;`
- Early return on `Main.dedServ` in `Load()`, `PostUpdateInput()`, and render hooks.
- Early return on `!ModContent.GetInstance<MobileConfig>().Enabled` in all runtime hooks.

### Non-Destructive Layer Insertion
**Source:** `Core/HUD/MobileHudSystem.cs` (lines 42-60)
**Apply to:** `Core/Debug/DiagnosticOverlaySystem.cs` (and future Phase 2-5 UI systems)
- Always `layers.Insert(...)` relative to `"Vanilla: Mouse Text"` with fallback to `layers.Count`; never remove or modify unknown/modded layers.

---

## No Analog Found

Files with no existing match in the repository — follow `01-RESEARCH.md` blueprints directly:

| File | Role | Data Flow | Reason |
|------|------|-----------|--------|
| `.github/workflows/build.yml` | config | batch (CI) | No GitHub Actions workflows exist yet |
| `Domain/Input/RawTouchEvent.cs` | model | value-type struct | New dependency-free `Domain/` layer |
| `Domain/Input/InputIntent.cs` | model | value-type struct | New dependency-free `Domain/` layer |
| `Domain/Input/CoordinateMapper.cs` | utility | transform | New pure math transform layer |
| `Domain/Input/FingerRouter.cs` | service | event-driven | New per-`fingerId` ownership router |
| `Domain/Input/JoystickKinematics.cs` | utility | transform | New pure trigonometry module |
| `Domain/Input/InputModePolicy.cs` | service | event-driven | New anti-noise switching state machine |
| `Core/Touch/SdlTouchBridge.cs` | service | event-driven | First native `SDL2.SDL` (`SDL_AddEventWatch`) integration |
| `Core/Touch/InputModeManager.cs` | service | event-driven | First automatic Touch ↔ Mouse/KB switcher |
| `tests/tModMobile.Domain.Tests/*Tests.cs` | test | batch (xUnit) | No test suite exists yet |

## Metadata

**Analog search scope:** Entire repo (`git ls-files`: 8 code/config files)
**Files scanned:** 6 (`build.txt`, `tmod-mobile.csproj`, `tModMobile.cs`, `Common/Config/MobileConfig.cs`, `Core/Touch/TouchInputSystem.cs`, `Core/HUD/MobileHudSystem.cs`)
**Pattern extraction date:** 2026-12-24
