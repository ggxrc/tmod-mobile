using Terraria;
using Terraria.ModLoader;
using tModMobile.Common.Config;
using tModMobile.Core.Touch;
using tModMobile.Domain.Input;

namespace tModMobile.Core.Input;

public sealed class MobileControlPlayer : ModPlayer
{
    public override void SetControls()
    {
        if (Main.dedServ || !ModContent.GetInstance<MobileConfig>().Enabled)
            return;

        InputIntent intent = TouchEngineSystem.CurrentIntent;
        _ = intent;
    }
}
