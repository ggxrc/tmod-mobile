#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.States;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.WorldBuilding;
using tModMobile.Common.Config;
using tModMobile.Core.Assets;
using tModMobile.Core.ModUi;
using tModMobile.Core.Touch;
using tModMobile.Domain.Hud;
using tModMobile.Domain.Input;
using tModMobile.Domain.ModUi;
using tModMobile.Domain.Screens;
using InputMode = tModMobile.Domain.Input.InputMode;

namespace tModMobile.Core.Screens;

public sealed class MobileMainMenuSystem : ModSystem
{
    public static InertialScrollPhysics ScrollPhysics { get; } = new();
    private static readonly MenuTapTracker TapTracker = new();
    private static readonly SettingsReturnState SettingsReturn = new();
    private static readonly SettingsApplyState SettingsApply = new();

    private static long? _dragFingerId;
    private static float _lastDragY;
    private static float _lastDragX;
    private static int _contextToken;
    private static int _focusedIndex = -1;
    private static int _selectedIndex;
    private static string _lastA1Key = string.Empty;
    private static bool _isTransitioning;
    private static bool _inWorldSettingsView;
    private static int _settingsCategoryIndex;
    private static float _settingsCategoryScrollX;
    private static bool _confirmRestoreSettings;

    private readonly record struct TitleEntry(string Label, Action Execute);
    private readonly record struct SettingsRowDef(string Key, string Label, Func<string> GetValueText, Func<bool?> GetToggleState, Action StepOrToggle);
    private readonly record struct SettingsCategoryDef(string Label, IReadOnlyList<SettingsRowDef> Rows);

    public static bool IsActive =>
        !Main.dedServ &&
        Main.gameMenu &&
        ModContent.GetInstance<MobileConfig>()?.Enabled == true &&
        TouchEngineSystem.CurrentMode == InputMode.Touch &&
        HudAtlas.IsLoaded;

    public static bool IsInWorldMenuActive =>
        !Main.dedServ &&
        !Main.gameMenu &&
        Main.ingameOptionsWindow &&
        ModContent.GetInstance<MobileConfig>()?.Enabled == true &&
        TouchEngineSystem.CurrentMode == InputMode.Touch &&
        HudAtlas.IsLoaded;

    public static bool IsTitleSettingsActive =>
        IsActive &&
        Main.menuMode == 11 &&
        Main.MenuUI?.CurrentState == null;

    public static MenuScreenKind CurrentScreenKind
    {
        get
        {
            if (!Main.gameMenu)
                return MenuScreenKind.Unknown;

            UIState? state = Main.MenuUI?.CurrentState;
            if (state is UICharacterSelect)
                return MenuScreenKind.CharacterSelect;
            if (state is UIWorldSelect)
                return MenuScreenKind.WorldSelect;
            if (state is UIWorldLoad || Main.menuMode == 10)
                return MenuScreenKind.WorldLoad;
            if (state is UICharacterCreation || state is UIWorldCreation)
                return MenuScreenKind.Creation;
            if (state != null)
                return MenuScreenKind.OtherUiState;

            return Main.menuMode == 0 ? MenuScreenKind.ClassicTitle : MenuScreenKind.Unknown;
        }
    }

    public static void CancelContext() => ResetContext();

    public static void ResetContext()
    {
        _contextToken++;
        _dragFingerId = null;
        _lastDragY = 0f;
        _lastDragX = 0f;
        _focusedIndex = -1;
        _selectedIndex = 0;
        _isTransitioning = false;
        _confirmRestoreSettings = false;
        if (Main.gameMenu || !Main.ingameOptionsWindow)
            _inWorldSettingsView = false;
        TapTracker.Reset();
        ScrollPhysics.Reset();
        SettingsApply.Reset();

        if (!Main.gameMenu)
            _lastA1Key = string.Empty;
    }

    public static void ReturnToSource()
    {
        SettingsReturnSnapshot restored = SettingsReturn.ReturnToSource();
        _settingsCategoryIndex = restored.CategoryIndex;
        ScrollPhysics.SetPosition(restored.ScrollOffset, 0f, Math.Max(0f, restored.ScrollOffset));
        _confirmRestoreSettings = false;
        _isTransitioning = false;
        TapTracker.Reset();
        SettingsApply.Reset();
        UniversalModUiSystem.SetTextOwner(ImeTextOwnerKind.None, string.Empty, isFocused: false, isSensitive: false, isObscured: false);

        if (restored.Origin == SettingsOriginKind.Pause || !Main.gameMenu)
        {
            _inWorldSettingsView = false;
            Main.ingameOptionsWindow = true;
        }
        else
        {
            Main.menuMode = 0;
            Main.MenuUI?.SetState(null);
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        // Suppress duplicate drawing of Vanilla: Ingame Options ONLY when our in-world mobile Pause/Settings is active.
        for (int i = 0; i < layers.Count; i++)
        {
            if (string.Equals(layers[i].Name, "Vanilla: Ingame Options", StringComparison.Ordinal))
            {
                GameInterfaceLayer original = layers[i];
                layers[i] = new LegacyGameInterfaceLayer(
                    original.Name,
                    () => IsInWorldMenuActive || original.Draw(),
                    original.ScaleType);
                break;
            }
        }

        var layerNames = new List<string>(layers.Count);
        for (int i = 0; i < layers.Count; i++)
            layerNames.Add(layers[i].Name);

        int insertIndex = ModUiLayerPlanner.FindInsertIndex(layerNames, "Vanilla: Mouse Text");
        layers.Insert(insertIndex, new LegacyGameInterfaceLayer(
            "tModMobile: Pause & Settings Menu",
            () =>
            {
                if (!IsInWorldMenuActive)
                    return true;

                Main.spriteBatch.End();
                try
                {
                    Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null);
                    if (_inWorldSettingsView)
                        DrawSettingsContent(Main.spriteBatch);
                    else
                        DrawPauseContent(Main.spriteBatch);
                }
                finally
                {
                    Main.spriteBatch.End();
                    Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.SamplerStateForCursor, null, null);
                }
                return true;
            },
            InterfaceScaleType.None));
    }

    public override void Unload()
    {
        ResetContext();
        _lastA1Key = string.Empty;
    }

    public override void PostUpdateInput()
    {
        if (Main.dedServ)
            return;

        if (!Main.gameMenu)
        {
            if (IsInWorldMenuActive)
            {
                if (_inWorldSettingsView)
                {
                    SettingsPanelLayout settingsLayout = BuildCurrentSettingsLayout(out _, out _);
                    ScrollPhysics.Step(1f / 60f, 0f, settingsLayout.RowsLayout.MaxScroll);
                }
                else
                {
                    RowLayoutResult pauseLayout = BuildCurrentPauseLayout(out _);
                    ScrollPhysics.Step(1f / 60f, 0f, pauseLayout.MaxScroll);
                }
            }
            return;
        }

        RecordA1TransitionIfChanged();

        if (!IsActive)
            return;

        // 06-07-1: Bind known IME owner when native character/world creation opens UIVirtualKeyboard (T-06-14: never log name).
        if (Main.MenuUI?.CurrentState is UIVirtualKeyboard)
            UniversalModUiSystem.SetTextOwner(ImeTextOwnerKind.KnownModField, "menu:virtual_keyboard", isFocused: true, isSensitive: false, isObscured: true);

        if (IsTitleSettingsActive)
        {
            if (SettingsReturn.Origin == SettingsOriginKind.None)
                SettingsReturn.Enter(SettingsOriginKind.Title, _settingsCategoryIndex, ScrollPhysics.Position);
            SettingsPanelLayout settingsLayout = BuildCurrentSettingsLayout(out _, out _);
            ScrollPhysics.Step(1f / 60f, 0f, settingsLayout.RowsLayout.MaxScroll);
            return;
        }

        MenuScreenKind kind = CurrentScreenKind;
        if (kind == MenuScreenKind.ClassicTitle)
        {
            MenuTitleLayout layout = BuildCurrentTitleLayout(out _);
            ScrollPhysics.Step(1f / 60f, 0f, layout.MaxScroll);
        }
        else if (kind == MenuScreenKind.CharacterSelect || kind == MenuScreenKind.WorldSelect)
        {
            SelectPanelLayout layout = BuildCurrentSelectLayout(kind);
            if (layout.MaxScroll > 0f)
                ScrollPhysics.Step(1f / 60f, 0f, layout.MaxScroll);
            else
                ScrollPhysics.Reset();
        }
    }

    public static bool HitTest(PointF pos, out string targetId, out bool isConsumed)
    {
        targetId = string.Empty;
        isConsumed = false;

        if (IsInWorldMenuActive)
        {
            if (_inWorldSettingsView)
                return HitTestSettings(pos, out targetId, out isConsumed);
            return HitTestPause(pos, out targetId, out isConsumed);
        }

        if (!IsActive)
            return false;

        if (IsTitleSettingsActive)
            return HitTestSettings(pos, out targetId, out isConsumed);

        MenuScreenKind kind = CurrentScreenKind;
        if (kind == MenuScreenKind.ClassicTitle)
        {
            MenuTitleLayout layout = BuildCurrentTitleLayout(out _);
            foreach (MenuEntrySlot entry in layout.Entries)
            {
                if (entry.HitRect.Contains(pos.X, pos.Y))
                {
                    targetId = $"menu:title:{entry.Index}";
                    isConsumed = true;
                    return true;
                }
            }

            if (layout.ColumnViewport.Contains(pos.X, pos.Y))
            {
                targetId = "menu:title:scroll";
                isConsumed = true;
                return true;
            }
        }
        else if (kind == MenuScreenKind.CharacterSelect || kind == MenuScreenKind.WorldSelect)
        {
            SelectPanelLayout layout = BuildCurrentSelectLayout(kind);
            if (layout.BackButtonRect.Contains(pos.X, pos.Y))
            {
                targetId = "menu:select:back";
                isConsumed = true;
                return true;
            }

            if (layout.CreateButtonRect.Contains(pos.X, pos.Y))
            {
                targetId = "menu:select:create";
                isConsumed = true;
                return true;
            }

            foreach (SelectPanelItemSlot item in layout.Items)
            {
                if (item.PlayHitRect.Contains(pos.X, pos.Y))
                {
                    targetId = $"menu:select:play:{item.Index}";
                    isConsumed = true;
                    return true;
                }

                if (item.DeleteHitRect.Contains(pos.X, pos.Y))
                {
                    targetId = $"menu:select:delete:{item.Index}";
                    isConsumed = true;
                    return true;
                }

                if (item.HitRect.Contains(pos.X, pos.Y))
                {
                    targetId = $"menu:select:row:{item.Index}";
                    isConsumed = true;
                    return true;
                }
            }

            if (layout.ListViewport.Contains(pos.X, pos.Y))
            {
                targetId = "menu:select:scroll";
                isConsumed = true;
                return true;
            }

            if (layout.PanelRect.Contains(pos.X, pos.Y))
            {
                targetId = "menu:select:panel";
                isConsumed = true;
                return true;
            }
        }
        else if (kind == MenuScreenKind.WorldLoad)
        {
            WorldLoadLayout layout = BuildCurrentWorldLoadLayout(out _);
            if (layout.CancelButtonRect.Contains(pos.X, pos.Y))
            {
                targetId = "menu:worldload:cancel";
                isConsumed = true;
                return true;
            }

            targetId = "menu:worldload:panel";
            isConsumed = true;
            return true;
        }

        return false;
    }

    public static void ProcessTouchEvent(RawTouchEvent evt, PointF pos, string targetId = "")
    {
        if (IsInWorldMenuActive)
        {
            if (_inWorldSettingsView)
                ProcessSettingsTouch(evt, pos, targetId);
            else
                ProcessPauseTouch(evt, pos, targetId);
            return;
        }

        if (!IsActive)
            return;

        if (IsTitleSettingsActive)
        {
            ProcessSettingsTouch(evt, pos, targetId);
            return;
        }

        MenuScreenKind kind = CurrentScreenKind;
        if (kind == MenuScreenKind.WorldLoad)
        {
            switch (evt.Phase)
            {
                case TouchPhase.Down:
                    if (targetId == "menu:worldload:cancel")
                        TapTracker.OnDown(evt.FingerId, targetId, pos.X, pos.Y, _contextToken);
                    break;
                case TouchPhase.Move:
                    float slop = 14f * Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
                    TapTracker.OnMove(evt.FingerId, pos.X, pos.Y, slop);
                    break;
                case TouchPhase.Up:
                    HitTest(pos, out string currentHit, out _);
                    if (TapTracker.OnUp(evt.FingerId, currentHit, _contextToken, out string confirmed) &&
                        confirmed == "menu:worldload:cancel")
                    {
                        SoundEngine.PlaySound(SoundID.MenuClose);
                        if (!InvokeNativeFooterButton(isCreate: false))
                            Main.menuMode = 6;
                    }
                    break;
                case TouchPhase.Cancel:
                    TapTracker.OnCancel(evt.FingerId);
                    break;
            }
            return;
        }

        if (kind != MenuScreenKind.ClassicTitle &&
            kind != MenuScreenKind.CharacterSelect &&
            kind != MenuScreenKind.WorldSelect)
        {
            return;
        }

        float dragSlop = 14f * Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);

        switch (evt.Phase)
        {
            case TouchPhase.Down:
                _dragFingerId = evt.FingerId;
                _lastDragY = pos.Y;
                ScrollPhysics.SetVelocity(0f);
                if (!string.IsNullOrEmpty(targetId) &&
                    targetId != "menu:title:scroll" &&
                    targetId != "menu:select:scroll" &&
                    targetId != "menu:select:panel")
                {
                    TapTracker.OnDown(evt.FingerId, targetId, pos.X, pos.Y, _contextToken);
                }
                break;

            case TouchPhase.Move:
                if (_dragFingerId == evt.FingerId)
                {
                    float dy = pos.Y - _lastDragY;
                    _lastDragY = pos.Y;
                    if (TapTracker.OnMove(evt.FingerId, pos.X, pos.Y, dragSlop) ||
                        targetId == "menu:title:scroll" ||
                        targetId == "menu:select:scroll")
                    {
                        if (kind == MenuScreenKind.ClassicTitle)
                        {
                            MenuTitleLayout layout = BuildCurrentTitleLayout(out _);
                            if (layout.MaxScroll > 0f)
                            {
                                ScrollPhysics.SetPosition(ScrollPhysics.Position - dy, 0f, layout.MaxScroll);
                                ScrollPhysics.SetVelocity(-dy * 24f);
                            }
                        }
                        else
                        {
                            SelectPanelLayout layout = BuildCurrentSelectLayout(kind);
                            if (layout.MaxScroll > 0f && layout.ListViewport.Contains(pos.X, pos.Y))
                            {
                                ScrollPhysics.SetPosition(ScrollPhysics.Position - dy, 0f, layout.MaxScroll);
                                ScrollPhysics.SetVelocity(-dy * 24f);
                            }
                        }
                    }
                }
                break;

            case TouchPhase.Up:
                if (_dragFingerId == evt.FingerId)
                    _dragFingerId = null;

                HitTest(pos, out string currentHit, out _);
                if (TapTracker.OnUp(evt.FingerId, currentHit, _contextToken, out string confirmedId) && !_isTransitioning)
                {
                    if (kind == MenuScreenKind.ClassicTitle)
                        ExecuteTitleAction(confirmedId);
                    else
                        ExecuteSelectAction(kind, confirmedId);
                }
                break;

            case TouchPhase.Cancel:
                if (_dragFingerId == evt.FingerId)
                    _dragFingerId = null;
                TapTracker.OnCancel(evt.FingerId);
                break;
        }
    }

    public static void DrawMenuContent(SpriteBatch spriteBatch)
    {
        if (!IsActive)
            return;

        RecordA1TransitionIfChanged();

        if (HudAtlas.Texture is not { } atlas || FontAssets.MouseText?.Value is not { } font)
            return;

        if (IsTitleSettingsActive)
        {
            DrawSettingsContent(spriteBatch);
            return;
        }

        MenuScreenKind kind = CurrentScreenKind;
        if (kind == MenuScreenKind.ClassicTitle)
            DrawClassicTitle(spriteBatch, atlas, font);
        else if (kind == MenuScreenKind.CharacterSelect || kind == MenuScreenKind.WorldSelect)
            DrawSelectPanel(spriteBatch, atlas, font, kind);
        else if (kind == MenuScreenKind.WorldLoad)
            DrawWorldLoad(spriteBatch, atlas, font);
    }

    public static void DrawPauseContent(SpriteBatch spriteBatch)
    {
        if (!IsInWorldMenuActive || HudAtlas.Texture is not { } atlas || FontAssets.MouseText?.Value is not { } font)
            return;

        RowLayoutResult layout = BuildCurrentPauseLayout(out IReadOnlyList<PauseMenuEntry> entries);
        float s = TouchEngineSystem.CurrentResponsiveScale;
        Rectangle whiteSrc = new(HudAtlasMap.WhitePixel.X, HudAtlasMap.WhitePixel.Y, HudAtlasMap.WhitePixel.Width, HudAtlasMap.WhitePixel.Height);

        int sw = Math.Max(1, Main.screenWidth);
        int sh = Math.Max(1, Main.screenHeight);
        spriteBatch.Draw(atlas, new Rectangle(0, 0, sw, sh), whiteSrc, new Color(10, 13, 18) * 0.64f);

        float panelW = MathF.Min(640f * s, TouchEngineSystem.CurrentSafeArea.Width);
        float panelH = MathF.Min(720f * s, TouchEngineSystem.CurrentSafeArea.Height);
        float panelX = TouchEngineSystem.CurrentSafeArea.X + (TouchEngineSystem.CurrentSafeArea.Width - panelW) * 0.5f;
        float panelY = TouchEngineSystem.CurrentSafeArea.Y + (TouchEngineSystem.CurrentSafeArea.Height - panelH) * 0.5f;
        var panelRect = new Rectangle((int)panelX, (int)panelY, (int)panelW, (int)panelH);
        spriteBatch.Draw(atlas, panelRect, whiteSrc, new Color(29, 37, 68) * 0.94f);
        HudAtlas.DrawPanel(spriteBatch, panelRect, new Color(215, 225, 240), borderScale: s);

        float textScale = MobileMenuLayout.ComputeMenuTextScale(sh) * 0.80f;
        DrawCenteredLabel(spriteBatch, font, "Pausa", ToRect(layout.HeaderRect), new Color(242, 246, 252), textScale, outline: true);

        string activeId = TapTracker.ActiveId;
        for (int i = 0; i < entries.Count && i < layout.Rows.Count; i++)
        {
            PauseMenuEntry entry = entries[i];
            RectF clipped = MobileMenuLayout.ClipToViewport(layout.Rows[i], layout.BodyViewport);
            if (clipped.Width <= 0f || clipped.Height < 14f)
                continue;

            Rectangle rowRect = ToRect(clipped);
            string rowId = $"menu:pause:{entry.Id}";
            bool isPressed = activeId == rowId;
            Color bg = !entry.IsEnabled
                ? new Color(29, 37, 68) * 0.54f
                : (isPressed ? new Color(76, 97, 162) * 0.92f : new Color(50, 66, 122) * 0.80f);
            Color border = isPressed ? new Color(245, 197, 66) : new Color(215, 225, 240) * (entry.IsEnabled ? 0.85f : 0.45f);
            spriteBatch.Draw(atlas, rowRect, whiteSrc, bg);
            HudAtlas.DrawPanel(spriteBatch, rowRect, border, borderScale: s);

            AtlasRect? icon = entry.Id switch
            {
                "resume" => HudAtlasMap.GlyphChevron,
                "controls" => HudAtlasMap.ActionEdit,
                "settings" => HudAtlasMap.Pause,
                "achievements" => HudAtlasMap.Star,
                "bestiary" => HudAtlasMap.TabBestiary,
                "save_exit" => HudAtlasMap.GlyphMapClose,
                _ => null
            };

            int textX = rowRect.X + 14;
            if (icon.HasValue && rowRect.Height >= 28)
            {
                int iconSize = Math.Min(rowRect.Height - 12, (int)(28 * s));
                var iconRect = new Rectangle(rowRect.X + 12, rowRect.Y + (rowRect.Height - iconSize) / 2, iconSize, iconSize);
                var iconSrc = new Rectangle(icon.Value.X, icon.Value.Y, icon.Value.Width, icon.Value.Height);
                spriteBatch.Draw(atlas, iconRect, iconSrc, entry.IsEnabled ? new Color(245, 197, 66) : Color.Gray);
                textX = iconRect.Right + 10;
            }

            var labelRect = new Rectangle(textX, rowRect.Y, Math.Max(16, rowRect.Right - textX - 10), rowRect.Height);
            Color labelColor = !entry.IsEnabled
                ? Color.Gray
                : (isPressed ? new Color(255, 224, 125) : new Color(242, 246, 252));
            DrawCenteredLabel(spriteBatch, font, entry.Label, labelRect, labelColor, textScale * 0.85f, outline: true);
        }
    }

    public static void DrawSettingsContent(SpriteBatch spriteBatch)
    {
        if (HudAtlas.Texture is not { } atlas || FontAssets.MouseText?.Value is not { } font)
            return;

        SettingsPanelLayout layout = BuildCurrentSettingsLayout(out IReadOnlyList<SettingsCategoryDef> categories, out int catIndex);
        float s = TouchEngineSystem.CurrentResponsiveScale;
        Rectangle whiteSrc = new(HudAtlasMap.WhitePixel.X, HudAtlasMap.WhitePixel.Y, HudAtlasMap.WhitePixel.Width, HudAtlasMap.WhitePixel.Height);

        int sw = Math.Max(1, Main.screenWidth);
        int sh = Math.Max(1, Main.screenHeight);
        spriteBatch.Draw(atlas, new Rectangle(0, 0, sw, sh), whiteSrc, new Color(10, 13, 18) * 0.64f);

        Rectangle panelRect = ToRect(layout.PanelRect);
        spriteBatch.Draw(atlas, panelRect, whiteSrc, new Color(29, 37, 68) * 0.94f);
        HudAtlas.DrawPanel(spriteBatch, panelRect, new Color(215, 225, 240), borderScale: s);

        float textScale = MobileMenuLayout.ComputeMenuTextScale(sh) * 0.72f;
        string headerTitle = categories.Count > 0 ? $"Configurações — {categories[catIndex].Label}" : "Configurações";
        DrawCenteredLabel(spriteBatch, font, headerTitle, ToRect(layout.HeaderRect), new Color(242, 246, 252), textScale, outline: true);

        string activeId = TapTracker.ActiveId;
        Rectangle stripRect = ToRect(layout.CategoryStripRect);
        spriteBatch.Draw(atlas, stripRect, whiteSrc, new Color(18, 22, 30) * 0.55f);

        for (int i = 0; i < categories.Count && i < layout.CategoryTabs.Count; i++)
        {
            RectF clippedTab = MobileMenuLayout.ClipToViewport(layout.CategoryTabs[i], layout.CategoryStripRect);
            if (clippedTab.Width < 12f || clippedTab.Height < 12f)
                continue;

            Rectangle tabRect = ToRect(clippedTab);
            bool selected = i == catIndex;
            bool pressed = activeId == $"menu:settings:cat:{i}";
            Color tabBg = selected ? new Color(76, 97, 162) * 0.92f : (pressed ? new Color(62, 80, 140) * 0.85f : new Color(50, 66, 122) * 0.72f);
            Color tabBorder = selected ? new Color(245, 197, 66) : new Color(215, 225, 240) * 0.80f;
            spriteBatch.Draw(atlas, tabRect, whiteSrc, tabBg);
            HudAtlas.DrawPanel(spriteBatch, tabRect, tabBorder, borderScale: s * 0.85f);
            DrawCenteredLabel(spriteBatch, font, categories[i].Label, tabRect, selected ? new Color(255, 224, 125) : new Color(242, 246, 252), textScale * 0.72f, outline: true);
        }

        IReadOnlyList<SettingsRowDef> rows = categories.Count > 0 ? categories[catIndex].Rows : Array.Empty<SettingsRowDef>();
        for (int i = 0; i < rows.Count && i < layout.RowsLayout.Rows.Count; i++)
        {
            RectF clippedRow = MobileMenuLayout.ClipToViewport(layout.RowsLayout.Rows[i], layout.RowsLayout.BodyViewport);
            if (clippedRow.Width <= 0f || clippedRow.Height < 16f)
                continue;

            Rectangle rowRect = ToRect(clippedRow);
            bool pressed = activeId == $"menu:settings:row:{i}";
            spriteBatch.Draw(atlas, rowRect, whiteSrc, (pressed ? new Color(76, 97, 162) : new Color(50, 66, 122)) * 0.78f);
            HudAtlas.DrawPanel(spriteBatch, rowRect, pressed ? new Color(245, 197, 66) : new Color(215, 225, 240) * 0.8f, borderScale: s * 0.85f);

            int valW = Math.Clamp((int)(rowRect.Width * 0.34f), 96, 240);
            var labelRect = new Rectangle(rowRect.X + 12, rowRect.Y, Math.Max(32, rowRect.Width - valW - 24), rowRect.Height);
            var valueRect = new Rectangle(rowRect.Right - valW - 10, rowRect.Y + 6, valW, Math.Max(20, rowRect.Height - 12));

            DrawCenteredLabel(spriteBatch, font, rows[i].Label, labelRect, new Color(242, 246, 252), textScale * 0.75f, outline: true);

            bool? toggle = rows[i].GetToggleState();
            if (toggle.HasValue)
            {
                Color toggleBg = toggle.Value ? new Color(40, 117, 62) : new Color(145, 50, 67);
                spriteBatch.Draw(atlas, valueRect, whiteSrc, toggleBg * 0.92f);
                HudAtlas.DrawPanel(spriteBatch, valueRect, new Color(215, 225, 240), borderScale: s * 0.75f);
                DrawCenteredLabel(spriteBatch, font, toggle.Value ? "Ligado" : "Desligado", valueRect, new Color(242, 246, 252), textScale * 0.72f, outline: true);
            }
            else
            {
                spriteBatch.Draw(atlas, valueRect, whiteSrc, new Color(29, 37, 68) * 0.9f);
                HudAtlas.DrawPanel(spriteBatch, valueRect, new Color(215, 225, 240), borderScale: s * 0.75f);
                DrawCenteredLabel(spriteBatch, font, rows[i].GetValueText(), valueRect, new Color(255, 224, 125), textScale * 0.72f, outline: true);
            }
        }

        if (SettingsApply.HasError)
        {
            var errRect = new Rectangle(panelRect.X + 20, ToRect(layout.BackButtonRect).Y - (int)(30 * s), panelRect.Width - 40, (int)(26 * s));
            DrawCenteredLabel(spriteBatch, font, SettingsApply.ErrorMessage, errRect, new Color(255, 130, 140), textScale * 0.65f, outline: true);
        }

        DrawFooterButton(spriteBatch, atlas, font, whiteSrc, ToRect(layout.BackButtonRect), "Voltar", activeId == "menu:settings:back", textScale * 0.75f, s);
        string restoreLabel = _confirmRestoreSettings ? "Confirmar restauração?" : "Restaurar";
        DrawFooterButton(spriteBatch, atlas, font, whiteSrc, ToRect(layout.RestoreButtonRect), restoreLabel, activeId == "menu:settings:restore", textScale * 0.72f, s);
    }

    private static bool HitTestPause(PointF pos, out string targetId, out bool isConsumed)
    {
        targetId = string.Empty;
        isConsumed = false;
        RowLayoutResult layout = BuildCurrentPauseLayout(out IReadOnlyList<PauseMenuEntry> entries);

        for (int i = 0; i < entries.Count && i < layout.Rows.Count; i++)
        {
            RectF clipped = MobileMenuLayout.ClipToViewport(layout.Rows[i], layout.BodyViewport);
            if (clipped.Contains(pos.X, pos.Y))
            {
                targetId = $"menu:pause:{entries[i].Id}";
                isConsumed = true;
                return true;
            }
        }

        if (layout.BodyViewport.Contains(pos.X, pos.Y))
        {
            targetId = "menu:pause:scroll";
            isConsumed = true;
            return true;
        }

        targetId = "menu:pause:backdrop";
        isConsumed = true;
        return true;
    }

    private static bool HitTestSettings(PointF pos, out string targetId, out bool isConsumed)
    {
        targetId = string.Empty;
        isConsumed = false;
        SettingsPanelLayout layout = BuildCurrentSettingsLayout(out IReadOnlyList<SettingsCategoryDef> categories, out int catIndex);

        if (layout.BackButtonRect.Contains(pos.X, pos.Y))
        {
            targetId = "menu:settings:back";
            isConsumed = true;
            return true;
        }

        if (layout.RestoreButtonRect.Contains(pos.X, pos.Y))
        {
            targetId = "menu:settings:restore";
            isConsumed = true;
            return true;
        }

        for (int i = 0; i < categories.Count && i < layout.CategoryTabs.Count; i++)
        {
            RectF clippedTab = MobileMenuLayout.ClipToViewport(layout.CategoryTabs[i], layout.CategoryStripRect);
            if (clippedTab.Contains(pos.X, pos.Y))
            {
                targetId = $"menu:settings:cat:{i}";
                isConsumed = true;
                return true;
            }
        }

        if (layout.CategoryStripRect.Contains(pos.X, pos.Y))
        {
            targetId = "menu:settings:catscroll";
            isConsumed = true;
            return true;
        }

        IReadOnlyList<SettingsRowDef> rows = categories.Count > 0 ? categories[catIndex].Rows : Array.Empty<SettingsRowDef>();
        for (int i = 0; i < rows.Count && i < layout.RowsLayout.Rows.Count; i++)
        {
            RectF clippedRow = MobileMenuLayout.ClipToViewport(layout.RowsLayout.Rows[i], layout.RowsLayout.BodyViewport);
            if (clippedRow.Contains(pos.X, pos.Y))
            {
                targetId = $"menu:settings:row:{i}";
                isConsumed = true;
                return true;
            }
        }

        if (layout.RowsLayout.BodyViewport.Contains(pos.X, pos.Y))
        {
            targetId = "menu:settings:scroll";
            isConsumed = true;
            return true;
        }

        if (layout.PanelRect.Contains(pos.X, pos.Y))
        {
            targetId = "menu:settings:panel";
            isConsumed = true;
            return true;
        }

        targetId = "menu:settings:backdrop";
        isConsumed = true;
        return true;
    }

    private static void ProcessPauseTouch(RawTouchEvent evt, PointF pos, string targetId)
    {
        float dragSlop = 14f * Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        switch (evt.Phase)
        {
            case TouchPhase.Down:
                _dragFingerId = evt.FingerId;
                _lastDragY = pos.Y;
                ScrollPhysics.SetVelocity(0f);
                if (targetId.StartsWith("menu:pause:", StringComparison.Ordinal) &&
                    targetId != "menu:pause:scroll" &&
                    targetId != "menu:pause:backdrop")
                {
                    TapTracker.OnDown(evt.FingerId, targetId, pos.X, pos.Y, _contextToken);
                }
                break;

            case TouchPhase.Move:
                if (_dragFingerId == evt.FingerId)
                {
                    float dy = pos.Y - _lastDragY;
                    _lastDragY = pos.Y;
                    if (TapTracker.OnMove(evt.FingerId, pos.X, pos.Y, dragSlop) || targetId == "menu:pause:scroll")
                    {
                        RowLayoutResult layout = BuildCurrentPauseLayout(out _);
                        if (layout.MaxScroll > 0f)
                        {
                            ScrollPhysics.SetPosition(ScrollPhysics.Position - dy, 0f, layout.MaxScroll);
                            ScrollPhysics.SetVelocity(-dy * 24f);
                        }
                    }
                }
                break;

            case TouchPhase.Up:
                if (_dragFingerId == evt.FingerId)
                    _dragFingerId = null;

                HitTestPause(pos, out string currentHit, out _);
                if (TapTracker.OnUp(evt.FingerId, currentHit, _contextToken, out string confirmed))
                    ExecutePauseAction(confirmed);
                break;

            case TouchPhase.Cancel:
                if (_dragFingerId == evt.FingerId)
                    _dragFingerId = null;
                TapTracker.OnCancel(evt.FingerId);
                break;
        }
    }

    private static void ProcessSettingsTouch(RawTouchEvent evt, PointF pos, string targetId)
    {
        float dragSlop = 14f * Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        switch (evt.Phase)
        {
            case TouchPhase.Down:
                _dragFingerId = evt.FingerId;
                _lastDragY = pos.Y;
                _lastDragX = pos.X;
                ScrollPhysics.SetVelocity(0f);
                if (targetId.StartsWith("menu:settings:", StringComparison.Ordinal) &&
                    targetId != "menu:settings:scroll" &&
                    targetId != "menu:settings:catscroll" &&
                    targetId != "menu:settings:panel" &&
                    targetId != "menu:settings:backdrop")
                {
                    TapTracker.OnDown(evt.FingerId, targetId, pos.X, pos.Y, _contextToken);
                }
                break;

            case TouchPhase.Move:
                if (_dragFingerId == evt.FingerId)
                {
                    float dx = pos.X - _lastDragX;
                    float dy = pos.Y - _lastDragY;
                    _lastDragX = pos.X;
                    _lastDragY = pos.Y;
                    if (TapTracker.OnMove(evt.FingerId, pos.X, pos.Y, dragSlop) ||
                        targetId == "menu:settings:scroll" ||
                        targetId == "menu:settings:catscroll")
                    {
                        SettingsPanelLayout layout = BuildCurrentSettingsLayout(out _, out _);
                        if (layout.CategoryStripRect.Contains(pos.X, pos.Y) && layout.MaxCategoryScrollX > 0f)
                        {
                            _settingsCategoryScrollX = Math.Clamp(_settingsCategoryScrollX - dx, 0f, layout.MaxCategoryScrollX);
                        }
                        else if (layout.RowsLayout.MaxScroll > 0f && layout.RowsLayout.BodyViewport.Contains(pos.X, pos.Y))
                        {
                            ScrollPhysics.SetPosition(ScrollPhysics.Position - dy, 0f, layout.RowsLayout.MaxScroll);
                            ScrollPhysics.SetVelocity(-dy * 24f);
                        }
                    }
                }
                break;

            case TouchPhase.Up:
                if (_dragFingerId == evt.FingerId)
                    _dragFingerId = null;

                HitTestSettings(pos, out string currentHit, out _);
                if (TapTracker.OnUp(evt.FingerId, currentHit, _contextToken, out string confirmed))
                    ExecuteSettingsAction(confirmed);
                break;

            case TouchPhase.Cancel:
                if (_dragFingerId == evt.FingerId)
                    _dragFingerId = null;
                TapTracker.OnCancel(evt.FingerId);
                break;
        }
    }

    private static void ExecutePauseAction(string confirmedId)
    {
        switch (confirmedId)
        {
            case "menu:pause:resume":
                Main.ingameOptionsWindow = false;
                SoundEngine.PlaySound(SoundID.MenuClose);
                break;

            case "menu:pause:controls":
                Main.ingameOptionsWindow = false;
                OpenModConfigScreen();
                break;

            case "menu:pause:settings":
                SettingsReturn.Enter(SettingsOriginKind.Pause, _settingsCategoryIndex, ScrollPhysics.Position);
                _inWorldSettingsView = true;
                ScrollPhysics.Reset();
                SoundEngine.PlaySound(SoundID.MenuOpen);
                break;

            case "menu:pause:achievements":
                Main.ingameOptionsWindow = false;
                IngameFancyUI.OpenUIState(Main.AchievementsMenu);
                SoundEngine.PlaySound(SoundID.MenuOpen);
                break;

            case "menu:pause:bestiary":
                Main.ingameOptionsWindow = false;
                IngameFancyUI.OpenUIState(Main.BestiaryUI);
                SoundEngine.PlaySound(SoundID.MenuOpen);
                break;

            case "menu:pause:save_exit":
                ExecuteSaveAndExit();
                break;
        }
    }

    private static void ExecuteSettingsAction(string confirmedId)
    {
        if (confirmedId == "menu:settings:back")
        {
            SoundEngine.PlaySound(SoundID.MenuClose);
            ReturnToSource();
            return;
        }

        if (confirmedId == "menu:settings:restore")
        {
            if (!_confirmRestoreSettings)
            {
                _confirmRestoreSettings = true;
                SoundEngine.PlaySound(SoundID.MenuTick);
                return;
            }

            _confirmRestoreSettings = false;
            SettingsApply.BeginPending("restore");
            try
            {
                Main.autoSave = true;
                Main.autoPause = false;
                Main.showItemText = true;
                Main.mapEnabled = true;
                Main.soundVolume = 1f;
                Main.musicVolume = 1f;
                Main.ambientVolume = 1f;
                Main.SaveSettings();
                SettingsApply.MarkSucceeded();
                SoundEngine.PlaySound(SoundID.MenuTick);
            }
            catch (Exception ex)
            {
                SettingsApply.MarkFailed(ex.Message);
            }
            return;
        }

        _confirmRestoreSettings = false;

        if (confirmedId.StartsWith("menu:settings:cat:", StringComparison.Ordinal) &&
            int.TryParse(confirmedId.AsSpan("menu:settings:cat:".Length), out int catIdx))
        {
            IReadOnlyList<SettingsCategoryDef> categories = GetSettingsCategories();
            if (catIdx >= 0 && catIdx < categories.Count)
            {
                _settingsCategoryIndex = catIdx;
                ScrollPhysics.Reset();
                SettingsReturn.UpdatePosition(catIdx, 0f);
                SoundEngine.PlaySound(SoundID.MenuTick);
            }
            return;
        }

        if (confirmedId.StartsWith("menu:settings:row:", StringComparison.Ordinal) &&
            int.TryParse(confirmedId.AsSpan("menu:settings:row:".Length), out int rowIdx))
        {
            IReadOnlyList<SettingsCategoryDef> categories = GetSettingsCategories();
            if (categories.Count == 0)
                return;
            int cIdx = Math.Clamp(_settingsCategoryIndex, 0, categories.Count - 1);
            IReadOnlyList<SettingsRowDef> rows = categories[cIdx].Rows;
            if (rowIdx >= 0 && rowIdx < rows.Count)
            {
                SettingsRowDef row = rows[rowIdx];
                SettingsApply.BeginPending(row.Key);
                try
                {
                    row.StepOrToggle();
                    Main.SaveSettings();
                    SettingsApply.MarkSucceeded();
                    SoundEngine.PlaySound(SoundID.MenuTick);
                }
                catch (Exception ex)
                {
                    SettingsApply.MarkFailed(ex.Message);
                }
            }
        }
    }

    private static void OpenModConfigScreen()
    {
        try
        {
            if (ModLoader.TryGetMod("tModMobile", out Mod mod))
            {
                MobileConfig config = ModContent.GetInstance<MobileConfig>();
                Type? ifaceType = typeof(ModLoader).Assembly.GetType("Terraria.ModLoader.UI.Interface");
                FieldInfo? modConfigField = ifaceType?.GetField("modConfig", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (modConfigField?.GetValue(null) is UIState uiState)
                {
                    MethodInfo? setMod = uiState.GetType().GetMethod("SetMod", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (setMod != null)
                    {
                        setMod.Invoke(uiState, new object[] { mod, config });
                        Main.InGameUI.SetState(uiState);
                        SoundEngine.PlaySound(SoundID.MenuOpen);
                        return;
                    }
                }

                FieldInfo? modConfigListField = ifaceType?.GetField("modConfigList", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (modConfigListField?.GetValue(null) is UIState listState)
                {
                    Main.InGameUI.SetState(listState);
                    SoundEngine.PlaySound(SoundID.MenuOpen);
                    return;
                }
            }
        }
        catch (Exception)
        {
        }

        Main.ingameOptionsWindow = true;
    }

    private static void ExecuteSaveAndExit()
    {
        Main.ingameOptionsWindow = false;
        ResetContext();
        SoundEngine.PlaySound(SoundID.MenuClose);
        if (Main.netMode != NetmodeID.SinglePlayer)
        {
            Netplay.Disconnect = true;
            Main.menuMode = 0;
        }
        else
        {
            WorldGen.SaveAndQuit();
        }
    }

    private static RowLayoutResult BuildCurrentPauseLayout(out IReadOnlyList<PauseMenuEntry> entries)
    {
        entries = PauseMenuPlanner.BuildEntries(
            isMultiplayer: Main.netMode != NetmodeID.SinglePlayer,
            achievementsAvailable: Main.AchievementsMenu != null,
            bestiaryAvailable: Main.BestiaryUI != null);
        return PauseMenuPlanner.ComputeLayout(
            TouchEngineSystem.CurrentSafeArea,
            TouchEngineSystem.CurrentResponsiveScale,
            entries.Count,
            ScrollPhysics.Position);
    }

    private static SettingsPanelLayout BuildCurrentSettingsLayout(
        out IReadOnlyList<SettingsCategoryDef> categories,
        out int catIndex)
    {
        categories = GetSettingsCategories();
        catIndex = categories.Count > 0 ? Math.Clamp(_settingsCategoryIndex, 0, categories.Count - 1) : 0;
        int rowCount = categories.Count > 0 ? categories[catIndex].Rows.Count : 0;
        return SettingsLayoutPlanner.ComputeLayout(
            TouchEngineSystem.CurrentSafeArea,
            TouchEngineSystem.CurrentResponsiveScale,
            categories.Count,
            catIndex,
            _settingsCategoryScrollX,
            rowCount,
            ScrollPhysics.Position);
    }

    private static IReadOnlyList<SettingsCategoryDef> GetSettingsCategories()
    {
        MobileConfig cfg = ModContent.GetInstance<MobileConfig>();
        return new SettingsCategoryDef[]
        {
            new("Geral", new SettingsRowDef[]
            {
                new("autosave", "Salvamento automático", () => Main.autoSave ? "Ligado" : "Desligado", () => Main.autoSave, () => Main.autoSave = !Main.autoSave),
                new("autopause", "Pausa automática", () => Main.autoPause ? "Ligado" : "Desligado", () => Main.autoPause, () => Main.autoPause = !Main.autoPause),
                new("itemtext", "Texto de itens", () => Main.showItemText ? "Ligado" : "Desligado", () => Main.showItemText, () => Main.showItemText = !Main.showItemText)
            }),
            new("Áudio", new SettingsRowDef[]
            {
                new("vol_sfx", "Efeitos sonoros", () => $"{MathF.Round(Main.soundVolume * 100f):0}%", () => null, () => Main.soundVolume = Main.soundVolume >= 0.99f ? 0f : MathF.Round(Math.Clamp(Main.soundVolume + 0.1f, 0f, 1f), 1)),
                new("vol_music", "Música", () => $"{MathF.Round(Main.musicVolume * 100f):0}%", () => null, () => Main.musicVolume = Main.musicVolume >= 0.99f ? 0f : MathF.Round(Math.Clamp(Main.musicVolume + 0.1f, 0f, 1f), 1)),
                new("vol_amb", "Ambiente", () => $"{MathF.Round(Main.ambientVolume * 100f):0}%", () => null, () => Main.ambientVolume = Main.ambientVolume >= 0.99f ? 0f : MathF.Round(Math.Clamp(Main.ambientVolume + 0.1f, 0f, 1f), 1))
            }),
            new("Controles", new SettingsRowDef[]
            {
                new("autoswing", "Uso automático", () => cfg.AutoSwingEnabled ? "Ligado" : "Desligado", () => cfg.AutoSwingEnabled, () => cfg.AutoSwingEnabled = !cfg.AutoSwingEnabled),
                new("zoom_btns", "Botões de zoom", () => cfg.ShowZoomButtons ? "Ligado" : "Desligado", () => cfg.ShowZoomButtons, () => cfg.ShowZoomButtons = !cfg.ShowZoomButtons)
            }),
            new("Mapa", new SettingsRowDef[]
            {
                new("map_enabled", "Minimapa e mapa", () => Main.mapEnabled ? "Ligado" : "Desligado", () => Main.mapEnabled, () => Main.mapEnabled = !Main.mapEnabled)
            }),
            new("Vídeo", new SettingsRowDef[]
            {
                new("gfx_qual", "Qualidade gráfica", () => Main.gfxQuality >= 0.75f ? "Alta" : (Main.gfxQuality >= 0.4f ? "Média" : "Baixa"), () => null, () => Main.gfxQuality = Main.gfxQuality >= 0.75f ? 0.25f : (Main.gfxQuality >= 0.4f ? 1f : 0.5f))
            }),
            new("Interface", new SettingsRowDef[]
            {
                new("armor_rev", "Inverter bônus de armadura", () => Main.ReversedUpDownArmorSetBonuses ? "Ligado" : "Desligado", () => Main.ReversedUpDownArmorSetBonuses, () => Main.ReversedUpDownArmorSetBonuses = !Main.ReversedUpDownArmorSetBonuses)
            }),
            new("Cursor", new SettingsRowDef[]
            {
                new("opacity", "Opacidade dos controles", () => $"{MathF.Round(cfg.ControlsOpacity * 100f):0}%", () => null, () => cfg.ControlsOpacity = cfg.ControlsOpacity >= 0.99f ? 0.25f : MathF.Round(Math.Clamp(cfg.ControlsOpacity + 0.15f, 0.2f, 1f), 2))
            }),
            new("Efeitos", new SettingsRowDef[]
            {
                new("itemtext2", "Nomes flutuantes", () => Main.showItemText ? "Ligado" : "Desligado", () => Main.showItemText, () => Main.showItemText = !Main.showItemText)
            }),
            new("Avançado", new SettingsRowDef[]
            {
                new("diag", "Sobreposição diagnóstica", () => cfg.ShowDiagnosticOverlay ? "Ligado" : "Desligado", () => cfg.ShowDiagnosticOverlay, () => cfg.ShowDiagnosticOverlay = !cfg.ShowDiagnosticOverlay)
            }),
            new("Acessibilidade", new SettingsRowDef[]
            {
                new("scale", "Escala dos controles", () => $"{cfg.ControlsScale:0.00}×", () => null, () => cfg.ControlsScale = cfg.ControlsScale >= 1.70f ? 0.75f : MathF.Round(Math.Clamp(cfg.ControlsScale + 0.15f, 0.75f, 1.75f), 2))
            })
        };
    }

    private static void DrawWorldLoad(SpriteBatch spriteBatch, Texture2D atlas, DynamicSpriteFont font)
    {
        WorldLoadLayout layout = BuildCurrentWorldLoadLayout(out WorldLoadSnapshot snapshot);
        float s = TouchEngineSystem.CurrentResponsiveScale;

        Rectangle whiteSrc = new(
            HudAtlasMap.WhitePixel.X,
            HudAtlasMap.WhitePixel.Y,
            HudAtlasMap.WhitePixel.Width,
            HudAtlasMap.WhitePixel.Height);

        int sw = Math.Max(1, Main.screenWidth);
        int sh = Math.Max(1, Main.screenHeight);
        spriteBatch.Draw(atlas, new Rectangle(0, 0, sw, sh), whiteSrc, new Color(10, 13, 18) * 0.64f);

        Rectangle panelRect = ToRect(layout.PanelRect);
        spriteBatch.Draw(atlas, panelRect, whiteSrc, new Color(29, 37, 68) * 0.94f);
        HudAtlas.DrawPanel(spriteBatch, panelRect, new Color(215, 225, 240), borderScale: s);

        string stageText = string.IsNullOrWhiteSpace(snapshot.StageMessage)
            ? (snapshot.IsGenerating ? "Gerando mundo…" : "Carregando mundo…")
            : snapshot.StageMessage;
        DrawCenteredLabel(spriteBatch, font, stageText, ToRect(layout.StageTextRect), new Color(242, 246, 252), layout.TextScale, outline: true);

        if (layout.OverallBarRect.HasValue && snapshot.OverallProgress.HasValue)
            DrawProgressBar(spriteBatch, atlas, whiteSrc, ToRect(layout.OverallBarRect.Value), snapshot.OverallProgress.Value, new Color(74, 144, 226), s);

        if (layout.StageBarRect.HasValue && snapshot.StageProgress.HasValue)
            DrawProgressBar(spriteBatch, atlas, whiteSrc, ToRect(layout.StageBarRect.Value), snapshot.StageProgress.Value, new Color(245, 197, 66), s);

        if (layout.TipTextRect.HasValue && !string.IsNullOrWhiteSpace(snapshot.TipText))
            DrawCenteredLabel(spriteBatch, font, snapshot.TipText, ToRect(layout.TipTextRect.Value), new Color(215, 225, 240), layout.ButtonTextScale * 0.85f, outline: false);

        string cancelLabel = SafeMenuText(51, "Cancelar");
        bool isPressed = TapTracker.ActiveId == "menu:worldload:cancel";
        DrawFooterButton(spriteBatch, atlas, font, whiteSrc, ToRect(layout.CancelButtonRect), cancelLabel, isPressed, layout.ButtonTextScale, s);
    }

    private static void DrawProgressBar(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        Rectangle whiteSrc,
        Rectangle barRect,
        float progress,
        Color fillColor,
        float s)
    {
        if (barRect.Width <= 4 || barRect.Height <= 4)
            return;

        spriteBatch.Draw(atlas, barRect, whiteSrc, new Color(18, 22, 30) * 0.90f);
        int fillW = (int)MathF.Round((barRect.Width - 4) * Math.Clamp(progress, 0f, 1f));
        if (fillW > 0)
            spriteBatch.Draw(atlas, new Rectangle(barRect.X + 2, barRect.Y + 2, fillW, Math.Max(1, barRect.Height - 4)), whiteSrc, fillColor);

        HudAtlas.DrawPanel(spriteBatch, barRect, new Color(215, 225, 240), borderScale: s * 0.8f);
    }

    private static WorldLoadLayout BuildCurrentWorldLoadLayout(out WorldLoadSnapshot snapshot)
    {
        snapshot = CaptureWorldLoadSnapshot();
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float h = Main.screenHeight > 0 ? Main.screenHeight : 1080f;
        float s = TouchEngineSystem.CurrentResponsiveScale;
        return MobileMenuLayout.ComputeWorldLoadLayout(safe, h, s, in snapshot);
    }

    private static WorldLoadSnapshot CaptureWorldLoadSnapshot()
    {
        bool generating = WorldGen.generatingWorld;
        GenerationProgress? prog = generating ? WorldGenerator.CurrentGenerationProgress : null;
        string status = Main.statusText ?? string.Empty;
        string stageMsg = (prog != null && !string.IsNullOrWhiteSpace(prog.Message)) ? prog.Message : status;

        float? overall = prog != null && double.IsFinite(prog.TotalProgress)
            ? (float)Math.Clamp(prog.TotalProgress, 0.0, 1.0)
            : null;
        float? stage = prog != null && double.IsFinite(prog.Value)
            ? (float)Math.Clamp(prog.Value, 0.0, 1.0)
            : null;

        bool hasError = !generating && !string.IsNullOrWhiteSpace(status) &&
            (status.Contains("failed", StringComparison.OrdinalIgnoreCase) ||
             status.Contains("error", StringComparison.OrdinalIgnoreCase) ||
             status.Contains("falha", StringComparison.OrdinalIgnoreCase) ||
             status.Contains("erro", StringComparison.OrdinalIgnoreCase));

        return new WorldLoadSnapshot(generating, stageMsg, overall, stage, string.Empty, hasError);
    }

    private static void DrawSelectPanel(SpriteBatch spriteBatch, Texture2D atlas, DynamicSpriteFont font, MenuScreenKind kind)
    {
        bool isPlayer = kind == MenuScreenKind.CharacterSelect;
        int? itemCount = isPlayer ? Main.PlayerList?.Count : Main.WorldList?.Count;
        SelectPanelLayout layout = BuildCurrentSelectLayout(kind);
        float s = TouchEngineSystem.CurrentResponsiveScale;

        Rectangle whiteSrc = new(
            HudAtlasMap.WhitePixel.X,
            HudAtlasMap.WhitePixel.Y,
            HudAtlasMap.WhitePixel.Width,
            HudAtlasMap.WhitePixel.Height);

        int sw = Math.Max(1, Main.screenWidth);
        int sh = Math.Max(1, Main.screenHeight);
        spriteBatch.Draw(atlas, new Rectangle(0, 0, sw, sh), whiteSrc, new Color(10, 13, 18) * 0.64f);

        Rectangle panelRect = ToRect(layout.PanelRect);
        spriteBatch.Draw(atlas, panelRect, whiteSrc, new Color(29, 37, 68) * 0.94f);
        HudAtlas.DrawPanel(spriteBatch, panelRect, new Color(215, 225, 240), borderScale: s);

        Rectangle plaqueRect = ToRect(layout.TitlePlaqueRect);
        spriteBatch.Draw(atlas, plaqueRect, whiteSrc, new Color(50, 66, 122) * 0.96f);
        HudAtlas.DrawPanel(spriteBatch, plaqueRect, new Color(215, 225, 240), borderScale: s);
        string title = isPlayer ? "Selecionar Personagem" : "Selecionar Mundo";
        DrawCenteredLabel(spriteBatch, font, title, plaqueRect, new Color(242, 246, 252), layout.ButtonTextScale, outline: true);

        string activeId = TapTracker.ActiveId;
        Rectangle vpRect = ToRect(layout.ListViewport);
        spriteBatch.Draw(atlas, vpRect, whiteSrc, new Color(18, 22, 30) * 0.55f);

        if (!itemCount.HasValue)
        {
            string loading = isPlayer ? "Carregando personagens…" : "Carregando mundos…";
            DrawCenteredLabel(spriteBatch, font, loading, vpRect, new Color(242, 246, 252), layout.ButtonTextScale, outline: false);
        }
        else if (itemCount.Value == 0)
        {
            string emptyHead = isPlayer ? "Nenhum personagem criado" : "Nenhum mundo criado";
            string emptyBody = isPlayer ? "Toque em Criar personagem para começar." : "Toque em Criar mundo para começar.";
            var headRect = new Rectangle(vpRect.X, vpRect.Y + vpRect.Height / 2 - (int)(36 * s), vpRect.Width, (int)(36 * s));
            var bodyRect = new Rectangle(vpRect.X, vpRect.Y + vpRect.Height / 2 + (int)(4 * s), vpRect.Width, (int)(36 * s));
            DrawCenteredLabel(spriteBatch, font, emptyHead, headRect, new Color(242, 246, 252), layout.ButtonTextScale, outline: true);
            DrawCenteredLabel(spriteBatch, font, emptyBody, bodyRect, new Color(215, 225, 240), layout.ButtonTextScale * 0.85f, outline: false);
        }
        else
        {
            int count = itemCount.Value;
            if (_selectedIndex < 0 || _selectedIndex >= count)
                _selectedIndex = 0;

            foreach (SelectPanelItemSlot slot in layout.Items)
            {
                if (slot.Index < 0 || slot.Index >= count)
                    continue;

                Rectangle cardRect = ToRect(slot.HitRect);
                if (cardRect.Width <= 0 || cardRect.Height < 14)
                    continue;

                bool isSelected = slot.Index == _selectedIndex;
                bool isRowPressed = activeId == $"menu:select:row:{slot.Index}";
                Color cardBg = isSelected
                    ? new Color(76, 97, 162) * 0.90f
                    : (isRowPressed ? new Color(62, 80, 140) * 0.85f : new Color(50, 66, 122) * 0.72f);

                spriteBatch.Draw(atlas, cardRect, whiteSrc, cardBg);
                Color cardBorder = isSelected ? new Color(245, 197, 66) : new Color(215, 225, 240) * 0.85f;
                HudAtlas.DrawPanel(spriteBatch, cardRect, cardBorder, borderScale: s);

                int badgeSize = Math.Min(cardRect.Height - 12, (int)(52 * s));
                if (badgeSize >= 18)
                {
                    var badgeRect = new Rectangle(cardRect.X + 10, cardRect.Y + (cardRect.Height - badgeSize) / 2, badgeSize, badgeSize);
                    spriteBatch.Draw(atlas, badgeRect, whiteSrc, new Color(29, 37, 68) * 0.9f);
                    HudAtlas.DrawPanel(spriteBatch, badgeRect, cardBorder, borderScale: s * 0.8f);
                    string badgeChar = isPlayer ? GetPlayerInitial(slot.Index) : GetWorldInitial(slot.Index);
                    DrawCenteredLabel(spriteBatch, font, badgeChar, badgeRect, new Color(242, 246, 252), layout.ButtonTextScale, outline: true);
                }

                int textLeft = cardRect.X + (badgeSize >= 18 ? badgeSize + 20 : 12);
                int textRight = Math.Max(textLeft + 40, (int)slot.DeleteHitRect.X - 8);
                if (cardRect.Height >= 32)
                {
                    string name = isPlayer ? GetPlayerName(slot.Index) : GetWorldName(slot.Index);
                    string meta = isPlayer ? GetPlayerMeta(slot.Index) : GetWorldMeta(slot.Index);

                    float nameScale = Math.Clamp(layout.ButtonTextScale, 0.45f, 1.8f);
                    float maxNameW = Math.Max(32f, textRight - textLeft);
                    string clippedName = EllipsizeToWidth(font, name, nameScale, maxNameW);
                    HudAtlas.DrawLabel(spriteBatch, font, clippedName, new Vector2(textLeft, cardRect.Y + 10), new Color(242, 246, 252), nameScale, outline: true);

                    if (!string.IsNullOrEmpty(meta) && cardRect.Height >= 56)
                    {
                        float metaScale = Math.Clamp(layout.ButtonTextScale * 0.78f, 0.4f, 1.4f);
                        string clippedMeta = EllipsizeToWidth(font, meta, metaScale, maxNameW);
                        HudAtlas.DrawLabel(spriteBatch, font, clippedMeta, new Vector2(textLeft, cardRect.Y + 10 + font.LineSpacing * nameScale + 4), new Color(215, 225, 240), metaScale, outline: false);
                    }
                }

                Rectangle delRect = ToRect(slot.DeleteHitRect);
                if (delRect.Width >= 20 && delRect.Height >= 20)
                {
                    bool delPressed = activeId == $"menu:select:delete:{slot.Index}";
                    spriteBatch.Draw(atlas, delRect, whiteSrc, new Color(181, 51, 66) * (delPressed ? 0.95f : 0.75f));
                    HudAtlas.DrawPanel(spriteBatch, delRect, new Color(215, 225, 240), borderScale: s * 0.8f);
                    DrawCenteredLabel(spriteBatch, font, "X", delRect, Color.White, layout.ButtonTextScale * 0.85f, outline: true);
                }

                Rectangle playRect = ToRect(slot.PlayHitRect);
                if (playRect.Width >= 32 && playRect.Height >= 20)
                {
                    bool playPressed = activeId == $"menu:select:play:{slot.Index}";
                    Color playBg = playPressed ? new Color(76, 97, 162) : new Color(40, 117, 62) * 0.90f;
                    spriteBatch.Draw(atlas, playRect, whiteSrc, playBg);
                    HudAtlas.DrawPanel(spriteBatch, playRect, isSelected ? new Color(245, 197, 66) : new Color(215, 225, 240), borderScale: s * 0.8f);
                    string playLabel = isPlayer ? "Jogar com este personagem" : "Entrar no mundo";
                    DrawCenteredLabel(spriteBatch, font, playLabel, playRect, new Color(242, 246, 252), layout.ButtonTextScale * 0.85f, outline: true);
                }
            }
        }

        DrawFooterButton(spriteBatch, atlas, font, whiteSrc, ToRect(layout.BackButtonRect), "Voltar", activeId == "menu:select:back", layout.ButtonTextScale, s);
        string createLabel = isPlayer ? "Criar personagem" : "Criar mundo";
        DrawFooterButton(spriteBatch, atlas, font, whiteSrc, ToRect(layout.CreateButtonRect), createLabel, activeId == "menu:select:create", layout.ButtonTextScale, s);
    }

    private static void DrawFooterButton(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        DynamicSpriteFont font,
        Rectangle whiteSrc,
        Rectangle rect,
        string label,
        bool isPressed,
        float textScale,
        float s)
    {
        if (rect.Width <= 0 || rect.Height <= 0)
            return;

        spriteBatch.Draw(atlas, rect, whiteSrc, (isPressed ? new Color(76, 97, 162) : new Color(50, 66, 122)) * 0.92f);
        HudAtlas.DrawPanel(spriteBatch, rect, isPressed ? new Color(245, 197, 66) : new Color(215, 225, 240), borderScale: s);
        DrawCenteredLabel(spriteBatch, font, label, rect, isPressed ? new Color(255, 224, 125) : new Color(242, 246, 252), textScale, outline: true);
    }

    private static void DrawCenteredLabel(
        SpriteBatch spriteBatch,
        DynamicSpriteFont font,
        string text,
        Rectangle rect,
        Color color,
        float preferredScale,
        bool outline)
    {
        if (string.IsNullOrEmpty(text) || rect.Width <= 8 || rect.Height <= 8)
            return;

        Vector2 measured = font.MeasureString(text);
        float maxW = Math.Max(16f, rect.Width - 16f);
        float maxH = Math.Max(12f, rect.Height - 8f);
        float scale = Math.Min(preferredScale, Math.Min(maxW / Math.Max(1f, measured.X), maxH / Math.Max(1f, measured.Y)));
        scale = Math.Clamp(scale, 0.35f, 2.2f);
        Vector2 size = measured * scale;
        Vector2 pos = new(rect.X + (rect.Width - size.X) * 0.5f, rect.Y + (rect.Height - size.Y) * 0.5f);
        HudAtlas.DrawLabel(spriteBatch, font, text, pos, color, scale, outline);
    }

    private static string EllipsizeToWidth(DynamicSpriteFont font, string text, float scale, float maxWidth)
    {
        if (string.IsNullOrEmpty(text) || font.MeasureString(text).X * scale <= maxWidth)
            return text;

        const string ellipsis = "...";
        int len = text.Length;
        while (len > 1)
        {
            len--;
            string candidate = text.Substring(0, len) + ellipsis;
            if (font.MeasureString(candidate).X * scale <= maxWidth)
                return candidate;
        }

        return ellipsis;
    }

    private static void DrawClassicTitle(SpriteBatch spriteBatch, Texture2D atlas, DynamicSpriteFont font)
    {
        MenuTitleLayout layout = BuildCurrentTitleLayout(out IReadOnlyList<TitleEntry> entries);
        Rectangle whiteSrc = new(
            HudAtlasMap.WhitePixel.X,
            HudAtlasMap.WhitePixel.Y,
            HudAtlasMap.WhitePixel.Width,
            HudAtlasMap.WhitePixel.Height);

        Rectangle colRect = ToRect(layout.ColumnViewport);
        if (colRect.Width <= 0 || colRect.Height <= 0)
            return;

        // Neutralize only the classic menu list region with a subtle backdrop while keeping theme, logo & version visible.
        spriteBatch.Draw(atlas, colRect, whiteSrc, new Color(10, 13, 18) * 0.64f);
        HudAtlas.DrawPanel(spriteBatch, colRect, new Color(29, 37, 68) * 0.85f, borderScale: TouchEngineSystem.CurrentResponsiveScale);

        string pressedId = TapTracker.ActiveId;
        foreach (MenuEntrySlot slot in layout.Entries)
        {
            if (slot.Index < 0 || slot.Index >= entries.Count)
                continue;

            Rectangle clipped = ToRect(slot.HitRect);
            if (clipped.Width <= 0 || clipped.Height < 12)
                continue;

            string slotId = $"menu:title:{slot.Index}";
            bool isPressed = pressedId == slotId;
            Color bg = isPressed ? new Color(76, 97, 162) * 0.90f : new Color(50, 66, 122) * 0.72f;
            spriteBatch.Draw(atlas, clipped, whiteSrc, bg);

            Color border = isPressed ? new Color(245, 197, 66) : new Color(215, 225, 240) * 0.85f;
            HudAtlas.DrawPanel(spriteBatch, clipped, border, borderScale: TouchEngineSystem.CurrentResponsiveScale);

            string label = entries[slot.Index].Label;
            float maxTextW = Math.Max(32f, clipped.Width - 24f);
            Vector2 measured = font.MeasureString(label);
            float scale = Math.Min(layout.TextScale * 0.95f, maxTextW / Math.Max(1f, measured.X));
            scale = Math.Clamp(scale, 0.45f, 2.2f);
            Vector2 textSize = measured * scale;
            Vector2 pos = new(
                clipped.X + (clipped.Width - textSize.X) * 0.5f,
                clipped.Y + (clipped.Height - textSize.Y) * 0.5f);

            Color textColor = isPressed ? new Color(255, 224, 125) : new Color(242, 246, 252);
            HudAtlas.DrawLabel(spriteBatch, font, label, pos, textColor, scale, outline: true);
        }
    }

    private static MenuTitleLayout BuildCurrentTitleLayout(out IReadOnlyList<TitleEntry> entries)
    {
        entries = GetClassicTitleEntries();
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float h = Main.screenHeight > 0 ? Main.screenHeight : 1080f;
        float s = TouchEngineSystem.CurrentResponsiveScale;
        return MobileMenuLayout.ComputeTitleLayout(safe, h, s, entries.Count, ScrollPhysics.Position, _focusedIndex);
    }

    private static IReadOnlyList<TitleEntry> GetClassicTitleEntries() => new TitleEntry[]
    {
        new(SafeMenuText(12, "Single Player"), () =>
        {
            SoundEngine.PlaySound(SoundID.MenuOpen);
            Main.OpenCharacterSelectUI();
        }),
        new(SafeMenuText(13, "Multiplayer"), () =>
        {
            SoundEngine.PlaySound(SoundID.MenuOpen);
            Main.menuMode = 12;
        }),
        new("Mods", () =>
        {
            SoundEngine.PlaySound(SoundID.MenuOpen);
            Main.menuMode = 10000;
        }),
        new(SafeMenuText(131, "Achievements"), () =>
        {
            SoundEngine.PlaySound(SoundID.MenuOpen);
            Main.menuMode = 888;
            Main.MenuUI.SetState(Main.AchievementsMenu);
        }),
        new(SafeMenuText(14, "Settings"), () =>
        {
            SoundEngine.PlaySound(SoundID.MenuOpen);
            Main.menuMode = 11;
        }),
        new(SafeMenuText(15, "Exit"), () =>
        {
            SoundEngine.PlaySound(SoundID.MenuClose);
            Main.instance.Exit();
        })
    };

    private static string SafeMenuText(int index, string fallback)
    {
        if (Lang.menu != null && index >= 0 && index < Lang.menu.Length)
        {
            string? val = Lang.menu[index]?.Value;
            if (!string.IsNullOrWhiteSpace(val))
                return val;
        }

        return fallback;
    }

    private static void ExecuteTitleAction(string confirmedId)
    {
        if (!confirmedId.StartsWith("menu:title:", StringComparison.Ordinal))
            return;

        if (!int.TryParse(confirmedId.AsSpan("menu:title:".Length), out int index))
            return;

        IReadOnlyList<TitleEntry> entries = GetClassicTitleEntries();
        if (index < 0 || index >= entries.Count)
            return;

        _focusedIndex = index;
        _isTransitioning = true;
        entries[index].Execute();
    }

    private static SelectPanelLayout BuildCurrentSelectLayout(MenuScreenKind kind)
    {
        int count = kind == MenuScreenKind.CharacterSelect
            ? (Main.PlayerList?.Count ?? 0)
            : (Main.WorldList?.Count ?? 0);
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float h = Main.screenHeight > 0 ? Main.screenHeight : 1080f;
        float s = TouchEngineSystem.CurrentResponsiveScale;
        return MobileMenuLayout.ComputeSelectPanelLayout(safe, h, s, count, ScrollPhysics.Position);
    }

    private static void ExecuteSelectAction(MenuScreenKind kind, string confirmedId)
    {
        if (confirmedId == "menu:select:back")
        {
            _isTransitioning = true;
            SoundEngine.PlaySound(SoundID.MenuClose);
            if (!InvokeNativeFooterButton(isCreate: false))
            {
                if (kind == MenuScreenKind.WorldSelect)
                    Main.OpenCharacterSelectUI();
                else
                {
                    Main.menuMode = 0;
                    Main.MenuUI?.SetState(null);
                }
            }
            return;
        }

        if (confirmedId == "menu:select:create")
        {
            _isTransitioning = true;
            SoundEngine.PlaySound(SoundID.MenuOpen);
            InvokeNativeFooterButton(isCreate: true);
            return;
        }

        if (confirmedId.StartsWith("menu:select:row:", StringComparison.Ordinal) &&
            int.TryParse(confirmedId.AsSpan("menu:select:row:".Length), out int rowIndex))
        {
            int count = kind == MenuScreenKind.CharacterSelect ? (Main.PlayerList?.Count ?? 0) : (Main.WorldList?.Count ?? 0);
            if (rowIndex >= 0 && rowIndex < count)
            {
                _selectedIndex = rowIndex;
                SoundEngine.PlaySound(SoundID.MenuTick);
            }
            return;
        }

        if (confirmedId.StartsWith("menu:select:play:", StringComparison.Ordinal) &&
            int.TryParse(confirmedId.AsSpan("menu:select:play:".Length), out int playIndex))
        {
            if (kind == MenuScreenKind.CharacterSelect &&
                Main.PlayerList != null &&
                playIndex >= 0 &&
                playIndex < Main.PlayerList.Count)
            {
                PlayerFileData player = Main.PlayerList[playIndex];
                if (player != null)
                {
                    _selectedIndex = playIndex;
                    _isTransitioning = true;
                    SoundEngine.PlaySound(SoundID.MenuOpen);
                    Main.SelectPlayer(player);
                }
            }
            else if (kind == MenuScreenKind.WorldSelect &&
                     Main.WorldList != null &&
                     playIndex >= 0 &&
                     playIndex < Main.WorldList.Count)
            {
                WorldFileData world = Main.WorldList[playIndex];
                if (world != null && world.IsValid)
                {
                    _selectedIndex = playIndex;
                    _isTransitioning = true;
                    SoundEngine.PlaySound(SoundID.MenuOpen);
                    Main.ActiveWorldFileData = world;
                    WorldGen.playWorld();
                }
            }
            return;
        }

        if (confirmedId.StartsWith("menu:select:delete:", StringComparison.Ordinal) &&
            int.TryParse(confirmedId.AsSpan("menu:select:delete:".Length), out int delIndex))
        {
            SoundEngine.PlaySound(SoundID.MenuTick);
            InvokeNativeListItemDelete(kind, delIndex);
        }
    }

    private static bool InvokeNativeFooterButton(bool isCreate)
    {
        UIState? state = Main.MenuUI?.CurrentState;
        if (state == null)
            return false;

        var candidates = new List<UIElement>();
        CollectElementsByTypeName(state, "UITextPanel", candidates);
        if (candidates.Count == 0)
            return false;

        // Bottom-most panels in UICharacterSelect / UIWorldSelect are Back (left) and New (right).
        UIElement? best = null;
        float bestY = float.MinValue;
        foreach (UIElement elem in candidates)
        {
            CalculatedStyle dims = elem.GetDimensions();
            if (dims.Width <= 0f || dims.Height <= 0f)
                continue;

            if (dims.Y > bestY + 4f)
            {
                bestY = dims.Y;
                best = elem;
            }
            else if (MathF.Abs(dims.Y - bestY) <= 4f && best != null)
            {
                float bestX = best.GetDimensions().X;
                if (isCreate ? dims.X > bestX : dims.X < bestX)
                    best = elem;
            }
        }

        if (best == null)
            return false;

        CalculatedStyle targetDims = best.GetDimensions();
        var center = new Vector2(targetDims.X + targetDims.Width * 0.5f, targetDims.Y + targetDims.Height * 0.5f);
        best.LeftClick(new UIMouseEvent(best, center));
        return true;
    }

    private static void InvokeNativeListItemDelete(MenuScreenKind kind, int index)
    {
        UIState? state = Main.MenuUI?.CurrentState;
        if (state == null)
            return;

        string itemTypeName = kind == MenuScreenKind.CharacterSelect ? "UICharacterListItem" : "UIWorldListItem";
        var items = new List<UIElement>();
        CollectElementsByTypeName(state, itemTypeName, items);
        if (index < 0 || index >= items.Count)
            return;

        UIElement item = items[index];
        var buttons = new List<UIElement>();
        CollectElementsByTypeName(item, "UIImageButton", buttons);

        // In vanilla UICharacterListItem / UIWorldListItem, the rightmost UIImageButton is Delete.
        UIElement? rightmost = null;
        float maxX = float.MinValue;
        foreach (UIElement btn in buttons)
        {
            CalculatedStyle dims = btn.GetDimensions();
            if (dims.X > maxX)
            {
                maxX = dims.X;
                rightmost = btn;
            }
        }

        if (rightmost == null)
            return;

        CalculatedStyle d = rightmost.GetDimensions();
        rightmost.LeftClick(new UIMouseEvent(rightmost, new Vector2(d.X + d.Width * 0.5f, d.Y + d.Height * 0.5f)));
    }

    private static void CollectElementsByTypeName(UIElement root, string typeNameContains, List<UIElement> results)
    {
        foreach (UIElement child in root.Children)
        {
            if (child.GetType().Name.Contains(typeNameContains, StringComparison.Ordinal))
                results.Add(child);

            CollectElementsByTypeName(child, typeNameContains, results);
        }
    }

    private static string GetPlayerInitial(int index)
    {
        string name = GetPlayerName(index);
        return string.IsNullOrWhiteSpace(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
    }

    private static string GetWorldInitial(int index)
    {
        string name = GetWorldName(index);
        return string.IsNullOrWhiteSpace(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
    }

    private static string GetPlayerName(int index)
    {
        if (Main.PlayerList == null || index < 0 || index >= Main.PlayerList.Count)
            return string.Empty;

        string? name = Main.PlayerList[index]?.Name;
        return string.IsNullOrWhiteSpace(name) ? "Personagem" : name;
    }

    private static string GetPlayerMeta(int index)
    {
        if (Main.PlayerList == null || index < 0 || index >= Main.PlayerList.Count)
            return string.Empty;

        PlayerFileData? data = Main.PlayerList[index];
        Player? p = data?.Player;
        if (p == null)
            return string.Empty;

        string diff = p.difficulty switch
        {
            1 => "Médio",
            2 => "Hardcore",
            3 => "Jornada",
            _ => "Clássico"
        };
        return $"{p.statLifeMax} HP · {p.statManaMax} MP · {diff}";
    }

    private static string GetWorldName(int index)
    {
        if (Main.WorldList == null || index < 0 || index >= Main.WorldList.Count)
            return string.Empty;

        string? name = Main.WorldList[index]?.Name;
        return string.IsNullOrWhiteSpace(name) ? "Mundo" : name;
    }

    private static string GetWorldMeta(int index)
    {
        if (Main.WorldList == null || index < 0 || index >= Main.WorldList.Count)
            return string.Empty;

        WorldFileData? w = Main.WorldList[index];
        if (w == null)
            return string.Empty;

        string mode = w.GameMode switch
        {
            1 => "Perito",
            2 => "Mestre",
            3 => "Jornada",
            _ => "Clássico"
        };
        string size = string.IsNullOrWhiteSpace(w.WorldSizeName) ? string.Empty : $"{w.WorldSizeName} · ";
        return $"{size}{mode}";
    }

    private static void RecordA1TransitionIfChanged()
    {
        MenuScreenKind kind = CurrentScreenKind;
        string stateName = Main.MenuUI?.CurrentState?.GetType().Name ?? "None";
        int playerCount = Main.PlayerList?.Count ?? 0;
        int worldCount = Main.WorldList?.Count ?? 0;
        bool gen = WorldGen.generatingWorld;
        bool hasProg = gen && WorldGenerator.CurrentGenerationProgress != null;
        string key = $"{kind}:{Main.menuMode}:{stateName}:{playerCount}:{worldCount}:{gen}:{hasProg}";
        if (key == _lastA1Key)
            return;

        _lastA1Key = key;
        if (ModLoader.TryGetMod("tModMobile", out Mod mod))
            mod.Logger.Info($"[A1] Menu={kind} mode={Main.menuMode} state={stateName} players={playerCount} worlds={worldCount} gen={gen} hasProg={hasProg}");
    }

    private static Rectangle ToRect(RectF r) => new(
        (int)MathF.Round(r.X),
        (int)MathF.Round(r.Y),
        Math.Max(0, (int)MathF.Round(r.Width)),
        Math.Max(0, (int)MathF.Round(r.Height)));
}
