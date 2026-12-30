# Phase 02: Terraria Mobile 1.4.4 Gameplay HUD & Authorial Pixel-Art Atlas - Pattern Map

**Mapped:** 2026-12-25
**Files analyzed:** 27 (obrigatórios; +1 opcional de localização listado em `No Analog Found`)
**Analogs found:** 25 / 27

## File Classification

| New/Modified File | Role | Data Flow | Closest Analog | Match Quality |
|-------------------|------|-----------|----------------|---------------|
| `scripts/generate_hud_atlas.py` | utility (asset script) | file-I/O / batch | *none* | none |
| `Assets/Textures/MobileHudAtlas.png` | asset (PNG atlas) | file-I/O | *none* | none |
| `Domain/Hud/HudEnums.cs` | model (enums) | transform | `Domain/Input/RawTouchEvent.cs` | exact |
| `Domain/Hud/HudAtlasMap.cs` | config / model (UV rects) | transform | `Domain/Input/CoordinateMapper.cs` + `Domain/Input/RawTouchEvent.cs` | role-match |
| `Domain/Hud/HudVisibilityPolicy.cs` | utility (pure policy) | transform | `Domain/Input/InputModePolicy.cs` | role-match |
| `Domain/Hud/HudLayoutBuilder.cs` | utility (layout math) | transform | `Domain/Input/CoordinateMapper.cs` | exact |
| `Domain/Hud/ItemUseClassifier.cs` | utility (classifier) | transform | `Domain/Input/JoystickKinematics.cs` | exact |
| `Domain/Hud/MovementStickLogic.cs` | service (stateful gestures) | event-driven | `Domain/Input/GestureRecognizer.cs` | exact |
| `Domain/Hud/CooldownMath.cs` | utility (pure math) | transform | `Domain/Input/JoystickKinematics.cs` | exact |
| `Domain/Input/InputIntent.cs` *(modify)* | model | transform | `Domain/Input/InputIntent.cs` | exact |
| `Domain/Input/GestureRecognizer.cs` *(modify)* | service | event-driven | `Domain/Input/GestureRecognizer.cs` | exact |
| `Core/Assets/HudAtlas.cs` | provider (asset cache) | file-I/O | `Core/Touch/SdlTouchBridge.cs` | role-match |
| `Core/HUD/HudRuntimeBridge.cs` | service (state bridge) | event-driven | `Core/Touch/TouchEngineSystem.cs` + `Domain/Input/FingerRouter.cs` | role-match |
| `Core/HUD/MobileHudRenderer.cs` | component (presenter) | transform | `Core/Debug/DiagnosticOverlaySystem.cs` | role-match |
| `Core/HUD/MobileHudSystem.cs` | controller (`ModSystem`) | event-driven | `Core/Debug/DiagnosticOverlaySystem.cs` + `Core/Touch/SdlTouchBridge.cs` | exact |
| `Core/Input/InputInjector.cs` *(modify)* | service | event-driven | `Core/Input/InputInjector.cs` | exact |
| `Core/Input/MobileControlPlayer.cs` *(modify)* | controller (`ModPlayer`) | event-driven | `Core/Input/MobileControlPlayer.cs` | exact |
| `Core/Touch/TouchEngineSystem.cs` *(modify)* | controller (`ModSystem`) | event-driven | `Core/Touch/TouchEngineSystem.cs` | exact |
| `Common/Config/MobileConfig.cs` *(modify)* | config (`ModConfig`) | CRUD | `Common/Config/MobileConfig.cs` | exact |
| `build.txt` *(modify)* | config | file-I/O | `build.txt` | exact |
| `.github/workflows/build.yml` *(modify)* | config (CI) | batch | `.github/workflows/build.yml` | exact |
| `tests/tModMobile.Domain.Tests/GestureRecognizerTests.cs` *(modify)* | test | transform | `tests/tModMobile.Domain.Tests/GestureRecognizerTests.cs` | exact |
| `tests/tModMobile.Domain.Tests/HudVisibilityPolicyTests.cs` | test | transform | `tests/tModMobile.Domain.Tests/InputModePolicyTests.cs` | exact |
| `tests/tModMobile.Domain.Tests/HudLayoutBuilderTests.cs` | test | transform | `tests/tModMobile.Domain.Tests/CoordinateMapperTests.cs` | exact |
| `tests/tModMobile.Domain.Tests/ItemUseClassifierTests.cs` | test | transform | `tests/tModMobile.Domain.Tests/JoystickKinematicsTests.cs` | exact |
| `tests/tModMobile.Domain.Tests/MovementStickLogicTests.cs` | test | event-driven | `tests/tModMobile.Domain.Tests/GestureRecognizerTests.cs` | exact |
| `tests/tModMobile.Domain.Tests/CooldownMathTests.cs` | test | transform | `tests/tModMobile.Domain.Tests/JoystickKinematicsTests.cs` | exact |

> **Tracked-source gate:** todos os analogs acima foram verificados via `git ls-files` no repositório `/root/repo/tmod-mobile` e são arquivos rastreados no Git (zero mirrors gitignored).
> **Auto-link de testes:** `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` (linha 10) contém `<Compile Include="..\..\Domain\**\*.cs" Link="Domain\%(RecursiveDir)%(Filename)%(Extension)" />` — todo novo `.cs` em `Domain/Hud/` entra automaticamente nos testes xUnit sem alterar o `.csproj`.

## Pattern Assignments

### `Domain/Hud/HudEnums.cs` (model, transform)

**Analog:** `Domain/Input/RawTouchEvent.cs`

**Convenção de namespace e enums** (`Domain/Input/RawTouchEvent.cs`, linhas 1-24):
```csharp
namespace tModMobile.Domain.Input;

public enum TouchPhase
{
    Down,
    Move,
    Up,
    Cancel
}

public enum TouchLayer
{
    Editor = 0,
    Ui = 1,
    Hud = 2,
    Map = 3,
    World = 4
}

public enum InputMode
{
    MouseKeyboard = 0,
    Touch = 1
}
```
**Aplicação:** usar namespace file-scoped `namespace tModMobile.Domain.Hud;`, zero imports de `Terraria`/`Microsoft.Xna`/`SDL2`, e valores explícitos começando em `0` para enums serializáveis em `MobileConfig` (`MovementStickMode`, `AimUseMode`, `HotbarOrientation`, `GrappleMode`, `HudControlId`).

---

### `Domain/Hud/HudAtlasMap.cs` (config / model, transform)

**Analogs:** `Domain/Input/CoordinateMapper.cs` + `Domain/Input/RawTouchEvent.cs`

**Padrão de constantes e `RectF`** (`Domain/Input/CoordinateMapper.cs`, linhas 14-19; `Domain/Input/RawTouchEvent.cs`, linhas 26-32):
```csharp
public static class CoordinateMapper
{
    public const float ReferenceHeight = 1080f;
    public const float MinResponsiveScale = 0.5f;
    public const float MaxResponsiveScale = 2.5f;
    public const float MaxSafeMarginPercent = 15f;
```
```csharp
public readonly record struct PointF(float X, float Y);

public readonly record struct RectF(float X, float Y, float Width, float Height)
{
    public bool Contains(float x, float y) =>
        x >= X && x < X + Width && y >= Y && y < Y + Height;
}
```
**Aplicação:** declarar `AtlasSize = 256` e cada célula da tabela `## Atlas & Sprite Layout Contract` de `02-UI-SPEC.md` como `public static readonly RectF` (ou `readonly record struct AtlasRect(int X, int Y, int Width, int Height)`) para manter `Domain/` livre de `Microsoft.Xna.Framework.Rectangle` e validar limites/não-sobreposição em xUnit.

---

### `Domain/Hud/HudVisibilityPolicy.cs` (utility, transform)

**Analog:** `Domain/Input/InputModePolicy.cs`

**Padrão de avaliação pura com early-return** (`Domain/Input/InputModePolicy.cs`, linhas 1-4 e 29-43):
```csharp
using System;

namespace tModMobile.Domain.Input;
```
```csharp
    public bool OnPointerEvent(RawPointerEvent evt, float responsiveScale)
    {
        if (evt.IsSyntheticTouchMouse)
            return false;

        if (evt.IsButtonDown || evt.IsKeyDown)
        {
            ResetMotionAccumulator();
            if (CurrentMode == InputMode.MouseKeyboard)
                return false;

            CurrentMode = InputMode.MouseKeyboard;
            return true;
        }
```
**Aplicação:** seguir o modelo `readonly record struct HudVisibilityContext(...)` + método estático `ShouldShowGameplayHud(HudVisibilityContext ctx)` de `02-RESEARCH.md` (Code Example 2), sem estado mutável e usado como fonte única de verdade entre `MobileHudRenderer` e `TouchEngineSystem.HitTest()`.

---

### `Domain/Hud/HudLayoutBuilder.cs` (utility, transform)

**Analog:** `Domain/Input/CoordinateMapper.cs`

**Imports e padrão de sanitização/escala responsiva** (`Domain/Input/CoordinateMapper.cs`, linhas 1-3 e 21-35):
```csharp
using System;

namespace tModMobile.Domain.Input;
```
```csharp
    public static float ComputeResponsiveScale(float viewportHeight)
    {
        if (!float.IsFinite(viewportHeight) || viewportHeight <= 0f)
            return 1f;

        return Math.Clamp(viewportHeight / ReferenceHeight, MinResponsiveScale, MaxResponsiveScale);
    }

    public static float DpToPx(float dpAt1080p, float viewportHeight)
    {
        if (!float.IsFinite(dpAt1080p))
            return 0f;

        return dpAt1080p * ComputeResponsiveScale(viewportHeight);
    }
```
**Padrão de sanitização reutilizável** (`Domain/Input/CoordinateMapper.cs`, linhas 113-120):
```csharp
    private static float SanitizePositiveScale(float value) =>
        float.IsFinite(value) && value > 0.01f ? value : 1f;

    private static float SanitizeNonNegative(float value) =>
        float.IsFinite(value) && value > 0f ? value : 0f;

    private static float SanitizeFinite(float value) =>
        float.IsFinite(value) ? value : 0f;
```
**Aplicação:** receber `ViewportSnapshot`, `RectF safeArea`, `float responsiveScale`, e opções (`HotbarOrientation`, `bool hotbarExpanded`, `bool showZoomButtons`, `RectF minimapRect`), retornando um `readonly record struct HudLayout` com os retângulos e círculos (visual + hit) de todos os controles conforme `02-UI-SPEC.md` (`## HUD Layout & Ergonomics Contract`). Reaproveitar `PointF`, `RectF` e `CoordinateMapper.MinResponsiveScale/MaxResponsiveScale`.

---

### `Domain/Hud/ItemUseClassifier.cs` & `Domain/Hud/CooldownMath.cs` (utility, transform)

**Analog:** `Domain/Input/JoystickKinematics.cs`

**Padrão completo de função matemática pura com validação** (`Domain/Input/JoystickKinematics.cs`, linhas 1-38):
```csharp
using System;

namespace tModMobile.Domain.Input;

public readonly record struct StickOutput(
    float X,
    float Y,
    float Magnitude,
    bool InDeadzone);

public static class JoystickKinematics
{
    public static StickOutput Evaluate(
        float rawDx,
        float rawDy,
        float maxRadiusPx,
        float deadzoneFraction = 0.15f)
    {
        if (!float.IsFinite(rawDx) || !float.IsFinite(rawDy) ||
            !float.IsFinite(maxRadiusPx) || maxRadiusPx <= 0.001f)
        {
            return new StickOutput(0f, 0f, 0f, true);
        }

        float dz = float.IsFinite(deadzoneFraction) ? Math.Clamp(deadzoneFraction, 0f, 0.9f) : 0f;
        float len = MathF.Sqrt(rawDx * rawDx + rawDy * rawDy);
        float normalizedRadius = len / maxRadiusPx;

        if (len <= 0f || normalizedRadius <= dz)
            return new StickOutput(0f, 0f, 0f, true);

        float scaled = Math.Clamp((normalizedRadius - dz) / (1f - dz), 0f, 1f);
        float dirX = rawDx / len;
        float dirY = rawDy / len;

        return new StickOutput(dirX * scaled, dirY * scaled, scaled, false);
    }
}
```
**Aplicação:**
- `ItemUseClassifier`: recebe `readonly record struct ItemUseFacts(...)` e `AimUseMode`, retorna `AimUseMode` efetivo (`AimOnly` ou `AimAndUse`), com fallback seguro `AimOnly` para itens desconhecidos/consumíveis sem dano/ferramenta/bloco (`D-03`).
- `CooldownMath`: recebe `int remainingTicks, int baselineTicks`, retorna fração `0f..1f`, `int seconds` (`ceil(remaining / 60f)`), e índice `0..7` para `CooldownRadial_0..7`, protegendo `<= 0` e `remaining > baseline`.

---

### `Domain/Hud/MovementStickLogic.cs` (service, event-driven)

**Analog:** `Domain/Input/GestureRecognizer.cs`

**Padrão de limiares constantes, janela temporal e `Reset()`** (`Domain/Input/GestureRecognizer.cs`, linhas 24-29 e 226-237):
```csharp
public sealed class GestureRecognizer
{
    public const float BaseDragThresholdDp = 14f;
    public const double DoubleTapWindowMs = 300.0;
    public const float BaseDoubleTapRadiusDp = 42f;
    public const float BasePinchDeadzoneDp = 4f;
```
```csharp
    public void Reset()
    {
        _states.Clear();
        _hasLastTap = false;
        _hasPinchBaseline = false;
        _lastPinchDistance = 0f;
    }

    private static float SanitizeScale(float scale) =>
        float.IsFinite(scale)
            ? Math.Clamp(scale, CoordinateMapper.MinResponsiveScale, CoordinateMapper.MaxResponsiveScale)
            : 1f;
```
**Aplicação:** reutilizar `JoystickKinematics.Evaluate` internamente (não duplicar cálculo de deadzone/normalização!), adicionar constantes de swipe-up (`y <= -0.60f`), swipe-down (`y >= 0.70f`) e janela de double-tap lateral (`300.0` ms) com pulso `neutral -> dir -> neutral -> dir` para disparar `Player.doubleTapCardinalTimer` vanilla (`D-02`).

---

### `Domain/Input/InputIntent.cs` *(modify)* (model, transform)

**Analog:** `Domain/Input/InputIntent.cs` (self)

**Código atual** (linhas 1-13):
```csharp
namespace tModMobile.Domain.Input;

public readonly record struct InputIntent(
    float MoveX,
    float MoveY,
    bool JumpHeld,
    bool JumpPressed,
    bool UseItemHeld,
    float AimX,
    float AimY)
{
    public static InputIntent Empty => default;
}
```
**Chamadores existentes (100% do repo):** `Core/Touch/TouchEngineSystem.cs` (linhas 33, 63, 89 — apenas `InputIntent.Empty`) e `Core/Input/MobileControlPlayer.cs` (linha 16 — `TouchEngineSystem.CurrentIntent`). Logo, adicionar campos `DropPlatformHeld`, `DashDirection` (ou `MoveLeft/Right/Up/Down`), `GrappleFired`, `GrappleAimX/Y`, `InteractPressed`, `SmartCursorPressed`, `LockOnPressed`, `QuickHealPressed`, `QuickManaPressed`, `QuickBuffPressed`, `QuickMountPressed`, `SelectedHotbarSlot` (`-1` = sem troca), `AutoSwingPulse` com defaults opcionais ou atualização direta dos únicos 2 chamadores.

---

### `Domain/Input/GestureRecognizer.cs` *(modify)* (service, event-driven)

**Analog:** `Domain/Input/GestureRecognizer.cs` (self)

**Trecho exato do bug latente a corrigir** (linhas 174-198):
```csharp
    public float ComputePinchDelta(IReadOnlyCollection<ActiveFinger> worldFingers, float responsiveScale)
    {
        float scale = SanitizeScale(responsiveScale);
        int count = 0;
        ActiveFinger first = default;
        ActiveFinger second = default;

        foreach (ActiveFinger finger in worldFingers)
        {
            if (finger.Owner != TouchLayer.World && finger.Owner != TouchLayer.Map)
                continue;

            if (count == 0)
                first = finger;
            else if (count == 1)
                second = finger;
            else
            {
                _hasPinchBaseline = false;
                return 0f;
            }

            count++;
        }
```
**Aplicação:** adicionar parâmetro opcional `TouchLayer targetLayer = TouchLayer.World` (ou sobrecarga) filtrando `finger.Owner != targetLayer`, mantendo compatibilidade com os testes existentes de `GestureRecognizerTests.cs` (linhas 81-107). Separar baseline por camada se `World` e `Map` puderem alternar rapidamente (ex.: resetar `_hasPinchBaseline` quando `targetLayer != _lastPinchLayer`). Também adicionar `#nullable enable` no topo para eliminar os 2 warnings `CS8632` observados no CI da Fase 1 (`01-02-SUMMARY.md`).

---

### `Core/Assets/HudAtlas.cs` (provider, file-I/O)

**Analog:** `Core/Touch/SdlTouchBridge.cs` *(lifecycle/availability guard only — `ModContent.Request`/`LoadItem` sem analog no repo; ver `No Analog Found` e `02-RESEARCH.md` Code Example 5)*

**Padrão de inicialização segura e estado `IsAvailable`** (`Core/Touch/SdlTouchBridge.cs`, linhas 19-39):
```csharp
    public bool IsAvailable => _isRegistered;

    public void Initialize()
    {
        if (Main.dedServ || _isRegistered)
            return;
        ...
    }
```
**Aplicação:** expor `Load()` (com `ModContent.Request<Texture2D>("tModMobile/Assets/Textures/MobileHudAtlas", AssetRequestMode.AsyncLoad)` — **nunca** `ImmediateLoad`), `Unload()` (limpar referência estática + flag `_loggedMissing`), `Texture2D? Texture`, `GetItemTexture(int itemType)` (guard `itemType > 0 && itemType < TextureAssets.Item.Length` + `Main.instance.LoadItem(itemType)` apenas se `!asset.IsLoaded`), e strings cacheadas (`"0s".."120s"` e stacks) para zero alocação por frame.

---

### `Core/HUD/HudRuntimeBridge.cs` (service, event-driven)

**Analogs:** `Core/Touch/TouchEngineSystem.cs` + `Domain/Input/FingerRouter.cs`

**Padrão de mapa de posse por `fingerId` e `Reset()`** (`Domain/Input/FingerRouter.cs`, linhas 17 e 66-74, 111):
```csharp
    private readonly Dictionary<long, ActiveFinger> _active = new();
```
```csharp
            case TouchPhase.Up:
            case TouchPhase.Cancel:
            default:
            {
                if (_active.Remove(evt.FingerId, out ActiveFinger removed))
                    return removed.Owner;

                return TouchLayer.World;
            }
```
```csharp
    public void Reset() => _active.Clear();
```
**Padrão de integração com buffers reutilizáveis e `HitTest`** (`Core/Touch/TouchEngineSystem.cs`, linhas 23-27 e 157-166):
```csharp
    private static readonly List<RawTouchEvent> TouchBuffer = new();
    private static readonly List<RawPointerEvent> PointerBuffer = new();
    private static readonly List<GestureEvent> LongPressBuffer = new();
    private static readonly HashSet<long> DownThisTick = new();
```
```csharp
    private static TouchLayer HitTest(PointF screenPos, bool overlayVisible)
    {
        if (overlayVisible && HudClaimTestRect.Width > 0f && HudClaimTestRect.Height > 0f &&
            HudClaimTestRect.Contains(screenPos.X, screenPos.Y))
        {
            return TouchLayer.Hud;
        }

        return Main.gameMenu ? TouchLayer.Ui : TouchLayer.World;
    }
```
**Aplicação:** manter `Dictionary<long, HudControlId> _fingerControls` (permite movimento + aim + jump + hotbar simultâneos sem cross-talk), chamar `HudLayoutBuilder` + `HudVisibilityPolicy.ShouldShowGameplayHud`, processar `World` pinch-to-zoom e `Map` tap/pan/pinch (inicializando `Main.mapFullscreenPos = player.Center / 16f` se `< 0`), aplicar `Triggers.Current` (antes de `doubleTapCardinalTimer` e `Confused`), gerenciar override de sessão `AimUseMode`/`AutoSwing`/`HotbarExpanded`, e fallback leve de Lock-On (`npc.CanBeChasedBy()`). Zero alocação por frame (reutilizar listas/buffers).

---

### `Core/HUD/MobileHudRenderer.cs` (component, transform)

**Analog:** `Core/Debug/DiagnosticOverlaySystem.cs` *(**NÃO** copiar `TextureAssets.MagicPixel.Value` da linha 100 nem `invUi` da linha 98!)*

**Padrão de font clamp, `ToRect` e verificação de `ViewportSnapshot`** (`Core/Debug/DiagnosticOverlaySystem.cs`, linhas 90-103 e 202-206):
```csharp
    private static void DrawOverlay(SpriteBatch spriteBatch, bool uiScaled)
    {
        ViewportSnapshot vp = TouchEngineSystem.CurrentViewport;
        if (vp.ScreenWidth <= 0f || vp.ScreenHeight <= 0f)
            return;

        float scale = TouchEngineSystem.CurrentResponsiveScale;
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float invUi = uiScaled && vp.MainUiScale > 0.01f ? 1f / vp.MainUiScale : 1f;

        Texture2D pixel = TextureAssets.MagicPixel.Value; // <-- NÃO COPIAR em Core/HUD/ (usar MobileHudAtlas.png!)
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float textScale = Math.Clamp(0.85f * scale, 0.45f, 2.0f) * invUi;
```
```csharp
    private static Rectangle ToRect(RectF r, float invUi) => new(
        (int)MathF.Round(r.X * invUi),
        (int)MathF.Round(r.Y * invUi),
        Math.Max(0, (int)MathF.Round(r.Width * invUi)),
        Math.Max(0, (int)MathF.Round(r.Height * invUi)));
```
**Padrão de `SpriteBatch` em `finally`** (`Core/Debug/DiagnosticOverlaySystem.cs`, linhas 71-87 — adaptado em `MobileHudRenderer` para `End()` antes e restauração no `finally` conforme `02-RESEARCH.md` Code Example 3 porque `Main.spriteBatch` já está aberto em `LegacyGameInterfaceLayer`):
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
            DrawOverlay(Main.spriteBatch, uiScaled: false);
        }
        finally
        {
            if (begun)
                Main.spriteBatch.End();
        }
```
**Aplicação:** renderizar toda a HUD em **um único batch `SamplerState.PointClamp`** com `Matrix.Identity` (`InterfaceScaleType.None`, portanto sem `invUi`!), usando apenas células de `HudAtlasMap` + ícones vanilla `TextureAssets` + `FontAssets.MouseText.Value` com clamp tipográfico `[0.45f, 2.0f]`. Aplicar fórmula de alpha de `02-UI-SPEC.md` (`fill = opacity`, `border = min(1f, opacity + 0.20f)`). **Proibido** referenciar `MagicPixel` em `Core/HUD/`.

---

### `Core/HUD/MobileHudSystem.cs` (controller, event-driven)

**Analogs:** `Core/Debug/DiagnosticOverlaySystem.cs` + `Core/Touch/SdlTouchBridge.cs`

**Padrão `ModSystem` (`Load`, `Unload`, `ModifyInterfaceLayers`)** (`Core/Debug/DiagnosticOverlaySystem.cs`, linhas 16-55):
```csharp
public sealed class DiagnosticOverlaySystem : ModSystem
{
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
        TouchEngineSystem.HudClaimTestRect = default;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int mouseTextIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Mouse Text", StringComparison.Ordinal));
        int insertIndex = mouseTextIndex >= 0 ? mouseTextIndex + 1 : layers.Count;
        // NOTE Fase 2 HUD: usar `mouseTextIndex` (ANTES de "Vanilla: Mouse Text") e `InterfaceScaleType.None`!
```
**Padrão defensivo para chamadas `SDL.*`** (`Core/Touch/SdlTouchBridge.cs`, linhas 42-55 e 83-91):
```csharp
    public void SetTouchMouseSuppression(bool suppress)
    {
        if (!_isRegistered || _lastSuppressed == suppress)
            return;

        try
        {
            SDL.SDL_SetHint(SDL.SDL_HINT_TOUCH_MOUSE_EVENTS, suppress ? "0" : "1");
            _lastSuppressed = suppress;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or TypeLoadException)
        {
        }
    }
```
**Aplicação:**
- Registrar/desregistrar `On_Main.DrawCursor` e `On_Main.DrawThickCursor` (métodos **static** em Terraria 1.4.4 — sem parâmetro `Main self`, ver `02-RESEARCH.md` Code Example 4) e `HudAtlas.Load()`/`Unload()`.
- Inserir `"tModMobile: Gameplay HUD"` **antes** de `"Vanilla: Mouse Text"` com `InterfaceScaleType.None`.
- Sobrescrever `PostDrawFullscreenMap(ref string mouseText)` para desenhar o botão `X` sem tocar em `Main.DrawMap` (preservando `ModMapLayer`, `D-15`).
- Incluir `public static bool ForceShowVirtualCursor { get; set; }` (`D-17`, gancho futuro da Fase 4) e `SyncNativeCursor(bool hide)` usando o `catch` tipado acima + restauração garantida em `Unload()`.

---

### `Core/Input/InputInjector.cs` *(modify)* (service, event-driven)

**Analog:** `Core/Input/InputInjector.cs` (self)

**Trecho atual a estender** (linhas 25-39 e 83-100):
```csharp
    public void Update(bool hasPrimaryUnclaimed, PointF primaryScreenPos, bool hasHudClaim)
    {
        if (hasHudClaim && !Main.gameMenu && Main.LocalPlayer != null)
            Main.LocalPlayer.mouseInterface = true;

        if (_quickTapHoldFrame)
        {
            WriteCursor(_lastX, _lastY);
            SetMouseLeft(pressed: true, justPressed: true);
            _isPressed = true;
            _pendingRelease = false;
            _quickTapHoldFrame = false;
            return;
        }
```
```csharp
    private static void SetMouseLeft(bool pressed, bool justPressed)
    {
        // In Terraria, mouseLeftRelease is true on the leading edge of a press (!oldMouseLeft),
        // so buttons check (Main.mouseLeft && Main.mouseLeftRelease) to fire once per click.
        Main.mouseLeft = pressed;
        Main.mouseLeftRelease = !pressed || justPressed;
        PlayerInput.Triggers.Current.MouseLeft = pressed;
        PlayerInput.Triggers.Old.MouseLeft = pressed && !justPressed;
    }
```
**Aplicação:** adicionar parâmetro/modo `suppressWorldClick` (quando `worldFingerCount >= 2` ou pinch em andamento, ou qualquer dedo em `TouchLayer.Map`) para liberar `mouseLeft`/`mouseRight`/scroll sintéticos sem cancelar `mouseInterface = true`.

---

### `Core/Input/MobileControlPlayer.cs` *(modify)* (controller, event-driven)

**Analog:** `Core/Input/MobileControlPlayer.cs` (self)

**Código atual** (linhas 1-19):
```csharp
using Terraria;
using Terraria.ModLoader;
using tModMobile.Common.Config;
using tModMobile.Core.Touch;
using tModMobile.Domain.Input;

namespace tModMobile.Core.Input;

public sealed class MobileControlPlayer : ModPlayer
{
    public override void SetControls()
    {
        if (Main.dedServ || !ModContent.GetInstance<MobileConfig>().Enabled)
            return;

        InputIntent intent = TouchEngineSystem.CurrentIntent;
        _ = intent;
    }
}
```
**Aplicação:** consumir `TouchEngineSystem.CurrentIntent` (apenas em `TouchMode` e quando `Player.whoAmI == Main.myPlayer`) para complementos que pertencem a `SetControls()`: `Player.selectedItem`, `Player.controlDown` (swipe-down, somente se `!Player.frozen && !Player.stoned && !Player.webbed`), e pulso `Player.releaseUseItem = true` + `Player.controlUseItem = true` para auto-swing em itens `!autoReuse && !channel` (`D-04`). Movimento direcional, double-tap dash, `Confused`, `Quick*` e `Grapple` vão via `PlayerInput.Triggers.Current` em `PostUpdateInput()`!

---

### `Core/Touch/TouchEngineSystem.cs` *(modify)* (controller, event-driven)

**Analog:** `Core/Touch/TouchEngineSystem.cs` (self)

**Trecho exato a integrar** (linhas 131-145 e 157-166):
```csharp
        if (ModeManager.IsTouchMode && !(PlayerInput.UsingGamepad && TouchBuffer.Count == 0 && Router.ActiveFingers.Count == 0))
        {
            bool hasPrimary = Router.TryGetPrimaryUnclaimedFinger(out ActiveFinger primary);
            bool hasHudClaim = Router.HasClaimedLayer(TouchLayer.Hud) || Router.HasClaimedLayer(TouchLayer.Editor);
            if (!hasPrimary && hadQuickTap)
                Injector.NotifyQuickTap(quickTapPos);

            Injector.Update(hasPrimary, primary.CurrentScreen, hasHudClaim);
        }
        else
        {
            Injector.ReleaseAll();
        }
```
```csharp
    private static TouchLayer HitTest(PointF screenPos, bool overlayVisible)
    {
        if (overlayVisible && HudClaimTestRect.Width > 0f && HudClaimTestRect.Height > 0f &&
            HudClaimTestRect.Contains(screenPos.X, screenPos.Y))
        {
            return TouchLayer.Hud;
        }

        return Main.gameMenu ? TouchLayer.Ui : TouchLayer.World;
    }
```
**Aplicação:**
- Incluir `|| Router.HasClaimedLayer(TouchLayer.Map)` em `hasHudClaim`.
- Integrar `HudRuntimeBridge` no ciclo de `PostUpdateInput()` (rotas `Hud`/`Map`, `World` pinch-to-zoom, `CurrentIntent`, escrita de `Triggers.Current` + `Main.mouseX/Y`, e sync de ocultação de cursor `D-17`).
- Passar `suppressWorldClick` ao `Injector.Update(...)` e não disparar `NotifyQuickTap` para dedos que participaram de pinch ou mapa.
- Resetar `HudRuntimeBridge` em `Unload()` e quando `!config.Enabled`.

---

### `Common/Config/MobileConfig.cs` *(modify)* (config, CRUD)

**Analog:** `Common/Config/MobileConfig.cs` (self)

**Código atual** (linhas 1-29):
```csharp
using System.ComponentModel;
using Terraria.ModLoader.Config;

namespace tModMobile.Common.Config;

public class MobileConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ClientSide;

    [DefaultValue(true)]
    public bool Enabled { get; set; } = true;

    [DefaultValue(450)]
    [Range(200, 1000)]
    public int LongPressMs { get; set; } = 450;

    [DefaultValue(4.0f)]
    [Range(0f, 15f)]
    [Increment(0.5f)]
    public float SafeMarginHorizontalPercent { get; set; } = 4.0f;

    [DefaultValue(3.0f)]
    [Range(0f, 15f)]
    [Increment(0.5f)]
    public float SafeMarginVerticalPercent { get; set; } = 3.0f;

    [DefaultValue(false)]
    public bool ShowDiagnosticOverlay { get; set; } = false;
}
```
**Aplicação:** manter `ConfigScope.ClientSide` e adicionar somente os 7 campos ativos da Fase 2 (`ControlsOpacity = 0.65f` `[Range(0.2f, 1.0f)]` `[Increment(0.05f)]`, `MovementStickMode = Dynamic`, `AimUseMode = ByItemType`, `AutoSwingEnabled = true`, `HotbarOrientation = Horizontal`, `GrappleMode = AimAndRelease`, `ShowZoomButtons = false`), usando os enums de `tModMobile.Domain.Hud`.

---

### `build.txt` *(modify)* (config, file-I/O) & `.github/workflows/build.yml` *(modify)* (config, batch)

**Analog:** self

**`build.txt` (linhas 5-8):**
```text
side = Client
hideCode = false
hideResources = false
includeSource = true
buildIgnore = ENVIRONMENT.md, GEMINI.md, .planning/*, .github/*, tests/*, *.csproj, *.sln, .git/*, bin/*, obj/*, README.md
```
-> Acrescentar `, scripts/*` em `buildIgnore`.

**`.github/workflows/build.yml` (linhas 65-79):**
```yaml
      - name: Sanity-check client-side contract & buildIgnore
        run: |
          grep -qE '^side\s*=\s*Client\s*$' build.txt
          TARGETS=""
          for p in Common Core Domain tModMobile.cs; do
            [ -e "$p" ] && TARGETS="$TARGETS $p"
          done
          if [ -n "$TARGETS" ] && grep -rn "ModPacket" $TARGETS; then
            echo "ERROR: ModPacket found!"
            exit 1
          fi
          grep -qE '^buildIgnore\s*=.*ENVIRONMENT\.md' build.txt
          grep -qE '^buildIgnore\s*=.*\.planning/\*' build.txt
          grep -qE '^buildIgnore\s*=.*\.github/\*' build.txt
          grep -qE '^buildIgnore\s*=.*tests/\*' build.txt
```
-> Acrescentar checks: `grep -qE '^buildIgnore\s*=.*scripts/\*' build.txt` e falha caso `grep -rn "MagicPixel" Core/HUD/` encontre ocorrência (além de opcionalmente validar assinatura/IHDR do `Assets/Textures/MobileHudAtlas.png`).

---

### Testes xUnit (`tests/tModMobile.Domain.Tests/*`)

**Padrão geral:** `namespace tModMobile.Domain.Tests;`, `using Xunit;`, sem mocks (domínio puro), `[Fact]` para cenários sequenciais/bordas e `[Theory]`/`[InlineData]` para matrizes de resolução ou classificação.

- **`GestureRecognizerTests.cs` *(modify)*** — estender o padrão de `ComputePinchDelta_InitializesDeltaAndResetsWhenCountChanges` (linhas 81-107) para validar isolamento entre `TouchLayer.World` e `TouchLayer.Map`.
- **`HudVisibilityPolicyTests.cs`** — copiar estilo de `InputModePolicyTests.cs` (linhas 1-77), cobrindo as 7 condições de auto-hide (`D-16`) + caso positivo com HUDs passivas de mods.
- **`HudLayoutBuilderTests.cs`** — copiar `[Theory]` multi-resolução de `CoordinateMapperTests.cs` (linhas 8-30: `1600x720`, `1800x810`, `2000x900`, `2200x990`, `2400x1080`), verificando confinamento em `CurrentSafeArea`, zero sobreposição no Action Arc e tamanhos mínimos (`44dp`/`36dp`), Horizontal vs Vertical, e colapso da Hotbar.
- **`ItemUseClassifierTests.cs` & `CooldownMathTests.cs`** — copiar estilo de `JoystickKinematicsTests.cs` (linhas 1-59: `[Fact]` + `[Theory]` com `[InlineData]` para edge cases e inputs inválidos).
- **`MovementStickLogicTests.cs`** — copiar estilo sequencial com timestamps `double` de `GestureRecognizerTests.cs` (linhas 9-79) para validar deadzone, dinâmico vs fixo, swipe-up/hold-up, swipe-down e double-tap lateral dentro/fora de `300ms`.

## Shared Patterns

### 1. `#nullable enable` no topo de arquivos novos com `?`
**Source:** observado em `01-02-SUMMARY.md` (`CS8632` em `Domain/Input/GestureRecognizer.cs` linhas 77, 115)
**Apply to:** todos os novos `.cs` em `Domain/` e `Core/` que usarem tipos anuláveis (`Texture2D?`, `FingerState?`, etc.), porque o compilador Roslyn do tModLoader roda sem nullable global por padrão.

### 2. Guarda `Main.dedServ` e `MobileConfig.Enabled`
**Source:** `Core/Debug/DiagnosticOverlaySystem.cs` (linhas 20, 28, 44-45), `Core/Input/MobileControlPlayer.cs` (linha 13), `Core/Touch/TouchEngineSystem.cs` (linhas 41, 49, 76, 80)
**Apply to:** todos os hooks de `Core/Assets/`, `Core/HUD/`, `Core/Input/` e `Core/Touch/`.
```csharp
if (Main.dedServ)
    return;

MobileConfig config = ModContent.GetInstance<MobileConfig>();
if (!config.Enabled)
    return;
```

### 3. Restauro garantido em `Unload()` e `try/catch` tipado para SDL2
**Source:** `Core/Touch/SdlTouchBridge.cs` (linhas 35, 52, 71-95) e `Core/Touch/TouchEngineSystem.cs` (linhas 47-67)
**Apply to:** `MobileHudSystem` (`On_Main.DrawCursor`, `On_Main.DrawThickCursor`, `IsMouseVisible`, `SDL.SDL_ShowCursor`), `HudAtlas` e `HudRuntimeBridge`. Sempre restaurar estado global/nativo no `Unload()` e no retorno a `InputMode.MouseKeyboard`.

### 4. Disciplina Pure Domain & Client-Side Strict
**Source:** `tests/tModMobile.Domain.Tests/tModMobile.Domain.Tests.csproj` (linha 10) e `.github/workflows/build.yml` (linhas 67-79)
**Apply to:** todo arquivo em `Domain/Hud/` (zero imports de `Terraria`/`Microsoft.Xna`/`SDL2`) e todo código em `Common/`/`Core/` (zero `ModPacket`, `side = Client`, `ConfigScope.ClientSide`).

### 5. Zero `MagicPixel` e Zero Alocação no `Draw()`
**Source:** `02-CONTEXT.md` (`D-06`), `02-UI-SPEC.md` (`## Atlas & Sprite Layout Contract`), `02-RESEARCH.md`
**Apply to:** `Core/HUD/*`. Usar apenas `MobileHudAtlas.png` (inclusive `WhitePixel` e `GrapplePreviewDot`) + `TextureAssets` + strings pré-cacheadas (`"0s".."120s"`). Reutilizar `DiagnosticOverlaySystem.cs` **somente** para estrutura de `ModSystem`/`ToRect`/`textScale`, **nunca** para `MagicPixel` ou `invUi`.

### 6. Escala Responsiva & Safe Area em `%` (Sem Dupla Escala `Main.UIScale`)
**Source:** `Domain/Input/CoordinateMapper.cs` (linhas 21-58) + `Core/Touch/TouchEngineSystem.cs` (linhas 96-97)
**Apply to:** `HudLayoutBuilder`, `MobileHudRenderer`, `HudRuntimeBridge`, e botão `X` em `PostDrawFullscreenMap`. Desenhar em `InterfaceScaleType.None` com `Matrix.Identity`.

## No Analog Found

Arquivos sem analog próximo no repositório (o planner deve seguir `02-RESEARCH.md` e `02-UI-SPEC.md`):

| File | Role | Data Flow | Reason |
|------|------|-----------|--------|
| `scripts/generate_hud_atlas.py` | utility (script Python 3 stdlib) | file-I/O / batch | Nenhum script Python existe ainda; copiar `write_png_rgba` de `02-RESEARCH.md` (Code Example 1) + células de `02-UI-SPEC.md` |
| `Assets/Textures/MobileHudAtlas.png` | asset (PNG 256×256 RGBA) | file-I/O | Nenhum asset gráfico existe ainda; será gerado por `scripts/generate_hud_atlas.py` e commitado |
| `Core/Assets/HudAtlas.cs` *(parcial: APIs tML)* | provider (asset cache) | file-I/O | Guarda/ciclo de vida segue `SdlTouchBridge.cs`, mas `ModContent.Request<Texture2D>(..., AsyncLoad)` e `Main.instance.LoadItem` não têm analog — usar `02-RESEARCH.md` (Code Example 5) |
| `Core/HUD/MobileHudSystem.cs` *(parcial: cursor & mapa)* | controller (`ModSystem`) | event-driven | `On_Main.DrawCursor`, `On_Main.DrawThickCursor` e `PostDrawFullscreenMap` não têm analog — usar `02-RESEARCH.md` (Code Example 4) |
| `Localization/en-US_Mods.tModMobile.hjson` *(opcional)* | config (i18n) | file-I/O | Não existe pasta `Localization/` no repo; opcional conforme Assumption A7 de `02-RESEARCH.md` |

## Metadata

**Analog search scope:** todo o repositório rastreado (`/root/repo/tmod-mobile`: `Common/`, `Core/`, `Domain/`, `tests/tModMobile.Domain.Tests/`, `.github/workflows/`, raiz)
**Files scanned:** 21 arquivos-fonte/config/teste rastreados (100% do código do mod)
**Pattern extraction date:** 2026-12-25
