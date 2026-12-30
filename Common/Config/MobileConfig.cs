using System;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using Newtonsoft.Json;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using tModMobile.Domain.Hud;
using tModMobile.Domain.Input;
using tModMobile.Domain.ModUi;

namespace tModMobile.Common.Config;

public class MobileConfig : ModConfig
{
    private const string LayoutsFileName = "tModMobile_layouts.json";
    private HotbarOrientation _resolvedOrientationAtLoad;

    public static bool HadConfigFileAtLoad { get; private set; }

    [Newtonsoft.Json.JsonIgnore]
    public bool ConfigFileExistedAtLoad { get; private set; }

    [Newtonsoft.Json.JsonIgnore]
    public bool ConfigHadExplicitOrientationAtLoad { get; private set; }

    [Newtonsoft.Json.JsonIgnore]
    public bool LayoutsFileExistedAtLoad { get; private set; }

    [Newtonsoft.Json.JsonIgnore]
    public bool HasLoadedProvenance { get; private set; }

    public override ConfigScope Mode => ConfigScope.ClientSide;

    [Header("Geral")]
    [DefaultValue(true)]
    public bool Enabled { get; set; } = true;

    [DefaultValue(InputPreference.Auto)]
    public InputPreference InputPreference { get; set; } = InputPreference.Auto;

    [DefaultValue(false)]
    public bool ShowDiagnosticOverlay { get; set; } = false;

    [Header("Controles")]
    [DefaultValue(0.65f)]
    [Range(0.2f, 1.0f)]
    [Increment(0.05f)]
    public float ControlsOpacity { get; set; } = 0.65f;

    [DefaultValue(1.30f)]
    [Range(0.75f, 1.75f)]
    [Increment(0.05f)]
    public float ControlsScale { get; set; } = 1.30f;

    [DefaultValue(MovementStickMode.Dynamic)]
    public MovementStickMode MovementStickMode { get; set; } = MovementStickMode.Dynamic;

    [DefaultValue(AimUseMode.ByItemType)]
    public AimUseMode AimUseMode { get; set; } = AimUseMode.ByItemType;

    [DefaultValue(true)]
    public bool AutoSwingEnabled { get; set; } = true;

    [DefaultValue(HotbarOrientation.TwoColumns)]
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.Include)]
    public HotbarOrientation HotbarOrientation { get; set; } = HotbarOrientation.TwoColumns;

    [DefaultValue(GrappleMode.AimAndRelease)]
    public GrappleMode GrappleMode { get; set; } = GrappleMode.AimAndRelease;

    [DefaultValue(false)]
    public bool ShowZoomButtons { get; set; } = false;

    [Header("Editor")]
    [Newtonsoft.Json.JsonIgnore]
    [ShowDespiteJsonIgnore]
    [CustomModConfigItem(typeof(Core.Editor.OpenLayoutEditorConfigElement))]
    public bool OpenLayoutEditor { get; set; } = false;

    [Header("Gestos")]
    [DefaultValue(450)]
    [Range(200, 1000)]
    public int LongPressMs { get; set; } = 450;

    [DefaultValue(4.0f)]
    [Range(0f, 15f)]
    [Increment(0.5f)]
    public float SafeMarginHorizontalPercent { get; set; } = 4.0f;

    [DefaultValue(CameraSidePreference.Auto)]
    public CameraSidePreference CameraSafeSide { get; set; } = CameraSidePreference.Auto;

    [DefaultValue(3.0f)]
    [Range(0f, 15f)]
    [Increment(0.5f)]
    public float SafeMarginVerticalPercent { get; set; } = 3.0f;

    [DefaultValue(false)]
    public bool VirtualCursorFallback { get; set; } = false;

    [DefaultValue(UiGestureAction.RightClickHold)]
    public UiGestureAction UiLongPressGesture { get; set; } = UiGestureAction.RightClickHold;

    [DefaultValue(UiGestureAction.QuickMoveShift)]
    public UiGestureAction UiTwoFingerTapGesture { get; set; } = UiGestureAction.QuickMoveShift;

    [DefaultValue(UiGestureAction.None)]
    public UiGestureAction UiDoubleTapGesture { get; set; } = UiGestureAction.None;

    public override void OnLoaded()
    {
        if (Main.dedServ)
            return;

        string configPath = Path.Combine(ConfigManager.ModConfigPath, $"{Mod.Name}_{Name}.json");
        ConfigFileExistedAtLoad = File.Exists(configPath);
        HadConfigFileAtLoad = ConfigFileExistedAtLoad;
        ConfigHadExplicitOrientationAtLoad = ConfigFileExistedAtLoad && HasJsonProperty(configPath, nameof(HotbarOrientation));

        string layoutsPath = Path.Combine(Main.SavePath, LayoutsFileName);
        LayoutsFileExistedAtLoad = File.Exists(layoutsPath);
        HasLoadedProvenance = true;

        // Resolve in memory without writing to disk on load (T-06-07).
        HotbarOrientation = ResolveEffectiveOrientation(null, LayoutsFileExistedAtLoad);
        _resolvedOrientationAtLoad = HotbarOrientation;
    }

    public HotbarOrientation ResolveEffectiveOrientation(
        HotbarOrientation? profileBaseOrientation,
        bool? layoutsFileExists = null)
    {
        if (!HasLoadedProvenance)
            return HotbarOrientation;

        return HudLayoutBuilder.ResolveOrientation(
            ConfigFileExistedAtLoad,
            ConfigHadExplicitOrientationAtLoad,
            HotbarOrientation,
            profileBaseOrientation,
            layoutsFileExists ?? LayoutsFileExistedAtLoad);
    }

    public override void OnChanged()
    {
        if (HasLoadedProvenance && HotbarOrientation != _resolvedOrientationAtLoad)
        {
            ConfigHadExplicitOrientationAtLoad = true;
            _resolvedOrientationAtLoad = HotbarOrientation;
        }

        if (!Main.dedServ)
            Core.Touch.TouchEngineSystem.SyncConfigFlags(this);
    }

    private static bool HasJsonProperty(string path, string propertyName)
    {
        try
        {
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
                return false;

            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return false;

            foreach (JsonProperty prop in doc.RootElement.EnumerateObject())
            {
                if (string.Equals(prop.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
        }

        return false;
    }
}
