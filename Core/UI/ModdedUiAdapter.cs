using Terraria;
using Terraria.ModLoader;
using tModMobile.Common.Config;

namespace tModMobile.Core.UI;

/// <summary>
/// Applies touch-friendly UI scaling to vanilla and modded UIs when enabled.
/// Keeps all custom mod GameInterfaceLayers intact.
/// </summary>
public class ModdedUiAdapter : ModSystem
{
    public override void PostUpdateEverything()
    {
        var config = ModContent.GetInstance<MobileConfig>();
        if (!config.Enabled || !config.AutoScaleModdedUi || Main.dedServ)
            return;

        if (Main.UIScale < config.TouchUiScale)
            Main.UIScaleWanted = config.TouchUiScale;
    }
}
