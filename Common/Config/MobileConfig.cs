using System.ComponentModel;
using Terraria.ModLoader.Config;
using tModMobile.Domain.Hud;
using tModMobile.Domain.Input;

namespace tModMobile.Common.Config;

public class MobileConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ClientSide;

    [DefaultValue(true)]
    public bool Enabled { get; set; } = true;

    [DefaultValue(InputPreference.Auto)]
    public InputPreference InputPreference { get; set; } = InputPreference.Auto;

    [DefaultValue(450)]
    [Range(200, 1000)]
    public int LongPressMs { get; set; } = 450;

    [DefaultValue(4.0f)]
    [Range(0f, 15f)]
    [Increment(0.5f)]
    public float SafeMarginHorizontalPercent { get; set; } = 4.0f;

    [DefaultValue(3.0f)]
    [Range(0f, 15f)]
    [Increment(0.5f)]
    public float SafeMarginVerticalPercent { get; set; } = 3.0f;

    [DefaultValue(false)]
    public bool ShowDiagnosticOverlay { get; set; } = false;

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

    [DefaultValue(HotbarOrientation.Horizontal)]
    public HotbarOrientation HotbarOrientation { get; set; } = HotbarOrientation.Horizontal;

    [DefaultValue(GrappleMode.AimAndRelease)]
    public GrappleMode GrappleMode { get; set; } = GrappleMode.AimAndRelease;

    [DefaultValue(false)]
    public bool ShowZoomButtons { get; set; } = false;

    [DefaultValue(false)]
    public bool OpenTouchControlsEditor { get; set; } = false;

    [DefaultValue(false)]
    public bool VirtualCursorFallback { get; set; } = false;

    public override void OnChanged()
    {
        if (OpenTouchControlsEditor)
        {
            OpenTouchControlsEditor = false;
            Core.Editor.TouchControlsEditorSystem.OpenEditor();
        }
    }
}
