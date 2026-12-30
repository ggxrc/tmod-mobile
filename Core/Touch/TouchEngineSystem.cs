using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;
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

namespace tModMobile.Core.Touch;

public sealed class TouchEngineSystem : ModSystem
{
    private static readonly SdlTouchBridge Bridge = new();
    private static readonly PointerFallbackSource Fallback = new();
    private static readonly InputModeManager ModeManager = new();
    private static readonly FingerRouter Router = new();
    private static readonly GestureRecognizer Gestures = new();
    internal static readonly InputInjector Injector = new();

    public static readonly HudRuntimeBridge HudBridge = new();

    private static readonly List<RawTouchEvent> TouchBuffer = new();
    private static readonly List<RawPointerEvent> PointerBuffer = new();
    private static readonly List<GestureEvent> LongPressBuffer = new();
    private static readonly HashSet<long> DownThisTick = new();

    public static bool IsModEnabled { get; private set; }
    public static bool IsTouchActive { get; private set; }
    public static bool IsTelemetryEnabled { get; private set; }
    internal static event Action<bool>? TouchModeChanged;

    public static InputMode CurrentMode { get; private set; } = InputMode.MouseKeyboard;
    public static ViewportSnapshot CurrentViewport { get; private set; }
    public static RectF CurrentSafeArea { get; private set; }
    public static float CurrentResponsiveScale { get; private set; } = 1f;
    public static float CurrentUiScaleFactor { get; private set; } = 1f;
    public static IReadOnlyCollection<ActiveFinger> ActiveFingers => Router.ActiveFingers;
    public static InputIntent CurrentIntent { get; private set; } = InputIntent.Empty;
    public static GestureEvent LatestGesture { get; private set; }
    public static bool BridgeAvailable => Bridge.IsAvailable;
    public static GameTime LastGameTime { get; private set; } = new();
    public static bool HasUnclaimedWorldUse { get; private set; }

    private static (bool GameMenu, int MenuMode, Type? MenuUiStateType, bool Inventory, bool Map, bool Editor, bool InGameUi, bool TouchMode, int ProfileIndex, bool WindowActive, bool AtlasLoaded, int ScreenW, int ScreenH, float MarginH, float MarginV, CameraCutoutSide CutoutSide) _lastContextKey;
    private static int _contextGeneration;

    public static void SyncConfigFlags(MobileConfig? config)
    {
        bool enabled = config?.Enabled ?? false;
        bool showDiag = config?.ShowDiagnosticOverlay ?? false;
        bool wasTouchActive = IsTouchActive;

        ModeGateState gate = RuntimeModeGate.Evaluate(enabled, CurrentMode, showDiag);
        IsModEnabled = gate.IsModEnabled;
        IsTouchActive = gate.IsTouchActive;
        IsTelemetryEnabled = gate.IsTelemetryEnabled;

        if (wasTouchActive != IsTouchActive)
        {
            CancelContext();
            ModeManager.SyncSuppression(Bridge, enabled);
            if (!IsTouchActive && config != null)
                UniversalModUiSystem.ApplyExternalInput(config, false);
            TouchModeChanged?.Invoke(IsTouchActive);
        }
    }

    public static void CancelContext()
    {
        _contextGeneration++;
        Router.CancelAll();
        DownThisTick.Clear();
        Gestures.Reset();
        HudBridge.Reset();
        Injector.ReleaseAll();
        TouchControlsEditorSystem.ResetContext();
        MobileInventorySystem.ResetContext();
        UniversalModUiSystem.ResetContext();
        MobileMainMenuSystem.ResetContext();
        CurrentIntent = InputIntent.Empty;
        LatestGesture = default;
        HasUnclaimedWorldUse = false;
    }

    private static (bool, int, Type?, bool, bool, bool, bool, bool, int, bool, bool, int, int, float, float, CameraCutoutSide) CaptureContextKey(MobileConfig config) => (
        Main.gameMenu,
        Main.gameMenu ? Main.menuMode : -1,
        Main.gameMenu ? Main.MenuUI?.CurrentState?.GetType() : null,
        Main.playerInventory,
        Main.mapFullscreen,
        TouchControlsEditorSystem.IsEditorOpen,
        Main.InGameUI?.CurrentState != null || Main.ingameOptionsWindow,
        ModeManager.IsTouchMode,
        TouchControlsEditorSystem.Profiles.ActiveIndex,
        Main.instance?.IsActive ?? true,
        HudAtlas.IsLoaded,
        PlayerInput.RealScreenWidth > 0 ? PlayerInput.RealScreenWidth : Main.screenWidth,
        PlayerInput.RealScreenHeight > 0 ? PlayerInput.RealScreenHeight : Main.screenHeight,
        config.SafeMarginHorizontalPercent,
        config.SafeMarginVerticalPercent,
        CoordinateMapper.ResolveCameraCutoutSide(config.CameraSafeSide, Bridge.DetectCameraCutoutSide()));

    public override void Load()
    {
        if (Main.dedServ)
            return;

        Bridge.Initialize();
        HudAtlas.Load();
    }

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
        IsModEnabled = false;
        IsTouchActive = false;
        IsTelemetryEnabled = false;
        TouchModeChanged = null;
        CurrentResponsiveScale = 1f;
        CurrentUiScaleFactor = 1f;
    }

    public override void UpdateUI(GameTime gameTime)
    {
        LastGameTime = gameTime;
    }

    public override void PostUpdateInput()
    {
        if (Main.dedServ)
            return;

        MobileConfig config = ModContent.GetInstance<MobileConfig>();
        if (!config.Enabled)
        {
            if (IsModEnabled || IsTouchActive || IsTelemetryEnabled)
            {
                bool wasTouchActive = IsTouchActive;
                IsModEnabled = false;
                IsTouchActive = false;
                IsTelemetryEnabled = false;
                CurrentMode = InputMode.MouseKeyboard;
                CancelContext();
                ModeManager.Reset();
                Bridge.SetTouchMouseSuppression(false);
                Fallback.Reset();
                UniversalModUiSystem.ApplyExternalInput(config, false);
                if (wasTouchActive)
                    TouchModeChanged?.Invoke(false);
            }
            return;
        }

        bool prevTouchActive = IsTouchActive;

        Bridge.DrainPointerEvents(PointerBuffer);
        float w = PlayerInput.RealScreenWidth > 0 ? PlayerInput.RealScreenWidth : Main.screenWidth;
        float h = PlayerInput.RealScreenHeight > 0 ? PlayerInput.RealScreenHeight : Main.screenHeight;
        float responsiveScale = CoordinateMapper.ComputeResponsiveScale(h);

        ModeManager.ApplyPreference(config.InputPreference);
        foreach (RawPointerEvent pointerEvent in PointerBuffer)
            ModeManager.OnPointerEvent(pointerEvent, responsiveScale);

        if (Bridge.IsAvailable)
            Bridge.DrainTouchEvents(TouchBuffer);
        else if (config.InputPreference == InputPreference.Touch)
            Fallback.Poll(TouchBuffer, Environment.TickCount64);
        else
            TouchBuffer.Clear();

        if (config.InputPreference == InputPreference.Auto)
        {
            foreach (RawTouchEvent touchEvent in TouchBuffer)
                ModeManager.OnTouchEvent(touchEvent);
        }

        CurrentMode = ModeManager.CurrentMode;
        ModeGateState gate = RuntimeModeGate.Evaluate(config.Enabled, CurrentMode, config.ShowDiagnosticOverlay);
        IsModEnabled = gate.IsModEnabled;
        IsTouchActive = gate.IsTouchActive;
        IsTelemetryEnabled = gate.IsTelemetryEnabled;

        if (prevTouchActive != IsTouchActive)
        {
            CancelContext();
            ModeManager.SyncSuppression(Bridge, config.Enabled);
            if (!IsTouchActive)
                UniversalModUiSystem.ApplyExternalInput(config, false);
            TouchModeChanged?.Invoke(IsTouchActive);
        }

        if (!IsTouchActive)
        {
            if (IsTelemetryEnabled || TouchControlsEditorSystem.IsEditorOpen)
            {
                float zoom = Main.GameViewMatrix?.Zoom.X ?? 1f;
                float gravDir = (!Main.gameMenu && Main.LocalPlayer != null) ? Main.LocalPlayer.gravDir : 1f;
                CurrentViewport = new ViewportSnapshot(w, h, Main.UIScale, zoom, Main.screenPosition.X, Main.screenPosition.Y, gravDir);
                CurrentResponsiveScale = responsiveScale;
                CurrentUiScaleFactor = NativeUiScaleMath.ComputeUnifiedModScale(responsiveScale, Main.UIScale);
                CameraCutoutSide cutout = CoordinateMapper.ResolveCameraCutoutSide(config.CameraSafeSide, Bridge.DetectCameraCutoutSide());
                CurrentSafeArea = CoordinateMapper.ComputeSafeArea(w, h, config.SafeMarginHorizontalPercent, config.SafeMarginVerticalPercent, cutout);
            }
            return;
        }

        var contextKey = CaptureContextKey(config);
        if (contextKey != _lastContextKey)
        {
            _lastContextKey = contextKey;
            CancelContext();
        }

        float viewZoom = Main.GameViewMatrix?.Zoom.X ?? 1f;
        float viewGravDir = (!Main.gameMenu && Main.LocalPlayer != null) ? Main.LocalPlayer.gravDir : 1f;

        CurrentViewport = new ViewportSnapshot(w, h, Main.UIScale, viewZoom, Main.screenPosition.X, Main.screenPosition.Y, viewGravDir);
        CurrentResponsiveScale = responsiveScale;
        CurrentUiScaleFactor = NativeUiScaleMath.ComputeUnifiedModScale(CurrentResponsiveScale, Main.UIScale);
        CameraCutoutSide cutoutSide = CoordinateMapper.ResolveCameraCutoutSide(config.CameraSafeSide, Bridge.DetectCameraCutoutSide());
        CurrentSafeArea = CoordinateMapper.ComputeSafeArea(w, h, config.SafeMarginHorizontalPercent, config.SafeMarginVerticalPercent, cutoutSide);

        float hudScale = NativeUiScaleMath.ComputeUnifiedHudScale(CurrentResponsiveScale, Main.UIScale, config.ControlsScale);
        HudBridge.UpdateLayoutAndVisibility(CurrentViewport, CurrentSafeArea, hudScale, config, ModeManager.IsTouchMode);

        DownThisTick.Clear();
        bool hadQuickTap = false;
        PointF quickTapPos = default;

        foreach (RawTouchEvent touchEvent in TouchBuffer)
        {
            bool wasTouchMode = ModeManager.IsTouchMode;
            ModeManager.OnTouchEvent(touchEvent);
            if (ModeManager.IsTouchMode != wasTouchMode)
            {
                CurrentMode = ModeManager.CurrentMode;
                HudBridge.UpdateLayoutAndVisibility(CurrentViewport, CurrentSafeArea, hudScale, config, ModeManager.IsTouchMode);
            }

            PointF screenPos = CoordinateMapper.NormToScreen(touchEvent.NormX, touchEvent.NormY, w, h);

            if (Main.hideUI && !Main.gameMenu && !TouchControlsEditorSystem.IsEditorOpen)
            {
                if (touchEvent.Phase == TouchPhase.Up)
                    Main.hideUI = false;
                continue;
            }

            if (!Router.TryRoute(touchEvent, screenPos, ResolveTouchTarget, out ActiveFinger routed))
                continue;

            TouchTarget target = routed.Target;
            switch (target.Layer)
            {
                case TouchLayer.Editor:
                    TouchControlsEditorSystem.ProcessTouchEvent(touchEvent, screenPos);
                    break;

                case TouchLayer.Ui:
                    if (target.Id.StartsWith("inv:", StringComparison.Ordinal))
                    {
                        MobileInventorySystem.ProcessTouchEvent(touchEvent, screenPos, target.Id);
                    }
                    else if (target.Id.StartsWith("menu:", StringComparison.Ordinal))
                    {
                        MobileMainMenuSystem.ProcessTouchEvent(touchEvent, screenPos, target.Id);
                    }
                    else if (target.Id.StartsWith("modui:", StringComparison.Ordinal))
                    {
                        UniversalModUiSystem.ProcessTouchEvent(touchEvent, screenPos, target.Id);
                        if (!target.Consumed && Main.gameMenu)
                            MobileMainMenuSystem.ProcessTouchEvent(touchEvent, screenPos, target.Id);
                    }
                    else if (Main.gameMenu)
                    {
                        MobileMainMenuSystem.ProcessTouchEvent(touchEvent, screenPos, target.Id);
                    }
                    break;

                case TouchLayer.Hud:
                case TouchLayer.Map:
                    HudBridge.ProcessTouchEvent(touchEvent, screenPos, routed.Owner, target.ControlId, config);
                    break;
            }

            HudBridge.UpdateLayoutAndVisibility(CurrentViewport, CurrentSafeArea, hudScale, config, ModeManager.IsTouchMode);

            bool allowWorldClick = !HudBridge.SuppressWorldClick;
            if (!target.Consumed)
            {
                if (touchEvent.Phase == TouchPhase.Down &&
                    (routed.Owner == TouchLayer.Ui || (routed.Owner == TouchLayer.World && allowWorldClick)))
                {
                    DownThisTick.Add(touchEvent.FingerId);
                }
                else if (touchEvent.Phase == TouchPhase.Up && DownThisTick.Remove(touchEvent.FingerId) && allowWorldClick)
                {
                    hadQuickTap = true;
                    quickTapPos = screenPos;
                }

                if (Gestures.Update(touchEvent, screenPos, routed.Owner, CurrentResponsiveScale, config.LongPressMs, out GestureEvent gesture))
                {
                    LatestGesture = gesture;
                    HudBridge.OnGesture(gesture);
                }
            }
        }

        LongPressBuffer.Clear();
        Gestures.CheckLongPresses(Environment.TickCount64, CurrentResponsiveScale, config.LongPressMs, LongPressBuffer);
        if (LongPressBuffer.Count > 0)
            LatestGesture = LongPressBuffer[^1];

        CurrentMode = ModeManager.CurrentMode;
        ModeManager.SyncSuppression(Bridge, true);

        bool isGamepadIdle = PlayerInput.UsingGamepad && TouchBuffer.Count == 0 && Router.ActiveFingers.Count == 0;
        if (ModeManager.IsTouchMode && !isGamepadIdle)
        {
            bool hasPrimary = Router.TryGetPrimaryUnclaimedFinger(out ActiveFinger primary);
            bool hasWorldTouch = HudBridge.IsGameplayHudVisible &&
                hasPrimary &&
                primary.Owner == TouchLayer.World &&
                !HudBridge.SuppressWorldClick;
            bool worldQuickTap = HudBridge.IsGameplayHudVisible &&
                hadQuickTap &&
                !hasWorldTouch &&
                !HudBridge.SuppressWorldClick;

            HudBridge.ApplyTick(
                CurrentViewport,
                CurrentResponsiveScale,
                config,
                ModeManager.IsTouchMode,
                Router.ActiveFingers,
                Gestures,
                hasWorldTouch: hasWorldTouch,
                worldTouchScreen: hasWorldTouch ? primary.CurrentScreen : quickTapPos,
                worldQuickTap: worldQuickTap);
            CurrentIntent = HudBridge.LastIntent;

            if (HudBridge.SuppressWorldClick)
            {
                DownThisTick.Clear();
                hadQuickTap = false;
            }

            bool hasUiBlockingClaim =
                Router.HasClaimedLayer(TouchLayer.Editor) ||
                Router.HasClaimedLayer(TouchLayer.Map) ||
                (Router.HasClaimedLayer(TouchLayer.Hud) && HudBridge.HasUiBlockingClaim);

            if (HudBridge.IsGameplayHudVisible)
            {
                HasUnclaimedWorldUse = false;
                Injector.Update(
                    hasPrimaryUnclaimed: false,
                    primaryScreenPos: default,
                    hasUiBlockingClaim: hasUiBlockingClaim,
                    suppressWorldClick: HudBridge.SuppressWorldClick,
                    aimStickOwnsCursor: true,
                    suppressRightClick: HudBridge.SuppressRightClick,
                    suppressUnclaimedMouseLeft: false);
            }
            else
            {
                if (UniversalModUiSystem.HasActiveUiTouch)
                {
                    HasUnclaimedWorldUse = false;
                    if (hasUiBlockingClaim && !Main.gameMenu && Main.LocalPlayer != null)
                        Main.LocalPlayer.mouseInterface = true;
                }
                else
                {
                    if (!hasPrimary && hadQuickTap && !HudBridge.SuppressWorldClick)
                        Injector.NotifyQuickTap(quickTapPos);

                    HasUnclaimedWorldUse =
                        (hasPrimary && primary.Owner == TouchLayer.World) ||
                        (!hasPrimary && hadQuickTap && !HudBridge.SuppressWorldClick);

                    Injector.Update(
                        hasPrimary,
                        primary.CurrentScreen,
                        hasUiBlockingClaim,
                        suppressWorldClick: HudBridge.SuppressWorldClick,
                        aimStickOwnsCursor: HudBridge.AimStickActive,
                        suppressRightClick: HudBridge.SuppressRightClick,
                        suppressUnclaimedMouseLeft: WorldClickGate.ShouldSuppressMouseLeft(
                            ModeManager.IsTouchMode,
                            CurrentIntent.UseItemHeld || CurrentIntent.AutoSwingPulse,
                            hasPrimary,
                            hadQuickTap,
                            UniversalModUiSystem.IsUiClickAuthorized));
                }
            }
        }
        else
        {
            HasUnclaimedWorldUse = false;
            HudBridge.Reset();
            CurrentIntent = InputIntent.Empty;
            Injector.ReleaseAll();
        }

        UniversalModUiSystem.ApplyExternalInput(config, ModeManager.IsTouchMode);
    }

    private static TouchTarget ResolveTouchTarget(PointF pos)
    {
        if (!HudAtlas.IsLoaded)
        {
            if (Main.mapFullscreen)
                return new TouchTarget(TouchLayer.Map, "map:native", Consumed: true);

            if (Main.gameMenu || !HudBridge.IsGameplayHudVisible)
                return new TouchTarget(TouchLayer.Ui, "ui:native", Consumed: false);

            return new TouchTarget(TouchLayer.World, "world:native", Consumed: false);
        }

        if (TouchControlsEditorSystem.IsEditorOpen)
            return new TouchTarget(TouchLayer.Editor, "editor", Consumed: true);

        if (UniversalModUiSystem.HitTest(pos, out string modUiId, out bool modUiConsumed))
            return new TouchTarget(TouchLayer.Ui, modUiId, Consumed: modUiConsumed);

        if (MobileInventorySystem.HitTest(pos, out string invId))
            return new TouchTarget(TouchLayer.Ui, invId, Consumed: true);

        if ((Main.gameMenu || MobileMainMenuSystem.IsInWorldMenuActive) &&
            MobileMainMenuSystem.HitTest(pos, out string menuId, out bool menuConsumed))
            return new TouchTarget(TouchLayer.Ui, menuId, Consumed: menuConsumed);

        if (!HudBridge.IsGameplayHudVisible && HudBridge.CanMoveInInventory &&
            HudBridge.HitTest(pos, out HudControlId invHudCtrl) == TouchLayer.Hud)
        {
            return new TouchTarget(TouchLayer.Hud, $"hud:{invHudCtrl}", invHudCtrl, Consumed: true);
        }

        if (UniversalModUiSystem.HitTestExternalUi(pos, out string extId))
            return new TouchTarget(TouchLayer.Ui, extId, Consumed: true);

        TouchLayer hudOrWorld = HudBridge.HitTest(pos, out HudControlId hudCtrl);
        string id = hudOrWorld == TouchLayer.Hud ? $"hud:{hudCtrl}" : hudOrWorld.ToString();
        bool consumed = hudOrWorld == TouchLayer.Hud || hudOrWorld == TouchLayer.Map;
        return new TouchTarget(hudOrWorld, id, hudCtrl, consumed);
    }
}
