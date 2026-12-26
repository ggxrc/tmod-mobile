#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using SDL2;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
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
    private static bool _releaseRightClickNextTick;
    private static PointF _uiTouchDownPos;
    private static PointF _uiTouchPos;
    private static long? _cursorFingerId;
    private static PointF _cursorLastPos;
    private static bool _injectRightClickPulse;
    private static bool _injectLeftClickPulse;
    private static bool _imeLastFailed;

    public static bool IsUiClickAuthorized =>
        _uiMouseLeftHeld || _uiMouseLeftJustPressed || _injectLeftClickPulse || VirtualCursor.DragLock;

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
        _releaseRightClickNextTick = false;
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

        if (touchActive && _uiTouchHeld)
        {
            ModUiGestureResult hold = GestureTranslator.UpdateHold(Environment.TickCount64, config.LongPressMs);
            if (hold.Action == ModUiActionKind.RightClick)
            {
                _uiMouseLeftHeld = false;
                _uiMouseLeftJustPressed = false;
                _uiMouseLeftPendingRelease = true;
                _injectRightClickPulse = true;
            }
        }

        if (cursorAllowed)
        {
            Main.mouseX = (int)VirtualCursor.X;
            Main.mouseY = (int)VirtualCursor.Y;
            PlayerInput.MouseX = Main.mouseX;
            PlayerInput.MouseY = Main.mouseY;
            PlayerInput.CacheMousePositionForZoom();
        }
        else if (_uiTouchHeld || _uiMouseLeftHeld || _uiMouseLeftPendingRelease || _injectLeftClickPulse || _injectRightClickPulse)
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
        else if (_releaseRightClickNextTick)
        {
            Main.mouseRight = false;
            Main.mouseRightRelease = true;
            PlayerInput.Triggers.Current.MouseRight = false;
            PlayerInput.Triggers.Old.MouseRight = true;
            _releaseRightClickNextTick = false;
        }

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

        MobileConfig config = ModContent.GetInstance<MobileConfig>();
        if (!config.Enabled || TouchEngineSystem.CurrentMode != InputMode.Touch)
            return false;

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

        // 2. Own UI: Manual KB toggle button when UI/Menu is open or IME failed
        if (!TouchEngineSystem.HudBridge.IsGameplayHudVisible || _imeLastFailed)
        {
            Rectangle kbRect = GetManualKbButtonRect();
            if (kbRect.Contains((int)pos.X, (int)pos.Y))
            {
                targetId = "modui:kb_toggle";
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
        MobileConfig config = ModContent.GetInstance<MobileConfig>();
        if (config.Enabled &&
            TouchEngineSystem.CurrentMode == InputMode.Touch &&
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
        MobileConfig config = ModContent.GetInstance<MobileConfig>();
        if (!config.Enabled || TouchEngineSystem.CurrentMode != InputMode.Touch)
            return;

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
            switch (evt.Phase)
            {
                case TouchPhase.Down:
                    if (_uiTouchFingerId.HasValue)
                        return;
                    _uiTouchFingerId = evt.FingerId;
                    _uiTouchHeld = true;
                    _uiDownThisTick = true;
                    _uiTouchDownPos = pos;
                    _uiTouchPos = pos;
                    _uiMouseLeftHeld = true;
                    _uiMouseLeftJustPressed = true;
                    _uiMouseLeftPendingRelease = false;
                    Main.mouseX = (int)pos.X;
                    Main.mouseY = (int)pos.Y;
                    PlayerInput.MouseX = Main.mouseX;
                    PlayerInput.MouseY = Main.mouseY;
                    PlayerInput.CacheMousePositionForZoom();
                    GestureTranslator.OnDown(pos, now);
                    break;
                case TouchPhase.Move:
                    if (_uiTouchFingerId != evt.FingerId)
                        return;
                    _uiTouchPos = pos;
                    Main.mouseX = (int)pos.X;
                    Main.mouseY = (int)pos.Y;
                    PlayerInput.MouseX = Main.mouseX;
                    PlayerInput.MouseY = Main.mouseY;
                    PlayerInput.CacheMousePositionForZoom();
                    ModUiGestureResult mv = GestureTranslator.OnMove(pos, now, config.LongPressMs);
                    if (mv.Action == ModUiActionKind.Scroll)
                    {
                        if (MathF.Abs(pos.Y - _uiTouchDownPos.Y) > MathF.Abs(pos.X - _uiTouchDownPos.X))
                            ApplyUiScroll(mv.ScrollDeltaY);
                    }
                    else if (mv.Action == ModUiActionKind.RightClick)
                    {
                        _uiMouseLeftHeld = false;
                        _uiMouseLeftJustPressed = false;
                        _uiMouseLeftPendingRelease = true;
                        _injectRightClickPulse = true;
                    }
                    break;
                case TouchPhase.Up:
                    if (_uiTouchFingerId != evt.FingerId)
                        return;
                    _uiTouchFingerId = null;
                    _uiTouchHeld = false;
                    _uiTouchPos = pos;
                    Main.mouseX = (int)pos.X;
                    Main.mouseY = (int)pos.Y;
                    PlayerInput.MouseX = Main.mouseX;
                    PlayerInput.MouseY = Main.mouseY;
                    PlayerInput.CacheMousePositionForZoom();
                    ModUiGestureResult up = GestureTranslator.OnUp(now);
                    if (_uiDownThisTick && (up.Action == ModUiActionKind.LeftClick || up.Action == ModUiActionKind.DoubleClick))
                    {
                        _injectLeftClickPulse = true;
                        _uiMouseLeftHeld = false;
                        _uiMouseLeftJustPressed = false;
                    }
                    else if (_uiMouseLeftHeld)
                    {
                        _uiMouseLeftHeld = false;
                        _uiMouseLeftJustPressed = false;
                        _uiMouseLeftPendingRelease = true;
                    }
                    break;
                case TouchPhase.Cancel:
                    if (_uiTouchFingerId != evt.FingerId)
                        return;
                    _uiTouchFingerId = null;
                    _uiTouchHeld = false;
                    _uiDownThisTick = false;
                    _uiMouseLeftHeld = false;
                    _uiMouseLeftJustPressed = false;
                    _uiMouseLeftPendingRelease = true;
                    GestureTranslator.Cancel();
                    break;
            }
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        // MODU-01: Preserve all unknown/third-party GameInterfaceLayer entries intact.
        // Never mutate Main.UIScaleWanted destructively.
        if (Main.dedServ)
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

    private static void DrawOverlay(SpriteBatch spriteBatch)
    {
        MobileConfig config = ModContent.GetInstance<MobileConfig>();
        if (!config.Enabled || TouchEngineSystem.CurrentMode != InputMode.Touch)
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
        MobileConfig config = ModContent.GetInstance<MobileConfig>();
        if (!config.Enabled || TouchEngineSystem.CurrentMode != InputMode.Touch)
            return;

        Texture2D? atlas = HudAtlas.Texture;
        DynamicSpriteFont? font = FontAssets.MouseText?.Value;
        if (atlas == null || font == null)
            return;

        AtlasRect pill = HudAtlasMap.BadgePill;
        var src = new Rectangle(pill.X, pill.Y, pill.Width, pill.Height);

        // Long-press radial indicator (HoldRing)
        if (_uiTouchHeld && GestureTranslator.LongPressProgress > 0.05f)
        {
            int idx = Math.Clamp((int)MathF.Round(Math.Clamp(GestureTranslator.LongPressProgress, 0f, 1f) * (HudAtlasMap.HoldRing.Length - 1)), 0, HudAtlasMap.HoldRing.Length - 1);
            AtlasRect radial = HudAtlasMap.HoldRing[idx];
            var rSrc = new Rectangle(radial.X, radial.Y, radial.Width, radial.Height);
            spriteBatch.Draw(atlas, new Rectangle((int)_uiTouchPos.X - 24, (int)_uiTouchPos.Y - 24, 48, 48), rSrc, Color.Gold);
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

        // Manual KB button on UI / Menu screens (or after IME failure)
        if (!TouchEngineSystem.HudBridge.IsGameplayHudVisible || _imeLastFailed)
            DrawBtn(spriteBatch, atlas, font, src, GetManualKbButtonRect(), "KB");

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

    private static Rectangle GetManualKbButtonRect()
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        RectF clamped = SafeAreaViewportAdapter.ClampActionBar(
            new RectF(safe.X + safe.Width - 60, safe.Y + 8, 52, 44),
            safe);
        return new Rectangle((int)clamped.X, (int)clamped.Y, (int)clamped.Width, (int)clamped.Height);
    }

    private static (Rectangle Confirm, Rectangle Cancel) GetMirrorBarButtons()
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        RectF group = SafeAreaViewportAdapter.ClampActionBar(
            new RectF(safe.X + safe.Width - 168, safe.Y + 8, 102, 44),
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
        sb.DrawString(font, label, new Vector2(rect.X + 8, rect.Y + 8), Color.White, 0f, Vector2.Zero, 0.75f, SpriteEffects.None, 0f);
    }

    public static void ToggleVirtualKeyboardManual()
    {
        ImeDebouncer.ForceToggle(Environment.TickCount64);
        TrySetSdlTextInput(ImeDebouncer.IsTextInputActive);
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
