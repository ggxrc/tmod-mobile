#nullable enable
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;
using tModMobile.Domain.Screens;

namespace tModMobile.Core.Screens;

public sealed class MobileInventorySystem : ModSystem
{
    public static MobileInventoryState InventoryState { get; } = new();
    public static HighValueTradeGuard TradeGuard { get; } = new();
    public static InertialScrollPhysics MenuScroll { get; } = new();

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        // SCRN-01 / D-02: Preserve the "Vanilla: Inventory" anchor intact for adjacent mods.
        // Full visual layout for Inventory/Crafting/Equipment/Housing/Bestiary/Journey/Chests/Shops/Menus
        // is deferred to Phase 6 (final design pass with user reference screenshots).
        if (Main.dedServ)
            return;

        int invIndex = layers.FindIndex(l => l.Name.Equals("Vanilla: Inventory", StringComparison.Ordinal));
        int insertIndex = invIndex >= 0 ? invIndex + 1 : layers.Count;

        layers.Insert(insertIndex, new LegacyGameInterfaceLayer(
            "tModMobile: Mobile Screens Shell",
            () => true,
            InterfaceScaleType.UI));
    }
}
