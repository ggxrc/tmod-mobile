#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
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

    private static readonly Color NavyBg = new(29, 37, 68);
    private static readonly Color GoldAccent = new(0xF5, 0xC5, 0x42);
    private static readonly Color BorderLight = new(0xD7, 0xE1, 0xF0);
    private static readonly Color TextLight = new(0xF2, 0xF6, 0xFC);
    private static readonly Color DangerRed = new(0xB5, 0x33, 0x42);

    private static readonly (string Name, AtlasRect Rect)[] CuratedAtlasGlyphs =
    {
        ("Jump", HudAtlasMap.GlyphJump),
        ("Grapple", HudAtlasMap.GlyphGrapple),
        ("Interact", HudAtlasMap.GlyphInteract),
        ("SmartCursor", HudAtlasMap.GlyphSmartCursor),
        ("LockOn", HudAtlasMap.GlyphLockOn),
        ("AimOnly", HudAtlasMap.GlyphAimOnly),
        ("AimAndUse", HudAtlasMap.GlyphAimAndUse),
        ("AutoSwing", HudAtlasMap.GlyphAutoSwing),
        ("ZoomIn", HudAtlasMap.GlyphZoomIn),
        ("ZoomOut", HudAtlasMap.GlyphZoomOut),
        ("Backpack", HudAtlasMap.Backpack),
        ("Pause", HudAtlasMap.Pause),
        ("Chat", HudAtlasMap.Chat),
        ("UseItem", HudAtlasMap.UseItem),
        ("Star", HudAtlasMap.Star),
        ("Cursor", HudAtlasMap.Cursor),
        ("TabCrafting", HudAtlasMap.TabCrafting),
        ("TabEquipment", HudAtlasMap.TabEquipment),
        ("TabHousing", HudAtlasMap.TabHousing),
        ("TabBestiary", HudAtlasMap.TabBestiary),
        ("ActionSort", HudAtlasMap.ActionSort),
        ("ActionTrash", HudAtlasMap.ActionTrash),
        ("ActionQuickStack", HudAtlasMap.ActionQuickStack),
        ("ActionRestock", HudAtlasMap.ActionRestock)
    };

    public static bool TryGetAtlasGlyph(string glyphName, out AtlasRect rect)
    {
        for (int i = 0; i < CuratedAtlasGlyphs.Length; i++)
        {
            if (string.Equals(CuratedAtlasGlyphs[i].Name, glyphName, StringComparison.OrdinalIgnoreCase))
            {
                rect = CuratedAtlasGlyphs[i].Rect;
                return true;
            }
        }

        rect = default;
        return false;
    }

    private static readonly HudControlId[] CatalogHudControls =
    {
        HudControlId.MoveStick,
        HudControlId.AimStick,
        HudControlId.Jump,
        HudControlId.Grapple,
        HudControlId.Interact,
        HudControlId.SmartCursor,
        HudControlId.LockOn,
        HudControlId.UseItem,
        HudControlId.AimModeToggle,
        HudControlId.AutoSwingToggle,
        HudControlId.QuickHeal,
        HudControlId.QuickMana,
        HudControlId.QuickBuff,
        HudControlId.Mount,
        HudControlId.ZoomIn,
        HudControlId.ZoomOut,
        HudControlId.Backpack,
        HudControlId.Pause,
        HudControlId.Chat,
        HudControlId.CycleProfile
    };

    private enum TextEditTarget
    {
        None = 0,
        ProfileName = 1,
        CustomLabel = 2,
        CatalogSearch = 3,
        IconSearch = 4,
        CustomInitials = 5
    }

    private enum IconPickerTab
    {
        FromMod = 0,
        AtlasGlyphs = 1,
        VanillaGame = 2,
        InitialsColor = 3
    }

    private readonly record struct IconEntry(
        string Key,
        string DisplayName,
        string OwnerMod,
        CustomIconKind Kind,
        int VanillaId,
        string TexturePath,
        int SuggestionScore);

    private enum SliderKind
    {
        None = 0,
        Scale = 1,
        Opacity = 2
    }

    private enum CatalogTab
    {
        HudMobile = 0,
        Vanilla = 1,
        Mods = 2
    }

    private readonly record struct EditorButton(
        string Label,
        Rectangle Rect,
        Action OnClick,
        bool Active = false,
        bool Destructive = false);

    private readonly record struct SliderRect(SliderKind Kind, string Label, Rectangle Track, float Value, float Min, float Max);

    public static LayoutProfileCollection Profiles { get; private set; } = LayoutProfileStore.CreateDefaultCollection();
    public static EditorSessionState Session { get; } = new();
    public static bool IsEditorOpen => Session.IsOpen;
    public static LayoutProfile ActiveProfileForHud => Session.IsOpen ? Session.WorkingCopy : Profiles.ActiveProfile;

    private static bool _hasProtectedReadError;
    private static bool _resetConfirmOpen;
    private static bool _profileMenuOpen;
    private static bool _drawerOpen = true;
    private static bool _drawerOnLeft;
    private static int _drawerTab; // 0 = Catálogo, 1 = Inspetor
    private static CatalogTab _catalogTab = CatalogTab.HudMobile;
    private static int _catalogPage;
    private static string _catalogSearch = string.Empty;
    private static bool _drawerSearchFocused;
    private static bool _rebindMode;
    private static TextEditTarget _textEditTarget = TextEditTarget.None;
    private static string _textEditBuffer = string.Empty;
    private static SliderKind _activeSlider = SliderKind.None;
    private static long? _activeSliderFingerId;
    private static bool _iconPickerOpen;
    private static IconPickerTab _iconPickerTab = IconPickerTab.FromMod;
    private static int _iconPickerPage;
    private static string _iconSearchText = string.Empty;
    private static readonly List<IconEntry> _iconModEntries = new();
    private static readonly List<IconEntry> _iconAtlasEntries = new();
    private static readonly List<IconEntry> _iconVanillaEntries = new();
    private static readonly Dictionary<string, Asset<Texture2D>?> _iconModTextureCache = new(StringComparer.Ordinal);
    private static string? _statusBanner;
    private static long _statusBannerExpiresAtMs;

    private static string SaveFilePath => Path.Combine(Main.SavePath, SaveFileName);

    public static HashSet<string> GetActiveModNames()
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        Mod[]? mods = ModLoader.Mods;
        if (mods == null)
            return set;

        for (int i = 0; i < mods.Length; i++)
        {
            string? name = mods[i]?.Name;
            if (!string.IsNullOrWhiteSpace(name) && !string.Equals(name, "ModLoader", StringComparison.Ordinal))
                set.Add(name);
        }

        return set;
    }

    public override void Load()
    {
        if (Main.dedServ)
            return;

        LoadProfiles();
    }

    public override void OnWorldLoad()
    {
        if (Main.dedServ || Session.IsOpen)
            return;

        AutoSelectBestProfile();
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
        if (Main.dedServ || !Session.IsOpen || _textEditTarget == TextEditTarget.None)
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
        if (_textEditTarget == TextEditTarget.CatalogSearch)
        {
            _catalogSearch = _textEditBuffer;
            _catalogPage = 0;
        }
        else if (_textEditTarget == TextEditTarget.IconSearch)
        {
            _iconSearchText = _textEditBuffer;
            _iconPickerPage = 0;
        }
        else if (_textEditTarget == TextEditTarget.CustomInitials && _textEditBuffer.Length > 4)
        {
            _textEditBuffer = _textEditBuffer.Substring(0, 4);
        }

        if (!UniversalModUiSystem.TextOwner.IsComposing)
            UniversalModUiSystem.TextOwner.CommitText(_textEditBuffer);
    }

    public static void LoadProfiles()
    {
        LayoutProfileStore.TryLoad(SaveFilePath, out LayoutProfileCollection loaded, out LayoutLoadStatus status);
        Profiles = loaded;
        _hasProtectedReadError = !LayoutProfileStore.CanSafelyOverwrite(status);
        AutoSelectBestProfile();
    }

    private static void AutoSelectBestProfile()
    {
        if (Profiles.Profiles.Count == 0)
            return;

        int best = ProfileMatcher.SelectBestProfileIndex(Profiles.Profiles, GetActiveModNames(), Profiles.ActiveIndex);
        if (best >= 0 && best < Profiles.Profiles.Count)
            Profiles.ActiveIndex = best;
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
        _activeSlider = SliderKind.None;
        _activeSliderFingerId = null;
        Session.EndControlDrag();
    }

    public static void OpenEditor()
    {
        if (!Main.gameMenu && Main.InGameUI?.CurrentState != null)
            Main.InGameUI.SetState(null);

        if (!Main.dedServ)
            ModKeybindBridge.ReleaseOwnedKeys();

        CloseTransientState();
        _drawerOpen = true;
        _drawerTab = 0;
        _statusBanner = null;
        Session.Open(Profiles);
        Session.SetTab(EditorTab.Custom);
    }

    public static void ApplyEditor()
    {
        if (!Session.IsOpen)
            return;

        EndTextEdit(commit: _textEditTarget != TextEditTarget.None);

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

    private static void BeginTextEdit(TextEditTarget target, string ownerId, string initialValue)
    {
        if (!Session.IsOpen)
            return;

        EndTextEdit(commit: false);
        _textEditTarget = target;
        _textEditBuffer = initialValue;
        _drawerSearchFocused = target == TextEditTarget.CatalogSearch;

        UniversalModUiSystem.SetTextOwner(
            ImeTextOwnerKind.KnownModField,
            ownerId,
            isFocused: true,
            isSensitive: false,
            isObscured: true);
        UniversalModUiSystem.TextOwner.CommitText(_textEditBuffer);
    }

    private static void EndTextEdit(bool commit)
    {
        if (_textEditTarget == TextEditTarget.None)
            return;

        if (commit)
        {
            switch (_textEditTarget)
            {
                case TextEditTarget.ProfileName:
                    Session.RenameActiveProfile(_textEditBuffer);
                    break;
                case TextEditTarget.CustomLabel:
                    CustomKeybindButtonSpec? spec = GetSelectedCustomSpec();
                    if (spec != null)
                        spec.Label = _textEditBuffer;
                    break;
                case TextEditTarget.CatalogSearch:
                    _catalogSearch = _textEditBuffer;
                    _catalogPage = 0;
                    break;
                case TextEditTarget.IconSearch:
                    _iconSearchText = _textEditBuffer;
                    _iconPickerPage = 0;
                    break;
                case TextEditTarget.CustomInitials:
                    CustomKeybindButtonSpec? initSpec = GetSelectedCustomSpec();
                    if (initSpec != null)
                    {
                        string trimmed = _textEditBuffer.Trim();
                        initSpec.Initials = trimmed.Length > 4 ? trimmed.Substring(0, 4) : trimmed;
                    }
                    break;
            }
        }

        _textEditTarget = TextEditTarget.None;
        _drawerSearchFocused = false;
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
        _resetConfirmOpen = false;
        _profileMenuOpen = false;
        _rebindMode = false;
        _drawerSearchFocused = false;
        _activeSlider = SliderKind.None;
        _activeSliderFingerId = null;
        CloseIconPicker();
        Session.EndControlDrag();
    }

    private static void OpenIconPicker(CustomKeybindButtonSpec spec)
    {
        EndTextEdit(commit: false);
        _profileMenuOpen = false;
        _iconPickerOpen = true;
        _iconPickerPage = 0;
        _iconSearchText = string.Empty;
        _iconModTextureCache.Clear();
        BuildIconPickerIndex(spec);

        bool hasOwnerModItems = false;
        for (int i = 0; i < _iconModEntries.Count; i++)
        {
            if (string.Equals(_iconModEntries[i].OwnerMod, spec.ModName, StringComparison.OrdinalIgnoreCase))
            {
                hasOwnerModItems = true;
                break;
            }
        }

        _iconPickerTab = hasOwnerModItems ? IconPickerTab.FromMod : IconPickerTab.AtlasGlyphs;
    }

    private static void CloseIconPicker()
    {
        if (_textEditTarget is TextEditTarget.IconSearch or TextEditTarget.CustomInitials)
            EndTextEdit(commit: false);

        _iconPickerOpen = false;
        _iconSearchText = string.Empty;
        _iconModEntries.Clear();
        _iconAtlasEntries.Clear();
        _iconVanillaEntries.Clear();
        _iconModTextureCache.Clear();
    }

    // Metadata-only index: NEVER calls LoadItem/LoadBuff in bulk.
    private static void BuildIconPickerIndex(CustomKeybindButtonSpec spec)
    {
        _iconModEntries.Clear();
        _iconAtlasEntries.Clear();
        _iconVanillaEntries.Clear();

        for (int i = 0; i < CuratedAtlasGlyphs.Length; i++)
        {
            string name = CuratedAtlasGlyphs[i].Name;
            int score = CustomButtonVisuals.ScoreSuggestion(spec.ModName, spec.KeybindName, string.Empty, name);
            _iconAtlasEntries.Add(new IconEntry(
                ParsedIconKey.FormatAtlas(name),
                name,
                "Atlas",
                CustomIconKind.AtlasGlyph,
                0,
                string.Empty,
                score));
        }

        Mod[]? mods = ModLoader.Mods;
        if (mods != null)
        {
            for (int m = 0; m < mods.Length; m++)
            {
                Mod mod = mods[m];
                if (mod == null || string.Equals(mod.Name, "ModLoader", StringComparison.Ordinal))
                    continue;

                foreach (ModItem item in mod.GetContent<ModItem>())
                {
                    string display = item.DisplayName?.Value ?? item.Name;
                    int score = CustomButtonVisuals.ScoreSuggestion(spec.ModName, spec.KeybindName, mod.Name, display);
                    _iconModEntries.Add(new IconEntry(
                        ParsedIconKey.FormatItem(mod.Name, item.Name),
                        display,
                        mod.Name,
                        CustomIconKind.ModItem,
                        0,
                        item.Texture ?? string.Empty,
                        score));
                }

                foreach (ModBuff buff in mod.GetContent<ModBuff>())
                {
                    string display = buff.DisplayName?.Value ?? buff.Name;
                    int score = CustomButtonVisuals.ScoreSuggestion(spec.ModName, spec.KeybindName, mod.Name, display);
                    _iconModEntries.Add(new IconEntry(
                        ParsedIconKey.FormatBuff(mod.Name, buff.Name),
                        display,
                        mod.Name,
                        CustomIconKind.ModBuff,
                        0,
                        buff.Texture ?? string.Empty,
                        score));
                }
            }
        }

        _iconModEntries.Sort((a, b) =>
        {
            int sc = b.SuggestionScore.CompareTo(a.SuggestionScore);
            return sc != 0 ? sc : string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
        });

        for (int id = 1; id < ItemID.Count; id++)
        {
            string name = Lang.GetItemNameValue(id);
            if (string.IsNullOrWhiteSpace(name))
                continue;

            int score = CustomButtonVisuals.ScoreSuggestion(spec.ModName, spec.KeybindName, "Vanilla", name);
            _iconVanillaEntries.Add(new IconEntry(
                ParsedIconKey.FormatVanillaItem(id),
                name,
                "Vanilla",
                CustomIconKind.VanillaItem,
                id,
                string.Empty,
                score));
        }

        for (int id = 1; id < BuffID.Count; id++)
        {
            string name = Lang.GetBuffName(id);
            if (string.IsNullOrWhiteSpace(name))
                continue;

            int score = CustomButtonVisuals.ScoreSuggestion(spec.ModName, spec.KeybindName, "Vanilla", name);
            _iconVanillaEntries.Add(new IconEntry(
                ParsedIconKey.FormatVanillaBuff(id),
                name,
                "Vanilla",
                CustomIconKind.VanillaBuff,
                id,
                string.Empty,
                score));
        }

        _iconVanillaEntries.Sort((a, b) =>
        {
            int sc = b.SuggestionScore.CompareTo(a.SuggestionScore);
            return sc != 0 ? sc : string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
        });
    }

    private static CustomKeybindButtonSpec? GetSelectedCustomSpec() =>
        Session.SelectedCustomButtonId == null
            ? null
            : Session.WorkingCopy.CustomButtons.Find(b => b.Id == Session.SelectedCustomButtonId);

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

        if (_iconPickerOpen)
        {
            if (evt.Phase == TouchPhase.Down)
                TryHandleIconPickerDown(pos);
            return;
        }

        if (_activeSlider != SliderKind.None && _activeSliderFingerId == evt.FingerId)
        {
            if (evt.Phase == TouchPhase.Move)
                ApplySliderValue(_activeSlider, pos.X);
            else if (evt.Phase is TouchPhase.Up or TouchPhase.Cancel)
            {
                _activeSlider = SliderKind.None;
                _activeSliderFingerId = null;
            }
            return;
        }

        if (evt.Phase == TouchPhase.Down)
        {
            if (Session.ActiveDragFingerId.HasValue)
                return;

            if (_profileMenuOpen)
            {
                if (TryHandleButtons(BuildProfileMenuButtons(out _), pos))
                    return;

                _profileMenuOpen = false;
            }

            if (TryHandleButtons(BuildTopBarButtons(out _), pos))
                return;

            if (_drawerOpen)
            {
                if (_drawerTab == 1)
                {
                    List<SliderRect> sliders = BuildInspectorSliders();
                    for (int i = 0; i < sliders.Count; i++)
                    {
                        Rectangle hit = sliders[i].Track;
                        hit.Inflate(8, 12);
                        if (hit.Contains((int)pos.X, (int)pos.Y))
                        {
                            _activeSlider = sliders[i].Kind;
                            _activeSliderFingerId = evt.FingerId;
                            ApplySliderValue(_activeSlider, pos.X);
                            return;
                        }
                    }
                }

                if (TryHandleButtons(BuildDrawerButtons(out _, out _), pos))
                    return;

                if (GetDrawerRect().Contains((int)pos.X, (int)pos.Y))
                    return;
            }

            MobileConfig config = ModContent.GetInstance<MobileConfig>();
            AppliedHudLayout preview = ComputePreviewLayout(config);

            int customIdx = ProfileLayoutApplier.HitTestCustomButton(preview.CustomButtons, pos);
            if (customIdx >= 0)
            {
                Session.SelectedCustomButtonId = preview.CustomButtons[customIdx].Spec.Id;
                Session.SelectedControl = HudControlId.None;
                _rebindMode = false;
                _drawerTab = 1;
                Session.BeginDrag(evt.FingerId, pos);
                return;
            }

            if (preview.CycleProfile.IsVisible && preview.CycleProfile.HitRect.Contains(pos.X, pos.Y))
            {
                Session.SelectedControl = HudControlId.CycleProfile;
                Session.SelectedCustomButtonId = null;
                _rebindMode = false;
                _drawerTab = 1;
                Session.BeginDrag(evt.FingerId, pos);
                return;
            }

            HudControlId hitCtrl = HitTestPreviewControl(preview.Layout, pos);
            if (hitCtrl != HudControlId.None)
            {
                Session.SelectedControl = hitCtrl;
                Session.SelectedCustomButtonId = null;
                _rebindMode = false;
                _drawerTab = 1;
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
            Session.EndDrag(evt.FingerId);
    }

    private static void ApplySliderValue(SliderKind kind, float screenX)
    {
        List<SliderRect> sliders = BuildInspectorSliders();
        for (int i = 0; i < sliders.Count; i++)
        {
            if (sliders[i].Kind != kind)
                continue;

            SliderRect sl = sliders[i];
            float t = Math.Clamp((screenX - sl.Track.X) / Math.Max(1f, sl.Track.Width), 0f, 1f);
            float val = sl.Min + (sl.Max - sl.Min) * t;
            if (Session.SelectedCustomButtonId != null)
            {
                if (kind == SliderKind.Scale)
                    Session.SetSelectedCustomScale(val);
                else
                    Session.SetSelectedCustomOpacity(val);
            }
            else if (Session.SelectedControl != HudControlId.None)
            {
                if (kind == SliderKind.Scale)
                    Session.SetSelectedScale(val);
                else
                    Session.SetSelectedOpacity(val);
            }
            return;
        }
    }

    private static HudControlId HitTestPreviewControl(HudLayout layout, PointF pos)
    {
        if (layout.Jump.ContainsHit(pos)) return HudControlId.Jump;
        if (layout.Grapple.ContainsHit(pos)) return HudControlId.Grapple;
        if (layout.Interact.ContainsHit(pos)) return HudControlId.Interact;
        if (layout.SmartCursor.ContainsHit(pos)) return HudControlId.SmartCursor;
        if (layout.LockOn.ContainsHit(pos)) return HudControlId.LockOn;
        if (layout.UseItem.ContainsHit(pos)) return HudControlId.UseItem;
        if (layout.QuickHeal.IsVisible && layout.QuickHeal.HitRect.Contains(pos.X, pos.Y)) return HudControlId.QuickHeal;
        if (layout.QuickMana.IsVisible && layout.QuickMana.HitRect.Contains(pos.X, pos.Y)) return HudControlId.QuickMana;
        if (layout.QuickBuff.IsVisible && layout.QuickBuff.HitRect.Contains(pos.X, pos.Y)) return HudControlId.QuickBuff;
        if (layout.Mount.IsVisible && layout.Mount.HitRect.Contains(pos.X, pos.Y)) return HudControlId.Mount;
        if (layout.AimModeToggle.IsVisible && layout.AimModeToggle.HitRect.Contains(pos.X, pos.Y)) return HudControlId.AimModeToggle;
        if (layout.AutoSwingToggle.IsVisible && layout.AutoSwingToggle.HitRect.Contains(pos.X, pos.Y)) return HudControlId.AutoSwingToggle;
        if (layout.Backpack.IsVisible && layout.Backpack.HitRect.Contains(pos.X, pos.Y)) return HudControlId.Backpack;
        if (layout.Pause.IsVisible && layout.Pause.HitRect.Contains(pos.X, pos.Y)) return HudControlId.Pause;
        if (layout.Chat.IsVisible && layout.Chat.HitRect.Contains(pos.X, pos.Y)) return HudControlId.Chat;
        if (layout.ShowZoomButtons)
        {
            if (layout.ZoomIn.IsVisible && layout.ZoomIn.HitRect.Contains(pos.X, pos.Y)) return HudControlId.ZoomIn;
            if (layout.ZoomOut.IsVisible && layout.ZoomOut.HitRect.Contains(pos.X, pos.Y)) return HudControlId.ZoomOut;
        }
        if (layout.AimStick.ContainsHit(pos)) return HudControlId.AimStick;
        if (layout.MoveStick.ContainsHit(pos)) return HudControlId.MoveStick;
        return HudControlId.None;
    }

    private static Rectangle GetTopBarRect()
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        int h = Math.Max(46, (int)MathF.Round(52f * s));
        return new Rectangle((int)MathF.Round(safe.X + 4f), (int)MathF.Round(safe.Y + 4f), Math.Max(160, (int)MathF.Round(safe.Width - 8f)), h);
    }

    private static Rectangle GetDrawerRect()
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        Rectangle top = GetTopBarRect();
        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        int w = (int)MathF.Round(Math.Clamp(312f * s, 220f, safe.Width * 0.44f));
        int y = top.Bottom + 6;
        int h = Math.Max(120, (int)MathF.Round(safe.Y + safe.Height - y - 6f));
        int x = _drawerOnLeft ? (int)MathF.Round(safe.X + 4f) : (int)MathF.Round(safe.X + safe.Width - w - 4f);
        return new Rectangle(x, y, w, h);
    }

    private static List<EditorButton> BuildTopBarButtons(out Rectangle barRect)
    {
        barRect = GetTopBarRect();
        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        int pad = Math.Max(4, (int)MathF.Round(6f * s));
        int gap = Math.Max(4, (int)MathF.Round(6f * s));
        int h = Math.Max(36, barRect.Height - pad * 2);
        int y = barRect.Y + pad;
        int x = barRect.X + pad;
        var list = new List<EditorButton>(7);

        string scopeTag = Session.WorkingCopy.Scope == ProfileScope.Modpack ? "[M]" : "[G]";
        int profW = Math.Max(120, (int)MathF.Round(Math.Min(210f * s, barRect.Width * 0.28f)));
        list.Add(new EditorButton($"{scopeTag} {Session.WorkingCopy.Name} ▾", new Rectangle(x, y, profW, h),
            () => _profileMenuOpen = !_profileMenuOpen, Active: _profileMenuOpen));
        x += profW + gap;

        string gridLabel = Session.WorkingCopy.ShowGrid ? $"Grade: {Session.WorkingCopy.GridSizePx}" : "Grade: OFF";
        int gridW = Math.Max(82, (int)MathF.Round(102f * s));
        list.Add(new EditorButton(gridLabel, new Rectangle(x, y, gridW, h), () =>
        {
            if (!Session.WorkingCopy.ShowGrid)
            {
                Session.WorkingCopy.ShowGrid = true;
                Session.WorkingCopy.GridSizePx = 8;
            }
            else if (Session.WorkingCopy.GridSizePx >= 32)
            {
                Session.WorkingCopy.ShowGrid = false;
            }
            else
            {
                Session.CycleGridSizePreset();
            }
        }, Active: Session.WorkingCopy.ShowGrid));
        x += gridW + gap;

        int snapW = Math.Max(70, (int)MathF.Round(86f * s));
        list.Add(new EditorButton(Session.WorkingCopy.SnapToGrid ? "Snap: ON" : "Snap: OFF", new Rectangle(x, y, snapW, h),
            () => Session.WorkingCopy.SnapToGrid = !Session.WorkingCopy.SnapToGrid, Active: Session.WorkingCopy.SnapToGrid));

        int rightX = barRect.Right - pad;
        int applyW = Math.Max(68, (int)MathF.Round(86f * s));
        rightX -= applyW;
        list.Add(new EditorButton("Aplicar", new Rectangle(rightX, y, applyW, h), ApplyEditor, Active: true));
        rightX -= gap;

        int cancelW = Math.Max(68, (int)MathF.Round(86f * s));
        rightX -= cancelW;
        list.Add(new EditorButton("Cancelar", new Rectangle(rightX, y, cancelW, h), CancelEditor));
        rightX -= gap;

        int resetW = Math.Max(72, (int)MathF.Round(90f * s));
        rightX -= resetW;
        list.Add(new EditorButton("Restaurar", new Rectangle(rightX, y, resetW, h), () => _resetConfirmOpen = true, Destructive: true));
        rightX -= gap;

        int drawerW = Math.Max(62, (int)MathF.Round(78f * s));
        rightX -= drawerW;
        list.Add(new EditorButton(_drawerOpen ? "Gaveta ▸" : "Gaveta ▾", new Rectangle(rightX, y, drawerW, h),
            () => _drawerOpen = !_drawerOpen, Active: _drawerOpen));

        return list;
    }

    private static List<EditorButton> BuildProfileMenuButtons(out Rectangle menuRect)
    {
        Rectangle top = GetTopBarRect();
        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        int w = Math.Max(220, (int)MathF.Round(268f * s));
        int h = Math.Max(34, (int)MathF.Round(38f * s));
        int gap = 4;
        int pad = 6;
        int count = Session.WorkingProfiles.Profiles.Count;
        int totalH = pad * 2 + (count + 4) * (h + gap) - gap;
        menuRect = new Rectangle(top.X + 4, top.Bottom + 4, w, Math.Min(totalH, (int)TouchEngineSystem.CurrentSafeArea.Height - top.Height - 16));

        var list = new List<EditorButton>();
        int y = menuRect.Y + pad;
        int innerW = w - pad * 2;
        int x = menuRect.X + pad;

        for (int i = 0; i < count; i++)
        {
            int idx = i;
            LayoutProfile p = Session.WorkingProfiles.Profiles[i];
            string badge = p.Scope == ProfileScope.Modpack ? "[M] " : "[G] ";
            list.Add(new EditorButton(badge + p.Name, new Rectangle(x, y, innerW, h), () =>
            {
                EndTextEdit(commit: false);
                ModKeybindBridge.ReleaseOwnedKeys();
                Session.SelectProfile(idx);
                _profileMenuOpen = false;
            }, Active: i == Session.ActiveIndex));
            y += h + gap;
        }

        int halfW = (innerW - gap) / 2;
        list.Add(new EditorButton("+ Criar", new Rectangle(x, y, halfW, h), () =>
        {
            Session.CreateProfile($"Custom {Session.WorkingProfiles.Profiles.Count + 1}");
            _profileMenuOpen = false;
        }));
        list.Add(new EditorButton("Duplicar", new Rectangle(x + halfW + gap, y, halfW, h), () =>
        {
            Session.DuplicateActiveProfile();
            _profileMenuOpen = false;
        }));
        y += h + gap;

        list.Add(new EditorButton("Renomear", new Rectangle(x, y, halfW, h), () =>
        {
            _profileMenuOpen = false;
            BeginTextEdit(TextEditTarget.ProfileName, "editor:profile_name", Session.WorkingCopy.Name);
        }));
        list.Add(new EditorButton("Excluir", new Rectangle(x + halfW + gap, y, halfW, h), () =>
        {
            Session.DeleteActiveProfile();
            _profileMenuOpen = false;
        }, Destructive: true));
        y += h + gap;

        bool isModpack = Session.WorkingCopy.Scope == ProfileScope.Modpack;
        list.Add(new EditorButton(
            isModpack ? "Mudar para Global" : "Vincular ao modpack",
            new Rectangle(x, y, innerW, h),
            () =>
            {
                if (isModpack)
                    Session.UnlinkActiveProfileToGlobal();
                else
                    Session.LinkActiveProfileToMods(GetActiveModNames());
                _profileMenuOpen = false;
            },
            Active: isModpack));

        return list;
    }

    private static List<EditorButton> BuildDrawerButtons(out Rectangle drawerRect, out string? infoText)
    {
        drawerRect = GetDrawerRect();
        infoText = null;
        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        int pad = Math.Max(6, (int)MathF.Round(8f * s));
        int gap = Math.Max(4, (int)MathF.Round(5f * s));
        int h = Math.Max(34, (int)MathF.Round(36f * s));
        int innerW = drawerRect.Width - pad * 2;
        int x = drawerRect.X + pad;
        int y = drawerRect.Y + pad;

        var list = new List<EditorButton>();

        // Drawer header: [Catálogo] [Inspetor] [⇄]
        int flipW = Math.Max(36, (int)MathF.Round(38f * s));
        int tabW = (innerW - flipW - gap * 2) / 2;
        list.Add(new EditorButton("Catálogo", new Rectangle(x, y, tabW, h), () => _drawerTab = 0, Active: _drawerTab == 0));
        list.Add(new EditorButton("Inspetor", new Rectangle(x + tabW + gap, y, tabW, h), () => _drawerTab = 1, Active: _drawerTab == 1));
        list.Add(new EditorButton("⇄", new Rectangle(drawerRect.Right - pad - flipW, y, flipW, h), () => _drawerOnLeft = !_drawerOnLeft));
        y += h + gap;

        if (_drawerTab == 0)
            BuildCatalogButtons(list, x, y, innerW, h, gap, drawerRect.Bottom - pad, out infoText);
        else
            BuildInspectorButtons(list, x, y, innerW, h, gap, out infoText);

        return list;
    }

    private static void BuildCatalogButtons(
        List<EditorButton> list,
        int x,
        int y,
        int innerW,
        int h,
        int gap,
        int maxY,
        out string? infoText)
    {
        infoText = _rebindMode ? "Modo Rebind: escolha o novo atalho." : null;
        int subW = (innerW - gap * 2) / 3;
        list.Add(new EditorButton("HUD", new Rectangle(x, y, subW, h), () => { _catalogTab = CatalogTab.HudMobile; _catalogPage = 0; }, Active: _catalogTab == CatalogTab.HudMobile));
        list.Add(new EditorButton("Vanilla", new Rectangle(x + subW + gap, y, subW, h), () => { _catalogTab = CatalogTab.Vanilla; _catalogPage = 0; }, Active: _catalogTab == CatalogTab.Vanilla));
        list.Add(new EditorButton("Mods", new Rectangle(x + (subW + gap) * 2, y, subW, h), () => { _catalogTab = CatalogTab.Mods; _catalogPage = 0; }, Active: _catalogTab == CatalogTab.Mods));
        y += h + gap;

        string searchText = _textEditTarget == TextEditTarget.CatalogSearch
            ? _textEditBuffer + "_"
            : (string.IsNullOrEmpty(_catalogSearch) ? "Buscar..." : _catalogSearch);
        int clearW = string.IsNullOrEmpty(_catalogSearch) ? 0 : 38;
        list.Add(new EditorButton(searchText, new Rectangle(x, y, innerW - (clearW > 0 ? clearW + gap : 0), h),
            () => BeginTextEdit(TextEditTarget.CatalogSearch, "editor:search", _catalogSearch),
            Active: _drawerSearchFocused));
        if (clearW > 0)
        {
            list.Add(new EditorButton("X", new Rectangle(x + innerW - clearW, y, clearW, h), () =>
            {
                _catalogSearch = string.Empty;
                _catalogPage = 0;
                EndTextEdit(commit: false);
            }));
        }
        y += h + gap;

        int pageCtrlH = h;
        int availableH = Math.Max(h, maxY - y - pageCtrlH - gap);
        int pageSize = Math.Max(1, availableH / (h + gap));
        string query = _catalogSearch.Trim();

        if (_catalogTab == CatalogTab.HudMobile)
        {
            var items = new List<HudControlId>();
            for (int i = 0; i < CatalogHudControls.Length; i++)
            {
                HudControlId cid = CatalogHudControls[i];
                string cname = GetLocalizedControlName(cid);
                if (query.Length == 0 || cname.Contains(query, StringComparison.OrdinalIgnoreCase))
                    items.Add(cid);
            }

            AddPagination(list, ref _catalogPage, items.Count, pageSize, x, maxY - pageCtrlH, innerW, pageCtrlH, gap, out int start, out int end);
            for (int i = start; i < end; i++)
            {
                HudControlId cid = items[i];
                bool enabled = cid == HudControlId.CycleProfile
                    ? Session.WorkingCopy.ShowCycleProfileButton
                    : (Session.WorkingCopy.GetOverride(cid)?.Enabled ?? true);
                list.Add(new EditorButton((enabled ? "[ON] " : "[OFF] ") + GetLocalizedControlName(cid), new Rectangle(x, y, innerW, h), () =>
                {
                    if (cid == HudControlId.CycleProfile)
                        Session.WorkingCopy.ShowCycleProfileButton = !Session.WorkingCopy.ShowCycleProfileButton;
                    else
                        Session.ToggleControlEnabled(cid);
                    Session.SelectedControl = cid;
                    Session.SelectedCustomButtonId = null;
                }, Active: Session.SelectedControl == cid));
                y += h + gap;
            }
            return;
        }

        IReadOnlyDictionary<string, List<string>> grouped = ModKeybindBridge.GetGroupedKeybinds();
        var entries = new List<(string Mod, string Key)>();
        foreach (var pair in grouped)
        {
            bool isVanilla = string.Equals(pair.Key, "Vanilla", StringComparison.Ordinal);
            if ((_catalogTab == CatalogTab.Vanilla && !isVanilla) || (_catalogTab == CatalogTab.Mods && isVanilla))
                continue;

            for (int i = 0; i < pair.Value.Count; i++)
            {
                string key = pair.Value[i];
                string combined = $"{pair.Key}: {key}";
                if (query.Length == 0 || combined.Contains(query, StringComparison.OrdinalIgnoreCase))
                    entries.Add((pair.Key, key));
            }
        }
        entries.Sort((a, b) =>
        {
            int modCmp = string.Compare(a.Mod, b.Mod, StringComparison.OrdinalIgnoreCase);
            return modCmp != 0 ? modCmp : string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase);
        });

        if (entries.Count == 0)
        {
            infoText ??= _catalogTab == CatalogTab.Mods
                ? "Nenhum atalho de mod encontrado."
                : "Nenhum atalho vanilla encontrado.";
            return;
        }

        AddPagination(list, ref _catalogPage, entries.Count, pageSize, x, maxY - pageCtrlH, innerW, pageCtrlH, gap, out int kStart, out int kEnd);
        for (int i = kStart; i < kEnd; i++)
        {
            var entry = entries[i];
            string label = _catalogTab == CatalogTab.Vanilla ? entry.Key : $"{entry.Mod}: {entry.Key}";
            list.Add(new EditorButton(label, new Rectangle(x, y, innerW, h), () =>
            {
                if (_rebindMode && Session.SelectedCustomButtonId != null)
                {
                    Session.RebindCustomButton(Session.SelectedCustomButtonId, entry.Mod, entry.Key);
                    _rebindMode = false;
                    _drawerTab = 1;
                    ShowEditorStatus("Atalho atualizado.");
                    return;
                }

                Session.AddCustomButton(new CustomKeybindButtonSpec
                {
                    ModName = entry.Mod,
                    KeybindName = entry.Key,
                    Label = entry.Key,
                    NormalizedX = 0.5f,
                    NormalizedY = 0.5f,
                    TriggerMode = KeybindTriggerMode.Tap
                });
                _drawerTab = 1;
            }));
            y += h + gap;
        }
    }

    private static void AddPagination(
        List<EditorButton> list,
        ref int page,
        int totalItems,
        int pageSize,
        int x,
        int y,
        int innerW,
        int h,
        int gap,
        out int start,
        out int end)
    {
        int totalPages = Math.Max(1, (totalItems + pageSize - 1) / pageSize);
        if (page < 0 || page >= totalPages)
            page = 0;

        start = page * pageSize;
        end = Math.Min(totalItems, start + pageSize);
        if (totalPages <= 1)
            return;

        int half = (innerW - gap) / 2;
        int capturedPage = page;
        list.Add(new EditorButton("< Ant.", new Rectangle(x, y, half, h), () => _catalogPage = (capturedPage - 1 + totalPages) % totalPages));
        list.Add(new EditorButton($"Próx. ({page + 1}/{totalPages}) >", new Rectangle(x + half + gap, y, half, h), () => _catalogPage = (capturedPage + 1) % totalPages));
    }

    private static List<SliderRect> BuildInspectorSliders()
    {
        var list = new List<SliderRect>(2);
        if (!_drawerOpen || _drawerTab != 1)
            return list;

        CustomKeybindButtonSpec? spec = GetSelectedCustomSpec();
        if (spec == null && (Session.SelectedControl == HudControlId.None || Session.SelectedControl == HudControlId.CycleProfile))
            return list;

        Rectangle drawer = GetDrawerRect();
        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        int pad = Math.Max(6, (int)MathF.Round(8f * s));
        int gap = Math.Max(4, (int)MathF.Round(5f * s));
        int h = Math.Max(34, (int)MathF.Round(36f * s));
        int x = drawer.X + pad;
        int w = drawer.Width - pad * 2;
        int y = drawer.Y + pad + h + gap + 28;

        float scaleVal = spec != null ? spec.Scale : (Session.WorkingCopy.GetOverride(Session.SelectedControl)?.Scale ?? 1f);
        float opacVal = spec != null ? spec.Opacity : (Session.WorkingCopy.GetOverride(Session.SelectedControl)?.Opacity ?? 1f);

        list.Add(new SliderRect(SliderKind.Scale, $"Escala: {scaleVal:0.00}x", new Rectangle(x, y + 18, w, 16), scaleVal, 0.5f, 2.5f));
        list.Add(new SliderRect(SliderKind.Opacity, $"Opacidade: {(int)MathF.Round(opacVal * 100f)}%", new Rectangle(x, y + 62, w, 16), opacVal, 0.1f, 1.0f));
        return list;
    }

    private static void BuildInspectorButtons(
        List<EditorButton> list,
        int x,
        int y,
        int innerW,
        int h,
        int gap,
        out string? infoText)
    {
        infoText = null;
        CustomKeybindButtonSpec? spec = GetSelectedCustomSpec();
        if (spec == null && Session.SelectedControl == HudControlId.None)
        {
            infoText = "Selecione um controle na tela ou no Catálogo.";
            return;
        }

        float nudgeStep = Session.WorkingCopy.SnapToGrid ? Math.Max(2f, Session.WorkingCopy.GridSizePx) : 2f;
        int qW = (innerW - gap * 3) / 4;

        if (spec != null)
        {
            bool modActive = ProfileMatcher.IsButtonModActive(spec.ModName, GetActiveModNames());
            infoText = modActive
                ? $"{spec.ModName}: {spec.KeybindName}"
                : $"Mod inativo — {spec.ModName}: {spec.KeybindName}";
            y += 120; // Header + 2 sliders

            list.Add(new EditorButton("←", new Rectangle(x, y, qW, h), () => Session.NudgeSelectedCustomButton(-nudgeStep, 0f, TouchEngineSystem.CurrentSafeArea)));
            list.Add(new EditorButton("→", new Rectangle(x + qW + gap, y, qW, h), () => Session.NudgeSelectedCustomButton(nudgeStep, 0f, TouchEngineSystem.CurrentSafeArea)));
            list.Add(new EditorButton("↑", new Rectangle(x + (qW + gap) * 2, y, qW, h), () => Session.NudgeSelectedCustomButton(0f, -nudgeStep, TouchEngineSystem.CurrentSafeArea)));
            list.Add(new EditorButton("↓", new Rectangle(x + (qW + gap) * 3, y, qW, h), () => Session.NudgeSelectedCustomButton(0f, nudgeStep, TouchEngineSystem.CurrentSafeArea)));
            y += h + gap;

            int half = (innerW - gap) / 2;
            list.Add(new EditorButton("Rebind", new Rectangle(x, y, half, h), () =>
            {
                _rebindMode = true;
                _drawerTab = 0;
                _catalogTab = string.Equals(spec.ModName, "Vanilla", StringComparison.Ordinal) ? CatalogTab.Vanilla : CatalogTab.Mods;
                _catalogPage = 0;
            }));
            list.Add(new EditorButton(spec.TriggerMode == KeybindTriggerMode.Tap ? "Modo: Tap" : "Modo: Hold", new Rectangle(x + half + gap, y, half, h),
                () => spec.TriggerMode = spec.TriggerMode == KeybindTriggerMode.Tap ? KeybindTriggerMode.Hold : KeybindTriggerMode.Tap));
            y += h + gap;

            string lbl = _textEditTarget == TextEditTarget.CustomLabel ? _textEditBuffer + "_" : (string.IsNullOrEmpty(spec.Label) ? spec.KeybindName : spec.Label);
            list.Add(new EditorButton($"Rótulo: {lbl}", new Rectangle(x, y, innerW, h),
                () => BeginTextEdit(TextEditTarget.CustomLabel, "editor:custom_label", spec.Label),
                Active: _textEditTarget == TextEditTarget.CustomLabel));
            y += h + gap;

            list.Add(new EditorButton("Ícone / Cor", new Rectangle(x, y, innerW, h), () => OpenIconPicker(spec)));
            y += h + gap;

            list.Add(new EditorButton("Remover botão", new Rectangle(x, y, innerW, h), () => Session.RemoveCustomButton(spec.Id), Destructive: true));
            return;
        }

        HudControlId id = Session.SelectedControl;
        infoText = GetLocalizedControlName(id);
        if (id == HudControlId.CycleProfile)
        {
            y += 32;
            list.Add(new EditorButton(Session.WorkingCopy.ShowCycleProfileButton ? "Ocultar" : "Mostrar", new Rectangle(x, y, innerW, h),
                () => Session.WorkingCopy.ShowCycleProfileButton = !Session.WorkingCopy.ShowCycleProfileButton));
            return;
        }

        y += 120; // Header + 2 sliders
        list.Add(new EditorButton("←", new Rectangle(x, y, qW, h), () => Session.NudgeSelectedControl(-nudgeStep, 0f)));
        list.Add(new EditorButton("→", new Rectangle(x + qW + gap, y, qW, h), () => Session.NudgeSelectedControl(nudgeStep, 0f)));
        list.Add(new EditorButton("↑", new Rectangle(x + (qW + gap) * 2, y, qW, h), () => Session.NudgeSelectedControl(0f, -nudgeStep)));
        list.Add(new EditorButton("↓", new Rectangle(x + (qW + gap) * 3, y, qW, h), () => Session.NudgeSelectedControl(0f, nudgeStep)));
        y += h + gap;

        ControlLayoutOverride ov = Session.WorkingCopy.GetOrCreateOverride(id);
        list.Add(new EditorButton(ov.Enabled ? "Ocultar" : "Mostrar", new Rectangle(x, y, innerW, h),
            () => Session.ToggleControlEnabled(id), Active: ov.Enabled));
        y += h + gap;

        if (id == HudControlId.MoveStick)
        {
            list.Add(new EditorButton(Session.WorkingCopy.MoveStickSwipeUpJump ? "Swipe ↑ Pular: ON" : "Swipe ↑ Pular: OFF",
                new Rectangle(x, y, innerW, h),
                () => Session.WorkingCopy.MoveStickSwipeUpJump = !Session.WorkingCopy.MoveStickSwipeUpJump,
                Active: Session.WorkingCopy.MoveStickSwipeUpJump));
            y += h + gap;
            list.Add(new EditorButton(Session.WorkingCopy.MoveStickSwipeDownDrop ? "Swipe ↓ Descer: ON" : "Swipe ↓ Descer: OFF",
                new Rectangle(x, y, innerW, h),
                () => Session.WorkingCopy.MoveStickSwipeDownDrop = !Session.WorkingCopy.MoveStickSwipeDownDrop,
                Active: Session.WorkingCopy.MoveStickSwipeDownDrop));
        }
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
            new("Manter controles", new Rectangle((int)(px + panelW - btnW - 14f * s), (int)btnY, (int)btnW, (int)btnH),
                () => _resetConfirmOpen = false)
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
                if (!Main.dedServ && ModContent.GetInstance<MobileConfig>().Enabled && Session.IsOpen)
                    DrawEditorOverlay(Main.spriteBatch);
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

        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        float textScale = Math.Clamp(0.72f * s, 0.48f, 1.6f);
        Rectangle whiteSrc = new(HudAtlasMap.WhitePixel.X, HudAtlasMap.WhitePixel.Y, HudAtlasMap.WhitePixel.Width, HudAtlasMap.WhitePixel.Height);

        // 1. Full-screen dimmed canvas + visual grid & center guides
        AppliedHudLayout preview = ComputePreviewLayout(config);
        DrawGridAndGuides(spriteBatch, atlas, whiteSrc, preview);

        // 2. Preview controls
        bool hasConflict = ProfileLayoutApplier.HasAnyConflict(preview, out var builtInConflicts, out var customConflicts);
        MobileHudRenderer.DrawPreview(
            spriteBatch,
            preview,
            config,
            Session.SelectedControl,
            Session.SelectedCustomButtonId,
            builtInConflicts,
            customConflicts,
            EditorTab.Custom);

        // 3. Top bar
        List<EditorButton> topButtons = BuildTopBarButtons(out Rectangle topRect);
        HudAtlas.DrawPanel(spriteBatch, topRect, NavyBg * 0.94f, borderScale: s);
        for (int i = 0; i < topButtons.Count; i++)
            DrawEditorButton(spriteBatch, atlas, font, whiteSrc, topButtons[i], textScale, s);

        // 4. Collapsible side drawer (auto-hidden visually during drag)
        if (_drawerOpen && !Session.ActiveDragFingerId.HasValue)
        {
            List<EditorButton> drawerButtons = BuildDrawerButtons(out Rectangle drawerRect, out string? infoText);
            HudAtlas.DrawPanel(spriteBatch, drawerRect, NavyBg * 0.94f, borderScale: s);

            if (!string.IsNullOrEmpty(infoText))
            {
                HudAtlas.DrawLabel(
                    spriteBatch,
                    font,
                    infoText,
                    new Vector2(drawerRect.X + 8 * s, drawerRect.Y + 48 * s),
                    infoText.StartsWith("Mod inativo", StringComparison.Ordinal) ? GoldAccent : TextLight,
                    textScale * 0.85f,
                    outline: true);
            }

            if (_drawerTab == 1)
            {
                List<SliderRect> sliders = BuildInspectorSliders();
                for (int i = 0; i < sliders.Count; i++)
                    DrawSlider(spriteBatch, atlas, font, whiteSrc, sliders[i], textScale * 0.85f, s);
            }

            for (int i = 0; i < drawerButtons.Count; i++)
                DrawEditorButton(spriteBatch, atlas, font, whiteSrc, drawerButtons[i], textScale, s);
        }

        // 5. Profile dropdown menu
        if (_profileMenuOpen)
        {
            List<EditorButton> menuButtons = BuildProfileMenuButtons(out Rectangle menuRect);
            HudAtlas.DrawPanel(spriteBatch, menuRect, NavyBg * 0.98f, borderScale: s);
            for (int i = 0; i < menuButtons.Count; i++)
                DrawEditorButton(spriteBatch, atlas, font, whiteSrc, menuButtons[i], textScale, s);
        }

        // 6. Icon Picker modal
        if (_iconPickerOpen)
            DrawIconPickerModal(spriteBatch, atlas, font, whiteSrc, textScale, s);

        // 7. Reset confirmation modal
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
            HudAtlas.DrawPanel(spriteBatch, modalRect, NavyBg * 0.98f, borderScale: s);
            HudAtlas.DrawLabel(spriteBatch, font, "Restaurar os controles deste perfil?",
                new Vector2(modalRect.X + 16f * s, modalRect.Y + 18f * s), TextLight, textScale, outline: true);
            foreach (EditorButton btn in BuildResetConfirmButtons())
                DrawEditorButton(spriteBatch, atlas, font, whiteSrc, btn, textScale, s);
        }

        // 7. Conflict / status banner
        string? banner = hasConflict
            ? "Separe os controles destacados para aplicar."
            : (!string.IsNullOrEmpty(_statusBanner) && Environment.TickCount64 < _statusBannerExpiresAtMs ? _statusBanner : null);
        if (!string.IsNullOrEmpty(banner))
        {
            MobileHudRenderer.DrawStatusLabel(
                spriteBatch,
                font,
                banner,
                new PointF(topRect.Center.X, topRect.Bottom + 24f * s),
                s,
                0.95f);
        }
    }

    private static void DrawGridAndGuides(SpriteBatch sb, Texture2D atlas, Rectangle whiteSrc, AppliedHudLayout preview)
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        Rectangle full = new(0, 0, Math.Max(1, Main.screenWidth), Math.Max(1, Main.screenHeight));
        sb.Draw(atlas, full, whiteSrc, new Color(10, 13, 24) * 0.58f);

        int step = Math.Clamp(Session.WorkingCopy.GridSizePx, 8, 64);
        if (Session.WorkingCopy.ShowGrid)
        {
            Color gridCol = BorderLight * 0.16f;
            int minX = (int)MathF.Floor(safe.X);
            int maxX = (int)MathF.Ceiling(safe.X + safe.Width);
            int minY = (int)MathF.Floor(safe.Y);
            int maxY = (int)MathF.Ceiling(safe.Y + safe.Height);

            for (int gx = minX; gx <= maxX; gx += step)
                sb.Draw(atlas, new Rectangle(gx, minY, 1, maxY - minY), whiteSrc, gridCol);
            for (int gy = minY; gy <= maxY; gy += step)
                sb.Draw(atlas, new Rectangle(minX, gy, maxX - minX, 1), whiteSrc, gridCol);
        }

        int cx = (int)MathF.Round(safe.X + safe.Width * 0.5f);
        int cy = (int)MathF.Round(safe.Y + safe.Height * 0.5f);
        bool snapX = false;
        bool snapY = false;

        if (Session.ActiveDragFingerId.HasValue)
        {
            PointF? selCenter = TryGetSelectedCenter(preview);
            if (selCenter.HasValue)
            {
                snapX = MathF.Abs(selCenter.Value.X - cx) <= step;
                snapY = MathF.Abs(selCenter.Value.Y - cy) <= step;
            }
        }

        sb.Draw(atlas, new Rectangle(cx, (int)safe.Y, snapX ? 2 : 1, (int)safe.Height), whiteSrc, snapX ? GoldAccent * 0.85f : BorderLight * 0.32f);
        sb.Draw(atlas, new Rectangle((int)safe.X, cy, (int)safe.Width, snapY ? 2 : 1), whiteSrc, snapY ? GoldAccent * 0.85f : BorderLight * 0.32f);
    }

    private static PointF? TryGetSelectedCenter(AppliedHudLayout preview)
    {
        if (Session.SelectedCustomButtonId != null)
        {
            for (int i = 0; i < preview.CustomButtons.Length; i++)
            {
                if (string.Equals(preview.CustomButtons[i].Spec.Id, Session.SelectedCustomButtonId, StringComparison.Ordinal))
                    return preview.CustomButtons[i].VisualRect.Center;
            }
            return null;
        }

        HudLayout l = preview.Layout;
        return Session.SelectedControl switch
        {
            HudControlId.MoveStick => l.MoveStick.Center,
            HudControlId.AimStick => l.AimStick.Center,
            HudControlId.Jump => l.Jump.Center,
            HudControlId.Grapple => l.Grapple.Center,
            HudControlId.Interact => l.Interact.Center,
            HudControlId.SmartCursor => l.SmartCursor.Center,
            HudControlId.LockOn => l.LockOn.Center,
            HudControlId.UseItem => l.UseItem.Center,
            HudControlId.QuickHeal => l.QuickHeal.VisualRect.Center,
            HudControlId.QuickMana => l.QuickMana.VisualRect.Center,
            HudControlId.QuickBuff => l.QuickBuff.VisualRect.Center,
            HudControlId.Mount => l.Mount.VisualRect.Center,
            HudControlId.AimModeToggle => l.AimModeToggle.VisualRect.Center,
            HudControlId.AutoSwingToggle => l.AutoSwingToggle.VisualRect.Center,
            HudControlId.ZoomIn => l.ZoomIn.VisualRect.Center,
            HudControlId.ZoomOut => l.ZoomOut.VisualRect.Center,
            HudControlId.Backpack => l.Backpack.VisualRect.Center,
            HudControlId.Pause => l.Pause.VisualRect.Center,
            HudControlId.Chat => l.Chat.VisualRect.Center,
            HudControlId.CycleProfile => preview.CycleProfile.VisualRect.Center,
            _ => null
        };
    }

    private static void DrawSlider(
        SpriteBatch sb,
        Texture2D atlas,
        DynamicSpriteFont font,
        Rectangle whiteSrc,
        SliderRect slider,
        float textScale,
        float s)
    {
        HudAtlas.DrawLabel(sb, font, slider.Label, new Vector2(slider.Track.X, slider.Track.Y - 18), TextLight, textScale, outline: true);
        sb.Draw(atlas, slider.Track, whiteSrc, new Color(18, 24, 44) * 0.95f);
        float t = Math.Clamp((slider.Value - slider.Min) / Math.Max(0.0001f, slider.Max - slider.Min), 0f, 1f);
        int fillW = Math.Max(2, (int)MathF.Round(slider.Track.Width * t));
        sb.Draw(atlas, new Rectangle(slider.Track.X, slider.Track.Y, fillW, slider.Track.Height), whiteSrc, GoldAccent * 0.9f);
        int knobX = slider.Track.X + fillW - 5;
        sb.Draw(atlas, new Rectangle(knobX, slider.Track.Y - 3, 10, slider.Track.Height + 6), whiteSrc, TextLight);
        HudAtlas.DrawPanel(sb, slider.Track, BorderLight * 0.55f, borderScale: Math.Max(0.25f, s * 0.35f));
    }

    private static void DrawEditorButton(
        SpriteBatch sb,
        Texture2D atlas,
        DynamicSpriteFont font,
        Rectangle whiteSrc,
        EditorButton btn,
        float textScale,
        float s)
    {
        Color tint = btn.Destructive
            ? DangerRed * 0.95f
            : (btn.Active ? new Color(0x4C, 0x61, 0xA2) : NavyBg * 0.95f);
        HudAtlas.DrawPanel(sb, btn.Rect, tint, borderScale: Math.Max(0.4f, s * 0.65f));

        if (btn.Active)
        {
            const int b = 2;
            sb.Draw(atlas, new Rectangle(btn.Rect.X, btn.Rect.Y, btn.Rect.Width, b), whiteSrc, GoldAccent);
            sb.Draw(atlas, new Rectangle(btn.Rect.X, btn.Rect.Bottom - b, btn.Rect.Width, b), whiteSrc, GoldAccent);
            sb.Draw(atlas, new Rectangle(btn.Rect.X, btn.Rect.Y, b, btn.Rect.Height), whiteSrc, GoldAccent);
            sb.Draw(atlas, new Rectangle(btn.Rect.Right - b, btn.Rect.Y, b, btn.Rect.Height), whiteSrc, GoldAccent);
        }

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
        HudAtlas.DrawLabel(sb, font, display, new Vector2(tx, ty), btn.Active ? GoldAccent : TextLight, textScale, outline: true);
    }

    private static Rectangle GetIconPickerRect()
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        int w = (int)MathF.Round(Math.Clamp(620f * s, 320f, safe.Width - 24f));
        int h = (int)MathF.Round(Math.Clamp(410f * s, 260f, safe.Height - 24f));
        int x = (int)MathF.Round(safe.X + (safe.Width - w) * 0.5f);
        int y = (int)MathF.Round(safe.Y + (safe.Height - h) * 0.5f);
        return new Rectangle(x, y, w, h);
    }

    private static List<IconEntry> GetFilteredIconEntries()
    {
        List<IconEntry> source = _iconPickerTab switch
        {
            IconPickerTab.FromMod => _iconModEntries,
            IconPickerTab.AtlasGlyphs => _iconAtlasEntries,
            IconPickerTab.VanillaGame => _iconVanillaEntries,
            _ => _iconAtlasEntries
        };

        string q = _iconSearchText.Trim();
        if (q.Length == 0)
            return source;

        var filtered = new List<IconEntry>();
        for (int i = 0; i < source.Count; i++)
        {
            IconEntry e = source[i];
            if (e.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                e.OwnerMod.Contains(q, StringComparison.OrdinalIgnoreCase))
            {
                filtered.Add(e);
            }
        }
        return filtered;
    }

    private static void BuildIconPickerChrome(
        CustomKeybindButtonSpec spec,
        out Rectangle modal,
        out List<EditorButton> buttons,
        out List<(IconEntry Entry, Rectangle Cell)> gridCells)
    {
        modal = GetIconPickerRect();
        buttons = new List<EditorButton>();
        gridCells = new List<(IconEntry, Rectangle)>();

        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        int pad = Math.Max(8, (int)MathF.Round(10f * s));
        int gap = Math.Max(4, (int)MathF.Round(6f * s));
        int h = Math.Max(34, (int)MathF.Round(36f * s));
        int innerW = modal.Width - pad * 2;
        int x = modal.X + pad;
        int y = modal.Y + pad;

        int closeW = 38;
        int tabW = (innerW - closeW - gap * 4) / 4;
        buttons.Add(new EditorButton("Do Mod", new Rectangle(x, y, tabW, h), () => { _iconPickerTab = IconPickerTab.FromMod; _iconPickerPage = 0; }, Active: _iconPickerTab == IconPickerTab.FromMod));
        buttons.Add(new EditorButton("Glifos HUD", new Rectangle(x + tabW + gap, y, tabW, h), () => { _iconPickerTab = IconPickerTab.AtlasGlyphs; _iconPickerPage = 0; }, Active: _iconPickerTab == IconPickerTab.AtlasGlyphs));
        buttons.Add(new EditorButton("Vanilla", new Rectangle(x + (tabW + gap) * 2, y, tabW, h), () => { _iconPickerTab = IconPickerTab.VanillaGame; _iconPickerPage = 0; }, Active: _iconPickerTab == IconPickerTab.VanillaGame));
        buttons.Add(new EditorButton("Sigla+Cor", new Rectangle(x + (tabW + gap) * 3, y, tabW, h), () => { _iconPickerTab = IconPickerTab.InitialsColor; }, Active: _iconPickerTab == IconPickerTab.InitialsColor));
        buttons.Add(new EditorButton("X", new Rectangle(modal.Right - pad - closeW, y, closeW, h), CloseIconPicker, Destructive: true));
        y += h + gap;

        if (_iconPickerTab == IconPickerTab.InitialsColor)
        {
            int clearW = Math.Max(84, (int)MathF.Round(100f * s));
            string initDisplay = _textEditTarget == TextEditTarget.CustomInitials
                ? _textEditBuffer + "_"
                : (spec.Initials == null ? $"Auto ({CustomButtonVisuals.ResolveInitials(null, spec.Label, spec.KeybindName)})" : (spec.Initials.Length == 0 ? "(Vazia)" : spec.Initials));

            buttons.Add(new EditorButton($"Sigla: {initDisplay}", new Rectangle(x, y, innerW - clearW - gap, h), () =>
            {
                spec.IconKey = "none";
                spec.VanillaIconId = 0;
                BeginTextEdit(TextEditTarget.CustomInitials, "editor:custom_initials", spec.Initials ?? string.Empty);
            }, Active: _textEditTarget == TextEditTarget.CustomInitials));

            buttons.Add(new EditorButton("Auto", new Rectangle(modal.Right - pad - clearW, y, clearW, h), () =>
            {
                spec.IconKey = "none";
                spec.VanillaIconId = 0;
                spec.Initials = null;
                EndTextEdit(commit: false);
            }));
            y += h + gap * 2;

            // 12 color swatches (6x2)
            const int cols = 6;
            int swGap = gap;
            int swW = (innerW - swGap * (cols - 1)) / cols;
            int swH = Math.Max(38, (int)MathF.Round(46f * s));
            for (int i = 0; i < CustomButtonVisuals.Palette12Hex.Length; i++)
            {
                int col = i % cols;
                int row = i / cols;
                string hex = CustomButtonVisuals.Palette12Hex[i];
                var swRect = new Rectangle(x + col * (swW + swGap), y + row * (swH + swGap), swW, swH);
                buttons.Add(new EditorButton(string.Empty, swRect, () =>
                {
                    spec.IconKey = "none";
                    spec.VanillaIconId = 0;
                    spec.ColorHex = hex;
                }, Active: string.Equals(spec.ColorHex, hex, StringComparison.OrdinalIgnoreCase)));
            }
            return;
        }

        // Search row
        string searchLabel = _textEditTarget == TextEditTarget.IconSearch
            ? _textEditBuffer + "_"
            : (string.IsNullOrEmpty(_iconSearchText) ? "Buscar ícone..." : _iconSearchText);
        buttons.Add(new EditorButton(searchLabel, new Rectangle(x, y, innerW, h),
            () => BeginTextEdit(TextEditTarget.IconSearch, "editor:icon_search", _iconSearchText),
            Active: _textEditTarget == TextEditTarget.IconSearch));
        y += h + gap;

        // 6x4 lazy grid
        const int gridCols = 6;
        const int gridRows = 4;
        const int pageSize = gridCols * gridRows;
        int footerH = h;
        int gridH = Math.Max(80, modal.Bottom - pad - footerH - gap - y);
        int cellW = Math.Max(36, (innerW - gap * (gridCols - 1)) / gridCols);
        int cellH = Math.Max(36, (gridH - gap * (gridRows - 1)) / gridRows);

        List<IconEntry> entries = GetFilteredIconEntries();
        int totalPages = Math.Max(1, (entries.Count + pageSize - 1) / pageSize);
        if (_iconPickerPage < 0 || _iconPickerPage >= totalPages)
            _iconPickerPage = 0;

        int start = _iconPickerPage * pageSize;
        int end = Math.Min(entries.Count, start + pageSize);
        for (int i = start; i < end; i++)
        {
            int local = i - start;
            int col = local % gridCols;
            int row = local / gridCols;
            var cell = new Rectangle(x + col * (cellW + gap), y + row * (cellH + gap), cellW, cellH);
            gridCells.Add((entries[i], cell));
        }

        int fy = modal.Bottom - pad - footerH;
        int half = (innerW - gap) / 2;
        if (totalPages > 1)
        {
            buttons.Add(new EditorButton("< Ant.", new Rectangle(x, fy, half, footerH), () => _iconPickerPage = (_iconPickerPage - 1 + totalPages) % totalPages));
            buttons.Add(new EditorButton($"Próx. ({_iconPickerPage + 1}/{totalPages}) >", new Rectangle(x + half + gap, fy, half, footerH), () => _iconPickerPage = (_iconPickerPage + 1) % totalPages));
        }
        else
        {
            buttons.Add(new EditorButton("Usar Sigla+Cor", new Rectangle(x, fy, innerW, footerH), () => _iconPickerTab = IconPickerTab.InitialsColor));
        }
    }

    private static void TryHandleIconPickerDown(PointF pos)
    {
        CustomKeybindButtonSpec? spec = GetSelectedCustomSpec();
        if (spec == null)
        {
            CloseIconPicker();
            return;
        }

        BuildIconPickerChrome(spec, out Rectangle modal, out List<EditorButton> buttons, out List<(IconEntry Entry, Rectangle Cell)> cells);
        if (TryHandleButtons(buttons, pos))
            return;

        for (int i = 0; i < cells.Count; i++)
        {
            if (!cells[i].Cell.Contains((int)pos.X, (int)pos.Y))
                continue;

            IconEntry entry = cells[i].Entry;
            Texture2D? tex = ResolvePickerEntryTexture(entry, out _);
            if (entry.Kind != CustomIconKind.AtlasGlyph && (tex == null || tex.Width > 128 || tex.Height > 128))
            {
                ShowEditorStatus("Ícone inválido ou maior que 128px.");
                return;
            }

            spec.IconKey = entry.Key;
            spec.VanillaIconId = entry.Kind == CustomIconKind.VanillaItem ? entry.VanillaId : 0;
            CloseIconPicker();
            ShowEditorStatus("Ícone aplicado.");
            return;
        }

        if (!modal.Contains((int)pos.X, (int)pos.Y))
            CloseIconPicker();
    }

    // Lazy visible-page texture lookup; enforces Width <= 128 && Height <= 128.
    private static Texture2D? ResolvePickerEntryTexture(IconEntry entry, out Rectangle srcRect)
    {
        srcRect = default;
        if (entry.Kind == CustomIconKind.AtlasGlyph)
        {
            if (TryGetAtlasGlyph(entry.DisplayName, out AtlasRect glyph))
            {
                srcRect = new Rectangle(glyph.X, glyph.Y, glyph.Width, glyph.Height);
                return HudAtlas.Texture;
            }
            return null;
        }

        Texture2D? tex = null;
        if (entry.Kind == CustomIconKind.VanillaItem)
        {
            tex = HudAtlas.GetItemTexture(entry.VanillaId);
        }
        else if (entry.Kind == CustomIconKind.VanillaBuff)
        {
            if (TextureAssets.Buff != null && entry.VanillaId > 0 && entry.VanillaId < TextureAssets.Buff.Length)
            {
                Asset<Texture2D>? asset = TextureAssets.Buff[entry.VanillaId];
                if (asset != null && !asset.IsLoaded && !string.IsNullOrEmpty(asset.Name))
                    Main.Assets.Request<Texture2D>(asset.Name, AssetRequestMode.AsyncLoad);
                tex = asset != null && asset.IsLoaded ? asset.Value : null;
            }
        }
        else if (!string.IsNullOrWhiteSpace(entry.TexturePath))
        {
            if (!_iconModTextureCache.TryGetValue(entry.TexturePath, out Asset<Texture2D>? asset))
            {
                ModContent.RequestIfExists<Texture2D>(entry.TexturePath, out asset, AssetRequestMode.AsyncLoad);
                _iconModTextureCache[entry.TexturePath] = asset;
            }
            tex = asset != null && asset.IsLoaded ? asset.Value : null;
        }

        if (tex == null || !(tex.Width <= 128 && tex.Height <= 128))
            return null;

        int side = Math.Min(tex.Width, tex.Height);
        srcRect = new Rectangle(0, 0, side, side);
        return tex;
    }

    private static void DrawIconPickerModal(
        SpriteBatch sb,
        Texture2D atlas,
        DynamicSpriteFont font,
        Rectangle whiteSrc,
        float textScale,
        float s)
    {
        CustomKeybindButtonSpec? spec = GetSelectedCustomSpec();
        if (spec == null)
        {
            CloseIconPicker();
            return;
        }

        BuildIconPickerChrome(spec, out Rectangle modal, out List<EditorButton> buttons, out List<(IconEntry Entry, Rectangle Cell)> cells);
        HudAtlas.DrawPanel(sb, modal, NavyBg * 0.98f, borderScale: s);

        for (int i = 0; i < buttons.Count; i++)
            DrawEditorButton(sb, atlas, font, whiteSrc, buttons[i], textScale, s);

        if (_iconPickerTab == IconPickerTab.InitialsColor)
        {
            // Paint 12 color swatches directly over their buttons + contrast preview below.
            float pad = Math.Max(8f, 10f * s);
            int innerW = modal.Width - (int)pad * 2;
            int gap = Math.Max(4, (int)MathF.Round(6f * s));
            int h = Math.Max(34, (int)MathF.Round(36f * s));
            int swW = (innerW - gap * 5) / 6;
            int swH = Math.Max(38, (int)MathF.Round(46f * s));
            int sx = modal.X + (int)pad;
            int sy = modal.Y + (int)pad + (h + gap) * 2 + gap;

            for (int i = 0; i < CustomButtonVisuals.Palette12Hex.Length; i++)
            {
                string hex = CustomButtonVisuals.Palette12Hex[i];
                var r = new Rectangle(sx + (i % 6) * (swW + gap) + 4, sy + (i / 6) * (swH + gap) + 4, swW - 8, swH - 8);
                Color swatch = BorderLight;
                if (LayoutProfileStore.TryParseHexColor(hex, out byte cr, out byte cg, out byte cb))
                    swatch = new Color(cr, cg, cb);
                sb.Draw(atlas, r, whiteSrc, swatch);
            }

            // Live preview badge
            int prevSize = Math.Max(56, (int)MathF.Round(72f * s));
            var prevRect = new Rectangle(modal.Center.X - prevSize / 2, modal.Bottom - prevSize - 24, prevSize, prevSize);
            Color fill = BorderLight;
            if (LayoutProfileStore.TryParseHexColor(spec.ColorHex, out byte br, out byte bg, out byte bb))
                fill = new Color(br, bg, bb);
            sb.Draw(atlas, prevRect, whiteSrc, fill);
            HudAtlas.DrawPanel(sb, prevRect, GoldAccent * 0.9f, borderScale: Math.Max(0.4f, s * 0.5f));
            string initials = CustomButtonVisuals.ResolveInitials(spec.Initials, spec.Label, spec.KeybindName);
            if (!string.IsNullOrEmpty(initials))
            {
                string fgHex = CustomButtonVisuals.PickContrastForegroundHex(spec.ColorHex);
                Color fg = TextLight;
                if (LayoutProfileStore.TryParseHexColor(fgHex, out byte fr, out byte fgg, out byte fb))
                    fg = new Color(fr, fgg, fb);
                Vector2 m = font.MeasureString(initials) * (textScale * 1.1f);
                HudAtlas.DrawLabel(sb, font, initials, new Vector2(prevRect.X + (prevRect.Width - m.X) * 0.5f, prevRect.Y + (prevRect.Height - m.Y) * 0.5f), fg, textScale * 1.1f, outline: false);
            }
            return;
        }

        for (int i = 0; i < cells.Count; i++)
        {
            var (entry, cell) = cells[i];
            bool selected = string.Equals(spec.IconKey, entry.Key, StringComparison.Ordinal);
            HudAtlas.DrawPanel(sb, cell, selected ? new Color(0x4C, 0x61, 0xA2) : NavyBg * 0.92f, borderScale: Math.Max(0.35f, s * 0.45f));

            Texture2D? tex = ResolvePickerEntryTexture(entry, out Rectangle srcRect);
            if (tex != null && srcRect.Width > 0 && srcRect.Height > 0)
            {
                int maxSide = Math.Max(16, Math.Min(cell.Width, cell.Height) - 10);
                float fit = MathF.Min((float)maxSide / srcRect.Width, (float)maxSide / srcRect.Height);
                Vector2 origin = new(srcRect.Width * 0.5f, srcRect.Height * 0.5f);
                sb.Draw(tex, new Vector2(cell.Center.X, cell.Center.Y), srcRect, Color.White, 0f, origin, fit, SpriteEffects.None, 0f);
            }
            else
            {
                HudAtlas.DrawLabel(sb, font, "…", new Vector2(cell.Center.X - 4, cell.Center.Y - 8), BorderLight * 0.6f, textScale * 0.8f);
            }
        }
    }

    private static string GetLocalizedControlName(HudControlId id) => id switch
    {
        HudControlId.MoveStick => "Mover",
        HudControlId.AimStick => "Mirar",
        HudControlId.Jump => "Pular",
        HudControlId.Grapple => "Lançar gancho",
        HudControlId.Interact => "Interagir",
        HudControlId.SmartCursor => "Cursor inteligente",
        HudControlId.LockOn => "Travar alvo",
        HudControlId.AimModeToggle => "Somente mirar / Usar",
        HudControlId.AutoSwingToggle => "Uso automático",
        HudControlId.QuickHeal => "Cura rápida",
        HudControlId.QuickMana => "Mana rápida",
        HudControlId.QuickBuff => "Melhorias rápidas",
        HudControlId.Mount => "Montaria",
        HudControlId.ZoomIn => "Ampliar",
        HudControlId.ZoomOut => "Reduzir",
        HudControlId.CycleProfile => "Alternar perfil",
        HudControlId.Backpack => "Inventário",
        HudControlId.Pause => "Pausar",
        HudControlId.Chat => "Chat",
        HudControlId.UseItem => "Usar item",
        _ => id.ToString()
    };
}
