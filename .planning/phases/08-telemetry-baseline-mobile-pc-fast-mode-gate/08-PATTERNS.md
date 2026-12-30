# Phase 08: Telemetry Baseline & Mobile × PC Fast Mode Gate - Pattern Map

**Mapped:** 2026-12-30
**Files analyzed:** 17 (2 novos de código/teste, 15 modificados — mais o artefato pós-build `08-BASELINE.md`)
**Analogs found:** 17 / 17 (todos validados como git-tracked via `git ls-files`)

## File Classification

| New/Modified File | Status | Role | Data Flow | Closest Analog | Match Quality |
|-------------------|--------|------|-----------|----------------|---------------|
| `Domain/Diagnostics/FrameTelemetryTracker.cs` | Novo | utility | transform | `Domain/Input/InputModePolicy.cs`, `Domain/Input/GestureRecognizer.cs` | role-match |
| `Domain/Input/InputModePolicy.cs` | Modificado | utility | transform | `Domain/Input/InputModePolicy.cs` | exact |
| `Common/Config/MobileConfig.cs` | Modificado | config | event-driven | `Common/Config/MobileConfig.cs` | exact |
| `Core/Touch/TouchEngineSystem.cs` | Modificado | service | event-driven | `Core/Touch/TouchEngineSystem.cs` | exact |
| `Core/Debug/DiagnosticOverlaySystem.cs` | Modificado | component | event-driven | `Core/Debug/DiagnosticOverlaySystem.cs`, `Core/Assets/HudAtlas.cs` | exact |
| `Core/ModUi/NativeUiAdaptationSystem.cs` | Modificado | middleware | event-driven | `Core/ModUi/NativeUiAdaptationSystem.cs` | exact |
| `Core/ModUi/UniversalModUiSystem.cs` | Modificado | middleware | event-driven | `Core/ModUi/UniversalModUiSystem.cs` | exact |
| `Core/HUD/HudRuntimeBridge.cs` | Modificado | service | transform | `Core/HUD/HudRuntimeBridge.cs` | exact |
| `Core/HUD/MobileHudSystem.cs` | Modificado | component | event-driven | `Core/HUD/MobileHudSystem.cs` | exact |
| `Core/HUD/MobileHudRenderer.cs` | Modificado | component | transform | `Core/HUD/MobileHudRenderer.cs` | exact |
| `Core/Screens/MobileInventorySystem.cs` | Modificado | component | event-driven | `Core/Screens/MobileInventorySystem.cs` | exact |
| `Core/Screens/MobileMainMenuSystem.cs` | Modificado | component | event-driven | `Core/Screens/MobileMainMenuSystem.cs` | exact |
| `Core/Editor/TouchControlsEditorSystem.cs` | Modificado | component | event-driven | `Core/Editor/TouchControlsEditorSystem.cs` | exact |
| `Core/Input/MobileControlPlayer.cs` | Modificado | middleware | event-driven | `Core/Input/MobileControlPlayer.cs` | exact |
| `tests/tModMobile.Domain.Tests/FrameTelemetryTrackerTests.cs` | Novo | test | transform | `tests/tModMobile.Domain.Tests/InputModePolicyTests.cs`, `tests/tModMobile.Domain.Tests/GestureRecognizerTests.cs` | exact |
| `tests/tModMobile.Domain.Tests/InputModePolicyTests.cs` | Modificado | test | transform | `tests/tModMobile.Domain.Tests/InputModePolicyTests.cs` | exact |
| `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` | Modificado (opcional) | config | config | `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` | exact |

---

## Pattern Assignments

### `Domain/Diagnostics/FrameTelemetryTracker.cs` (utility, transform — NOVO)

**Analogs:** `Domain/Input/InputModePolicy.cs` (tracker puro baseado em timestamp com `Reset()` e sanitização de entradas não-finitas) e `Domain/Input/GestureRecognizer.cs` (uso de `public readonly record struct` para snapshots + `#nullable enable` + constantes `public const`).

**Imports & Namespace pattern** (copiar de `Domain/Input/GestureRecognizer.cs` linhas 1-5 e `Domain/Input/InputModePolicy.cs` linhas 1-3 — estritamente zero dependências de `Terraria`/`Microsoft.Xna.Framework`/`ReLogic` para compilar em `tests/tModMobile.Domain.Tests`):
```csharp
#nullable enable
using System;
using System.Globalization;
using System.Text;
using tModMobile.Domain.Input;

namespace tModMobile.Domain.Diagnostics;
```

**Snapshot Value-Type pattern** (`Domain/Input/GestureRecognizer.cs` linhas 17-22):
```csharp
public readonly record struct GestureEvent(
    long FingerId,
    TouchLayer Owner,
    GestureKind Kind,
    PointF ScreenPos,
    PointF Delta);
```
Aplicar o mesmo formato para `TelemetrySnapshot` (`public readonly record struct`).

**Validation & State Reset pattern** (`Domain/Input/InputModePolicy.cs` linhas 12-23, 83-85, 118-132):
```csharp
public sealed class InputModePolicy
{
    public const float BaseMouseMoveThresholdDp = 12f;
    public const double MoveWindowMs = 250.0;
    ...
    if (!float.IsFinite(evt.ScreenX) || !float.IsFinite(evt.ScreenY) || !double.IsFinite(evt.TimestampMs))
        return false;
    ...
    public void Reset()
    {
        Preference = InputPreference.Auto;
        CurrentMode = InputMode.MouseKeyboard;
        ResetMotionAccumulator();
    }
}
```
Aplicar validação de entrada equivalente em `FrameTelemetryTracker`: rejeitar `dtTicks <= 0`, `!float.IsFinite(dtMs)`, `dtMs <= 0f`, `dtMs > MaxValidFrameMs` (500 ms), `frameAllocBytes < 0` (clamp para `0`) e `stopwatchFrequency <= 0` (fallback `10_000_000L`), além de `Reset()` e `ResetTimestamp()`. Usar `float[120]`, `long[120]`, `float[120]` (scratch) e `StringBuilder.Append(CultureInfo.InvariantCulture, $"...")` conforme `08-RESEARCH.md`.

---

### `Domain/Input/InputModePolicy.cs` (utility, transform — MODIFICADO)

**Analog:** `Domain/Input/InputModePolicy.cs` (arquivo próprio).

**Core Structure pattern** (linhas 1-14):
```csharp
using System;

namespace tModMobile.Domain.Input;

public enum InputPreference
{
    Auto = 0,
    Touch = 1,
    MouseKeyboard = 2
}

public sealed class InputModePolicy
```
Manter `InputPreference` e `InputModePolicy` intactos e anexar no mesmo namespace (`tModMobile.Domain.Input`) o value-type `public readonly record struct ModeGateState(...)` e `public static class RuntimeModeGate` (`Evaluate` e `ShouldOpenMenuSpriteBatch`).

---

### `Common/Config/MobileConfig.cs` (config, event-driven — MODIFICADO)

**Analog:** `Common/Config/MobileConfig.cs` (arquivo próprio).

**Existing Config Properties & Scope** (linhas 34-44 — **não adicionar novos campos/enums**, conforme D-10):
```csharp
    public override ConfigScope Mode => ConfigScope.ClientSide;

    [Header("Geral")]
    [DefaultValue(true)]
    public bool Enabled { get; set; } = true;

    [DefaultValue(InputPreference.Auto)]
    public InputPreference InputPreference { get; set; } = InputPreference.Auto;

    [DefaultValue(false)]
    public bool ShowDiagnosticOverlay { get; set; } = false;
```

**`OnChanged()` hook pattern** (linhas 145-153):
```csharp
    public override void OnChanged()
    {
        if (HasLoadedProvenance && HotbarOrientation != _resolvedOrientationAtLoad)
        {
            ConfigHadExplicitOrientationAtLoad = true;
            _resolvedOrientationAtLoad = HotbarOrientation;
        }
    }
```
Adicionar guarda `if (!Main.dedServ)` e chamar `Core.Touch.TouchEngineSystem.SyncConfigFlags(this);` ao final de `OnChanged()` (e após `OnLoaded()` se necessário) para atualizar `IsModEnabled`/`IsTouchActive`/`IsTelemetryEnabled` imediatamente quando o jogador alterna `Enabled`, `InputPreference` ou `ShowDiagnosticOverlay`.

---

### `Core/Touch/TouchEngineSystem.cs` (service, event-driven — MODIFICADO)

**Analog:** `Core/Touch/TouchEngineSystem.cs` (arquivo próprio) + `Core/Touch/InputModeManager.cs`.

**Imports & Static Fast-Gate Properties pattern** (linhas 1-17 e 36-46):
```csharp
using tModMobile.Common.Config;
using tModMobile.Core.Assets;
using tModMobile.Core.Editor;
using tModMobile.Core.HUD;
using tModMobile.Core.Input;
using tModMobile.Core.ModUi;
using tModMobile.Core.Screens;
using tModMobile.Domain.Hud;
using tModMobile.Domain.Input;
using tModMobile.Domain.ModUi;
using InputMode = tModMobile.Domain.Input.InputMode;
```
```csharp
    public static InputMode CurrentMode { get; private set; } = InputMode.MouseKeyboard;
    public static ViewportSnapshot CurrentViewport { get; private set; }
    public static RectF CurrentSafeArea { get; private set; }
    public static float CurrentResponsiveScale { get; private set; } = 1f;
    public static float CurrentUiScaleFactor { get; private set; } = 1f;
```
Expor ao lado destas propriedades:
`public static bool IsModEnabled { get; private set; }`, `public static bool IsTouchActive { get; private set; }`, `public static bool IsTelemetryEnabled { get; private set; }`.

**`Unload()` cleanup pattern** (linhas 97-115):
```csharp
    public override void Unload()
    {
        if (Main.dedServ)
            return;

        CancelContext();
        HudAtlas.Unload();
        Bridge.Shutdown();
        ModeManager.Reset();
        Fallback.Reset();
        TouchBuffer.Clear();
        PointerBuffer.Clear();
        LongPressBuffer.Clear();
        CurrentMode = InputMode.MouseKeyboard;
        CurrentResponsiveScale = 1f;
        CurrentUiScaleFactor = 1f;
    }
```
Resetar também `IsModEnabled = false; IsTouchActive = false; IsTelemetryEnabled = false;`.

**`PostUpdateInput()` mode switching & PC fast-path pattern** (linhas 119-188):
```csharp
    public override void PostUpdateInput()
    {
        if (Main.dedServ)
            return;

        MobileConfig config = ModContent.GetInstance<MobileConfig>();
        if (!config.Enabled)
        {
            CancelContext();
            ModeManager.Reset();
            Bridge.SetTouchMouseSuppression(false);
            Fallback.Reset();
            CurrentMode = InputMode.MouseKeyboard;
            return;
        }
        ...
        if (Bridge.IsAvailable)
            Bridge.DrainTouchEvents(TouchBuffer);
        else
            Fallback.Poll(TouchBuffer, Environment.TickCount64);
```
Padrões críticos a aplicar aqui:
1. Em `!config.Enabled`: detectar transição `wasTouchActive -> false`, zerar os 3 flags, e só executar cleanup pesado (incluindo `NativeUiAdaptationSystem.NotifyTouchModeChanged(false)` e `UniversalModUiSystem.ApplyExternalInput(config, false)`) na transição (evita chamadas repetidas por frame quando desabilitado).
2. `Fallback.Poll(...)`: só chamar quando `!Bridge.IsAvailable && config.InputPreference == InputPreference.Touch` (Pitfall 2 — nunca sintetizar toque a partir de clique do mouse em `Auto`/`MouseKeyboard`).
3. Em `MouseKeyboard` estável (`!IsTouchActive` e sem eventos em `TouchBuffer` que ativem `Touch`): atualizar `CurrentViewport`/`CurrentSafeArea`/`CurrentResponsiveScale` apenas se `IsTelemetryEnabled || TouchControlsEditorSystem.IsEditorOpen`, e fazer `return;` imediato sem chamar `CaptureContextKey`, `DetectCameraCutoutSide`, `HudBridge.UpdateLayoutAndVisibility` ou `UniversalModUiSystem.ApplyExternalInput`.
4. Na transição `wasTouchActive != IsTouchActive`: chamar `CancelContext()`, `ModeManager.SyncSuppression(Bridge, config.Enabled)`, `NativeUiAdaptationSystem.NotifyTouchModeChanged(IsTouchActive)` e (ao sair de Touch) `UniversalModUiSystem.ApplyExternalInput(config, false)`.

---

### `Core/Debug/DiagnosticOverlaySystem.cs` (component, event-driven/rendering — MODIFICADO)

**Analogs:** `Core/Debug/DiagnosticOverlaySystem.cs` (próprio), `Core/Assets/HudAtlas.cs` (linhas 64-78 para `Mod.Logger`, linhas 155-225 para `DrawPanel`/`DrawLabel`), e `Core/Screens/MobileMainMenuSystem.cs` (linhas 2998-2999 para `ModLoader.TryGetMod` + `Logger.Info`).

**`Load()` / `Unload()` & Hook pattern** (linhas 22-37):
```csharp
    public override void Load()
    {
        if (Main.dedServ)
            return;

        On_Main.DrawMenu += DrawMenuPostfix;
    }

    public override void Unload()
    {
        if (Main.dedServ)
            return;

        On_Main.DrawMenu -= DrawMenuPostfix;
    }
```
Em `Load()`, cachear `Mod` (ou `Mod.Logger`) em campo estático para log de 5s sem alocar `TryGetMod` por frame; em `Unload()`, limpar buffers estáticos (`UniqueFingersBuffer`, `SeenIdsBuffer`, `FingerTagCache`), resetar `FrameTelemetryTracker`, cache de linhas e referência ao `Mod`.

**`ModifyInterfaceLayers` fast-gate pattern** (linhas 39-55):
```csharp
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ || !TouchEngineSystem.IsTelemetryEnabled)
            return;

        int mouseTextIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Mouse Text", StringComparison.Ordinal));
        int insertIndex = mouseTextIndex >= 0 ? mouseTextIndex + 1 : layers.Count;

        layers.Insert(insertIndex, new LegacyGameInterfaceLayer(
            "tModMobile: Diagnostic Overlay",
            () =>
            {
                if (!TouchEngineSystem.IsTelemetryEnabled)
                    return true;

                DrawOverlay(Main.spriteBatch, uiScaled: true);
                return true;
            },
            InterfaceScaleType.UI));
    }
```

**`DrawMenuPostfix` zero-batch guard pattern** (linhas 57-97):
```csharp
    private static void DrawMenuPostfix(On_Main.orig_DrawMenu orig, Main self, GameTime gameTime)
    {
        bool suppressLegacy = !Main.dedServ && TouchEngineSystem.IsTouchActive && MobileMainMenuSystem.ShouldSuppressLegacyDrawMenu();
        ...
        if (Main.dedServ)
            return;

        bool drawMenu = TouchEngineSystem.IsTouchActive && MobileMainMenuSystem.IsActive;
        bool drawEditor = TouchEngineSystem.IsModEnabled && TouchControlsEditorSystem.IsEditorOpen;
        bool drawModUi = TouchEngineSystem.IsTouchActive && !TouchControlsEditorSystem.IsEditorOpen && UniversalModUiSystem.HasOverlayToDraw();
        bool drawTelemetry = TouchEngineSystem.IsTelemetryEnabled;

        if (!RuntimeModeGate.ShouldOpenMenuSpriteBatch(
            TouchEngineSystem.IsModEnabled,
            TouchEngineSystem.IsTouchActive,
            drawTelemetry,
            drawMenu || drawModUi,
            TouchControlsEditorSystem.IsEditorOpen))
        {
            return;
        }

        bool begun = false;
        try
        {
            Main.spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.PointClamp,
                DepthStencilState.None,
                RasterizerState.CullNone);
            begun = true;
            if (drawMenu) MobileMainMenuSystem.DrawMenuContent(Main.spriteBatch);
            if (drawEditor) TouchControlsEditorSystem.DrawEditorContent(Main.spriteBatch);
            if (drawModUi) UniversalModUiSystem.DrawOverlayContent(Main.spriteBatch);
            if (drawTelemetry) DrawOverlay(Main.spriteBatch, uiScaled: false);
        }
        finally
        {
            if (begun)
                Main.spriteBatch.End();
        }
    }
```

**Panel, Label & Logging patterns** (`Core/Assets/HudAtlas.cs` linhas 155-225; `Core/Debug/DiagnosticOverlaySystem.cs` linhas 166-205; `Core/Screens/MobileMainMenuSystem.cs` linhas 2998-2999):
- Renderização: continuar usando `HudAtlas.DrawPanel(spriteBatch, panelRect, Color.White * 0.94f, borderScale: scale * invUi)` e `HudAtlas.DrawLabel(spriteBatch, font, line, new Vector2(...), ink, textScale, outline: false)`.
- Zero-alloc (D-03, D-05): substituir `new List<ActiveFinger>`, `new HashSet<long>`, `new List<string>`, `line.Split(' ')` e interpolações por frame (linhas 129-250 atuais) por buffers estáticos reutilizáveis (`UniqueFingersBuffer`, `SeenIdsBuffer`, `LineBuilder`, `CachedLines`, `FingerTagCache` limitado a 32 entradas) e só atualizar `CachedLines` / medir largura no tick de 4 Hz (250 ms).
- Log 5s (D-11): usar o padrão de `Core/Screens/MobileMainMenuSystem.cs:2999` (`mod.Logger.Info(...)`), porém usando o `Mod` cacheado + `LineBuilder` somente quando `tracker.TryConsumeLogTick(nowTicks)` retornar `true`.

---

### `Core/ModUi/NativeUiAdaptationSystem.cs` (middleware, event-driven/hooks — MODIFICADO)

**Analog:** `Core/ModUi/NativeUiAdaptationSystem.cs` (arquivo próprio).

**Existing State & Cleanup pattern** (linhas 165-190):
```csharp
        _layoutBackups = new ConditionalWeakTable<UIState, LayoutBackup>();
        _activeFitState = null;
        _activeFitUiScale = null;
        _initialized = false;
        _pendingRecalculateUi = false;
        _lastEffectiveUiScale = -1f;
        _lastMenuSwapScale = 1f;
        _lastMenuSwapMaxWidth = float.PositiveInfinity;
```
Adicionar `private static int _adaptedStateCount;` (incrementado ao criar/aplicar `LayoutBackup.IsAdapted = true` em `ApplyOrRestoreStateLayout` linhas 1336-1350, decrementado ao restaurar `backup.IsAdapted = false` em linhas 1365-1370, e zerado em `Unload()`).

**First-Branch Fast-Gate pattern para todos os 14+ hooks** (substituindo `ModContent.GetInstance<MobileConfig>() is { Enabled: true }`):
- `PostUpdateInput()` (linhas 193-233): `if (Main.dedServ || !TouchEngineSystem.IsTouchActive) return;` (mantendo `_initialized` / `EnsureDisplayModesPopulated()` apenas se necessário ou deixando para Touch).
- `OnSetUiScale()` (linhas 294-325): `orig(value); if (Main.dedServ || !TouchEngineSystem.IsTouchActive) return;`
- `OnSetDisplayMode()` (linhas 327-345): `orig(width, height, fullscreen); if (Main.dedServ || !TouchEngineSystem.IsTouchActive) return;`
- `OnDrawInterface()` / `OnDrawMenu()` (linhas 347-357): chamar `ConsumeTouchClickEdgesAfterDraw()` somente se `!Main.dedServ && TouchEngineSystem.IsTouchActive`.
- `OnPreDrawMenu()` (linhas 359-399): `orig(self, out screenSizeCache, out screenSizeCacheAfterScaling); if (Main.dedServ || !TouchEngineSystem.IsTouchActive) return;`
- `ComputeBooleanLabelRightOffset()` (linhas 412-417 — atualmente **sem guarda alguma!**): `if (Main.dedServ || !TouchEngineSystem.IsTouchActive) return 60f;`
- `ScaleMainMenuLogo()` (linhas 419-420): `NativeUiScaleMath.ScaleMainMenuLogo(rawLogoScale, !Main.dedServ && TouchEngineSystem.IsTouchActive);`
- `AdjustMenuSwapRect()` (linhas 543-550) e `DrawFittedMenuSwapText()` (linhas 562-575): trocar `ModContent.GetInstance<MobileConfig>() is not { Enabled: true }` por `!TouchEngineSystem.IsTouchActive`.
- `ComputeSwitchVersionScale()` (linhas 609-615), `ComputeNewsScale()` (linhas 634-640), `ComputeNewsBottomOffset()` (linhas 642-648): trocar por `if (Main.dedServ || !TouchEngineSystem.IsTouchActive) return 1.2f;` (ou `38f`).
- `DrawFittedConfigLabel()` (linhas 715-727): `if (Main.dedServ || !TouchEngineSystem.IsTouchActive) return ChatManager.DrawColorCodedStringWithShadow(...);`
- `OnDrawInterfaceMapOrMinimap()` (linhas 761-775), `OnDrawMap()` (linhas 777-802), `OnUpdateMinimapAnchors()` (linhas 804-827), `OnDrawInterfaceInfoAccs()` (linhas 829-902): primeira guarda `if (Main.dedServ || !TouchEngineSystem.IsTouchActive) { orig(...); return; }` (ou `return;` após `orig()` em `OnUpdateMinimapAnchors`).
- `OnPostDraw()` (linhas 904-911): `if (Main.dedServ || !Main.gameMenu || !TouchEngineSystem.IsTouchActive) return;`
- `OnUserInterfaceDraw()` (linhas 913-941) & `OnUserInterfaceUpdate()` (linhas 1296-1324):
```csharp
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
        {
            if (!Main.dedServ && _adaptedStateCount > 0 && self.CurrentState != null)
                TryRestoreStateIfAdapted(self);
            orig(self, ...);
            return;
        }
```

**Transition Restoration pattern (`NotifyTouchModeChanged`, D-07 / MODE-03)** — reutilizando `ApplyOrRestoreStateLayout` (linhas 1326-1373) e `RecalculateWithUiZoom` (linhas 960-985):
```csharp
    public static void NotifyTouchModeChanged(bool isTouchActive)
    {
        if (Main.dedServ)
            return;

        if (!isTouchActive)
        {
            _activeFitState = null;
            _activeFitUiScale = null;
            _lastEffectiveUiScale = -1f;
            _pendingRecalculateUi = false;

            TryRestoreStateIfAdapted(Main.MenuUI);
            TryRestoreStateIfAdapted(Main.InGameUI);

            Main.FixUIScale();
            RecalculateWithUiZoom(Main.MenuUI);
            RecalculateWithUiZoom(Main.InGameUI);
            return;
        }

        _pendingRecalculateUi = true;
    }
```

---

### `Core/ModUi/UniversalModUiSystem.cs` (middleware, event-driven — MODIFICADO)

**Analog:** `Core/ModUi/UniversalModUiSystem.cs` (arquivo próprio).

**Existing Entry Points to Guard** (linhas 418-425, 483-495, 497-505, 824-895):
```csharp
    public static bool HitTest(PointF pos, out string targetId, out bool isConsumed)
    {
        targetId = string.Empty;
        isConsumed = false;

        if (!TouchEngineSystem.IsTouchActive)
            return false;
        ...
    }

    public static bool HitTestExternalUi(PointF pos, out string targetId)
    {
        if (TouchEngineSystem.IsTouchActive &&
            !TouchEngineSystem.HudBridge.IsGameplayHudVisible &&
            !Main.mapFullscreen)
        ...
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return;
        ...
    }
```
Aplicar `if (Main.dedServ || !TouchEngineSystem.IsTouchActive) return;` também no topo de `ProcessTouchEvent`, `DrawOverlay` e `DrawOverlayContent`. Adicionar `public static bool HasOverlayToDraw()` checando as mesmas condições que realmente desenham conteúdo em `DrawOverlayContent` (HoldRing ativo, `Main.drawingPlayerChat`, `ImeDebouncer.MirrorBarVisible`, `GetUiShortcutButtons().Count > 0`, `VirtualCursorFallback && HudAtlas.IsLoaded`) para alimentar `DiagnosticOverlaySystem.DrawMenuPostfix` sem abrir `SpriteBatch` à toa.

---

### `Core/HUD/HudRuntimeBridge.cs` (service, transform/event-driven — MODIFICADO)

**Analog:** `Core/HUD/HudRuntimeBridge.cs` (arquivo próprio).

**Existing Entry Points to Guard** (`UpdateLayoutAndVisibility` linhas 198-279; `ApplyTick` linhas 457-475):
```csharp
    public void UpdateLayoutAndVisibility(
        ViewportSnapshot vp,
        RectF safeArea,
        float scale,
        MobileConfig config,
        bool isTouchMode)
    {
        if (!TouchEngineSystem.IsTouchActive || !isTouchMode)
        {
            if (IsGameplayHudVisible || CanMoveInInventory || _fingerControls.Count > 0)
                Reset();
            return;
        }
        ...
    }
```
Aplicar o mesmo early-return em `ApplyTick(...)`: `if (!TouchEngineSystem.IsTouchActive || !isTouchMode) return;`, evitando reconstrução de `HudLayoutBuilder.Build(...)`, `ProfileLayoutApplier.Apply(...)` e a alocação de `HashSet<string>` em `TouchControlsEditorSystem.GetActiveModNames()` no modo PC.

---

### `Core/HUD/MobileHudSystem.cs` (component, event-driven — MODIFICADO)

**Analog:** `Core/HUD/MobileHudSystem.cs` (arquivo próprio).

**Existing Cursor & Layer Patterns** (linhas 43-135):
```csharp
    public override void PostUpdateInput()
    {
        if (Main.dedServ)
            return;

        // Mantém a restauração imediata do cursor nativo na transição Touch -> PC;
        // em steady-state PC, SyncNativeCursor já curto-circuita via `if (_nativeCursorHidden == hide) return;` (linha 124).
        SyncNativeCursor(ShouldSuppressCursor());
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return;
        ...
    }

    public override void PostDrawFullscreenMap(ref string mouseText)
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive || !Main.mapFullscreen)
            return;
        ...
    }

    private static bool ShouldSuppressCursor()
    {
        if (!TouchEngineSystem.IsTouchActive)
            return false;

        return ForceShowVirtualCursor ? HudAtlas.IsLoaded : true;
    }
```
Note o cuidado documentado em `08-RESEARCH.md` (Pitfall 4): **não** dar return antes de `SyncNativeCursor` em `PostUpdateInput()`, pois `SyncNativeCursor(false)` é o que restaura `SDL_ShowCursor` / `IsMouseVisible` instantaneamente ao sair do modo Touch.

---

### `Core/HUD/MobileHudRenderer.cs` (component, transform/rendering — MODIFICADO)

**Analog:** `Core/HUD/MobileHudRenderer.cs` (arquivo próprio).

**Existing Render Entry Points** (linhas 40-44, 104-108, 131-140):
```csharp
    public static void DrawGameplayHud(SpriteBatch spriteBatch, HudRuntimeBridge bridge, MobileConfig config)
    {
        if (!TouchEngineSystem.IsTouchActive || !bridge.IsGameplayHudVisible || Main.LocalPlayer == null)
            return;
        ...
    }

    public static void DrawInventorySticks(SpriteBatch spriteBatch, HudRuntimeBridge bridge, MobileConfig config)
    {
        if (!TouchEngineSystem.IsTouchActive || !bridge.CanMoveInInventory || Main.LocalPlayer == null)
            return;
        ...
    }

    public static void DrawFullscreenMapCloseButton(...)
    {
        if (!TouchEngineSystem.IsTouchActive || !mapCloseX.IsVisible)
            return;
        ...
    }
```
Manter `DrawPreview` (usado pelo `TouchControlsEditorSystem`) sem guarda de `IsTouchActive` para permitir edição de layout mesmo quando o editor é aberto manualmente no modo PC (Pitfall 6).

---

### `Core/Screens/MobileInventorySystem.cs` (component, event-driven — MODIFICADO)

**Analog:** `Core/Screens/MobileInventorySystem.cs` (arquivo próprio).

**Existing Hooks** (linhas 85-115, 290-296, 1500-1510):
```csharp
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return;
        ...
        layers.Insert(insertIndex, new LegacyGameInterfaceLayer(
            "tModMobile: Mobile Screens Shell",
            () =>
            {
                if (!Main.dedServ &&
                    TouchEngineSystem.IsTouchActive &&
                    !Main.gameMenu &&
                    Main.playerInventory &&
                    HudAtlas.IsLoaded &&
                    TouchEngineSystem.HudBridge.CanMoveInInventory)
                ...
```
```csharp
    public static bool HitTest(PointF pos, out string targetId)
    {
        targetId = string.Empty;
        if (!TouchEngineSystem.IsTouchActive || !IsActive || !HudAtlas.IsLoaded)
            return false;
        ...
    }

    public override void PostUpdateInput()
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
        {
            if (CraftHold.IsPressing)
                CraftHold.Stop();
            return;
        }
        ...
    }
```

---

### `Core/Screens/MobileMainMenuSystem.cs` (component, event-driven — MODIFICADO)

**Analog:** `Core/Screens/MobileMainMenuSystem.cs` (arquivo próprio).

**Existing Hooks** (linhas 150-154, 203-218, 283-305, 329-335, 675-680):
```csharp
    public static bool ShouldSuppressLegacyDrawMenu() =>
        TouchEngineSystem.IsTouchActive &&
        IsActive &&
        Main.MenuUI?.CurrentState == null &&
        (Main.menuMode == 0 || Main.menuMode == 11 || Main.menuMode == 10);

    private static void OnUserInterfaceDraw(On_UserInterface.orig_Draw orig, UserInterface self, SpriteBatch spriteBatch, GameTime time)
    {
        if (!Main.dedServ && TouchEngineSystem.IsTouchActive && self == Main.MenuUI && ShouldReplaceCurrentMenuScreen)
            return;

        orig(self, spriteBatch, time);
    }

    private static void OnUserInterfaceUpdate(On_UserInterface.orig_Update orig, UserInterface self, GameTime time)
    {
        if (!Main.dedServ && TouchEngineSystem.IsTouchActive && self == Main.MenuUI && ShouldReplaceCurrentMenuScreen && self.CurrentState is not UIWorldLoad)
            return;

        orig(self, time);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return;
        ...
    }

    public override void PostUpdateInput()
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return;
        ...
    }

    public static void DrawMenuContent(SpriteBatch spriteBatch)
    {
        if (!TouchEngineSystem.IsTouchActive || !IsActive)
            return;
        ...
    }
```

---

### `Core/Editor/TouchControlsEditorSystem.cs` (component, event-driven — MODIFICADO)

**Analog:** `Core/Editor/TouchControlsEditorSystem.cs` (arquivo próprio).

**Existing Hooks** (linhas 398-402, 2123-2156, 2171-2180):
```csharp
    public override void PostUpdateInput()
    {
        if (Main.dedServ || !TouchEngineSystem.IsModEnabled || !Session.IsOpen || _textEditTarget == TextEditTarget.None)
            return;
        ...
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ || !TouchEngineSystem.IsModEnabled || !Session.IsOpen)
            return;
        ...
    }

    public static void DrawEditorContent(SpriteBatch spriteBatch)
    {
        if (Main.dedServ || !TouchEngineSystem.IsModEnabled || !Session.IsOpen)
            return;
        ...
    }
```
Note o Pitfall 6: `TouchControlsEditorSystem` usa `TouchEngineSystem.IsModEnabled && Session.IsOpen` (em vez de `IsTouchActive`) para que abrir o editor manualmente via `ModConfig` no modo PC continue funcionando, mantendo zero alocações quando fechado (`Session.IsOpen == false`).

---

### `Core/Input/MobileControlPlayer.cs` (middleware/ModPlayer, event-driven — MODIFICADO)

**Analog:** `Core/Input/MobileControlPlayer.cs` (arquivo próprio).

**Existing `SetControls()` pattern** (linhas 15-24):
```csharp
    public override void SetControls()
    {
        if (Main.dedServ ||
            !TouchEngineSystem.IsTouchActive ||
            Player.whoAmI != Main.myPlayer)
        {
            return;
        }
        ...
    }
```
Remove a chamada a `ModContent.GetInstance<MobileConfig>()` no caminho quente de `SetControls()`.

---

### `tests/tModMobile.Domain.Tests/FrameTelemetryTrackerTests.cs` (test, transform — NOVO)

**Analogs:** `tests/tModMobile.Domain.Tests/InputModePolicyTests.cs` (linhas 1-30) e `tests/tModMobile.Domain.Tests/GestureRecognizerTests.cs` (linhas 1-35).

**Imports & Test Class pattern** (`tests/tModMobile.Domain.Tests/InputModePolicyTests.cs` linhas 1-19):
```csharp
using System;
using System.Text;
using tModMobile.Domain.Diagnostics;
using tModMobile.Domain.Input;
using Xunit;

namespace tModMobile.Domain.Tests;

public class FrameTelemetryTrackerTests
{
    [Fact]
    public void RingBufferWrapAround_ComputesAvgAndP95Correctly()
    {
        ...
    }
}
```
Incluir testes determinísticos para:
- Wrap-around do ring buffer (`WindowSize == 120`), cálculo exato de `AvgFrameMs`, `P95FrameMs` e `Fps`.
- Filtro de gaps/stalls (`dtTicks <= 0`, `dtMs > 500f`, `ResetTimestamp()`).
- Deltas de `GC.CollectionCount` (janela 5s vs cumulativo) e formatação B vs KB em `FormatPerfLine1`, `FormatPerfLine2` e `FormatLogLine` (`[tModMobile][Perf]`).
- Cadência de `TryConsumeRefreshTick` (250 ms) e `TryConsumeLogTick` (5000 ms).
- **Asserção explícita de 0 bytes alocados** em steady-state usando `GC.GetAllocatedBytesForCurrentThread()` após warm-up (cobrindo `RecordFrame`, `TryConsumeRefreshTick`, `ComputeSnapshot`, `FormatPerfLine1`, `FormatPerfLine2`).

---

### `tests/tModMobile.Domain.Tests/InputModePolicyTests.cs` (test, transform — MODIFICADO)

**Analog:** `tests/tModMobile.Domain.Tests/InputModePolicyTests.cs` (arquivo próprio).

**Existing Test Style** (linhas 122-143):
Manter os `[Fact]` existentes e adicionar testes de tabela-verdade (`[Theory]` / `[InlineData]` ou `[Fact]`) para `RuntimeModeGate.Evaluate(...)` (`MODE-01`, `MODE-02`) e `RuntimeModeGate.ShouldOpenMenuSpriteBatch(...)` (`TELE-03`, `D-08`, Pitfall 6 com `isEditorOpen`).

---

### `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` (config — MODIFICADO OPCIONAL)

**Analog:** `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` (arquivo próprio, linhas 1-18).

```xml
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <RollForward>Major</RollForward>
    <LangVersion>latest</LangVersion>
    <Nullable>enable</Nullable>
    <IsPackable>false</IsPackable>
  </PropertyGroup>
```
Permite rodar `dotnet test` diretamente no `.NET 10` local (Pitfall 5) sem alterar o comportamento no `.NET 8` da CI.

---

## Shared Patterns

### 1. Fast Mode Gate em Hooks de Runtime (`MODE-01`, `MODE-02`, D-06, D-09)
**Source:** `Core/Touch/TouchEngineSystem.cs` (novas propriedades estáticas `IsModEnabled`, `IsTouchActive`, `IsTelemetryEnabled`)
**Apply to:** `NativeUiAdaptationSystem`, `UniversalModUiSystem`, `HudRuntimeBridge`, `MobileHudSystem`, `MobileHudRenderer`, `MobileInventorySystem`, `MobileMainMenuSystem`, `TouchControlsEditorSystem`, `MobileControlPlayer`, `DiagnosticOverlaySystem`.
```csharp
// Padrão para hooks de runtime Touch (substitui ModContent.GetInstance<MobileConfig>() no caminho quente):
if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
    return;

// Padrão para hooks On_* que precisam repassar para vanilla quando inativos:
if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
{
    orig(self, ...);
    return;
}

// Padrão para telemetria:
if (Main.dedServ || !TouchEngineSystem.IsTelemetryEnabled)
    return;
```

### 2. Guard de `ModifyInterfaceLayers` Zero-Alloc em Modo PC
**Source:** `Core/Debug/DiagnosticOverlaySystem.cs:39-55`, `Core/HUD/MobileHudSystem.cs:51-82`, `Core/ModUi/UniversalModUiSystem.cs:824-847`, `Core/Screens/MobileInventorySystem.cs:85-113`, `Core/Screens/MobileMainMenuSystem.cs:283-327`, `Core/Editor/TouchControlsEditorSystem.cs:2123-2156`
**Apply to:** Todos os 6 `ModSystem.ModifyInterfaceLayers` do projeto.
```csharp
public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
{
    if (Main.dedServ || !TouchEngineSystem.IsTouchActive) // ou !IsTelemetryEnabled / !(IsModEnabled && Session.IsOpen)
        return;

    // Só aloca LegacyGameInterfaceLayer / closures quando a camada realmente precisa existir
    ...
}
```

### 3. Renderização `PointClamp` + `HudAtlas` + `try/finally`
**Source:** `Core/Debug/DiagnosticOverlaySystem.cs:78-96` e `Core/Assets/HudAtlas.cs:155-225`
**Apply to:** `DiagnosticOverlaySystem` e todos os overlays desenhados em `DrawMenuPostfix`.
```csharp
bool begun = false;
try
{
    Main.spriteBatch.Begin(
        SpriteSortMode.Deferred,
        BlendState.AlphaBlend,
        SamplerState.PointClamp,
        DepthStencilState.None,
        RasterizerState.CullNone);
    begun = true;
    ...
}
finally
{
    if (begun)
        Main.spriteBatch.End();
}
```

### 4. Logging Seguro em `client.log` sem Expor Dados Sensíveis (`D-11`, `INPT-05`)
**Source:** `Core/Assets/HudAtlas.cs:64-78` e `Core/Screens/MobileMainMenuSystem.cs:2998-2999`
**Apply to:** `DiagnosticOverlaySystem` (log resumido a cada ~5s somente quando `IsTelemetryEnabled == true`).
```csharp
// Em Load(): _cachedMod = Mod; (em Unload(): _cachedMod = null;)
// No tick de 5s:
_cachedMod?.Logger.Info(LineBuilder.ToString());
```
Nunca incluir texto digitado pelo usuário, chat, placas, senhas ou caminhos do sistema de arquivos.

### 5. Separação Estrita `Domain/` Puro × `Core/` Runtime
**Source:** `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj:9-11` (`<Compile Include="..\..\Domain\**\*.cs" />`)
**Apply to:** `Domain/Diagnostics/FrameTelemetryTracker.cs` e `Domain/Input/InputModePolicy.cs`.
Qualquer arquivo em `Domain/` é automaticamente compilado no projeto de testes xUnit sem `Terraria.dll` nem `FNA`. Deve importar apenas BCL (`System.*`) e outros namespaces `tModMobile.Domain.*`.

---

## No Analog Found

Arquivos/artefatos sem análogo de código-fonte direto no repositório (o planner deve seguir `08-CONTEXT.md` e `08-RESEARCH.md`):

| File | Role | Data Flow | Reason |
|------|------|-----------|--------|
| `.planning/phases/08-telemetry-baseline-mobile-pc-fast-mode-gate/08-BASELINE.md` | artifact (doc de baseline) | file-I/O | Primeiro relatório de baseline de telemetria no `SM-A736B` (4 cenários via `phone` / `scripts/phone_test.py` + `client.log`, conforme D-12 e D-13). |

## Metadata

**Analog search scope:** `Domain/`, `Core/`, `Common/`, `tests/tModMobile.Domain.Tests/` (via `git ls-files`)
**Files scanned:** 19 arquivos-fonte/config/teste lidos (leituras únicas sem re-leitura de faixas)
**Pattern extraction date:** 2026-12-30
