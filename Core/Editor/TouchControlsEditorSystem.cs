#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ModLoader;
using Terraria.UI;
using tModMobile.Common.Config;
using tModMobile.Core.Assets;
using tModMobile.Core.HUD;
using tModMobile.Core.ModUi;
using tModMobile.Core.Touch;
using tModMobile.Domain.Editor;
using tModMobile.Domain.Hud;
using tModMobile.Domain.Input;
using tModMobile.Domain.ModUi;

namespace tModMobile.Core.Editor;

public static class ModKeybindBridge
{
    private static readonly HashSet<string> OwnedPressedKeys = new(StringComparer.Ordinal);
    private static readonly HashSet<string> FiredThisTick = new(StringComparer.Ordinal);

    public static IReadOnlyDictionary<string, List<string>> GetGroupedKeybinds()
    {
        var grouped = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var mode = PlayerInput.CurrentProfile?.InputModes[Terraria.GameInput.InputMode.Keyboard];
        if (mode == null)
            return grouped;

        foreach (string key in mode.KeyStatus.Keys)
        {
            int slash = key.IndexOf('/');
            string modName = slash > 0 ? key.Substring(0, slash) : "Vanilla";
            string bindName = slash > 0 ? key.Substring(slash + 1) : key;
            if (!grouped.TryGetValue(modName, out List<string>? list))
            {
                list = new List<string>();
                grouped[modName] = list;
            }

            list.Add(bindName);
        }

        return grouped;
    }

    public static bool IsKeybindAvailable(string modName, string keybindName)
    {
        if (string.IsNullOrEmpty(keybindName))
            return false;

        var mode = PlayerInput.CurrentProfile?.InputModes[Terraria.GameInput.InputMode.Keyboard];
        if (mode == null)
            return false;

        string fullKey = LayoutProfileStore.BuildLogicalKeybindName(modName, keybindName);
        foreach (string key in mode.KeyStatus.Keys)
        {
            if (string.Equals(key, fullKey, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    public static void BeginTick() => FiredThisTick.Clear();

    public static void FireKeybind(string modName, string keybindName)
    {
        if (!IsKeybindAvailable(modName, keybindName))
            return;

        string fullKey = LayoutProfileStore.BuildLogicalKeybindName(modName, keybindName);
        PlayerInput.Triggers.Current.KeyStatus[fullKey] = true;
        OwnedPressedKeys.Add(fullKey);
        FiredThisTick.Add(fullKey);
    }

    public static void EndTick()
    {
        if (OwnedPressedKeys.Count == 0)
            return;

        var toRelease = new List<string>();
        foreach (string key in OwnedPressedKeys)
        {
            if (!FiredThisTick.Contains(key))
                toRelease.Add(key);
        }

        for (int i = 0; i < toRelease.Count; i++)
        {
            string key = toRelease[i];
            ReleaseKeyIfNotPhysicallyHeld(key);
            OwnedPressedKeys.Remove(key);
        }
    }

    public static void ReleaseOwnedKeys()
    {
        if (OwnedPressedKeys.Count == 0)
        {
            FiredThisTick.Clear();
            return;
        }

        foreach (string key in OwnedPressedKeys)
            ReleaseKeyIfNotPhysicallyHeld(key);

        OwnedPressedKeys.Clear();
        FiredThisTick.Clear();
    }

    private static void ReleaseKeyIfNotPhysicallyHeld(string fullKey)
    {
        var mode = PlayerInput.CurrentProfile?.InputModes[Terraria.GameInput.InputMode.Keyboard];
        if (mode != null && mode.KeyStatus.TryGetValue(fullKey, out List<string>? assigned) && assigned != null)
        {
            for (int i = 0; i < assigned.Count; i++)
            {
                if (Enum.TryParse(assigned[i], ignoreCase: true, out Keys physicalKey) &&
                    Main.keyState.IsKeyDown(physicalKey))
                {
                    return;
                }
            }
        }

        PlayerInput.Triggers.Current.KeyStatus[fullKey] = false;
    }
}

public sealed class TouchControlsEditorSystem : ModSystem
{
    private const string SaveFileName = "tModMobile_layouts.json";
    private static readonly string[] PresetColorHexes =
    {
        "#D7E1F0", "#F5C542", "#4A90E2", "#28753E", "#B53342", "#9B59B6"
    };

    private static readonly HudControlId[] PaletteBuiltInControls =
    {
        HudControlId.Jump,
        HudControlId.Grapple,
        HudControlId.Interact,
        HudControlId.SmartCursor,
        HudControlId.LockOn,
        HudControlId.AimModeToggle,
        HudControlId.AutoSwingToggle,
        HudControlId.QuickHeal,
        HudControlId.QuickMana,
        HudControlId.QuickBuff,
        HudControlId.Mount,
        HudControlId.ZoomIn,
        HudControlId.ZoomOut,
        HudControlId.CycleProfile
    };

    public static LayoutProfileCollection Profiles { get; private set; } = LayoutProfileStore.CreateDefaultCollection();
    public static EditorSessionState Session { get; } = new();
    public static bool IsEditorOpen => Session.IsOpen;
    public static LayoutProfile ActiveProfileForHud => Session.IsOpen ? Session.WorkingCopy : Profiles.ActiveProfile;

    private static bool _paletteOpen;
    private static int _paletteCategory; // 0 = Controles, 1 = Atalhos de Mods
    private static bool _resetConfirmOpen;
    private static bool _isRenamingProfile;
    private static bool _isEditingCustomLabel;
    private static string _textEditBuffer = string.Empty;
    private static bool _hasProtectedReadError;
    private static string? _statusBanner;
    private static long _statusBannerExpiresAtMs;
    private static long? _panelDragFingerId;
    private static PointF _panelDragLastPos;
    private static float _panelOffsetX;
    private static float _panelOffsetY;
    private static int _keybindPage;
    private static int _controlsPage;

    private readonly record struct EditorButton(string Label, Rectangle Rect, Action OnClick, bool Active = false, bool Destructive = false, string? AccessibleName = null);

    private static string SaveFilePath => Path.Combine(Main.SavePath, SaveFileName);

    public override void Load()
    {
        if (Main.dedServ)
            return;

        LoadProfiles();
    }

    public override void Unload()
    {
        if (!Main.dedServ)
            ModKeybindBridge.ReleaseOwnedKeys();

        if (Session.IsOpen)
            Session.CancelCollection();
        CloseTransientState();
    }

    public override void PostUpdateInput()
    {
        if (Main.dedServ || !Session.IsOpen || (!_isRenamingProfile && !_isEditingCustomLabel))
            return;

        if (Main.inputTextEscape)
        {
            EndTextEdit(commit: false);
            return;
        }

        if (Main.inputTextEnter || !UniversalModUiSystem.TextOwner.IsFocused)
        {
            EndTextEdit(commit: Main.inputTextEnter);
            return;
        }

        _textEditBuffer = Main.GetInputText(_textEditBuffer);
        if (!UniversalModUiSystem.TextOwner.IsComposing)
            UniversalModUiSystem.TextOwner.CommitText(_textEditBuffer);
    }

    public static void LoadProfiles()
    {
        LayoutProfileStore.TryLoad(SaveFilePath, out LayoutProfileCollection loaded, out LayoutLoadStatus status);
        Profiles = loaded;
        _hasProtectedReadError = !LayoutProfileStore.CanSafelyOverwrite(status);
    }

    public static bool TryCommitProfiles(LayoutProfileCollection candidate, out string? errorMessage)
    {
        if (_hasProtectedReadError)
        {
            errorMessage = "Não foi possível salvar o perfil. Verifique o espaço livre e tente novamente.";
            return false;
        }

        LayoutProfileCollection validated = candidate.Clone();
        if (!LayoutProfileStore.TrySave(SaveFilePath, validated, out errorMessage))
            return false;

        Profiles = validated;
        return true;
    }

    public static void SaveProfiles() => TryCommitProfiles(Profiles, out _);

    public static void ResetContext()
    {
        _panelDragFingerId = null;
        Session.EndControlDrag();
    }

    public static void OpenEditor()
    {
        if (!Main.gameMenu && Main.InGameUI?.CurrentState != null)
            Main.InGameUI.SetState(null);

        if (!Main.dedServ)
            ModKeybindBridge.ReleaseOwnedKeys();

        CloseTransientState();
        _panelOffsetX = 0f;
        _panelOffsetY = 0f;
        _statusBanner = null;
        Session.Open(Profiles);
    }

    public static void ApplyEditor()
    {
        if (!Session.IsOpen)
            return;

        EndTextEdit(commit: _isRenamingProfile || _isEditingCustomLabel);

        MobileConfig config = ModContent.GetInstance<MobileConfig>();
        AppliedHudLayout preview = ComputePreviewLayout(config);
        if (ProfileLayoutApplier.HasAnyConflict(preview, out _, out _))
        {
            ShowEditorStatus("Separe os controles destacados para aplicar.", 3200);
            return;
        }

        LayoutProfileCollection? candidate = Session.PeekWorkingCollection();
        if (candidate == null)
            return;

        if (!TryCommitProfiles(candidate, out _))
        {
            ShowEditorStatus("Não foi possível salvar o perfil. Verifique o espaço livre e tente novamente.", 3200);
            return;
        }

        if (!Main.dedServ)
            ModKeybindBridge.ReleaseOwnedKeys();

        Session.CompleteApply();
        CloseTransientState();
        ShowEditorStatus("Controles aplicados.");
    }

    public static void CancelEditor()
    {
        if (!Main.dedServ)
            ModKeybindBridge.ReleaseOwnedKeys();

        Session.CancelCollection();
        CloseTransientState();
    }

    public static void CycleActiveProfile()
    {
        if (!Main.dedServ)
        {
            ModKeybindBridge.ReleaseOwnedKeys();
            TouchEngineSystem.HudBridge.Reset();
            TouchEngineSystem.Injector.ReleaseAll();
        }

        LayoutProfileCollection candidate = Profiles.Clone();
        candidate.CycleNext();
        TryCommitProfiles(candidate, out _);
    }

    private static void ShowEditorStatus(string message, long durationMs = 2200)
    {
        _statusBanner = message;
        _statusBannerExpiresAtMs = Environment.TickCount64 + durationMs;
    }

    private static void BeginProfileRename()
    {
        if (!Session.IsOpen)
            return;

        EndTextEdit(commit: false);
        _isRenamingProfile = true;
        _textEditBuffer = Session.WorkingCopy.Name;
        UniversalModUiSystem.SetTextOwner(
            ImeTextOwnerKind.KnownModField,
            "editor:profile_name",
            isFocused: true,
            isSensitive: false,
            isObscured: true);
        UniversalModUiSystem.TextOwner.CommitText(_textEditBuffer);
    }

    private static void BeginCustomLabelEdit()
    {
        if (!Session.IsOpen || Session.SelectedCustomButtonId == null)
            return;

        CustomKeybindButtonSpec? spec = Session.WorkingCopy.CustomButtons.Find(b => b.Id == Session.SelectedCustomButtonId);
        if (spec == null)
            return;

        EndTextEdit(commit: false);
        _isEditingCustomLabel = true;
        _textEditBuffer = spec.Label;
        UniversalModUiSystem.SetTextOwner(
            ImeTextOwnerKind.KnownModField,
            "editor:custom_label",
            isFocused: true,
            isSensitive: false,
            isObscured: true);
        UniversalModUiSystem.TextOwner.CommitText(_textEditBuffer);
    }

    private static void EndTextEdit(bool commit)
    {
        if (!_isRenamingProfile && !_isEditingCustomLabel)
            return;

        if (commit)
        {
            if (_isRenamingProfile)
            {
                Session.RenameActiveProfile(_textEditBuffer);
            }
            else if (_isEditingCustomLabel && Session.SelectedCustomButtonId != null)
            {
                CustomKeybindButtonSpec? spec = Session.WorkingCopy.CustomButtons.Find(b => b.Id == Session.SelectedCustomButtonId);
                if (spec != null)
                    spec.Label = _textEditBuffer;
            }
        }

        _isRenamingProfile = false;
        _isEditingCustomLabel = false;
        _textEditBuffer = string.Empty;
        UniversalModUiSystem.SetTextOwner(
            ImeTextOwnerKind.None,
            string.Empty,
            isFocused: false,
            isSensitive: false,
            isObscured: false);
    }

    private static void CloseTransientState()
    {
        EndTextEdit(commit: false);
        _paletteOpen = false;
        _resetConfirmOpen = false;
        _panelDragFingerId = null;
        Session.EndControlDrag();
    }

    private static AppliedHudLayout ComputePreviewLayout(MobileConfig config)
    {
        ViewportSnapshot vp = TouchEngineSystem.CurrentViewport;
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float baseScale = TouchEngineSystem.CurrentResponsiveScale;
        float hudScale = baseScale * Math.Clamp(config.ControlsScale, 0.75f, 1.75f);
        HotbarOrientation orientation = config.ResolveEffectiveOrientation(Session.WorkingCopy.BaseOrientation);

        HudLayout baseLayout = HudLayoutBuilder.Build(
            vp,
            safe,
            hudScale,
            config.MovementStickMode,
            orientation,
            true,
            0,
            config.ShowZoomButtons,
            default);

        return ProfileLayoutApplier.Apply(baseLayout, Session.WorkingCopy, safe, hudScale);
    }

    public static void ProcessTouchEvent(RawTouchEvent evt, PointF pos)
    {
        if (!Session.IsOpen)
            return;

        if (_resetConfirmOpen)
        {
            if (evt.Phase == TouchPhase.Down)
                TryHandleButtons(BuildResetConfirmButtons(), pos);
            return;
        }

        if (_panelDragFingerId == evt.FingerId)
        {
            if (evt.Phase == TouchPhase.Move)
            {
                _panelOffsetX += pos.X - _panelDragLastPos.X;
                _panelOffsetY += pos.Y - _panelDragLastPos.Y;
                _panelDragLastPos = pos;
                ClampPanelOffset();
            }
            else if (evt.Phase is TouchPhase.Up or TouchPhase.Cancel)
            {
                _panelDragFingerId = null;
            }
            return;
        }

        if (evt.Phase == TouchPhase.Down)
        {
            if (Session.ActiveDragFingerId.HasValue)
                return; // E24: single-finger concurrency guard

            if (TryHandleMovePanelDown(evt.FingerId, pos))
                return;

            if (TryHandleButtons(BuildPanelButtons(out _), pos))
                return;

            if (TryHandleButtons(BuildBottomBarButtons(), pos))
                return;

            if (_paletteOpen && TryHandleButtons(BuildPaletteButtons(out _), pos))
                return;

            MobileConfig config = ModContent.GetInstance<MobileConfig>();
            AppliedHudLayout preview = ComputePreviewLayout(config);

            if (Session.ActiveTab == EditorTab.Custom)
            {
                int customIdx = ProfileLayoutApplier.HitTestCustomButton(preview.CustomButtons, pos);
                if (customIdx >= 0)
                {
                    Session.SelectedCustomButtonId = preview.CustomButtons[customIdx].Spec.Id;
                    Session.SelectedControl = HudControlId.None;
                    Session.BeginDrag(evt.FingerId, pos);
                    return;
                }

                if (preview.CycleProfile.IsVisible && preview.CycleProfile.HitRect.Contains(pos.X, pos.Y))
                {
                    Session.SelectedControl = HudControlId.CycleProfile;
                    Session.SelectedCustomButtonId = null;
                    Session.BeginDrag(evt.FingerId, pos);
                    return;
                }
            }

            HudControlId hit = HitTestPreviewControl(preview.Layout, pos, Session.ActiveTab);
            if (hit != HudControlId.None)
            {
                Session.SelectedControl = hit;
                Session.SelectedCustomButtonId = null;
                Session.BeginDrag(evt.FingerId, pos);
            }
            return;
        }

        if (evt.Phase == TouchPhase.Move)
        {
            Session.UpdateDrag(evt.FingerId, pos, TouchEngineSystem.CurrentSafeArea);
            return;
        }

        if (evt.Phase is TouchPhase.Up or TouchPhase.Cancel)
        {
            Session.EndDrag(evt.FingerId);
        }
    }

    private static HudControlId HitTestPreviewControl(HudLayout layout, PointF pos, EditorTab tab)
    {
        if (layout.Jump.ContainsHit(pos)) return HudControlId.Jump;
        if (layout.Grapple.ContainsHit(pos)) return HudControlId.Grapple;
        if (layout.Interact.ContainsHit(pos)) return HudControlId.Interact;
        if (layout.QuickHeal.IsVisible && layout.QuickHeal.HitRect.Contains(pos.X, pos.Y)) return HudControlId.QuickHeal;
        if (layout.QuickMana.IsVisible && layout.QuickMana.HitRect.Contains(pos.X, pos.Y)) return HudControlId.QuickMana;
        if (layout.QuickBuff.IsVisible && layout.QuickBuff.HitRect.Contains(pos.X, pos.Y)) return HudControlId.QuickBuff;
        if (layout.Mount.IsVisible && layout.Mount.HitRect.Contains(pos.X, pos.Y)) return HudControlId.Mount;
        if (layout.Backpack.IsVisible && layout.Backpack.HitRect.Contains(pos.X, pos.Y)) return HudControlId.Backpack;
        if (layout.Pause.IsVisible && layout.Pause.HitRect.Contains(pos.X, pos.Y)) return HudControlId.Pause;
        if (layout.Chat.IsVisible && layout.Chat.HitRect.Contains(pos.X, pos.Y)) return HudControlId.Chat;

        if (tab != EditorTab.Simple)
        {
            if (layout.SmartCursor.ContainsHit(pos)) return HudControlId.SmartCursor;
            if (layout.LockOn.ContainsHit(pos)) return HudControlId.LockOn;
            if (layout.UseItem.ContainsHit(pos)) return HudControlId.UseItem;
            if (layout.AimModeToggle.IsVisible && layout.AimModeToggle.HitRect.Contains(pos.X, pos.Y)) return HudControlId.AimModeToggle;
            if (layout.AutoSwingToggle.IsVisible && layout.AutoSwingToggle.HitRect.Contains(pos.X, pos.Y)) return HudControlId.AutoSwingToggle;
            if (layout.ShowZoomButtons)
            {
                if (layout.ZoomIn.IsVisible && layout.ZoomIn.HitRect.Contains(pos.X, pos.Y)) return HudControlId.ZoomIn;
                if (layout.ZoomOut.IsVisible && layout.ZoomOut.HitRect.Contains(pos.X, pos.Y)) return HudControlId.ZoomOut;
            }
        }

        if (layout.AimStick.ContainsHit(pos)) return HudControlId.AimStick;
        if (layout.MoveStick.ContainsHit(pos)) return HudControlId.MoveStick;
        return HudControlId.None;
    }

    private static Rectangle GetPanelRect()
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        int w = (int)MathF.Round(MathF.Min(safe.Width, 952f * s));
        int h = (int)MathF.Round(MathF.Min(safe.Height, 352f * s));
        ClampPanelOffset(safe, w, h);
        int x = (int)MathF.Round(safe.X + (safe.Width - w) * 0.5f + _panelOffsetX);
        int y = (int)MathF.Round(safe.Y + _panelOffsetY);
        return new Rectangle(x, y, w, h);
    }

    private static void ClampPanelOffset()
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        int w = (int)MathF.Round(MathF.Min(safe.Width, 952f * s));
        int h = (int)MathF.Round(MathF.Min(safe.Height, 352f * s));
        ClampPanelOffset(safe, w, h);
    }

    private static void ClampPanelOffset(RectF safe, int w, int h)
    {
        float halfFreeX = MathF.Max(0f, (safe.Width - w) * 0.5f);
        float maxY = MathF.Max(0f, safe.Height - h);
        _panelOffsetX = Math.Clamp(_panelOffsetX, -halfFreeX, halfFreeX);
        _panelOffsetY = Math.Clamp(_panelOffsetY, 0f, maxY);
    }

    private static bool TryHandleMovePanelDown(long fingerId, PointF pos)
    {
        List<EditorButton> buttons = BuildPanelButtons(out _);
        for (int i = 0; i < buttons.Count; i++)
        {
            if (string.Equals(buttons[i].AccessibleName, "Mover painel", StringComparison.Ordinal) &&
                buttons[i].Rect.Contains((int)pos.X, (int)pos.Y))
            {
                _panelDragFingerId = fingerId;
                _panelDragLastPos = pos;
                return true;
            }
        }
        return false;
    }

    private static List<EditorButton> BuildPanelButtons(out Rectangle panelRect)
    {
        panelRect = GetPanelRect();
        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        int pad = Math.Max(8, (int)MathF.Round(16f * s));
        int gap = Math.Max(4, (int)MathF.Round(8f * s));
        int btnH = Math.Max(44, (int)MathF.Round(44f * s));
        int innerW = Math.Max(120, panelRect.Width - pad * 2);

        var list = new List<EditorButton>();

        // Row 1: Tabs (Simples, Avançado, Personaliz.)
        int row1Y = panelRect.Y + pad;
        int tabW = (innerW - gap * 2) / 3;
        list.Add(new EditorButton("Simples", new Rectangle(panelRect.X + pad, row1Y, tabW, btnH),
            () => { _paletteOpen = false; Session.SetTab(EditorTab.Simple); }, Active: Session.ActiveTab == EditorTab.Simple));
        list.Add(new EditorButton("Avançado", new Rectangle(panelRect.X + pad + tabW + gap, row1Y, tabW, btnH),
            () => { _paletteOpen = false; Session.SetTab(EditorTab.Advanced); }, Active: Session.ActiveTab == EditorTab.Advanced));
        list.Add(new EditorButton("Personaliz.", new Rectangle(panelRect.X + pad + (tabW + gap) * 2, row1Y, tabW, btnH),
            () => Session.SetTab(EditorTab.Custom), Active: Session.ActiveTab == EditorTab.Custom));

        // Row 2: Tab-specific controls
        int row2Y = row1Y + btnH + gap;
        if (Session.ActiveTab == EditorTab.Simple)
        {
            int cw = (innerW - gap * 3) / 4;
            int x = panelRect.X + pad;
            list.Add(new EditorButton(Session.WorkingCopy.SnapToGrid ? "Grade: 16px" : "Grade: OFF", new Rectangle(x, row2Y, cw, btnH),
                () => Session.WorkingCopy.SnapToGrid = !Session.WorkingCopy.SnapToGrid, Active: Session.WorkingCopy.SnapToGrid));
            x += cw + gap;
            list.Add(new EditorButton("Aplicar controles", new Rectangle(x, row2Y, cw, btnH), ApplyEditor, Active: true));
            x += cw + gap;
            list.Add(new EditorButton("Cancelar edição", new Rectangle(x, row2Y, cw, btnH), CancelEditor));
            x += cw + gap;
            list.Add(new EditorButton("Restaurar controles", new Rectangle(x, row2Y, cw, btnH), () => _resetConfirmOpen = true, Destructive: true));
        }
        else if (Session.ActiveTab == EditorTab.Advanced)
        {
            int cw = (innerW - gap * 4) / 5;
            int x = panelRect.X + pad;
            list.Add(new EditorButton(Session.WorkingCopy.MoveStickSwipeUpJump ? "Deslizar Pular: ON" : "Deslizar Pular: OFF", new Rectangle(x, row2Y, cw, btnH),
                () => Session.WorkingCopy.MoveStickSwipeUpJump = !Session.WorkingCopy.MoveStickSwipeUpJump, Active: Session.WorkingCopy.MoveStickSwipeUpJump));
            x += cw + gap;
            list.Add(new EditorButton(Session.WorkingCopy.MoveStickSwipeDownDrop ? "Deslizar Descer: ON" : "Deslizar Descer: OFF", new Rectangle(x, row2Y, cw, btnH),
                () => Session.WorkingCopy.MoveStickSwipeDownDrop = !Session.WorkingCopy.MoveStickSwipeDownDrop, Active: Session.WorkingCopy.MoveStickSwipeDownDrop));
            x += cw + gap;
            list.Add(new EditorButton(Session.WorkingCopy.SnapToGrid ? "Grade: ON" : "Grade: OFF", new Rectangle(x, row2Y, cw, btnH),
                () => Session.WorkingCopy.SnapToGrid = !Session.WorkingCopy.SnapToGrid, Active: Session.WorkingCopy.SnapToGrid));
            x += cw + gap;
            list.Add(new EditorButton("Aplicar controles", new Rectangle(x, row2Y, cw, btnH), ApplyEditor, Active: true));
            x += cw + gap;
            list.Add(new EditorButton("Restaurar controles", new Rectangle(x, row2Y, cw, btnH), () => _resetConfirmOpen = true, Destructive: true));
        }
        else
        {
            int arrowW = Math.Max(44, (int)MathF.Round(44f * s));
            int nameW = Math.Max(90, (int)MathF.Round(140f * s));
            int remW = Math.Max(44, innerW - arrowW * 2 - nameW - gap * 6);
            int actW = Math.Max(44, remW / 4);
            int x = panelRect.X + pad;
            list.Add(new EditorButton("<", new Rectangle(x, row2Y, arrowW, btnH), () => { EndTextEdit(commit: false); Session.CyclePreviousProfile(); }));
            x += arrowW + gap;
            string profName = _isRenamingProfile ? _textEditBuffer : Session.WorkingCopy.Name;
            list.Add(new EditorButton(profName, new Rectangle(x, row2Y, nameW, btnH), BeginProfileRename, Active: _isRenamingProfile));
            x += nameW + gap;
            list.Add(new EditorButton(">", new Rectangle(x, row2Y, arrowW, btnH), () => { EndTextEdit(commit: false); Session.CycleNextProfile(); }));
            x += arrowW + gap;
            list.Add(new EditorButton("+Novo", new Rectangle(x, row2Y, actW, btnH), () => { EndTextEdit(commit: false); Session.CreateProfile($"Custom {Session.WorkingProfiles.Profiles.Count + 1}"); }));
            x += actW + gap;
            list.Add(new EditorButton("Editar controles", new Rectangle(x, row2Y, actW, btnH), () => _paletteOpen = !_paletteOpen, Active: _paletteOpen));
            x += actW + gap;
            list.Add(new EditorButton("Aplicar controles", new Rectangle(x, row2Y, actW, btnH), ApplyEditor, Active: true));
            x += actW + gap;
            list.Add(new EditorButton("Restaurar controles", new Rectangle(x, row2Y, actW, btnH), () => _resetConfirmOpen = true, Destructive: true));
        }

        // Row 3: Fixed "Voltar" and "Mover" ("Mover painel")
        int row3Y = row2Y + btnH + gap;
        int fixedW = (innerW - gap) / 2;
        list.Add(new EditorButton("Voltar", new Rectangle(panelRect.X + pad, row3Y, fixedW, btnH), CancelEditor));
        list.Add(new EditorButton("Mover", new Rectangle(panelRect.X + pad + fixedW + gap, row3Y, fixedW, btnH), () => { }, AccessibleName: "Mover painel"));

        return list;
    }

    private static List<EditorButton> BuildBottomBarButtons()
    {
        var list = new List<EditorButton>();
        if (Session.SelectedControl == HudControlId.None && Session.SelectedCustomButtonId == null)
            return list;

        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        int h = Math.Max(44, (int)MathF.Round(44f * s));
        int gap = Math.Max(4, (int)MathF.Round(6f * s));
        float x = safe.X + 8f;
        float y = safe.Y + safe.Height - h - 8f;

        void Add(string label, float w, Action onClick, bool active = false, bool destructive = false)
        {
            int bw = Math.Max(44, (int)MathF.Round(w * s));
            list.Add(new EditorButton(label, new Rectangle((int)x, (int)y, bw, h), onClick, active, destructive));
            x += bw + gap;
        }

        if (Session.SelectedCustomButtonId != null)
        {
            CustomKeybindButtonSpec? spec = Session.WorkingCopy.CustomButtons.Find(b => b.Id == Session.SelectedCustomButtonId);
            if (spec == null)
                return list;

            string display = _isEditingCustomLabel
                ? _textEditBuffer
                : (string.IsNullOrEmpty(spec.Label) ? spec.KeybindName : spec.Label);
            Add(display, 110f, BeginCustomLabelEdit, active: _isEditingCustomLabel);
            Add("Tam-", 56f, () => spec.Scale = Math.Clamp(spec.Scale - 0.1f, 0.5f, 2.5f));
            Add("Tam+", 56f, () => spec.Scale = Math.Clamp(spec.Scale + 0.1f, 0.5f, 2.5f));
            Add("Opac-", 58f, () => spec.Opacity = Math.Clamp(spec.Opacity - 0.1f, 0.1f, 1.0f));
            Add("Opac+", 58f, () => spec.Opacity = Math.Clamp(spec.Opacity + 0.1f, 0.1f, 1.0f));
            Add("Cor", 52f, () =>
            {
                int idx = Array.IndexOf(PresetColorHexes, spec.ColorHex);
                spec.ColorHex = PresetColorHexes[(idx + 1) % PresetColorHexes.Length];
            });
            int maxItemId = Math.Max(0, (TextureAssets.Item?.Length ?? 1) - 1);
            Add("Íc-", 46f, () => spec.VanillaIconId = Math.Clamp(spec.VanillaIconId - 1, 0, maxItemId));
            Add("Íc+", 46f, () => spec.VanillaIconId = Math.Clamp(spec.VanillaIconId + 1, 0, maxItemId));
            Add(spec.TriggerMode == KeybindTriggerMode.Tap ? "Ao tocar" : "Ao segurar", 88f,
                () => spec.TriggerMode = spec.TriggerMode == KeybindTriggerMode.Tap ? KeybindTriggerMode.Hold : KeybindTriggerMode.Tap);
            Add("Remover", 76f, () => Session.RemoveCustomButton(spec.Id), destructive: true);
            return list;
        }

        HudControlId id = Session.SelectedControl;
        if (id == HudControlId.CycleProfile)
        {
            Add("Alternar perfil", 130f, () => { });
            Add(Session.WorkingCopy.ShowCycleProfileButton ? "Ocultar" : "Mostrar", 76f,
                () => Session.WorkingCopy.ShowCycleProfileButton = !Session.WorkingCopy.ShowCycleProfileButton);
            return list;
        }

        ControlLayoutOverride ov = Session.WorkingCopy.GetOrCreateOverride(id);
        Add(GetLocalizedControlName(id), 140f, () => { });
        Add("Tam-", 58f, () => Session.SetSelectedScale(ov.Scale - 0.1f));
        Add("Tam+", 58f, () => Session.SetSelectedScale(ov.Scale + 0.1f));
        Add("Opac-", 60f, () => Session.SetSelectedOpacity(ov.Opacity - 0.1f));
        Add("Opac+", 60f, () => Session.SetSelectedOpacity(ov.Opacity + 0.1f));
        Add(ov.Enabled ? "Ocultar" : "Mostrar", 76f, () => Session.ToggleControlEnabled(id));
        return list;
    }

    private static List<EditorButton> BuildPaletteButtons(out string? emptyMessage)
    {
        emptyMessage = null;
        var list = new List<EditorButton>();
        Rectangle panel = GetPanelRect();
        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        int w = Math.Max(180, (int)MathF.Round(240f * s));
        int h = Math.Max(44, (int)MathF.Round(44f * s));
        int gap = Math.Max(4, (int)MathF.Round(6f * s));
        int x = panel.X;
        int y = panel.Bottom + gap;

        int catW = (w - gap) / 2;
        list.Add(new EditorButton("Controles", new Rectangle(x, y, catW, h), () => _paletteCategory = 0, Active: _paletteCategory == 0));
        list.Add(new EditorButton("Atalhos", new Rectangle(x + catW + gap, y, catW, h), () => _paletteCategory = 1, Active: _paletteCategory == 1));
        y += h + gap;

        const int pageSize = 5;
        if (_paletteCategory == 0)
        {
            int start = _controlsPage * pageSize;
            if (start >= PaletteBuiltInControls.Length)
            {
                _controlsPage = 0;
                start = 0;
            }
            int end = Math.Min(PaletteBuiltInControls.Length, start + pageSize);
            for (int i = start; i < end; i++)
            {
                HudControlId cid = PaletteBuiltInControls[i];
                bool enabled = cid == HudControlId.CycleProfile
                    ? Session.WorkingCopy.ShowCycleProfileButton
                    : (Session.WorkingCopy.GetOverride(cid)?.Enabled ?? true);
                string prefix = enabled ? "[ON] " : "[OFF] ";
                list.Add(new EditorButton(prefix + GetLocalizedControlName(cid), new Rectangle(x, y, w, h), () =>
                {
                    if (cid == HudControlId.CycleProfile)
                        Session.WorkingCopy.ShowCycleProfileButton = !Session.WorkingCopy.ShowCycleProfileButton;
                    else
                        Session.ToggleControlEnabled(cid);
                }, Active: enabled));
                y += h + gap;
            }
            if (PaletteBuiltInControls.Length > pageSize)
                list.Add(new EditorButton("Próxima >", new Rectangle(x, y, w, h), () => _controlsPage++));
            return list;
        }

        IReadOnlyDictionary<string, List<string>> grouped = ModKeybindBridge.GetGroupedKeybinds();
        var flat = new List<(string Mod, string Key)>();
        foreach (var pair in grouped)
        {
            foreach (string key in pair.Value)
                flat.Add((pair.Key, key));
        }

        if (flat.Count == 0)
        {
            emptyMessage = "Nenhum atalho de mod disponível. Ative um mod com atalhos e volte ao editor.";
            return list;
        }

        int kStart = _keybindPage * pageSize;
        if (kStart >= flat.Count)
        {
            _keybindPage = 0;
            kStart = 0;
        }

        int kEnd = Math.Min(flat.Count, kStart + pageSize);
        for (int i = kStart; i < kEnd; i++)
        {
            var entry = flat[i];
            string label = $"{entry.Mod}: {entry.Key}";
            list.Add(new EditorButton(label, new Rectangle(x, y, w, h), () =>
            {
                Session.AddCustomButton(new CustomKeybindButtonSpec
                {
                    ModName = entry.Mod,
                    KeybindName = entry.Key,
                    Label = entry.Key,
                    NormalizedX = 0.5f,
                    NormalizedY = 0.5f,
                    TriggerMode = KeybindTriggerMode.Tap
                });
            }));
            y += h + gap;
        }

        if (flat.Count > pageSize)
            list.Add(new EditorButton("Próxima >", new Rectangle(x, y, w, h), () => _keybindPage++));

        return list;
    }

    private static List<EditorButton> BuildResetConfirmButtons()
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        float panelW = MathF.Min(safe.Width, 420f * s);
        float panelH = MathF.Min(safe.Height, 150f * s);
        float px = safe.X + (safe.Width - panelW) * 0.5f;
        float py = safe.Y + (safe.Height - panelH) * 0.5f;

        float btnW = (panelW - 42f * s) * 0.5f;
        float btnH = MathF.Max(44f, 44f * s);
        float btnY = py + panelH - btnH - 14f * s;

        return new List<EditorButton>
        {
            new("Restaurar controles", new Rectangle((int)(px + 14f * s), (int)btnY, (int)btnW, (int)btnH), () =>
            {
                Session.ResetToDefault();
                _resetConfirmOpen = false;
            }, Destructive: true),
            new("Manter controles", new Rectangle((int)(px + panelW - btnW - 14f * s), (int)btnY, (int)btnW, (int)btnH), () =>
            {
                _resetConfirmOpen = false;
            })
        };
    }

    private static bool TryHandleButtons(List<EditorButton> buttons, PointF pos)
    {
        for (int i = 0; i < buttons.Count; i++)
        {
            if (buttons[i].Rect.Contains((int)pos.X, (int)pos.Y))
            {
                buttons[i].OnClick();
                return true;
            }
        }
        return false;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        int modUiIndex = layers.FindIndex(l => l.Name.Equals("tModMobile: Universal Mod UI Adapter", StringComparison.Ordinal));
        int mouseTextIndex = layers.FindIndex(l => l.Name.Equals("Vanilla: Mouse Text", StringComparison.Ordinal));
        int insertIndex = modUiIndex >= 0 ? modUiIndex : (mouseTextIndex >= 0 ? mouseTextIndex : layers.Count);

        layers.Insert(insertIndex, new LegacyGameInterfaceLayer(
            "tModMobile: Controls Editor",
            () =>
            {
                if (!Main.dedServ &&
                    ModContent.GetInstance<MobileConfig>().Enabled &&
                    Session.IsOpen)
                {
                    DrawEditorOverlay(Main.spriteBatch);
                }

                return true;
            },
            InterfaceScaleType.None));
    }

    private static void DrawEditorOverlay(SpriteBatch spriteBatch)
    {
        spriteBatch.End();
        try
        {
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null);
            DrawEditorContent(spriteBatch);
        }
        finally
        {
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.SamplerStateForCursor, null, null);
        }
    }

    public static void DrawEditorContent(SpriteBatch spriteBatch)
    {
        if (Main.dedServ || !Session.IsOpen)
            return;

        MobileConfig config = ModContent.GetInstance<MobileConfig>();
        if (!config.Enabled)
            return;

        Texture2D? atlas = HudAtlas.Texture;
        DynamicSpriteFont? font = FontAssets.MouseText?.Value;
        if (atlas == null || font == null)
        {
            if (atlas == null)
                HudAtlas.LogMissingOnce();
            return;
        }

        // 1. Preview underneath (works even when Main.LocalPlayer == null on title screen)
        AppliedHudLayout preview = ComputePreviewLayout(config);
        bool hasConflict = ProfileLayoutApplier.HasAnyConflict(preview, out var builtInConflicts, out var customConflicts);
        MobileHudRenderer.DrawPreview(
            spriteBatch,
            preview,
            config,
            Session.SelectedControl,
            Session.SelectedCustomButtonId,
            builtInConflicts,
            customConflicts,
            Session.ActiveTab);

        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        float textScale = Math.Clamp(0.75f * s, 0.50f, 1.8f);
        Rectangle whiteSrc = new(HudAtlasMap.WhitePixel.X, HudAtlasMap.WhitePixel.Y, HudAtlasMap.WhitePixel.Width, HudAtlasMap.WhitePixel.Height);

        // 2. Top-center movable panel (up to 952s x 352s)
        List<EditorButton> panelButtons = BuildPanelButtons(out Rectangle panelRect);
        spriteBatch.Draw(atlas, panelRect, whiteSrc, new Color(29, 37, 68) * 0.94f);
        HudAtlas.DrawPanel(spriteBatch, panelRect, Color.White * 0.94f, borderScale: s);

        for (int i = 0; i < panelButtons.Count; i++)
            DrawEditorButton(spriteBatch, atlas, font, whiteSrc, panelButtons[i], textScale);

        string instruction = hasConflict
            ? "Separe os controles destacados para aplicar."
            : "Arraste um controle para reposicioná-lo.";
        Color instrColor = hasConflict ? new Color(0xD9, 0x4A, 0x4A) : new Color(0xF2, 0xF6, 0xFC);
        Vector2 instrSize = font.MeasureString(instruction) * textScale;
        float instrX = panelRect.X + (panelRect.Width - instrSize.X) * 0.5f;
        float instrY = panelRect.Bottom - instrSize.Y - 8f * s;
        HudAtlas.DrawLabel(spriteBatch, font, instruction, new Vector2(instrX, instrY), instrColor, textScale, outline: true);

        // 3. Property bar for selected control
        foreach (EditorButton btn in BuildBottomBarButtons())
            DrawEditorButton(spriteBatch, atlas, font, whiteSrc, btn, textScale);

        // 4. Palette
        if (_paletteOpen)
        {
            List<EditorButton> paletteButtons = BuildPaletteButtons(out string? emptyMessage);
            for (int i = 0; i < paletteButtons.Count; i++)
                DrawEditorButton(spriteBatch, atlas, font, whiteSrc, paletteButtons[i], textScale);

            if (!string.IsNullOrEmpty(emptyMessage))
            {
                int msgW = Math.Max(220, (int)MathF.Round(340f * s));
                int msgH = Math.Max(64, (int)MathF.Round(72f * s));
                var msgRect = new Rectangle(panelRect.X, panelRect.Bottom + (int)MathF.Round(56f * s), msgW, msgH);
                spriteBatch.Draw(atlas, msgRect, whiteSrc, new Color(29, 37, 68) * 0.94f);
                HudAtlas.DrawPanel(spriteBatch, msgRect, Color.White * 0.94f, borderScale: s);
                HudAtlas.DrawLabel(spriteBatch, font, emptyMessage, new Vector2(msgRect.X + 10, msgRect.Y + 10), new Color(0xF2, 0xF6, 0xFC), textScale * 0.85f, outline: true);
            }
        }

        // 5. Reset confirmation modal
        if (_resetConfirmOpen)
        {
            RectF safe = TouchEngineSystem.CurrentSafeArea;
            float modalW = MathF.Min(safe.Width, 420f * s);
            float modalH = MathF.Min(safe.Height, 150f * s);
            var modalRect = new Rectangle(
                (int)(safe.X + (safe.Width - modalW) * 0.5f),
                (int)(safe.Y + (safe.Height - modalH) * 0.5f),
                (int)modalW,
                (int)modalH);
            spriteBatch.Draw(atlas, modalRect, whiteSrc, new Color(29, 37, 68) * 0.96f);
            HudAtlas.DrawPanel(spriteBatch, modalRect, Color.White, borderScale: s);
            HudAtlas.DrawLabel(
                spriteBatch,
                font,
                "Restaurar os controles deste perfil?",
                new Vector2(modalRect.X + 16f * s, modalRect.Y + 18f * s),
                new Color(0xF2, 0xF6, 0xFC),
                textScale,
                outline: true);

            foreach (EditorButton btn in BuildResetConfirmButtons())
                DrawEditorButton(spriteBatch, atlas, font, whiteSrc, btn, textScale);
        }

        // 6. Status banner
        if (!string.IsNullOrEmpty(_statusBanner) && Environment.TickCount64 < _statusBannerExpiresAtMs)
        {
            MobileHudRenderer.DrawStatusLabel(
                spriteBatch,
                font,
                _statusBanner,
                new PointF(panelRect.Center.X, panelRect.Bottom + 24f * s),
                s,
                0.95f);
        }
    }

    private static void DrawEditorButton(
        SpriteBatch sb,
        Texture2D atlas,
        DynamicSpriteFont font,
        Rectangle whiteSrc,
        EditorButton btn,
        float textScale)
    {
        Color bg = btn.Destructive
            ? new Color(0xB5, 0x33, 0x42) * 0.92f
            : (btn.Active ? new Color(0x4C, 0x61, 0xA2) * 0.95f : new Color(0x32, 0x42, 0x7A) * 0.92f);
        sb.Draw(atlas, btn.Rect, whiteSrc, bg);

        Color border = btn.Active ? new Color(0xF5, 0xC5, 0x42) : new Color(0xD7, 0xE1, 0xF0);
        int b = 2;
        sb.Draw(atlas, new Rectangle(btn.Rect.X, btn.Rect.Y, btn.Rect.Width, b), whiteSrc, border);
        sb.Draw(atlas, new Rectangle(btn.Rect.X, btn.Rect.Bottom - b, btn.Rect.Width, b), whiteSrc, border);
        sb.Draw(atlas, new Rectangle(btn.Rect.X, btn.Rect.Y, b, btn.Rect.Height), whiteSrc, border);
        sb.Draw(atlas, new Rectangle(btn.Rect.Right - b, btn.Rect.Y, b, btn.Rect.Height), whiteSrc, border);

        string display = btn.Label;
        float maxW = Math.Max(12f, btn.Rect.Width - 10f);
        Vector2 measured = font.MeasureString(display) * textScale;
        if (measured.X > maxW && display.Length > 3)
        {
            while (display.Length > 3 && font.MeasureString(display + "…").X * textScale > maxW)
                display = display.Substring(0, display.Length - 1);
            display += "…";
            measured = font.MeasureString(display) * textScale;
        }

        float tx = btn.Rect.X + (btn.Rect.Width - measured.X) * 0.5f;
        float ty = btn.Rect.Y + (btn.Rect.Height - measured.Y) * 0.5f;
        HudAtlas.DrawLabel(sb, font, display, new Vector2(tx, ty), new Color(0xF2, 0xF6, 0xFC), textScale, outline: true);
    }

    private static string GetLocalizedControlName(HudControlId id) => id switch
    {
        HudControlId.MoveStick => "Mover",
        HudControlId.AimStick => "Mirar",
        HudControlId.Jump => "Pular",
        HudControlId.Grapple => "Lançar gancho",
        HudControlId.Interact => "Interagir",
        HudControlId.SmartCursor => "Alternar cursor inteligente",
        HudControlId.LockOn => "Travar alvo",
        HudControlId.AimModeToggle => "Somente mirar / Mirar e usar",
        HudControlId.AutoSwingToggle => "Alternar uso automático",
        HudControlId.QuickHeal => "Usar cura",
        HudControlId.QuickMana => "Usar mana",
        HudControlId.QuickBuff => "Usar melhorias",
        HudControlId.Mount => "Alternar montaria",
        HudControlId.ZoomIn => "Ampliar mundo",
        HudControlId.ZoomOut => "Reduzir mundo",
        HudControlId.CycleProfile => "Alternar perfil",
        HudControlId.Backpack => "Abrir inventário",
        HudControlId.Pause => "Pausar jogo",
        HudControlId.Chat => "Abrir chat",
        HudControlId.UseItem => "Usar item",
        _ => id.ToString()
    };
}
