using Terraria;
using Terraria.ModLoader;
using tModMobile.Common.Config;
using tModMobile.Core.Touch;
using tModMobile.Domain.Input;
using InputMode = tModMobile.Domain.Input.InputMode;

namespace tModMobile.Core.Input;

public sealed class MobileControlPlayer : ModPlayer
{
    public override void SetControls()
    {
        if (Main.dedServ ||
            !ModContent.GetInstance<MobileConfig>().Enabled ||
            Player.whoAmI != Main.myPlayer ||
            TouchEngineSystem.CurrentMode != InputMode.Touch)
        {
            return;
        }

        InputIntent intent = TouchEngineSystem.CurrentIntent;

        if (intent.SelectedHotbarSlot >= 0 && intent.SelectedHotbarSlot <= 9)
            Player.selectedItem = intent.SelectedHotbarSlot;

        bool canAct = !Player.frozen && !Player.stoned && !Player.webbed;
        if (!canAct)
            return;

        if (intent.DropPlatformHeld)
            Player.controlDown = true;

        if (intent.UseItemHeld)
            Player.controlUseItem = true;
        else if (TouchEngineSystem.HudBridge.IsGameplayHudVisible && !intent.AutoSwingPulse)
            Player.controlUseItem = false;

        if (intent.AutoSwingPulse &&
            Player.HeldItem != null &&
            !Player.HeldItem.autoReuse &&
            !Player.HeldItem.channel &&
            Player.itemAnimation == 0 &&
            Player.reuseDelay == 0)
        {
            Player.releaseUseItem = true;
            Player.controlUseItem = true;
        }
    }
}
