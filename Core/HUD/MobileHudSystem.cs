using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;
using tModMobile.Common.Config;

namespace tModMobile.Core.HUD;

/// <summary>
/// Manages the Mobile HUD UserInterface and inserts it above gameplay layers
/// without removing unknown/modded interface layers.
/// </summary>
public class MobileHudSystem : ModSystem
{
    private UserInterface? _hudInterface;
    private MobileHudState? _hudState;

    public override void Load()
    {
        if (Main.dedServ)
            return;

        _hudState = new MobileHudState();
        _hudState.Activate();
        _hudInterface = new UserInterface();
        _hudInterface.SetState(_hudState);
    }

    public override void Unload()
    {
        _hudInterface = null;
        _hudState = null;
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (ModContent.GetInstance<MobileConfig>().Enabled)
            _hudInterface?.Update(gameTime);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!ModContent.GetInstance<MobileConfig>().Enabled || _hudInterface is null)
            return;

        int insertIndex = layers.FindIndex(l => l.Name.Equals("Vanilla: Mouse Text"));
        if (insertIndex == -1)
            insertIndex = layers.Count;

        layers.Insert(insertIndex, new LegacyGameInterfaceLayer(
            "tModMobile: Touch HUD",
            () =>
            {
                _hudInterface.Draw(Main.spriteBatch, new GameTime());
                return true;
            },
            InterfaceScaleType.UI));
    }
}
