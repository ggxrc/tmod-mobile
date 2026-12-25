#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ModLoader;
using Terraria.UI;
using tModMobile.Common.Config;
using tModMobile.Core.Assets;
using tModMobile.Core.ModUi;
using tModMobile.Core.Touch;
using tModMobile.Domain.Editor;
using tModMobile.Domain.Hud;
using tModMobile.Domain.Input;
using tModMobile.Domain.ModUi;
using InputMode = tModMobile.Domain.Input.InputMode;

namespace tModMobile.Core.Editor;

public static class ModKeybindBridge
{
    public static IReadOnlyDictionary<string, List<string>> GetGroupedKeybinds()
    {
        var grouped = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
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

    public static void FireKeybind(string modName, string keybindName)
    {
        var mode = PlayerInput.CurrentProfile?.InputModes[Terraria.GameInput.InputMode.Keyboard];
        if (mode == null)
            return;

        string fullKey = modName.Equals("Vanilla", StringComparison.OrdinalIgnoreCase)
            ? keybindName
            : $"{modName}/{keybindName}";

        if (mode.KeyStatus.TryGetValue(fullKey, out List<string>? assigned) && assigned.Count > 0)
            PlayerInput.Triggers.Current.KeyStatus[assigned[0]] = true;
    }
}

public sealed class TouchControlsEditorSystem : ModSystem
{
    private const string SaveFileName = "tModMobile_layouts.json";
    public static LayoutProfileCollection Profiles { get; private set; } = LayoutProfileStore.CreateDefaultCollection();
    public static EditorSessionState Session { get; } = new();
    public static bool IsEditorOpen => Session.IsOpen;
    public static LayoutProfile ActiveProfileForHud => Session.IsOpen ? Session.WorkingCopy : Profiles.ActiveProfile;

    private static bool _paletteOpen;
    private static bool _resetConfirmOpen;
    private static bool _isRenamingProfile;
    private static string _renameBuffer = string.Empty;
    private static bool _hasProtectedReadError;
    private static string? _statusBanner;
    private static long _statusBannerExpiresAtMs;
    private static long? _dragFingerId;
    private static PointF _lastDragPos;
    private static bool _draggingControl;
    private static int _keybindPage;

    private static string SaveFilePath => Path.Combine(Main.SavePath, SaveFileName);

    public override void Load()
    {
        if (Main.dedServ)
            return;

        LoadProfiles();
    }

    public override void Unload()
    {
        if (Session.IsOpen)
            Session.CancelCollection();
        CloseTransientState();
    }

    public override void PostUpdateInput()
    {
        if (Main.dedServ || !Session.IsOpen || !_isRenamingProfile)
            return;

        if (Main.inputTextEscape)
        {
            EndProfileRename(commit: false);
            return;
        }

        if (Main.inputTextEnter || !UniversalModUiSystem.TextOwner.IsFocused)
        {
            EndProfileRename(commit: Main.inputTextEnter);
            return;
        }

        _renameBuffer = Main.GetInputText(_renameBuffer);
        if (!UniversalModUiSystem.TextOwner.IsComposing)
            UniversalModUiSystem.TextOwner.CommitText(_renameBuffer);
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

    public static void SaveProfiles()
    {
        TryCommitProfiles(Profiles, out _);
    }

    public static void OpenEditor()
    {
        if (!Main.gameMenu && Main.InGameUI?.CurrentState != null)
            Main.InGameUI.SetState(null);

        CloseTransientState();
        _statusBanner = null;
        Session.Open(Profiles);
    }

    public static void ApplyEditor()
    {
        if (!Session.IsOpen)
            return;

        EndProfileRename(commit: _isRenamingProfile);
        LayoutProfileCollection? candidate = Session.PeekWorkingCollection();
        if (candidate == null)
            return;

        if (!TryCommitProfiles(candidate, out _))
        {
            ShowEditorStatus("Não foi possível salvar o perfil. Verifique o espaço livre e tente novamente.", 3200);
            return;
        }

        Session.CompleteApply();
        CloseTransientState();
        ShowEditorStatus("Controles aplicados.");
    }

    public static void CancelEditor()
    {
        Session.CancelCollection();
        CloseTransientState();
    }

    public static void CycleActiveProfile()
    {
        if (!Main.dedServ)
        {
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

        _isRenamingProfile = true;
        _renameBuffer = Session.WorkingCopy.Name;
        UniversalModUiSystem.SetTextOwner(
            ImeTextOwnerKind.KnownModField,
            "editor:profile_name",
            isFocused: true,
            isSensitive: false,
            isObscured: true);
        UniversalModUiSystem.TextOwner.CommitText(_renameBuffer);
    }

    private static void EndProfileRename(bool commit)
    {
        if (!_isRenamingProfile)
            return;

        if (commit)
            Session.RenameActiveProfile(_renameBuffer);

        _isRenamingProfile = false;
        _renameBuffer = string.Empty;
        UniversalModUiSystem.SetTextOwner(
            ImeTextOwnerKind.None,
            string.Empty,
            isFocused: false,
            isSensitive: false,
            isObscured: false);
    }

    private static void CloseTransientState()
    {
        EndProfileRename(commit: false);
        _paletteOpen = false;
        _resetConfirmOpen = false;
        _dragFingerId = null;
        _draggingControl = false;
    }

    public static void ProcessTouchEvent(RawTouchEvent evt, PointF pos)
    {
        if (!Session.IsOpen)
            return;

        if (_resetConfirmOpen)
        {
            if (evt.Phase == TouchPhase.Down)
                TryHandleResetConfirmClick(pos);
            return;
        }

        if (evt.Phase == TouchPhase.Down)
        {
            if (TryHandleTopBarClick(pos))
                return;

            if (TryHandleBottomBarClick(pos))
                return;

            if (_paletteOpen && TryHandlePaletteClick(pos))
                return;

            // Direct selection & drag on custom buttons, CycleProfile, or built-in controls
            CustomButtonLayout[] customButtons = TouchEngineSystem.HudBridge.CurrentCustomButtons;
            int customIdx = ProfileLayoutApplier.HitTestCustomButton(customButtons, pos);
            if (customIdx >= 0)
            {
                Session.SelectedCustomButtonId = customButtons[customIdx].Spec.Id;
                Session.SelectedControl = HudControlId.None;
                Session.EndControlDrag();
                _dragFingerId = evt.FingerId;
                _lastDragPos = pos;
                _draggingControl = true;
                return;
            }

            RectControl cycle = TouchEngineSystem.HudBridge.CurrentCycleProfile;
            if (cycle.IsVisible && cycle.HitRect.Contains(pos.X, pos.Y))
            {
                Session.SelectedControl = HudControlId.CycleProfile;
                Session.SelectedCustomButtonId = null;
                Session.BeginControlDrag();
                _dragFingerId = evt.FingerId;
                _lastDragPos = pos;
                _draggingControl = true;
                return;
            }

            HudControlId hit = HudLayoutBuilder.HitTestGameplay(TouchEngineSystem.HudBridge.CurrentLayout, pos);
            if (hit != HudControlId.None)
            {
                Session.SelectedControl = hit;
                Session.SelectedCustomButtonId = null;
                Session.BeginControlDrag();
                _dragFingerId = evt.FingerId;
                _lastDragPos = pos;
                _draggingControl = true;
            }
            return;
        }

        if (evt.Phase == TouchPhase.Move && _draggingControl && _dragFingerId == evt.FingerId)
        {
            float dx = pos.X - _lastDragPos.X;
            float dy = pos.Y - _lastDragPos.Y;
            _lastDragPos = pos;

            RectF safe = TouchEngineSystem.CurrentSafeArea;
            if (Session.SelectedCustomButtonId != null)
            {
                CustomKeybindButtonSpec? spec = Session.WorkingCopy.CustomButtons.Find(b => b.Id == Session.SelectedCustomButtonId);
                if (spec != null && safe.Width > 0f && safe.Height > 0f)
                {
                    spec.NormalizedX = Math.Clamp(spec.NormalizedX + dx / safe.Width, 0f, 1f);
                    spec.NormalizedY = Math.Clamp(spec.NormalizedY + dy / safe.Height, 0f, 1f);
                }
            }
            else if (Session.SelectedControl == HudControlId.CycleProfile && safe.Width > 0f && safe.Height > 0f)
            {
                Session.WorkingCopy.CycleProfileX = Math.Clamp(Session.WorkingCopy.CycleProfileX + dx / safe.Width, 0f, 1f);
                Session.WorkingCopy.CycleProfileY = Math.Clamp(Session.WorkingCopy.CycleProfileY + dy / safe.Height, 0f, 1f);
            }
            else if (Session.SelectedControl != HudControlId.None)
            {
                Session.NudgeSelectedControl(dx, dy);
            }
            return;
        }

        if ((evt.Phase == TouchPhase.Up || evt.Phase == TouchPhase.Cancel) && _dragFingerId == evt.FingerId)
        {
            _dragFingerId = null;
            _draggingControl = false;
            Session.EndControlDrag();
        }
    }

    private static List<(string Label, Rectangle Rect, Action OnClick)> BuildTopBarButtons()
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float x = safe.X + 8f;
        float y = safe.Y + 8f;
        const float h = 34f;
        const float gap = 6f;
        var list = new List<(string, Rectangle, Action)>();

        void Add(string label, float w, Action onClick)
        {
            list.Add((label, new Rectangle((int)x, (int)y, (int)w, (int)h), onClick));
            x += w + gap;
        }

        Add("<", 34f, () => { EndProfileRename(commit: false); Session.CyclePreviousProfile(); });
        Add(_isRenamingProfile ? _renameBuffer : Session.WorkingCopy.Name, 110f, BeginProfileRename);
        Add(">", 34f, () => { EndProfileRename(commit: false); Session.CycleNextProfile(); });
        Add("+New", 54f, () => { EndProfileRename(commit: false); Session.CreateProfile($"Custom {Session.WorkingProfiles.Profiles.Count + 1}"); });
        Add(Session.WorkingCopy.SnapToGrid ? "Snap:ON" : "Snap:OFF", 84f, () => Session.WorkingCopy.SnapToGrid = !Session.WorkingCopy.SnapToGrid);
        Add(Session.WorkingCopy.MoveStickSwipeUpJump ? "SwUp:ON" : "SwUp:OFF", 84f, () => Session.WorkingCopy.MoveStickSwipeUpJump = !Session.WorkingCopy.MoveStickSwipeUpJump);
        Add(Session.WorkingCopy.MoveStickSwipeDownDrop ? "SwDn:ON" : "SwDn:OFF", 84f, () => Session.WorkingCopy.MoveStickSwipeDownDrop = !Session.WorkingCopy.MoveStickSwipeDownDrop);
        Add(_paletteOpen ? "Palette*" : "Palette", 80f, () => _paletteOpen = !_paletteOpen);
        Add("Reset", 62f, () => _resetConfirmOpen = true);
        Add("Cancel", 68f, CancelEditor);
        Add("Apply", 64f, ApplyEditor);
        return list;
    }

    private static List<(string Label, Rectangle Rect, Action OnClick)> BuildBottomBarButtons()
    {
        var list = new List<(string, Rectangle, Action)>();
        if (Session.SelectedControl == HudControlId.None && Session.SelectedCustomButtonId == null)
            return list;

        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float x = safe.X + 8f;
        float y = safe.Y + safe.Height - 44f;
        const float h = 34f;
        const float gap = 6f;

        void Add(string label, float w, Action onClick)
        {
            list.Add((label, new Rectangle((int)x, (int)y, (int)w, (int)h), onClick));
            x += w + gap;
        }

        if (Session.SelectedCustomButtonId != null)
        {
            CustomKeybindButtonSpec? spec = Session.WorkingCopy.CustomButtons.Find(b => b.Id == Session.SelectedCustomButtonId);
            if (spec == null)
                return list;

            Add(spec.Label.Length > 0 ? spec.Label : spec.KeybindName, 110f, () => { });
            Add("Scale-", 64f, () => spec.Scale = Math.Clamp(spec.Scale - 0.1f, 0.5f, 2.5f));
            Add("Scale+", 64f, () => spec.Scale = Math.Clamp(spec.Scale + 0.1f, 0.5f, 2.5f));
            Add("Opac-", 60f, () => spec.Opacity = Math.Clamp(spec.Opacity - 0.1f, 0.1f, 1.0f));
            Add("Opac+", 60f, () => spec.Opacity = Math.Clamp(spec.Opacity + 0.1f, 0.1f, 1.0f));
            Add(spec.TriggerMode.ToString(), 64f, () => spec.TriggerMode = spec.TriggerMode == KeybindTriggerMode.Tap ? KeybindTriggerMode.Hold : KeybindTriggerMode.Tap);
            Add("Delete", 68f, () => Session.RemoveCustomButton(spec.Id));
            return list;
        }

        HudControlId id = Session.SelectedControl;
        if (id == HudControlId.CycleProfile)
        {
            Add("CycleProfile", 110f, () => { });
            Add(Session.WorkingCopy.ShowCycleProfileButton ? "Hide" : "Show", 64f, () => Session.WorkingCopy.ShowCycleProfileButton = !Session.WorkingCopy.ShowCycleProfileButton);
            return list;
        }

        ControlLayoutOverride ov = Session.WorkingCopy.GetOrCreateOverride(id);
        Add(id.ToString(), 120f, () => { });
        Add("Scale-", 64f, () => Session.SetSelectedScale(ov.Scale - 0.1f));
        Add("Scale+", 64f, () => Session.SetSelectedScale(ov.Scale + 0.1f));
        Add("Opac-", 60f, () => Session.SetSelectedOpacity(ov.Opacity - 0.1f));
        Add("Opac+", 60f, () => Session.SetSelectedOpacity(ov.Opacity + 0.1f));
        Add(ov.Enabled ? "Hide" : "Show", 64f, () => Session.ToggleControlEnabled(id));
        return list;
    }

    private static List<(string Label, Rectangle Rect, Action OnClick)> BuildPaletteButtons()
    {
        var list = new List<(string, Rectangle, Action)>();
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float x = safe.X + 8f;
        float y = safe.Y + 52f;
        const float w = 175f;
        const float h = 28f;
        const float gap = 4f;

        IReadOnlyDictionary<string, List<string>> grouped = ModKeybindBridge.GetGroupedKeybinds();
        var flat = new List<(string Mod, string Key)>();
        foreach (var pair in grouped)
        {
            foreach (string key in pair.Value)
                flat.Add((pair.Key, key));
        }

        const int pageSize = 8;
        int start = _keybindPage * pageSize;
        if (start >= flat.Count)
        {
            _keybindPage = 0;
            start = 0;
        }

        int end = Math.Min(flat.Count, start + pageSize);
        for (int i = start; i < end; i++)
        {
            var entry = flat[i];
            string label = $"{entry.Mod}: {entry.Key}";
            if (label.Length > 22)
                label = label.Substring(0, 22);
            list.Add((label, new Rectangle((int)x, (int)y, (int)w, (int)h), () =>
            {
                Session.AddCustomButton(new CustomKeybindButtonSpec
                {
                    ModName = entry.Mod,
                    KeybindName = entry.Key,
                    Label = entry.Key.Length > 6 ? entry.Key.Substring(0, 6) : entry.Key,
                    NormalizedX = 0.5f,
                    NormalizedY = 0.5f,
                    TriggerMode = KeybindTriggerMode.Tap
                });
            }));
            y += h + gap;
        }

        if (flat.Count > pageSize)
            list.Add(("Next Page >>", new Rectangle((int)x, (int)y, (int)w, (int)h), () => _keybindPage++));

        return list;
    }

    private static List<(string Label, Rectangle Rect, Action OnClick)> BuildResetConfirmButtons()
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float panelW = 360f;
        float panelH = 128f;
        float px = safe.X + (safe.Width - panelW) * 0.5f;
        float py = safe.Y + (safe.Height - panelH) * 0.5f;

        float btnW = 160f;
        float btnH = 44f;
        float btnY = py + panelH - btnH - 14f;

        return new List<(string, Rectangle, Action)>
        {
            ("Restaurar controles", new Rectangle((int)(px + 14f), (int)btnY, (int)btnW, (int)btnH), () =>
            {
                Session.ResetToDefault();
                _resetConfirmOpen = false;
            }),
            ("Manter controles", new Rectangle((int)(px + panelW - btnW - 14f), (int)btnY, (int)btnW, (int)btnH), () =>
            {
                _resetConfirmOpen = false;
            })
        };
    }

    private static bool TryHandleResetConfirmClick(PointF pos)
    {
        foreach (var btn in BuildResetConfirmButtons())
        {
            if (btn.Rect.Contains((int)pos.X, (int)pos.Y))
            {
                btn.OnClick();
                return true;
            }
        }

        return false;
    }

    private static bool TryHandleTopBarClick(PointF pos)
    {
        foreach (var btn in BuildTopBarButtons())
        {
            if (btn.Rect.Contains((int)pos.X, (int)pos.Y))
            {
                btn.OnClick();
                return true;
            }
        }
        return false;
    }

    private static bool TryHandleBottomBarClick(PointF pos)
    {
        foreach (var btn in BuildBottomBarButtons())
        {
            if (btn.Rect.Contains((int)pos.X, (int)pos.Y))
            {
                btn.OnClick();
                return true;
            }
        }
        return false;
    }

    private static bool TryHandlePaletteClick(PointF pos)
    {
        foreach (var btn in BuildPaletteButtons())
        {
            if (btn.Rect.Contains((int)pos.X, (int)pos.Y))
            {
                btn.OnClick();
                return true;
            }
        }
        return false;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        int mouseTextIndex = layers.FindIndex(l => l.Name.Equals("Vanilla: Mouse Text", StringComparison.Ordinal));
        int insertIndex = mouseTextIndex >= 0 ? mouseTextIndex : layers.Count;

        layers.Insert(insertIndex, new LegacyGameInterfaceLayer(
            "tModMobile: Controls Editor",
            () =>
            {
                if (!Main.dedServ &&
                    ModContent.GetInstance<MobileConfig>().Enabled &&
                    TouchEngineSystem.CurrentMode == InputMode.Touch &&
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
        Texture2D? atlas = HudAtlas.Texture;
        DynamicSpriteFont? font = FontAssets.MouseText?.Value;
        if (atlas == null || font == null)
            return;

        AtlasRect pill = HudAtlasMap.BadgePill;
        var src = new Rectangle(pill.X, pill.Y, pill.Width, pill.Height);

        spriteBatch.End();
        try
        {
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null);
            foreach (var btn in BuildTopBarButtons())
                DrawButton(spriteBatch, atlas, font, src, btn.Rect, btn.Label);

            foreach (var btn in BuildBottomBarButtons())
                DrawButton(spriteBatch, atlas, font, src, btn.Rect, btn.Label);

            if (_paletteOpen)
            {
                foreach (var btn in BuildPaletteButtons())
                    DrawButton(spriteBatch, atlas, font, src, btn.Rect, btn.Label);
            }

            if (_resetConfirmOpen)
            {
                RectF safe = TouchEngineSystem.CurrentSafeArea;
                float panelW = 360f;
                float panelH = 128f;
                var panelRect = new Rectangle(
                    (int)(safe.X + (safe.Width - panelW) * 0.5f),
                    (int)(safe.Y + (safe.Height - panelH) * 0.5f),
                    (int)panelW,
                    (int)panelH);
                spriteBatch.Draw(atlas, panelRect, src, new Color(18, 24, 44, 245));
                spriteBatch.DrawString(
                    font,
                    "Restaurar os controles deste perfil?",
                    new Vector2(panelRect.X + 16, panelRect.Y + 18),
                    Color.White,
                    0f,
                    Vector2.Zero,
                    0.82f,
                    SpriteEffects.None,
                    0f);

                foreach (var btn in BuildResetConfirmButtons())
                    DrawButton(spriteBatch, atlas, font, src, btn.Rect, btn.Label);
            }

            if (!string.IsNullOrEmpty(_statusBanner) && Environment.TickCount64 < _statusBannerExpiresAtMs)
            {
                RectF safe = TouchEngineSystem.CurrentSafeArea;
                Vector2 textSize = font.MeasureString(_statusBanner) * 0.78f;
                int bw = (int)Math.Ceiling(textSize.X) + 24;
                int bh = 32;
                var bannerRect = new Rectangle(
                    (int)(safe.X + (safe.Width - bw) * 0.5f),
                    (int)(safe.Y + 48f),
                    bw,
                    bh);
                spriteBatch.Draw(atlas, bannerRect, src, new Color(24, 34, 58, 240));
                spriteBatch.DrawString(
                    font,
                    _statusBanner,
                    new Vector2(bannerRect.X + 12, bannerRect.Y + 7),
                    Color.White,
                    0f,
                    Vector2.Zero,
                    0.78f,
                    SpriteEffects.None,
                    0f);
            }
        }
        finally
        {
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.SamplerStateForCursor, null, null);
        }
    }

    private static void DrawButton(SpriteBatch sb, Texture2D atlas, DynamicSpriteFont font, Rectangle src, Rectangle rect, string label)
    {
        sb.Draw(atlas, rect, src, new Color(24, 34, 58, 230));
        sb.DrawString(font, label, new Vector2(rect.X + 6, rect.Y + 6), Color.White, 0f, Vector2.Zero, 0.72f, SpriteEffects.None, 0f);
    }
}
