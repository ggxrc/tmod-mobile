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
using tModMobile.Core.Touch;
using tModMobile.Domain.Editor;
using tModMobile.Domain.Hud;
using tModMobile.Domain.Input;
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
            Session.Cancel();
        _paletteOpen = false;
        _dragFingerId = null;
        _draggingControl = false;
    }

    public static void LoadProfiles()
    {
        try
        {
            if (File.Exists(SaveFilePath))
            {
                string json = File.ReadAllText(SaveFilePath);
                Profiles = LayoutProfileStore.DeserializeOrDefault(json);
                return;
            }
        }
        catch (IOException)
        {
        }

        Profiles = LayoutProfileStore.CreateDefaultCollection();
    }

    public static void SaveProfiles()
    {
        try
        {
            string json = LayoutProfileStore.Serialize(Profiles);
            File.WriteAllText(SaveFilePath, json);
        }
        catch (IOException)
        {
        }
    }

    public static void OpenEditor()
    {
        if (!Main.gameMenu && Main.InGameUI?.CurrentState != null)
            Main.InGameUI.SetState(null);

        _paletteOpen = false;
        _dragFingerId = null;
        _draggingControl = false;
        Session.Open(Profiles.ActiveProfile);
    }

    public static void ApplyEditor()
    {
        LayoutProfile? applied = Session.Apply();
        if (applied == null)
            return;

        Profiles.Profiles[Profiles.ActiveIndex] = applied;
        SaveProfiles();
        _paletteOpen = false;
    }

    public static void CancelEditor()
    {
        Session.Cancel();
        _paletteOpen = false;
    }

    public static void CycleActiveProfile()
    {
        Profiles.CycleNext();
        SaveProfiles();
    }

    public static void ProcessTouchEvent(RawTouchEvent evt, PointF pos)
    {
        if (!Session.IsOpen)
            return;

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

        Add("<", 34f, () => { Profiles.ActiveIndex = (Profiles.ActiveIndex - 1 + Profiles.Profiles.Count) % Profiles.Profiles.Count; Session.Open(Profiles.ActiveProfile); });
        Add(Session.WorkingCopy.Name, 110f, () => { });
        Add(">", 34f, () => { Profiles.CycleNext(); Session.Open(Profiles.ActiveProfile); });
        Add("+New", 54f, () => { Profiles.CreateProfile($"Custom {Profiles.Profiles.Count + 1}"); Session.Open(Profiles.ActiveProfile); });
        Add(Session.WorkingCopy.SnapToGrid ? "Snap:ON" : "Snap:OFF", 84f, () => Session.WorkingCopy.SnapToGrid = !Session.WorkingCopy.SnapToGrid);
        Add(Session.WorkingCopy.MoveStickSwipeUpJump ? "SwUp:ON" : "SwUp:OFF", 84f, () => Session.WorkingCopy.MoveStickSwipeUpJump = !Session.WorkingCopy.MoveStickSwipeUpJump);
        Add(Session.WorkingCopy.MoveStickSwipeDownDrop ? "SwDn:ON" : "SwDn:OFF", 84f, () => Session.WorkingCopy.MoveStickSwipeDownDrop = !Session.WorkingCopy.MoveStickSwipeDownDrop);
        Add(_paletteOpen ? "Palette*" : "Palette", 80f, () => _paletteOpen = !_paletteOpen);
        Add("Reset", 62f, () => Session.ResetToDefault());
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
