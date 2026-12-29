#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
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
using Terraria.ModLoader.Config;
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
    private static readonly KeybindTriggerTracker Tracker = new();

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

        string fullKey = LayoutProfileStore.BuildLogicalKeybindName(modName, keybindName);
        if (PlayerInput.Triggers?.Current?.KeyStatus != null &&
            PlayerInput.Triggers.Current.KeyStatus.ContainsKey(fullKey))
        {
            return true;
        }

        var mode = PlayerInput.CurrentProfile?.InputModes[Terraria.GameInput.InputMode.Keyboard];
        return mode?.KeyStatus != null && mode.KeyStatus.ContainsKey(fullKey);
    }

    public static void BeginTick() => Tracker.BeginTick();

    public static void FireKeybind(string modName, string keybindName)
    {
        if (!IsKeybindAvailable(modName, keybindName))
            return;

        string fullKey = LayoutProfileStore.BuildLogicalKeybindName(modName, keybindName);
        KeybindTriggerState state = Tracker.Fire(fullKey);
        WriteTriggerKey(PlayerInput.Triggers.Current, fullKey, state.Current);
        WriteTriggerKey(PlayerInput.Triggers.Old, fullKey, state.Old);
        WriteTriggerKey(PlayerInput.Triggers.JustPressed, fullKey, state.JustPressed);
        WriteTriggerKey(PlayerInput.Triggers.JustReleased, fullKey, state.JustReleased);
    }

    public static void EndTick()
    {
        List<string> toRelease = Tracker.CollectReleased();
        for (int i = 0; i < toRelease.Count; i++)
            ReleaseKeyIfNotPhysicallyHeld(toRelease[i]);
    }

    public static void ReleaseOwnedKeys()
    {
        List<string> toRelease = Tracker.ReleaseAll();
        for (int i = 0; i < toRelease.Count; i++)
            ReleaseKeyIfNotPhysicallyHeld(toRelease[i]);
    }

    private static void WriteTriggerKey(TriggersSet set, string fullKey, bool value)
    {
        if (set?.KeyStatus != null)
            set.KeyStatus[fullKey] = value;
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

        WriteTriggerKey(PlayerInput.Triggers.Current, fullKey, false);
        WriteTriggerKey(PlayerInput.Triggers.Old, fullKey, true);
        WriteTriggerKey(PlayerInput.Triggers.JustPressed, fullKey, false);
        WriteTriggerKey(PlayerInput.Triggers.JustReleased, fullKey, true);
    }
}

public sealed class TouchControlsEditorSystem : ModSystem
{
    public const string PreviewBackdropAssetPath = "tModMobile/Assets/Editor/editor_preview_bg";
    private const string SaveFileName = "tModMobile_layouts.json";

    private static readonly Color PanelBlue = new(63, 82, 151);
    private static readonly Color BtnBlue = new(52, 68, 128);
    private static readonly Color BtnHighlight = new(60, 134, 174);
    private static readonly Color BtnSaveGreen = new(42, 136, 84);
    private static readonly Color BtnDangerRed = new(172, 50, 62);
    private static readonly Color GoldAccent = new(0xF5, 0xC5, 0x42);
    private static readonly Color BorderLight = new(0xD7, 0xE1, 0xF0);
    private static readonly Color TextLight = new(0xF2, 0xF6, 0xFC);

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
        HudControlId.CycleProfile,
        HudControlId.VanillaMinimap,
        HudControlId.VanillaInfoAccs
    };

    private enum EditorModal
    {
        None = 0,
        Catalog = 1,
        Inspector = 2,
        Profiles = 3,
        IconPicker = 4,
        ResetConfirm = 5,
        Settings = 6
    }

    private readonly record struct ConfigSnapshot(
        MovementStickMode MovementStickMode,
        HotbarOrientation HotbarOrientation,
        AimUseMode AimUseMode,
        bool AutoSwingEnabled,
        GrappleMode GrappleMode,
        float ControlsScale,
        float ControlsOpacity,
        bool ShowZoomButtons,
        float SafeMarginHorizontalPercent,
        float SafeMarginVerticalPercent,
        CameraSidePreference CameraSafeSide,
        int LongPressMs,
        bool VirtualCursorFallback,
        bool ShowDiagnosticOverlay);

    private static readonly MethodInfo? ConfigManagerSaveMethod =
        typeof(ConfigManager).GetMethod("Save", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(ModConfig) }, null);

    private static ConfigSnapshot? _configSnapshot;
    private static int _settingsPage;

    private enum ButtonTone
    {
        Default = 0,
        Active = 1,
        Confirm = 2,
        Destructive = 3
    }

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
        Opacity = 2,
        MoveStickAoE = 3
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
        ButtonTone Tone = ButtonTone.Default,
        bool Selected = false);

    private readonly record struct SliderRect(SliderKind Kind, string Label, Rectangle Track, float Value, float Min, float Max);

    private readonly record struct EditorMetrics(float Scale, float TitleScale, float BtnScale, float SubScale, int BtnH, int Gap, int Pad);

    public static LayoutProfileCollection Profiles { get; private set; } = LayoutProfileStore.CreateDefaultCollection();
    public static EditorSessionState Session { get; } = new();
    public static bool IsEditorOpen => Session.IsOpen;
    public static LayoutProfile ActiveProfileForHud => Session.IsOpen ? Session.WorkingCopy : Profiles.ActiveProfile;

    private static Asset<Texture2D>? _previewBackdropAsset;
    private static bool _hasProtectedReadError;
    private static EditorModal _activeModal = EditorModal.None;
    private static bool _dockAtBottom;
    private static bool _dockCollapsed;
    private static int _profilePage;
    private static CatalogTab _catalogTab = CatalogTab.HudMobile;
    private static int _catalogPage;
    private static string _catalogSearch = string.Empty;
    private static bool _rebindMode;
    private static TextEditTarget _textEditTarget = TextEditTarget.None;
    private static string _textEditBuffer = string.Empty;
    private static SliderKind _activeSlider = SliderKind.None;
    private static long? _activeSliderFingerId;
    private static PointF _dragDownScreenPos;
    private static bool _dragMovedBeyondSlop;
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

    private static EditorMetrics GetMetrics()
    {
        float s = Math.Max(0.4f, TouchEngineSystem.CurrentResponsiveScale);
        float titleScale = Math.Clamp(1.56f * s, 0.75f, 3.0f);
        float btnScale = Math.Clamp(1.30f * s, 0.60f, 2.6f);
        float subScale = Math.Clamp(1.12f * s, 0.55f, 2.2f);
        int btnH = Math.Max(34, (int)MathF.Round(72f * s));
        int gap = Math.Max(6, (int)MathF.Round(12f * s));
        int pad = Math.Max(8, (int)MathF.Round(16f * s));
        return new EditorMetrics(s, titleScale, btnScale, subScale, btnH, gap, pad);
    }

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
        ModContent.RequestIfExists<Texture2D>(PreviewBackdropAssetPath, out _previewBackdropAsset, AssetRequestMode.AsyncLoad);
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

        _previewBackdropAsset = null;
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
        _dragMovedBeyondSlop = false;
        Session.EndControlDrag();
    }

    public static void OpenEditor()
    {
        if (!Main.gameMenu)
        {
            Main.playerInventory = false;
            Main.ingameOptionsWindow = false;
            IngameFancyUI.Close();
            if (Main.InGameUI?.CurrentState != null)
                Main.InGameUI.SetState(null);
        }

        if (!Main.dedServ)
            ModKeybindBridge.ReleaseOwnedKeys();

        CloseTransientState();
        _activeModal = EditorModal.None;
        _dockAtBottom = false;
        _dockCollapsed = false;
        _dragMovedBeyondSlop = false;
        _profilePage = 0;
        _settingsPage = 0;
        _statusBanner = null;
        if (!Main.dedServ)
            _configSnapshot = CaptureConfigSnapshot(ModContent.GetInstance<MobileConfig>());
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
            ShowEditorStatus("Separe os controles destacados para salvar.", 3200);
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
        {
            ModKeybindBridge.ReleaseOwnedKeys();
            TrySaveConfig(config);
        }

        _configSnapshot = null;
        Session.CompleteApply();
        CloseTransientState();
        ShowEditorStatus("Controles salvos!");
    }

    public static void CancelEditor()
    {
        if (!Main.dedServ)
        {
            ModKeybindBridge.ReleaseOwnedKeys();
            if (_configSnapshot.HasValue)
                RestoreConfigSnapshot(ModContent.GetInstance<MobileConfig>(), _configSnapshot.Value);
        }

        _configSnapshot = null;
        Session.CancelCollection();
        CloseTransientState();
    }

    private static ConfigSnapshot CaptureConfigSnapshot(MobileConfig config) => new(
        config.MovementStickMode,
        config.HotbarOrientation,
        config.AimUseMode,
        config.AutoSwingEnabled,
        config.GrappleMode,
        config.ControlsScale,
        config.ControlsOpacity,
        config.ShowZoomButtons,
        config.SafeMarginHorizontalPercent,
        config.SafeMarginVerticalPercent,
        config.CameraSafeSide,
        config.LongPressMs,
        config.VirtualCursorFallback,
        config.ShowDiagnosticOverlay);

    private static void RestoreConfigSnapshot(MobileConfig config, ConfigSnapshot snap)
    {
        config.MovementStickMode = snap.MovementStickMode;
        config.HotbarOrientation = snap.HotbarOrientation;
        config.AimUseMode = snap.AimUseMode;
        config.AutoSwingEnabled = snap.AutoSwingEnabled;
        config.GrappleMode = snap.GrappleMode;
        config.ControlsScale = snap.ControlsScale;
        config.ControlsOpacity = snap.ControlsOpacity;
        config.ShowZoomButtons = snap.ShowZoomButtons;
        config.SafeMarginHorizontalPercent = snap.SafeMarginHorizontalPercent;
        config.SafeMarginVerticalPercent = snap.SafeMarginVerticalPercent;
        config.CameraSafeSide = snap.CameraSafeSide;
        config.LongPressMs = snap.LongPressMs;
        config.VirtualCursorFallback = snap.VirtualCursorFallback;
        config.ShowDiagnosticOverlay = snap.ShowDiagnosticOverlay;
        config.OnChanged();
    }

    private static void TrySaveConfig(MobileConfig config)
    {
        try
        {
            config.OnChanged();
            ConfigManagerSaveMethod?.Invoke(null, new object[] { config });
        }
        catch (Exception)
        {
        }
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
        _activeModal = EditorModal.None;
        _rebindMode = false;
        _activeSlider = SliderKind.None;
        _activeSliderFingerId = null;
        _dragMovedBeyondSlop = false;
        ClearIconPickerData();
        Session.EndControlDrag();
    }

    private static void OpenIconPicker(CustomKeybindButtonSpec spec)
    {
        EndTextEdit(commit: false);
        _activeModal = EditorModal.IconPicker;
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

    private static void CloseIconPickerToInspector()
    {
        if (_textEditTarget is TextEditTarget.IconSearch or TextEditTarget.CustomInitials)
            EndTextEdit(commit: false);

        ClearIconPickerData();
        _activeModal = GetSelectedCustomSpec() != null ? EditorModal.Inspector : EditorModal.None;
    }

    private static void ClearIconPickerData()
    {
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

    private static bool HasSelection() =>
        GetSelectedCustomSpec() != null || Session.SelectedControl != HudControlId.None;

    private static bool IsVanillaControl(HudControlId id) =>
        id is HudControlId.VanillaMinimap or HudControlId.VanillaInfoAccs;

    private static VanillaUiElementOverride? GetVanillaOverride(HudControlId id) => id switch
    {
        HudControlId.VanillaMinimap => Session.WorkingCopy.Minimap,
        HudControlId.VanillaInfoAccs => Session.WorkingCopy.InfoAccs,
        _ => null
    };

    private static float GetPreviewUiScale()
    {
        ViewportSnapshot vp = TouchEngineSystem.CurrentViewport;
        return Main.gameMenu
            ? NativeUiScaleMath.ComputeAllowedUiScale(Main.UIScaleWanted, (int)vp.ScreenWidth, (int)vp.ScreenHeight)
            : MathF.Max(0.5f, Main.UIScale);
    }

    private static void ComputeEditorVanillaRects(out RectF minimapRect, out RectF infoRect)
    {
        ViewportSnapshot vp = TouchEngineSystem.CurrentViewport;
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float uiScale = GetPreviewUiScale();
        LayoutProfile profile = Session.WorkingCopy;
        minimapRect = VanillaUiLayoutMath.ComputeMinimapRect(profile.Minimap, safe, uiScale, vp.ScreenWidth, vp.ScreenHeight);
        infoRect = VanillaUiLayoutMath.ComputeInfoAccsRect(profile.InfoAccs, safe, uiScale, vp.ScreenWidth, vp.ScreenHeight, profile.Minimap.Enabled);
    }

    private static AppliedHudLayout ComputePreviewLayout(MobileConfig config)
    {
        ViewportSnapshot vp = TouchEngineSystem.CurrentViewport;
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float baseScale = TouchEngineSystem.CurrentResponsiveScale;
        float hudScale = NativeUiScaleMath.ComputeUnifiedHudScale(baseScale, 1f, config.ControlsScale);
        HotbarOrientation orientation = config.ResolveEffectiveOrientation(Session.WorkingCopy.BaseOrientation);
        RectF defaultMinimapAnchor = HudLayoutBuilder.ComputeDefaultMinimapAnchor(safe, baseScale);

        HudLayout baseLayout = HudLayoutBuilder.Build(
            vp,
            safe,
            hudScale,
            config.MovementStickMode,
            orientation,
            true,
            0,
            config.ShowZoomButtons,
            defaultMinimapAnchor,
            Session.WorkingCopy.HotbarCorner);

        return ProfileLayoutApplier.Apply(baseLayout, Session.WorkingCopy, safe, hudScale);
    }

    public static void ProcessTouchEvent(RawTouchEvent evt, PointF pos)
    {
        if (!Session.IsOpen)
            return;

        EditorMetrics m = GetMetrics();

        // 1. Inline IME Text Edit Banner always takes highest priority.
        if (_textEditTarget != TextEditTarget.None)
        {
            if (evt.Phase == TouchPhase.Down)
                TryHandleButtons(BuildTextEditBannerButtons(m, out _, out _, out _), pos);
            return;
        }

        // 2. Active slider tracking in Inspector modal.
        if (_activeSlider != SliderKind.None && _activeSliderFingerId == evt.FingerId)
        {
            if (evt.Phase == TouchPhase.Move)
                ApplySliderValue(_activeSlider, pos.X, m);
            else if (evt.Phase is TouchPhase.Up or TouchPhase.Cancel)
            {
                _activeSlider = SliderKind.None;
                _activeSliderFingerId = null;
            }
            return;
        }

        // 3. Modals consume all touches; outside tap closes except ResetConfirm.
        if (_activeModal != EditorModal.None)
        {
            if (evt.Phase != TouchPhase.Down)
                return;

            switch (_activeModal)
            {
                case EditorModal.ResetConfirm:
                    TryHandleButtons(BuildResetConfirmButtons(m, out _), pos);
                    return;

                case EditorModal.IconPicker:
                    TryHandleIconPickerDown(pos, m);
                    return;

                case EditorModal.Catalog:
                {
                    List<EditorButton> btns = BuildCatalogModalButtons(m, out Rectangle modal, out _, out _);
                    if (!TryHandleButtons(btns, pos) && !modal.Contains((int)pos.X, (int)pos.Y))
                        _activeModal = EditorModal.None;
                    return;
                }

                case EditorModal.Inspector:
                {
                    List<SliderRect> sliders = BuildInspectorSliders(m);
                    int inflateY = Math.Max(14, (int)MathF.Round(18f * m.Scale));
                    for (int i = 0; i < sliders.Count; i++)
                    {
                        Rectangle hit = sliders[i].Track;
                        hit.Inflate(10, inflateY);
                        if (hit.Contains((int)pos.X, (int)pos.Y))
                        {
                            _activeSlider = sliders[i].Kind;
                            _activeSliderFingerId = evt.FingerId;
                            ApplySliderValue(_activeSlider, pos.X, m);
                            return;
                        }
                    }

                    List<EditorButton> btns = BuildInspectorModalButtons(m, out Rectangle modal, out _, out _);
                    if (!TryHandleButtons(btns, pos) && !modal.Contains((int)pos.X, (int)pos.Y))
                        _activeModal = EditorModal.None;
                    return;
                }

                case EditorModal.Profiles:
                {
                    List<EditorButton> btns = BuildProfilesModalButtons(m, out Rectangle modal);
                    if (!TryHandleButtons(btns, pos) && !modal.Contains((int)pos.X, (int)pos.Y))
                        _activeModal = EditorModal.None;
                    return;
                }

                case EditorModal.Settings:
                {
                    List<EditorButton> btns = BuildSettingsModalButtons(m, out Rectangle modal);
                    if (!TryHandleButtons(btns, pos) && !modal.Contains((int)pos.X, (int)pos.Y))
                        _activeModal = EditorModal.None;
                    return;
                }
            }
            return;
        }

        // 4. Dock, Quick-Edit Bar, and Canvas drag/tap.
        if (evt.Phase == TouchPhase.Down)
        {
            if (Session.ActiveDragFingerId.HasValue)
                return;

            List<EditorButton> dockButtons = BuildDockButtons(m, out Rectangle dockRect);
            if (TryHandleButtons(dockButtons, pos) || dockRect.Contains((int)pos.X, (int)pos.Y))
                return;

            if (HasSelection())
            {
                List<EditorButton> quickButtons = BuildQuickBarButtons(m, out Rectangle quickRect, out _, out _);
                if (TryHandleButtons(quickButtons, pos) || quickRect.Contains((int)pos.X, (int)pos.Y))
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
                _dragDownScreenPos = pos;
                _dragMovedBeyondSlop = false;
                Session.BeginDrag(evt.FingerId, pos);
                return;
            }

            if (preview.CycleProfile.IsVisible && preview.CycleProfile.HitRect.Contains(pos.X, pos.Y))
            {
                Session.SelectedControl = HudControlId.CycleProfile;
                Session.SelectedCustomButtonId = null;
                _rebindMode = false;
                _dragDownScreenPos = pos;
                _dragMovedBeyondSlop = false;
                Session.BeginDrag(evt.FingerId, pos);
                return;
            }

            HudControlId hitCtrl = HitTestPreviewControl(preview.Layout, pos);
            if (hitCtrl != HudControlId.None)
            {
                Session.SelectedControl = hitCtrl;
                Session.SelectedCustomButtonId = null;
                _rebindMode = false;
                _dragDownScreenPos = pos;
                _dragMovedBeyondSlop = false;
                Session.BeginDrag(evt.FingerId, pos);
                return;
            }

            // Vanilla HUD elements sit behind touch buttons, so check them after built-in/custom controls.
            ComputeEditorVanillaRects(out RectF minimapRect, out RectF infoRect);
            if (Session.WorkingCopy.InfoAccs.Enabled && infoRect.Contains(pos.X, pos.Y))
            {
                VanillaUiElementOverride vov = Session.WorkingCopy.InfoAccs;
                if (!vov.UseCustomPosition)
                    (vov.NormalizedX, vov.NormalizedY) = VanillaUiLayoutMath.ToNormalizedCenter(infoRect, TouchEngineSystem.CurrentSafeArea);
                Session.SelectedControl = HudControlId.VanillaInfoAccs;
                Session.SelectedCustomButtonId = null;
                _rebindMode = false;
                _dragDownScreenPos = pos;
                _dragMovedBeyondSlop = false;
                Session.BeginDrag(evt.FingerId, pos);
                return;
            }

            if (Session.WorkingCopy.Minimap.Enabled && minimapRect.Contains(pos.X, pos.Y))
            {
                VanillaUiElementOverride vov = Session.WorkingCopy.Minimap;
                if (!vov.UseCustomPosition)
                    (vov.NormalizedX, vov.NormalizedY) = VanillaUiLayoutMath.ToNormalizedCenter(minimapRect, TouchEngineSystem.CurrentSafeArea);
                Session.SelectedControl = HudControlId.VanillaMinimap;
                Session.SelectedCustomButtonId = null;
                _rebindMode = false;
                _dragDownScreenPos = pos;
                _dragMovedBeyondSlop = false;
                Session.BeginDrag(evt.FingerId, pos);
                return;
            }

            // Empty canvas tap deselects the current control.
            Session.SelectedControl = HudControlId.None;
            Session.SelectedCustomButtonId = null;
            _rebindMode = false;
            return;
        }

        if (evt.Phase == TouchPhase.Move)
        {
            if (Session.ActiveDragFingerId != evt.FingerId)
                return;

            if (!_dragMovedBeyondSlop)
            {
                float dx = pos.X - _dragDownScreenPos.X;
                float dy = pos.Y - _dragDownScreenPos.Y;
                float slop = 10f * m.Scale;
                if (dx * dx + dy * dy < slop * slop)
                    return;

                _dragMovedBeyondSlop = true;
            }

            if (Session.SelectedControl == HudControlId.HotbarGroup && Session.SelectedCustomButtonId == null)
            {
                Session.WorkingCopy.HotbarCorner = HudLayoutBuilder.ResolveCornerFromPoint(pos, TouchEngineSystem.CurrentSafeArea);
                return;
            }

            Session.UpdateDrag(evt.FingerId, pos, TouchEngineSystem.CurrentSafeArea);
            return;
        }

        if (evt.Phase is TouchPhase.Up or TouchPhase.Cancel)
        {
            if (Session.ActiveDragFingerId == evt.FingerId)
            {
                Session.EndDrag(evt.FingerId);
                _dragMovedBeyondSlop = false;
            }
        }
    }

    private static void ApplySliderValue(SliderKind kind, float screenX, EditorMetrics m)
    {
        List<SliderRect> sliders = BuildInspectorSliders(m);
        for (int i = 0; i < sliders.Count; i++)
        {
            if (sliders[i].Kind != kind)
                continue;

            SliderRect sl = sliders[i];
            float t = Math.Clamp((screenX - sl.Track.X) / Math.Max(1f, sl.Track.Width), 0f, 1f);
            float val = sl.Min + (sl.Max - sl.Min) * t;
            ApplyInspectorNumericValue(kind, val);
            return;
        }
    }

    private static void ApplyInspectorNumericValue(SliderKind kind, float val)
    {
        if (Session.SelectedCustomButtonId != null)
        {
            if (kind == SliderKind.Scale)
                Session.SetSelectedCustomScale(Math.Clamp(val, 0.5f, 2.5f));
            else
                Session.SetSelectedCustomOpacity(Math.Clamp(val, 0.1f, 1.0f));
        }
        else if (Session.SelectedControl != HudControlId.None)
        {
            if (kind == SliderKind.Scale)
            {
                if (IsVanillaControl(Session.SelectedControl))
                    Session.SetSelectedScale(Math.Clamp(val, VanillaUiLayoutMath.MinVanillaScale, VanillaUiLayoutMath.MaxVanillaScale));
                else
                    Session.SetSelectedScale(Math.Clamp(val, 0.5f, 2.5f));
            }
            else if (kind == SliderKind.MoveStickAoE)
            {
                Session.SetMoveStickActivationScale(val);
            }
            else if (!IsVanillaControl(Session.SelectedControl))
            {
                Session.SetSelectedOpacity(Math.Clamp(val, 0.1f, 1.0f));
            }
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
        RectF hbBounds = HudLayoutBuilder.GetHotbarBounds(layout);
        if (hbBounds.Width > 0f && hbBounds.Height > 0f && hbBounds.Contains(pos.X, pos.Y))
            return HudControlId.HotbarGroup;
        return HudControlId.None;
    }

    private static Rectangle GetFullScreenBounds()
    {
        int w = PlayerInput.RealScreenWidth > 0 ? PlayerInput.RealScreenWidth : Math.Max(1, Main.screenWidth);
        int h = PlayerInput.RealScreenHeight > 0 ? PlayerInput.RealScreenHeight : Math.Max(1, Main.screenHeight);
        return new Rectangle(0, 0, Math.Max(1, w), Math.Max(1, h));
    }

    private static Rectangle GetDockRect(EditorMetrics m)
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        int edgeMargin = Math.Max(10, (int)MathF.Round(16f * m.Scale));

        if (_dockCollapsed)
        {
            int pillW = (int)MathF.Round(Math.Clamp(420f * m.Scale, 260f, safe.Width - 28f));
            int pillH = (int)MathF.Round(Math.Clamp(74f * m.Scale, 54f, 92f));
            int px = (int)MathF.Round(safe.X + (safe.Width - pillW) * 0.5f);
            int py = _dockAtBottom
                ? (int)MathF.Round(safe.Y + safe.Height - pillH - edgeMargin)
                : (int)MathF.Round(safe.Y + edgeMargin);
            return new Rectangle(px, py, pillW, pillH);
        }

        int w = (int)MathF.Round(Math.Clamp(1160f * m.Scale, Math.Min(540f, safe.Width - 20f), Math.Max(300f, safe.Width - 28f)));
        int h = m.Pad * 2 + m.BtnH * 3 + m.Gap * 2;
        int x = (int)MathF.Round(safe.X + (safe.Width - w) * 0.5f);
        int y = _dockAtBottom
            ? (int)MathF.Round(safe.Y + safe.Height - h - edgeMargin)
            : (int)MathF.Round(safe.Y + edgeMargin);
        return new Rectangle(x, y, w, h);
    }

    private static List<EditorButton> BuildDockButtons(EditorMetrics m, out Rectangle dockRect)
    {
        dockRect = GetDockRect(m);
        var list = new List<EditorButton>(10);

        if (_dockCollapsed)
        {
            list.Add(new EditorButton(
                _dockAtBottom ? "Abrir Menu ▴" : "Abrir Menu ▾",
                dockRect,
                () => _dockCollapsed = false,
                Tone: ButtonTone.Active));
            return list;
        }

        int x = dockRect.X + m.Pad;
        int y = dockRect.Y + m.Pad;
        int innerW = dockRect.Width - m.Pad * 2;

        // Row 1: Profile (46%) | + Controles (30%) | Grade (24%)
        int r1Avail = innerW - m.Gap * 2;
        int wProf = (int)MathF.Round(r1Avail * 0.46f);
        int wCat = (int)MathF.Round(r1Avail * 0.30f);
        int wGrid = r1Avail - wProf - wCat;
        string scopeTag = Session.WorkingCopy.Scope == ProfileScope.Modpack ? "[M]" : "[G]";
        list.Add(new EditorButton(
            $"{scopeTag} {Session.WorkingCopy.Name} ▾",
            new Rectangle(x, y, wProf, m.BtnH),
            () => { _profilePage = 0; _activeModal = EditorModal.Profiles; }));
        list.Add(new EditorButton(
            "+ Controles",
            new Rectangle(x + wProf + m.Gap, y, wCat, m.BtnH),
            () => { _rebindMode = false; _catalogPage = 0; _activeModal = EditorModal.Catalog; },
            Tone: ButtonTone.Active));
        string gridLabel = Session.WorkingCopy.ShowGrid ? $"Grade: {Session.WorkingCopy.GridSizePx}" : "Grade: OFF";
        list.Add(new EditorButton(
            gridLabel,
            new Rectangle(x + wProf + m.Gap + wCat + m.Gap, y, wGrid, m.BtnH),
            () =>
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
            },
            Tone: Session.WorkingCopy.ShowGrid ? ButtonTone.Active : ButtonTone.Default));
        y += m.BtnH + m.Gap;

        // Row 2: Snap (20%) | Config (20%) | Restaurar (20%) | Mover ↕ (20%) | Ocultar (20%)
        int qW = (innerW - m.Gap * 4) / 5;
        int qLastW = innerW - (qW + m.Gap) * 4;
        list.Add(new EditorButton(
            Session.WorkingCopy.SnapToGrid ? "Snap: ON" : "Snap: OFF",
            new Rectangle(x, y, qW, m.BtnH),
            () => Session.WorkingCopy.SnapToGrid = !Session.WorkingCopy.SnapToGrid,
            Tone: Session.WorkingCopy.SnapToGrid ? ButtonTone.Active : ButtonTone.Default));
        list.Add(new EditorButton(
            "Config",
            new Rectangle(x + qW + m.Gap, y, qW, m.BtnH),
            () => { _settingsPage = 0; _activeModal = EditorModal.Settings; },
            Tone: ButtonTone.Active));
        list.Add(new EditorButton(
            "Restaurar",
            new Rectangle(x + (qW + m.Gap) * 2, y, qW, m.BtnH),
            () => _activeModal = EditorModal.ResetConfirm,
            Tone: ButtonTone.Destructive));
        list.Add(new EditorButton(
            "Mover ↕",
            new Rectangle(x + (qW + m.Gap) * 3, y, qW, m.BtnH),
            () => _dockAtBottom = !_dockAtBottom));
        list.Add(new EditorButton(
            "Ocultar",
            new Rectangle(x + (qW + m.Gap) * 4, y, qLastW, m.BtnH),
            () => _dockCollapsed = true));
        y += m.BtnH + m.Gap;

        // Row 3: Cancelar (48%) | Salvar (48%)
        int halfW = (innerW - m.Gap) / 2;
        list.Add(new EditorButton("Cancelar", new Rectangle(x, y, halfW, m.BtnH), CancelEditor, Tone: ButtonTone.Destructive));
        list.Add(new EditorButton("Salvar", new Rectangle(x + halfW + m.Gap, y, innerW - halfW - m.Gap, m.BtnH), ApplyEditor, Tone: ButtonTone.Confirm));

        return list;
    }

    private static List<EditorButton> BuildQuickBarButtons(
        EditorMetrics m,
        out Rectangle barRect,
        out Rectangle labelRect,
        out bool inactiveMod)
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        int edgeMargin = Math.Max(10, (int)MathF.Round(16f * m.Scale));
        int w = (int)MathF.Round(Math.Clamp(1360f * m.Scale, Math.Min(560f, safe.Width - 20f), Math.Max(320f, safe.Width - 28f)));
        int h = m.BtnH + m.Pad * 2;
        int x = (int)MathF.Round(safe.X + (safe.Width - w) * 0.5f);
        int y = _dockAtBottom
            ? (int)MathF.Round(safe.Y + edgeMargin)
            : (int)MathF.Round(safe.Y + safe.Height - h - edgeMargin);
        barRect = new Rectangle(x, y, w, h);

        var list = new List<EditorButton>(6);
        int bx = barRect.Right - m.Pad;
        int by = barRect.Y + m.Pad;
        int sqW = Math.Max(54, (int)MathF.Round(76f * m.Scale));
        int editW = Math.Max(104, (int)MathF.Round(150f * m.Scale));
        int actW = Math.Max(118, (int)MathF.Round(176f * m.Scale));

        // Rightmost: Deselect ✕
        bx -= sqW;
        list.Add(new EditorButton("✕", new Rectangle(bx, by, sqW, m.BtnH), () =>
        {
            Session.SelectedControl = HudControlId.None;
            Session.SelectedCustomButtonId = null;
        }));
        bx -= m.Gap;

        CustomKeybindButtonSpec? spec = GetSelectedCustomSpec();
        inactiveMod = false;

        if (spec != null)
        {
            inactiveMod = !ProfileMatcher.IsButtonModActive(spec.ModName, GetActiveModNames());

            bx -= actW;
            list.Add(new EditorButton("Remover", new Rectangle(bx, by, actW, m.BtnH), () =>
            {
                Session.RemoveCustomButton(spec.Id);
            }, Tone: ButtonTone.Destructive));
            bx -= m.Gap;

            bx -= editW;
            list.Add(new EditorButton("Editar", new Rectangle(bx, by, editW, m.BtnH), () =>
            {
                _activeModal = EditorModal.Inspector;
            }, Tone: ButtonTone.Active));
            bx -= m.Gap;

            bx -= sqW;
            list.Add(new EditorButton("+", new Rectangle(bx, by, sqW, m.BtnH), () =>
            {
                Session.SetSelectedCustomScale(Math.Clamp(spec.Scale + 0.10f, 0.5f, 2.5f));
            }));
            bx -= m.Gap;

            bx -= sqW;
            list.Add(new EditorButton("-", new Rectangle(bx, by, sqW, m.BtnH), () =>
            {
                Session.SetSelectedCustomScale(Math.Clamp(spec.Scale - 0.10f, 0.5f, 2.5f));
            }));
            bx -= m.Gap;
        }
        else
        {
            HudControlId id = Session.SelectedControl;
            bool isCycle = id == HudControlId.CycleProfile;
            VanillaUiElementOverride? vov = GetVanillaOverride(id);
            bool isEnabled = isCycle
                ? Session.WorkingCopy.ShowCycleProfileButton
                : (vov?.Enabled ?? (Session.WorkingCopy.GetOverride(id)?.Enabled ?? true));

            bx -= actW;
            list.Add(new EditorButton(isEnabled ? "Ocultar" : "Mostrar", new Rectangle(bx, by, actW, m.BtnH), () =>
            {
                if (isCycle)
                    Session.WorkingCopy.ShowCycleProfileButton = !Session.WorkingCopy.ShowCycleProfileButton;
                else
                    Session.ToggleControlEnabled(id);
            }, Tone: isEnabled ? ButtonTone.Destructive : ButtonTone.Confirm));
            bx -= m.Gap;

            bx -= editW;
            list.Add(new EditorButton("Editar", new Rectangle(bx, by, editW, m.BtnH), () =>
            {
                _activeModal = EditorModal.Inspector;
            }, Tone: ButtonTone.Active));
            bx -= m.Gap;

            if (id != HudControlId.HotbarGroup && !isCycle)
            {
                float curScale = vov?.Scale ?? (Session.WorkingCopy.GetOverride(id)?.Scale ?? 1.0f);
                float minS = vov != null ? VanillaUiLayoutMath.MinVanillaScale : 0.5f;
                float maxS = vov != null ? VanillaUiLayoutMath.MaxVanillaScale : 2.5f;
                float stepS = vov != null ? 0.05f : 0.10f;
                bx -= sqW;
                list.Add(new EditorButton("+", new Rectangle(bx, by, sqW, m.BtnH), () =>
                {
                    Session.SetSelectedScale(Math.Clamp(curScale + stepS, minS, maxS));
                }));
                bx -= m.Gap;

                bx -= sqW;
                list.Add(new EditorButton("-", new Rectangle(bx, by, sqW, m.BtnH), () =>
                {
                    Session.SetSelectedScale(Math.Clamp(curScale - stepS, minS, maxS));
                }));
                bx -= m.Gap;
            }
        }

        int labelW = Math.Max(80, bx - (barRect.X + m.Pad));
        labelRect = new Rectangle(barRect.X + m.Pad, by, labelW, m.BtnH);
        return list;
    }

    private static Rectangle CenteredModalRect(float targetW, float targetH, float minW, float minH)
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float maxW = Math.Max(280f, safe.Width - 40f);
        float maxH = Math.Max(220f, safe.Height - 40f);
        int w = (int)MathF.Round(Math.Clamp(targetW, Math.Min(minW, maxW), maxW));
        int h = (int)MathF.Round(Math.Clamp(targetH, Math.Min(minH, maxH), maxH));
        int x = (int)MathF.Round(safe.X + (safe.Width - w) * 0.5f);
        int y = (int)MathF.Round(safe.Y + (safe.Height - h) * 0.5f);
        return new Rectangle(x, y, w, h);
    }

    private static List<EditorButton> BuildCatalogModalButtons(
        EditorMetrics m,
        out Rectangle modal,
        out string title,
        out string? emptyMessage)
    {
        modal = CenteredModalRect(1560f * m.Scale, 860f * m.Scale, 580f, 500f);
        title = _rebindMode ? "Escolha o novo atalho" : "Adicionar Controles";
        emptyMessage = null;

        var list = new List<EditorButton>();
        int innerW = modal.Width - m.Pad * 2;
        int x = modal.X + m.Pad;
        int y = modal.Y + m.Pad;

        int closeW = Math.Max(58, (int)MathF.Round(78f * m.Scale));
        list.Add(new EditorButton("✕", new Rectangle(modal.Right - m.Pad - closeW, y, closeW, m.BtnH), () =>
        {
            _rebindMode = false;
            _activeModal = EditorModal.None;
        }, Tone: ButtonTone.Destructive));
        y += m.BtnH + m.Gap;

        // 3 huge tabs
        int tabW = (innerW - m.Gap * 2) / 3;
        list.Add(new EditorButton("HUD Mobile", new Rectangle(x, y, tabW, m.BtnH), () => { _catalogTab = CatalogTab.HudMobile; _catalogPage = 0; },
            Tone: _catalogTab == CatalogTab.HudMobile ? ButtonTone.Active : ButtonTone.Default));
        list.Add(new EditorButton("Vanilla", new Rectangle(x + tabW + m.Gap, y, tabW, m.BtnH), () => { _catalogTab = CatalogTab.Vanilla; _catalogPage = 0; },
            Tone: _catalogTab == CatalogTab.Vanilla ? ButtonTone.Active : ButtonTone.Default));
        list.Add(new EditorButton("Mods", new Rectangle(x + (tabW + m.Gap) * 2, y, innerW - (tabW + m.Gap) * 2, m.BtnH), () => { _catalogTab = CatalogTab.Mods; _catalogPage = 0; },
            Tone: _catalogTab == CatalogTab.Mods ? ButtonTone.Active : ButtonTone.Default));
        y += m.BtnH + m.Gap;

        // Search + Limpar
        int clearW = string.IsNullOrEmpty(_catalogSearch) ? 0 : Math.Max(110, (int)MathF.Round(156f * m.Scale));
        string searchLabel = _textEditTarget == TextEditTarget.CatalogSearch
            ? _textEditBuffer + "_"
            : (string.IsNullOrEmpty(_catalogSearch) ? "Buscar controle..." : _catalogSearch);
        list.Add(new EditorButton(searchLabel, new Rectangle(x, y, innerW - (clearW > 0 ? clearW + m.Gap : 0), m.BtnH),
            () => BeginTextEdit(TextEditTarget.CatalogSearch, "editor:search", _catalogSearch),
            Tone: _textEditTarget == TextEditTarget.CatalogSearch ? ButtonTone.Active : ButtonTone.Default));
        if (clearW > 0)
        {
            list.Add(new EditorButton("Limpar", new Rectangle(modal.Right - m.Pad - clearW, y, clearW, m.BtnH), () =>
            {
                _catalogSearch = string.Empty;
                _catalogPage = 0;
                EndTextEdit(commit: false);
            }));
        }
        y += m.BtnH + m.Gap;

        // 2-column grid of huge cards
        int footerY = modal.Bottom - m.Pad - m.BtnH;
        int availH = Math.Max(m.BtnH, footerY - m.Gap - y);
        int rows = Math.Max(1, (availH + m.Gap) / (m.BtnH + m.Gap));
        int pageSize = rows * 2;
        int colW = (innerW - m.Gap) / 2;
        string query = _catalogSearch.Trim();

        if (_catalogTab == CatalogTab.HudMobile)
        {
            var items = new List<HudControlId>();
            for (int i = 0; i < CatalogHudControls.Length; i++)
            {
                HudControlId cid = CatalogHudControls[i];
                if (query.Length == 0 || GetLocalizedControlName(cid).Contains(query, StringComparison.OrdinalIgnoreCase))
                    items.Add(cid);
            }

            if (items.Count == 0)
            {
                emptyMessage = "Nenhum controle encontrado.";
                return list;
            }

            AddModalPagination(list, ref _catalogPage, items.Count, pageSize, x, footerY, innerW, m.BtnH, m.Gap, out int start, out int end);
            for (int i = start; i < end; i++)
            {
                int local = i - start;
                int col = local % 2;
                int row = local / 2;
                HudControlId cid = items[i];
                bool enabled = cid == HudControlId.CycleProfile
                    ? Session.WorkingCopy.ShowCycleProfileButton
                    : (GetVanillaOverride(cid)?.Enabled ?? (Session.WorkingCopy.GetOverride(cid)?.Enabled ?? true));
                var cell = new Rectangle(x + col * (colW + m.Gap), y + row * (m.BtnH + m.Gap), col == 1 ? innerW - colW - m.Gap : colW, m.BtnH);
                list.Add(new EditorButton(
                    (enabled ? "ON • " : "OFF • ") + GetLocalizedControlName(cid),
                    cell,
                    () =>
                    {
                        if (cid == HudControlId.CycleProfile)
                            Session.WorkingCopy.ShowCycleProfileButton = !Session.WorkingCopy.ShowCycleProfileButton;
                        else
                            Session.ToggleControlEnabled(cid);
                        Session.SelectedControl = cid;
                        Session.SelectedCustomButtonId = null;
                    },
                    Tone: enabled ? ButtonTone.Confirm : ButtonTone.Default,
                    Selected: Session.SelectedControl == cid));
            }
            return list;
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
            emptyMessage = _catalogTab == CatalogTab.Mods
                ? "Nenhum atalho de mod encontrado."
                : "Nenhum atalho vanilla encontrado.";
            return list;
        }

        AddModalPagination(list, ref _catalogPage, entries.Count, pageSize, x, footerY, innerW, m.BtnH, m.Gap, out int kStart, out int kEnd);
        for (int i = kStart; i < kEnd; i++)
        {
            int local = i - kStart;
            int col = local % 2;
            int row = local / 2;
            var entry = entries[i];
            string label = _catalogTab == CatalogTab.Vanilla ? entry.Key : $"{entry.Mod}: {entry.Key}";
            var cell = new Rectangle(x + col * (colW + m.Gap), y + row * (m.BtnH + m.Gap), col == 1 ? innerW - colW - m.Gap : colW, m.BtnH);
            list.Add(new EditorButton(label, cell, () =>
            {
                if (_rebindMode && Session.SelectedCustomButtonId != null)
                {
                    Session.RebindCustomButton(Session.SelectedCustomButtonId, entry.Mod, entry.Key);
                    _rebindMode = false;
                    _activeModal = EditorModal.None;
                    ShowEditorStatus("Atalho atualizado!");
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
                _activeModal = EditorModal.None;
                ShowEditorStatus("Botão adicionado no centro! Arraste para posicionar.");
            }));
        }

        return list;
    }

    private static void AddModalPagination(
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
        out int end,
        bool isProfileList = false)
    {
        int totalPages = Math.Max(1, (totalItems + pageSize - 1) / pageSize);
        if (page < 0 || page >= totalPages)
            page = 0;

        start = page * pageSize;
        end = Math.Min(totalItems, start + pageSize);
        if (totalPages <= 1)
            return;

        int sideW = (int)MathF.Round((innerW - gap * 2) * 0.36f);
        int midW = innerW - sideW * 2 - gap * 2;
        int capturedPage = page;
        Action prev = isProfileList
            ? () => _profilePage = (capturedPage - 1 + totalPages) % totalPages
            : () => _catalogPage = (capturedPage - 1 + totalPages) % totalPages;
        Action next = isProfileList
            ? () => _profilePage = (capturedPage + 1) % totalPages
            : () => _catalogPage = (capturedPage + 1) % totalPages;

        list.Add(new EditorButton("◀ Anterior", new Rectangle(x, y, sideW, h), prev));
        list.Add(new EditorButton($"{page + 1} / {totalPages}", new Rectangle(x + sideW + gap, y, midW, h), () => { }, Tone: ButtonTone.Active));
        list.Add(new EditorButton("Próxima ▶", new Rectangle(x + sideW + midW + gap * 2, y, sideW, h), next));
    }

    private static Rectangle GetInspectorModalRect(EditorMetrics m) =>
        CenteredModalRect(1280f * m.Scale, 900f * m.Scale, 560f, 520f);

    private static void ComputeInspectorRowLayout(
        EditorMetrics m,
        Rectangle modal,
        int rowCount,
        int sliderCount,
        out int rowBtnH,
        out int rowGap,
        out int labelSpace)
    {
        int availH = Math.Max(140, modal.Height - m.Pad * 2 - m.BtnH - m.Gap);
        rowGap = m.Gap;
        labelSpace = Math.Max(20, (int)MathF.Round(30f * m.Scale));
        rowBtnH = m.BtnH;

        int needed = rowCount * rowBtnH + sliderCount * labelSpace + Math.Max(0, rowCount - 1) * rowGap;
        if (needed > availH)
        {
            rowGap = Math.Max(4, rowGap / 2);
            labelSpace = Math.Max(16, (int)MathF.Round(labelSpace * 0.72f));
            int availForButtons = Math.Max(rowCount * 28, availH - sliderCount * labelSpace - Math.Max(0, rowCount - 1) * rowGap);
            rowBtnH = Math.Clamp(availForButtons / Math.Max(1, rowCount), 28, m.BtnH);
        }
    }

    private static List<SliderRect> BuildInspectorSliders(EditorMetrics m)
    {
        var list = new List<SliderRect>(3);
        if (_activeModal != EditorModal.Inspector)
            return list;

        CustomKeybindButtonSpec? spec = GetSelectedCustomSpec();
        if (spec == null && (Session.SelectedControl == HudControlId.None || Session.SelectedControl == HudControlId.CycleProfile || Session.SelectedControl == HudControlId.HotbarGroup))
            return list;

        bool isVanilla = spec == null && IsVanillaControl(Session.SelectedControl);
        bool isMoveStick = spec == null && Session.SelectedControl == HudControlId.MoveStick;
        int sliderCount = isVanilla ? 1 : (isMoveStick ? 3 : 2);
        int rowCount = spec != null ? 6 : (isVanilla ? 4 : (isMoveStick ? 6 : 4));

        Rectangle modal = GetInspectorModalRect(m);
        ComputeInspectorRowLayout(m, modal, rowCount, sliderCount, out int rowBtnH, out int rowGap, out int labelSpace);

        int innerW = modal.Width - m.Pad * 2;
        int stepW = Math.Max(78, (int)MathF.Round(116f * m.Scale));
        int trackX = modal.X + m.Pad + stepW + m.Gap;
        int trackW = Math.Max(120, innerW - (stepW + m.Gap) * 2);
        int trackH = Math.Clamp((int)MathF.Round(42f * m.Scale), 20, Math.Max(20, rowBtnH - 6));
        int y = modal.Y + m.Pad + m.BtnH + rowGap;

        float scaleVal = spec != null
            ? spec.Scale
            : (GetVanillaOverride(Session.SelectedControl)?.Scale ?? (Session.WorkingCopy.GetOverride(Session.SelectedControl)?.Scale ?? 1f));
        float minScale = isVanilla ? VanillaUiLayoutMath.MinVanillaScale : 0.5f;
        float maxScale = isVanilla ? VanillaUiLayoutMath.MaxVanillaScale : 2.5f;
        int scaleTrackY = y + labelSpace + Math.Max(0, (rowBtnH - trackH) / 2);
        list.Add(new SliderRect(SliderKind.Scale, $"Escala: {scaleVal:0.00}x", new Rectangle(trackX, scaleTrackY, trackW, trackH), scaleVal, minScale, maxScale));
        y += labelSpace + rowBtnH + rowGap;

        if (!isVanilla)
        {
            float opacVal = spec != null ? spec.Opacity : (Session.WorkingCopy.GetOverride(Session.SelectedControl)?.Opacity ?? 1f);
            int opacTrackY = y + labelSpace + Math.Max(0, (rowBtnH - trackH) / 2);
            list.Add(new SliderRect(SliderKind.Opacity, $"Opacidade: {(int)MathF.Round(opacVal * 100f)}%", new Rectangle(trackX, opacTrackY, trackW, trackH), opacVal, 0.1f, 1.0f));
            y += labelSpace + rowBtnH + rowGap;
        }

        if (isMoveStick)
        {
            float aoeVal = Session.WorkingCopy.MoveStickActivationScale;
            int aoeTrackY = y + labelSpace + Math.Max(0, (rowBtnH - trackH) / 2);
            list.Add(new SliderRect(
                SliderKind.MoveStickAoE,
                $"Área de Ativação: {aoeVal:0.00}x",
                new Rectangle(trackX, aoeTrackY, trackW, trackH),
                aoeVal,
                HudLayoutBuilder.MinMoveStickActivationScale,
                HudLayoutBuilder.MaxMoveStickActivationScale));
        }

        return list;
    }

    private static List<EditorButton> BuildInspectorModalButtons(
        EditorMetrics m,
        out Rectangle modal,
        out string title,
        out string? subtitle)
    {
        modal = GetInspectorModalRect(m);
        subtitle = null;
        var list = new List<EditorButton>();

        int innerW = modal.Width - m.Pad * 2;
        int x = modal.X + m.Pad;
        int y = modal.Y + m.Pad;

        int closeW = Math.Max(58, (int)MathF.Round(78f * m.Scale));
        list.Add(new EditorButton("✕", new Rectangle(modal.Right - m.Pad - closeW, y, closeW, m.BtnH), () => _activeModal = EditorModal.None, Tone: ButtonTone.Destructive));

        CustomKeybindButtonSpec? spec = GetSelectedCustomSpec();
        if (spec == null && Session.SelectedControl == HudControlId.None)
        {
            title = "Editar Controle";
            subtitle = "Selecione um controle na tela.";
            return list;
        }

        if (spec == null && Session.SelectedControl == HudControlId.CycleProfile)
        {
            title = GetLocalizedControlName(HudControlId.CycleProfile);
            y += m.BtnH + m.Gap * 2;
            bool visible = Session.WorkingCopy.ShowCycleProfileButton;
            list.Add(new EditorButton(visible ? "Visível: SIM" : "Visível: NÃO", new Rectangle(x, y, innerW, m.BtnH),
                () => Session.WorkingCopy.ShowCycleProfileButton = !Session.WorkingCopy.ShowCycleProfileButton,
                Tone: visible ? ButtonTone.Confirm : ButtonTone.Default));
            return list;
        }

        if (spec == null && Session.SelectedControl == HudControlId.HotbarGroup)
        {
            MobileConfig cfg = ModContent.GetInstance<MobileConfig>();
            title = GetLocalizedControlName(HudControlId.HotbarGroup);
            subtitle = "Arraste a hotbar inteira para trocar de canto.";
            y += m.BtnH + m.Gap * 2;
            int hbHalfW = (innerW - m.Gap) / 2;
            int hbRightW = innerW - hbHalfW - m.Gap;
            bool isTwoCol = cfg.ResolveEffectiveOrientation(Session.WorkingCopy.BaseOrientation) == HotbarOrientation.TwoColumns;
            list.Add(new EditorButton("Vertical 2×5", new Rectangle(x, y, hbHalfW, m.BtnH), () =>
            {
                cfg.HotbarOrientation = HotbarOrientation.TwoColumns;
                Session.WorkingCopy.BaseOrientation = HotbarOrientation.TwoColumns;
            }, Tone: isTwoCol ? ButtonTone.Active : ButtonTone.Default, Selected: isTwoCol));
            list.Add(new EditorButton("Horizontal 1×10", new Rectangle(x + hbHalfW + m.Gap, y, hbRightW, m.BtnH), () =>
            {
                cfg.HotbarOrientation = HotbarOrientation.Horizontal;
                Session.WorkingCopy.BaseOrientation = HotbarOrientation.Horizontal;
            }, Tone: !isTwoCol ? ButtonTone.Active : ButtonTone.Default, Selected: !isTwoCol));
            y += m.BtnH + m.Gap;

            HotbarCorner cur = Session.WorkingCopy.HotbarCorner;
            list.Add(new EditorButton("Topo Esq", new Rectangle(x, y, hbHalfW, m.BtnH), () => Session.WorkingCopy.HotbarCorner = HotbarCorner.TopLeft,
                Tone: cur == HotbarCorner.TopLeft ? ButtonTone.Active : ButtonTone.Default, Selected: cur == HotbarCorner.TopLeft));
            list.Add(new EditorButton("Topo Dir", new Rectangle(x + hbHalfW + m.Gap, y, hbRightW, m.BtnH), () => Session.WorkingCopy.HotbarCorner = HotbarCorner.TopRight,
                Tone: cur == HotbarCorner.TopRight ? ButtonTone.Active : ButtonTone.Default, Selected: cur == HotbarCorner.TopRight));
            y += m.BtnH + m.Gap;
            list.Add(new EditorButton("Inf Esq", new Rectangle(x, y, hbHalfW, m.BtnH), () => Session.WorkingCopy.HotbarCorner = HotbarCorner.BottomLeft,
                Tone: cur == HotbarCorner.BottomLeft ? ButtonTone.Active : ButtonTone.Default, Selected: cur == HotbarCorner.BottomLeft));
            list.Add(new EditorButton("Inf Dir", new Rectangle(x + hbHalfW + m.Gap, y, hbRightW, m.BtnH), () => Session.WorkingCopy.HotbarCorner = HotbarCorner.BottomRight,
                Tone: cur == HotbarCorner.BottomRight ? ButtonTone.Active : ButtonTone.Default, Selected: cur == HotbarCorner.BottomRight));
            return list;
        }

        int stepW = Math.Max(78, (int)MathF.Round(116f * m.Scale));
        VanillaUiElementOverride? vov = spec == null ? GetVanillaOverride(Session.SelectedControl) : null;
        bool isMoveStick = spec == null && Session.SelectedControl == HudControlId.MoveStick;
        int sliderCount = vov != null ? 1 : (isMoveStick ? 3 : 2);
        int rowCount = spec != null ? 6 : (vov != null ? 4 : (isMoveStick ? 6 : 4));
        ComputeInspectorRowLayout(m, modal, rowCount, sliderCount, out int rowBtnH, out int rowGap, out int labelSpace);

        float curScale = spec != null ? spec.Scale : (vov?.Scale ?? (Session.WorkingCopy.GetOverride(Session.SelectedControl)?.Scale ?? 1f));
        float curOpac = spec != null ? spec.Opacity : (Session.WorkingCopy.GetOverride(Session.SelectedControl)?.Opacity ?? 1f);

        y += m.BtnH + rowGap;

        // Scale row ±0.05 buttons
        int scaleBtnY = y + labelSpace;
        list.Add(new EditorButton("-0.05", new Rectangle(x, scaleBtnY, stepW, rowBtnH), () => ApplyInspectorNumericValue(SliderKind.Scale, curScale - 0.05f)));
        list.Add(new EditorButton("+0.05", new Rectangle(modal.Right - m.Pad - stepW, scaleBtnY, stepW, rowBtnH), () => ApplyInspectorNumericValue(SliderKind.Scale, curScale + 0.05f)));
        y = scaleBtnY + rowBtnH + rowGap;

        if (vov == null)
        {
            // Opacity row ±0.05 buttons
            int opacBtnY = y + labelSpace;
            list.Add(new EditorButton("-5%", new Rectangle(x, opacBtnY, stepW, rowBtnH), () => ApplyInspectorNumericValue(SliderKind.Opacity, curOpac - 0.05f)));
            list.Add(new EditorButton("+5%", new Rectangle(modal.Right - m.Pad - stepW, opacBtnY, stepW, rowBtnH), () => ApplyInspectorNumericValue(SliderKind.Opacity, curOpac + 0.05f)));
            y = opacBtnY + rowBtnH + rowGap;
        }

        if (isMoveStick)
        {
            float curAoe = Session.WorkingCopy.MoveStickActivationScale;
            int aoeBtnY = y + labelSpace;
            list.Add(new EditorButton("-0.10", new Rectangle(x, aoeBtnY, stepW, rowBtnH), () => ApplyInspectorNumericValue(SliderKind.MoveStickAoE, curAoe - 0.10f)));
            list.Add(new EditorButton("+0.10", new Rectangle(modal.Right - m.Pad - stepW, aoeBtnY, stepW, rowBtnH), () => ApplyInspectorNumericValue(SliderKind.MoveStickAoE, curAoe + 0.10f)));
            y = aoeBtnY + rowBtnH + rowGap;
        }

        // Nudge row
        float nudgeStep = Session.WorkingCopy.SnapToGrid ? Math.Max(2f, Session.WorkingCopy.GridSizePx) : 2f;
        int qW = (innerW - m.Gap * 3) / 4;
        int qLastW = innerW - (qW + m.Gap) * 3;
        if (spec != null)
        {
            list.Add(new EditorButton("←", new Rectangle(x, y, qW, rowBtnH), () => Session.NudgeSelectedCustomButton(-nudgeStep, 0f, TouchEngineSystem.CurrentSafeArea)));
            list.Add(new EditorButton("→", new Rectangle(x + qW + m.Gap, y, qW, rowBtnH), () => Session.NudgeSelectedCustomButton(nudgeStep, 0f, TouchEngineSystem.CurrentSafeArea)));
            list.Add(new EditorButton("↑", new Rectangle(x + (qW + m.Gap) * 2, y, qW, rowBtnH), () => Session.NudgeSelectedCustomButton(0f, -nudgeStep, TouchEngineSystem.CurrentSafeArea)));
            list.Add(new EditorButton("↓", new Rectangle(x + (qW + m.Gap) * 3, y, qLastW, rowBtnH), () => Session.NudgeSelectedCustomButton(0f, nudgeStep, TouchEngineSystem.CurrentSafeArea)));
        }
        else if (vov != null)
        {
            ComputeEditorVanillaRects(out RectF mmRect, out RectF infoRect);
            RectF curRect = Session.SelectedControl == HudControlId.VanillaMinimap ? mmRect : infoRect;
            RectF safe = TouchEngineSystem.CurrentSafeArea;
            list.Add(new EditorButton("←", new Rectangle(x, y, qW, rowBtnH), () => Session.NudgeSelectedVanillaControl(-nudgeStep, 0f, curRect, safe)));
            list.Add(new EditorButton("→", new Rectangle(x + qW + m.Gap, y, qW, rowBtnH), () => Session.NudgeSelectedVanillaControl(nudgeStep, 0f, curRect, safe)));
            list.Add(new EditorButton("↑", new Rectangle(x + (qW + m.Gap) * 2, y, qW, rowBtnH), () => Session.NudgeSelectedVanillaControl(0f, -nudgeStep, curRect, safe)));
            list.Add(new EditorButton("↓", new Rectangle(x + (qW + m.Gap) * 3, y, qLastW, rowBtnH), () => Session.NudgeSelectedVanillaControl(0f, nudgeStep, curRect, safe)));
        }
        else
        {
            list.Add(new EditorButton("←", new Rectangle(x, y, qW, rowBtnH), () => Session.NudgeSelectedControl(-nudgeStep, 0f)));
            list.Add(new EditorButton("→", new Rectangle(x + qW + m.Gap, y, qW, rowBtnH), () => Session.NudgeSelectedControl(nudgeStep, 0f)));
            list.Add(new EditorButton("↑", new Rectangle(x + (qW + m.Gap) * 2, y, qW, rowBtnH), () => Session.NudgeSelectedControl(0f, -nudgeStep)));
            list.Add(new EditorButton("↓", new Rectangle(x + (qW + m.Gap) * 3, y, qLastW, rowBtnH), () => Session.NudgeSelectedControl(0f, nudgeStep)));
        }
        y += rowBtnH + rowGap;

        int halfW = (innerW - m.Gap) / 2;
        int rightW = innerW - halfW - m.Gap;

        if (spec != null)
        {
            bool modActive = ProfileMatcher.IsButtonModActive(spec.ModName, GetActiveModNames());
            title = string.IsNullOrWhiteSpace(spec.Label) ? spec.KeybindName : spec.Label;
            subtitle = modActive ? $"{spec.ModName}: {spec.KeybindName}" : $"Mod inativo — {spec.ModName}";

            list.Add(new EditorButton("Trocar Atalho", new Rectangle(x, y, halfW, rowBtnH), () =>
            {
                _rebindMode = true;
                _catalogTab = string.Equals(spec.ModName, "Vanilla", StringComparison.Ordinal) ? CatalogTab.Vanilla : CatalogTab.Mods;
                _catalogPage = 0;
                _activeModal = EditorModal.Catalog;
            }));
            list.Add(new EditorButton(spec.TriggerMode == KeybindTriggerMode.Tap ? "Modo: Tap" : "Modo: Hold",
                new Rectangle(x + halfW + m.Gap, y, rightW, rowBtnH),
                () => spec.TriggerMode = spec.TriggerMode == KeybindTriggerMode.Tap ? KeybindTriggerMode.Hold : KeybindTriggerMode.Tap,
                Tone: ButtonTone.Active));
            y += rowBtnH + rowGap;

            string lbl = _textEditTarget == TextEditTarget.CustomLabel
                ? _textEditBuffer + "_"
                : (string.IsNullOrEmpty(spec.Label) ? spec.KeybindName : spec.Label);
            list.Add(new EditorButton($"Rótulo: {lbl}", new Rectangle(x, y, halfW, rowBtnH),
                () => BeginTextEdit(TextEditTarget.CustomLabel, "editor:custom_label", spec.Label)));
            list.Add(new EditorButton("Ícone e Cor", new Rectangle(x + halfW + m.Gap, y, rightW, rowBtnH),
                () => OpenIconPicker(spec), Tone: ButtonTone.Active));
            y += rowBtnH + rowGap;

            list.Add(new EditorButton("Remover Botão", new Rectangle(x, y, innerW, rowBtnH), () =>
            {
                Session.RemoveCustomButton(spec.Id);
                _activeModal = EditorModal.None;
            }, Tone: ButtonTone.Destructive));
            return list;
        }

        HudControlId id = Session.SelectedControl;
        title = GetLocalizedControlName(id);
        if (vov != null)
        {
            list.Add(new EditorButton(vov.Enabled ? "Visível: SIM" : "Visível: NÃO", new Rectangle(x, y, innerW, rowBtnH),
                () => Session.ToggleControlEnabled(id),
                Tone: vov.Enabled ? ButtonTone.Confirm : ButtonTone.Default));
            y += rowBtnH + rowGap;
            list.Add(new EditorButton("Posição/Tamanho Padrão", new Rectangle(x, y, innerW, rowBtnH),
                Session.ResetSelectedVanillaPosition));
            return list;
        }

        ControlLayoutOverride ov = Session.WorkingCopy.GetOrCreateOverride(id);
        list.Add(new EditorButton(ov.Enabled ? "Visível: SIM" : "Visível: NÃO", new Rectangle(x, y, innerW, rowBtnH),
            () => Session.ToggleControlEnabled(id),
            Tone: ov.Enabled ? ButtonTone.Confirm : ButtonTone.Default));
        y += rowBtnH + rowGap;

        if (id == HudControlId.MoveStick)
        {
            list.Add(new EditorButton(Session.WorkingCopy.MoveStickSwipeUpJump ? "Swipe ↑ Pular: ON" : "Swipe ↑ Pular: OFF",
                new Rectangle(x, y, halfW, rowBtnH),
                () => Session.WorkingCopy.MoveStickSwipeUpJump = !Session.WorkingCopy.MoveStickSwipeUpJump,
                Tone: Session.WorkingCopy.MoveStickSwipeUpJump ? ButtonTone.Confirm : ButtonTone.Default));
            list.Add(new EditorButton(Session.WorkingCopy.MoveStickSwipeDownDrop ? "Swipe ↓ Descer: ON" : "Swipe ↓ Descer: OFF",
                new Rectangle(x + halfW + m.Gap, y, rightW, rowBtnH),
                () => Session.WorkingCopy.MoveStickSwipeDownDrop = !Session.WorkingCopy.MoveStickSwipeDownDrop,
                Tone: Session.WorkingCopy.MoveStickSwipeDownDrop ? ButtonTone.Confirm : ButtonTone.Default));
        }

        return list;
    }

    private static List<EditorButton> BuildProfilesModalButtons(EditorMetrics m, out Rectangle modal)
    {
        modal = CenteredModalRect(1260f * m.Scale, 820f * m.Scale, 560f, 480f);
        var list = new List<EditorButton>();

        int innerW = modal.Width - m.Pad * 2;
        int x = modal.X + m.Pad;
        int y = modal.Y + m.Pad;

        int closeW = Math.Max(58, (int)MathF.Round(78f * m.Scale));
        list.Add(new EditorButton("✕", new Rectangle(modal.Right - m.Pad - closeW, y, closeW, m.BtnH), () => _activeModal = EditorModal.None, Tone: ButtonTone.Destructive));
        y += m.BtnH + m.Gap;

        int footerRowsH = m.BtnH * 3 + m.Gap * 2;
        int footerTop = modal.Bottom - m.Pad - footerRowsH;
        int count = Session.WorkingProfiles.Profiles.Count;
        int availWithoutPager = footerTop - m.Gap - y;
        int rowH = Math.Max(m.BtnH, Math.Min(m.BtnH + 4, 80));
        int maxRowsNoPager = Math.Max(1, (availWithoutPager + m.Gap) / (rowH + m.Gap));
        bool needsPager = count > maxRowsNoPager;
        int listBottom = needsPager ? footerTop - m.Gap - m.BtnH - m.Gap : footerTop - m.Gap;
        int pageSize = Math.Max(1, (listBottom - y + m.Gap) / (rowH + m.Gap));

        if (needsPager)
            AddModalPagination(list, ref _profilePage, count, pageSize, x, footerTop - m.Gap - m.BtnH, innerW, m.BtnH, m.Gap, out int start, out int end, isProfileList: true);
        else
            _profilePage = 0;

        int pStart = needsPager ? _profilePage * pageSize : 0;
        int pEnd = Math.Min(count, pStart + pageSize);
        for (int i = pStart; i < pEnd; i++)
        {
            int idx = i;
            LayoutProfile p = Session.WorkingProfiles.Profiles[i];
            string badge = p.Scope == ProfileScope.Modpack ? $"[Modpack ({p.LinkedMods.Count})] " : "[Global] ";
            bool active = i == Session.ActiveIndex;
            list.Add(new EditorButton(badge + p.Name, new Rectangle(x, y, innerW, rowH), () =>
            {
                EndTextEdit(commit: false);
                ModKeybindBridge.ReleaseOwnedKeys();
                Session.SelectProfile(idx);
            }, Tone: active ? ButtonTone.Active : ButtonTone.Default, Selected: active));
            y += rowH + m.Gap;
        }

        int fy = footerTop;
        int halfW = (innerW - m.Gap) / 2;
        int rightW = innerW - halfW - m.Gap;
        list.Add(new EditorButton("+ Novo Perfil", new Rectangle(x, fy, halfW, m.BtnH), () =>
        {
            Session.CreateProfile($"Perfil {Session.WorkingProfiles.Profiles.Count + 1}");
        }, Tone: ButtonTone.Confirm));
        list.Add(new EditorButton("Duplicar", new Rectangle(x + halfW + m.Gap, fy, rightW, m.BtnH), () =>
        {
            Session.DuplicateActiveProfile();
        }));
        fy += m.BtnH + m.Gap;

        list.Add(new EditorButton("Renomear", new Rectangle(x, fy, halfW, m.BtnH), () =>
        {
            BeginTextEdit(TextEditTarget.ProfileName, "editor:profile_name", Session.WorkingCopy.Name);
        }));
        list.Add(new EditorButton("Excluir", new Rectangle(x + halfW + m.Gap, fy, rightW, m.BtnH), () =>
        {
            Session.DeleteActiveProfile();
        }, Tone: ButtonTone.Destructive));
        fy += m.BtnH + m.Gap;

        bool isModpack = Session.WorkingCopy.Scope == ProfileScope.Modpack;
        list.Add(new EditorButton(
            isModpack ? "Mudar para Global" : "Vincular ao Modpack Atual",
            new Rectangle(x, fy, innerW, m.BtnH),
            () =>
            {
                if (isModpack)
                    Session.UnlinkActiveProfileToGlobal();
                else
                    Session.LinkActiveProfileToMods(GetActiveModNames());
            },
            Tone: isModpack ? ButtonTone.Active : ButtonTone.Default));

        return list;
    }

    private static List<EditorButton> BuildResetConfirmButtons(EditorMetrics m, out Rectangle modal)
    {
        modal = CenteredModalRect(980f * m.Scale, 310f * m.Scale, 500f, 240f);
        int innerW = modal.Width - m.Pad * 2;
        int btnH = (int)MathF.Round(Math.Clamp(76f * m.Scale, 56f, 92f));
        int btnW = (innerW - m.Gap) / 2;
        int btnY = modal.Bottom - m.Pad - btnH;

        return new List<EditorButton>
        {
            new("Restaurar", new Rectangle(modal.X + m.Pad, btnY, btnW, btnH), () =>
            {
                Session.ResetToDefault();
                _activeModal = EditorModal.None;
                ShowEditorStatus("Perfil restaurado para o padrão.");
            }, Tone: ButtonTone.Destructive),
            new("Manter", new Rectangle(modal.X + m.Pad + btnW + m.Gap, btnY, innerW - btnW - m.Gap, btnH),
                () => _activeModal = EditorModal.None)
        };
    }

    private static List<EditorButton> BuildTextEditBannerButtons(
        EditorMetrics m,
        out Rectangle banner,
        out Rectangle inputRect,
        out string fieldTitle)
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float maxW = Math.Max(320f, safe.Width - 28f);
        int w = (int)MathF.Round(Math.Clamp(1320f * m.Scale, Math.Min(540f, maxW), maxW));
        int h = (int)MathF.Round(Math.Clamp(168f * m.Scale, 128f, Math.Max(128f, safe.Height - 28f)));
        int x = (int)MathF.Round(safe.X + (safe.Width - w) * 0.5f);
        int y = (int)MathF.Round(safe.Y + Math.Max(10f, 14f * m.Scale));
        banner = new Rectangle(x, y, w, h);

        fieldTitle = _textEditTarget switch
        {
            TextEditTarget.ProfileName => "Nome do Perfil",
            TextEditTarget.CustomLabel => "Rótulo do Botão",
            TextEditTarget.CatalogSearch => "Buscar Controle",
            TextEditTarget.IconSearch => "Buscar Ícone",
            TextEditTarget.CustomInitials => "Sigla (até 4 letras)",
            _ => "Editar Texto"
        };

        int cancelW = Math.Max(126, (int)MathF.Round(196f * m.Scale));
        int okW = Math.Max(110, (int)MathF.Round(156f * m.Scale));
        int btnY = banner.Bottom - m.Pad - m.BtnH;
        int inputW = Math.Max(120, banner.Width - m.Pad * 2 - okW - cancelW - m.Gap * 2);
        inputRect = new Rectangle(banner.X + m.Pad, btnY, inputW, m.BtnH);

        int okX = inputRect.Right + m.Gap;
        int cancelX = okX + okW + m.Gap;
        return new List<EditorButton>
        {
            new("✓ OK", new Rectangle(okX, btnY, okW, m.BtnH), () => EndTextEdit(commit: true), Tone: ButtonTone.Confirm),
            new("✕ Cancelar", new Rectangle(cancelX, btnY, cancelW, m.BtnH), () => EndTextEdit(commit: false), Tone: ButtonTone.Destructive)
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

        bool hideOthers = Session.IsOpen && ModContent.GetInstance<MobileConfig>().Enabled;
        if (hideOthers)
        {
            for (int i = 0; i < layers.Count; i++)
            {
                if (!layers[i].Name.Equals("tModMobile: Diagnostic Overlay", StringComparison.Ordinal))
                    layers[i].Active = false;
            }
        }

        int diagIndex = layers.FindIndex(l => l.Name.Equals("tModMobile: Diagnostic Overlay", StringComparison.Ordinal));
        int insertIndex = hideOthers
            ? (diagIndex >= 0 ? diagIndex : layers.Count)
            : (layers.FindIndex(l => l.Name.Equals("tModMobile: Universal Mod UI Adapter", StringComparison.Ordinal)) is int mIdx && mIdx >= 0
                ? mIdx
                : (layers.FindIndex(l => l.Name.Equals("Vanilla: Mouse Text", StringComparison.Ordinal)) is int mtIdx && mtIdx >= 0 ? mtIdx : layers.Count));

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

        EditorMetrics m = GetMetrics();
        Rectangle whiteSrc = new(HudAtlasMap.WhitePixel.X, HudAtlasMap.WhitePixel.Y, HudAtlasMap.WhitePixel.Width, HudAtlasMap.WhitePixel.Height);
        Rectangle full = GetFullScreenBounds();

        // 1. Opaque static illustrative backdrop (ready for Assets/Editor/editor_preview_bg.png).
        DrawStaticBackdrop(spriteBatch, atlas, whiteSrc, full);

        // 2. Grid and snap center guides.
        AppliedHudLayout preview = ComputePreviewLayout(config);
        DrawGridAndGuides(spriteBatch, atlas, whiteSrc, preview);

        // 2.5. Vanilla HUD elements preview (drawn behind touch buttons to match in-game layering).
        DrawVanillaUiPreviews(spriteBatch, atlas, font, whiteSrc, m);

        // 3. HUD controls preview.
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

        // 4. Floating dock, hint text, and opposite-edge quick-edit bar.
        bool showFloatingChrome = _activeModal == EditorModal.None && !_dragMovedBeyondSlop;
        Rectangle dockRect = GetDockRect(m);
        if (showFloatingChrome)
        {
            List<EditorButton> dockButtons = BuildDockButtons(m, out dockRect);
            if (!_dockCollapsed)
                VanillaUiAssets.DrawVanillaPanel(spriteBatch, dockRect, PanelBlue * 0.96f, Color.White, fallbackScale: m.Scale);

            for (int i = 0; i < dockButtons.Count; i++)
                DrawEditorButton(spriteBatch, atlas, font, whiteSrc, dockButtons[i], m.BtnScale, m.Scale);

            if (HasSelection())
            {
                List<EditorButton> quickButtons = BuildQuickBarButtons(m, out Rectangle quickRect, out Rectangle labelRect, out bool inactiveMod);
                VanillaUiAssets.DrawVanillaPanel(spriteBatch, quickRect, PanelBlue * 0.96f, Color.White, fallbackScale: m.Scale);

                string selText = BuildQuickBarLabel(inactiveMod);
                DrawFittedCenteredLabel(spriteBatch, font, selText, labelRect, inactiveMod ? GoldAccent : TextLight, m.SubScale, m.SubScale * 0.72f);

                for (int i = 0; i < quickButtons.Count; i++)
                    DrawEditorButton(spriteBatch, atlas, font, whiteSrc, quickButtons[i], m.BtnScale, m.Scale);
            }
            else if (!_dockCollapsed)
            {
                const string hint = "Arraste os controles para mover. Toque em um controle para editar.";
                float hintY = _dockAtBottom ? dockRect.Y - m.Gap * 2 - 22f * m.SubScale : dockRect.Bottom + m.Gap;
                DrawFittedCenteredLabel(
                    spriteBatch,
                    font,
                    hint,
                    new Rectangle(full.X + 24, (int)MathF.Round(hintY), Math.Max(100, full.Width - 48), (int)MathF.Round(34f * m.SubScale)),
                    TextLight,
                    m.SubScale,
                    m.SubScale * 0.72f);
            }
        }

        // 5. Active modal with dark backdrop scrim.
        if (_activeModal != EditorModal.None)
        {
            spriteBatch.Draw(atlas, full, whiteSrc, Color.Black * 0.55f);

            switch (_activeModal)
            {
                case EditorModal.Catalog:
                    DrawCatalogModal(spriteBatch, atlas, font, whiteSrc, m);
                    break;
                case EditorModal.Inspector:
                    DrawInspectorModal(spriteBatch, atlas, font, whiteSrc, m);
                    break;
                case EditorModal.Profiles:
                    DrawProfilesModal(spriteBatch, atlas, font, whiteSrc, m);
                    break;
                case EditorModal.IconPicker:
                    DrawIconPickerModal(spriteBatch, atlas, font, whiteSrc, m);
                    break;
                case EditorModal.ResetConfirm:
                    DrawResetConfirmModal(spriteBatch, atlas, font, whiteSrc, m);
                    break;
                case EditorModal.Settings:
                    DrawSettingsModal(spriteBatch, atlas, font, whiteSrc, m);
                    break;
            }
        }

        // 6. Conflict / status banner.
        string? banner = hasConflict
            ? "Separe os controles destacados para salvar."
            : (!string.IsNullOrEmpty(_statusBanner) && Environment.TickCount64 < _statusBannerExpiresAtMs ? _statusBanner : null);
        if (!string.IsNullOrEmpty(banner))
        {
            float bannerY = _activeModal != EditorModal.None
                ? TouchEngineSystem.CurrentSafeArea.Y + TouchEngineSystem.CurrentSafeArea.Height - 54f * m.Scale
                : (_dockAtBottom ? dockRect.Y - 62f * m.Scale : dockRect.Bottom + 66f * m.Scale);
            MobileHudRenderer.DrawStatusLabel(
                spriteBatch,
                font,
                banner,
                new PointF(full.Center.X, bannerY),
                Math.Clamp(m.Scale * 1.15f, 0.85f, 1.6f),
                0.98f);
        }

        // 7. Inline top-centered IME input banner on top of everything.
        if (_textEditTarget != TextEditTarget.None)
            DrawTextEditBanner(spriteBatch, atlas, font, whiteSrc, m);
    }

    private static string BuildQuickBarLabel(bool inactiveMod)
    {
        CustomKeybindButtonSpec? spec = GetSelectedCustomSpec();
        if (spec != null)
        {
            string name = string.IsNullOrWhiteSpace(spec.Label) ? spec.KeybindName : spec.Label;
            return inactiveMod ? $"[Inativo] {name} • {spec.Scale:0.00}x" : $"{name} • {spec.Scale:0.00}x";
        }

        HudControlId id = Session.SelectedControl;
        if (id == HudControlId.CycleProfile || id == HudControlId.HotbarGroup)
            return GetLocalizedControlName(id);

        VanillaUiElementOverride? vov = GetVanillaOverride(id);
        float scale = vov?.Scale ?? (Session.WorkingCopy.GetOverride(id)?.Scale ?? 1.0f);
        return $"{GetLocalizedControlName(id)} • {scale:0.00}x";
    }

    private static void DrawVanillaUiPreviews(SpriteBatch sb, Texture2D atlas, DynamicSpriteFont font, Rectangle whiteSrc, EditorMetrics m)
    {
        ComputeEditorVanillaRects(out RectF minimapRectF, out RectF infoRectF);
        LayoutProfile profile = Session.WorkingCopy;

        if (profile.Minimap.Enabled)
        {
            var r = new Rectangle(
                (int)MathF.Round(minimapRectF.X),
                (int)MathF.Round(minimapRectF.Y),
                Math.Max(20, (int)MathF.Round(minimapRectF.Width)),
                Math.Max(20, (int)MathF.Round(minimapRectF.Height)));
            bool sel = Session.SelectedControl == HudControlId.VanillaMinimap;
            Color border = sel ? GoldAccent : new Color(0xD7, 0xB8, 0x58) * 0.90f;
            VanillaUiAssets.DrawVanillaPanel(sb, r, new Color(18, 28, 52) * 0.88f, border, fallbackScale: m.Scale);

            // Subtle crosshair grid lines inside the minimap preview.
            Color gridCol = BorderLight * 0.18f;
            sb.Draw(atlas, new Rectangle(r.Center.X, r.Y + 6, 1, Math.Max(1, r.Height - 12)), whiteSrc, gridCol);
            sb.Draw(atlas, new Rectangle(r.X + 6, r.Center.Y, Math.Max(1, r.Width - 12), 1), whiteSrc, gridCol);

            DrawFittedCenteredLabel(sb, font, $"Minimapa\n{profile.Minimap.Scale:0.00}x", r, sel ? GoldAccent : TextLight, m.SubScale, Math.Max(0.45f, m.SubScale * 0.65f));
        }

        if (profile.InfoAccs.Enabled)
        {
            var r = new Rectangle(
                (int)MathF.Round(infoRectF.X),
                (int)MathF.Round(infoRectF.Y),
                Math.Max(30, (int)MathF.Round(infoRectF.Width)),
                Math.Max(30, (int)MathF.Round(infoRectF.Height)));
            bool sel = Session.SelectedControl == HudControlId.VanillaInfoAccs;
            Color border = sel ? GoldAccent : BorderLight * 0.72f;
            VanillaUiAssets.DrawVanillaPanel(sb, r, new Color(16, 22, 38) * 0.72f, border, inner: true, fallbackScale: m.Scale);

            string[] lines =
            {
                "10:50 AM",
                "Nublado (7 mph)",
                "Lua Cheia",
                "Minerio proximo",
                "Inimigos: 0",
                "Superficie"
            };
            float lineScale = Math.Clamp(GetPreviewUiScale() * profile.InfoAccs.Scale * 0.85f, 0.45f, 2.0f);
            float lineH = Math.Max(10f, r.Height / (lines.Length + 0.5f));
            for (int i = 0; i < lines.Length; i++)
            {
                var lineRect = new Rectangle(r.X + 8, (int)MathF.Round(r.Y + 4 + i * lineH), Math.Max(16, r.Width - 16), Math.Max(10, (int)MathF.Round(lineH)));
                DrawFittedLeftLabel(sb, font, lines[i], lineRect, sel ? GoldAccent : TextLight * 0.92f, lineScale, Math.Max(0.4f, lineScale * 0.65f));
            }
        }
    }

    private static void DrawStaticBackdrop(SpriteBatch sb, Texture2D atlas, Rectangle whiteSrc, Rectangle full)
    {
        if (_previewBackdropAsset is { IsLoaded: true, Value: { Width: > 0, Height: > 0 } bg })
        {
            float srcAspect = (float)bg.Width / bg.Height;
            float dstAspect = (float)full.Width / Math.Max(1, full.Height);
            Rectangle src;
            if (srcAspect > dstAspect)
            {
                int cropW = Math.Max(1, (int)MathF.Round(bg.Height * dstAspect));
                src = new Rectangle((bg.Width - cropW) / 2, 0, cropW, bg.Height);
            }
            else
            {
                int cropH = Math.Max(1, (int)MathF.Round(bg.Width / dstAspect));
                src = new Rectangle(0, (bg.Height - cropH) / 2, bg.Width, cropH);
            }
            sb.Draw(bg, full, src, Color.White);
            return;
        }

        // Opaque procedural Terraria-inspired daylight sky + forest cabin + dark underground.
        int w = full.Width;
        int h = full.Height;
        int horizonY = (int)MathF.Round(h * 0.56f);
        int groundBottomY = (int)MathF.Round(h * 0.60f);

        // Sky gradient (#4C8FE6 -> #68AAF2 -> #8EC7FB -> #B5E0FF)
        Color skyTop = new(0x4C, 0x8F, 0xE6);
        Color skyMid1 = new(0x68, 0xAA, 0xF2);
        Color skyMid2 = new(0x8E, 0xC7, 0xFB);
        Color skyLow = new(0xB5, 0xE0, 0xFF);
        const int skyBands = 16;
        for (int i = 0; i < skyBands; i++)
        {
            float t = i / (float)(skyBands - 1);
            Color c = t < 0.33f
                ? Color.Lerp(skyTop, skyMid1, t / 0.33f)
                : (t < 0.66f ? Color.Lerp(skyMid1, skyMid2, (t - 0.33f) / 0.33f) : Color.Lerp(skyMid2, skyLow, (t - 0.66f) / 0.34f));
            int by0 = (int)MathF.Round(horizonY * (i / (float)skyBands));
            int by1 = (int)MathF.Round(horizonY * ((i + 1) / (float)skyBands));
            sb.Draw(atlas, new Rectangle(full.X, by0, w, Math.Max(1, by1 - by0)), whiteSrc, c);
        }

        // Stepped clouds
        DrawCloud(sb, atlas, whiteSrc, (int)(w * 0.14f), (int)(h * 0.16f), (int)(w * 0.09f), (int)(h * 0.05f));
        DrawCloud(sb, atlas, whiteSrc, (int)(w * 0.42f), (int)(h * 0.11f), (int)(w * 0.11f), (int)(h * 0.055f));
        DrawCloud(sb, atlas, whiteSrc, (int)(w * 0.72f), (int)(h * 0.19f), (int)(w * 0.10f), (int)(h * 0.05f));
        DrawCloud(sb, atlas, whiteSrc, (int)(w * 0.88f), (int)(h * 0.12f), (int)(w * 0.08f), (int)(h * 0.045f));

        // Distant mountains
        Color mtnFar = new(0x5D, 0x86, 0xBA);
        Color mtnNear = new(0x4A, 0x6F, 0xA0);
        DrawMountain(sb, atlas, whiteSrc, (int)(w * 0.10f), horizonY, (int)(w * 0.28f), (int)(h * 0.24f), mtnFar);
        DrawMountain(sb, atlas, whiteSrc, (int)(w * 0.36f), horizonY, (int)(w * 0.32f), (int)(h * 0.28f), mtnFar);
        DrawMountain(sb, atlas, whiteSrc, (int)(w * 0.76f), horizonY, (int)(w * 0.34f), (int)(h * 0.26f), mtnFar);
        DrawMountain(sb, atlas, whiteSrc, (int)(w * 0.22f), horizonY, (int)(w * 0.26f), (int)(h * 0.18f), mtnNear);
        DrawMountain(sb, atlas, whiteSrc, (int)(w * 0.64f), horizonY, (int)(w * 0.30f), (int)(h * 0.19f), mtnNear);
        DrawMountain(sb, atlas, whiteSrc, (int)(w * 0.90f), horizonY, (int)(w * 0.24f), (int)(h * 0.17f), mtnNear);

        // Pixel pine trees flanking the horizon
        float[] treeXs = { 0.05f, 0.11f, 0.19f, 0.27f, 0.34f, 0.44f, 0.72f, 0.80f, 0.87f, 0.94f };
        float[] treeHs = { 0.24f, 0.30f, 0.22f, 0.28f, 0.20f, 0.25f, 0.23f, 0.31f, 0.26f, 0.22f };
        for (int i = 0; i < treeXs.Length; i++)
            DrawPineTree(sb, atlas, whiteSrc, (int)(w * treeXs[i]), horizonY, (int)(h * treeHs[i]));

        // Cozy Terraria-style cabin around 58% X
        int cabW = Math.Max(120, (int)MathF.Round(w * 0.11f));
        int cabH = Math.Max(80, (int)MathF.Round(h * 0.135f));
        int cabX = (int)MathF.Round(w * 0.58f) - cabW / 2;
        int cabY = horizonY - cabH;
        // Chimney
        sb.Draw(atlas, new Rectangle(cabX + (int)(cabW * 0.72f), cabY - (int)(cabH * 0.38f), Math.Max(14, cabW / 8), (int)(cabH * 0.40f)), whiteSrc, new Color(0x6D, 0x6D, 0x76));
        // Walls
        sb.Draw(atlas, new Rectangle(cabX, cabY, cabW, cabH), whiteSrc, new Color(0x8C, 0x58, 0x32));
        sb.Draw(atlas, new Rectangle(cabX + 6, cabY + 6, cabW - 12, cabH - 12), whiteSrc, new Color(0x70, 0x44, 0x24));
        // Pitched brick roof
        int roofH = Math.Max(22, (int)(cabH * 0.34f));
        for (int r = 0; r < 4; r++)
        {
            int inset = r * (cabW / 12);
            int sliceY = cabY - (r + 1) * (roofH / 4);
            Color rc = (r & 1) == 0 ? new Color(0xA6, 0x3E, 0x2E) : new Color(0x7E, 0x2C, 0x20);
            sb.Draw(atlas, new Rectangle(cabX - 10 + inset, sliceY, cabW + 20 - inset * 2, Math.Max(4, roofH / 4 + 1)), whiteSrc, rc);
        }
        // Door & glowing window
        int doorW = Math.Max(16, cabW / 6);
        int doorH = Math.Max(34, (int)(cabH * 0.50f));
        sb.Draw(atlas, new Rectangle(cabX + cabW / 5, horizonY - doorH, doorW, doorH), whiteSrc, new Color(0x4E, 0x2E, 0x18));
        int winSize = Math.Max(22, cabW / 4);
        var winRect = new Rectangle(cabX + (int)(cabW * 0.56f), cabY + (int)(cabH * 0.28f), winSize, winSize);
        sb.Draw(atlas, winRect, whiteSrc, new Color(0x4E, 0x2E, 0x18));
        sb.Draw(atlas, new Rectangle(winRect.X + 4, winRect.Y + 4, winRect.Width - 8, winRect.Height - 8), whiteSrc, new Color(0xFF, 0xE0, 0x82));

        // Grass/dirt horizon strip (56..60%)
        int grassH = Math.Max(6, (int)(h * 0.011f));
        int shadowH = Math.Max(4, (int)(h * 0.007f));
        int dirtTopH = Math.Max(10, (groundBottomY - horizonY) - grassH - shadowH);
        sb.Draw(atlas, new Rectangle(full.X, horizonY, w, grassH), whiteSrc, new Color(0x48, 0xB8, 0x48));
        sb.Draw(atlas, new Rectangle(full.X, horizonY + grassH, w, shadowH), whiteSrc, new Color(0x2F, 0x82, 0x32));
        sb.Draw(atlas, new Rectangle(full.X, horizonY + grassH + shadowH, w, dirtTopH), whiteSrc, new Color(0x7A, 0x4E, 0x2D));
        sb.Draw(atlas, new Rectangle(full.X, groundBottomY - Math.Max(4, h / 120), w, Math.Max(4, h / 120)), whiteSrc, new Color(0x3E, 0x24, 0x14));

        // Dark underground (60..100%)
        Color ugTop = new(0x17, 0x0F, 0x0A);
        Color ugBot = new(0x0A, 0x07, 0x05);
        int ugH = Math.Max(1, h - groundBottomY);
        const int ugBands = 10;
        for (int i = 0; i < ugBands; i++)
        {
            float t = i / (float)(ugBands - 1);
            int by0 = groundBottomY + (int)MathF.Round(ugH * (i / (float)ugBands));
            int by1 = groundBottomY + (int)MathF.Round(ugH * ((i + 1) / (float)ugBands));
            sb.Draw(atlas, new Rectangle(full.X, by0, w, Math.Max(1, by1 - by0)), whiteSrc, Color.Lerp(ugTop, ugBot, t));
        }
    }

    private static void DrawCloud(SpriteBatch sb, Texture2D atlas, Rectangle whiteSrc, int cx, int cy, int cw, int ch)
    {
        Color under = new(0xD8, 0xEC, 0xFF);
        sb.Draw(atlas, new Rectangle(cx - cw / 2, cy, cw, ch), whiteSrc, under);
        sb.Draw(atlas, new Rectangle(cx - (int)(cw * 0.34f), cy - ch / 2, (int)(cw * 0.68f), ch), whiteSrc, Color.White * 0.96f);
        sb.Draw(atlas, new Rectangle(cx - cw / 2, cy - ch / 6, cw, (int)(ch * 0.72f)), whiteSrc, Color.White * 0.96f);
    }

    private static void DrawMountain(SpriteBatch sb, Texture2D atlas, Rectangle whiteSrc, int cx, int baseY, int width, int height, Color color)
    {
        const int steps = 8;
        for (int i = 0; i < steps; i++)
        {
            float frac = 1f - (i / (float)steps);
            int sw = Math.Max(8, (int)MathF.Round(width * frac));
            int sy = baseY - (int)MathF.Round(height * ((i + 1) / (float)steps));
            int sh = Math.Max(4, baseY - sy);
            sb.Draw(atlas, new Rectangle(cx - sw / 2, sy, sw, sh), whiteSrc, color);
        }
    }

    private static void DrawPineTree(SpriteBatch sb, Texture2D atlas, Rectangle whiteSrc, int cx, int baseY, int height)
    {
        int trunkW = Math.Max(6, height / 14);
        int trunkH = Math.Max(16, (int)(height * 0.30f));
        sb.Draw(atlas, new Rectangle(cx - trunkW / 2, baseY - trunkH, trunkW, trunkH), whiteSrc, new Color(0x6B, 0x49, 0x2D));

        int canopyBottom = baseY - trunkH / 2;
        Color[] greens = { new(0x2D, 0x7D, 0x32), new(0x3F, 0x9E, 0x44), new(0x2D, 0x7D, 0x32), new(0x4B, 0xAD, 0x4F) };
        int tiers = 4;
        int tierH = Math.Max(12, (int)(height * 0.22f));
        for (int t = 0; t < tiers; t++)
        {
            int tw = Math.Max(14, (int)(height * (0.42f - t * 0.08f)));
            int ty = canopyBottom - (t + 1) * (int)(tierH * 0.78f);
            sb.Draw(atlas, new Rectangle(cx - tw / 2, ty, tw, tierH), whiteSrc, greens[t]);
        }
    }

    private static void DrawCatalogModal(SpriteBatch sb, Texture2D atlas, DynamicSpriteFont font, Rectangle whiteSrc, EditorMetrics m)
    {
        List<EditorButton> btns = BuildCatalogModalButtons(m, out Rectangle modal, out string title, out string? emptyMsg);
        VanillaUiAssets.DrawVanillaPanel(sb, modal, PanelBlue * 0.98f, Color.White, fallbackScale: m.Scale);

        int closeW = Math.Max(58, (int)MathF.Round(78f * m.Scale));
        var titleRect = new Rectangle(modal.X + m.Pad, modal.Y + m.Pad, modal.Width - m.Pad * 3 - closeW, m.BtnH);
        DrawFittedLeftLabel(sb, font, title, titleRect, GoldAccent, m.TitleScale, m.TitleScale * 0.75f);

        for (int i = 0; i < btns.Count; i++)
            DrawEditorButton(sb, atlas, font, whiteSrc, btns[i], m.BtnScale, m.Scale);

        if (!string.IsNullOrEmpty(emptyMsg))
        {
            DrawFittedCenteredLabel(sb, font, emptyMsg,
                new Rectangle(modal.X + m.Pad, modal.Center.Y - 24, modal.Width - m.Pad * 2, 60),
                BorderLight, m.SubScale, m.SubScale * 0.75f);
        }
    }

    private static void DrawInspectorModal(SpriteBatch sb, Texture2D atlas, DynamicSpriteFont font, Rectangle whiteSrc, EditorMetrics m)
    {
        List<EditorButton> btns = BuildInspectorModalButtons(m, out Rectangle modal, out string title, out string? subtitle);
        VanillaUiAssets.DrawVanillaPanel(sb, modal, PanelBlue * 0.98f, Color.White, fallbackScale: m.Scale);

        int closeW = Math.Max(58, (int)MathF.Round(78f * m.Scale));
        var titleRect = new Rectangle(modal.X + m.Pad, modal.Y + m.Pad, modal.Width - m.Pad * 3 - closeW, m.BtnH);
        DrawFittedLeftLabel(sb, font, title, titleRect, GoldAccent, m.TitleScale, m.TitleScale * 0.75f);

        if (!string.IsNullOrEmpty(subtitle))
        {
            var subRect = new Rectangle(modal.X + m.Pad, modal.Bottom - m.Pad - 40, modal.Width - m.Pad * 2, 36);
            DrawFittedCenteredLabel(sb, font, subtitle, subRect,
                subtitle.StartsWith("Mod inativo", StringComparison.Ordinal) ? GoldAccent : BorderLight,
                m.SubScale, m.SubScale * 0.75f);
        }

        List<SliderRect> sliders = BuildInspectorSliders(m);
        for (int i = 0; i < sliders.Count; i++)
            DrawLargeSlider(sb, atlas, font, whiteSrc, sliders[i], m);

        for (int i = 0; i < btns.Count; i++)
            DrawEditorButton(sb, atlas, font, whiteSrc, btns[i], m.BtnScale, m.Scale);
    }

    private static void DrawProfilesModal(SpriteBatch sb, Texture2D atlas, DynamicSpriteFont font, Rectangle whiteSrc, EditorMetrics m)
    {
        List<EditorButton> btns = BuildProfilesModalButtons(m, out Rectangle modal);
        VanillaUiAssets.DrawVanillaPanel(sb, modal, PanelBlue * 0.98f, Color.White, fallbackScale: m.Scale);

        int closeW = Math.Max(58, (int)MathF.Round(78f * m.Scale));
        var titleRect = new Rectangle(modal.X + m.Pad, modal.Y + m.Pad, modal.Width - m.Pad * 3 - closeW, m.BtnH);
        DrawFittedLeftLabel(sb, font, "Perfis de Controle", titleRect, GoldAccent, m.TitleScale, m.TitleScale * 0.75f);

        for (int i = 0; i < btns.Count; i++)
            DrawEditorButton(sb, atlas, font, whiteSrc, btns[i], m.BtnScale, m.Scale);
    }

    private static void DrawResetConfirmModal(SpriteBatch sb, Texture2D atlas, DynamicSpriteFont font, Rectangle whiteSrc, EditorMetrics m)
    {
        List<EditorButton> btns = BuildResetConfirmButtons(m, out Rectangle modal);
        VanillaUiAssets.DrawVanillaPanel(sb, modal, PanelBlue * 0.98f, Color.White, fallbackScale: m.Scale);

        var msgRect = new Rectangle(modal.X + m.Pad, modal.Y + m.Pad, modal.Width - m.Pad * 2, modal.Height - m.Pad * 3 - (int)MathF.Round(Math.Clamp(76f * m.Scale, 56f, 92f)));
        DrawFittedCenteredLabel(sb, font, "Restaurar os controles deste perfil?", msgRect, TextLight, m.TitleScale, m.TitleScale * 0.72f);

        for (int i = 0; i < btns.Count; i++)
            DrawEditorButton(sb, atlas, font, whiteSrc, btns[i], m.BtnScale, m.Scale);
    }

    private static void DrawTextEditBanner(SpriteBatch sb, Texture2D atlas, DynamicSpriteFont font, Rectangle whiteSrc, EditorMetrics m)
    {
        List<EditorButton> btns = BuildTextEditBannerButtons(m, out Rectangle banner, out Rectangle inputRect, out string fieldTitle);
        VanillaUiAssets.DrawVanillaPanel(sb, banner, PanelBlue * 0.99f, GoldAccent, fallbackScale: m.Scale);

        var titleRect = new Rectangle(banner.X + m.Pad, banner.Y + m.Pad, banner.Width - m.Pad * 2, Math.Max(28, banner.Height - m.Pad * 3 - m.BtnH));
        DrawFittedLeftLabel(sb, font, fieldTitle, titleRect, GoldAccent, m.SubScale, m.SubScale * 0.75f);

        VanillaUiAssets.DrawVanillaPanel(sb, inputRect, new Color(22, 30, 56) * 0.98f, BorderLight, inner: true, fallbackScale: m.Scale);
        string display = string.IsNullOrEmpty(_textEditBuffer) ? "_" : _textEditBuffer + "_";
        DrawFittedLeftLabel(sb, font, display, new Rectangle(inputRect.X + 14, inputRect.Y, Math.Max(20, inputRect.Width - 28), inputRect.Height), TextLight, m.BtnScale, m.BtnScale * 0.72f);

        for (int i = 0; i < btns.Count; i++)
            DrawEditorButton(sb, atlas, font, whiteSrc, btns[i], m.BtnScale, m.Scale);
    }

    private static void DrawGridAndGuides(SpriteBatch sb, Texture2D atlas, Rectangle whiteSrc, AppliedHudLayout preview)
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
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

        if (_dragMovedBeyondSlop && Session.ActiveDragFingerId.HasValue)
        {
            PointF? selCenter = TryGetSelectedCenter(preview);
            if (selCenter.HasValue)
            {
                snapX = MathF.Abs(selCenter.Value.X - cx) <= step;
                snapY = MathF.Abs(selCenter.Value.Y - cy) <= step;
            }
        }

        sb.Draw(atlas, new Rectangle(cx, (int)safe.Y, snapX ? 3 : 1, (int)safe.Height), whiteSrc, snapX ? GoldAccent * 0.90f : BorderLight * 0.30f);
        sb.Draw(atlas, new Rectangle((int)safe.X, cy, (int)safe.Width, snapY ? 3 : 1), whiteSrc, snapY ? GoldAccent * 0.90f : BorderLight * 0.30f);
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

        if (IsVanillaControl(Session.SelectedControl))
        {
            ComputeEditorVanillaRects(out RectF mmRect, out RectF infoRect);
            return Session.SelectedControl == HudControlId.VanillaMinimap ? mmRect.Center : infoRect.Center;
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

    private static void DrawLargeSlider(
        SpriteBatch sb,
        Texture2D atlas,
        DynamicSpriteFont font,
        Rectangle whiteSrc,
        SliderRect slider,
        EditorMetrics m)
    {
        int labelH = Math.Max(18, (int)MathF.Round(28f * m.Scale));
        int labelY = slider.Track.Y - labelH - Math.Max(2, (int)MathF.Round(6f * m.Scale));
        DrawFittedLeftLabel(sb, font, slider.Label, new Rectangle(slider.Track.X, labelY, Math.Max(40, slider.Track.Width), labelH), TextLight, m.SubScale, Math.Max(0.45f, m.SubScale * 0.65f));

        VanillaUiAssets.DrawVanillaPanel(sb, slider.Track, new Color(20, 26, 48) * 0.96f, BorderLight * 0.7f, inner: true, fallbackScale: m.Scale);
        float t = Math.Clamp((slider.Value - slider.Min) / Math.Max(0.0001f, slider.Max - slider.Min), 0f, 1f);
        int innerPad = 4;
        int fillW = Math.Max(4, (int)MathF.Round((slider.Track.Width - innerPad * 2) * t));
        sb.Draw(atlas, new Rectangle(slider.Track.X + innerPad, slider.Track.Y + innerPad, fillW, Math.Max(4, slider.Track.Height - innerPad * 2)), whiteSrc, GoldAccent * 0.95f);

        int knobW = Math.Max(22, (int)MathF.Round(32f * m.Scale));
        int knobH = Math.Max(38, (int)MathF.Round(54f * m.Scale));
        int knobX = Math.Clamp(slider.Track.X + innerPad + fillW - knobW / 2, slider.Track.X - 4, slider.Track.Right - knobW + 4);
        int knobY = slider.Track.Center.Y - knobH / 2;
        VanillaUiAssets.DrawVanillaPanel(sb, new Rectangle(knobX, knobY, knobW, knobH), TextLight, BtnBlue, inner: true, fallbackScale: m.Scale);
    }

    private static void DrawEditorButton(
        SpriteBatch sb,
        Texture2D atlas,
        DynamicSpriteFont font,
        Rectangle whiteSrc,
        EditorButton btn,
        float baseTextScale,
        float s)
    {
        Color bg = btn.Tone switch
        {
            ButtonTone.Active => BtnHighlight,
            ButtonTone.Confirm => BtnSaveGreen,
            ButtonTone.Destructive => BtnDangerRed,
            _ => BtnBlue
        };

        Color border = btn.Selected ? GoldAccent : Color.White * 0.92f;
        VanillaUiAssets.DrawVanillaPanel(sb, btn.Rect, bg * 0.98f, border, fallbackScale: s);

        if (btn.Selected)
        {
            const int b = 3;
            sb.Draw(atlas, new Rectangle(btn.Rect.X, btn.Rect.Y, btn.Rect.Width, b), whiteSrc, GoldAccent);
            sb.Draw(atlas, new Rectangle(btn.Rect.X, btn.Rect.Bottom - b, btn.Rect.Width, b), whiteSrc, GoldAccent);
            sb.Draw(atlas, new Rectangle(btn.Rect.X, btn.Rect.Y, b, btn.Rect.Height), whiteSrc, GoldAccent);
            sb.Draw(atlas, new Rectangle(btn.Rect.Right - b, btn.Rect.Y, b, btn.Rect.Height), whiteSrc, GoldAccent);
        }

        if (string.IsNullOrEmpty(btn.Label))
            return;

        DrawFittedCenteredLabel(sb, font, btn.Label, btn.Rect, TextLight, baseTextScale, baseTextScale * 0.72f);
    }

    private static void DrawFittedCenteredLabel(
        SpriteBatch sb,
        DynamicSpriteFont font,
        string text,
        Rectangle rect,
        Color color,
        float maxScale,
        float minScale)
    {
        if (string.IsNullOrEmpty(text))
            return;

        string display = FitTextWithScale(font, text, Math.Max(16f, rect.Width - 18f), maxScale, minScale, out float usedScale, out Vector2 measured, Math.Max(12f, rect.Height - 6f));
        float tx = rect.X + (rect.Width - measured.X) * 0.5f;
        float ty = rect.Y + (rect.Height - measured.Y) * 0.5f;
        HudAtlas.DrawLabel(sb, font, display, new Vector2(tx, ty), color, usedScale, outline: true);
    }

    private static void DrawFittedLeftLabel(
        SpriteBatch sb,
        DynamicSpriteFont font,
        string text,
        Rectangle rect,
        Color color,
        float maxScale,
        float minScale)
    {
        if (string.IsNullOrEmpty(text))
            return;

        string display = FitTextWithScale(font, text, Math.Max(16f, rect.Width - 12f), maxScale, minScale, out float usedScale, out Vector2 measured, Math.Max(12f, rect.Height - 6f));
        float ty = rect.Y + (rect.Height - measured.Y) * 0.5f;
        HudAtlas.DrawLabel(sb, font, display, new Vector2(rect.X + 6f, ty), color, usedScale, outline: true);
    }

    private static string FitTextWithScale(
        DynamicSpriteFont font,
        string text,
        float maxWidth,
        float maxScale,
        float minScale,
        out float usedScale,
        out Vector2 measured,
        float maxHeight = float.PositiveInfinity)
    {
        Vector2 raw = font.MeasureString(text);
        float effMaxScale = maxScale;
        if (float.IsFinite(maxHeight) && maxHeight > 4f && raw.Y * effMaxScale > maxHeight)
            effMaxScale = Math.Clamp(maxHeight / MathF.Max(1f, raw.Y), MathF.Min(minScale, 0.35f), effMaxScale);

        if (raw.X * effMaxScale <= maxWidth)
        {
            usedScale = effMaxScale;
            measured = raw * usedScale;
            return text;
        }

        if (raw.X * minScale <= maxWidth)
        {
            usedScale = Math.Clamp(maxWidth / Math.Max(1f, raw.X), minScale, effMaxScale);
            measured = raw * usedScale;
            return text;
        }

        usedScale = MathF.Min(minScale, effMaxScale);
        string display = text;
        while (display.Length > 1 && font.MeasureString(display + "…").X * usedScale > maxWidth)
            display = display.Substring(0, display.Length - 1);
        display += "…";
        measured = font.MeasureString(display) * usedScale;
        return display;
    }

    private static Rectangle GetIconPickerRect(EditorMetrics m) =>
        CenteredModalRect(1560f * m.Scale, 860f * m.Scale, 580f, 500f);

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
        EditorMetrics m,
        out Rectangle modal,
        out List<EditorButton> buttons,
        out List<(IconEntry Entry, Rectangle Cell)> gridCells)
    {
        modal = GetIconPickerRect(m);
        buttons = new List<EditorButton>();
        gridCells = new List<(IconEntry, Rectangle)>();

        int innerW = modal.Width - m.Pad * 2;
        int x = modal.X + m.Pad;
        int y = modal.Y + m.Pad;

        int closeW = Math.Max(58, (int)MathF.Round(78f * m.Scale));
        int tabW = (innerW - closeW - m.Gap * 4) / 4;
        buttons.Add(new EditorButton("Do Mod", new Rectangle(x, y, tabW, m.BtnH), () => { _iconPickerTab = IconPickerTab.FromMod; _iconPickerPage = 0; },
            Tone: _iconPickerTab == IconPickerTab.FromMod ? ButtonTone.Active : ButtonTone.Default));
        buttons.Add(new EditorButton("Glifos", new Rectangle(x + tabW + m.Gap, y, tabW, m.BtnH), () => { _iconPickerTab = IconPickerTab.AtlasGlyphs; _iconPickerPage = 0; },
            Tone: _iconPickerTab == IconPickerTab.AtlasGlyphs ? ButtonTone.Active : ButtonTone.Default));
        buttons.Add(new EditorButton("Vanilla", new Rectangle(x + (tabW + m.Gap) * 2, y, tabW, m.BtnH), () => { _iconPickerTab = IconPickerTab.VanillaGame; _iconPickerPage = 0; },
            Tone: _iconPickerTab == IconPickerTab.VanillaGame ? ButtonTone.Active : ButtonTone.Default));
        buttons.Add(new EditorButton("Sigla + Cor", new Rectangle(x + (tabW + m.Gap) * 3, y, tabW, m.BtnH), () => { _iconPickerTab = IconPickerTab.InitialsColor; },
            Tone: _iconPickerTab == IconPickerTab.InitialsColor ? ButtonTone.Active : ButtonTone.Default));
        buttons.Add(new EditorButton("✕", new Rectangle(modal.Right - m.Pad - closeW, y, closeW, m.BtnH), CloseIconPickerToInspector, Tone: ButtonTone.Destructive));
        y += m.BtnH + m.Gap;

        if (_iconPickerTab == IconPickerTab.InitialsColor)
        {
            int clearW = Math.Max(120, (int)MathF.Round(176f * m.Scale));
            string initDisplay = _textEditTarget == TextEditTarget.CustomInitials
                ? _textEditBuffer + "_"
                : (spec.Initials == null ? $"Auto ({CustomButtonVisuals.ResolveInitials(null, spec.Label, spec.KeybindName)})" : (spec.Initials.Length == 0 ? "(Vazia)" : spec.Initials));

            buttons.Add(new EditorButton($"Sigla: {initDisplay}", new Rectangle(x, y, innerW - clearW - m.Gap, m.BtnH), () =>
            {
                spec.IconKey = "none";
                spec.VanillaIconId = 0;
                BeginTextEdit(TextEditTarget.CustomInitials, "editor:custom_initials", spec.Initials ?? string.Empty);
            }, Tone: _textEditTarget == TextEditTarget.CustomInitials ? ButtonTone.Active : ButtonTone.Default));

            buttons.Add(new EditorButton("Auto", new Rectangle(modal.Right - m.Pad - clearW, y, clearW, m.BtnH), () =>
            {
                spec.IconKey = "none";
                spec.VanillaIconId = 0;
                spec.Initials = null;
                EndTextEdit(commit: false);
            }));
            y += m.BtnH + m.Gap;

            const int cols = 6;
            int swW = (innerW - m.Gap * (cols - 1)) / cols;
            int swH = (int)MathF.Round(Math.Clamp(96f * m.Scale, 58f, 110f));
            for (int i = 0; i < CustomButtonVisuals.Palette12Hex.Length; i++)
            {
                int col = i % cols;
                int row = i / cols;
                string hex = CustomButtonVisuals.Palette12Hex[i];
                var swRect = new Rectangle(x + col * (swW + m.Gap), y + row * (swH + m.Gap), col == cols - 1 ? innerW - (swW + m.Gap) * (cols - 1) : swW, swH);
                buttons.Add(new EditorButton(string.Empty, swRect, () =>
                {
                    spec.IconKey = "none";
                    spec.VanillaIconId = 0;
                    spec.ColorHex = hex;
                }, Selected: string.Equals(spec.ColorHex, hex, StringComparison.OrdinalIgnoreCase)));
            }
            return;
        }

        string searchLabel = _textEditTarget == TextEditTarget.IconSearch
            ? _textEditBuffer + "_"
            : (string.IsNullOrEmpty(_iconSearchText) ? "Buscar ícone..." : _iconSearchText);
        buttons.Add(new EditorButton(searchLabel, new Rectangle(x, y, innerW, m.BtnH),
            () => BeginTextEdit(TextEditTarget.IconSearch, "editor:icon_search", _iconSearchText),
            Tone: _textEditTarget == TextEditTarget.IconSearch ? ButtonTone.Active : ButtonTone.Default));
        y += m.BtnH + m.Gap;

        // Large 6x3 lazy icon grid
        const int gridCols = 6;
        const int gridRows = 3;
        const int pageSize = gridCols * gridRows;
        int footerY = modal.Bottom - m.Pad - m.BtnH;
        int gridH = Math.Max(120, footerY - m.Gap - y);
        int cellW = Math.Max(56, (innerW - m.Gap * (gridCols - 1)) / gridCols);
        int cellH = Math.Max(56, (gridH - m.Gap * (gridRows - 1)) / gridRows);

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
            int cw = col == gridCols - 1 ? innerW - (cellW + m.Gap) * (gridCols - 1) : cellW;
            var cell = new Rectangle(x + col * (cellW + m.Gap), y + row * (cellH + m.Gap), cw, cellH);
            gridCells.Add((entries[i], cell));
        }

        if (totalPages > 1)
        {
            int sideW = (int)MathF.Round((innerW - m.Gap * 2) * 0.36f);
            int midW = innerW - sideW * 2 - m.Gap * 2;
            int curPage = _iconPickerPage;
            buttons.Add(new EditorButton("◀ Anterior", new Rectangle(x, footerY, sideW, m.BtnH), () => _iconPickerPage = (curPage - 1 + totalPages) % totalPages));
            buttons.Add(new EditorButton($"{_iconPickerPage + 1} / {totalPages}", new Rectangle(x + sideW + m.Gap, footerY, midW, m.BtnH), () => { }, Tone: ButtonTone.Active));
            buttons.Add(new EditorButton("Próxima ▶", new Rectangle(x + sideW + midW + m.Gap * 2, footerY, sideW, m.BtnH), () => _iconPickerPage = (curPage + 1) % totalPages));
        }
        else
        {
            buttons.Add(new EditorButton("Usar Sigla + Cor", new Rectangle(x, footerY, innerW, m.BtnH), () => _iconPickerTab = IconPickerTab.InitialsColor, Tone: ButtonTone.Active));
        }
    }

    private static void TryHandleIconPickerDown(PointF pos, EditorMetrics m)
    {
        CustomKeybindButtonSpec? spec = GetSelectedCustomSpec();
        if (spec == null)
        {
            CloseIconPickerToInspector();
            return;
        }

        BuildIconPickerChrome(spec, m, out Rectangle modal, out List<EditorButton> buttons, out List<(IconEntry Entry, Rectangle Cell)> cells);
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
            CloseIconPickerToInspector();
            ShowEditorStatus("Ícone aplicado!");
            return;
        }

        if (!modal.Contains((int)pos.X, (int)pos.Y))
            CloseIconPickerToInspector();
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

    private static void DrawIconPickerModal(SpriteBatch sb, Texture2D atlas, DynamicSpriteFont font, Rectangle whiteSrc, EditorMetrics m)
    {
        CustomKeybindButtonSpec? spec = GetSelectedCustomSpec();
        if (spec == null)
        {
            CloseIconPickerToInspector();
            return;
        }

        BuildIconPickerChrome(spec, m, out Rectangle modal, out List<EditorButton> buttons, out List<(IconEntry Entry, Rectangle Cell)> cells);
        VanillaUiAssets.DrawVanillaPanel(sb, modal, PanelBlue * 0.98f, Color.White, fallbackScale: m.Scale);

        for (int i = 0; i < buttons.Count; i++)
            DrawEditorButton(sb, atlas, font, whiteSrc, buttons[i], m.BtnScale, m.Scale);

        if (_iconPickerTab == IconPickerTab.InitialsColor)
        {
            int innerW = modal.Width - m.Pad * 2;
            int swW = (innerW - m.Gap * 5) / 6;
            int swH = (int)MathF.Round(Math.Clamp(96f * m.Scale, 58f, 110f));
            int sx = modal.X + m.Pad;
            int sy = modal.Y + m.Pad + (m.BtnH + m.Gap) * 2;
            int inset = Math.Max(6, (int)MathF.Round(8f * m.Scale));

            for (int i = 0; i < CustomButtonVisuals.Palette12Hex.Length; i++)
            {
                int col = i % 6;
                int row = i / 6;
                int cw = col == 5 ? innerW - (swW + m.Gap) * 5 : swW;
                string hex = CustomButtonVisuals.Palette12Hex[i];
                var r = new Rectangle(sx + col * (swW + m.Gap) + inset, sy + row * (swH + m.Gap) + inset, Math.Max(8, cw - inset * 2), Math.Max(8, swH - inset * 2));
                Color swatch = BorderLight;
                if (LayoutProfileStore.TryParseHexColor(hex, out byte cr, out byte cg, out byte cb))
                    swatch = new Color(cr, cg, cb);
                sb.Draw(atlas, r, whiteSrc, swatch);
            }

            int swatchBottom = sy + swH * 2 + m.Gap;
            int remH = Math.Max(60, modal.Bottom - m.Pad - swatchBottom);
            int prevSize = (int)MathF.Round(Math.Clamp(126f * m.Scale, 78f, Math.Min(140f, remH - 12f)));
            var prevRect = new Rectangle(modal.Center.X - prevSize / 2, swatchBottom + (remH - prevSize) / 2, prevSize, prevSize);
            Color fill = BorderLight;
            if (LayoutProfileStore.TryParseHexColor(spec.ColorHex, out byte br, out byte bg, out byte bb))
                fill = new Color(br, bg, bb);
            sb.Draw(atlas, prevRect, whiteSrc, fill);
            VanillaUiAssets.DrawVanillaPanel(sb, prevRect, Color.Transparent, GoldAccent, fallbackScale: m.Scale);

            string initials = CustomButtonVisuals.ResolveInitials(spec.Initials, spec.Label, spec.KeybindName);
            if (!string.IsNullOrEmpty(initials))
            {
                string fgHex = CustomButtonVisuals.PickContrastForegroundHex(spec.ColorHex);
                Color fg = TextLight;
                if (LayoutProfileStore.TryParseHexColor(fgHex, out byte fr, out byte fgg, out byte fb))
                    fg = new Color(fr, fgg, fb);
                Vector2 sz = font.MeasureString(initials) * (m.TitleScale * 1.15f);
                HudAtlas.DrawLabel(sb, font, initials, new Vector2(prevRect.X + (prevRect.Width - sz.X) * 0.5f, prevRect.Y + (prevRect.Height - sz.Y) * 0.5f), fg, m.TitleScale * 1.15f, outline: false);
            }
            return;
        }

        for (int i = 0; i < cells.Count; i++)
        {
            var (entry, cell) = cells[i];
            bool selected = string.Equals(spec.IconKey, entry.Key, StringComparison.Ordinal);
            VanillaUiAssets.DrawVanillaPanel(sb, cell, (selected ? BtnHighlight : BtnBlue) * 0.96f, selected ? GoldAccent : BorderLight * 0.85f, inner: true, fallbackScale: m.Scale);

            Texture2D? tex = ResolvePickerEntryTexture(entry, out Rectangle srcRect);
            if (tex != null && srcRect.Width > 0 && srcRect.Height > 0)
            {
                int maxSide = Math.Max(24, Math.Min(cell.Width, cell.Height) - 18);
                float fit = MathF.Min((float)maxSide / srcRect.Width, (float)maxSide / srcRect.Height);
                Vector2 origin = new(srcRect.Width * 0.5f, srcRect.Height * 0.5f);
                sb.Draw(tex, new Vector2(cell.Center.X, cell.Center.Y), srcRect, Color.White, 0f, origin, fit, SpriteEffects.None, 0f);
            }
            else
            {
                DrawFittedCenteredLabel(sb, font, "…", cell, BorderLight * 0.7f, m.BtnScale, m.SubScale * 0.75f);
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
        HudControlId.VanillaMinimap => "Minimapa (Terraria)",
        HudControlId.VanillaInfoAccs => "Status / Info (Terraria)",
        HudControlId.HotbarGroup => "Hotbar",
        _ => id.ToString()
    };

    private static List<EditorButton> BuildSettingsModalButtons(EditorMetrics m, out Rectangle modal)
    {
        modal = CenteredModalRect(1360f * m.Scale, 860f * m.Scale, 580f, 500f);
        var list = new List<EditorButton>();
        MobileConfig cfg = ModContent.GetInstance<MobileConfig>();

        int innerW = modal.Width - m.Pad * 2;
        int x = modal.X + m.Pad;
        int y = modal.Y + m.Pad;
        int closeW = Math.Max(58, (int)MathF.Round(78f * m.Scale));
        list.Add(new EditorButton("✕", new Rectangle(modal.Right - m.Pad - closeW, y, closeW, m.BtnH), () => _activeModal = EditorModal.None, Tone: ButtonTone.Destructive));
        y += m.BtnH + m.Gap;

        int halfW = (innerW - m.Gap) / 2;
        int rightW = innerW - halfW - m.Gap;
        list.Add(new EditorButton("Controles & Hotbar", new Rectangle(x, y, halfW, m.BtnH), () => _settingsPage = 0,
            Tone: _settingsPage == 0 ? ButtonTone.Active : ButtonTone.Default, Selected: _settingsPage == 0));
        list.Add(new EditorButton("Escala & UI", new Rectangle(x + halfW + m.Gap, y, rightW, m.BtnH), () => _settingsPage = 1,
            Tone: _settingsPage == 1 ? ButtonTone.Active : ButtonTone.Default, Selected: _settingsPage == 1));
        y += m.BtnH + m.Gap;

        int rowH = Math.Max(46, Math.Min(m.BtnH, (modal.Bottom - m.Pad - y - m.Gap * 5) / 6));
        int stepW = Math.Max(72, (int)MathF.Round(108f * m.Scale));
        int valW = Math.Max(120, innerW - (stepW + m.Gap) * 2);
        int modalRight = modal.Right;

        void AddStepper(string label, Action onMinus, Action onPlus)
        {
            list.Add(new EditorButton("-", new Rectangle(x, y, stepW, rowH), onMinus));
            list.Add(new EditorButton(label, new Rectangle(x + stepW + m.Gap, y, valW, rowH), () => { }, Tone: ButtonTone.Default));
            list.Add(new EditorButton("+", new Rectangle(modalRight - m.Pad - stepW, y, stepW, rowH), onPlus));
            y += rowH + m.Gap;
        }

        if (_settingsPage == 0)
        {
            bool isFixed = cfg.MovementStickMode == MovementStickMode.Fixed;
            list.Add(new EditorButton(isFixed ? "Analógico: FIXO" : "Analógico: DINÂMICO", new Rectangle(x, y, halfW, rowH),
                () => cfg.MovementStickMode = isFixed ? MovementStickMode.Dynamic : MovementStickMode.Fixed,
                Tone: isFixed ? ButtonTone.Confirm : ButtonTone.Active));
            bool isTwoCol = cfg.ResolveEffectiveOrientation(Session.WorkingCopy.BaseOrientation) == HotbarOrientation.TwoColumns;
            list.Add(new EditorButton(isTwoCol ? "Hotbar: Vertical 2×5" : "Hotbar: Horizontal 1×10", new Rectangle(x + halfW + m.Gap, y, rightW, rowH),
                () =>
                {
                    HotbarOrientation next = isTwoCol ? HotbarOrientation.Horizontal : HotbarOrientation.TwoColumns;
                    cfg.HotbarOrientation = next;
                    Session.WorkingCopy.BaseOrientation = next;
                }, Tone: ButtonTone.Active));
            y += rowH + m.Gap;

            int qW = (innerW - m.Gap * 3) / 4;
            int qLastW = innerW - (qW + m.Gap) * 3;
            HotbarCorner hc = Session.WorkingCopy.HotbarCorner;
            list.Add(new EditorButton("Topo Esq", new Rectangle(x, y, qW, rowH), () => Session.WorkingCopy.HotbarCorner = HotbarCorner.TopLeft,
                Tone: hc == HotbarCorner.TopLeft ? ButtonTone.Active : ButtonTone.Default, Selected: hc == HotbarCorner.TopLeft));
            list.Add(new EditorButton("Topo Dir", new Rectangle(x + qW + m.Gap, y, qW, rowH), () => Session.WorkingCopy.HotbarCorner = HotbarCorner.TopRight,
                Tone: hc == HotbarCorner.TopRight ? ButtonTone.Active : ButtonTone.Default, Selected: hc == HotbarCorner.TopRight));
            list.Add(new EditorButton("Inf Esq", new Rectangle(x + (qW + m.Gap) * 2, y, qW, rowH), () => Session.WorkingCopy.HotbarCorner = HotbarCorner.BottomLeft,
                Tone: hc == HotbarCorner.BottomLeft ? ButtonTone.Active : ButtonTone.Default, Selected: hc == HotbarCorner.BottomLeft));
            list.Add(new EditorButton("Inf Dir", new Rectangle(x + (qW + m.Gap) * 3, y, qLastW, rowH), () => Session.WorkingCopy.HotbarCorner = HotbarCorner.BottomRight,
                Tone: hc == HotbarCorner.BottomRight ? ButtonTone.Active : ButtonTone.Default, Selected: hc == HotbarCorner.BottomRight));
            y += rowH + m.Gap;

            string aimLabel = cfg.AimUseMode switch
            {
                AimUseMode.AimOnly => "Mira: Só Mirar",
                AimUseMode.AimAndUse => "Mira: Mirar e Usar",
                _ => "Mira: Por Item"
            };
            list.Add(new EditorButton(aimLabel, new Rectangle(x, y, halfW, rowH), () =>
            {
                cfg.AimUseMode = cfg.AimUseMode switch
                {
                    AimUseMode.ByItemType => AimUseMode.AimOnly,
                    AimUseMode.AimOnly => AimUseMode.AimAndUse,
                    _ => AimUseMode.ByItemType
                };
            }, Tone: ButtonTone.Active));
            list.Add(new EditorButton(cfg.AutoSwingEnabled ? "Ataque Auto: SIM" : "Ataque Auto: NÃO", new Rectangle(x + halfW + m.Gap, y, rightW, rowH),
                () => cfg.AutoSwingEnabled = !cfg.AutoSwingEnabled,
                Tone: cfg.AutoSwingEnabled ? ButtonTone.Confirm : ButtonTone.Default));
            y += rowH + m.Gap;

            bool oneTap = cfg.GrappleMode == GrappleMode.OneTap;
            list.Add(new EditorButton(oneTap ? "Gancho: 1 Toque" : "Gancho: Mirar e Soltar", new Rectangle(x, y, innerW, rowH),
                () => cfg.GrappleMode = oneTap ? GrappleMode.AimAndRelease : GrappleMode.OneTap,
                Tone: ButtonTone.Active));
            y += rowH + m.Gap;

            list.Add(new EditorButton(Session.WorkingCopy.MoveStickSwipeUpJump ? "Swipe ↑ Pular: ON" : "Swipe ↑ Pular: OFF",
                new Rectangle(x, y, halfW, rowH),
                () => Session.WorkingCopy.MoveStickSwipeUpJump = !Session.WorkingCopy.MoveStickSwipeUpJump,
                Tone: Session.WorkingCopy.MoveStickSwipeUpJump ? ButtonTone.Confirm : ButtonTone.Default));
            list.Add(new EditorButton(Session.WorkingCopy.MoveStickSwipeDownDrop ? "Swipe ↓ Descer: ON" : "Swipe ↓ Descer: OFF",
                new Rectangle(x + halfW + m.Gap, y, rightW, rowH),
                () => Session.WorkingCopy.MoveStickSwipeDownDrop = !Session.WorkingCopy.MoveStickSwipeDownDrop,
                Tone: Session.WorkingCopy.MoveStickSwipeDownDrop ? ButtonTone.Confirm : ButtonTone.Default));
        }
        else
        {
            AddStepper($"Escala Controles: {cfg.ControlsScale:0.00}x",
                () => cfg.ControlsScale = Math.Clamp(MathF.Round((cfg.ControlsScale - 0.05f) * 20f) / 20f, 0.75f, 1.75f),
                () => cfg.ControlsScale = Math.Clamp(MathF.Round((cfg.ControlsScale + 0.05f) * 20f) / 20f, 0.75f, 1.75f));
            AddStepper($"Opacidade: {(int)MathF.Round(cfg.ControlsOpacity * 100f)}%",
                () => cfg.ControlsOpacity = Math.Clamp(MathF.Round((cfg.ControlsOpacity - 0.05f) * 20f) / 20f, 0.2f, 1.0f),
                () => cfg.ControlsOpacity = Math.Clamp(MathF.Round((cfg.ControlsOpacity + 0.05f) * 20f) / 20f, 0.2f, 1.0f));
            AddStepper($"Margem Câmera: {cfg.SafeMarginHorizontalPercent:0.0}%",
                () => cfg.SafeMarginHorizontalPercent = Math.Clamp(cfg.SafeMarginHorizontalPercent - 0.5f, 0f, 15f),
                () => cfg.SafeMarginHorizontalPercent = Math.Clamp(cfg.SafeMarginHorizontalPercent + 0.5f, 0f, 15f));
            AddStepper($"Margem V: {cfg.SafeMarginVerticalPercent:0.0}%",
                () => cfg.SafeMarginVerticalPercent = Math.Clamp(cfg.SafeMarginVerticalPercent - 0.5f, 0f, 15f),
                () => cfg.SafeMarginVerticalPercent = Math.Clamp(cfg.SafeMarginVerticalPercent + 0.5f, 0f, 15f));
            string camSideLabel = cfg.CameraSafeSide switch
            {
                CameraSidePreference.Left => "Lado Câmera: Esq",
                CameraSidePreference.Right => "Lado Câmera: Dir",
                _ => "Lado Câmera: Auto"
            };
            list.Add(new EditorButton(camSideLabel, new Rectangle(x, y, halfW, rowH),
                () => cfg.CameraSafeSide = cfg.CameraSafeSide switch
                {
                    CameraSidePreference.Auto => CameraSidePreference.Left,
                    CameraSidePreference.Left => CameraSidePreference.Right,
                    _ => CameraSidePreference.Auto
                },
                Tone: ButtonTone.Active));
            list.Add(new EditorButton($"Segurar UI: {cfg.LongPressMs} ms", new Rectangle(x + halfW + m.Gap, y, rightW, rowH),
                () => cfg.LongPressMs = cfg.LongPressMs >= 1000 ? 200 : cfg.LongPressMs + 50));
            y += rowH + m.Gap;

            int tW = (innerW - m.Gap * 2) / 3;
            int tLastW = innerW - (tW + m.Gap) * 2;
            list.Add(new EditorButton(cfg.ShowZoomButtons ? "Zoom +/-: ON" : "Zoom +/-: OFF", new Rectangle(x, y, tW, rowH),
                () => cfg.ShowZoomButtons = !cfg.ShowZoomButtons,
                Tone: cfg.ShowZoomButtons ? ButtonTone.Confirm : ButtonTone.Default));
            list.Add(new EditorButton(cfg.VirtualCursorFallback ? "Cursor Virt: ON" : "Cursor Virt: OFF", new Rectangle(x + tW + m.Gap, y, tW, rowH),
                () => cfg.VirtualCursorFallback = !cfg.VirtualCursorFallback,
                Tone: cfg.VirtualCursorFallback ? ButtonTone.Confirm : ButtonTone.Default));
            list.Add(new EditorButton(cfg.ShowDiagnosticOverlay ? "Diagnóstico: ON" : "Diagnóstico: OFF", new Rectangle(x + (tW + m.Gap) * 2, y, tLastW, rowH),
                () => cfg.ShowDiagnosticOverlay = !cfg.ShowDiagnosticOverlay,
                Tone: cfg.ShowDiagnosticOverlay ? ButtonTone.Confirm : ButtonTone.Default));
        }

        return list;
    }

    private static void DrawSettingsModal(SpriteBatch sb, Texture2D atlas, DynamicSpriteFont font, Rectangle whiteSrc, EditorMetrics m)
    {
        List<EditorButton> btns = BuildSettingsModalButtons(m, out Rectangle modal);
        VanillaUiAssets.DrawVanillaPanel(sb, modal, PanelBlue * 0.98f, Color.White, fallbackScale: m.Scale);

        int closeW = Math.Max(58, (int)MathF.Round(78f * m.Scale));
        var titleRect = new Rectangle(modal.X + m.Pad, modal.Y + m.Pad, modal.Width - m.Pad * 3 - closeW, m.BtnH);
        DrawFittedLeftLabel(sb, font, "Configurações Rápidas", titleRect, GoldAccent, m.TitleScale, m.TitleScale * 0.75f);

        for (int i = 0; i < btns.Count; i++)
            DrawEditorButton(sb, atlas, font, whiteSrc, btns[i], m.BtnScale, m.Scale);
    }
}
