#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Graphics;
using SDL2;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using tModMobile.Common.Config;
using tModMobile.Core.Assets;
using tModMobile.Core.HUD;
using tModMobile.Core.Touch;
using tModMobile.Domain.Hud;
using tModMobile.Domain.Input;
using tModMobile.Domain.ModUi;
using InputMode = tModMobile.Domain.Input.InputMode;

namespace tModMobile.Core.ModUi;

public sealed class UniversalModUiSystem : ModSystem
{
    public static ModUiGestureTranslator GestureTranslator { get; } = new();
    public static ImeFocusDebouncer ImeDebouncer { get; } = new();
    public static ImeTextOwnerState TextOwner { get; } = new();
    public static VirtualCursorState VirtualCursor { get; } = new();

    private static long? _uiTouchFingerId;
    private static bool _uiTouchHeld;
    private static bool _uiDownThisTick;
    private static bool _uiMouseLeftHeld;
    private static bool _uiMouseLeftJustPressed;
    private static bool _uiMouseLeftPendingRelease;
    private static bool _uiIsScrolling;
    private static bool _uiMouseRightHeld;
    private static bool _uiMouseRightJustPressed;
    private static bool _uiMouseRightPendingRelease;
    private static bool _modRightClickActive;
    private static bool _modShiftActive;
    private static bool _modAltActive;
    private static bool _modCtrlActive;
    private static int _pulseShiftTicks;
    private static int _pulseAltTicks;
    private static int _pulseCtrlTicks;
    private static bool _injectEscapePulse;
    private static bool _releaseRightClickNextTick;
    private static long? _uiSecondFingerId;
    private static bool _uiTwoFingerTriggered;
    private static bool _uiHorizontalDrag;
    private static bool _uiScrollbarDirectDrag;
    private static bool _uiLongPressActionFired;
    private static bool _hasDeferredTap;
    private static PointF _deferredTapPos;
    private static long _deferredTapDeadlineMs;
    private static float _pendingUiScrollScreenDy;
    private static PointF _pendingUiScrollScreenPos;
    private static float _scrollVelocityY;
    private static long _lastScrollMoveMs;
    private static readonly InventoryScrollAccumulator _invScrollAccum = new();
    private static PointF _uiTouchDownPos;
    private static PointF _uiTouchPos;
    private static long? _cursorFingerId;
    private static PointF _cursorLastPos;
    private static bool _injectRightClickPulse;
    private static bool _injectLeftClickPulse;
    private static bool _imeLastFailed;
    private static bool _shortcutBarCollapsed;

    public static bool ConsumePendingUiScroll(out float deltaUiPx, out Vector2 posUi)
    {
        if (MathF.Abs(_pendingUiScrollScreenDy) < 0.01f)
        {
            deltaUiPx = 0f;
            posUi = Vector2.Zero;
            return false;
        }

        float uiScale = MathF.Max(0.5f, Main.UIScale);
        deltaUiPx = _pendingUiScrollScreenDy / uiScale;
        posUi = new Vector2(_pendingUiScrollScreenPos.X / uiScale, _pendingUiScrollScreenPos.Y / uiScale);
        _pendingUiScrollScreenDy = 0f;
        return true;
    }

    public static bool IsUiClickAuthorized =>
        _uiMouseLeftHeld || _uiMouseLeftJustPressed || _injectLeftClickPulse ||
        _uiMouseRightHeld || _uiMouseRightJustPressed || _injectRightClickPulse ||
        VirtualCursor.DragLock;

    public static bool HasActiveUiTouch =>
        _uiTouchHeld || _uiMouseLeftHeld || _uiMouseLeftPendingRelease || _injectLeftClickPulse ||
        _uiMouseRightHeld || _uiMouseRightPendingRelease || _injectRightClickPulse ||
        VirtualCursor.DragLock;

    public static void SetTextOwner(
        ImeTextOwnerKind kind,
        string ownerId,
        bool isFocused,
        bool isSensitive = false,
        bool isObscured = true) =>
        TextOwner.SetTextOwner(kind, ownerId, isFocused, isSensitive, isObscured);

    public static void CancelContext() => ResetContext();

    public static void ResetContext()
    {
        _uiTouchFingerId = null;
        _uiTouchHeld = false;
        _uiDownThisTick = false;
        _uiMouseLeftHeld = false;
        _uiMouseLeftJustPressed = false;
        _uiMouseLeftPendingRelease = false;
        _uiIsScrolling = false;
        _uiMouseRightHeld = false;
        _uiMouseRightJustPressed = false;
        _uiMouseRightPendingRelease = false;
        _modRightClickActive = false;
        _modShiftActive = false;
        _modAltActive = false;
        _modCtrlActive = false;
        _pulseShiftTicks = 0;
        _pulseAltTicks = 0;
        _pulseCtrlTicks = 0;
        _injectEscapePulse = false;
        _releaseRightClickNextTick = false;
        _uiSecondFingerId = null;
        _uiTwoFingerTriggered = false;
        _uiHorizontalDrag = false;
        _uiScrollbarDirectDrag = false;
        _uiLongPressActionFired = false;
        _hasDeferredTap = false;
        _pendingUiScrollScreenDy = 0f;
        _scrollVelocityY = 0f;
        _lastScrollMoveMs = 0;
        _invScrollAccum.Reset();
        _cursorFingerId = null;
        _injectRightClickPulse = false;
        _injectLeftClickPulse = false;
        MobileHudSystem.ForceShowVirtualCursor = false;
        VirtualCursor.SyncEnabled(false);
        Main.mouseLeft = false;
        Main.mouseLeftRelease = true;
        PlayerInput.Triggers.Current.MouseLeft = false;
        PlayerInput.Triggers.Old.MouseLeft = false;
        Main.mouseRight = false;
        Main.mouseRightRelease = true;
        PlayerInput.Triggers.Current.MouseRight = false;
        PlayerInput.Triggers.Old.MouseRight = false;
        GestureTranslator.Cancel();
        TextOwner.Cancel();
        TextOwner.SetTextOwner(ImeTextOwnerKind.None, string.Empty, false, false, false);
        ImeDebouncer.Update(false, Environment.TickCount64 + 300);
        TrySetSdlTextInput(active: false);
    }

    public override void Load()
    {
        if (Main.dedServ)
            return;

        MobileHudSystem.ForceShowVirtualCursor = false;
    }

    public override void Unload()
    {
        if (Main.dedServ)
            return;

        MobileHudSystem.ForceShowVirtualCursor = false;
        _shortcutBarCollapsed = false;
        ResetContext();
        TrySetSdlTextInput(active: false);
    }

    public override void PostUpdateInput()
    {
        // Driven by TouchEngineSystem.PostUpdateInput via ApplyExternalInput to avoid execution-order races.
    }

    public static void ApplyExternalInput(MobileConfig config, bool touchActive)
    {
        if (Main.dedServ)
            return;

        bool cursorAllowed = touchActive && config.VirtualCursorFallback && HudAtlas.IsLoaded;

        if (VirtualCursor.SyncEnabled(cursorAllowed))
        {
            // E48 / T-06-10: Release DragLock and mouseLeft before resuming direct touch.
            _cursorFingerId = null;
            _injectLeftClickPulse = false;
            _injectRightClickPulse = false;
            _uiMouseLeftHeld = false;
            _uiMouseLeftJustPressed = false;
            _uiMouseLeftPendingRelease = true;
        }

        MobileHudSystem.ForceShowVirtualCursor = cursorAllowed;

        if (Main.gameMenu || !Main.playerInventory)
        {
            _modRightClickActive = false;
            _modShiftActive = false;
            _modAltActive = false;
            _modCtrlActive = false;
        }

        long nowMs = Environment.TickCount64;
        if (touchActive &&
            _uiTouchHeld &&
            !_uiIsScrolling &&
            !_uiHorizontalDrag &&
            !_uiScrollbarDirectDrag &&
            !_uiLongPressActionFired &&
            !_uiTwoFingerTriggered &&
            !_modRightClickActive &&
            config.UiLongPressGesture != UiGestureAction.None)
        {
            ModUiGestureResult hold = GestureTranslator.UpdateHold(nowMs, config.LongPressMs);
            if (hold.Action == ModUiActionKind.RightClick)
            {
                _uiLongPressActionFired = true;
                ExecuteUiGesture(config.UiLongPressGesture, _uiTouchPos, holdContinuous: true);
            }
        }

        if (_hasDeferredTap && nowMs > _deferredTapDeadlineMs)
        {
            _hasDeferredTap = false;
            _uiTouchPos = _deferredTapPos;
            SetCursorTo(_uiTouchPos);
            _injectLeftClickPulse = true;
        }

        if (!_uiTouchHeld && MathF.Abs(_scrollVelocityY) > 25f)
        {
            _pendingUiScrollScreenDy += _scrollVelocityY * (1f / 60f);
            _scrollVelocityY *= 0.86f;
        }

        if (!Main.gameMenu &&
            Main.playerInventory &&
            Main.InGameUI?.CurrentState == null &&
            MathF.Abs(_pendingUiScrollScreenDy) > 0.01f)
        {
            int wheelDelta = _invScrollAccum.Accumulate(_pendingUiScrollScreenDy);
            if (wheelDelta != 0)
                PlayerInput.ScrollWheelDelta += wheelDelta;
            _pendingUiScrollScreenDy = 0f;
        }

        if (cursorAllowed)
        {
            Main.mouseX = (int)VirtualCursor.X;
            Main.mouseY = (int)VirtualCursor.Y;
            PlayerInput.MouseX = Main.mouseX;
            PlayerInput.MouseY = Main.mouseY;
            PlayerInput.CacheMousePositionForZoom();
        }
        else if (_uiTouchHeld || _uiMouseLeftHeld || _uiMouseLeftPendingRelease || _injectLeftClickPulse ||
                 _uiMouseRightHeld || _uiMouseRightPendingRelease || _injectRightClickPulse)
        {
            Main.mouseX = (int)_uiTouchPos.X;
            Main.mouseY = (int)_uiTouchPos.Y;
            PlayerInput.MouseX = Main.mouseX;
            PlayerInput.MouseY = Main.mouseY;
            PlayerInput.CacheMousePositionForZoom();
        }

        if (_injectLeftClickPulse)
        {
            Main.mouseLeft = true;
            Main.mouseLeftRelease = true;
            PlayerInput.Triggers.Current.MouseLeft = true;
            PlayerInput.Triggers.Old.MouseLeft = false;
            _injectLeftClickPulse = false;
            _uiMouseLeftPendingRelease = true;
        }
        else if (_uiMouseLeftHeld || (cursorAllowed && VirtualCursor.DragLock))
        {
            bool jp = _uiMouseLeftJustPressed;
            Main.mouseLeft = true;
            Main.mouseLeftRelease = jp;
            PlayerInput.Triggers.Current.MouseLeft = true;
            PlayerInput.Triggers.Old.MouseLeft = !jp;
            _uiMouseLeftJustPressed = false;
        }
        else if (_uiMouseLeftPendingRelease)
        {
            Main.mouseLeft = false;
            Main.mouseLeftRelease = true;
            PlayerInput.Triggers.Current.MouseLeft = false;
            PlayerInput.Triggers.Old.MouseLeft = true;
            _uiMouseLeftPendingRelease = false;
        }
        else if (touchActive && !TouchEngineSystem.HudBridge.IsGameplayHudVisible)
        {
            Main.mouseLeft = false;
            Main.mouseLeftRelease = true;
            PlayerInput.Triggers.Current.MouseLeft = false;
            PlayerInput.Triggers.Old.MouseLeft = false;
        }

        _uiDownThisTick = false;

        if (_injectRightClickPulse)
        {
            Main.mouseRight = true;
            Main.mouseRightRelease = true;
            PlayerInput.Triggers.Current.MouseRight = true;
            PlayerInput.Triggers.Old.MouseRight = false;
            _injectRightClickPulse = false;
            _releaseRightClickNextTick = true;
        }
        else if (_uiMouseRightHeld)
        {
            bool jp = _uiMouseRightJustPressed;
            Main.mouseRight = true;
            Main.mouseRightRelease = jp;
            PlayerInput.Triggers.Current.MouseRight = true;
            PlayerInput.Triggers.Old.MouseRight = !jp;
            _uiMouseRightJustPressed = false;
        }
        else if (_uiMouseRightPendingRelease || _releaseRightClickNextTick)
        {
            Main.mouseRight = false;
            Main.mouseRightRelease = true;
            PlayerInput.Triggers.Current.MouseRight = false;
            PlayerInput.Triggers.Old.MouseRight = true;
            _uiMouseRightPendingRelease = false;
            _releaseRightClickNextTick = false;
        }
        else if (touchActive && !TouchEngineSystem.HudBridge.IsGameplayHudVisible)
        {
            Main.mouseRight = false;
            Main.mouseRightRelease = true;
            PlayerInput.Triggers.Current.MouseRight = false;
            PlayerInput.Triggers.Old.MouseRight = false;
        }

        bool shiftNow = _modShiftActive || _pulseShiftTicks > 0;
        bool altNow = _modAltActive || _pulseAltTicks > 0;
        bool ctrlNow = _modCtrlActive || _pulseCtrlTicks > 0;
        if (shiftNow || altNow || ctrlNow || _injectEscapePulse)
        {
            var keys = new List<Keys>(Main.keyState.GetPressedKeys());
            if (shiftNow && !keys.Contains(Keys.LeftShift))
                keys.Add(Keys.LeftShift);
            if (altNow && !keys.Contains(Main.FavoriteKey))
                keys.Add(Main.FavoriteKey);
            if (ctrlNow && !keys.Contains(Keys.LeftControl))
                keys.Add(Keys.LeftControl);
            if (_injectEscapePulse)
            {
                if (!keys.Contains(Keys.Escape))
                    keys.Add(Keys.Escape);
                if (Main.oldKeyState.IsKeyDown(Keys.Escape))
                {
                    var oldKeys = new List<Keys>(Main.oldKeyState.GetPressedKeys());
                    oldKeys.Remove(Keys.Escape);
                    Main.oldKeyState = new KeyboardState(oldKeys.ToArray());
                }
                _injectEscapePulse = false;
            }
            Main.keyState = new KeyboardState(keys.ToArray());
        }

        if (_pulseShiftTicks > 0) _pulseShiftTicks--;
        if (_pulseAltTicks > 0) _pulseAltTicks--;
        if (_pulseCtrlTicks > 0) _pulseCtrlTicks--;

        SyncFocusedTextOwner(touchActive);

        bool wantsTextInput = touchActive && TextOwner.IsFocused;
        bool? transition = ImeDebouncer.Update(wantsTextInput, Environment.TickCount64);
        if (transition.HasValue)
            TrySetSdlTextInput(transition.Value);
    }

    private static void SyncFocusedTextOwner(bool touchActive)
    {
        if (!touchActive)
        {
            SetTextOwner(ImeTextOwnerKind.None, string.Empty, isFocused: false, isSensitive: false, isObscured: false);
            return;
        }

        if (Main.drawingPlayerChat)
        {
            SetTextOwner(ImeTextOwnerKind.PlayerChat, "vanilla:chat", isFocused: true, isSensitive: false, isObscured: true);
            if (!TextOwner.IsComposing)
                TextOwner.CommitText(Main.chatText ?? string.Empty);
        }
        else if (Main.editSign)
        {
            SetTextOwner(ImeTextOwnerKind.Sign, "vanilla:sign", isFocused: true, isSensitive: false, isObscured: true);
        }
        else if (Main.editChest)
        {
            SetTextOwner(ImeTextOwnerKind.Chest, "vanilla:chest", isFocused: true, isSensitive: false, isObscured: true);
        }
        else if (PlayerInput.WritingText)
        {
            if (TextOwner.OwnerKind != ImeTextOwnerKind.KnownModField)
                SetTextOwner(ImeTextOwnerKind.UnknownOrSensitive, "native:writing", isFocused: true, isSensitive: false, isObscured: false);
        }
        else
        {
            SetTextOwner(ImeTextOwnerKind.None, string.Empty, isFocused: false, isSensitive: false, isObscured: false);
        }
    }

    public static bool HitTest(PointF pos, out string targetId, out bool isConsumed)
    {
        targetId = string.Empty;
        isConsumed = false;

        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return false;

        MobileConfig config = ModContent.GetInstance<MobileConfig>();

        // 1. Own UI: Top-docked Mirror Bar Confirm / Cancel buttons (only for known non-sensitive obscured owner)
        if (ImeDebouncer.MirrorBarVisible && TextOwner.ShouldMirror)
        {
            var (confirm, cancel) = GetMirrorBarButtons();
            if (confirm.Contains((int)pos.X, (int)pos.Y))
            {
                targetId = "modui:ime_confirm";
                isConsumed = true;
                return true;
            }
            if (cancel.Contains((int)pos.X, (int)pos.Y))
            {
                targetId = "modui:ime_cancel";
                isConsumed = true;
                return true;
            }
        }

        // 2. Own UI: PC Shortcut Bar (KB, ESC, and Dir/Shift/Alt/Ctrl when inventory is open)
        foreach (var btn in GetUiShortcutButtons())
        {
            if (btn.Rect.Contains((int)pos.X, (int)pos.Y))
            {
                targetId = $"modui:sc:{btn.Id}";
                isConsumed = true;
                return true;
            }
        }

        // 3. Own UI: Virtual Cursor pad & drag-to-glide (only when authorial atlas is loaded)
        if (config.VirtualCursorFallback && HudAtlas.IsLoaded)
        {
            foreach (var btn in GetVirtualCursorPadButtons())
            {
                if (btn.Rect.Contains((int)pos.X, (int)pos.Y))
                {
                    targetId = $"modui:vc_btn:{btn.Label}";
                    isConsumed = true;
                    return true;
                }
            }

            targetId = "modui:vc_glide";
            isConsumed = true;
            return true;
        }

        return false;
    }

    public static bool HitTestExternalUi(PointF pos, out string targetId)
    {
        if (!Main.dedServ &&
            TouchEngineSystem.IsTouchActive &&
            !TouchEngineSystem.HudBridge.IsGameplayHudVisible &&
            !Main.mapFullscreen)
        {
            targetId = "modui:gesture";
            return true;
        }

        targetId = string.Empty;
        return false;
    }

    public static void ProcessTouchEvent(RawTouchEvent evt, PointF pos, string targetId)
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return;

        MobileConfig config = ModContent.GetInstance<MobileConfig>();

        if (targetId == "modui:ime_confirm" || targetId == "modui:ime_cancel")
        {
            if (evt.Phase != TouchPhase.Up || !HitTest(pos, out string currentId, out _) || currentId != targetId)
                return;

            if (targetId == "modui:ime_cancel")
            {
                if (Main.drawingPlayerChat)
                    Main.chatText = string.Empty;

                Main.drawingPlayerChat = false;
                Main.editSign = false;
                Main.editChest = false;
                TextOwner.Cancel();
            }
            else if (TextOwner.ShouldMirror && !TextOwner.IsComposing)
            {
                if (Main.drawingPlayerChat)
                    Main.inputTextEnter = true;
                else if (Main.editSign || Main.editChest)
                    Main.inputTextEnter = true;

                TextOwner.Cancel();
            }
            else
            {
                return;
            }

            SetTextOwner(ImeTextOwnerKind.None, string.Empty, isFocused: false, isSensitive: false, isObscured: false);
            ImeDebouncer.Update(false, Environment.TickCount64 + 300);
            TrySetSdlTextInput(false);
            return;
        }

        if (targetId.StartsWith("modui:sc:", StringComparison.Ordinal))
        {
            if (evt.Phase != TouchPhase.Up || !HitTest(pos, out string currentId, out _) || currentId != targetId)
                return;

            foreach (var btn in GetUiShortcutButtons())
            {
                if ($"modui:sc:{btn.Id}" == targetId)
                {
                    btn.OnClick();
                    return;
                }
            }
            return;
        }

        if (targetId == "modui:kb_toggle")
        {
            if (evt.Phase == TouchPhase.Up && HitTest(pos, out string currentId, out _) && currentId == targetId)
                ToggleVirtualKeyboardManual();
            return;
        }

        if (targetId.StartsWith("modui:vc_btn:", StringComparison.Ordinal))
        {
            if (evt.Phase != TouchPhase.Up || !HitTest(pos, out string currentId, out _) || currentId != targetId)
                return;

            foreach (var btn in GetVirtualCursorPadButtons())
            {
                if ($"modui:vc_btn:{btn.Label}" == targetId)
                {
                    btn.OnClick();
                    return;
                }
            }
            return;
        }

        if (targetId == "modui:vc_glide")
        {
            if (evt.Phase == TouchPhase.Down)
            {
                if (_cursorFingerId.HasValue)
                    return;
                _cursorFingerId = evt.FingerId;
                _cursorLastPos = pos;
            }
            else if (evt.Phase == TouchPhase.Move && _cursorFingerId == evt.FingerId)
            {
                VirtualCursor.MoveBy(pos.X - _cursorLastPos.X, pos.Y - _cursorLastPos.Y, Main.screenWidth, Main.screenHeight);
                _cursorLastPos = pos;
                Main.mouseX = (int)VirtualCursor.X;
                Main.mouseY = (int)VirtualCursor.Y;
                PlayerInput.MouseX = Main.mouseX;
                PlayerInput.MouseY = Main.mouseY;
            }
            else if ((evt.Phase == TouchPhase.Up || evt.Phase == TouchPhase.Cancel) && _cursorFingerId == evt.FingerId)
            {
                _cursorFingerId = null;
            }
            return;
        }

        if (targetId == "modui:gesture")
        {
            long now = Environment.TickCount64;
            float s = Math.Max(0.75f, TouchEngineSystem.CurrentUiScaleFactor);
            switch (evt.Phase)
            {
                case TouchPhase.Down:
                    _scrollVelocityY = 0f;
                    if (_uiTouchFingerId.HasValue)
                    {
                        if (!_uiSecondFingerId.HasValue &&
                            !_uiIsScrolling &&
                            !_uiHorizontalDrag &&
                            !_uiScrollbarDirectDrag &&
                            config.UiTwoFingerTapGesture != UiGestureAction.None)
                        {
                            _uiSecondFingerId = evt.FingerId;
                            _uiTwoFingerTriggered = true;
                            GestureTranslator.Cancel();
                            ExecuteUiGesture(config.UiTwoFingerTapGesture, _uiTouchDownPos, holdContinuous: false);
                        }
                        return;
                    }

                    _uiTouchFingerId = evt.FingerId;
                    _uiTouchHeld = true;
                    _uiDownThisTick = true;
                    _uiIsScrolling = false;
                    _uiHorizontalDrag = false;
                    _uiLongPressActionFired = false;
                    _uiTwoFingerTriggered = false;
                    _uiTouchDownPos = pos;
                    _uiTouchPos = pos;
                    _lastScrollMoveMs = now;
                    SetCursorTo(pos);

                    _uiScrollbarDirectDrag = NativeUiAdaptationSystem.IsPointOverScrollbar(pos);
                    if (_uiScrollbarDirectDrag)
                    {
                        _uiMouseLeftHeld = true;
                        _uiMouseLeftJustPressed = true;
                        _uiMouseLeftPendingRelease = false;
                    }

                    GestureTranslator.OnDown(pos, now);
                    break;

                case TouchPhase.Move:
                    if (_uiTouchFingerId != evt.FingerId)
                        return;

                    PointF prevPos = _uiTouchPos;
                    _uiTouchPos = pos;
                    SetCursorTo(pos);

                    if (_uiScrollbarDirectDrag || _uiTwoFingerTriggered)
                        return;

                    if (_uiHorizontalDrag)
                    {
                        if (!_modRightClickActive && !_uiMouseLeftHeld)
                        {
                            _uiMouseLeftHeld = true;
                            _uiMouseLeftJustPressed = true;
                            _uiMouseLeftPendingRelease = false;
                        }
                        return;
                    }

                    bool isInventoryGrid = !Main.gameMenu &&
                                           Main.playerInventory &&
                                           !Main.ingameOptionsWindow &&
                                           Main.InGameUI?.CurrentState == null;
                    float totalDx = pos.X - _uiTouchDownPos.X;
                    float totalDy = pos.Y - _uiTouchDownPos.Y;
                    float scrollThreshold = isInventoryGrid ? MathF.Max(28f, 30f * s) : MathF.Max(18f, 20f * s);
                    float sliderThreshold = MathF.Max(14f, 16f * s);

                    if (!_uiIsScrolling)
                    {
                        if (!_uiLongPressActionFired &&
                            MathF.Abs(totalDy) >= scrollThreshold &&
                            MathF.Abs(totalDy) >= MathF.Abs(totalDx) * 0.9f)
                        {
                            _uiIsScrolling = true;
                            GestureTranslator.Cancel();
                            _pendingUiScrollScreenDy += totalDy;
                            _pendingUiScrollScreenPos = pos;
                            long dtMs = Math.Max(8, now - _lastScrollMoveMs);
                            _scrollVelocityY = Math.Clamp(totalDy / (dtMs / 1000f), -2800f, 2800f);
                            _lastScrollMoveMs = now;
                        }
                        else if (!isInventoryGrid &&
                                 !_uiLongPressActionFired &&
                                 MathF.Abs(totalDx) >= sliderThreshold &&
                                 MathF.Abs(totalDx) > MathF.Abs(totalDy) * 1.15f)
                        {
                            _uiHorizontalDrag = true;
                            GestureTranslator.Cancel();
                            _uiMouseLeftHeld = true;
                            _uiMouseLeftJustPressed = true;
                            _uiMouseLeftPendingRelease = false;
                        }
                        else
                        {
                            _ = GestureTranslator.OnMove(pos, now, config.LongPressMs, MathF.Max(22f, 24f * s));
                        }
                    }
                    else
                    {
                        float dy = pos.Y - prevPos.Y;
                        _pendingUiScrollScreenDy += dy;
                        _pendingUiScrollScreenPos = pos;
                        long dtMs = Math.Max(8, now - _lastScrollMoveMs);
                        float instantVel = dy / (dtMs / 1000f);
                        _scrollVelocityY = Math.Clamp(_scrollVelocityY * 0.5f + instantVel * 0.5f, -2800f, 2800f);
                        _lastScrollMoveMs = now;
                    }
                    break;

                case TouchPhase.Up:
                    if (_uiSecondFingerId == evt.FingerId)
                    {
                        _uiSecondFingerId = null;
                        return;
                    }
                    if (_uiTouchFingerId != evt.FingerId)
                        return;

                    _uiTouchFingerId = null;
                    _uiTouchHeld = false;
                    _uiTouchPos = pos;
                    SetCursorTo(pos);
                    GestureTranslator.Cancel();

                    if (_uiTwoFingerTriggered)
                    {
                        ReleaseHeldUiButtons();
                        _uiTwoFingerTriggered = false;
                        return;
                    }

                    if (_uiScrollbarDirectDrag || _uiHorizontalDrag)
                    {
                        ReleaseHeldUiButtons();
                        _uiScrollbarDirectDrag = false;
                        _uiHorizontalDrag = false;
                        return;
                    }

                    if (_uiIsScrolling)
                    {
                        if (now - _lastScrollMoveMs > 90)
                            _scrollVelocityY = 0f;
                        _uiIsScrolling = false;
                        return;
                    }

                    if (_uiLongPressActionFired)
                    {
                        if (_uiMouseRightHeld)
                        {
                            _uiMouseRightHeld = false;
                            _uiMouseRightJustPressed = false;
                            _uiMouseRightPendingRelease = true;
                        }
                        _uiLongPressActionFired = false;
                        return;
                    }

                    if (_modRightClickActive)
                    {
                        _injectRightClickPulse = true;
                    }
                    else if (config.UiDoubleTapGesture != UiGestureAction.None &&
                             !Main.gameMenu &&
                             Main.playerInventory &&
                             (Main.LocalPlayer?.mouseInterface ?? true))
                    {
                        float maxDist = 48f * s;
                        float dxTap = pos.X - _deferredTapPos.X;
                        float dyTap = pos.Y - _deferredTapPos.Y;
                        if (_hasDeferredTap && now <= _deferredTapDeadlineMs && (dxTap * dxTap + dyTap * dyTap) <= maxDist * maxDist)
                        {
                            _hasDeferredTap = false;
                            ExecuteUiGesture(config.UiDoubleTapGesture, pos, holdContinuous: false);
                        }
                        else
                        {
                            _hasDeferredTap = true;
                            _deferredTapPos = pos;
                            _deferredTapDeadlineMs = now + 220;
                        }
                    }
                    else
                    {
                        _injectLeftClickPulse = true;
                    }
                    break;

                case TouchPhase.Cancel:
                    if (_uiSecondFingerId == evt.FingerId)
                    {
                        _uiSecondFingerId = null;
                        return;
                    }
                    if (_uiTouchFingerId != evt.FingerId)
                        return;

                    _uiTouchFingerId = null;
                    _uiTouchHeld = false;
                    _uiDownThisTick = false;
                    _uiIsScrolling = false;
                    _uiHorizontalDrag = false;
                    _uiScrollbarDirectDrag = false;
                    _uiLongPressActionFired = false;
                    _uiTwoFingerTriggered = false;
                    _scrollVelocityY = 0f;
                    ReleaseHeldUiButtons();
                    GestureTranslator.Cancel();
                    break;
            }
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        // MODU-01: Preserve all unknown/third-party GameInterfaceLayer entries intact.
        // Never mutate Main.UIScaleWanted destructively.
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return;

        var layerNames = new List<string>(layers.Count);
        for (int i = 0; i < layers.Count; i++)
            layerNames.Add(layers[i].Name);

        int insertIndex = ModUiLayerPlanner.FindInsertIndex(layerNames, "Vanilla: Mouse Text");

        layers.Insert(insertIndex, new LegacyGameInterfaceLayer(
            "tModMobile: Universal Mod UI Adapter",
            () =>
            {
                if (!Main.dedServ && !Main.gameMenu)
                    DrawOverlay(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None));
    }

    public static bool HasOverlayToDraw()
    {
        if (Main.dedServ ||
            !TouchEngineSystem.IsTouchActive ||
            Core.Editor.TouchControlsEditorSystem.IsEditorOpen ||
            HudAtlas.Texture == null ||
            FontAssets.MouseText?.Value == null)
        {
            return false;
        }

        if (_uiTouchHeld && GestureTranslator.LongPressProgress > 0.05f)
            return true;

        if (Main.drawingPlayerChat && !Main.gameMenu)
            return true;

        bool hudHidden = !TouchEngineSystem.HudBridge.IsGameplayHudVisible;
        if (hudHidden || _imeLastFailed)
            return true;

        if (hudHidden && !(Main.gameMenu && Main.menuMode == 0 && Main.MenuUI?.CurrentState == null))
            return true;

        if (!Main.gameMenu)
            return true;

        if (ImeDebouncer.MirrorBarVisible && TextOwner.ShouldMirror)
            return true;

        return ModContent.GetInstance<MobileConfig>().VirtualCursorFallback && HudAtlas.IsLoaded;
    }

    private static void DrawOverlay(SpriteBatch spriteBatch)
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return;

        if (HudAtlas.Texture == null || FontAssets.MouseText?.Value == null)
            return;

        spriteBatch.End();
        try
        {
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null);
            DrawOverlayContent(spriteBatch);
        }
        finally
        {
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.SamplerStateForCursor, null, null);
        }
    }

    public static void DrawOverlayContent(SpriteBatch spriteBatch)
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return;
        if (Core.Editor.TouchControlsEditorSystem.IsEditorOpen)
            return;

        MobileConfig config = ModContent.GetInstance<MobileConfig>();

        Texture2D? atlas = HudAtlas.Texture;
        DynamicSpriteFont? font = FontAssets.MouseText?.Value;
        if (atlas == null || font == null)
            return;

        float s = Math.Clamp(TouchEngineSystem.CurrentResponsiveScale, 0.45f, 2.5f);
        float textScale = Math.Clamp(0.88f * s, 0.45f, 2.0f);
        AtlasRect pill = HudAtlasMap.BadgePill;
        var src = new Rectangle(pill.X, pill.Y, pill.Width, pill.Height);
        AtlasRect border = HudAtlasMap.BadgePillBorder;
        var borderSrc = new Rectangle(border.X, border.Y, border.Width, border.Height);

        // Long-press radial indicator (HoldRing)
        if (_uiTouchHeld && GestureTranslator.LongPressProgress > 0.05f)
        {
            int idx = Math.Clamp((int)MathF.Round(Math.Clamp(GestureTranslator.LongPressProgress, 0f, 1f) * (HudAtlasMap.HoldRing.Length - 1)), 0, HudAtlasMap.HoldRing.Length - 1);
            AtlasRect radial = HudAtlasMap.HoldRing[idx];
            var rSrc = new Rectangle(radial.X, radial.Y, radial.Width, radial.Height);
            int ringSize = (int)MathF.Round(48f * s);
            spriteBatch.Draw(atlas, new Rectangle((int)_uiTouchPos.X - ringSize / 2, (int)_uiTouchPos.Y - ringSize / 2, ringSize, ringSize), rSrc, Color.Gold);
        }

        // V9 translucent right-side chat panel when player chat is open
        if (Main.drawingPlayerChat && !Main.gameMenu)
        {
            RectF safe = TouchEngineSystem.CurrentSafeArea;
            int panelW = Math.Clamp((int)(safe.Width * 0.42f), 260, 480);
            int panelH = Math.Clamp((int)(safe.Height * 0.55f), 180, 340);
            RectF chatRectF = SafeAreaViewportAdapter.ClampActionBar(
                new RectF(safe.X + safe.Width - panelW - 8, safe.Y + safe.Height - panelH - 56, panelW, panelH),
                safe);
            var chatRect = new Rectangle((int)chatRectF.X, (int)chatRectF.Y, (int)chatRectF.Width, (int)chatRectF.Height);
            Rectangle whiteSrc = new(HudAtlasMap.WhitePixel.X, HudAtlasMap.WhitePixel.Y, HudAtlasMap.WhitePixel.Width, HudAtlasMap.WhitePixel.Height);
            spriteBatch.Draw(atlas, chatRect, whiteSrc, new Color(29, 37, 68) * 0.80f);
            HudAtlas.DrawPanel(spriteBatch, chatRect, Color.White * 0.85f);

            var inputBox = new Rectangle(chatRect.X + 8, chatRect.Bottom - 40, chatRect.Width - 16, 32);
            spriteBatch.Draw(atlas, inputBox, whiteSrc, new Color(16, 22, 42) * 0.90f);
            string chatDisplay = ImeTextTransfer.TruncateAtGraphemeBoundary(Main.chatText ?? string.Empty, 48);
            spriteBatch.DrawString(font, chatDisplay.Length > 0 ? chatDisplay : "_", new Vector2(inputBox.X + 8, inputBox.Y + 6), Color.White, 0f, Vector2.Zero, 0.78f, SpriteEffects.None, 0f);
        }

        // PC Shortcut Bar (collapse toggle, KB, ESC, Ed, and Dir/Shift/Alt/Ctrl when inventory is open)
        Color goldAccent = new(0xF5, 0xC5, 0x42);
        float borderScale = Math.Clamp(s * 0.7f, 0.55f, 1.0f);
        foreach (var btn in GetUiShortcutButtons())
        {
            Vector2 rawSize = font.MeasureString(btn.Label);
            float labelScale = textScale;
            float availW = MathF.Max(10f, btn.Rect.Width - 6f);
            if (rawSize.X * labelScale > availW)
                labelScale = Math.Clamp(availW / MathF.Max(1f, rawSize.X), 0.35f, labelScale);
            Vector2 labelSize = rawSize * labelScale;
            var labelPos = new Vector2(
                MathF.Round(btn.Rect.X + (btn.Rect.Width - labelSize.X) * 0.5f),
                MathF.Round(btn.Rect.Y + (btn.Rect.Height - labelSize.Y) * 0.5f));
            Color fillTint = btn.Active ? new Color(52, 46, 26, 245) : new Color(29, 37, 68, 240);
            HudAtlas.DrawPanel(spriteBatch, btn.Rect, fillTint, borderScale: borderScale);
            if (btn.Active)
            {
                spriteBatch.Draw(atlas, btn.Rect, borderSrc, goldAccent);
                HudAtlas.DrawLabel(spriteBatch, font, btn.Label, labelPos, goldAccent, labelScale, outline: true);
            }
            else
            {
                HudAtlas.DrawLabel(spriteBatch, font, btn.Label, labelPos, Color.White, labelScale, outline: true);
            }
        }

        // Top-docked Mirror Bar only for known, focused, obscured, non-sensitive text owner
        if (ImeDebouncer.MirrorBarVisible && TextOwner.ShouldMirror)
        {
            RectF safe = TouchEngineSystem.CurrentSafeArea;
            RectF barF = SafeAreaViewportAdapter.ClampActionBar(
                new RectF(safe.X + 8, safe.Y + 8, Math.Max(220, safe.Width - 180), 44),
                safe);
            var barRect = new Rectangle((int)barF.X, (int)barF.Y, (int)barF.Width, (int)barF.Height);
            spriteBatch.Draw(atlas, barRect, src, new Color(29, 37, 68, 235));
            string text = ImeTextTransfer.TruncateAtGraphemeBoundary(TextOwner.MirrorText, 64);
            spriteBatch.DrawString(font, text.Length > 0 ? text : "...", new Vector2(barRect.X + 10, barRect.Y + 11), Color.White, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);

            var (confirm, cancel) = GetMirrorBarButtons();
            DrawBtn(spriteBatch, atlas, font, src, confirm, "OK");
            DrawBtn(spriteBatch, atlas, font, src, cancel, "X");
        }

        // Virtual Cursor fallback pad & authorial pixel-art pointer
        if (config.VirtualCursorFallback && HudAtlas.IsLoaded)
        {
            foreach (var btn in GetVirtualCursorPadButtons())
                DrawBtn(spriteBatch, atlas, font, src, btn.Rect, btn.Label);

            AtlasRect cursor = HudAtlasMap.Cursor;
            var cSrc = new Rectangle(cursor.X, cursor.Y, cursor.Width, cursor.Height);
            spriteBatch.Draw(atlas, new Rectangle((int)VirtualCursor.X, (int)VirtualCursor.Y, 24, 24), cSrc, Color.White);
        }
    }

    private static List<(string Id, string Label, Rectangle Rect, bool Active, Action OnClick)> GetUiShortcutButtons()
    {
        var list = new List<(string, string, Rectangle, bool, Action)>(8);
        if (Core.Editor.TouchControlsEditorSystem.IsEditorOpen)
            return list;
        bool showKb = !TouchEngineSystem.HudBridge.IsGameplayHudVisible || _imeLastFailed;
        bool showEsc = !TouchEngineSystem.HudBridge.IsGameplayHudVisible &&
                       !(Main.gameMenu && Main.menuMode == 0 && Main.MenuUI?.CurrentState == null);
        bool showInvMods = !Main.gameMenu && Main.playerInventory;
        bool showEd = !Main.gameMenu;

        if (!showKb && !showEsc && !showInvMods && !showEd)
            return list;

        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float s = Math.Clamp(TouchEngineSystem.CurrentResponsiveScale, 0.45f, 2.5f);
        int h = Math.Max(28, (int)MathF.Round(46f * s));
        int gap = Math.Max(5, (int)MathF.Round(6f * s));
        int y = (int)MathF.Round(safe.Y + 8);
        int right = (int)MathF.Round(safe.X + safe.Width - 8);

        void AddRight(string id, string label, int baseWidth, bool active, Action onClick)
        {
            int w = Math.Max(24, (int)MathF.Round(baseWidth * s));
            RectF clamped = SafeAreaViewportAdapter.ClampActionBar(new RectF(right - w, y, w, h), safe);
            var rect = new Rectangle((int)clamped.X, (int)clamped.Y, (int)clamped.Width, (int)clamped.Height);
            list.Add((id, label, rect, active, onClick));
            right = rect.X - gap;
        }

        AddRight("collapse", _shortcutBarCollapsed ? "«" : "»", 36, false, () => _shortcutBarCollapsed = !_shortcutBarCollapsed);
        if (_shortcutBarCollapsed)
            return list;

        if (showKb)
            AddRight("kb", "KB", 54, ImeDebouncer.IsTextInputActive, ToggleVirtualKeyboardManual);
        if (showEsc)
            AddRight("esc", "ESC", 58, false, ExecuteEscapeShortcut);
        if (showEd)
            AddRight("ed", "Ed", 48, false, OpenLayoutEditorFromShortcut);
        if (!Main.gameMenu)
            AddRight("hud", "HUD", 58, Main.hideUI, () => Main.hideUI = !Main.hideUI);
        if (showInvMods)
        {
            AddRight("dir", "Dir", 54, _modRightClickActive, () => _modRightClickActive = !_modRightClickActive);
            AddRight("shift", "Shift", 66, _modShiftActive, () => _modShiftActive = !_modShiftActive);
            AddRight("alt", "Alt", 54, _modAltActive, () => _modAltActive = !_modAltActive);
            AddRight("ctrl", "Ctrl", 58, _modCtrlActive, () => _modCtrlActive = !_modCtrlActive);
            if (!Main.mouseItem.IsAir)
                AddRight("drop", "Jogar", 68, true, DropHeldMouseItem);
        }

        return list;
    }

    private static void OpenLayoutEditorFromShortcut()
    {
        if (!Main.gameMenu)
        {
            Main.playerInventory = false;
            Main.ingameOptionsWindow = false;
            if (Main.InGameUI?.CurrentState != null)
                IngameFancyUI.Close();
        }

        Core.Editor.TouchControlsEditorSystem.OpenEditor();
    }

    private static void ExecuteEscapeShortcut()
    {
        if (Main.drawingPlayerChat)
        {
            Main.drawingPlayerChat = false;
        }
        else if (Main.mapFullscreen)
        {
            Main.mapFullscreen = false;
            SoundEngine.PlaySound(SoundID.MenuClose);
        }
        else if (!Main.gameMenu && Main.InGameUI?.CurrentState != null)
        {
            IngameFancyUI.Close();
        }
        else if (!Main.gameMenu && Main.ingameOptionsWindow)
        {
            Main.ingameOptionsWindow = false;
            SoundEngine.PlaySound(SoundID.MenuClose);
        }
        else if (!Main.gameMenu && Main.LocalPlayer != null && Main.LocalPlayer.talkNPC >= 0)
        {
            Main.LocalPlayer.SetTalkNPC(-1);
            Main.npcChatText = string.Empty;
            SoundEngine.PlaySound(SoundID.MenuClose);
        }
        else if (!Main.gameMenu && Main.playerInventory)
        {
            Main.playerInventory = false;
            SoundEngine.PlaySound(SoundID.MenuClose);
        }
        else if (Main.gameMenu && Main.menuMode == 11 && Main.MenuUI?.CurrentState == null)
        {
            Main.menuMode = 0;
            SoundEngine.PlaySound(SoundID.MenuClose);
        }
        else
        {
            _injectEscapePulse = true;
        }
    }

    private static (Rectangle Confirm, Rectangle Cancel) GetMirrorBarButtons()
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        int offsetRight = TouchEngineSystem.HudBridge.IsGameplayHudVisible ? 168 : 230;
        RectF group = SafeAreaViewportAdapter.ClampActionBar(
            new RectF(safe.X + safe.Width - offsetRight, safe.Y + 8, 102, 44),
            safe);
        int x = (int)group.X;
        int y = (int)group.Y;
        return (new Rectangle(x, y, 52, 44), new Rectangle(x + 56, y, 46, 44));
    }

    private static List<(string Label, Rectangle Rect, Action OnClick)> GetVirtualCursorPadButtons()
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        const int padW = 212;
        const int padH = 92;
        const int footerReserve = 64;
        RectF clamped = SafeAreaViewportAdapter.ClampActionBar(
            new RectF(safe.X + safe.Width - padW - 8, safe.Y + safe.Height - padH - footerReserve, padW, padH),
            safe);
        int x = (int)clamped.X;
        int y = (int)clamped.Y;
        return new List<(string, Rectangle, Action)>
        {
            ("Esq", new Rectangle(x, y, 64, 44), () => { Main.mouseX = (int)VirtualCursor.X; Main.mouseY = (int)VirtualCursor.Y; PlayerInput.MouseX = Main.mouseX; PlayerInput.MouseY = Main.mouseY; _injectLeftClickPulse = true; }),
            ("Dir", new Rectangle(x + 68, y, 64, 44), () => { Main.mouseX = (int)VirtualCursor.X; Main.mouseY = (int)VirtualCursor.Y; PlayerInput.MouseX = Main.mouseX; PlayerInput.MouseY = Main.mouseY; _injectRightClickPulse = true; }),
            (VirtualCursor.DragLock ? "Soltar" : "Arrastar", new Rectangle(x + 136, y, 76, 44), () => VirtualCursor.DragLock = !VirtualCursor.DragLock),
            ("Rolar+", new Rectangle(x, y + 48, 104, 44), () => ApplyUiScroll(16f)),
            ("Rolar-", new Rectangle(x + 108, y + 48, 104, 44), () => ApplyUiScroll(-16f))
        };
    }

    private static void DrawBtn(SpriteBatch sb, Texture2D atlas, DynamicSpriteFont font, Rectangle src, Rectangle rect, string label)
    {
        sb.Draw(atlas, rect, src, new Color(24, 34, 58, 230));
        Vector2 raw = font.MeasureString(label);
        float scale = 0.75f;
        float availW = MathF.Max(8f, rect.Width - 8f);
        if (raw.X * scale > availW)
            scale = Math.Clamp(availW / MathF.Max(1f, raw.X), 0.35f, scale);
        Vector2 sz = raw * scale;
        var pos = new Vector2(rect.X + (rect.Width - sz.X) * 0.5f, rect.Y + (rect.Height - sz.Y) * 0.5f);
        sb.DrawString(font, label, pos, Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
    }

    public static void ToggleVirtualKeyboardManual()
    {
        ImeDebouncer.ForceToggle(Environment.TickCount64);
        TrySetSdlTextInput(ImeDebouncer.IsTextInputActive);
    }

    private static void SetCursorTo(PointF pos)
    {
        Main.mouseX = (int)pos.X;
        Main.mouseY = (int)pos.Y;
        PlayerInput.MouseX = Main.mouseX;
        PlayerInput.MouseY = Main.mouseY;
        PlayerInput.CacheMousePositionForZoom();
    }

    private static void ReleaseHeldUiButtons()
    {
        if (_uiMouseLeftHeld)
        {
            _uiMouseLeftHeld = false;
            _uiMouseLeftJustPressed = false;
            _uiMouseLeftPendingRelease = true;
        }
        if (_uiMouseRightHeld)
        {
            _uiMouseRightHeld = false;
            _uiMouseRightJustPressed = false;
            _uiMouseRightPendingRelease = true;
        }
    }

    private static void DropHeldMouseItem()
    {
        if (!Main.gameMenu && Main.LocalPlayer != null && !Main.mouseItem.IsAir)
            Main.LocalPlayer.DropSelectedItem();
    }

    private static void ExecuteUiGesture(UiGestureAction action, PointF pos, bool holdContinuous)
    {
        _uiTouchPos = pos;
        SetCursorTo(pos);

        switch (action)
        {
            case UiGestureAction.RightClick:
                _injectRightClickPulse = true;
                break;
            case UiGestureAction.RightClickHold:
                if (holdContinuous)
                {
                    _uiMouseRightHeld = true;
                    _uiMouseRightJustPressed = true;
                    _uiMouseRightPendingRelease = false;
                }
                else
                {
                    _injectRightClickPulse = true;
                }
                break;
            case UiGestureAction.QuickMoveShift:
                _pulseShiftTicks = 2;
                _injectLeftClickPulse = true;
                break;
            case UiGestureAction.FavoriteAlt:
                _pulseAltTicks = 2;
                _injectLeftClickPulse = true;
                break;
            case UiGestureAction.QuickTrashCtrl:
                _pulseCtrlTicks = 2;
                _injectLeftClickPulse = true;
                break;
            case UiGestureAction.DropHeldItem:
                if (!Main.gameMenu && Main.LocalPlayer != null && (!Main.mouseItem.IsAir || !Main.LocalPlayer.HeldItem.IsAir))
                    Main.LocalPlayer.DropSelectedItem();
                break;
            case UiGestureAction.EscapeBack:
                ExecuteEscapeShortcut();
                break;
        }
    }

    public static void ApplyUiScroll(float scrollDeltaY)
    {
        if (MathF.Abs(scrollDeltaY) > 0.01f)
            PlayerInput.ScrollWheelDeltaForUI += (int)MathF.Round(scrollDeltaY * 3f);
    }

    private static void TrySetSdlTextInput(bool active)
    {
        try
        {
            if (active)
            {
                RectF safe = TouchEngineSystem.CurrentSafeArea;
                var rect = Main.drawingPlayerChat && !Main.gameMenu
                    ? new SDL.SDL_Rect { x = (int)(safe.X + safe.Width - 360), y = (int)(safe.Y + safe.Height - 96), w = 340, h = 40 }
                    : new SDL.SDL_Rect { x = (int)safe.X + 8, y = (int)safe.Y + 8, w = Math.Max(100, (int)safe.Width - 180), h = 44 };
                SDL.SDL_SetTextInputRect(ref rect);
                SDL.SDL_StartTextInput();
            }
            else
            {
                SDL.SDL_StopTextInput();
            }
            _imeLastFailed = false;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or TypeLoadException)
        {
            _imeLastFailed = true;
        }
    }
}
