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
using InputMode = tModMobile.Domain.Input.InputMode;

namespace tModMobile.Core.Touch;

public sealed class TouchEngineSystem : ModSystem
{
    private static readonly SdlTouchBridge Bridge = new();
    private static readonly PointerFallbackSource Fallback = new();
    private static readonly InputModeManager ModeManager = new();
    private static readonly FingerRouter Router = new();
    private static readonly GestureRecognizer Gestures = new();
    private static readonly InputInjector Injector = new();

    public static readonly HudRuntimeBridge HudBridge = new();

    private static readonly List<RawTouchEvent> TouchBuffer = new();
    private static readonly List<RawPointerEvent> PointerBuffer = new();
    private static readonly List<GestureEvent> LongPressBuffer = new();
    private static readonly HashSet<long> DownThisTick = new();

    public static InputMode CurrentMode { get; private set; } = InputMode.MouseKeyboard;
    public static ViewportSnapshot CurrentViewport { get; private set; }
    public static RectF CurrentSafeArea { get; private set; }
    public static float CurrentResponsiveScale { get; private set; } = 1f;
    public static IReadOnlyCollection<ActiveFinger> ActiveFingers => Router.ActiveFingers;
    public static InputIntent CurrentIntent { get; private set; } = InputIntent.Empty;
    public static GestureEvent LatestGesture { get; private set; }
    public static bool BridgeAvailable => Bridge.IsAvailable;
    public static GameTime LastGameTime { get; private set; } = new();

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

        HudBridge.Reset();
        HudAtlas.Unload();
        Injector.ReleaseAll();
        Bridge.Shutdown();
        Router.Reset();
        Gestures.Reset();
        ModeManager.Reset();
        Fallback.Reset();
        TouchBuffer.Clear();
        PointerBuffer.Clear();
        LongPressBuffer.Clear();
        DownThisTick.Clear();
        CurrentIntent = InputIntent.Empty;
        LatestGesture = default;
        CurrentMode = InputMode.MouseKeyboard;
        CurrentResponsiveScale = 1f;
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
            HudBridge.Reset();
            Injector.ReleaseAll();
            ModeManager.Reset();
            Bridge.SetTouchMouseSuppression(false);
            Router.Reset();
            Gestures.Reset();
            Fallback.Reset();
            CurrentMode = InputMode.MouseKeyboard;
            CurrentIntent = InputIntent.Empty;
            return;
        }

        float w = Main.screenWidth;
        float h = Main.screenHeight;
        float zoom = Main.GameViewMatrix?.Zoom.X ?? 1f;
        float gravDir = (!Main.gameMenu && Main.LocalPlayer != null) ? Main.LocalPlayer.gravDir : 1f;

        CurrentViewport = new ViewportSnapshot(w, h, Main.UIScale, zoom, Main.screenPosition.X, Main.screenPosition.Y, gravDir);
        CurrentResponsiveScale = CoordinateMapper.ComputeResponsiveScale(h);
        CurrentSafeArea = CoordinateMapper.ComputeSafeArea(w, h, config.SafeMarginHorizontalPercent, config.SafeMarginVerticalPercent);

        Bridge.DrainPointerEvents(PointerBuffer);
        foreach (RawPointerEvent pointerEvent in PointerBuffer)
            ModeManager.OnPointerEvent(pointerEvent, CurrentResponsiveScale);

        if (Bridge.IsAvailable)
            Bridge.DrainTouchEvents(TouchBuffer);
        else
            Fallback.Poll(TouchBuffer, Environment.TickCount64);

        float hudScale = CurrentResponsiveScale * Math.Clamp(config.ControlsScale, 0.75f, 1.75f);
        CurrentMode = ModeManager.CurrentMode;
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
                    else if (target.Id.StartsWith("modui:", StringComparison.Ordinal))
                    {
                        UniversalModUiSystem.ProcessTouchEvent(touchEvent, screenPos, target.Id);
                        if (!target.Consumed && Main.gameMenu)
                            MobileMainMenuSystem.ProcessTouchEvent(touchEvent, screenPos);
                    }
                    else if (Main.gameMenu)
                    {
                        MobileMainMenuSystem.ProcessTouchEvent(touchEvent, screenPos);
                    }
                    break;

                case TouchLayer.Hud:
                case TouchLayer.Map:
                    HudBridge.ProcessTouchEvent(touchEvent, screenPos, routed.Owner, target.ControlId, config);
                    break;
            }

            HudBridge.UpdateLayoutAndVisibility(CurrentViewport, CurrentSafeArea, hudScale, config, ModeManager.IsTouchMode);

            bool allowWorldClick = !HudBridge.IsGameplayHudVisible && !HudBridge.SuppressWorldClick;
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
            HudBridge.ApplyTick(CurrentViewport, CurrentResponsiveScale, config, ModeManager.IsTouchMode, Router.ActiveFingers, Gestures);
            CurrentIntent = HudBridge.LastIntent;

            if (HudBridge.SuppressWorldClick)
            {
                DownThisTick.Clear();
                hadQuickTap = false;
            }

            bool hasPrimary = Router.TryGetPrimaryUnclaimedFinger(out ActiveFinger primary);
            if (hasPrimary && HudBridge.IsGameplayHudVisible && primary.Owner == TouchLayer.World)
                hasPrimary = false;

            bool hasUiBlockingClaim =
                Router.HasClaimedLayer(TouchLayer.Editor) ||
                Router.HasClaimedLayer(TouchLayer.Map) ||
                (Router.HasClaimedLayer(TouchLayer.Hud) && HudBridge.HasUiBlockingClaim);

            if (!hasPrimary && hadQuickTap && !HudBridge.IsGameplayHudVisible && !HudBridge.SuppressWorldClick)
                Injector.NotifyQuickTap(quickTapPos);

            Injector.Update(
                hasPrimary,
                primary.CurrentScreen,
                hasUiBlockingClaim,
                suppressWorldClick: HudBridge.SuppressWorldClick,
                aimStickOwnsCursor: HudBridge.AimStickActive,
                suppressRightClick: HudBridge.SuppressRightClick,
                suppressUnclaimedMouseLeft: WorldClickGate.ShouldSuppressMouseLeft(
                    ModeManager.IsTouchMode,
                    HudBridge.IsGameplayHudVisible,
                    HudBridge.AimStickActive,
                    hasPrimary,
                    hadQuickTap));
        }
        else
        {
            HudBridge.Reset();
            CurrentIntent = InputIntent.Empty;
            Injector.ReleaseAll();
        }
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

        if (UniversalModUiSystem.HitTestExternalUi(pos, out string extId))
            return new TouchTarget(TouchLayer.Ui, extId, Consumed: false);

        TouchLayer hudOrWorld = HudBridge.HitTest(pos, out HudControlId hudCtrl);
        string id = hudOrWorld == TouchLayer.Hud ? $"hud:{hudCtrl}" : hudOrWorld.ToString();
        bool consumed = hudOrWorld == TouchLayer.Hud || hudOrWorld == TouchLayer.Map;
        return new TouchTarget(hudOrWorld, id, hudCtrl, consumed);
    }
}
