#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using tModMobile.Common.Config;
using tModMobile.Core.Editor;
using tModMobile.Core.Touch;
using tModMobile.Domain.Editor;
using tModMobile.Domain.Hud;
using tModMobile.Domain.Input;

namespace tModMobile.Core.HUD;

public sealed class HudRuntimeBridge
{
    private static readonly FieldInfo? SmartCursorWantedMouseField =
        typeof(Main).GetField("SmartCursorWanted_Mouse", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
    private static readonly PropertyInfo? SmartCursorWantedMouseProp =
        typeof(Main).GetProperty("SmartCursorWanted_Mouse", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
    private static readonly FieldInfo? SmartCursorWantedGamePadField =
        typeof(Main).GetField("SmartCursorWanted_GamePad", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
    private static readonly PropertyInfo? SmartCursorWantedGamePadProp =
        typeof(Main).GetProperty("SmartCursorWanted_GamePad", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
    private static readonly Dictionary<int, bool> ModTileRightClickCache = new();

    private readonly Dictionary<long, HudControlId> _fingerControls = new();
    private readonly HashSet<HudControlId> _pressedControls = new();
    private readonly Dictionary<long, PointF> _mapFingers = new();
    private readonly MovementStickLogic _moveStick = new();

    private bool _worldTouchWasDown;
    private bool _worldTapInteractActive;
    private bool _worldTapInteractPulseThisTick;
    private PointF _worldTapInteractTarget;
    private bool _worldTapInteractIsTile;
    private int _worldTapInteractTileX;
    private int _worldTapInteractTileY;

    private RectF _minimapRect;
    private long? _moveStickFingerId;
    private PointF _moveStickScreenPos;
    private bool _hasMoveStickUpdate;

    private long? _aimStickFingerId;
    private PointF _aimStickScreenPos;
    private PointF _aimStickOffset;
    private PointF _lastAimDir = new(1f, 0f);
    private float _lastAimMag = 0.6f;
    private AimCursorMode _cursorMode = AimCursorMode.PrecisionTile;
    private bool _hasPinnedWorldTarget;
    private PointF _pinnedWorldTarget;

    private long? _grappleFingerId;
    private PointF _grappleOffset;
    private bool _grappleDragged;
    private PointF _grappleFireDir;

    private AimUseMode? _sessionAimOverride;
    private AimUseMode _lastConfigAimUseMode = AimUseMode.ByItemType;
    private bool _sessionAutoSwing = true;
    private bool _lastConfigAutoSwing = true;

    private int _lockedNpcIndex = -1;
    private string _statusLabelText = string.Empty;
    private long _statusLabelExpiresAtMs;
    private bool _worldPinchLatch;
    private bool _mapDragged;
    private bool _mapPinched;
    private PointF _pendingMapPanDelta;

    private bool _jumpPressedThisTick;
    private bool _grappleFiredThisTick;
    private bool _interactPressedThisTick;
    private bool _smartCursorPressedThisTick;
    private bool _quickHealPressedThisTick;
    private bool _quickManaPressedThisTick;
    private bool _quickBuffPressedThisTick;
    private bool _quickMountPressedThisTick;
    private int _pendingHotbarSlot = -1;

    private bool _prevInjectedAimUseHeld;
    private bool _prevInjectedInteract;
    private bool _prevInjectedLeft;
    private bool _prevInjectedRight;
    private bool _prevInjectedUp;
    private bool _prevInjectedDown;
    private bool _prevInjectedJump;
    private bool _prevInjectedGrapple;
    private bool _prevInjectedSmartCursor;
    private bool _prevInjectedQuickHeal;
    private bool _prevInjectedQuickMana;
    private bool _prevInjectedQuickBuff;
    private bool _prevInjectedQuickMount;

    public HudLayout CurrentLayout { get; private set; } = HudLayoutBuilder.Build(
        default,
        default,
        1f,
        MovementStickMode.Dynamic,
        HotbarOrientation.Horizontal,
        true,
        0,
        false,
        default);

    public RectControl CurrentCycleProfile { get; private set; }
    public CustomButtonLayout[] CurrentCustomButtons { get; private set; } = Array.Empty<CustomButtonLayout>();
    public IReadOnlyDictionary<HudControlId, float> CurrentOpacities { get; private set; } = new Dictionary<HudControlId, float>();

    private readonly Dictionary<long, CustomKeybindButtonSpec> _fingerCustomButtons = new();
    private readonly HashSet<string> _pendingTapCustomButtonIds = new();

    public bool IsGameplayHudVisible { get; private set; }
    public bool CanMoveInInventory { get; private set; }
    public bool HotbarExpanded { get; private set; } = true;
    public bool HasAnyHudClaim => _fingerControls.Count > 0;

    public bool HasUiBlockingClaim
    {
        get
        {
            foreach (HudControlId id in _fingerControls.Values)
            {
                if (IsUiBlockingControl(id))
                    return true;
            }

            return false;
        }
    }

    public bool SuppressWorldClick { get; private set; }
    public bool SuppressRightClick { get; private set; }
    public InputIntent LastIntent { get; private set; } = InputIntent.Empty;
    public AimUseMode EffectiveAimMode { get; private set; } = AimUseMode.AimOnly;
    public bool EffectiveAutoSwing { get; private set; } = true;
    public MovementStickLogic MoveStick => _moveStick;
    public bool AimStickActive => _aimStickFingerId.HasValue;
    public PointF AimStickOffset => _aimStickOffset;
    public AimCursorMode CursorMode => _cursorMode;
    public bool IsQuickAimMode => _cursorMode == AimCursorMode.QuickAim;
    public bool HasAimCursor { get; private set; }
    public PointF AimCursorWorldPos { get; private set; }
    public PointF AimCursorScreenPos { get; private set; }
    public bool AimCursorIsTileTarget { get; private set; }
    public bool GrapplePreviewActive { get; private set; }
    public PointF GrapplePreviewDir { get; private set; }
    public int LockedNpcIndex => _lockedNpcIndex;
    public string StatusLabelText => Environment.TickCount64 < _statusLabelExpiresAtMs ? _statusLabelText : string.Empty;

    public bool IsControlPressed(HudControlId id) => _pressedControls.Contains(id);

    public bool IsCustomButtonPressed(string id)
    {
        foreach (CustomKeybindButtonSpec spec in _fingerCustomButtons.Values)
        {
            if (string.Equals(spec.Id, id, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    public static bool IsUiBlockingControl(HudControlId id) => id switch
    {
        HudControlId.HotbarSlot0 or
        HudControlId.HotbarSlot1 or
        HudControlId.HotbarSlot2 or
        HudControlId.HotbarSlot3 or
        HudControlId.HotbarSlot4 or
        HudControlId.HotbarSlot5 or
        HudControlId.HotbarSlot6 or
        HudControlId.HotbarSlot7 or
        HudControlId.HotbarSlot8 or
        HudControlId.HotbarSlot9 or
        HudControlId.HotbarCollapseToggle or
        HudControlId.QuickHeal or
        HudControlId.QuickMana or
        HudControlId.QuickBuff or
        HudControlId.Mount or
        HudControlId.AimModeToggle or
        HudControlId.AutoSwingToggle or
        HudControlId.ZoomIn or
        HudControlId.ZoomOut or
        HudControlId.MapCloseX or
        HudControlId.Backpack or
        HudControlId.Pause or
        HudControlId.Chat => true,
        _ => false
    };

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

        if (config.AimUseMode != _lastConfigAimUseMode)
        {
            _sessionAimOverride = null;
            _lastConfigAimUseMode = config.AimUseMode;
        }

        if (config.AutoSwingEnabled != _lastConfigAutoSwing)
        {
            _sessionAutoSwing = config.AutoSwingEnabled;
            _lastConfigAutoSwing = config.AutoSwingEnabled;
        }

        bool wasGameplayHud = IsGameplayHudVisible;
        bool wasInvMove = CanMoveInInventory;

        Player? player = !Main.gameMenu ? Main.LocalPlayer : null;
        var ctx = new HudVisibilityContext(
            ModEnabled: config.Enabled,
            IsTouchMode: isTouchMode,
            GameMenu: Main.gameMenu,
            PlayerInventory: Main.playerInventory,
            MapFullscreen: Main.mapFullscreen,
            DrawingPlayerChat: Main.drawingPlayerChat,
            TalkNpc: player?.talkNPC ?? -1,
            Chest: player?.chest ?? -1,
            InGameUiOpen: Main.InGameUI?.CurrentState != null || Main.ingameOptionsWindow,
            NpcShop: Main.npcShop,
            EditorOpen: TouchControlsEditorSystem.IsEditorOpen);

        IsGameplayHudVisible = HudVisibilityPolicy.ShouldShowGameplayHud(ctx);
        CanMoveInInventory = HudVisibilityPolicy.CanMoveInInventory(ctx);
        EffectiveAutoSwing = _sessionAutoSwing;
        EffectiveAimMode = ItemUseClassifier.ResolveEffectiveMode(
            _sessionAimOverride ?? config.AimUseMode,
            BuildItemUseFacts(player?.HeldItem));

        LayoutProfile activeProfile = TouchControlsEditorSystem.ActiveProfileForHud;
        _minimapRect = (Main.mapEnabled && Main.mapReady && Main.mapStyle == 1 && activeProfile.Minimap.Enabled)
            ? VanillaUiLayoutMath.ComputeMinimapRect(activeProfile.Minimap, safeArea, Main.UIScale, vp.ScreenWidth, vp.ScreenHeight)
            : default;

        float baseScale = CoordinateMapper.ComputeResponsiveScale(vp.ScreenHeight > 0f ? vp.ScreenHeight : safeArea.Height);
        RectF defaultMinimapAnchor = HudLayoutBuilder.ComputeDefaultMinimapAnchor(safeArea, baseScale);

        int selectedSlot = player != null ? player.selectedItem : 0;
        HotbarOrientation effectiveOrientation = config.ResolveEffectiveOrientation(activeProfile.BaseOrientation);
        HudLayout baseLayout = HudLayoutBuilder.Build(
            vp,
            safeArea,
            scale,
            config.MovementStickMode,
            effectiveOrientation,
            HotbarExpanded,
            selectedSlot,
            config.ShowZoomButtons,
            defaultMinimapAnchor,
            activeProfile.HotbarCorner);

        AppliedHudLayout applied = ProfileLayoutApplier.Apply(
            baseLayout,
            activeProfile,
            safeArea,
            scale,
            activeMods: TouchControlsEditorSystem.GetActiveModNames());
        CurrentLayout = applied.Layout;
        CurrentCycleProfile = applied.CycleProfile;
        CurrentCustomButtons = applied.CustomButtons;
        CurrentOpacities = applied.OpacityMultipliers;

        if (wasGameplayHud != IsGameplayHudVisible || wasInvMove != CanMoveInInventory ||
            (!IsGameplayHudVisible && !CanMoveInInventory && _fingerControls.Count > 0))
        {
            ReleaseGameplayControls(keepMapClose: Main.mapFullscreen);
            _fingerCustomButtons.Clear();
            _pendingTapCustomButtonIds.Clear();
        }
    }

    public TouchLayer HitTest(
        PointF screenPos,
        out HudControlId control)
    {
        control = HudControlId.None;

        if (Main.mapFullscreen)
        {
            if (CurrentLayout.MapCloseX.IsVisible && CurrentLayout.MapCloseX.HitRect.Contains(screenPos.X, screenPos.Y))
            {
                control = HudControlId.MapCloseX;
                return TouchLayer.Hud;
            }

            return TouchLayer.Map;
        }

        if (IsGameplayHudVisible)
        {
            if (CurrentCycleProfile.IsVisible && CurrentCycleProfile.HitRect.Contains(screenPos.X, screenPos.Y))
            {
                control = HudControlId.CycleProfile;
                return TouchLayer.Hud;
            }

            if (ProfileLayoutApplier.HitTestCustomButton(CurrentCustomButtons, screenPos) >= 0)
            {
                control = HudControlId.None;
                return TouchLayer.Hud;
            }

            HudControlId hit = HudLayoutBuilder.HitTestGameplay(
                CurrentLayout,
                screenPos,
                allowMoveStick: !_moveStickFingerId.HasValue,
                allowAimStick: !_aimStickFingerId.HasValue);
            if (hit != HudControlId.None)
            {
                control = hit;
                return TouchLayer.Hud;
            }

            if (HudLayoutBuilder.IsHotbarInternalGap(CurrentLayout, screenPos))
            {
                control = HudControlId.None;
                return TouchLayer.Hud;
            }

            if (_minimapRect.Width > 0f && _minimapRect.Height > 0f && _minimapRect.Contains(screenPos.X, screenPos.Y))
                return TouchLayer.Map;
        }

        if (!IsGameplayHudVisible && CanMoveInInventory)
        {
            if (!_moveStickFingerId.HasValue && HudLayoutBuilder.IsPointInMoveStickActivationArea(CurrentLayout, screenPos))
            {
                control = HudControlId.MoveStick;
                return TouchLayer.Hud;
            }

            // Let all other touches fall through to UniversalModUiSystem / native Terraria UI.
            control = HudControlId.None;
            return TouchLayer.Ui;
        }

        return Main.gameMenu ? TouchLayer.Ui : TouchLayer.World;
    }

    public void ProcessTouchEvent(
        RawTouchEvent evt,
        PointF screenPos,
        TouchLayer owner,
        HudControlId hitControl,
        MobileConfig config)
    {
        if (owner == TouchLayer.Map)
        {
            ProcessMapTouchEvent(evt, screenPos);
            return;
        }

        if (owner != TouchLayer.Hud)
            return;

        switch (evt.Phase)
        {
            case TouchPhase.Down:
                if (!IsGameplayHudVisible && CanMoveInInventory)
                {
                    if (hitControl == HudControlId.MoveStick && _moveStickFingerId.HasValue)
                        return;

                    if (hitControl is HudControlId.MoveStick or HudControlId.Jump)
                    {
                        _fingerControls[evt.FingerId] = hitControl;
                        _pressedControls.Add(hitControl);
                        HandleHudDown(evt.FingerId, hitControl, screenPos, config);
                    }
                    return;
                }

                if (hitControl == HudControlId.None)
                {
                    int customIdx = ProfileLayoutApplier.HitTestCustomButton(CurrentCustomButtons, screenPos);
                    if (customIdx >= 0)
                    {
                        CustomKeybindButtonSpec spec = CurrentCustomButtons[customIdx].Spec;
                        if (ModKeybindBridge.IsKeybindAvailable(spec.ModName, spec.KeybindName))
                        {
                            _fingerCustomButtons[evt.FingerId] = spec;
                            if (spec.TriggerMode == KeybindTriggerMode.Tap)
                                _pendingTapCustomButtonIds.Add(spec.Id);
                        }
                    }
                    return;
                }

                if ((hitControl == HudControlId.MoveStick && _moveStickFingerId.HasValue) ||
                    (hitControl == HudControlId.AimStick && _aimStickFingerId.HasValue))
                {
                    return;
                }

                _fingerControls[evt.FingerId] = hitControl;
                _pressedControls.Add(hitControl);
                HandleHudDown(evt.FingerId, hitControl, screenPos, config);
                break;

            case TouchPhase.Move:
                if (_fingerControls.TryGetValue(evt.FingerId, out HudControlId activeCtrl))
                    HandleHudMove(evt.FingerId, activeCtrl, screenPos);
                break;

            case TouchPhase.Up:
            case TouchPhase.Cancel:
            default:
                _fingerCustomButtons.Remove(evt.FingerId);

                if (!_fingerControls.Remove(evt.FingerId, out HudControlId released))
                    return;

                if (!HasFingerForControl(released))
                    _pressedControls.Remove(released);

                HandleHudRelease(evt.FingerId, released, screenPos, evt.Phase == TouchPhase.Up, config);
                break;
        }
    }

    public void OnGesture(GestureEvent gesture)
    {
        if (Main.mapFullscreen || !IsGameplayHudVisible || gesture.Owner != TouchLayer.Map)
            return;

        if (_minimapRect.Width <= 0f || _minimapRect.Height <= 0f)
            return;

        if (gesture.Kind is GestureKind.Tap or GestureKind.DoubleTap)
        {
            Main.mapFullscreen = true;
            if (!Main.gameMenu && Main.LocalPlayer != null &&
                (!float.IsFinite(Main.mapFullscreenPos.X) || !float.IsFinite(Main.mapFullscreenPos.Y) ||
                 Main.mapFullscreenPos.X < 0f || Main.mapFullscreenPos.Y < 0f))
            {
                Main.mapFullscreenPos = Main.LocalPlayer.Center / 16f;
            }

            if (!float.IsFinite(Main.mapFullscreenScale) || Main.mapFullscreenScale <= 0f)
                Main.mapFullscreenScale = 2.5f;

            SoundEngine.PlaySound(SoundID.MenuOpen);
        }
    }

    public void ApplyTick(
        ViewportSnapshot vp,
        float scale,
        MobileConfig config,
        bool isTouchMode,
        IReadOnlyCollection<ActiveFinger> activeFingers,
        GestureRecognizer gestures,
        bool hasWorldTouch = false,
        PointF worldTouchScreen = default,
        bool worldQuickTap = false)
    {
        if (!TouchEngineSystem.IsTouchActive || !isTouchMode)
            return;

        int worldFingerCount = 0;
        int mapFingerCount = 0;
        foreach (ActiveFinger finger in activeFingers)
        {
            if (finger.Owner == TouchLayer.World)
                worldFingerCount++;
            else if (finger.Owner == TouchLayer.Map)
                mapFingerCount++;
        }

        float worldPinch = gestures.ComputePinchDelta(activeFingers, scale, TouchLayer.World);
        if (worldFingerCount >= 2)
        {
            _worldPinchLatch = true;
            if (!Main.mapFullscreen && float.IsFinite(worldPinch) && MathF.Abs(worldPinch) > 0f)
            {
                float currentZoom = float.IsFinite(Main.GameZoomTarget) ? Main.GameZoomTarget : 1f;
                Main.GameZoomTarget = MathHelper.Clamp(currentZoom + worldPinch * 0.004f, 1.0f, 2.0f);
            }
        }
        else if (worldFingerCount == 0)
        {
            _worldPinchLatch = false;
        }

        float mapPinch = gestures.ComputePinchDelta(activeFingers, scale, TouchLayer.Map);
        if (Main.mapFullscreen)
        {
            if (mapFingerCount >= 2)
            {
                _mapPinched = true;
                if (!float.IsFinite(Main.mapFullscreenScale) || Main.mapFullscreenScale <= 0f)
                    Main.mapFullscreenScale = 2.5f;

                if (float.IsFinite(mapPinch) && MathF.Abs(mapPinch) > 0f)
                    Main.mapFullscreenScale = MathHelper.Clamp(Main.mapFullscreenScale * (1f + mapPinch * 0.008f), 1f, 16f);

                PlayerInput.ScrollWheelDelta = 0;
                PlayerInput.ScrollWheelDeltaForUI = 0;
            }
            else if (mapFingerCount == 1 && !_mapPinched &&
                (MathF.Abs(_pendingMapPanDelta.X) > 0f || MathF.Abs(_pendingMapPanDelta.Y) > 0f))
            {
                float invScale = 1f / MathF.Max(0.5f, Main.mapFullscreenScale);
                float nextX = Main.mapFullscreenPos.X - _pendingMapPanDelta.X * invScale;
                float nextY = Main.mapFullscreenPos.Y - _pendingMapPanDelta.Y * invScale;
                float maxX = MathF.Max(10f, Main.maxTilesX - 10f);
                float maxY = MathF.Max(10f, Main.maxTilesY - 10f);
                Main.mapFullscreenPos = new Vector2(
                    MathHelper.Clamp(nextX, 10f, maxX),
                    MathHelper.Clamp(nextY, 10f, maxY));
            }
        }
        _pendingMapPanDelta = default;

        if (mapFingerCount == 0)
        {
            _mapDragged = false;
            _mapPinched = false;
        }

        bool mapGestureActive = Main.mapFullscreen && (_mapDragged || _mapPinched || mapFingerCount >= 2);
        SuppressWorldClick = _worldPinchLatch || worldFingerCount >= 2 || mapGestureActive;
        SuppressRightClick = mapGestureActive;

        Player? player = (!Main.gameMenu && isTouchMode && config.Enabled) ? Main.LocalPlayer : null;
        if (player == null || (!IsGameplayHudVisible && !CanMoveInInventory))
        {
            HasAimCursor = false;
            AimCursorIsTileTarget = false;
            ModKeybindBridge.ReleaseOwnedKeys();
            ReleaseInjectedMouse();
            ClearDirectionalAndActionTriggers();
            ClearOneTickPulses();
            _prevInjectedAimUseHeld = false;
            _prevInjectedInteract = false;
            LastIntent = InputIntent.Empty;
            return;
        }

        if (!IsGameplayHudVisible && CanMoveInInventory)
        {
            HasAimCursor = false;
            AimCursorIsTileTarget = false;
            ModKeybindBridge.ReleaseOwnedKeys();
            ReleaseInjectedMouse();

            MovementStickOutput invMove = default;
            if (_moveStickFingerId.HasValue && _moveStick.IsActive && _hasMoveStickUpdate)
                invMove = _moveStick.OnMove(_moveStickScreenPos, CurrentLayout.MoveStickDragRadius, Environment.TickCount64);

            LayoutProfile invProfile = TouchControlsEditorSystem.ActiveProfileForHud;
            bool invMoveLeft = invMove.MoveLeft;
            bool invMoveRight = invMove.MoveRight;
            bool invMoveUp = invProfile.MoveStickSwipeUpJump && invMove.SwipeUpJump;
            bool invMoveDown = invProfile.MoveStickSwipeDownDrop && invMove.SwipeDownDrop;
            bool invJumpHeld = invMoveUp;
            bool invJumpPressed = _jumpPressedThisTick || (invJumpHeld && !_prevInjectedJump);

            TriggersSet invCurrent = PlayerInput.Triggers.Current;
            TriggersSet invOld = PlayerInput.Triggers.Old;
            if (invMoveLeft || _prevInjectedLeft) { invCurrent.Left = invMoveLeft; invOld.Left = _prevInjectedLeft; }
            if (invMoveRight || _prevInjectedRight) { invCurrent.Right = invMoveRight; invOld.Right = _prevInjectedRight; }
            if (invMoveUp || _prevInjectedUp) { invCurrent.Up = invMoveUp; invOld.Up = _prevInjectedUp; }
            if (invMoveDown || _prevInjectedDown) { invCurrent.Down = invMoveDown; invOld.Down = _prevInjectedDown; }
            if (invJumpHeld || _prevInjectedJump) { invCurrent.Jump = invJumpHeld; invOld.Jump = _prevInjectedJump; }

            _prevInjectedAimUseHeld = false;
            _prevInjectedInteract = false;
            _prevInjectedLeft = invMoveLeft;
            _prevInjectedRight = invMoveRight;
            _prevInjectedUp = invMoveUp;
            _prevInjectedDown = invMoveDown;
            _prevInjectedJump = invJumpHeld;
            _prevInjectedGrapple = false;
            _prevInjectedSmartCursor = false;
            _prevInjectedQuickHeal = false;
            _prevInjectedQuickMana = false;
            _prevInjectedQuickBuff = false;
            _prevInjectedQuickMount = false;
            ClearOneTickPulses();

            LastIntent = new InputIntent(
                MoveX: invMove.MoveX,
                MoveY: invMove.MoveY,
                JumpHeld: invJumpHeld,
                JumpPressed: invJumpPressed,
                UseItemHeld: false,
                AimX: 0f,
                AimY: 0f,
                MoveLeft: invMoveLeft,
                MoveRight: invMoveRight,
                MoveUp: invMoveUp,
                MoveDown: invMoveDown,
                DropPlatformHeld: invMoveDown,
                GrappleFired: false,
                GrappleAimX: 0f,
                GrappleAimY: 0f,
                InteractPressed: false,
                SmartCursorPressed: false,
                LockOnPressed: false,
                QuickHealPressed: false,
                QuickManaPressed: false,
                QuickBuffPressed: false,
                QuickMountPressed: false,
                SelectedHotbarSlot: -1,
                AutoSwingPulse: false);
            return;
        }

        if (_lockedNpcIndex >= 0 &&
            (Main.npc == null || _lockedNpcIndex >= Main.npc.Length ||
             !Main.npc[_lockedNpcIndex].active || !Main.npc[_lockedNpcIndex].CanBeChasedBy()))
        {
            _lockedNpcIndex = -1;
        }

        MovementStickOutput moveOut = default;
        if (_moveStickFingerId.HasValue && _moveStick.IsActive && _hasMoveStickUpdate)
            moveOut = _moveStick.OnMove(_moveStickScreenPos, CurrentLayout.MoveStickDragRadius, Environment.TickCount64);

        bool moveLeft = moveOut.MoveLeft;
        bool moveRight = moveOut.MoveRight;
        LayoutProfile activeProfile = TouchControlsEditorSystem.ActiveProfileForHud;
        bool moveUp = activeProfile.MoveStickSwipeUpJump && moveOut.SwipeUpJump;
        bool moveDown = activeProfile.MoveStickSwipeDownDrop && moveOut.SwipeDownDrop;
        bool jumpHeld = HasFingerForControl(HudControlId.Jump) || moveUp;
        bool jumpPressed = _jumpPressedThisTick || (jumpHeld && !_prevInjectedJump);
        bool dropPlatformHeld = moveDown;

        ModKeybindBridge.BeginTick();
        foreach (CustomKeybindButtonSpec spec in _fingerCustomButtons.Values)
        {
            if (spec.TriggerMode == KeybindTriggerMode.Hold)
                ModKeybindBridge.FireKeybind(spec.ModName, spec.KeybindName);
        }

        if (_pendingTapCustomButtonIds.Count > 0)
        {
            foreach (string id in _pendingTapCustomButtonIds)
            {
                CustomKeybindButtonSpec? spec = activeProfile.CustomButtons.Find(b => b.Id == id);
                if (spec != null)
                    ModKeybindBridge.FireKeybind(spec.ModName, spec.KeybindName);
            }
            _pendingTapCustomButtonIds.Clear();
        }
        ModKeybindBridge.EndTick();

        Item? heldItem = player.HeldItem;
        AimUseMode configuredAimMode = _sessionAimOverride ?? config.AimUseMode;
        EffectiveAimMode = ItemUseClassifier.ResolveEffectiveMode(
            configuredAimMode,
            BuildItemUseFacts(heldItem));
        EffectiveAutoSwing = _sessionAutoSwing;

        bool isTool = heldItem != null &&
            (heldItem.pick > 0 || heldItem.axe > 0 || heldItem.hammer > 0 ||
             heldItem.createTile >= 0 || heldItem.createWall >= 0);
        float toolMaxDist = MathF.Max(160f, (Player.tileRangeX + 2) * 16f);
        var playerCenter = new PointF(player.Center.X, player.Center.Y);

        float aimX = 0f;
        float aimY = 0f;
        bool useItemHeld = false;
        bool autoSwingPulse = false;
        bool hasActiveStickAim = false;
        bool hasActiveWorldAim = false;
        PointF resolvedAimWorld = playerCenter;
        bool resolvedIsTileTarget = false;

        if (_aimStickFingerId.HasValue)
        {
            float dx = _aimStickScreenPos.X - CurrentLayout.AimStick.Center.X;
            float dy = _aimStickScreenPos.Y - CurrentLayout.AimStick.Center.Y;
            StickOutput stick = JoystickKinematics.Evaluate(dx, dy, CurrentLayout.AimStickDragRadius, MovementStickLogic.DeadzoneFraction);
            _aimStickOffset = ClampOffset(dx, dy, CurrentLayout.AimStickDragRadius);
            aimX = stick.X;
            aimY = stick.Y;

            if (!stick.InDeadzone)
            {
                AimCursorResolution res = AimCursorLogic.ResolveStickTarget(
                    playerCenter,
                    new PointF(stick.X, stick.Y),
                    _cursorMode,
                    isTool,
                    toolMaxDist);
                _lastAimDir = res.Direction;
                _lastAimMag = res.Magnitude;
                _hasPinnedWorldTarget = false;
                resolvedAimWorld = res.WorldTarget;
                resolvedIsTileTarget = res.IsTileSnapped;
                hasActiveStickAim = true;

                if (EffectiveAimMode == AimUseMode.AimAndUse && heldItem != null && heldItem.type > 0)
                {
                    useItemHeld = true;
                    if (EffectiveAutoSwing && !heldItem.autoReuse && !heldItem.channel &&
                        player.itemAnimation == 0 && player.reuseDelay == 0)
                    {
                        autoSwingPulse = true;
                    }
                }
            }

            if (_lockedNpcIndex >= 0)
            {
                Vector2 toNpc = Main.npc[_lockedNpcIndex].Center - player.Center;
                float len = toNpc.Length();
                if (len > 0.001f)
                {
                    _lastAimDir = new PointF(toNpc.X / len, toNpc.Y / len);
                    _lastAimMag = 1f;
                    _hasPinnedWorldTarget = false;
                    resolvedAimWorld = new PointF(Main.npc[_lockedNpcIndex].Center.X, Main.npc[_lockedNpcIndex].Center.Y);
                    resolvedIsTileTarget = false;
                    hasActiveStickAim = true;
                }
            }
        }
        else if ((hasWorldTouch || worldQuickTap) && !SuppressWorldClick)
        {
            PointF rawWorld = CoordinateMapper.ScreenToWorld(worldTouchScreen, vp);
            if (player.mouseInterface)
            {
                // Keep exact cursor position over floating third-party mod UIs during gameplay.
                resolvedAimWorld = rawWorld;
                resolvedIsTileTarget = false;
                hasActiveWorldAim = true;
            }
            else
            {
                bool isNewWorldDown = (hasWorldTouch && !_worldTouchWasDown) || (worldQuickTap && !hasWorldTouch);
                if (isNewWorldDown &&
                    WorldTapInteractionPolicy.CanTapInteractWorld(BuildItemUseFacts(heldItem), _cursorMode) &&
                    TryFindWorldInteractTarget(player, rawWorld, out PointF iTarget, out bool iIsTile, out int iTx, out int iTy))
                {
                    _worldTapInteractActive = true;
                    _worldTapInteractPulseThisTick = true;
                    _worldTapInteractTarget = iTarget;
                    _worldTapInteractIsTile = iIsTile;
                    _worldTapInteractTileX = iTx;
                    _worldTapInteractTileY = iTy;
                }

                if (_worldTapInteractActive)
                {
                    resolvedAimWorld = _worldTapInteractTarget;
                    resolvedIsTileTarget = _worldTapInteractIsTile;
                    hasActiveWorldAim = true;
                    useItemHeld = false;
                    autoSwingPulse = false;
                }
                else
                {
                    AimCursorResolution res = AimCursorLogic.ResolveWorldTouchTarget(
                        playerCenter,
                        rawWorld,
                        _cursorMode,
                        isTool,
                        ResolveCurrentAimOrFacingDir(player));
                    _lastAimDir = res.Direction;
                    _lastAimMag = res.Magnitude;
                    if (_cursorMode == AimCursorMode.PrecisionTile)
                    {
                        _hasPinnedWorldTarget = true;
                        _pinnedWorldTarget = res.WorldTarget;
                    }
                    else
                    {
                        _hasPinnedWorldTarget = false;
                    }

                    resolvedAimWorld = res.WorldTarget;
                    resolvedIsTileTarget = res.IsTileSnapped;
                    hasActiveWorldAim = true;

                    if (heldItem != null && heldItem.type > 0 && configuredAimMode != AimUseMode.AimOnly)
                    {
                        useItemHeld = true;
                        if (EffectiveAutoSwing && !heldItem.autoReuse && !heldItem.channel &&
                            player.itemAnimation == 0 && player.reuseDelay == 0)
                        {
                            autoSwingPulse = true;
                        }
                    }
                }
            }
        }

        if (!hasWorldTouch && !_worldTapInteractPulseThisTick)
            _worldTapInteractActive = false;
        _worldTouchWasDown = hasWorldTouch;

        bool useItemButtonHeld = HasFingerForControl(HudControlId.UseItem);
        bool useItemButtonActive = useItemButtonHeld && heldItem != null && heldItem.type > 0;
        if (useItemButtonActive)
        {
            useItemHeld = true;
            if (EffectiveAutoSwing && !heldItem!.autoReuse && !heldItem.channel &&
                player.itemAnimation == 0 && player.reuseDelay == 0)
            {
                autoSwingPulse = true;
            }
        }

        bool grappleFired = _grappleFiredThisTick;
        bool worldTapInteractHeld = _worldTapInteractActive || _worldTapInteractPulseThisTick;
        bool interactHeld = HasFingerForControl(HudControlId.Interact) || _interactPressedThisTick || worldTapInteractHeld;
        bool quickHealPressed = _quickHealPressedThisTick;
        bool quickManaPressed = _quickManaPressedThisTick;
        bool quickBuffPressed = _quickBuffPressedThisTick;
        bool quickMountPressed = _quickMountPressedThisTick;
        int selectedHotbarSlot = _pendingHotbarSlot;

        // Cursor priority: GrappleFired > ActiveAimStick > ActiveWorldTouch > Interact(SmartInteract) > LockOn > Idle.
        PointF gDir = default;
        PointF worldTarget;
        bool targetIsTile = false;
        if (grappleFired)
        {
            gDir = NormalizeOrFallback(_grappleFireDir, ResolveCurrentAimOrFacingDir(player));
            worldTarget = new PointF(player.Center.X + gDir.X * 240f, player.Center.Y + gDir.Y * 240f);
        }
        else if (hasActiveStickAim || hasActiveWorldAim)
        {
            worldTarget = resolvedAimWorld;
            targetIsTile = resolvedIsTileTarget;
        }
        else if (interactHeld && Main.SmartInteractX >= 0 && Main.SmartInteractY >= 0)
        {
            worldTarget = new PointF(Main.SmartInteractX * 16f + 8f, Main.SmartInteractY * 16f + 8f);
            targetIsTile = true;
        }
        else if (_lockedNpcIndex >= 0)
        {
            Vector2 npcCenter = Main.npc[_lockedNpcIndex].Center;
            worldTarget = new PointF(npcCenter.X, npcCenter.Y);
        }
        else
        {
            IdleCursorResolution idle = AimCursorLogic.ResolveIdleTarget(
                playerCenter,
                _lastAimDir,
                _lastAimMag,
                _cursorMode,
                isTool,
                _hasPinnedWorldTarget,
                _pinnedWorldTarget,
                moveLeft,
                moveRight);
            _lastAimDir = idle.Direction;
            if (!idle.KeepPin)
                _hasPinnedWorldTarget = false;
            worldTarget = idle.WorldTarget;
            targetIsTile = idle.IsTileSnapped;
        }

        PointF projectedScreen = WriteProjectedWorldCursor(worldTarget, vp);
        if (worldTapInteractHeld && _worldTapInteractIsTile)
        {
            Player.tileTargetX = _worldTapInteractTileX;
            Player.tileTargetY = _worldTapInteractTileY;
        }
        HasAimCursor = true;
        AimCursorWorldPos = worldTarget;
        AimCursorScreenPos = projectedScreen;
        AimCursorIsTileTarget = targetIsTile;

        TriggersSet current = PlayerInput.Triggers.Current;
        TriggersSet old = PlayerInput.Triggers.Old;

        SyncVanillaSmartCursor(IsQuickAimMode);

        if (moveLeft || _prevInjectedLeft) { current.Left = moveLeft; old.Left = _prevInjectedLeft; }
        if (moveRight || _prevInjectedRight) { current.Right = moveRight; old.Right = _prevInjectedRight; }
        if (moveUp || _prevInjectedUp) { current.Up = moveUp; old.Up = _prevInjectedUp; }
        if (moveDown || _prevInjectedDown) { current.Down = moveDown; old.Down = _prevInjectedDown; }
        if (jumpHeld || _prevInjectedJump) { current.Jump = jumpHeld; old.Jump = _prevInjectedJump; }
        if (grappleFired || _prevInjectedGrapple) { current.Grapple = grappleFired; old.Grapple = _prevInjectedGrapple; }
        current.SmartCursor = false;
        old.SmartCursor = false;
        if (quickHealPressed || _prevInjectedQuickHeal) { current.QuickHeal = quickHealPressed; old.QuickHeal = _prevInjectedQuickHeal; }
        if (quickManaPressed || _prevInjectedQuickMana) { current.QuickMana = quickManaPressed; old.QuickMana = _prevInjectedQuickMana; }
        if (quickBuffPressed || _prevInjectedQuickBuff) { current.QuickBuff = quickBuffPressed; old.QuickBuff = _prevInjectedQuickBuff; }
        if (quickMountPressed || _prevInjectedQuickMount) { current.QuickMount = quickMountPressed; old.QuickMount = _prevInjectedQuickMount; }

        if (useItemHeld && !SuppressWorldClick)
        {
            Main.mouseLeft = true;
            Main.mouseLeftRelease = !_prevInjectedAimUseHeld;
            current.MouseLeft = true;
            old.MouseLeft = _prevInjectedAimUseHeld;
            _prevInjectedAimUseHeld = true;
        }
        else if (_prevInjectedAimUseHeld)
        {
            Main.mouseLeft = false;
            Main.mouseLeftRelease = true;
            current.MouseLeft = false;
            old.MouseLeft = true;
            _prevInjectedAimUseHeld = false;
        }

        if (interactHeld && !SuppressRightClick)
        {
            Main.mouseRight = true;
            Main.mouseRightRelease = !_prevInjectedInteract;
            current.MouseRight = true;
            old.MouseRight = _prevInjectedInteract;
            _prevInjectedInteract = true;
        }
        else if (_prevInjectedInteract)
        {
            Main.mouseRight = false;
            Main.mouseRightRelease = true;
            current.MouseRight = false;
            old.MouseRight = true;
            _prevInjectedInteract = false;
        }

        bool smartPressedOut = _smartCursorPressedThisTick;
        _prevInjectedLeft = moveLeft;
        _prevInjectedRight = moveRight;
        _prevInjectedUp = moveUp;
        _prevInjectedDown = moveDown;
        _prevInjectedJump = jumpHeld;
        _prevInjectedGrapple = grappleFired;
        _prevInjectedSmartCursor = false;
        _prevInjectedQuickHeal = quickHealPressed;
        _prevInjectedQuickMana = quickManaPressed;
        _prevInjectedQuickBuff = quickBuffPressed;
        _prevInjectedQuickMount = quickMountPressed;

        ClearOneTickPulses();

        LastIntent = new InputIntent(
            MoveX: moveOut.MoveX,
            MoveY: moveOut.MoveY,
            JumpHeld: jumpHeld,
            JumpPressed: jumpPressed,
            UseItemHeld: useItemHeld && !SuppressWorldClick,
            AimX: aimX,
            AimY: aimY,
            MoveLeft: moveLeft,
            MoveRight: moveRight,
            MoveUp: moveUp,
            MoveDown: moveDown,
            DropPlatformHeld: dropPlatformHeld,
            GrappleFired: grappleFired,
            GrappleAimX: gDir.X,
            GrappleAimY: gDir.Y,
            InteractPressed: interactHeld,
            SmartCursorPressed: smartPressedOut,
            LockOnPressed: false,
            QuickHealPressed: quickHealPressed,
            QuickManaPressed: quickManaPressed,
            QuickBuffPressed: quickBuffPressed,
            QuickMountPressed: quickMountPressed,
            SelectedHotbarSlot: selectedHotbarSlot,
            AutoSwingPulse: autoSwingPulse && !SuppressWorldClick);
    }

    public void Reset()
    {
        if (!Main.dedServ)
        {
            ModKeybindBridge.ReleaseOwnedKeys();
            ReleaseInjectedMouse();
        }

        _fingerCustomButtons.Clear();
        _pendingTapCustomButtonIds.Clear();
        _fingerControls.Clear();
        _pressedControls.Clear();
        _mapFingers.Clear();
        _moveStick.Reset();
        _moveStickFingerId = null;
        _moveStickScreenPos = default;
        _hasMoveStickUpdate = false;
        _aimStickFingerId = null;
        _aimStickScreenPos = default;
        _aimStickOffset = default;
        _hasPinnedWorldTarget = false;
        _pinnedWorldTarget = default;
        HasAimCursor = false;
        AimCursorWorldPos = default;
        AimCursorScreenPos = default;
        AimCursorIsTileTarget = false;
        _grappleFingerId = null;
        _grappleOffset = default;
        _grappleDragged = false;
        _grappleFireDir = default;
        GrapplePreviewActive = false;
        GrapplePreviewDir = default;
        _sessionAimOverride = null;
        _lockedNpcIndex = -1;
        _worldPinchLatch = false;
        _worldTouchWasDown = false;
        _worldTapInteractActive = false;
        _worldTapInteractPulseThisTick = false;
        _worldTapInteractTarget = default;
        _worldTapInteractIsTile = false;
        _worldTapInteractTileX = 0;
        _worldTapInteractTileY = 0;
        _mapDragged = false;
        _mapPinched = false;
        _pendingMapPanDelta = default;
        SuppressWorldClick = false;
        SuppressRightClick = false;
        ClearOneTickPulses();
        _prevInjectedAimUseHeld = false;
        _prevInjectedInteract = false;
        _prevInjectedLeft = false;
        _prevInjectedRight = false;
        _prevInjectedUp = false;
        _prevInjectedDown = false;
        _prevInjectedJump = false;
        _prevInjectedGrapple = false;
        _prevInjectedSmartCursor = false;
        _prevInjectedQuickHeal = false;
        _prevInjectedQuickMana = false;
        _prevInjectedQuickBuff = false;
        _prevInjectedQuickMount = false;
        LastIntent = InputIntent.Empty;
    }

    private void ProcessMapTouchEvent(RawTouchEvent evt, PointF screenPos)
    {
        switch (evt.Phase)
        {
            case TouchPhase.Down:
                _mapFingers[evt.FingerId] = screenPos;
                break;

            case TouchPhase.Move:
                if (_mapFingers.TryGetValue(evt.FingerId, out PointF last))
                {
                    float dx = screenPos.X - last.X;
                    float dy = screenPos.Y - last.Y;
                    if (Main.mapFullscreen && _mapFingers.Count == 1 && !_mapPinched && (dx * dx + dy * dy > 0.25f))
                    {
                        _mapDragged = true;
                        _pendingMapPanDelta = new PointF(_pendingMapPanDelta.X + dx, _pendingMapPanDelta.Y + dy);
                    }
                }
                _mapFingers[evt.FingerId] = screenPos;
                break;

            case TouchPhase.Up:
            case TouchPhase.Cancel:
            default:
                _mapFingers.Remove(evt.FingerId);
                if (_mapFingers.Count == 0)
                {
                    _mapDragged = false;
                    _mapPinched = false;
                }
                break;
        }
    }

    private void HandleHudDown(long fingerId, HudControlId control, PointF screenPos, MobileConfig config)
    {
        switch (control)
        {
            case HudControlId.MoveStick:
                if (_moveStickFingerId.HasValue)
                    break;
                _moveStickFingerId = fingerId;
                _moveStickScreenPos = screenPos;
                _hasMoveStickUpdate = true;
                _moveStick.OnDown(screenPos, CurrentLayout.MoveMode, CurrentLayout.MoveStick.Center);
                break;

            case HudControlId.AimStick:
                if (_aimStickFingerId.HasValue)
                    break;
                _aimStickFingerId = fingerId;
                _aimStickScreenPos = screenPos;
                _aimStickOffset = ClampOffset(
                    screenPos.X - CurrentLayout.AimStick.Center.X,
                    screenPos.Y - CurrentLayout.AimStick.Center.Y,
                    CurrentLayout.AimStickDragRadius);
                break;

            case HudControlId.Jump:
                _jumpPressedThisTick = true;
                break;

            case HudControlId.Grapple:
                if (config.GrappleMode == GrappleMode.OneTap)
                {
                    _grappleFiredThisTick = true;
                    _grappleFireDir = ResolveCurrentAimOrFacingDir(Main.LocalPlayer);
                    GrapplePreviewActive = false;
                }
                else
                {
                    _grappleFingerId = fingerId;
                    _grappleOffset = default;
                    _grappleDragged = false;
                    GrapplePreviewActive = false;
                    GrapplePreviewDir = ResolveCurrentAimOrFacingDir(Main.LocalPlayer);
                }
                break;

            case HudControlId.Interact:
                _interactPressedThisTick = true;
                break;

            case HudControlId.SmartCursor:
            case HudControlId.LockOn:
            case HudControlId.AimModeToggle:
            case HudControlId.AutoSwingToggle:
            case HudControlId.QuickHeal:
            case HudControlId.QuickMana:
            case HudControlId.QuickBuff:
            case HudControlId.Mount:
            case HudControlId.HotbarSlot0:
            case HudControlId.HotbarSlot1:
            case HudControlId.HotbarSlot2:
            case HudControlId.HotbarSlot3:
            case HudControlId.HotbarSlot4:
            case HudControlId.HotbarSlot5:
            case HudControlId.HotbarSlot6:
            case HudControlId.HotbarSlot7:
            case HudControlId.HotbarSlot8:
            case HudControlId.HotbarSlot9:
            case HudControlId.HotbarCollapseToggle:
            case HudControlId.ZoomIn:
            case HudControlId.ZoomOut:
            case HudControlId.MapCloseX:
            case HudControlId.CycleProfile:
            case HudControlId.Backpack:
            case HudControlId.Pause:
            case HudControlId.Chat:
            case HudControlId.UseItem:
                // Tap actions confirm on Up inside bounds; UseItem is held in ApplyTick when item is valid.
                break;
        }
    }

    private void HandleHudMove(long fingerId, HudControlId control, PointF screenPos)
    {
        switch (control)
        {
            case HudControlId.MoveStick when _moveStickFingerId == fingerId:
                _moveStickScreenPos = screenPos;
                _hasMoveStickUpdate = true;
                break;

            case HudControlId.AimStick when _aimStickFingerId == fingerId:
                _aimStickScreenPos = screenPos;
                _aimStickOffset = ClampOffset(
                    screenPos.X - CurrentLayout.AimStick.Center.X,
                    screenPos.Y - CurrentLayout.AimStick.Center.Y,
                    CurrentLayout.AimStickDragRadius);
                break;

            case HudControlId.Grapple when _grappleFingerId == fingerId:
                float dx = screenPos.X - CurrentLayout.Grapple.Center.X;
                float dy = screenPos.Y - CurrentLayout.Grapple.Center.Y;
                float radius = CurrentLayout.AimStickDragRadius;
                StickOutput stick = JoystickKinematics.Evaluate(dx, dy, radius, MovementStickLogic.DeadzoneFraction);
                _grappleOffset = ClampOffset(dx, dy, radius);
                if (!stick.InDeadzone)
                {
                    _grappleDragged = true;
                    GrapplePreviewActive = true;
                    GrapplePreviewDir = NormalizeOrFallback(new PointF(stick.X, stick.Y), ResolveCurrentAimOrFacingDir(Main.LocalPlayer));
                }
                else
                {
                    GrapplePreviewActive = false;
                }
                break;
        }
    }

    private void HandleHudRelease(long fingerId, HudControlId control, PointF screenPos, bool isUp, MobileConfig config)
    {
        switch (control)
        {
            case HudControlId.MoveStick when _moveStickFingerId == fingerId:
                _moveStick.OnUp();
                _moveStickFingerId = null;
                _hasMoveStickUpdate = false;
                break;

            case HudControlId.AimStick when _aimStickFingerId == fingerId:
                _aimStickFingerId = null;
                _aimStickOffset = default;
                break;

            case HudControlId.Grapple when _grappleFingerId == fingerId:
                if (isUp)
                {
                    _grappleFiredThisTick = true;
                    _grappleFireDir = _grappleDragged ? GrapplePreviewDir : ResolveCurrentAimOrFacingDir(Main.LocalPlayer);
                }
                _grappleFingerId = null;
                _grappleOffset = default;
                _grappleDragged = false;
                GrapplePreviewActive = false;
                break;

            case HudControlId.Interact:
            case HudControlId.UseItem:
                break;

            default:
                if (isUp)
                    CommitTap(control, screenPos, config);
                break;
        }
    }

    public void CommitTap(HudControlId control, PointF screenPos, MobileConfig config)
    {
        if (Main.gameMenu || !ContainsControlHit(control, screenPos))
            return;

        if (control == HudControlId.MapCloseX)
        {
            if (Main.mapFullscreen)
            {
                Main.mapFullscreen = false;
                _mapFingers.Clear();
                _mapDragged = false;
                _mapPinched = false;
                _pendingMapPanDelta = default;
                SuppressWorldClick = true;
                SuppressRightClick = true;
                SoundEngine.PlaySound(SoundID.MenuClose);
            }
            return;
        }

        if (!IsGameplayHudVisible)
            return;

        switch (control)
        {
            case >= HudControlId.HotbarSlot0 and <= HudControlId.HotbarSlot9:
                _pendingHotbarSlot = control - HudControlId.HotbarSlot0;
                break;

            case HudControlId.HotbarCollapseToggle:
                HotbarExpanded = !HotbarExpanded;
                break;

            case HudControlId.SmartCursor:
                _cursorMode = _cursorMode == AimCursorMode.PrecisionTile
                    ? AimCursorMode.QuickAim
                    : AimCursorMode.PrecisionTile;
                _hasPinnedWorldTarget = false;
                _smartCursorPressedThisTick = true;
                ShowStatusLabel(_cursorMode == AimCursorMode.QuickAim ? "Mira rápida (○)" : "Bloco por bloco (+)");
                break;

            case HudControlId.LockOn:
                CycleLockOnTarget();
                ShowStatusLabel(_lockedNpcIndex >= 0 ? "Alvo travado." : "Nenhum alvo ao alcance.");
                break;

            case HudControlId.AimModeToggle:
                _sessionAimOverride = EffectiveAimMode == AimUseMode.AimAndUse
                    ? AimUseMode.AimOnly
                    : AimUseMode.AimAndUse;
                EffectiveAimMode = _sessionAimOverride.Value;
                ShowStatusLabel(EffectiveAimMode == AimUseMode.AimAndUse ? "Mirar e usar" : "Somente mirar");
                break;

            case HudControlId.AutoSwingToggle:
                _sessionAutoSwing = !_sessionAutoSwing;
                EffectiveAutoSwing = _sessionAutoSwing;
                break;

            case HudControlId.QuickHeal:
                if (Main.LocalPlayer != null)
                {
                    int psIdx = Main.LocalPlayer.FindBuffIndex(BuffID.PotionSickness);
                    int rem = psIdx >= 0 ? Main.LocalPlayer.buffTime[psIdx] : Main.LocalPlayer.potionDelay;
                    if (rem > 0)
                    {
                        CooldownState cd = CooldownMath.Evaluate(rem, Math.Max(Main.LocalPlayer.potionDelayTime, rem));
                        ShowStatusLabel($"Aguarde {cd.SecondsRemaining}s para usar a cura.");
                        break;
                    }
                }
                _quickHealPressedThisTick = true;
                break;

            case HudControlId.QuickMana:
                _quickManaPressedThisTick = true;
                break;

            case HudControlId.QuickBuff:
                _quickBuffPressedThisTick = true;
                break;

            case HudControlId.Mount:
                _quickMountPressedThisTick = true;
                break;

            case HudControlId.ZoomIn:
                Main.GameZoomTarget = MathHelper.Clamp(Main.GameZoomTarget + 0.25f, 1.0f, 2.0f);
                break;

            case HudControlId.ZoomOut:
                Main.GameZoomTarget = MathHelper.Clamp(Main.GameZoomTarget - 0.25f, 1.0f, 2.0f);
                break;

            case HudControlId.CycleProfile:
                TouchControlsEditorSystem.CycleActiveProfile();
                ShowStatusLabel($"Perfil ativo — {TouchControlsEditorSystem.ActiveProfileForHud.Name}");
                break;

            case HudControlId.Backpack:
                if (Main.LocalPlayer != null)
                {
                    Main.playerInventory = !Main.playerInventory;
                    if (Main.playerInventory)
                        Recipe.FindRecipes();
                    SoundEngine.PlaySound(Main.playerInventory ? SoundID.MenuOpen : SoundID.MenuClose);
                }
                break;

            case HudControlId.Pause:
                Main.ingameOptionsWindow = !Main.ingameOptionsWindow;
                SoundEngine.PlaySound(Main.ingameOptionsWindow ? SoundID.MenuOpen : SoundID.MenuClose);
                break;

            case HudControlId.Chat:
                Main.OpenPlayerChat();
                break;
        }
    }

    private void ShowStatusLabel(string text, long durationMs = 1800)
    {
        _statusLabelText = text;
        _statusLabelExpiresAtMs = Environment.TickCount64 + durationMs;
    }

    private bool ContainsControlHit(HudControlId control, PointF pos)
    {
        if (!float.IsFinite(pos.X) || !float.IsFinite(pos.Y))
            return false;

        return control switch
        {
            HudControlId.Jump => CurrentLayout.Jump.ContainsHit(pos),
            HudControlId.Grapple => CurrentLayout.Grapple.ContainsHit(pos),
            HudControlId.Interact => CurrentLayout.Interact.ContainsHit(pos),
            HudControlId.SmartCursor => CurrentLayout.SmartCursor.ContainsHit(pos),
            HudControlId.LockOn => CurrentLayout.LockOn.ContainsHit(pos),
            HudControlId.UseItem => CurrentLayout.UseItem.ContainsHit(pos),
            HudControlId.AimModeToggle => CurrentLayout.AimModeToggle.IsVisible && CurrentLayout.AimModeToggle.HitRect.Contains(pos.X, pos.Y),
            HudControlId.AutoSwingToggle => CurrentLayout.AutoSwingToggle.IsVisible && CurrentLayout.AutoSwingToggle.HitRect.Contains(pos.X, pos.Y),
            HudControlId.HotbarCollapseToggle => CurrentLayout.HotbarCollapseToggle.IsVisible && CurrentLayout.HotbarCollapseToggle.HitRect.Contains(pos.X, pos.Y),
            HudControlId.QuickHeal => CurrentLayout.QuickHeal.IsVisible && CurrentLayout.QuickHeal.HitRect.Contains(pos.X, pos.Y),
            HudControlId.QuickMana => CurrentLayout.QuickMana.IsVisible && CurrentLayout.QuickMana.HitRect.Contains(pos.X, pos.Y),
            HudControlId.QuickBuff => CurrentLayout.QuickBuff.IsVisible && CurrentLayout.QuickBuff.HitRect.Contains(pos.X, pos.Y),
            HudControlId.Mount => CurrentLayout.Mount.IsVisible && CurrentLayout.Mount.HitRect.Contains(pos.X, pos.Y),
            HudControlId.ZoomIn => CurrentLayout.ZoomIn.IsVisible && CurrentLayout.ZoomIn.HitRect.Contains(pos.X, pos.Y),
            HudControlId.ZoomOut => CurrentLayout.ZoomOut.IsVisible && CurrentLayout.ZoomOut.HitRect.Contains(pos.X, pos.Y),
            HudControlId.MapCloseX => CurrentLayout.MapCloseX.IsVisible && CurrentLayout.MapCloseX.HitRect.Contains(pos.X, pos.Y),
            HudControlId.CycleProfile => CurrentCycleProfile.IsVisible && CurrentCycleProfile.HitRect.Contains(pos.X, pos.Y),
            HudControlId.Backpack => CurrentLayout.Backpack.IsVisible && CurrentLayout.Backpack.HitRect.Contains(pos.X, pos.Y),
            HudControlId.Pause => CurrentLayout.Pause.IsVisible && CurrentLayout.Pause.HitRect.Contains(pos.X, pos.Y),
            HudControlId.Chat => CurrentLayout.Chat.IsVisible && CurrentLayout.Chat.HitRect.Contains(pos.X, pos.Y),
            >= HudControlId.HotbarSlot0 and <= HudControlId.HotbarSlot9 =>
                (control - HudControlId.HotbarSlot0) is int idx &&
                idx >= 0 && idx < CurrentLayout.HotbarSlots.Length &&
                CurrentLayout.HotbarSlots[idx].IsVisible &&
                CurrentLayout.HotbarSlots[idx].HitRect.Contains(pos.X, pos.Y),
            _ => false
        };
    }

    private void ReleaseGameplayControls(bool keepMapClose)
    {
        if (!keepMapClose)
        {
            _fingerControls.Clear();
            _pressedControls.Clear();
        }
        else
        {
            var toRemove = new List<long>();
            foreach (var pair in _fingerControls)
            {
                if (pair.Value != HudControlId.MapCloseX)
                    toRemove.Add(pair.Key);
            }

            foreach (long id in toRemove)
                _fingerControls.Remove(id);

            _pressedControls.RemoveWhere(c => c != HudControlId.MapCloseX);
        }

        _moveStick.OnUp();
        _moveStickFingerId = null;
        _hasMoveStickUpdate = false;
        _aimStickFingerId = null;
        _aimStickOffset = default;
        _grappleFingerId = null;
        _grappleOffset = default;
        _grappleDragged = false;
        _grappleFireDir = default;
        GrapplePreviewActive = false;
        ClearOneTickPulses();
    }

    private void CycleLockOnTarget()
    {
        Player? player = !Main.gameMenu ? Main.LocalPlayer : null;
        if (player == null || Main.npc == null)
        {
            _lockedNpcIndex = -1;
            return;
        }

        float viewLeft = Main.screenPosition.X;
        float viewTop = Main.screenPosition.Y;
        float viewRight = viewLeft + Main.screenWidth;
        float viewBottom = viewTop + Main.screenHeight;

        int nextIndex = -1;
        float bestDistSq = float.MaxValue;
        float currentDistSq = float.MaxValue;

        if (_lockedNpcIndex >= 0 && _lockedNpcIndex < Main.npc.Length &&
            Main.npc[_lockedNpcIndex].active && Main.npc[_lockedNpcIndex].CanBeChasedBy())
        {
            currentDistSq = Vector2.DistanceSquared(player.Center, Main.npc[_lockedNpcIndex].Center);
        }

        int fallbackNearest = -1;
        float fallbackDistSq = float.MaxValue;

        for (int i = 0; i < Main.npc.Length; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || !npc.CanBeChasedBy())
                continue;

            Vector2 center = npc.Center;
            if (center.X < viewLeft || center.X > viewRight || center.Y < viewTop || center.Y > viewBottom)
                continue;

            float distSq = Vector2.DistanceSquared(player.Center, center);
            if (distSq < fallbackDistSq)
            {
                fallbackDistSq = distSq;
                fallbackNearest = i;
            }

            if (_lockedNpcIndex >= 0 && i != _lockedNpcIndex &&
                (distSq > currentDistSq || (distSq == currentDistSq && i > _lockedNpcIndex)) &&
                distSq < bestDistSq)
            {
                bestDistSq = distSq;
                nextIndex = i;
            }
        }

        _lockedNpcIndex = _lockedNpcIndex < 0 ? fallbackNearest : nextIndex;
    }

    private void ReleaseInjectedMouse()
    {
        if (_prevInjectedAimUseHeld)
        {
            Main.mouseLeft = false;
            Main.mouseLeftRelease = true;
            PlayerInput.Triggers.Current.MouseLeft = false;
            PlayerInput.Triggers.Old.MouseLeft = false;
        }

        if (_prevInjectedInteract)
        {
            Main.mouseRight = false;
            Main.mouseRightRelease = true;
            PlayerInput.Triggers.Current.MouseRight = false;
            PlayerInput.Triggers.Old.MouseRight = false;
        }
    }

    private void ClearDirectionalAndActionTriggers()
    {
        TriggersSet current = PlayerInput.Triggers.Current;
        TriggersSet old = PlayerInput.Triggers.Old;

        if (_prevInjectedLeft) { current.Left = false; old.Left = true; _prevInjectedLeft = false; }
        if (_prevInjectedRight) { current.Right = false; old.Right = true; _prevInjectedRight = false; }
        if (_prevInjectedUp) { current.Up = false; old.Up = true; _prevInjectedUp = false; }
        if (_prevInjectedDown) { current.Down = false; old.Down = true; _prevInjectedDown = false; }
        if (_prevInjectedJump) { current.Jump = false; old.Jump = true; _prevInjectedJump = false; }
        if (_prevInjectedGrapple) { current.Grapple = false; old.Grapple = true; _prevInjectedGrapple = false; }
        if (_prevInjectedSmartCursor) { current.SmartCursor = false; old.SmartCursor = true; _prevInjectedSmartCursor = false; }
        if (_prevInjectedQuickHeal) { current.QuickHeal = false; old.QuickHeal = true; _prevInjectedQuickHeal = false; }
        if (_prevInjectedQuickMana) { current.QuickMana = false; old.QuickMana = true; _prevInjectedQuickMana = false; }
        if (_prevInjectedQuickBuff) { current.QuickBuff = false; old.QuickBuff = true; _prevInjectedQuickBuff = false; }
        if (_prevInjectedQuickMount) { current.QuickMount = false; old.QuickMount = true; _prevInjectedQuickMount = false; }
    }

    private void ClearOneTickPulses()
    {
        _jumpPressedThisTick = false;
        _grappleFiredThisTick = false;
        _interactPressedThisTick = false;
        _worldTapInteractPulseThisTick = false;
        _smartCursorPressedThisTick = false;
        _quickHealPressedThisTick = false;
        _quickManaPressedThisTick = false;
        _quickBuffPressedThisTick = false;
        _quickMountPressedThisTick = false;
        _pendingHotbarSlot = -1;
    }

    private bool HasFingerForControl(HudControlId control)
    {
        foreach (HudControlId active in _fingerControls.Values)
        {
            if (active == control)
                return true;
        }

        return false;
    }

    private PointF ResolveCurrentAimOrFacingDir(Player? player)
    {
        if (HasAimCursor && player != null)
        {
            float dx = AimCursorWorldPos.X - player.Center.X;
            float dy = AimCursorWorldPos.Y - player.Center.Y;
            float len = MathF.Sqrt(dx * dx + dy * dy);
            if (len > 0.001f)
                return new PointF(dx / len, dy / len);
        }

        if (MathF.Abs(_lastAimDir.X) > 0.001f || MathF.Abs(_lastAimDir.Y) > 0.001f)
            return _lastAimDir;

        float dirX = player != null && player.direction < 0 ? -1f : 1f;
        return new PointF(dirX, 0f);
    }

    private static ItemUseFacts BuildItemUseFacts(Item? item)
    {
        if (item == null || item.type <= 0)
            return default;

        bool isTorch = (item.type < ItemID.Sets.Torches.Length && ItemID.Sets.Torches[item.type]) ||
            item.createTile == TileID.Torches;

        return new ItemUseFacts(
            Type: item.type,
            Damage: item.damage,
            Pick: item.pick,
            Axe: item.axe,
            Hammer: item.hammer,
            CreateTile: item.createTile,
            CreateWall: item.createWall,
            FishingPole: item.fishingPole,
            Channel: item.channel,
            HealLife: item.healLife,
            HealMana: item.healMana,
            BuffType: item.buffType,
            MountType: item.mountType,
            Consumable: item.consumable,
            IsTorch: isTorch);
    }

    private static PointF WriteProjectedWorldCursor(PointF worldTarget, ViewportSnapshot vp)
    {
        PointF screen = CoordinateMapper.WorldToScreen(worldTarget, vp);
        float maxX = MathF.Max(0f, vp.ScreenWidth - 1f);
        float maxY = MathF.Max(0f, vp.ScreenHeight - 1f);
        float cx = float.IsFinite(screen.X) ? Math.Clamp(screen.X, 0f, maxX) : maxX * 0.5f;
        float cy = float.IsFinite(screen.Y) ? Math.Clamp(screen.Y, 0f, maxY) : maxY * 0.5f;
        int sx = (int)MathF.Round(cx);
        int sy = (int)MathF.Round(cy);
        Main.mouseX = sx;
        Main.mouseY = sy;
        PlayerInput.MouseX = sx;
        PlayerInput.MouseY = sy;
        PlayerInput.CacheMousePositionForZoom();
        return new PointF(cx, cy);
    }

    private static PointF ClampOffset(float dx, float dy, float maxRadius)
    {
        if (!float.IsFinite(dx) || !float.IsFinite(dy) || !float.IsFinite(maxRadius) || maxRadius <= 0.001f)
            return default;

        float len = MathF.Sqrt(dx * dx + dy * dy);
        if (len <= maxRadius)
            return new PointF(dx, dy);

        float factor = maxRadius / len;
        return new PointF(dx * factor, dy * factor);
    }

    private static void SyncVanillaSmartCursor(bool wanted)
    {
        try
        {
            SmartCursorWantedMouseField?.SetValue(null, wanted);
            SmartCursorWantedMouseProp?.SetValue(null, wanted);
            SmartCursorWantedGamePadField?.SetValue(null, wanted);
            SmartCursorWantedGamePadProp?.SetValue(null, wanted);
        }
        catch (Exception)
        {
        }
    }

    private static PointF NormalizeOrFallback(PointF dir, PointF fallback)
    {
        float len = MathF.Sqrt(dir.X * dir.X + dir.Y * dir.Y);
        return len > 0.001f ? new PointF(dir.X / len, dir.Y / len) : fallback;
    }

    private static bool TryFindWorldInteractTarget(
        Player player,
        PointF rawWorld,
        out PointF targetWorld,
        out bool isTile,
        out int tileX,
        out int tileY)
    {
        targetWorld = default;
        isTile = false;
        tileX = 0;
        tileY = 0;

        float reachX = (Player.tileRangeX + 3) * 16f;
        float reachY = (Player.tileRangeY + 3) * 16f;

        if (Main.npc != null)
        {
            for (int i = 0; i < Main.npc.Length; i++)
            {
                NPC npc = Main.npc[i];
                if (npc == null || !npc.active)
                    continue;

                bool talkable = npc.townNPC ||
                    npc.CanBeTalkedTo ||
                    npc.type is NPCID.OldMan or NPCID.TravellingMerchant or NPCID.SkeletonMerchant;
                if (!talkable)
                    continue;

                var expanded = new RectF(npc.position.X - 20f, npc.position.Y - 20f, npc.width + 40f, npc.height + 40f);
                if (!expanded.Contains(rawWorld.X, rawWorld.Y))
                    continue;

                if (MathF.Abs(npc.Center.X - player.Center.X) <= reachX &&
                    MathF.Abs(npc.Center.Y - player.Center.Y) <= reachY)
                {
                    targetWorld = new PointF(npc.Center.X, npc.Center.Y);
                    isTile = false;
                    return true;
                }
            }
        }

        int baseTx = (int)MathF.Floor(rawWorld.X / 16f);
        int baseTy = (int)MathF.Floor(rawWorld.Y / 16f);
        Span<(int dx, int dy)> offsets = stackalloc (int, int)[] { (0, 0), (-1, 0), (1, 0), (0, -1), (0, 1) };
        for (int i = 0; i < offsets.Length; i++)
        {
            int tx = baseTx + offsets[i].dx;
            int ty = baseTy + offsets[i].dy;
            if (!WorldGen.InWorld(tx, ty, 1))
                continue;

            Tile tile = Main.tile[tx, ty];
            if (!tile.HasTile || !IsInteractiveTile(tile.TileType))
                continue;

            if (!player.InInteractionRange(tx, ty, TileReachCheckSettings.Simple))
                continue;

            targetWorld = new PointF(tx * 16f + 8f, ty * 16f + 8f);
            isTile = true;
            tileX = tx;
            tileY = ty;
            return true;
        }

        return false;
    }

    private static bool IsInteractiveTile(int type)
    {
        if (type < 0)
            return false;

        if (type < TileID.Sets.HasOutlines.Length && TileID.Sets.HasOutlines[type])
            return true;
        if (type < Main.tileContainer.Length && Main.tileContainer[type])
            return true;
        if (type < TileID.Sets.BasicChest.Length && TileID.Sets.BasicChest[type])
            return true;
        if (type < TileID.Sets.BasicDresser.Length && TileID.Sets.BasicDresser[type])
            return true;
        if (type < TileID.Sets.IsATrigger.Length && TileID.Sets.IsATrigger[type])
            return true;
        if (type < TileID.Sets.OpenDoorID.Length && TileID.Sets.OpenDoorID[type] >= 0)
            return true;
        if (type < TileID.Sets.CloseDoorID.Length && TileID.Sets.CloseDoorID[type] >= 0)
            return true;

        switch (type)
        {
            case TileID.Containers:
            case TileID.Containers2:
            case TileID.Dressers:
            case TileID.ClosedDoor:
            case TileID.OpenDoor:
            case TileID.TrapdoorClosed:
            case TileID.TrapdoorOpen:
            case TileID.TallGateClosed:
            case TileID.TallGateOpen:
            case TileID.Beds:
            case TileID.Signs:
            case TileID.Tombstones:
            case TileID.AnnouncementBox:
            case TileID.PiggyBank:
            case TileID.Safes:
            case TileID.DefendersForge:
            case TileID.VoidVault:
            case TileID.Campfire:
            case TileID.Fireplace:
            case TileID.Switches:
            case TileID.Lever:
            case TileID.Timers:
            case TileID.WaterFountain:
            case TileID.MusicBoxes:
            case TileID.LunarMonolith:
            case TileID.GrandfatherClocks:
            case TileID.ItemFrame:
            case TileID.WeaponsRack:
            case TileID.WeaponsRack2:
            case TileID.HatRack:
            case TileID.Mannequin:
            case TileID.Womannequin:
            case TileID.DisplayDoll:
            case TileID.TeleportationPylon:
            case TileID.Extractinator:
            case TileID.ChlorophyteExtractinator:
            case TileID.Sundial:
            case TileID.Moondial:
            case TileID.Cannon:
            case TileID.SnowballLauncher:
            case TileID.FireworksBox:
            case TileID.ArrowSign:
            case TileID.PaintedArrowSign:
                return true;
        }

        if (type >= TileID.Count)
        {
            if (ModTileRightClickCache.TryGetValue(type, out bool cached))
                return cached;

            bool overridesRightClick = false;
            try
            {
                ModTile? modTile = TileLoader.GetTile(type);
                if (modTile != null)
                {
                    MethodInfo? m = modTile.GetType().GetMethod("RightClick", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(int), typeof(int) }, null);
                    overridesRightClick = m != null && m.DeclaringType != typeof(ModTile);
                }
            }
            catch (Exception)
            {
            }

            ModTileRightClickCache[type] = overridesRightClick;
            return overridesRightClick;
        }

        return false;
    }
}
