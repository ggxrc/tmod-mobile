using System.ComponentModel;
using Terraria.ModLoader.Config;

namespace tModMobile.Common.Config;

public class MobileConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ClientSide;

    [DefaultValue(true)]
    public bool Enabled { get; set; } = true;

    [DefaultValue(1.25f)]
    [Range(0.75f, 2.5f)]
    [Increment(0.05f)]
    public float TouchUiScale { get; set; } = 1.25f;

    [DefaultValue(0.7f)]
    [Range(0.1f, 1.0f)]
    [Increment(0.05f)]
    public float ControlsOpacity { get; set; } = 0.7f;

    [DefaultValue(1.0f)]
    [Range(0.6f, 1.6f)]
    [Increment(0.05f)]
    public float JoystickScale { get; set; } = 1.0f;

    [DefaultValue(450)]
    [Range(200, 1000)]
    public int LongPressMs { get; set; } = 450;

    [DefaultValue(true)]
    public bool AutoScaleModdedUi { get; set; } = true;
}
