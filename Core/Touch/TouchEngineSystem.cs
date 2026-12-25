using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;
using tModMobile.Common.Config;
using tModMobile.Core.Input;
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
    public static RectF HudClaimTestRect { get; set; }

    public override void Load()
    {
        if (Main.dedServ)
            return;

        Bridge.Initialize();
    }

    public override void Unload()
    {
        if (Main.dedServ)
            return;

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
        HudClaimTestRect = default;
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
            Injector.ReleaseAll();
            ModeManager.Reset();
            Bridge.SetTouchMouseSuppression(false);
            Router.Reset();
            Gestures.Reset();
            Fallback.Reset();
            CurrentMode = InputMode.MouseKeyboard;
            CurrentIntent = InputIntent.Empty;
            HudClaimTestRect = default;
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

        DownThisTick.Clear();
        bool hadQuickTap = false;
        PointF quickTapPos = default;

        foreach (RawTouchEvent touchEvent in TouchBuffer)
        {
            ModeManager.OnTouchEvent(touchEvent);
            PointF screenPos = CoordinateMapper.NormToScreen(touchEvent.NormX, touchEvent.NormY, w, h);
            TouchLayer owner = Router.Route(touchEvent, screenPos, pos => HitTest(pos, config.ShowDiagnosticOverlay));

            if (touchEvent.Phase == TouchPhase.Down && (owner == TouchLayer.Ui || owner == TouchLayer.World))
                DownThisTick.Add(touchEvent.FingerId);
            else if (touchEvent.Phase == TouchPhase.Up && DownThisTick.Remove(touchEvent.FingerId))
            {
                hadQuickTap = true;
                quickTapPos = screenPos;
            }

            if (Gestures.Update(touchEvent, screenPos, owner, CurrentResponsiveScale, config.LongPressMs, out GestureEvent gesture))
                LatestGesture = gesture;
        }

        LongPressBuffer.Clear();
        Gestures.CheckLongPresses(Environment.TickCount64, CurrentResponsiveScale, config.LongPressMs, LongPressBuffer);
        if (LongPressBuffer.Count > 0)
            LatestGesture = LongPressBuffer[^1];

        CurrentMode = ModeManager.CurrentMode;
        ModeManager.SyncSuppression(Bridge, true);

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
    }

    private static TouchLayer HitTest(PointF screenPos, bool overlayVisible)
    {
        if (overlayVisible && HudClaimTestRect.Width > 0f && HudClaimTestRect.Height > 0f &&
            HudClaimTestRect.Contains(screenPos.X, screenPos.Y))
        {
            return TouchLayer.Hud;
        }

        return Main.gameMenu ? TouchLayer.Ui : TouchLayer.World;
    }
}
