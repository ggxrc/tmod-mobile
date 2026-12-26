using Terraria;
using Terraria.ModLoader;
using tModMobile.Common.Config;
using tModMobile.Core.Screens;
using tModMobile.Core.Touch;
using tModMobile.Domain.Input;
using InputMode = tModMobile.Domain.Input.InputMode;

namespace tModMobile.Core.Input;

public sealed class MobileControlPlayer : ModPlayer
{
    private int _restoreEquippedSlot = -1;

    public override void SetControls()
    {
        if (Main.dedServ ||
            !ModContent.GetInstance<MobileConfig>().Enabled ||
            Player.whoAmI != Main.myPlayer ||
            TouchEngineSystem.CurrentMode != InputMode.Touch)
        {
            return;
        }

        if (_restoreEquippedSlot >= 0 && Player.itemAnimation == 0 && Player.reuseDelay == 0)
        {
            Player.selectedItem = _restoreEquippedSlot;
            _restoreEquippedSlot = -1;
        }

        InputIntent intent = TouchEngineSystem.CurrentIntent;

        if (intent.SelectedHotbarSlot >= 0 && intent.SelectedHotbarSlot <= 9)
            Player.selectedItem = intent.SelectedHotbarSlot;

        bool canAct = !Player.frozen && !Player.stoned && !Player.webbed;
        if (!canAct)
        {
            if (MobileInventorySystem.TryConsumePendingUse(Player, out _))
                MobileInventorySystem.ReportUseFailed();
            Player.controlUseItem = false;
            return;
        }

        if (intent.DropPlatformHeld)
            Player.controlDown = true;

        if (MobileInventorySystem.TryConsumePendingUse(Player, out int invUseSlot))
        {
            if (_restoreEquippedSlot < 0)
                _restoreEquippedSlot = Player.selectedItem;
            Player.selectedItem = invUseSlot;
            Player.releaseUseItem = true;
            Player.controlUseItem = true;
            return;
        }

        if (intent.UseItemHeld)
            Player.controlUseItem = true;
        else if (TouchEngineSystem.HudBridge.IsGameplayHudVisible &&
                 !intent.AutoSwingPulse &&
                 !TouchEngineSystem.HasUnclaimedWorldUse)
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

    public override void PostUpdate()
    {
        if (_restoreEquippedSlot >= 0 &&
            Player.whoAmI == Main.myPlayer &&
            Player.itemAnimation == 0 &&
            Player.reuseDelay == 0)
        {
            Player.selectedItem = _restoreEquippedSlot;
            _restoreEquippedSlot = -1;
        }
    }
}
