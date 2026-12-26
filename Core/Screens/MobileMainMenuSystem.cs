#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using ReLogic.OS;
using Terraria;
using Terraria.Audio;
using Terraria.Enums;
using Terraria.GameContent;
using Terraria.GameContent.UI.States;
using Terraria.Graphics.Light;
using Terraria.ID;
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using Terraria.Social;
using Terraria.UI;
using Terraria.Utilities;
using Terraria.WorldBuilding;
using tModMobile.Common.Config;
using tModMobile.Core.Assets;
using tModMobile.Core.Editor;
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
    private static string? _activeSliderKey;
    private static bool _activeSliderDirty;

    private static string _selectStatusText = string.Empty;
    private static long _selectStatusExpiresMs;
    private static int _pendingDeleteIndex = -1;
    private static long _pendingDeleteExpiresMs;

    private static LocalizedText[]? _loadingTips;
    private static int _loadingTipIndex;
    private static long _lastLoadingTipSwapMs;

    // World & Character Creation state
    private static UIState? _lastCreationState;
    private static string _worldCreateName = string.Empty;
    private static string _worldCreateSeed = string.Empty;
    private static int _worldCreateSize = 1;       // 0=Small, 1=Medium, 2=Large
    private static int _worldCreateDifficulty = 0; // 0=Classic, 1=Expert, 2=Master, 3=Journey
    private static int _worldCreateEvil = 0;       // 0=Random, 1=Corruption, 2=Crimson
    private static int _charColorPart = 0;         // 0=Hair, 1=Eyes, 2=Skin, 3=Shirt, 4=Undershirt, 5=Pants, 6=Shoes
    private static int _activeCharSlider = -1;     // 0=R, 1=G, 2=B

    private static readonly Color[] CursorColorPresets =
    {
        new(255, 50, 50),
        new(50, 255, 100),
        new(80, 180, 255),
        new(255, 220, 60),
        new(255, 120, 220),
        Color.White
    };

    private static readonly GameCulture.CultureName[] SupportedCultures =
    {
        GameCulture.CultureName.Portuguese,
        GameCulture.CultureName.English,
        GameCulture.CultureName.Spanish,
        GameCulture.CultureName.French,
        GameCulture.CultureName.German,
        GameCulture.CultureName.Italian,
        GameCulture.CultureName.Russian,
        GameCulture.CultureName.Polish,
        GameCulture.CultureName.Chinese
    };

    private static readonly string[] ColorPartNames =
    {
        "Cabelo", "Olhos", "Pele", "Camisa", "Blusa", "Calça", "Sapatos"
    };

    private static readonly FieldInfo? CharCreationPlayerField =
        typeof(UICharacterCreation).GetField("_player", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
    private static readonly MethodInfo? CharCreationFinishMethod =
        typeof(UICharacterCreation).GetMethod("FinishCreatingCharacter", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
    private static readonly MethodInfo? ConfigManagerSaveMethod =
        typeof(ConfigManager).GetMethod("Save", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

    private readonly record struct TitleEntry(string Label, Action Execute);
    private readonly record struct SettingsRowDef(
        string Key,
        string Label,
        Func<string> GetValueText,
        Func<bool?> GetToggleState,
        Action StepOrToggle,
        float SliderMin = 0f,
        float SliderMax = 0f,
        float SliderStep = 0f,
        Func<float>? GetSliderValue = null,
        Action<float>? SetSliderValue = null,
        bool SavesModConfig = false)
    {
        public bool IsSlider => GetSliderValue != null && SetSliderValue != null && SliderMax > SliderMin;
    }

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

    public static bool ShouldReplaceCurrentMenuScreen =>
        IsActive && (
            IsTitleSettingsActive ||
            CurrentScreenKind is MenuScreenKind.ClassicTitle
                or MenuScreenKind.CharacterSelect
                or MenuScreenKind.WorldSelect
                or MenuScreenKind.WorldLoad
                or MenuScreenKind.Creation);

    public static bool ShouldSuppressLegacyDrawMenu() =>
        IsActive &&
        Main.MenuUI?.CurrentState == null &&
        (Main.menuMode == 0 || Main.menuMode == 11 || Main.menuMode == 10);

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

    public override void Load()
    {
        if (Main.dedServ)
            return;

        On_UserInterface.Draw += OnUserInterfaceDraw;
        On_UserInterface.Update += OnUserInterfaceUpdate;
    }

    public override void Unload()
    {
        if (!Main.dedServ)
        {
            On_UserInterface.Draw -= OnUserInterfaceDraw;
            On_UserInterface.Update -= OnUserInterfaceUpdate;
        }

        VanillaUiAssets.Unload();
        _loadingTips = null;
        _lastCreationState = null;
        ResetContext();
        _lastA1Key = string.Empty;
    }

    private static void OnUserInterfaceDraw(On_UserInterface.orig_Draw orig, UserInterface self, SpriteBatch spriteBatch, GameTime time)
    {
        if (!Main.dedServ && self == Main.MenuUI && ShouldReplaceCurrentMenuScreen)
            return;

        orig(self, spriteBatch, time);
    }

    private static void OnUserInterfaceUpdate(On_UserInterface.orig_Update orig, UserInterface self, GameTime time)
    {
        if (!Main.dedServ && self == Main.MenuUI && ShouldReplaceCurrentMenuScreen && self.CurrentState is not UIWorldLoad)
            return;

        orig(self, time);
    }

    public static void CancelContext() => ResetContext();

    public static void OpenInWorldSettings()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        Main.playerInventory = false;
        Main.ingameOptionsWindow = true;
        SettingsReturn.Enter(SettingsOriginKind.Pause, _settingsCategoryIndex, ScrollPhysics.Position);
        _inWorldSettingsView = true;
        ScrollPhysics.Reset();
        SoundEngine.PlaySound(SoundID.MenuOpen);
    }

    public static void ResetContext()
    {
        _contextToken++;
        _dragFingerId = null;
        _lastDragY = 0f;
        _lastDragX = 0f;
        _activeSliderKey = null;
        _activeSliderDirty = false;
        _activeCharSlider = -1;
        _focusedIndex = -1;
        _selectedIndex = 0;
        _isTransitioning = false;
        _confirmRestoreSettings = false;
        _pendingDeleteIndex = -1;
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
        _activeSliderKey = null;
        _activeSliderDirty = false;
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

        // BUG-01 fix: toggle layer.Active instead of calling original.Draw() inside another LegacyGameInterfaceLayer.
        for (int i = 0; i < layers.Count; i++)
        {
            if (string.Equals(layers[i].Name, "Vanilla: Ingame Options", StringComparison.Ordinal))
            {
                layers[i].Active = !IsInWorldMenuActive;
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
        else if (kind == MenuScreenKind.Creation)
        {
            EnsureCreationStateInitialized();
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
            bool isWorld = kind == MenuScreenKind.WorldSelect;
            float s = TouchEngineSystem.CurrentResponsiveScale;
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
                SelectCardActionSlots actions = MobileMenuLayout.ComputeSelectCardActions(item, isWorld, s, layout.ListViewport);
                if (actions.PlayRect.Contains(pos.X, pos.Y))
                {
                    targetId = $"menu:select:play:{item.Index}";
                    isConsumed = true;
                    return true;
                }
                if (actions.FavoriteRect.Contains(pos.X, pos.Y))
                {
                    targetId = $"menu:select:fav:{item.Index}";
                    isConsumed = true;
                    return true;
                }
                if (actions.CloudRect.Contains(pos.X, pos.Y))
                {
                    targetId = $"menu:select:cloud:{item.Index}";
                    isConsumed = true;
                    return true;
                }
                if (actions.RenameRect.Contains(pos.X, pos.Y))
                {
                    targetId = $"menu:select:rename:{item.Index}";
                    isConsumed = true;
                    return true;
                }
                if (isWorld && actions.SeedRect.Contains(pos.X, pos.Y))
                {
                    targetId = $"menu:select:seed:{item.Index}";
                    isConsumed = true;
                    return true;
                }
                if (actions.DeleteRect.Contains(pos.X, pos.Y))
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
        else if (kind == MenuScreenKind.Creation)
        {
            return HitTestCreation(pos, out targetId, out isConsumed);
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
        if (kind == MenuScreenKind.Creation)
        {
            ProcessCreationTouch(evt, pos, targetId);
            return;
        }

        if (kind == MenuScreenKind.WorldLoad)
        {
            switch (evt.Phase)
            {
                case TouchPhase.Down:
                    if (_dragFingerId.HasValue)
                        return;
                    _dragFingerId = evt.FingerId;
                    if (targetId == "menu:worldload:cancel")
                        TapTracker.OnDown(evt.FingerId, targetId, pos.X, pos.Y, _contextToken);
                    break;
                case TouchPhase.Move:
                    if (_dragFingerId != evt.FingerId)
                        return;
                    float slop = 14f * Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
                    TapTracker.OnMove(evt.FingerId, pos.X, pos.Y, slop);
                    break;
                case TouchPhase.Up:
                    if (_dragFingerId != evt.FingerId)
                        return;
                    _dragFingerId = null;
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
                    if (_dragFingerId == evt.FingerId)
                        _dragFingerId = null;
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
                if (_dragFingerId.HasValue)
                    return;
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
                if (_dragFingerId != evt.FingerId)
                    return;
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
                break;

            case TouchPhase.Up:
                if (_dragFingerId != evt.FingerId)
                    return;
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
        else if (kind == MenuScreenKind.Creation)
            DrawCreationScreen(spriteBatch, atlas, font);
    }

    public static void DrawPauseContent(SpriteBatch spriteBatch)
    {
        if (!IsInWorldMenuActive || HudAtlas.Texture is not { } atlas || FontAssets.MouseText?.Value is not { } font)
            return;

        RowLayoutResult layout = BuildCurrentPauseLayout(out IReadOnlyList<PauseMenuEntry> entries);
        float s = TouchEngineSystem.CurrentResponsiveScale;
        Rectangle whiteSrc = WhiteSrc();

        int sw = Math.Max(1, Main.screenWidth);
        int sh = Math.Max(1, Main.screenHeight);
        spriteBatch.Draw(atlas, new Rectangle(0, 0, sw, sh), whiteSrc, new Color(10, 13, 18) * 0.60f);

        float panelW = MathF.Min(640f * s, TouchEngineSystem.CurrentSafeArea.Width);
        float panelH = MathF.Min(720f * s, TouchEngineSystem.CurrentSafeArea.Height);
        float panelX = TouchEngineSystem.CurrentSafeArea.X + (TouchEngineSystem.CurrentSafeArea.Width - panelW) * 0.5f;
        float panelY = TouchEngineSystem.CurrentSafeArea.Y + (TouchEngineSystem.CurrentSafeArea.Height - panelH) * 0.5f;
        var panelRect = new Rectangle((int)panelX, (int)panelY, (int)panelW, (int)panelH);
        VanillaUiAssets.DrawVanillaPanel(spriteBatch, panelRect, new Color(43, 56, 102) * 0.94f, Color.White, inner: false, fallbackScale: s);

        DynamicSpriteFont titleFont = FontAssets.DeathText?.Value ?? font;
        float textScale = MobileMenuLayout.ComputeMenuTextScale(sh) * 0.68f;
        DrawCenteredLabel(spriteBatch, titleFont, "Pausa", ToRect(layout.HeaderRect), new Color(255, 232, 160), textScale * 0.72f, outline: true);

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
                : (isPressed ? new Color(84, 108, 178) * 0.95f : new Color(56, 73, 134) * 0.88f);
            Color border = isPressed ? new Color(245, 197, 66) : new Color(215, 225, 240) * (entry.IsEnabled ? 0.90f : 0.45f);
            VanillaUiAssets.DrawVanillaPanel(spriteBatch, rowRect, bg, border, inner: false, fallbackScale: s);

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
                int iconSize = Math.Min(rowRect.Height - 14, (int)(28 * s));
                var iconRect = new Rectangle(rowRect.X + 14, rowRect.Y + (rowRect.Height - iconSize) / 2, iconSize, iconSize);
                var iconSrc = new Rectangle(icon.Value.X, icon.Value.Y, icon.Value.Width, icon.Value.Height);
                spriteBatch.Draw(atlas, iconRect, iconSrc, entry.IsEnabled ? new Color(245, 197, 66) : Color.Gray);
                textX = iconRect.Right + 10;
            }

            var labelRect = new Rectangle(textX, rowRect.Y, Math.Max(16, rowRect.Right - textX - 10), rowRect.Height);
            Color labelColor = !entry.IsEnabled
                ? Color.Gray
                : (isPressed ? new Color(255, 224, 125) : new Color(242, 246, 252));
            DrawCenteredLabel(spriteBatch, font, entry.Label, labelRect, labelColor, textScale * 0.92f, outline: true);
        }
    }

    public static void DrawSettingsContent(SpriteBatch spriteBatch)
    {
        if (HudAtlas.Texture is not { } atlas || FontAssets.MouseText?.Value is not { } font)
            return;

        SettingsPanelLayout layout = BuildCurrentSettingsLayout(out IReadOnlyList<SettingsCategoryDef> categories, out int catIndex);
        float s = TouchEngineSystem.CurrentResponsiveScale;
        Rectangle whiteSrc = WhiteSrc();

        int sw = Math.Max(1, Main.screenWidth);
        int sh = Math.Max(1, Main.screenHeight);
        spriteBatch.Draw(atlas, new Rectangle(0, 0, sw, sh), whiteSrc, new Color(10, 13, 18) * 0.60f);

        Rectangle panelRect = ToRect(layout.PanelRect);
        VanillaUiAssets.DrawVanillaPanel(spriteBatch, panelRect, new Color(43, 56, 102) * 0.94f, Color.White, inner: false, fallbackScale: s);

        DynamicSpriteFont titleFont = FontAssets.DeathText?.Value ?? font;
        float textScale = MobileMenuLayout.ComputeMenuTextScale(sh) * 0.72f;
        string headerTitle = categories.Count > 0 ? $"Configurações — {categories[catIndex].Label}" : "Configurações";
        DrawCenteredLabel(spriteBatch, titleFont, headerTitle, ToRect(layout.HeaderRect), new Color(255, 232, 160), textScale * 0.62f, outline: true);

        string activeId = TapTracker.ActiveId;
        Rectangle stripRect = ToRect(layout.CategoryStripRect);
        VanillaUiAssets.DrawVanillaPanel(spriteBatch, stripRect, new Color(18, 22, 34) * 0.75f, Color.White, inner: true, fallbackScale: s);

        for (int i = 0; i < categories.Count && i < layout.CategoryTabs.Count; i++)
        {
            RectF clippedTab = MobileMenuLayout.ClipToViewport(layout.CategoryTabs[i], layout.CategoryStripRect);
            if (clippedTab.Width < 12f || clippedTab.Height < 12f)
                continue;

            Rectangle tabRect = ToRect(clippedTab);
            bool selected = i == catIndex;
            bool pressed = activeId == $"menu:settings:cat:{i}";
            Color tabBg = selected
                ? new Color(84, 108, 178) * 0.96f
                : (pressed ? new Color(68, 86, 148) * 0.90f : new Color(45, 59, 110) * 0.80f);
            Color tabBorder = selected ? new Color(245, 197, 66) : new Color(215, 225, 240) * 0.82f;
            VanillaUiAssets.DrawVanillaPanel(spriteBatch, tabRect, tabBg, tabBorder, inner: false, fallbackScale: s * 0.85f);
            DrawCenteredLabel(spriteBatch, font, categories[i].Label, tabRect, selected ? new Color(255, 224, 125) : new Color(242, 246, 252), textScale * 0.72f, outline: true);
        }

        IReadOnlyList<SettingsRowDef> rows = categories.Count > 0 ? categories[catIndex].Rows : Array.Empty<SettingsRowDef>();
        for (int i = 0; i < rows.Count && i < layout.RowsLayout.Rows.Count; i++)
        {
            RectF clippedRow = MobileMenuLayout.ClipToViewport(layout.RowsLayout.Rows[i], layout.RowsLayout.BodyViewport);
            if (clippedRow.Width <= 0f || clippedRow.Height < 16f)
                continue;

            Rectangle rowRect = ToRect(clippedRow);
            SettingsRowDef row = rows[i];
            bool pressed = activeId == $"menu:settings:row:{i}" || _activeSliderKey == row.Key;
            VanillaUiAssets.DrawVanillaPanel(spriteBatch, rowRect, (pressed ? new Color(76, 97, 162) : new Color(46, 61, 114)) * 0.86f, pressed ? new Color(245, 197, 66) : new Color(215, 225, 240) * 0.82f, inner: false, fallbackScale: s * 0.85f);

            int valW = Math.Clamp((int)(rowRect.Width * 0.38f), 110, 290);
            var labelRect = new Rectangle(rowRect.X + 14, rowRect.Y, Math.Max(32, rowRect.Width - valW - 28), rowRect.Height);
            var valueRect = new Rectangle(rowRect.Right - valW - 12, rowRect.Y + 8, valW, Math.Max(22, rowRect.Height - 16));

            DrawCenteredLabel(spriteBatch, font, row.Label, labelRect, new Color(242, 246, 252), textScale * 0.75f, outline: true);

            if (row.IsSlider)
            {
                float progress = SettingsSliderMath.NormalizedProgress(row.GetSliderValue!(), row.SliderMin, row.SliderMax);
                DrawSliderControl(spriteBatch, atlas, font, whiteSrc, valueRect, progress, row.GetValueText(), textScale * 0.68f, s);
            }
            else
            {
                bool? toggle = row.GetToggleState();
                if (toggle.HasValue)
                {
                    Color toggleBg = toggle.Value ? new Color(40, 128, 68) : new Color(150, 52, 68);
                    VanillaUiAssets.DrawVanillaPanel(spriteBatch, valueRect, toggleBg * 0.94f, Color.White, inner: false, fallbackScale: s * 0.75f);
                    DrawCenteredLabel(spriteBatch, font, toggle.Value ? "Ligado" : "Desligado", valueRect, new Color(242, 246, 252), textScale * 0.72f, outline: true);
                }
                else
                {
                    VanillaUiAssets.DrawVanillaPanel(spriteBatch, valueRect, new Color(22, 30, 56) * 0.92f, new Color(215, 225, 240), inner: true, fallbackScale: s * 0.75f);
                    DrawCenteredLabel(spriteBatch, font, row.GetValueText(), valueRect, new Color(255, 224, 125), textScale * 0.72f, outline: true);
                }
            }
        }

        if (SettingsApply.HasError)
        {
            var errRect = new Rectangle(panelRect.X + 20, ToRect(layout.BackButtonRect).Y - (int)(30 * s), panelRect.Width - 40, (int)(26 * s));
            DrawCenteredLabel(spriteBatch, font, SettingsApply.ErrorMessage, errRect, new Color(255, 130, 140), textScale * 0.65f, outline: true);
        }

        DrawFooterButton(spriteBatch, font, ToRect(layout.BackButtonRect), "Voltar", activeId == "menu:settings:back", textScale * 0.75f, s);
        string restoreLabel = _confirmRestoreSettings ? "Confirmar restauração?" : "Restaurar";
        DrawFooterButton(spriteBatch, font, ToRect(layout.RestoreButtonRect), restoreLabel, activeId == "menu:settings:restore", textScale * 0.72f, s);
    }

    private static void DrawSliderControl(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        DynamicSpriteFont font,
        Rectangle whiteSrc,
        Rectangle rect,
        float progress,
        string valueText,
        float textScale,
        float s)
    {
        VanillaUiAssets.DrawVanillaPanel(spriteBatch, rect, new Color(18, 24, 42) * 0.92f, new Color(215, 225, 240), inner: true, fallbackScale: s * 0.7f);

        int pad = Math.Max(4, (int)(5 * s));
        var trackRect = new Rectangle(rect.X + pad, rect.Y + pad, Math.Max(8, rect.Width - pad * 2), Math.Max(8, rect.Height - pad * 2));
        int fillW = (int)MathF.Round(trackRect.Width * Math.Clamp(progress, 0f, 1f));
        if (fillW > 0)
            spriteBatch.Draw(atlas, new Rectangle(trackRect.X, trackRect.Y, fillW, trackRect.Height), whiteSrc, new Color(245, 197, 66) * 0.85f);

        int thumbW = Math.Max(6, (int)(10 * s));
        int thumbX = Math.Clamp(trackRect.X + fillW - thumbW / 2, trackRect.X, Math.Max(trackRect.X, trackRect.Right - thumbW));
        spriteBatch.Draw(atlas, new Rectangle(thumbX, rect.Y + 2, thumbW, Math.Max(8, rect.Height - 4)), whiteSrc, Color.White);

        DrawCenteredLabel(spriteBatch, font, valueText, rect, Color.White, textScale, outline: true);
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
                if (rows[i].IsSlider)
                {
                    Rectangle valRect = GetSettingsValueRect(ToRect(clippedRow));
                    if (pos.X >= valRect.X - 8)
                    {
                        targetId = $"menu:settings:slider:{i}";
                        isConsumed = true;
                        return true;
                    }
                }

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

    private static Rectangle GetSettingsValueRect(Rectangle rowRect)
    {
        int valW = Math.Clamp((int)(rowRect.Width * 0.38f), 110, 290);
        return new Rectangle(rowRect.Right - valW - 12, rowRect.Y + 8, valW, Math.Max(22, rowRect.Height - 16));
    }

    private static void ProcessPauseTouch(RawTouchEvent evt, PointF pos, string targetId)
    {
        float dragSlop = 14f * Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        switch (evt.Phase)
        {
            case TouchPhase.Down:
                if (_dragFingerId.HasValue)
                    return;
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
                if (_dragFingerId != evt.FingerId)
                    return;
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
                break;

            case TouchPhase.Up:
                if (_dragFingerId != evt.FingerId)
                    return;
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
                if (_dragFingerId.HasValue)
                    return;
                _dragFingerId = evt.FingerId;
                _lastDragY = pos.Y;
                _lastDragX = pos.X;
                ScrollPhysics.SetVelocity(0f);

                if (targetId.StartsWith("menu:settings:slider:", StringComparison.Ordinal) &&
                    int.TryParse(targetId.AsSpan("menu:settings:slider:".Length), out int sliderIdx))
                {
                    ApplySettingsSliderAt(sliderIdx, pos.X);
                    return;
                }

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
                if (_dragFingerId != evt.FingerId)
                    return;

                if (_activeSliderKey != null)
                {
                    ApplyActiveSettingsSliderAt(pos.X);
                    return;
                }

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
                break;

            case TouchPhase.Up:
                if (_dragFingerId != evt.FingerId)
                    return;
                _dragFingerId = null;

                if (_activeSliderKey != null)
                {
                    ApplyActiveSettingsSliderAt(pos.X);
                    FlushSliderSave();
                    _activeSliderKey = null;
                    return;
                }

                HitTestSettings(pos, out string currentHit, out _);
                if (TapTracker.OnUp(evt.FingerId, currentHit, _contextToken, out string confirmed))
                    ExecuteSettingsAction(confirmed);
                break;

            case TouchPhase.Cancel:
                if (_dragFingerId == evt.FingerId)
                    _dragFingerId = null;
                if (_activeSliderKey != null)
                {
                    FlushSliderSave();
                    _activeSliderKey = null;
                }
                TapTracker.OnCancel(evt.FingerId);
                break;
        }
    }

    private static void ApplySettingsSliderAt(int rowIdx, float pointerX)
    {
        SettingsPanelLayout layout = BuildCurrentSettingsLayout(out IReadOnlyList<SettingsCategoryDef> categories, out int catIndex);
        if (categories.Count == 0)
            return;
        IReadOnlyList<SettingsRowDef> rows = categories[catIndex].Rows;
        if (rowIdx < 0 || rowIdx >= rows.Count || rowIdx >= layout.RowsLayout.Rows.Count)
            return;

        SettingsRowDef row = rows[rowIdx];
        if (!row.IsSlider)
            return;

        Rectangle valRect = GetSettingsValueRect(ToRect(layout.RowsLayout.Rows[rowIdx]));
        float newVal = SettingsSliderMath.ValueFromDragX(valRect.X, valRect.Width, pointerX, row.SliderMin, row.SliderMax, row.SliderStep);
        _activeSliderKey = row.Key;
        _activeSliderDirty = true;
        row.SetSliderValue!(newVal);
    }

    private static void ApplyActiveSettingsSliderAt(float pointerX)
    {
        if (_activeSliderKey == null)
            return;

        SettingsPanelLayout layout = BuildCurrentSettingsLayout(out IReadOnlyList<SettingsCategoryDef> categories, out int catIndex);
        if (categories.Count == 0)
            return;
        IReadOnlyList<SettingsRowDef> rows = categories[catIndex].Rows;
        for (int i = 0; i < rows.Count && i < layout.RowsLayout.Rows.Count; i++)
        {
            if (rows[i].Key == _activeSliderKey && rows[i].IsSlider)
            {
                Rectangle valRect = GetSettingsValueRect(ToRect(layout.RowsLayout.Rows[i]));
                float newVal = SettingsSliderMath.ValueFromDragX(valRect.X, valRect.Width, pointerX, rows[i].SliderMin, rows[i].SliderMax, rows[i].SliderStep);
                rows[i].SetSliderValue!(newVal);
                _activeSliderDirty = true;
                return;
            }
        }
    }

    private static void FlushSliderSave()
    {
        if (!_activeSliderDirty)
            return;
        _activeSliderDirty = false;
        try
        {
            Main.SaveSettings();
            TrySaveMobileConfig();
            SoundEngine.PlaySound(SoundID.MenuTick);
        }
        catch (Exception ex)
        {
            SettingsApply.MarkFailed(ex.Message);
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
                OpenModConfigScreen(allMods: false);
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
                Main.BackgroundEnabled = true;
                Main.UseHeatDistortion = true;
                Main.UseStormEffects = true;
                Lighting.Mode = LightMode.Color;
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
                    if (row.SavesModConfig)
                        TrySaveMobileConfig();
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

    private static void TrySaveMobileConfig()
    {
        try
        {
            MobileConfig cfg = ModContent.GetInstance<MobileConfig>();
            ConfigManagerSaveMethod?.Invoke(null, new object[] { cfg });
        }
        catch (Exception)
        {
        }
    }

    private static void OpenModConfigScreen(bool allMods)
    {
        try
        {
            Type? ifaceType = typeof(ModLoader).Assembly.GetType("Terraria.ModLoader.UI.Interface");
            UserInterface targetUi = Main.gameMenu ? Main.MenuUI : Main.InGameUI;

            if (!allMods && ModLoader.TryGetMod("tModMobile", out Mod mod))
            {
                MobileConfig config = ModContent.GetInstance<MobileConfig>();
                FieldInfo? modConfigField = ifaceType?.GetField("modConfig", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (modConfigField?.GetValue(null) is UIState uiState)
                {
                    MethodInfo? setMod = uiState.GetType().GetMethod("SetMod", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (setMod != null)
                    {
                        setMod.Invoke(uiState, new object[] { mod, config });
                        if (Main.gameMenu)
                            Main.menuMode = 888;
                        targetUi.SetState(uiState);
                        SoundEngine.PlaySound(SoundID.MenuOpen);
                        return;
                    }
                }
            }

            FieldInfo? modConfigListField = ifaceType?.GetField("modConfigList", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (modConfigListField?.GetValue(null) is UIState listState)
            {
                if (Main.gameMenu)
                    Main.menuMode = 888;
                targetUi.SetState(listState);
                SoundEngine.PlaySound(SoundID.MenuOpen);
                return;
            }
        }
        catch (Exception)
        {
        }

        if (!Main.gameMenu)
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
                new("itemtext", "Texto de itens", () => Main.showItemText ? "Ligado" : "Desligado", () => Main.showItemText, () => Main.showItemText = !Main.showItemText),
                new("language", "Idioma", GetCurrentLanguageLabel, () => null, CycleLanguage),
                new("modconfigs", "Configurações de Mods", () => "Abrir", () => null, () => OpenModConfigScreen(allMods: true))
            }),
            new("Áudio", new SettingsRowDef[]
            {
                new("vol_sfx", "Efeitos sonoros", () => $"{MathF.Round(Main.soundVolume * 100f):0}%", () => null,
                    () => Main.soundVolume = Main.soundVolume >= 0.99f ? 0f : MathF.Round(Math.Clamp(Main.soundVolume + 0.1f, 0f, 1f), 2),
                    0f, 1f, 0.01f, () => Main.soundVolume, v => Main.soundVolume = v),
                new("vol_music", "Música", () => $"{MathF.Round(Main.musicVolume * 100f):0}%", () => null,
                    () => Main.musicVolume = Main.musicVolume >= 0.99f ? 0f : MathF.Round(Math.Clamp(Main.musicVolume + 0.1f, 0f, 1f), 2),
                    0f, 1f, 0.01f, () => Main.musicVolume, v => Main.musicVolume = v),
                new("vol_amb", "Ambiente", () => $"{MathF.Round(Main.ambientVolume * 100f):0}%", () => null,
                    () => Main.ambientVolume = Main.ambientVolume >= 0.99f ? 0f : MathF.Round(Math.Clamp(Main.ambientVolume + 0.1f, 0f, 1f), 2),
                    0f, 1f, 0.01f, () => Main.ambientVolume, v => Main.ambientVolume = v)
            }),
            new("Controles", new SettingsRowDef[]
            {
                new("edit_touch", "Editor de Controles Touch", () => "Abrir", () => null, () => { Main.ingameOptionsWindow = false; TouchControlsEditorSystem.OpenEditor(); }),
                new("mod_cfg", "Config do tModMobile", () => "Abrir", () => null, () => OpenModConfigScreen(allMods: false)),
                new("autoswing", "Uso automático", () => cfg.AutoSwingEnabled ? "Ligado" : "Desligado", () => cfg.AutoSwingEnabled, () => cfg.AutoSwingEnabled = !cfg.AutoSwingEnabled, SavesModConfig: true),
                new("stick_mode", "Modo do analógico", () => cfg.MovementStickMode == MovementStickMode.Dynamic ? "Dinâmico" : "Fixo", () => null,
                    () => cfg.MovementStickMode = cfg.MovementStickMode == MovementStickMode.Dynamic ? MovementStickMode.Fixed : MovementStickMode.Dynamic, SavesModConfig: true),
                new("aim_mode", "Modo de mira", () => cfg.AimUseMode switch { AimUseMode.AimOnly => "Só mirar", AimUseMode.AimAndUse => "Mirar e usar", _ => "Por item" }, () => null,
                    () => cfg.AimUseMode = (AimUseMode)(((int)cfg.AimUseMode + 1) % 3), SavesModConfig: true),
                new("hotbar_ori", "Orientação da hotbar", () => cfg.HotbarOrientation == HotbarOrientation.TwoColumns ? "2 colunas" : "Horizontal", () => null,
                    () => cfg.HotbarOrientation = cfg.HotbarOrientation == HotbarOrientation.TwoColumns ? HotbarOrientation.Horizontal : HotbarOrientation.TwoColumns, SavesModConfig: true),
                new("zoom_btns", "Botões de zoom", () => cfg.ShowZoomButtons ? "Ligado" : "Desligado", () => cfg.ShowZoomButtons, () => cfg.ShowZoomButtons = !cfg.ShowZoomButtons, SavesModConfig: true),
                new("vcursor", "Cursor virtual", () => cfg.VirtualCursorFallback ? "Ligado" : "Desligado", () => cfg.VirtualCursorFallback, () => cfg.VirtualCursorFallback = !cfg.VirtualCursorFallback, SavesModConfig: true)
            }),
            new("Vídeo", new SettingsRowDef[]
            {
                new("lighting", "Iluminação", () => Lighting.Mode switch { LightMode.White => "Branca", LightMode.Retro => "Retrô", LightMode.Trippy => "Psicodélica", _ => "Cor" }, () => null,
                    () => Lighting.Mode = (LightMode)(((int)Lighting.Mode + 1) % 4)),
                new("gfx_qual", "Qualidade gráfica", () => Main.gfxQuality >= 0.75f ? "Alta" : (Main.gfxQuality >= 0.4f ? "Média" : "Baixa"), () => null,
                    () => Main.gfxQuality = Main.gfxQuality >= 0.75f ? 0.25f : (Main.gfxQuality >= 0.4f ? 1f : 0.5f)),
                new("bg_enabled", "Planos de fundo", () => Main.BackgroundEnabled ? "Ligado" : "Desligado", () => Main.BackgroundEnabled, () => Main.BackgroundEnabled = !Main.BackgroundEnabled),
                new("wave_qual", "Qualidade das ondas", () => Main.WaveQuality switch { 0 => "Desligado", 1 => "Baixa", 2 => "Média", _ => "Alta" }, () => null,
                    () => Main.WaveQuality = (Main.WaveQuality + 1) % 4),
                new("frame_skip", "Pulo de quadros", () => Main.FrameSkipMode switch { FrameSkipMode.On => "Ligado", FrameSkipMode.Subtle => "Sutil", _ => "Desligado" }, () => null,
                    () => Main.FrameSkipMode = (FrameSkipMode)(((int)Main.FrameSkipMode + 1) % 3))
            }),
            new("Interface", new SettingsRowDef[]
            {
                new("ui_scale", "Escala da UI", () => $"{Main.UIScale:0.00}×", () => null,
                    () => SetVanillaUiScale(Main.UIScale >= 1.95f ? 0.5f : MathF.Round(Main.UIScale + 0.1f, 2)),
                    0.5f, 2.0f, 0.05f, () => Main.UIScale, SetVanillaUiScale),
                new("map_enabled", "Minimapa e mapa", () => Main.mapEnabled ? "Ligado" : "Desligado", () => Main.mapEnabled, () => Main.mapEnabled = !Main.mapEnabled),
                new("map_style", "Estilo do mapa", () => Main.mapStyle switch { 1 => "Minimapa", 2 => "Sobreposto", _ => "Desligado" }, () => null,
                    () => Main.mapStyle = (Main.mapStyle + 1) % 3),
                new("opaque_tip", "Caixa opaca em dicas", () => Main.SettingsEnabled_OpaqueBoxBehindTooltips ? "Ligado" : "Desligado", () => Main.SettingsEnabled_OpaqueBoxBehindTooltips,
                    () => Main.SettingsEnabled_OpaqueBoxBehindTooltips = !Main.SettingsEnabled_OpaqueBoxBehindTooltips),
                new("armor_rev", "Inverter bônus de armadura", () => Main.ReversedUpDownArmorSetBonuses ? "Ligado" : "Desligado", () => Main.ReversedUpDownArmorSetBonuses,
                    () => Main.ReversedUpDownArmorSetBonuses = !Main.ReversedUpDownArmorSetBonuses)
            }),
            new("Cursor", new SettingsRowDef[]
            {
                new("opacity", "Opacidade dos controles", () => $"{MathF.Round(cfg.ControlsOpacity * 100f):0}%", () => null,
                    () => cfg.ControlsOpacity = cfg.ControlsOpacity >= 0.99f ? 0.25f : MathF.Round(Math.Clamp(cfg.ControlsOpacity + 0.1f, 0.2f, 1f), 2),
                    0.2f, 1f, 0.05f, () => cfg.ControlsOpacity, v => cfg.ControlsOpacity = v, SavesModConfig: true),
                new("scale", "Escala dos controles", () => $"{cfg.ControlsScale:0.00}×", () => null,
                    () => cfg.ControlsScale = cfg.ControlsScale >= 1.70f ? 0.75f : MathF.Round(Math.Clamp(cfg.ControlsScale + 0.1f, 0.75f, 1.75f), 2),
                    0.75f, 1.75f, 0.05f, () => cfg.ControlsScale, v => cfg.ControlsScale = v, SavesModConfig: true),
                new("cursor_color", "Cor do cursor", () => $"#{Main.mouseColor.R:X2}{Main.mouseColor.G:X2}{Main.mouseColor.B:X2}", () => null, CycleCursorColor),
                new("thick_mouse", "Borda grossa do cursor", () => Main.ThickMouse ? "Ligado" : "Desligado", () => Main.ThickMouse, ToggleThickMouse)
            }),
            new("Efeitos", new SettingsRowDef[]
            {
                new("heat_dist", "Distorção de calor", () => Main.UseHeatDistortion ? "Ligado" : "Desligado", () => Main.UseHeatDistortion, () => Main.UseHeatDistortion = !Main.UseHeatDistortion),
                new("storm_fx", "Efeitos de tempestade", () => Main.UseStormEffects ? "Ligado" : "Desligado", () => Main.UseStormEffects, () => Main.UseStormEffects = !Main.UseStormEffects),
                new("tile_sway", "Balanço de blocos ao vento", () => Main.SettingsEnabled_TilesSwayInWind ? "Ligado" : "Desligado", () => Main.SettingsEnabled_TilesSwayInWind,
                    () => Main.SettingsEnabled_TilesSwayInWind = !Main.SettingsEnabled_TilesSwayInWind),
                new("miner_wob", "Oscilação ao minerar", () => Main.SettingsEnabled_MinersWobble ? "Ligado" : "Desligado", () => Main.SettingsEnabled_MinersWobble,
                    () => Main.SettingsEnabled_MinersWobble = !Main.SettingsEnabled_MinersWobble)
            }),
            new("Avançado", new SettingsRowDef[]
            {
                new("margin_h", "Margem horizontal", () => $"{cfg.SafeMarginHorizontalPercent:0.0}%", () => null,
                    () => cfg.SafeMarginHorizontalPercent = cfg.SafeMarginHorizontalPercent >= 14.5f ? 0f : cfg.SafeMarginHorizontalPercent + 1f,
                    0f, 15f, 0.5f, () => cfg.SafeMarginHorizontalPercent, v => cfg.SafeMarginHorizontalPercent = v, SavesModConfig: true),
                new("margin_v", "Margem vertical", () => $"{cfg.SafeMarginVerticalPercent:0.0}%", () => null,
                    () => cfg.SafeMarginVerticalPercent = cfg.SafeMarginVerticalPercent >= 14.5f ? 0f : cfg.SafeMarginVerticalPercent + 1f,
                    0f, 15f, 0.5f, () => cfg.SafeMarginVerticalPercent, v => cfg.SafeMarginVerticalPercent = v, SavesModConfig: true),
                new("long_press", "Tempo de toque longo", () => $"{cfg.LongPressMs} ms", () => null,
                    () => cfg.LongPressMs = cfg.LongPressMs >= 950 ? 200 : cfg.LongPressMs + 50,
                    200f, 1000f, 25f, () => cfg.LongPressMs, v => cfg.LongPressMs = (int)MathF.Round(v), SavesModConfig: true),
                new("diag", "Sobreposição diagnóstica", () => cfg.ShowDiagnosticOverlay ? "Ligado" : "Desligado", () => cfg.ShowDiagnosticOverlay,
                    () => cfg.ShowDiagnosticOverlay = !cfg.ShowDiagnosticOverlay, SavesModConfig: true)
            })
        };
    }

    private static string GetCurrentLanguageLabel()
    {
        try
        {
            GameCulture? active = LanguageManager.Instance?.ActiveCulture;
            if (active != null)
                return active.Name;
        }
        catch (Exception)
        {
        }
        return "en-US";
    }

    private static void CycleLanguage()
    {
        try
        {
            GameCulture active = LanguageManager.Instance.ActiveCulture;
            int idx = -1;
            for (int i = 0; i < SupportedCultures.Length; i++)
            {
                if (GameCulture.FromCultureName(SupportedCultures[i])?.LegacyId == active.LegacyId)
                {
                    idx = i;
                    break;
                }
            }
            GameCulture next = GameCulture.FromCultureName(SupportedCultures[(idx + 1) % SupportedCultures.Length]);
            if (next != null)
                LanguageManager.Instance.SetLanguage(next);
        }
        catch (Exception)
        {
        }
    }

    private static void CycleCursorColor()
    {
        int idx = 0;
        for (int i = 0; i < CursorColorPresets.Length; i++)
        {
            if (CursorColorPresets[i] == Main.mouseColor)
            {
                idx = (i + 1) % CursorColorPresets.Length;
                break;
            }
        }
        Main.mouseColor = CursorColorPresets[idx];
        Main.cursorColor = Main.mouseColor;
    }

    private static void SetVanillaUiScale(float value)
    {
        float clamped = Math.Clamp(value, 0.5f, 2.0f);
        Main.UIScale = clamped;
        FieldInfo? field = typeof(Main).GetField("UIScaleWanted", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            ?? typeof(Main).GetField("_uiScaleWanted", BindingFlags.Static | BindingFlags.NonPublic);
        field?.SetValue(null, clamped);
    }

    private static void ToggleThickMouse()
    {
        FieldInfo? field = typeof(Main).GetField("thickMouse", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        if (field != null)
        {
            bool current = (bool)(field.GetValue(null) ?? false);
            field.SetValue(null, !current);
            return;
        }

        PropertyInfo? prop = typeof(Main).GetProperty("ThickMouse", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        if (prop != null && prop.CanWrite)
            prop.SetValue(null, !Main.ThickMouse);
    }

    private static void DrawWorldLoad(SpriteBatch spriteBatch, Texture2D atlas, DynamicSpriteFont font)
    {
        WorldLoadLayout layout = BuildCurrentWorldLoadLayout(out WorldLoadSnapshot snapshot);
        float s = TouchEngineSystem.CurrentResponsiveScale;
        Rectangle whiteSrc = WhiteSrc();

        int sw = Math.Max(1, Main.screenWidth);
        int sh = Math.Max(1, Main.screenHeight);
        spriteBatch.Draw(atlas, new Rectangle(0, 0, sw, sh), whiteSrc, new Color(10, 13, 18) * 0.60f);

        Rectangle panelRect = ToRect(layout.PanelRect);
        VanillaUiAssets.DrawVanillaPanel(spriteBatch, panelRect, new Color(43, 56, 102) * 0.94f, Color.White, inner: false, fallbackScale: s);

        DynamicSpriteFont titleFont = FontAssets.DeathText?.Value ?? font;
        string stageText = string.IsNullOrWhiteSpace(snapshot.StageMessage)
            ? (snapshot.IsGenerating ? "Gerando mundo…" : "Carregando mundo…")
            : snapshot.StageMessage;
        DrawCenteredLabel(spriteBatch, titleFont, stageText, ToRect(layout.StageTextRect), new Color(255, 232, 160), layout.TextScale * 0.65f, outline: true);

        if (layout.OverallBarRect.HasValue && snapshot.OverallProgress.HasValue)
            DrawProgressBar(spriteBatch, atlas, font, whiteSrc, ToRect(layout.OverallBarRect.Value), snapshot.OverallProgress.Value, new Color(74, 144, 226), s);

        if (layout.StageBarRect.HasValue && snapshot.StageProgress.HasValue)
            DrawProgressBar(spriteBatch, atlas, font, whiteSrc, ToRect(layout.StageBarRect.Value), snapshot.StageProgress.Value, new Color(245, 197, 66), s);

        if (layout.TipTextRect.HasValue && !string.IsNullOrWhiteSpace(snapshot.TipText))
            DrawCenteredLabel(spriteBatch, font, snapshot.TipText, ToRect(layout.TipTextRect.Value), new Color(230, 238, 250), layout.ButtonTextScale * 0.85f, outline: true);

        string cancelLabel = SafeMenuText(51, "Cancelar");
        bool isPressed = TapTracker.ActiveId == "menu:worldload:cancel";
        DrawFooterButton(spriteBatch, font, ToRect(layout.CancelButtonRect), cancelLabel, isPressed, layout.ButtonTextScale, s);
    }

    private static void DrawProgressBar(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        DynamicSpriteFont font,
        Rectangle whiteSrc,
        Rectangle barRect,
        float progress,
        Color fillColor,
        float s)
    {
        if (barRect.Width <= 4 || barRect.Height <= 4)
            return;

        VanillaUiAssets.DrawVanillaPanel(spriteBatch, barRect, new Color(18, 24, 42) * 0.92f, new Color(215, 225, 240), inner: true, fallbackScale: s * 0.8f);
        float clamped = Math.Clamp(progress, 0f, 1f);
        int fillW = (int)MathF.Round((barRect.Width - 6) * clamped);
        if (fillW > 0)
            spriteBatch.Draw(atlas, new Rectangle(barRect.X + 3, barRect.Y + 3, fillW, Math.Max(1, barRect.Height - 6)), whiteSrc, fillColor);

        DrawCenteredLabel(spriteBatch, font, $"{MathF.Round(clamped * 100f):0}%", barRect, Color.White, Math.Clamp(0.65f * s, 0.45f, 1.1f), outline: true);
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

        string tip = GetRotatingLoadingTip();
        return new WorldLoadSnapshot(generating, stageMsg, overall, stage, tip, hasError);
    }

    private static string GetRotatingLoadingTip()
    {
        if (_loadingTips == null)
        {
            try
            {
                _loadingTips = Language.FindAll(Lang.CreateDialogFilter("LoadingTips_Default."));
                if (_loadingTips == null || _loadingTips.Length == 0)
                    _loadingTips = Language.FindAll(Lang.CreateDialogFilter("LoadingTips_"));
            }
            catch (Exception)
            {
                _loadingTips = Array.Empty<LocalizedText>();
            }
        }

        if (_loadingTips.Length == 0)
            return string.Empty;

        long now = Environment.TickCount64;
        if (_lastLoadingTipSwapMs == 0 || now - _lastLoadingTipSwapMs >= 5000)
        {
            _lastLoadingTipSwapMs = now;
            _loadingTipIndex = (_loadingTipIndex + 1) % _loadingTips.Length;
        }

        return _loadingTips[_loadingTipIndex]?.Value ?? string.Empty;
    }

    private static void DrawSelectPanel(SpriteBatch spriteBatch, Texture2D atlas, DynamicSpriteFont font, MenuScreenKind kind)
    {
        bool isPlayer = kind == MenuScreenKind.CharacterSelect;
        bool isWorld = !isPlayer;
        int? itemCount = isPlayer ? Main.PlayerList?.Count : Main.WorldList?.Count;
        SelectPanelLayout layout = BuildCurrentSelectLayout(kind);
        float s = TouchEngineSystem.CurrentResponsiveScale;
        Rectangle whiteSrc = WhiteSrc();

        int sw = Math.Max(1, Main.screenWidth);
        int sh = Math.Max(1, Main.screenHeight);
        spriteBatch.Draw(atlas, new Rectangle(0, 0, sw, sh), whiteSrc, new Color(10, 13, 18) * 0.56f);

        Rectangle panelRect = ToRect(layout.PanelRect);
        VanillaUiAssets.DrawVanillaPanel(spriteBatch, panelRect, new Color(43, 56, 102) * 0.94f, Color.White, inner: false, fallbackScale: s);

        DynamicSpriteFont titleFont = FontAssets.DeathText?.Value ?? font;
        Rectangle plaqueRect = ToRect(layout.TitlePlaqueRect);
        VanillaUiAssets.DrawVanillaPanel(spriteBatch, plaqueRect, new Color(56, 73, 134) * 0.98f, Color.White, inner: false, fallbackScale: s);
        string title = isPlayer ? "Selecionar Personagem" : "Selecionar Mundo";
        DrawCenteredLabel(spriteBatch, titleFont, title, plaqueRect, new Color(255, 232, 160), layout.ButtonTextScale * 0.72f, outline: true);

        string activeId = TapTracker.ActiveId;
        Rectangle vpRect = ToRect(layout.ListViewport);
        VanillaUiAssets.DrawVanillaPanel(spriteBatch, vpRect, new Color(18, 22, 34) * 0.65f, Color.White, inner: true, fallbackScale: s);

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
                if (cardRect.Width <= 0 || cardRect.Height < 18)
                    continue;

                SelectCardActionSlots actions = MobileMenuLayout.ComputeSelectCardActions(slot, isWorld, s, layout.ListViewport);
                bool isSelected = slot.Index == _selectedIndex;
                bool isRowPressed = activeId == $"menu:select:row:{slot.Index}";
                Color cardBg = isSelected
                    ? new Color(78, 101, 170) * 0.94f
                    : (isRowPressed ? new Color(64, 82, 144) * 0.90f : new Color(46, 61, 114) * 0.86f);
                Color cardBorder = isSelected ? new Color(245, 197, 66) : Color.White * 0.88f;
                VanillaUiAssets.DrawVanillaPanel(spriteBatch, cardRect, cardBg, cardBorder, inner: false, fallbackScale: s);

                Rectangle portraitRect = ToRect(actions.PortraitRect);
                if (portraitRect.Width >= 20 && portraitRect.Height >= 20)
                {
                    if (isPlayer)
                    {
                        DrawPlayerPortrait(spriteBatch, Main.PlayerList?[slot.Index]?.Player, portraitRect, s);
                    }
                    else
                    {
                        VanillaUiAssets.DrawVanillaPanel(spriteBatch, portraitRect, new Color(22, 29, 52) * 0.92f, cardBorder, inner: true, fallbackScale: s * 0.7f);
                        VanillaUiAssets.DrawIconTexture(spriteBatch, VanillaUiAssets.GetWorldBiomeIcon(Main.WorldList?[slot.Index]), portraitRect, Color.White, padding: 6f * s);
                    }
                }

                Rectangle textRect = ToRect(actions.ContentTextRect);
                if (textRect.Width >= 32 && textRect.Height >= 18)
                {
                    string name = isPlayer ? GetPlayerName(slot.Index) : GetWorldName(slot.Index);
                    float nameScale = Math.Clamp(layout.ButtonTextScale * 0.92f, 0.45f, 1.45f);
                    string clippedName = EllipsizeToWidth(font, name, nameScale, textRect.Width);
                    HudAtlas.DrawLabel(spriteBatch, font, clippedName, new Vector2(textRect.X, textRect.Y + 2), isSelected ? new Color(255, 232, 160) : Color.White, nameScale, outline: true);

                    int line2Y = textRect.Y + (int)(font.LineSpacing * nameScale) + 4;
                    if (line2Y + 14 < textRect.Bottom)
                    {
                        if (isPlayer)
                            DrawPlayerMetaRow(spriteBatch, font, Main.PlayerList?[slot.Index], textRect.X, line2Y, textRect.Width, layout.ButtonTextScale * 0.74f, s);
                        else
                        {
                            string meta = GetWorldMeta(slot.Index);
                            float metaScale = Math.Clamp(layout.ButtonTextScale * 0.72f, 0.4f, 1.15f);
                            string clippedMeta = EllipsizeToWidth(font, meta, metaScale, textRect.Width);
                            HudAtlas.DrawLabel(spriteBatch, font, clippedMeta, new Vector2(textRect.X, line2Y), new Color(215, 225, 240), metaScale, outline: false);
                        }
                    }

                    int divY = (int)actions.PlayRect.Y - (int)(4 * s);
                    if (divY > line2Y + 10)
                        VanillaUiAssets.DrawDivider(spriteBatch, new Rectangle(textRect.X, divY, textRect.Width, Math.Max(2, (int)(3 * s))), Color.White * 0.45f);
                }

                FileData? fileData = isPlayer ? Main.PlayerList?[slot.Index] : Main.WorldList?[slot.Index];
                bool isFav = fileData?.IsFavorite ?? false;
                bool isCloud = fileData?.IsCloudSave ?? false;

                DrawIconActionButton(spriteBatch, font, ToRect(actions.PlayRect), VanillaUiAssets.ButtonPlay, ">", activeId == $"menu:select:play:{slot.Index}", new Color(40, 128, 68), s);
                DrawIconActionButton(spriteBatch, font, ToRect(actions.FavoriteRect), isFav ? VanillaUiAssets.ButtonFavoriteActive : VanillaUiAssets.ButtonFavoriteInactive, isFav ? "★" : "☆", activeId == $"menu:select:fav:{slot.Index}", isFav ? new Color(180, 140, 30) : new Color(42, 54, 96), s);
                DrawIconActionButton(spriteBatch, font, ToRect(actions.CloudRect), isCloud ? VanillaUiAssets.ButtonCloudActive : VanillaUiAssets.ButtonCloudInactive, "☁", activeId == $"menu:select:cloud:{slot.Index}", isCloud ? new Color(56, 124, 180) : new Color(42, 54, 96), s);
                DrawIconActionButton(spriteBatch, font, ToRect(actions.RenameRect), VanillaUiAssets.ButtonRename, "Aa", activeId == $"menu:select:rename:{slot.Index}", new Color(42, 54, 96), s);
                if (isWorld)
                    DrawIconActionButton(spriteBatch, font, ToRect(actions.SeedRect), VanillaUiAssets.ButtonSeed, "#", activeId == $"menu:select:seed:{slot.Index}", new Color(42, 54, 96), s);

                bool confirmDel = _pendingDeleteIndex == slot.Index && Environment.TickCount64 < _pendingDeleteExpiresMs;
                DrawIconActionButton(spriteBatch, font, ToRect(actions.DeleteRect), confirmDel ? null : VanillaUiAssets.ButtonDelete, confirmDel ? "OK?" : "X", activeId == $"menu:select:delete:{slot.Index}" || confirmDel, confirmDel ? new Color(210, 48, 60) : new Color(150, 44, 58), s);
            }
        }

        if (!string.IsNullOrEmpty(_selectStatusText) && Environment.TickCount64 < _selectStatusExpiresMs)
        {
            var toastRect = new Rectangle(panelRect.X + 20, plaqueRect.Bottom + 2, panelRect.Width - 40, (int)(26 * s));
            DrawCenteredLabel(spriteBatch, font, _selectStatusText, toastRect, new Color(255, 224, 125), layout.ButtonTextScale * 0.72f, outline: true);
        }

        DrawFooterButton(spriteBatch, font, ToRect(layout.BackButtonRect), "Voltar", activeId == "menu:select:back", layout.ButtonTextScale, s);
        string createLabel = isPlayer ? "Criar personagem" : "Criar mundo";
        DrawFooterButton(spriteBatch, font, ToRect(layout.CreateButtonRect), createLabel, activeId == "menu:select:create", layout.ButtonTextScale, s);
    }

    private static void DrawPlayerPortrait(SpriteBatch spriteBatch, Player? player, Rectangle portraitRect, float s)
    {
        Texture2D? bg = VanillaUiAssets.PlayerBackground;
        if (bg != null)
            spriteBatch.Draw(bg, portraitRect, Color.White);
        else
            VanillaUiAssets.DrawVanillaPanel(spriteBatch, portraitRect, new Color(24, 32, 58) * 0.92f, Color.White, inner: true, fallbackScale: s * 0.7f);

        if (player == null)
            return;

        Vector2 savedPos = player.position;
        Vector2 savedVel = player.velocity;
        int savedDir = player.direction;
        try
        {
            float drawScale = Math.Clamp(portraitRect.Height / 62f, 0.7f, 1.8f);
            Vector2 drawPos = new(
                Main.screenPosition.X + portraitRect.X + portraitRect.Width * 0.5f - player.width * 0.5f * drawScale,
                Main.screenPosition.Y + portraitRect.Y + portraitRect.Height * 0.5f - player.height * 0.5f * drawScale);
            player.direction = 1;
            player.velocity = Vector2.Zero;
            Main.PlayerRenderer.DrawPlayer(Main.Camera, player, drawPos, 0f, Vector2.Zero, 0f, drawScale);
        }
        catch (Exception)
        {
        }
        finally
        {
            player.position = savedPos;
            player.velocity = savedVel;
            player.direction = savedDir;
        }
    }

    private static void DrawPlayerMetaRow(
        SpriteBatch spriteBatch,
        DynamicSpriteFont font,
        PlayerFileData? data,
        int x,
        int y,
        int maxWidth,
        float scale,
        float s)
    {
        Player? p = data?.Player;
        if (p == null)
            return;

        float textScale = Math.Clamp(scale, 0.42f, 1.15f);
        int iconSize = Math.Max(14, (int)(18 * s));
        int curX = x;

        Texture2D? heart = TextureAssets.Heart?.Value;
        if (heart != null)
        {
            spriteBatch.Draw(heart, new Rectangle(curX, y + 1, iconSize, iconSize), Color.White);
            curX += iconSize + 3;
        }
        string hpText = $"{p.statLifeMax}";
        HudAtlas.DrawLabel(spriteBatch, font, hpText, new Vector2(curX, y), new Color(255, 160, 170), textScale, outline: true);
        curX += (int)(font.MeasureString(hpText).X * textScale) + 10;

        Texture2D? mana = TextureAssets.Mana?.Value;
        if (mana != null)
        {
            spriteBatch.Draw(mana, new Rectangle(curX, y + 1, iconSize, iconSize), Color.White);
            curX += iconSize + 3;
        }
        string mpText = $"{p.statManaMax}";
        HudAtlas.DrawLabel(spriteBatch, font, mpText, new Vector2(curX, y), new Color(150, 200, 255), textScale, outline: true);
        curX += (int)(font.MeasureString(mpText).X * textScale) + 12;

        string diff = p.difficulty switch
        {
            1 => "Médio",
            2 => "Hardcore",
            3 => "Jornada",
            _ => "Clássico"
        };
        string playTime = string.Empty;
        if (data != null)
        {
            try
            {
                TimeSpan t = data.GetPlayTime();
                playTime = $" · {(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
            }
            catch (Exception)
            {
            }
        }

        string rest = EllipsizeToWidth(font, $"{diff}{playTime}", textScale, Math.Max(20f, x + maxWidth - curX));
        HudAtlas.DrawLabel(spriteBatch, font, rest, new Vector2(curX, y), new Color(215, 225, 240), textScale, outline: false);
    }

    private static void DrawIconActionButton(
        SpriteBatch spriteBatch,
        DynamicSpriteFont font,
        Rectangle rect,
        Texture2D? icon,
        string fallbackText,
        bool isPressed,
        Color bgColor,
        float s)
    {
        if (rect.Width < 16 || rect.Height < 16)
            return;

        Color bg = isPressed ? Color.Lerp(bgColor, Color.White, 0.25f) : bgColor * 0.90f;
        Color border = isPressed ? new Color(245, 197, 66) : Color.White * 0.85f;
        VanillaUiAssets.DrawVanillaPanel(spriteBatch, rect, bg, border, inner: false, fallbackScale: s * 0.7f);
        if (icon != null)
            VanillaUiAssets.DrawIconTexture(spriteBatch, icon, rect, Color.White, padding: 5f * s);
        else
            DrawCenteredLabel(spriteBatch, font, fallbackText, rect, Color.White, Math.Clamp(0.65f * s, 0.4f, 1.0f), outline: true);
    }

    private static void DrawFooterButton(
        SpriteBatch spriteBatch,
        DynamicSpriteFont font,
        Rectangle rect,
        string label,
        bool isPressed,
        float textScale,
        float s)
    {
        if (rect.Width <= 0 || rect.Height <= 0)
            return;

        Color bg = (isPressed ? new Color(84, 108, 178) : new Color(56, 73, 134)) * 0.94f;
        Color border = isPressed ? new Color(245, 197, 66) : Color.White;
        VanillaUiAssets.DrawVanillaPanel(spriteBatch, rect, bg, border, inner: false, fallbackScale: s);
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
        float s = TouchEngineSystem.CurrentResponsiveScale;
        RectF safe = TouchEngineSystem.CurrentSafeArea;

        // Draw real Terraria / tModLoader logo above the button column.
        Texture2D? logo = null;
        try
        {
            logo = MenuLoader.CurrentMenu?.Logo?.Value ?? TextureAssets.Logo?.Value;
        }
        catch (Exception)
        {
            logo = TextureAssets.Logo?.Value;
        }

        if (logo != null)
        {
            float availH = MathF.Max(48f, layout.ColumnViewport.Y - safe.Y - 12f * s);
            float availW = MathF.Max(160f, safe.Width * 0.72f);
            float logoScale = MathF.Min(availW / MathF.Max(1f, logo.Width), availH / MathF.Max(1f, logo.Height));
            logoScale = Math.Clamp(logoScale, 0.25f, 1.35f);
            float rotation = MathF.Sin(Main.GlobalTimeWrappedHourly * 1.2f) * 0.025f;
            Vector2 center = new(safe.X + safe.Width * 0.5f, safe.Y + availH * 0.52f);
            Vector2 origin = new(logo.Width * 0.5f, logo.Height * 0.5f);
            spriteBatch.Draw(logo, center, null, Color.White, rotation, origin, logoScale, SpriteEffects.None, 0f);
        }

        DynamicSpriteFont titleFont = FontAssets.DeathText?.Value ?? font;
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
            Color bg = isPressed ? new Color(84, 108, 178) * 0.94f : new Color(46, 61, 114) * 0.84f;
            Color border = isPressed ? new Color(245, 197, 66) : Color.White * 0.90f;
            VanillaUiAssets.DrawVanillaPanel(spriteBatch, clipped, bg, border, inner: false, fallbackScale: s);

            string label = entries[slot.Index].Label;
            Color textColor = isPressed ? new Color(255, 224, 125) : new Color(242, 246, 252);
            DrawCenteredLabel(spriteBatch, titleFont, label, clipped, textColor, layout.TextScale * 0.62f, outline: true);
        }

        // Draw Terraria/tModLoader version text in bottom-left safe area.
        string version = Main.versionNumber ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(version))
        {
            float vScale = Math.Clamp(0.68f * s, 0.45f, 1.0f);
            HudAtlas.DrawLabel(spriteBatch, font, version, new Vector2(safe.X + 8, safe.Bottom - font.LineSpacing * vScale - 4), Color.White * 0.88f, vScale, outline: true);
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

    private static int GetInterfaceMenuId(string fieldName, int fallback)
    {
        try
        {
            Type? ifaceType = typeof(ModLoader).Assembly.GetType("Terraria.ModLoader.UI.Interface");
            FieldInfo? field = ifaceType?.GetField(fieldName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (field?.GetValue(null) is int id)
                return id;
        }
        catch (Exception)
        {
        }
        return fallback;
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
            Main.menuMode = GetInterfaceMenuId("modsMenuID", 10000);
        }),
        new("Mod Browser", () =>
        {
            SoundEngine.PlaySound(SoundID.MenuOpen);
            Main.menuMode = GetInterfaceMenuId("modBrowserID", 10007);
        }),
        new("Workshop", () =>
        {
            SoundEngine.PlaySound(SoundID.MenuOpen);
            Main.menuMode = 888;
            Main.MenuUI.SetState(new UIWorkshopHub(null));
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

    private static void ShowSelectStatus(string message, long durationMs = 2600)
    {
        _selectStatusText = message;
        _selectStatusExpiresMs = Environment.TickCount64 + durationMs;
    }

    private static void ExecuteSelectAction(MenuScreenKind kind, string confirmedId)
    {
        bool isPlayer = kind == MenuScreenKind.CharacterSelect;
        if (confirmedId == "menu:select:back")
        {
            _isTransitioning = true;
            SoundEngine.PlaySound(SoundID.MenuClose);
            if (!InvokeNativeFooterButton(isCreate: false))
            {
                if (!isPlayer)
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
            int count = isPlayer ? (Main.PlayerList?.Count ?? 0) : (Main.WorldList?.Count ?? 0);
            if (rowIndex >= 0 && rowIndex < count)
            {
                _selectedIndex = rowIndex;
                _pendingDeleteIndex = -1;
                SoundEngine.PlaySound(SoundID.MenuTick);
            }
            return;
        }

        if (confirmedId.StartsWith("menu:select:play:", StringComparison.Ordinal) &&
            int.TryParse(confirmedId.AsSpan("menu:select:play:".Length), out int playIndex))
        {
            if (isPlayer && Main.PlayerList != null && playIndex >= 0 && playIndex < Main.PlayerList.Count)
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
            else if (!isPlayer && Main.WorldList != null && playIndex >= 0 && playIndex < Main.WorldList.Count)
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

        if (confirmedId.StartsWith("menu:select:fav:", StringComparison.Ordinal) &&
            int.TryParse(confirmedId.AsSpan("menu:select:fav:".Length), out int favIndex))
        {
            FileData? data = isPlayer ? GetPlayerData(favIndex) : GetWorldData(favIndex);
            if (data != null)
            {
                data.ToggleFavorite();
                SortSelectList(isPlayer);
                SoundEngine.PlaySound(SoundID.MenuTick);
                ShowSelectStatus(data.IsFavorite ? "Adicionado aos favoritos." : "Removido dos favoritos.");
            }
            return;
        }

        if (confirmedId.StartsWith("menu:select:cloud:", StringComparison.Ordinal) &&
            int.TryParse(confirmedId.AsSpan("menu:select:cloud:".Length), out int cloudIndex))
        {
            FileData? data = isPlayer ? GetPlayerData(cloudIndex) : GetWorldData(cloudIndex);
            if (data != null)
            {
                if (SocialAPI.Cloud == null)
                {
                    ShowSelectStatus("Nuvem indisponível neste dispositivo.");
                    return;
                }

                try
                {
                    if (data.IsCloudSave)
                        data.MoveToLocal();
                    else
                        data.MoveToCloud();
                    SoundEngine.PlaySound(SoundID.MenuTick);
                    ShowSelectStatus(data.IsCloudSave ? "Movido para a nuvem." : "Movido para local.");
                }
                catch (Exception)
                {
                    ShowSelectStatus("Falha ao mover arquivo.");
                }
            }
            return;
        }

        if (confirmedId.StartsWith("menu:select:rename:", StringComparison.Ordinal) &&
            int.TryParse(confirmedId.AsSpan("menu:select:rename:".Length), out int renameIndex))
        {
            FileData? data = isPlayer ? GetPlayerData(renameIndex) : GetWorldData(renameIndex);
            if (data != null)
            {
                UIState returnState = Main.MenuUI.CurrentState;
                var kb = new UIVirtualKeyboard(
                    isPlayer ? "Renomear personagem" : "Renomear mundo",
                    data.Name ?? string.Empty,
                    newName =>
                    {
                        if (!string.IsNullOrWhiteSpace(newName))
                        {
                            try
                            {
                                string trimmed = newName.Trim();
                                MethodInfo? rename = data.GetType().GetMethod("Rename", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(string) }, null);
                                if (rename != null)
                                    rename.Invoke(data, new object[] { trimmed });
                                else
                                    ShowSelectStatus("Renomear indisponível para este arquivo.");
                            }
                            catch (Exception)
                            {
                                ShowSelectStatus("Falha ao renomear arquivo.");
                            }
                        }
                        Main.MenuUI.SetState(returnState);
                    },
                    () => Main.MenuUI.SetState(returnState),
                    inputMode: 0,
                    allowEmpty: false);
                kb.SetMaxInputLength(isPlayer ? 20 : 27);
                Main.MenuUI.SetState(kb);
                SoundEngine.PlaySound(SoundID.MenuOpen);
            }
            return;
        }

        if (!isPlayer &&
            confirmedId.StartsWith("menu:select:seed:", StringComparison.Ordinal) &&
            int.TryParse(confirmedId.AsSpan("menu:select:seed:".Length), out int seedIndex))
        {
            WorldFileData? world = GetWorldData(seedIndex);
            if (world != null)
            {
                try
                {
                    string seed = world.GetFullSeedText();
                    Platform.Get<IClipboard>().Value = seed;
                    SoundEngine.PlaySound(SoundID.MenuTick);
                    ShowSelectStatus($"Semente copiada: {seed}");
                }
                catch (Exception)
                {
                    ShowSelectStatus("Não foi possível copiar a semente.");
                }
            }
            return;
        }

        if (confirmedId.StartsWith("menu:select:delete:", StringComparison.Ordinal) &&
            int.TryParse(confirmedId.AsSpan("menu:select:delete:".Length), out int delIndex))
        {
            FileData? data = isPlayer ? GetPlayerData(delIndex) : GetWorldData(delIndex);
            if (data == null)
                return;

            if (data.IsFavorite)
            {
                SoundEngine.PlaySound(SoundID.MenuTick);
                ShowSelectStatus("Desfavorite antes de excluir.");
                return;
            }

            if (_pendingDeleteIndex == delIndex && Environment.TickCount64 < _pendingDeleteExpiresMs)
            {
                _pendingDeleteIndex = -1;
                try
                {
                    if (isPlayer)
                    {
                        MethodInfo? erasePlayer = typeof(Main).GetMethod("ErasePlayer", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                        if (erasePlayer != null)
                            erasePlayer.Invoke(null, new object[] { delIndex });
                        else
                            FileUtilities.Delete(data.Path, data.IsCloudSave);
                        Main.LoadPlayers();
                    }
                    else
                    {
                        MethodInfo? eraseWorld = typeof(Main).GetMethod("EraseWorld", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                        if (eraseWorld != null)
                            eraseWorld.Invoke(null, new object[] { delIndex });
                        else
                            FileUtilities.Delete(data.Path, data.IsCloudSave);
                        Main.LoadWorlds();
                    }
                    SoundEngine.PlaySound(SoundID.MenuClose);
                    ShowSelectStatus(isPlayer ? "Personagem excluído." : "Mundo excluído.");
                }
                catch (Exception)
                {
                    ShowSelectStatus("Falha ao excluir.");
                }
                return;
            }

            _pendingDeleteIndex = delIndex;
            _pendingDeleteExpiresMs = Environment.TickCount64 + 4000;
            SoundEngine.PlaySound(SoundID.MenuTick);
            ShowSelectStatus("Toque novamente na lixeira para confirmar.");
        }
    }

    private static void SortSelectList(bool isPlayer)
    {
        if (isPlayer && Main.PlayerList != null)
            Main.PlayerList.Sort((a, b) => b.IsFavorite.CompareTo(a.IsFavorite) != 0 ? b.IsFavorite.CompareTo(a.IsFavorite) : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        else if (!isPlayer && Main.WorldList != null)
            Main.WorldList.Sort((a, b) => b.IsFavorite.CompareTo(a.IsFavorite) != 0 ? b.IsFavorite.CompareTo(a.IsFavorite) : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
    }

    private static PlayerFileData? GetPlayerData(int index) =>
        Main.PlayerList != null && index >= 0 && index < Main.PlayerList.Count ? Main.PlayerList[index] : null;

    private static WorldFileData? GetWorldData(int index) =>
        Main.WorldList != null && index >= 0 && index < Main.WorldList.Count ? Main.WorldList[index] : null;

    #region Creation Screens (Character & World)

    private static void EnsureCreationStateInitialized()
    {
        UIState? state = Main.MenuUI?.CurrentState;
        if (ReferenceEquals(state, _lastCreationState))
            return;

        _lastCreationState = state;
        _activeCharSlider = -1;

        if (state is UIWorldCreation)
        {
            _worldCreateName = string.IsNullOrWhiteSpace(Main.worldName) ? "Novo Mundo" : Main.worldName;
            _worldCreateSeed = string.Empty;
            _worldCreateSize = 1;
            _worldCreateDifficulty = 0;
            _worldCreateEvil = 0;
        }
    }

    private static Player? GetCharCreationPlayer()
    {
        if (Main.MenuUI?.CurrentState is not UICharacterCreation cc)
            return null;

        try
        {
            return CharCreationPlayerField?.GetValue(cc) as Player;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static bool HitTestCreation(PointF pos, out string targetId, out bool isConsumed)
    {
        EnsureCreationStateInitialized();
        bool isWorld = Main.MenuUI?.CurrentState is UIWorldCreation;
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float h = Main.screenHeight > 0 ? Main.screenHeight : 1080f;
        float s = TouchEngineSystem.CurrentResponsiveScale;
        CreationScreenLayout layout = MobileMenuLayout.ComputeCreationLayout(safe, h, s, isWorld);

        if (layout.BackButtonRect.Contains(pos.X, pos.Y)) { targetId = "menu:create:back"; isConsumed = true; return true; }
        if (layout.CreateButtonRect.Contains(pos.X, pos.Y)) { targetId = "menu:create:confirm"; isConsumed = true; return true; }
        if (layout.NameButtonRect.Contains(pos.X, pos.Y)) { targetId = "menu:create:name"; isConsumed = true; return true; }
        if (layout.RandomButtonRect.Contains(pos.X, pos.Y)) { targetId = "menu:create:random"; isConsumed = true; return true; }
        if (layout.SecondaryInputRect.Contains(pos.X, pos.Y)) { targetId = "menu:create:secondary"; isConsumed = true; return true; }

        for (int i = 0; i < layout.OptionButtons.Count; i++)
        {
            if (layout.OptionButtons[i].Contains(pos.X, pos.Y))
            {
                targetId = $"menu:create:opt:{i}";
                isConsumed = true;
                return true;
            }
        }

        if (!isWorld && layout.SlidersAreaRect.Height >= 60f)
        {
            float rowH = MathF.Min(54f * s, (layout.SlidersAreaRect.Height - 16f * s) / 3f);
            for (int c = 0; c < 3; c++)
            {
                var r = new RectF(layout.SlidersAreaRect.X, layout.SlidersAreaRect.Y + c * (rowH + 8f * s), layout.SlidersAreaRect.Width, rowH);
                if (r.Contains(pos.X, pos.Y))
                {
                    targetId = $"menu:create:rgb:{c}";
                    isConsumed = true;
                    return true;
                }
            }
        }

        targetId = "menu:create:panel";
        isConsumed = true;
        return true;
    }

    private static void ProcessCreationTouch(RawTouchEvent evt, PointF pos, string targetId)
    {
        switch (evt.Phase)
        {
            case TouchPhase.Down:
                if (_dragFingerId.HasValue)
                    return;
                _dragFingerId = evt.FingerId;
                if (targetId.StartsWith("menu:create:rgb:", StringComparison.Ordinal) &&
                    int.TryParse(targetId.AsSpan("menu:create:rgb:".Length), out int cIdx))
                {
                    _activeCharSlider = cIdx;
                    ApplyCharColorSliderAt(cIdx, pos.X);
                    return;
                }
                if (targetId != "menu:create:panel")
                    TapTracker.OnDown(evt.FingerId, targetId, pos.X, pos.Y, _contextToken);
                break;

            case TouchPhase.Move:
                if (_dragFingerId != evt.FingerId)
                    return;
                if (_activeCharSlider >= 0)
                {
                    ApplyCharColorSliderAt(_activeCharSlider, pos.X);
                    return;
                }
                TapTracker.OnMove(evt.FingerId, pos.X, pos.Y, 14f * Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale));
                break;

            case TouchPhase.Up:
                if (_dragFingerId != evt.FingerId)
                    return;
                _dragFingerId = null;
                if (_activeCharSlider >= 0)
                {
                    ApplyCharColorSliderAt(_activeCharSlider, pos.X);
                    _activeCharSlider = -1;
                    SoundEngine.PlaySound(SoundID.MenuTick);
                    return;
                }
                HitTestCreation(pos, out string currentHit, out _);
                if (TapTracker.OnUp(evt.FingerId, currentHit, _contextToken, out string confirmed))
                    ExecuteCreationAction(confirmed);
                break;

            case TouchPhase.Cancel:
                if (_dragFingerId == evt.FingerId)
                    _dragFingerId = null;
                _activeCharSlider = -1;
                TapTracker.OnCancel(evt.FingerId);
                break;
        }
    }

    private static void ExecuteCreationAction(string confirmedId)
    {
        bool isWorld = Main.MenuUI?.CurrentState is UIWorldCreation;
        UIState returnState = Main.MenuUI.CurrentState;

        if (confirmedId == "menu:create:back")
        {
            SoundEngine.PlaySound(SoundID.MenuClose);
            if (isWorld)
                Main.OpenWorldSelectUI();
            else
                Main.OpenCharacterSelectUI();
            return;
        }

        if (isWorld)
        {
            switch (confirmedId)
            {
                case "menu:create:name":
                    Main.MenuUI.SetState(new UIVirtualKeyboard("Nome do Mundo", _worldCreateName, txt =>
                    {
                        if (!string.IsNullOrWhiteSpace(txt))
                            _worldCreateName = txt.Trim();
                        Main.MenuUI.SetState(returnState);
                    }, () => Main.MenuUI.SetState(returnState), 0, allowEmpty: false));
                    break;
                case "menu:create:random":
                    _worldCreateName = $"Terra {Main.rand.Next(100, 9999)}";
                    SoundEngine.PlaySound(SoundID.MenuTick);
                    break;
                case "menu:create:secondary":
                    Main.MenuUI.SetState(new UIVirtualKeyboard("Semente (Seed)", _worldCreateSeed, txt =>
                    {
                        _worldCreateSeed = txt?.Trim() ?? string.Empty;
                        Main.MenuUI.SetState(returnState);
                    }, () => Main.MenuUI.SetState(returnState), 0, allowEmpty: true));
                    break;
                case "menu:create:opt:0":
                    _worldCreateSize = (_worldCreateSize + 1) % 3;
                    SoundEngine.PlaySound(SoundID.MenuTick);
                    break;
                case "menu:create:opt:1":
                    _worldCreateDifficulty = (_worldCreateDifficulty + 1) % 4;
                    SoundEngine.PlaySound(SoundID.MenuTick);
                    break;
                case "menu:create:opt:2":
                    _worldCreateEvil = (_worldCreateEvil + 1) % 3;
                    SoundEngine.PlaySound(SoundID.MenuTick);
                    break;
                case "menu:create:confirm":
                    StartWorldGenerationFromCreation();
                    break;
            }
            return;
        }

        Player? player = GetCharCreationPlayer();
        if (player == null)
            return;

        switch (confirmedId)
        {
            case "menu:create:name":
                Main.MenuUI.SetState(new UIVirtualKeyboard("Nome do Personagem", player.name ?? string.Empty, txt =>
                {
                    if (!string.IsNullOrWhiteSpace(txt))
                        player.name = txt.Trim();
                    Main.MenuUI.SetState(returnState);
                }, () => Main.MenuUI.SetState(returnState), 0, allowEmpty: false));
                break;
            case "menu:create:random":
                player.skinVariant = Main.rand.Next(10);
                player.hair = Main.rand.Next(Math.Max(1, TextureAssets.PlayerHair.Length));
                player.hairColor = new Color(Main.rand.Next(256), Main.rand.Next(256), Main.rand.Next(256));
                player.shirtColor = new Color(Main.rand.Next(256), Main.rand.Next(256), Main.rand.Next(256));
                player.underShirtColor = new Color(Main.rand.Next(256), Main.rand.Next(256), Main.rand.Next(256));
                player.pantsColor = new Color(Main.rand.Next(256), Main.rand.Next(256), Main.rand.Next(256));
                player.shoeColor = new Color(Main.rand.Next(256), Main.rand.Next(256), Main.rand.Next(256));
                SoundEngine.PlaySound(SoundID.MenuTick);
                break;
            case "menu:create:secondary":
                player.hair = (player.hair + 1) % Math.Max(1, TextureAssets.PlayerHair.Length);
                SoundEngine.PlaySound(SoundID.MenuTick);
                break;
            case "menu:create:opt:0":
                player.difficulty = (byte)((player.difficulty + 1) % 4);
                SoundEngine.PlaySound(SoundID.MenuTick);
                break;
            case "menu:create:opt:1":
                _charColorPart = (_charColorPart + 1) % ColorPartNames.Length;
                SoundEngine.PlaySound(SoundID.MenuTick);
                break;
            case "menu:create:opt:2":
                player.skinVariant = (player.skinVariant + 1) % 10;
                SoundEngine.PlaySound(SoundID.MenuTick);
                break;
            case "menu:create:opt:3":
                player.hair = (player.hair + 1) % Math.Max(1, TextureAssets.PlayerHair.Length);
                SoundEngine.PlaySound(SoundID.MenuTick);
                break;
            case "menu:create:confirm":
                FinishCharacterCreation(player);
                break;
        }
    }

    private static void StartWorldGenerationFromCreation()
    {
        try
        {
            Main.worldName = string.IsNullOrWhiteSpace(_worldCreateName) ? "Novo Mundo" : _worldCreateName.Trim();
            Main.maxTilesX = _worldCreateSize switch { 0 => 4200, 2 => 8400, _ => 6400 };
            Main.maxTilesY = _worldCreateSize switch { 0 => 1200, 2 => 2400, _ => 1800 };
            Main.GameMode = _worldCreateDifficulty;
            WorldGen.WorldGenParam_Evil = _worldCreateEvil switch { 1 => 0, 2 => 1, _ => -1 };

            Main.ActiveWorldFileData = WorldFile.CreateMetadata(Main.worldName, false, Main.GameMode);
            if (string.IsNullOrWhiteSpace(_worldCreateSeed))
                Main.ActiveWorldFileData.SetSeedToRandom();
            else
                Main.ActiveWorldFileData.SetSeed(_worldCreateSeed.Trim());

            Main.menuMode = 10;
            SoundEngine.PlaySound(SoundID.MenuOpen);
            WorldGen.CreateNewWorld();
        }
        catch (Exception)
        {
            ShowSelectStatus("Falha ao iniciar geração do mundo.");
        }
    }

    private static void FinishCharacterCreation(Player player)
    {
        if (string.IsNullOrWhiteSpace(player.name))
            player.name = "Aventureiro";

        SoundEngine.PlaySound(SoundID.MenuOpen);
        try
        {
            if (Main.MenuUI?.CurrentState is UICharacterCreation cc && CharCreationFinishMethod != null)
            {
                CharCreationFinishMethod.Invoke(cc, null);
                return;
            }
        }
        catch (Exception)
        {
        }

        try
        {
            PlayerFileData.CreateAndSave(player);
            Main.LoadPlayers();
            Main.OpenCharacterSelectUI();
        }
        catch (Exception)
        {
        }
    }

    private static Color GetCharPartColor(Player p, int part) => part switch
    {
        0 => p.hairColor,
        1 => p.eyeColor,
        2 => p.skinColor,
        3 => p.shirtColor,
        4 => p.underShirtColor,
        5 => p.pantsColor,
        _ => p.shoeColor
    };

    private static void SetCharPartColor(Player p, int part, Color c)
    {
        switch (part)
        {
            case 0: p.hairColor = c; break;
            case 1: p.eyeColor = c; break;
            case 2: p.skinColor = c; break;
            case 3: p.shirtColor = c; break;
            case 4: p.underShirtColor = c; break;
            case 5: p.pantsColor = c; break;
            default: p.shoeColor = c; break;
        }
    }

    private static void ApplyCharColorSliderAt(int channel, float pointerX)
    {
        Player? p = GetCharCreationPlayer();
        if (p == null)
            return;

        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float h = Main.screenHeight > 0 ? Main.screenHeight : 1080f;
        float s = TouchEngineSystem.CurrentResponsiveScale;
        CreationScreenLayout layout = MobileMenuLayout.ComputeCreationLayout(safe, h, s, isWorldCreation: false);
        float val = SettingsSliderMath.ValueFromDragX(layout.SlidersAreaRect.X, layout.SlidersAreaRect.Width, pointerX, 0f, 255f, 1f);
        byte b = (byte)Math.Clamp((int)MathF.Round(val), 0, 255);
        Color c = GetCharPartColor(p, _charColorPart);
        if (channel == 0) c.R = b;
        else if (channel == 1) c.G = b;
        else c.B = b;
        SetCharPartColor(p, _charColorPart, c);
    }

    private static void DrawCreationScreen(SpriteBatch spriteBatch, Texture2D atlas, DynamicSpriteFont font)
    {
        EnsureCreationStateInitialized();
        bool isWorld = Main.MenuUI?.CurrentState is UIWorldCreation;
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float s = TouchEngineSystem.CurrentResponsiveScale;
        int sh = Math.Max(1, Main.screenHeight);
        int sw = Math.Max(1, Main.screenWidth);
        Rectangle whiteSrc = WhiteSrc();

        CreationScreenLayout layout = MobileMenuLayout.ComputeCreationLayout(safe, sh, s, isWorld);
        spriteBatch.Draw(atlas, new Rectangle(0, 0, sw, sh), whiteSrc, new Color(10, 13, 18) * 0.56f);

        Rectangle panelRect = ToRect(layout.PanelRect);
        VanillaUiAssets.DrawVanillaPanel(spriteBatch, panelRect, new Color(43, 56, 102) * 0.94f, Color.White, inner: false, fallbackScale: s);

        DynamicSpriteFont titleFont = FontAssets.DeathText?.Value ?? font;
        Rectangle plaqueRect = ToRect(layout.TitlePlaqueRect);
        VanillaUiAssets.DrawVanillaPanel(spriteBatch, plaqueRect, new Color(56, 73, 134) * 0.98f, Color.White, inner: false, fallbackScale: s);
        DrawCenteredLabel(spriteBatch, titleFont, isWorld ? "Criar Mundo" : "Criar Personagem", plaqueRect, new Color(255, 232, 160), layout.ButtonTextScale * 0.72f, outline: true);

        string activeId = TapTracker.ActiveId;
        Rectangle previewRect = ToRect(layout.PreviewRect);

        if (isWorld)
        {
            VanillaUiAssets.DrawVanillaPanel(spriteBatch, previewRect, new Color(22, 29, 52) * 0.92f, Color.White, inner: true, fallbackScale: s);
            VanillaUiAssets.DrawIconTexture(spriteBatch, VanillaUiAssets.GetWorldBiomeIcon(_worldCreateEvil), previewRect, Color.White, padding: 12f * s);

            DrawFooterButton(spriteBatch, font, ToRect(layout.NameButtonRect), $"Nome: {_worldCreateName}", activeId == "menu:create:name", layout.ButtonTextScale * 0.85f, s);
            DrawFooterButton(spriteBatch, font, ToRect(layout.RandomButtonRect), "Aleatório", activeId == "menu:create:random", layout.ButtonTextScale * 0.85f, s);
            string seedLabel = string.IsNullOrEmpty(_worldCreateSeed) ? "Semente: Aleatória" : $"Semente: {_worldCreateSeed}";
            DrawFooterButton(spriteBatch, font, ToRect(layout.SecondaryInputRect), seedLabel, activeId == "menu:create:secondary", layout.ButtonTextScale * 0.85f, s);

            string sizeLbl = _worldCreateSize switch { 0 => "Pequeno", 2 => "Grande", _ => "Médio" };
            string diffLbl = _worldCreateDifficulty switch { 1 => "Perito", 2 => "Mestre", 3 => "Jornada", _ => "Clássico" };
            string evilLbl = _worldCreateEvil switch { 1 => "Corrupção", 2 => "Carmim", _ => "Aleatório" };
            string[] optLabels = { sizeLbl, diffLbl, evilLbl };
            for (int i = 0; i < layout.OptionButtons.Count && i < optLabels.Length; i++)
                DrawFooterButton(spriteBatch, font, ToRect(layout.OptionButtons[i]), optLabels[i], activeId == $"menu:create:opt:{i}", layout.ButtonTextScale * 0.82f, s);
        }
        else
        {
            Player? player = GetCharCreationPlayer();
            DrawPlayerPortrait(spriteBatch, player, previewRect, s);
            string pName = string.IsNullOrWhiteSpace(player?.name) ? "Sem nome" : player!.name;
            DrawFooterButton(spriteBatch, font, ToRect(layout.NameButtonRect), $"Nome: {pName}", activeId == "menu:create:name", layout.ButtonTextScale * 0.85f, s);
            DrawFooterButton(spriteBatch, font, ToRect(layout.RandomButtonRect), "Aleatório", activeId == "menu:create:random", layout.ButtonTextScale * 0.85f, s);
            DrawFooterButton(spriteBatch, font, ToRect(layout.SecondaryInputRect), $"Cabelo: #{(player?.hair ?? 0) + 1}", activeId == "menu:create:secondary", layout.ButtonTextScale * 0.85f, s);

            string diffLbl = (player?.difficulty ?? 0) switch { 1 => "Médio", 2 => "Hardcore", 3 => "Jornada", _ => "Clássico" };
            string[] optLabels =
            {
                diffLbl,
                $"Cor: {ColorPartNames[_charColorPart]}",
                $"Estilo: {(player?.skinVariant ?? 0) + 1}",
                "Próx. Cabelo"
            };
            for (int i = 0; i < layout.OptionButtons.Count && i < optLabels.Length; i++)
                DrawFooterButton(spriteBatch, font, ToRect(layout.OptionButtons[i]), optLabels[i], activeId == $"menu:create:opt:{i}", layout.ButtonTextScale * 0.78f, s);

            if (player != null && layout.SlidersAreaRect.Height >= 60f)
            {
                Color c = GetCharPartColor(player, _charColorPart);
                float[] vals = { c.R, c.G, c.B };
                string[] chNames = { "R", "G", "B" };
                float rowH = MathF.Min(54f * s, (layout.SlidersAreaRect.Height - 16f * s) / 3f);
                for (int ch = 0; ch < 3; ch++)
                {
                    var r = new Rectangle((int)layout.SlidersAreaRect.X, (int)(layout.SlidersAreaRect.Y + ch * (rowH + 8f * s)), (int)layout.SlidersAreaRect.Width, (int)rowH);
                    DrawSliderControl(spriteBatch, atlas, font, whiteSrc, r, vals[ch] / 255f, $"{chNames[ch]}: {(int)vals[ch]}", layout.ButtonTextScale * 0.78f, s);
                }
            }
        }

        DrawFooterButton(spriteBatch, font, ToRect(layout.BackButtonRect), "Voltar", activeId == "menu:create:back", layout.ButtonTextScale, s);
        DrawFooterButton(spriteBatch, font, ToRect(layout.CreateButtonRect), isWorld ? "Criar Mundo" : "Criar", activeId == "menu:create:confirm", layout.ButtonTextScale, s);
    }

    #endregion

    private static bool InvokeNativeFooterButton(bool isCreate)
    {
        UIState? state = Main.MenuUI?.CurrentState;
        if (state == null)
            return false;

        var candidates = new List<UIElement>();
        CollectElementsByTypeName(state, "UITextPanel", candidates);
        if (candidates.Count == 0)
            return false;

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

    private static void CollectElementsByTypeName(UIElement root, string typeNameContains, List<UIElement> results)
    {
        foreach (UIElement child in root.Children)
        {
            if (child.GetType().Name.Contains(typeNameContains, StringComparison.Ordinal))
                results.Add(child);

            CollectElementsByTypeName(child, typeNameContains, results);
        }
    }

    private static string GetPlayerName(int index)
    {
        if (Main.PlayerList == null || index < 0 || index >= Main.PlayerList.Count)
            return string.Empty;

        string? name = Main.PlayerList[index]?.Name;
        return string.IsNullOrWhiteSpace(name) ? "Personagem" : name;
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
        string seed = string.Empty;
        try
        {
            string s = w.GetFullSeedText();
            if (!string.IsNullOrWhiteSpace(s))
                seed = $" · Seed: {s}";
        }
        catch (Exception)
        {
        }
        return $"{size}{mode}{seed}";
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

    private static Rectangle WhiteSrc() =>
        new(HudAtlasMap.WhitePixel.X, HudAtlasMap.WhitePixel.Y, HudAtlasMap.WhitePixel.Width, HudAtlasMap.WhitePixel.Height);

    private static Rectangle ToRect(RectF r) => new(
        (int)MathF.Round(r.X),
        (int)MathF.Round(r.Y),
        Math.Max(0, (int)MathF.Round(r.Width)),
        Math.Max(0, (int)MathF.Round(r.Height)));
}
