#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.Creative;
using Terraria.GameInput;
using Terraria.ModLoader;
using Terraria.UI;
using tModMobile.Common.Config;
using tModMobile.Core.Assets;
using tModMobile.Core.Touch;
using tModMobile.Domain.Hud;
using tModMobile.Domain.Input;
using tModMobile.Domain.Screens;
using InputMode = tModMobile.Domain.Input.InputMode;

namespace tModMobile.Core.Screens;

public sealed class MobileInventorySystem : ModSystem
{
    public static MobileInventoryState InventoryState { get; } = new();
    public static HighValueTradeGuard TradeGuard { get; } = new();

    private static string _statusText = string.Empty;

    public static bool IsActive =>
        !Main.dedServ &&
        !Main.gameMenu &&
        Main.playerInventory &&
        ModContent.GetInstance<MobileConfig>().Enabled &&
        TouchEngineSystem.CurrentMode == InputMode.Touch;

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        // SCRN-01 / D-02: Preserve the "Vanilla: Inventory" anchor intact for adjacent mods.
        if (Main.dedServ)
            return;

        int invIndex = layers.FindIndex(l => l.Name.Equals("Vanilla: Inventory", StringComparison.Ordinal));
        int insertIndex = invIndex >= 0 ? invIndex + 1 : layers.Count;

        layers.Insert(insertIndex, new LegacyGameInterfaceLayer(
            "tModMobile: Mobile Screens Shell",
            () =>
            {
                if (IsActive)
                    DrawFunctionalTabBar(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None));
    }

    public static bool HitTest(PointF pos, out string targetId)
    {
        targetId = string.Empty;
        if (!IsActive)
            return false;

        foreach (var btn in BuildTopTabs())
        {
            if (btn.Rect.Contains((int)pos.X, (int)pos.Y))
            {
                targetId = $"inv:tab:{btn.Label}";
                return true;
            }
        }

        foreach (var btn in BuildActionButtons())
        {
            if (btn.Rect.Contains((int)pos.X, (int)pos.Y))
            {
                targetId = $"inv:act:{btn.Label}";
                return true;
            }
        }

        return false;
    }

    public static void ProcessTouchEvent(RawTouchEvent evt, PointF pos, string targetId)
    {
        if (!IsActive || evt.Phase != TouchPhase.Up)
            return;

        if (!HitTest(pos, out string currentTargetId) || currentTargetId != targetId)
            return;

        foreach (var btn in BuildTopTabs())
        {
            if ($"inv:tab:{btn.Label}" == targetId)
            {
                btn.OnClick();
                return;
            }
        }

        foreach (var btn in BuildActionButtons())
        {
            if ($"inv:act:{btn.Label}" == targetId)
            {
                btn.OnClick();
                return;
            }
        }
    }

    private static List<(string Label, Rectangle Rect, Action OnClick)> BuildTopTabs()
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        int x = (int)safe.X + 8;
        int y = (int)safe.Y + 8;
        const int h = 32;
        const int gap = 4;
        var list = new List<(string, Rectangle, Action)>();

        void Add(string label, int w, Action onClick)
        {
            list.Add((label, new Rectangle(x, y, w, h), onClick));
            x += w + gap;
        }

        Add("Inv", 48, () => InventoryState.ActiveTab = MobileInventoryTab.Inventory);
        Add("Craft", 56, () => InventoryState.ActiveTab = MobileInventoryTab.Crafting);
        Add("Equip", 56, () => { InventoryState.ActiveTab = MobileInventoryTab.Equipment; Main.EquipPage = 0; });
        Add("House", 58, () => { InventoryState.ActiveTab = MobileInventoryTab.Housing; Main.EquipPage = 1; });
        Add("Best", 50, () => { InventoryState.ActiveTab = MobileInventoryTab.Bestiary; IngameFancyUI.OpenUIState(Main.BestiaryUI); });
        if (Main.LocalPlayer?.difficulty == 3)
            Add("Journ", 56, () => { InventoryState.ActiveTab = MobileInventoryTab.Journey; Main.CreativeMenu.ToggleMenu(); });

        return list;
    }

    private static List<(string Label, Rectangle Rect, Action OnClick)> BuildActionButtons()
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        Player? player = Main.LocalPlayer;
        var list = new List<(string, Rectangle, Action)>();
        if (player == null)
            return list;

        int x = (int)safe.X + 8;
        int y = (int)(safe.Y + safe.Height - 44);
        const int h = 34;
        const int gap = 6;

        void Add(string label, int w, Action onClick)
        {
            list.Add((label, new Rectangle(x, y, w, h), onClick));
            x += w + gap;
        }

        Add("Sort", 58, () => { ItemSorting.SortInventory(); _statusText = "Sorted"; });
        Add("Fav", 50, () =>
        {
            int s = Math.Clamp(player.selectedItem, 0, 49);
            player.inventory[s].favorited = !player.inventory[s].favorited;
            _statusText = player.inventory[s].favorited ? "Favorited" : "Unfavorited";
        });
        Add("Trash", 60, () =>
        {
            int s = Math.Clamp(player.selectedItem, 0, 49);
            if (!MobileInventoryState.CanTrashItem(player.inventory[s].favorited))
            {
                _statusText = "Blocked (Fav)";
                return;
            }
            player.trashItem = player.inventory[s].Clone();
            player.inventory[s].TurnToAir();
            _statusText = "Trashed";
        });

        if (InventoryState.ActiveTab == MobileInventoryTab.Equipment)
        {
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Add($"L{i + 1}", 42, () => player.TrySwitchingLoadout(idx));
            }
        }

        if (player.chest >= 0)
        {
            Add("QStack", 68, () => ChestUI.QuickStack(ContainerTransferContext.FromUnknown(player)));
            Add("DepAll", 68, () => ChestUI.DepositAll(ContainerTransferContext.FromUnknown(player)));
            Add("LootAll", 72, () => ChestUI.LootAll());
            Add("Restock", 72, () => ChestUI.Restock());
        }

        if (Main.npcShop > 0)
        {
            Add("BuyCheck", 84, () =>
            {
                int s = Math.Clamp(player.selectedItem, 0, 49);
                int price = player.inventory[s].value;
                _statusText = TradeGuard.RequiresSecondTap(s, price) ? "Tap again!" : "Confirmed";
            });
        }

        return list;
    }

    private static void DrawFunctionalTabBar(SpriteBatch spriteBatch)
    {
        Texture2D? atlas = HudAtlas.Texture;
        DynamicSpriteFont? font = FontAssets.MouseText?.Value;
        if (atlas == null || font == null)
            return;

        AtlasRect pill = HudAtlasMap.BadgePill;
        var src = new Rectangle(pill.X, pill.Y, pill.Width, pill.Height);

        spriteBatch.End();
        try
        {
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null);
            foreach (var btn in BuildTopTabs())
            {
                spriteBatch.Draw(atlas, btn.Rect, src, new Color(22, 32, 54, 230));
                spriteBatch.DrawString(font, btn.Label, new Vector2(btn.Rect.X + 6, btn.Rect.Y + 6), Color.White, 0f, Vector2.Zero, 0.72f, SpriteEffects.None, 0f);
            }

            foreach (var btn in BuildActionButtons())
            {
                spriteBatch.Draw(atlas, btn.Rect, src, new Color(22, 32, 54, 230));
                spriteBatch.DrawString(font, btn.Label, new Vector2(btn.Rect.X + 6, btn.Rect.Y + 6), Color.White, 0f, Vector2.Zero, 0.72f, SpriteEffects.None, 0f);
            }

            if (_statusText.Length > 0)
            {
                RectF safe = TouchEngineSystem.CurrentSafeArea;
                spriteBatch.DrawString(font, _statusText, new Vector2(safe.X + 12, safe.Y + safe.Height - 70), Color.Gold, 0f, Vector2.Zero, 0.75f, SpriteEffects.None, 0f);
            }
        }
        finally
        {
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.SamplerStateForCursor, null, null);
        }
    }
}
