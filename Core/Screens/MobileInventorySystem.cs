#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.Creative;
using Terraria.GameInput;
using Terraria.ID;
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
    public static InventoryUseCommand UseCommand { get; } = new();
    public static CraftingHoldState CraftHold { get; } = new();
    public static MobileInventoryLayout? CurrentLayout { get; private set; }

    private static string _statusText = string.Empty;
    private static int _contextToken = 1;
    private static (bool Inv, int Chest, int Shop, int Talk) _lastInvContext;
    private static long? _downFingerId;
    private static string _downTargetId = string.Empty;
    private static PointF _downPos;
    private static PointF? _lastTouchPos;
    private static bool _dragged;
    private static long _lastSlotTapTicks;
    private static string _lastSlotTapTarget = string.Empty;
    private static bool _housingQueryActive;
    private static int _housingNpcWhoAmI = -1;
    private static int _selectedRecipeIndex = -1;
    private static int _craftPageOffset;

    public static bool IsActive => false;

    public static bool IsGridReplaced => false;

    public static void ResetContext()
    {
        _contextToken++;
        InventoryState.CancelDrag();
        InventoryState.CancelSplit();
        InventoryState.CancelTrash();
        UseCommand.Cancel();
        UseCommand.ClearPending();
        CraftHold.Stop();
        TradeGuard.Reset();
        ResetTouchTracker();
        _lastTouchPos = null;
    }

    public override void Unload()
    {
        ResetContext();
        InventoryState.ClearSelection();
        InventoryState.ActiveTab = MobileInventoryTab.Inventory;
        InventoryState.ActiveLoadoutIndex = 0;
        InventoryState.CraftingFilter = "Todas";
        CurrentLayout = null;
        _statusText = string.Empty;
        _lastInvContext = default;
        _lastSlotTapTicks = 0;
        _lastSlotTapTarget = string.Empty;
        _housingQueryActive = false;
        _housingNpcWhoAmI = -1;
        _selectedRecipeIndex = -1;
        _craftPageOffset = 0;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        // SCRN-01 / D-02: Preserve the "Vanilla: Inventory" anchor intact for adjacent mods.
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return;

        int invIndex = layers.FindIndex(l => l.Name.Equals("Vanilla: Inventory", StringComparison.Ordinal));
        if (invIndex >= 0 && IsGridReplaced)
            layers[invIndex].Active = false;

        int insertIndex = invIndex >= 0 ? invIndex + 1 : layers.Count;

        layers.Insert(insertIndex, new LegacyGameInterfaceLayer(
            "tModMobile: Mobile Screens Shell",
            () =>
            {
                if (!Main.dedServ &&
                    TouchEngineSystem.IsTouchActive &&
                    !Main.gameMenu &&
                    Main.playerInventory &&
                    HudAtlas.IsLoaded &&
                    TouchEngineSystem.HudBridge.CanMoveInInventory)
                {
                    Core.HUD.MobileHudRenderer.DrawInventorySticks(Main.spriteBatch, TouchEngineSystem.HudBridge, ModContent.GetInstance<MobileConfig>());
                }
                return true;
            },
            InterfaceScaleType.None));
    }

    private static MobileInventoryLayout RefreshLayoutAndSelection()
    {
        MobileConfig config = ModContent.GetInstance<MobileConfig>();
        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        float hudScale = s * Math.Clamp(config.ControlsScale, 0.75f, 1.75f);
        Player? player = Main.LocalPlayer;
        bool isJourney = player?.difficulty == 3;
        bool hasChest = (player?.chest ?? -1) != -1;
        bool hasShop = Main.npcShop > 0;

        MobileInventoryLayout layout = MobileInventoryLayout.Compute(
            TouchEngineSystem.CurrentViewport,
            TouchEngineSystem.CurrentSafeArea,
            hudScale,
            s,
            isJourney,
            hasChest,
            hasShop);
        CurrentLayout = layout;

        if (player != null)
        {
            var invCtx = (Main.playerInventory, player.chest, Main.npcShop, player.talkNPC);
            if (invCtx != _lastInvContext)
            {
                _lastInvContext = invCtx;
                _contextToken++;
                InventoryState.CancelDrag();
                UseCommand.Cancel();
                UseCommand.ClearPending();
                CraftHold.Stop();
                TradeGuard.Reset();
            }
            InventoryState.ReconcileSelection((src, slot) => ProbeIdentity(player, src, slot));
        }
        else
        {
            InventoryState.CancelDrag();
            InventoryState.ClearSelection();
            UseCommand.Cancel();
            UseCommand.ClearPending();
            CraftHold.Stop();
            TradeGuard.Reset();
        }

        return layout;
    }

    private static bool IsItemUsable(Item? item) =>
        item != null &&
        !item.IsAir &&
        item.type > 0 &&
        item.stack > 0 &&
        (item.useStyle > 0 || item.potion || item.healLife > 0 || item.healMana > 0 || item.buffType > 0 || item.consumable);

    public static bool TryUseSelected(long fingerId, PointF pos, bool isUpInsideButton)
    {
        _ = pos;
        Player? player = Main.LocalPlayer;
        if (player == null || !IsActive || !TouchEngineSystem.HudBridge.CanMoveInInventory)
        {
            UseCommand.Cancel(fingerId);
            return false;
        }

        if (player.frozen || player.stoned || player.webbed)
        {
            UseCommand.Cancel(fingerId);
            _statusText = "Não foi possível usar este item agora.";
            return false;
        }

        InventorySlotSource src = InventoryState.SelectedSource;
        int slot = InventoryState.SelectedSlot;
        InventoryItemIdentity liveIdentity = ProbeIdentity(player, src, slot);
        bool usableNow = IsItemUsable(ResolveItem(player, src, slot));

        bool confirmed = UseCommand.TryConfirmOnUp(
            fingerId,
            isUpInsideButton,
            _contextToken,
            src,
            slot,
            liveIdentity,
            usableNow,
            out _);

        if (!confirmed && isUpInsideButton)
            _statusText = "O item mudou. Confira a seleção e tente novamente.";

        return confirmed;
    }

    public static bool TryConsumePendingUse(Player player, out int slotIndex)
    {
        slotIndex = -1;
        if (!IsActive || !TouchEngineSystem.HudBridge.CanMoveInInventory)
        {
            UseCommand.ClearPending();
            return false;
        }

        if (!UseCommand.ConsumePendingUse(_contextToken, (src, slot) => ProbeIdentity(player, src, slot), out PendingUseRequest req))
            return false;

        Item? item = ResolveItem(player, req.Source, req.SlotIndex);
        if (!IsItemUsable(item))
        {
            _statusText = "Não foi possível usar este item agora.";
            return false;
        }

        slotIndex = req.SlotIndex;
        return true;
    }

    public static void ReportUseFailed()
    {
        _statusText = "Não foi possível usar este item agora.";
    }

    private static InventoryItemIdentity ProbeIdentity(Player player, InventorySlotSource source, int slotIndex)
    {
        Item? item = ResolveItem(player, source, slotIndex);
        if (item == null || item.IsAir || item.type <= 0 || item.stack <= 0)
            return default;

        return new InventoryItemIdentity(item.type, item.netID, item.stack, item.favorited);
    }

    private static Item[]? ResolveChestItems(Player player)
    {
        if (player.chest >= 0 && player.chest < Main.chest.Length)
            return Main.chest[player.chest]?.item;

        return player.chest switch
        {
            -2 => player.bank.item,
            -3 => player.bank2.item,
            -4 => player.bank3.item,
            -5 => player.bank4.item,
            _ => null
        };
    }

    private static Item? ResolveItem(Player player, InventorySlotSource source, int slotIndex)
    {
        if (source == InventorySlotSource.Chest)
        {
            Item[]? chestItems = ResolveChestItems(player);
            return chestItems != null && slotIndex >= 0 && slotIndex < chestItems.Length ? chestItems[slotIndex] : null;
        }

        if (source == InventorySlotSource.Shop)
        {
            if (Main.npcShop > 0 && Main.npcShop < Main.instance.shop.Length)
            {
                Item[]? shopItems = Main.instance.shop[Main.npcShop]?.item;
                return shopItems != null && slotIndex >= 0 && slotIndex < shopItems.Length ? shopItems[slotIndex] : null;
            }
            return null;
        }

        return source switch
        {
            InventorySlotSource.MainInventory when slotIndex >= 0 && slotIndex < 50 => player.inventory[slotIndex],
            InventorySlotSource.Coins when slotIndex >= 50 && slotIndex < 54 => player.inventory[slotIndex],
            InventorySlotSource.Ammo when slotIndex >= 54 && slotIndex < 58 => player.inventory[slotIndex],
            InventorySlotSource.Equipment when slotIndex >= 0 && slotIndex < player.armor.Length => player.armor[slotIndex],
            _ => null
        };
    }

    public static bool HitTest(PointF pos, out string targetId)
    {
        targetId = string.Empty;
        if (!TouchEngineSystem.IsTouchActive || !IsActive || !HudAtlas.IsLoaded)
            return false;

        MobileInventoryLayout layout = CurrentLayout ?? RefreshLayoutAndSelection();

        if (InventoryState.IsTrashConfirmOpen)
        {
            var modal = GetTrashModalRects();
            if (modal.ConfirmRect.Contains((int)pos.X, (int)pos.Y))
            {
                targetId = "inv:modal:trash_confirm";
                return true;
            }
            if (modal.CancelRect.Contains((int)pos.X, (int)pos.Y))
            {
                targetId = "inv:modal:trash_cancel";
                return true;
            }
            if (modal.PanelRect.Contains((int)pos.X, (int)pos.Y))
            {
                targetId = "inv:modal:backdrop";
                return true;
            }
        }

        if (InventoryState.IsSplitOpen)
        {
            var split = GetSplitModalRects(layout);
            if (split.SliderTrackRect.Contains((int)pos.X, (int)pos.Y))
            {
                targetId = "inv:modal:split_slider";
                return true;
            }
            if (split.ConfirmRect.Contains((int)pos.X, (int)pos.Y))
            {
                targetId = "inv:modal:split_confirm";
                return true;
            }
            if (split.CancelRect.Contains((int)pos.X, (int)pos.Y))
            {
                targetId = "inv:modal:split_cancel";
                return true;
            }
            if (split.PanelRect.Contains((int)pos.X, (int)pos.Y))
            {
                targetId = "inv:modal:backdrop";
                return true;
            }
        }

        foreach (var btn in BuildTopTabs(layout))
        {
            if (btn.Rect.Contains((int)pos.X, (int)pos.Y))
            {
                targetId = $"inv:tab:{btn.Label}";
                return true;
            }
        }

        foreach (var btn in BuildActionButtons(layout))
        {
            if (btn.Rect.Contains((int)pos.X, (int)pos.Y))
            {
                targetId = $"inv:act:{btn.Label}";
                return true;
            }
        }

        if (InventoryState.ActiveTab == MobileInventoryTab.Inventory)
        {
            if (layout.HitTestGrid(pos, out InventorySlotSource src, out int slotIndex))
            {
                targetId = $"inv:slot:{(int)src}:{slotIndex}";
                return true;
            }

            if (layout.IsInsideGridArea(pos))
            {
                targetId = "inv:gap";
                return true;
            }
        }
        else if (InventoryState.ActiveTab == MobileInventoryTab.Crafting)
        {
            var craftUi = BuildCraftingPanel(layout);
            for (int i = 0; i < craftUi.Categories.Count; i++)
            {
                if (craftUi.Categories[i].Rect.Contains((int)pos.X, (int)pos.Y))
                {
                    targetId = $"inv:craft:cat:{craftUi.Categories[i].Label}";
                    return true;
                }
            }
            for (int i = 0; i < craftUi.Recipes.Count; i++)
            {
                if (craftUi.Recipes[i].Rect.Contains((int)pos.X, (int)pos.Y))
                {
                    targetId = $"inv:craft:recipe:{craftUi.Recipes[i].RecipeIndex}";
                    return true;
                }
            }
            if (craftUi.PrevPageRect.Contains((int)pos.X, (int)pos.Y))
            {
                targetId = "inv:craft:prev";
                return true;
            }
            if (craftUi.NextPageRect.Contains((int)pos.X, (int)pos.Y))
            {
                targetId = "inv:craft:next";
                return true;
            }
            if (craftUi.CraftButtonRect.Contains((int)pos.X, (int)pos.Y))
            {
                targetId = "inv:craft:btn";
                return true;
            }
        }
        else if (InventoryState.ActiveTab == MobileInventoryTab.Equipment)
        {
            foreach (InventoryGridSlot eqSlot in BuildEquipmentSlots(layout))
            {
                if (eqSlot.Rect.Contains(pos.X, pos.Y))
                {
                    targetId = $"inv:slot:{(int)eqSlot.Source}:{eqSlot.SlotIndex}";
                    return true;
                }
            }
        }
        else if (InventoryState.ActiveTab == MobileInventoryTab.Housing &&
                 (_housingQueryActive || _housingNpcWhoAmI >= 0) &&
                 layout.WorldVisibleBottomRect.Contains(pos.X, pos.Y))
        {
            targetId = "inv:housing:world";
            return true;
        }

        return false;
    }

    private static bool TryParseSlotTarget(string targetId, out InventorySlotSource source, out int slotIndex)
    {
        source = InventorySlotSource.None;
        slotIndex = -1;
        if (string.IsNullOrEmpty(targetId) || !targetId.StartsWith("inv:slot:", StringComparison.Ordinal))
            return false;

        string[] parts = targetId.Split(':');
        if (parts.Length == 4 &&
            int.TryParse(parts[2], out int srcInt) &&
            int.TryParse(parts[3], out int idx))
        {
            source = (InventorySlotSource)srcInt;
            slotIndex = idx;
            return source != InventorySlotSource.None && slotIndex >= 0;
        }

        return false;
    }

    private static bool ResolveSlotContext(
        Player player,
        InventorySlotSource source,
        int slotIndex,
        out Item[]? array,
        out int context,
        out int arrayIndex)
    {
        array = null;
        context = ItemSlot.Context.InventoryItem;
        arrayIndex = -1;

        switch (source)
        {
            case InventorySlotSource.MainInventory when slotIndex >= 0 && slotIndex < 50:
                array = player.inventory;
                context = ItemSlot.Context.InventoryItem;
                arrayIndex = slotIndex;
                return true;
            case InventorySlotSource.Coins when slotIndex >= 50 && slotIndex < 54:
                array = player.inventory;
                context = ItemSlot.Context.InventoryCoin;
                arrayIndex = slotIndex;
                return true;
            case InventorySlotSource.Ammo when slotIndex >= 54 && slotIndex < 58:
                array = player.inventory;
                context = ItemSlot.Context.InventoryAmmo;
                arrayIndex = slotIndex;
                return true;
            case InventorySlotSource.Equipment when slotIndex >= 0 && slotIndex < player.armor.Length:
                array = player.armor;
                context = slotIndex switch
                {
                    < 3 => ItemSlot.Context.EquipArmor,
                    < 10 => ItemSlot.Context.EquipAccessory,
                    < 13 => ItemSlot.Context.EquipArmorVanity,
                    _ => ItemSlot.Context.EquipAccessoryVanity
                };
                arrayIndex = slotIndex;
                return true;
            case InventorySlotSource.Chest:
                Item[]? chestItems = ResolveChestItems(player);
                if (chestItems != null && slotIndex >= 0 && slotIndex < chestItems.Length)
                {
                    array = chestItems;
                    context = player.chest >= 0 ? ItemSlot.Context.ChestItem : ItemSlot.Context.BankItem;
                    arrayIndex = slotIndex;
                    return true;
                }
                return false;
            case InventorySlotSource.Shop:
                if (Main.npcShop > 0 && Main.npcShop < Main.instance.shop.Length)
                {
                    Item[]? shopItems = Main.instance.shop[Main.npcShop]?.item;
                    if (shopItems != null && slotIndex >= 0 && slotIndex < shopItems.Length)
                    {
                        array = shopItems;
                        context = ItemSlot.Context.ShopItem;
                        arrayIndex = slotIndex;
                        return true;
                    }
                }
                return false;
            default:
                return false;
        }
    }

    public static bool TryTransfer(long fingerId, InventorySlotSource dstSource, int dstSlot)
    {
        Player? player = Main.LocalPlayer;
        if (player == null || !IsActive || !Main.hasFocus)
        {
            InventoryState.CancelDrag(fingerId);
            return false;
        }

        InventorySlotSource srcSource = InventoryState.DragSource;
        int srcSlot = InventoryState.DragSlot;
        InventoryItemIdentity liveOrigin = ProbeIdentity(player, srcSource, srcSlot);
        InventoryItemIdentity liveDst = ProbeIdentity(player, dstSource, dstSlot);
        Item? dstItem = ResolveItem(player, dstSource, dstSlot);
        int dstMaxStack = dstItem != null && !dstItem.IsAir ? dstItem.maxStack : 9999;

        bool hasDstCtx = ResolveSlotContext(player, dstSource, dstSlot, out Item[]? dstArr, out int dstContext, out int dstArrIdx);
        bool hasSrcCtx = ResolveSlotContext(player, srcSource, srcSlot, out Item[]? srcArr, out int srcContext, out int srcArrIdx);
        bool dstAcceptsItem = hasDstCtx && hasSrcCtx;

        if (dstAcceptsItem && dstSource == InventorySlotSource.Coins)
        {
            Item? srcItem = ResolveItem(player, srcSource, srcSlot);
            dstAcceptsItem = srcItem != null && srcItem.IsACoin;
        }
        else if (dstAcceptsItem && dstSource == InventorySlotSource.Ammo)
        {
            Item? srcItem = ResolveItem(player, srcSource, srcSlot);
            dstAcceptsItem = srcItem != null && srcItem.ammo > 0;
        }

        TransferRejectReason reason = InventoryState.ValidateTransfer(
            fingerId,
            _contextToken,
            !Main.mouseItem.IsAir,
            liveOrigin,
            dstSource,
            dstSlot,
            liveDst,
            dstMaxStack,
            dstAcceptsItem);

        InventoryState.CancelDrag(fingerId);

        if (reason != TransferRejectReason.None)
        {
            _statusText = reason switch
            {
                TransferRejectReason.DestinationFull => "Destino cheio.",
                TransferRejectReason.CursorOccupied => "Esvazie o cursor antes de mover.",
                TransferRejectReason.FavoritedProtected => "Remova a estrela para descartar este item.",
                TransferRejectReason.OriginChanged => "O item de origem mudou.",
                _ => string.Empty
            };
            return false;
        }

        // Execute native ItemSlot operations once at confirmed destination.
        ItemSlot.LeftClick(srcArr!, srcContext, srcArrIdx);
        ItemSlot.LeftClick(dstArr!, dstContext, dstArrIdx);
        if (!Main.mouseItem.IsAir)
            ItemSlot.LeftClick(srcArr!, srcContext, srcArrIdx);

        InventoryItemIdentity afterDst = ProbeIdentity(player, dstSource, dstSlot);
        if (afterDst == liveDst && ProbeIdentity(player, srcSource, srcSlot) == liveOrigin)
        {
            _statusText = "Destino cheio.";
            return false;
        }

        InventoryState.SelectSlot(dstSource, dstSlot, afterDst);
        Recipe.FindRecipes();
        _statusText = string.Empty;
        return true;
    }

    private static void TryQuickMoveContainerSlot(Player player, InventorySlotSource src, int srcSlot)
    {
        if (!Main.mouseItem.IsAir || player.chest == -1)
            return;

        InventorySlotSource dstSource = src == InventorySlotSource.MainInventory ? InventorySlotSource.Chest : InventorySlotSource.MainInventory;
        if (!ResolveSlotContext(player, src, srcSlot, out Item[]? srcArr, out int srcCtx, out int srcIdx))
            return;

        Item srcItem = srcArr![srcIdx];
        if (srcItem == null || srcItem.IsAir)
            return;

        int dstCount = dstSource == InventorySlotSource.Chest ? 40 : 50;
        int emptyTarget = -1;
        int stackTarget = -1;
        for (int i = 0; i < dstCount; i++)
        {
            Item? candidate = ResolveItem(player, dstSource, i);
            if (candidate == null || candidate.IsAir)
            {
                if (emptyTarget < 0)
                    emptyTarget = i;
            }
            else if (candidate.type == srcItem.type && candidate.prefix == srcItem.prefix && candidate.stack < candidate.maxStack)
            {
                stackTarget = i;
                break;
            }
        }

        int dstSlot = stackTarget >= 0 ? stackTarget : emptyTarget;
        if (dstSlot < 0 || !ResolveSlotContext(player, dstSource, dstSlot, out Item[]? dstArr, out int dstCtx, out int dstIdx))
        {
            _statusText = "Sem espaço no destino. Libere um espaço e tente novamente.";
            return;
        }

        ItemSlot.LeftClick(srcArr, srcCtx, srcIdx);
        ItemSlot.LeftClick(dstArr!, dstCtx, dstIdx);
        if (!Main.mouseItem.IsAir)
            ItemSlot.LeftClick(srcArr, srcCtx, srcIdx);

        InventoryState.ReconcileSelection((s, idx) => ProbeIdentity(player, s, idx));
    }

    public static void ProcessTouchEvent(RawTouchEvent evt, PointF pos, string targetId)
    {
        if (!IsActive || !HudAtlas.IsLoaded || !Main.hasFocus)
        {
            InventoryState.CancelDrag(evt.FingerId);
            ResetTouchTracker();
            return;
        }

        _lastTouchPos = pos;

        switch (evt.Phase)
        {
            case TouchPhase.Down:
                if (_downFingerId.HasValue)
                    return;
                _downFingerId = evt.FingerId;
                _downTargetId = targetId;
                _downPos = pos;
                _dragged = false;
                if (targetId == "inv:act:Usar item")
                {
                    UseCommand.BeginDown(
                        evt.FingerId,
                        _contextToken,
                        InventoryState.SelectedSource,
                        InventoryState.SelectedSlot,
                        InventoryState.SelectedIdentity);
                }
                else if (targetId == "inv:craft:btn")
                {
                    int resultType = IsRecipeAvailable(_selectedRecipeIndex) ? Main.recipe[_selectedRecipeIndex].createItem.type : 0;
                    CraftHold.BeginPress(evt.FingerId, _contextToken, _selectedRecipeIndex, resultType, Environment.TickCount64);
                }
                else if (Main.LocalPlayer != null && TryParseSlotTarget(targetId, out InventorySlotSource downSrc, out int downSlot))
                {
                    InventoryItemIdentity downId = ProbeIdentity(Main.LocalPlayer, downSrc, downSlot);
                    if (!downId.IsEmpty)
                        InventoryState.BeginDrag(evt.FingerId, _contextToken, downSrc, downSlot, downId);
                }
                return;

            case TouchPhase.Move:
                if (_downFingerId == evt.FingerId)
                {
                    if (_downTargetId == "inv:modal:split_slider" && InventoryState.IsSplitOpen)
                    {
                        var split = GetSplitModalRects(CurrentLayout ?? RefreshLayoutAndSelection());
                        float ratio = (pos.X - split.SliderTrackRect.X) / Math.Max(1f, split.SliderTrackRect.Width);
                        InventoryState.UpdateSplitRatio(ratio);
                        return;
                    }

                    if (!_dragged)
                    {
                        float thresh = 14f * Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
                        float dx = pos.X - _downPos.X;
                        float dy = pos.Y - _downPos.Y;
                        if (dx * dx + dy * dy > thresh * thresh)
                        {
                            _dragged = true;
                            UseCommand.MarkDragged(evt.FingerId);
                            if (_downTargetId == "inv:craft:btn" && (!HitTest(pos, out string curId) || curId != "inv:craft:btn"))
                                CraftHold.Cancel(evt.FingerId);
                        }
                    }
                    else if (_downTargetId == "inv:craft:btn" && (!HitTest(pos, out string curMoveId) || curMoveId != "inv:craft:btn"))
                    {
                        CraftHold.Cancel(evt.FingerId);
                    }
                }
                return;

            case TouchPhase.Cancel:
                UseCommand.Cancel(evt.FingerId);
                CraftHold.Cancel(evt.FingerId);
                TradeGuard.Reset();
                InventoryState.CancelDrag(evt.FingerId);
                if (_downFingerId == evt.FingerId)
                    ResetTouchTracker();
                return;

            case TouchPhase.Up:
                if (_downFingerId != evt.FingerId)
                {
                    UseCommand.Cancel(evt.FingerId);
                    InventoryState.CancelDrag(evt.FingerId);
                    return;
                }

                bool dragged = _dragged;
                string downTarget = _downTargetId;
                ResetTouchTracker();

                bool hasCurrentHit = HitTest(pos, out string currentTargetId);
                bool hitValid = hasCurrentHit && currentTargetId == downTarget;
                if (downTarget == "inv:act:Usar item")
                {
                    InventoryState.CancelDrag(evt.FingerId);
                    TryUseSelected(evt.FingerId, pos, !dragged && hitValid);
                    return;
                }

                if (downTarget == "inv:craft:btn")
                {
                    InventoryState.CancelDrag(evt.FingerId);
                    bool available = IsRecipeAvailable(_selectedRecipeIndex);
                    if (CraftHold.OnUp(evt.FingerId, hitValid, _contextToken, _selectedRecipeIndex, available, out bool craftNow) && craftNow)
                        TryCraft(_selectedRecipeIndex);
                    return;
                }

                if (downTarget == "inv:modal:split_slider" && InventoryState.IsSplitOpen)
                {
                    var split = GetSplitModalRects(CurrentLayout ?? RefreshLayoutAndSelection());
                    float ratio = (pos.X - split.SliderTrackRect.X) / Math.Max(1f, split.SliderTrackRect.Width);
                    InventoryState.UpdateSplitRatio(ratio);
                    return;
                }

                if (dragged)
                {
                    if (hasCurrentHit &&
                        TryParseSlotTarget(currentTargetId, out InventorySlotSource dstSrc, out int dstSlot) &&
                        InventoryState.IsDragging)
                    {
                        TryTransfer(evt.FingerId, dstSrc, dstSlot);
                    }
                    else
                    {
                        InventoryState.CancelDrag(evt.FingerId);
                    }
                    return;
                }

                InventoryState.CancelDrag(evt.FingerId);

                if (string.IsNullOrEmpty(downTarget) || !hitValid)
                    return;

                if (currentTargetId.StartsWith("inv:modal:", StringComparison.Ordinal))
                {
                    HandleModalTap(currentTargetId);
                    return;
                }

                MobileInventoryLayout layout = CurrentLayout ?? RefreshLayoutAndSelection();

                if (currentTargetId == "inv:housing:world")
                {
                    PointF worldPos = CoordinateMapper.ScreenToWorld(pos, TouchEngineSystem.CurrentViewport);
                    int tileX = (int)MathF.Floor(worldPos.X / 16f);
                    int tileY = (int)MathF.Floor(worldPos.Y / 16f);
                    if (_housingQueryActive)
                    {
                        WorldGen.StartRoomCheck(tileX, tileY);
                        _statusText = "Moradia verificada.";
                    }
                    else if (_housingNpcWhoAmI >= 0 && _housingNpcWhoAmI < Main.npc.Length && Main.npc[_housingNpcWhoAmI].active)
                    {
                        WorldGen.moveRoom(tileX, tileY, _housingNpcWhoAmI);
                        _statusText = $"{Main.npc[_housingNpcWhoAmI].GivenOrTypeName} atribuído.";
                        _housingNpcWhoAmI = -1;
                    }
                    return;
                }

                if (TryParseSlotTarget(currentTargetId, out var src, out int slotIndex) && Main.LocalPlayer != null)
                {
                    long nowTicks = Environment.TickCount64;
                    bool isDoubleTap = currentTargetId == _lastSlotTapTarget && (nowTicks - _lastSlotTapTicks) <= 320;
                    _lastSlotTapTarget = currentTargetId;
                    _lastSlotTapTicks = nowTicks;

                    if (isDoubleTap &&
                        ResolveSlotContext(Main.LocalPlayer, src, slotIndex, out Item[]? eqArr, out int eqCtx, out int eqIdx))
                    {
                        if (Main.LocalPlayer.chest != -1 &&
                            (src == InventorySlotSource.MainInventory || src == InventorySlotSource.Chest))
                        {
                            TryQuickMoveContainerSlot(Main.LocalPlayer, src, slotIndex);
                        }
                        else if (src == InventorySlotSource.MainInventory)
                        {
                            ItemSlot.SwapEquip(eqArr!, eqCtx, eqIdx);
                        }
                        else if (src == InventorySlotSource.Equipment)
                        {
                            ItemSlot.LeftClick(eqArr!, eqCtx, eqIdx);
                        }
                        Recipe.FindRecipes();
                    }

                    InventoryItemIdentity identity = ProbeIdentity(Main.LocalPlayer, src, slotIndex);
                    InventoryState.SelectSlot(src, slotIndex, identity);
                    _statusText = string.Empty;
                    return;
                }

                if (currentTargetId.StartsWith("inv:craft:", StringComparison.Ordinal))
                {
                    HandleCraftingTap(currentTargetId);
                    return;
                }

                foreach (var btn in BuildTopTabs(layout))
                {
                    if ($"inv:tab:{btn.Label}" == currentTargetId)
                    {
                        btn.OnClick();
                        return;
                    }
                }

                foreach (var btn in BuildActionButtons(layout))
                {
                    if ($"inv:act:{btn.Label}" == currentTargetId)
                    {
                        btn.OnClick();
                        return;
                    }
                }
                return;
        }
    }

    private static void ResetTouchTracker()
    {
        _downFingerId = null;
        _downTargetId = string.Empty;
        _downPos = default;
        _dragged = false;
    }

    public static bool OpenTab(MobileInventoryTab tab)
    {
        Player? player = Main.LocalPlayer;
        if (player == null || !IsActive)
            return false;

        bool isJourney = player.difficulty == 3;
        bool isMultiplayer = Main.netMode != 0;
        if (!InventoryState.TryOpenTab(tab, isJourney, isMultiplayer, (src, slot) => ProbeIdentity(player, src, slot)))
            return false;

        _housingQueryActive = false;
        _housingNpcWhoAmI = -1;
        CraftHold.Stop();

        switch (tab)
        {
            case MobileInventoryTab.Crafting:
                Recipe.FindRecipes();
                _craftPageOffset = 0;
                break;
            case MobileInventoryTab.Equipment:
                Main.EquipPage = 0;
                break;
            case MobileInventoryTab.Housing:
                Main.EquipPage = 1;
                break;
            case MobileInventoryTab.Bestiary:
                IngameFancyUI.OpenUIState(Main.BestiaryUI);
                break;
            case MobileInventoryTab.Journey:
                Main.CreativeMenu.ToggleMenu();
                break;
            case MobileInventoryTab.Players:
                Main.EquipPage = 2;
                break;
        }

        return true;
    }

    private static List<InventoryGridSlot> BuildEquipmentSlots(MobileInventoryLayout layout)
    {
        var result = new List<InventoryGridSlot>(8);
        RectF sec = layout.SecondaryPanelRect;
        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        float size = MathF.Max(44f, layout.Grid.CellSize * 0.85f);
        float gap = MathF.Max(4f, layout.Grid.Gap);
        float startX = sec.X > 0 ? sec.X : TouchEngineSystem.CurrentSafeArea.X + 8f;
        float startY = (sec.Y > 0 ? sec.Y : TouchEngineSystem.CurrentSafeArea.Y + 8f) + MathF.Max(48f, 52f * s);

        // Armor (0..2) on left column, Accessories (3..7) on right column
        for (int i = 0; i < 8; i++)
        {
            int col = i < 3 ? 0 : 1;
            int row = i < 3 ? i : i - 3;
            float x = startX + col * (size + gap);
            float y = startY + row * (size + gap);
            result.Add(new InventoryGridSlot(InventorySlotSource.Equipment, i, col, row, new RectF(x, y, size, size)));
        }

        return result;
    }

    private static List<(string Label, Rectangle Rect, Action OnClick)> BuildTopTabs(MobileInventoryLayout layout)
    {
        RectF sec = layout.SecondaryPanelRect;
        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        int x = (int)MathF.Round(sec.X > 0 ? sec.X : TouchEngineSystem.CurrentSafeArea.X + 8);
        int y = (int)MathF.Round(sec.Y > 0 ? sec.Y : TouchEngineSystem.CurrentSafeArea.Y + 8);
        int safeRight = (int)MathF.Round(TouchEngineSystem.CurrentSafeArea.Right);
        int h = Math.Max(44, (int)MathF.Round(44f * s));
        const int gap = 4;
        var list = new List<(string, Rectangle, Action)>();

        int closeW = Math.Max(68, (int)MathF.Round(68f * s));
        int configW = Math.Max(72, (int)MathF.Round(72f * s));
        var closeRect = new Rectangle(safeRight - closeW, y, closeW, h);
        var configRect = new Rectangle(closeRect.X - gap - configW, y, configW, h);
        int maxRight = configRect.X - gap;

        void Add(string label, int w, Action onClick)
        {
            if (layout.PaginateSecondary && x + w > maxRight)
                return;
            list.Add((label, new Rectangle(x, y, w, h), onClick));
            x += w + gap;
        }

        if (InventoryState.ActiveTab != MobileInventoryTab.Inventory)
            Add("Voltar", 68, () => OpenTab(MobileInventoryTab.Inventory));
        Add("Mochila", 74, () => OpenTab(MobileInventoryTab.Inventory));
        Add("Criação", 74, () => OpenTab(MobileInventoryTab.Crafting));
        Add("Equip", 64, () => OpenTab(MobileInventoryTab.Equipment));
        Add("Moradia", 76, () => OpenTab(MobileInventoryTab.Housing));
        Add("Bestiário", 82, () => OpenTab(MobileInventoryTab.Bestiary));
        if (Main.LocalPlayer?.difficulty == 3)
            Add("Jornada", 76, () => OpenTab(MobileInventoryTab.Journey));
        if (Main.netMode != 0)
            Add("Jogadores", 86, () => OpenTab(MobileInventoryTab.Players));

        list.Add(("Config", configRect, MobileMainMenuSystem.OpenInWorldSettings));
        list.Add(("Fechar", closeRect, () =>
        {
            Main.playerInventory = false;
            SoundEngine.PlaySound(SoundID.MenuClose);
        }));

        return list;
    }

    private static List<(string Label, Rectangle Rect, Action OnClick)> BuildActionButtons(MobileInventoryLayout layout)
    {
        Player? player = Main.LocalPlayer;
        var list = new List<(string, Rectangle, Action)>();
        if (player == null)
            return list;

        int x = (int)MathF.Round(layout.ActionsRowRect.X);
        int y = (int)MathF.Round(layout.ActionsRowRect.Y);
        int h = Math.Max(44, (int)MathF.Round(layout.ActionsRowRect.Height));
        const int gap = 6;

        void Add(string label, int w, Action onClick)
        {
            list.Add((label, new Rectangle(x, y, w, h), onClick));
            x += w + gap;
        }

        int targetSlot = InventoryState.SelectedSource == InventorySlotSource.MainInventory &&
                         InventoryState.SelectedSlot >= 0 &&
                         InventoryState.SelectedSlot < 50
            ? InventoryState.SelectedSlot
            : Math.Clamp(player.selectedItem, 0, 49);

        Add("Ordenar", 76, () =>
        {
            ItemSorting.SortInventory();
            InventoryState.ReconcileAfterSort((src, slot) => ProbeIdentity(player, src, slot));
            Recipe.FindRecipes();
            _statusText = "Ordenado";
        });
        Add("Estrela", 70, () =>
        {
            Item item = player.inventory[targetSlot];
            if (item == null || item.IsAir)
                return;

            item.favorited = !item.favorited;
            InventoryItemIdentity updated = ProbeIdentity(player, InventorySlotSource.MainInventory, targetSlot);
            InventoryState.SelectSlot(InventorySlotSource.MainInventory, targetSlot, updated);
            _statusText = item.favorited ? "Favorito" : "Sem estrela";
        });
        Add("Dividir", 72, () => ShowSplit(targetSlot));
        Add("Descartar", 84, () =>
        {
            InventoryItemIdentity id = ProbeIdentity(player, InventorySlotSource.MainInventory, targetSlot);
            if (!InventoryState.RequestTrash(_contextToken, InventorySlotSource.MainInventory, targetSlot, id, out string blockMsg))
            {
                if (!string.IsNullOrEmpty(blockMsg))
                    _statusText = blockMsg;
            }
        });

        if (InventoryState.ActiveTab == MobileInventoryTab.Equipment)
        {
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Add($"Conj {i + 1}", 64, () =>
                {
                    if (!InventoryState.TrySwitchLoadout(idx))
                        return;

                    player.TrySwitchingLoadout(idx);
                    InventoryState.ReconcileSelection((src, slot) => ProbeIdentity(player, src, slot));
                    _statusText = $"Conjunto {idx + 1} ativo";
                });
            }
        }

        if (InventoryState.ActiveTab == MobileInventoryTab.Housing)
        {
            Add("Verificar moradia", 136, () =>
            {
                _housingQueryActive = true;
                _housingNpcWhoAmI = -1;
                _statusText = "Toque em um aposento para verificar.";
            });

            int addedNpcs = 0;
            for (int i = 0; i < Main.maxNPCs && addedNpcs < 4; i++)
            {
                NPC npc = Main.npc[i];
                if (npc == null || !npc.active || !npc.townNPC)
                    continue;

                int who = i;
                string npcLabel = npc.GivenOrTypeName;
                if (npcLabel.Length > 8)
                    npcLabel = npcLabel[..8];

                Add(npcLabel, 78, () =>
                {
                    _housingQueryActive = false;
                    _housingNpcWhoAmI = who;
                    _statusText = $"Toque em um aposento para {npc.GivenOrTypeName}.";
                });
                addedNpcs++;
            }
        }

        if (player.chest != -1 && ResolveChestItems(player) != null)
        {
            void RunChestAction(Action action, string label)
            {
                if (!IsActive || player.chest == -1 || ResolveChestItems(player) == null)
                    return;

                action();
                InventoryState.CancelDrag();
                InventoryState.ReconcileSelection((src, slot) => ProbeIdentity(player, src, slot));
                Recipe.FindRecipes();
                _statusText = label;
            }

            Add("Empilhar", 82, () => RunChestAction(() => ChestUI.QuickStack(ContainerTransferContext.FromUnknown(player)), "Empilhado"));
            Add("Depositar", 86, () => RunChestAction(() => ChestUI.DepositAll(ContainerTransferContext.FromUnknown(player)), "Depositado"));
            Add("Pegar", 64, () => RunChestAction(() => ChestUI.LootAll(), "Itens pegos"));
            Add("Reabast.", 82, () => RunChestAction(() => ChestUI.Restock(), "Reabastecido"));
        }

        if (Main.npcShop > 0)
        {
            if (InventoryState.SelectedSource == InventorySlotSource.Shop && !InventoryState.SelectedIdentity.IsEmpty)
                Add("Comprar item", 120, () => TryTrade(TradeOperation.Buy));
            else if (InventoryState.SelectedSource == InventorySlotSource.MainInventory &&
                     !InventoryState.SelectedIdentity.IsEmpty &&
                     !InventoryState.SelectedIdentity.Favorited)
                Add("Vender item", 116, () => TryTrade(TradeOperation.Sell));
        }

        if (InventoryUseCommand.CanOfferUseSelected(
            InventoryState.SelectedSource,
            InventoryState.SelectedSlot,
            InventoryState.SelectedIdentity,
            IsItemUsable(ResolveItem(player, InventoryState.SelectedSource, InventoryState.SelectedSlot)),
            TouchEngineSystem.HudBridge.CanMoveInInventory))
        {
            Add("Usar item", 96, () => { });
        }

        return list;
    }

    public static bool ShowSplit(int? explicitSlot = null)
    {
        Player? player = Main.LocalPlayer;
        if (player == null || !IsActive)
            return false;

        int slot = explicitSlot ?? (InventoryState.SelectedSource == InventorySlotSource.MainInventory &&
                                    InventoryState.SelectedSlot >= 0 &&
                                    InventoryState.SelectedSlot < 50
            ? InventoryState.SelectedSlot
            : -1);
        if (slot < 0 || slot >= 50)
            return false;

        InventoryItemIdentity id = ProbeIdentity(player, InventorySlotSource.MainInventory, slot);
        if (!InventoryState.OpenSplit(_contextToken, InventorySlotSource.MainInventory, slot, id, 0.5f))
        {
            _statusText = "Selecione uma pilha com 2 ou mais itens para dividir.";
            return false;
        }

        _statusText = string.Empty;
        return true;
    }

    private readonly record struct SplitModalRects(
        Rectangle PanelRect,
        Rectangle SliderTrackRect,
        Rectangle ConfirmRect,
        Rectangle CancelRect);

    private readonly record struct TrashModalRects(
        Rectangle PanelRect,
        Rectangle ConfirmRect,
        Rectangle CancelRect);

    private static SplitModalRects GetSplitModalRects(MobileInventoryLayout layout)
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        int w = (int)MathF.Round(MathF.Min(360f * s, safe.Width * 0.8f));
        int h = (int)MathF.Round(132f * s);
        int x = (int)MathF.Round(Math.Clamp(layout.ActionsRowRect.X, safe.X + 8f, MathF.Max(safe.X + 8f, safe.Right - w - 8f)));
        int y = (int)MathF.Round(Math.Clamp(layout.ActionsRowRect.Y - h - 8f, safe.Y + 8f, MathF.Max(safe.Y + 8f, safe.Bottom - h - 8f)));
        int btnH = Math.Max(44, (int)MathF.Round(44f * s));
        int pad = (int)MathF.Round(10f * s);
        int trackRectH = Math.Max(32, (int)MathF.Round(32f * s));

        var panel = new Rectangle(x, y, w, h);
        var track = new Rectangle(x + pad, y + (int)MathF.Round(36f * s), w - pad * 2, trackRectH);
        int btnW = (w - pad * 3) / 2;
        var confirm = new Rectangle(x + pad, y + h - btnH - pad, btnW, btnH);
        var cancel = new Rectangle(confirm.Right + pad, confirm.Y, btnW, btnH);
        return new SplitModalRects(panel, track, confirm, cancel);
    }

    private static TrashModalRects GetTrashModalRects()
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        int w = (int)MathF.Round(MathF.Min(420f * s, safe.Width * 0.85f));
        int h = (int)MathF.Round(140f * s);
        int x = (int)MathF.Round(safe.X + (safe.Width - w) * 0.5f);
        int y = (int)MathF.Round(safe.Y + (safe.Height - h) * 0.5f);
        int pad = (int)MathF.Round(12f * s);
        int btnH = Math.Max(44, (int)MathF.Round(44f * s));
        int btnW = (w - pad * 3) / 2;

        var panel = new Rectangle(x, y, w, h);
        var confirm = new Rectangle(x + pad, y + h - btnH - pad, btnW, btnH);
        var cancel = new Rectangle(confirm.Right + pad, confirm.Y, btnW, btnH);
        return new TrashModalRects(panel, confirm, cancel);
    }

    private static void HandleModalTap(string targetId)
    {
        Player? player = Main.LocalPlayer;
        if (player == null)
            return;

        if (targetId == "inv:modal:split_cancel")
        {
            InventoryState.CancelSplit();
            return;
        }

        if (targetId == "inv:modal:split_confirm")
        {
            int srcSlot = InventoryState.SplitSlot;
            if (!InventoryState.ConfirmSplit(_contextToken, (src, slot) => ProbeIdentity(player, src, slot), out int splitAmount, out _))
            {
                _statusText = "O item mudou. Divisão cancelada.";
                return;
            }

            int emptySlot = -1;
            for (int i = 0; i < 50; i++)
            {
                if (i != srcSlot && (player.inventory[i] == null || player.inventory[i].IsAir))
                {
                    emptySlot = i;
                    break;
                }
            }

            if (emptySlot < 0)
            {
                _statusText = "Inventário cheio.";
                return;
            }

            Item srcItem = player.inventory[srcSlot];
            if (srcItem == null || srcItem.IsAir || srcItem.stack <= splitAmount)
                return;

            Item splitClone = srcItem.Clone();
            splitClone.stack = splitAmount;
            splitClone.favorited = false;
            srcItem.stack -= splitAmount;
            player.inventory[emptySlot] = splitClone;

            InventoryState.SelectSlot(InventorySlotSource.MainInventory, emptySlot, ProbeIdentity(player, InventorySlotSource.MainInventory, emptySlot));
            Recipe.FindRecipes();
            _statusText = $"Dividido: {splitAmount}";
            return;
        }

        if (targetId == "inv:modal:trash_cancel")
        {
            InventoryState.CancelTrash();
            _statusText = string.Empty;
            return;
        }

        if (targetId == "inv:modal:trash_confirm")
        {
            if (!InventoryState.ConfirmTrash(_contextToken, (src, slot) => ProbeIdentity(player, src, slot), out _, out int slot, out string blockMsg))
            {
                if (!string.IsNullOrEmpty(blockMsg))
                    _statusText = blockMsg;
                return;
            }

            Item item = player.inventory[slot];
            if (item == null || item.IsAir || !MobileInventoryState.CanTrashItem(item.favorited))
            {
                _statusText = "Remova a estrela para descartar este item.";
                return;
            }

            player.trashItem = item.Clone();
            item.TurnToAir();
            InventoryState.ClearSelection();
            Recipe.FindRecipes();
            _statusText = "Descartado";
        }
    }

    public static void DrawInventoryContent(SpriteBatch spriteBatch)
    {
        Texture2D? atlas = HudAtlas.Texture;
        DynamicSpriteFont? font = FontAssets.MouseText?.Value;
        Player? player = Main.LocalPlayer;
        if (atlas == null || font == null || player == null)
            return;

        MobileInventoryLayout layout = CurrentLayout ?? RefreshLayoutAndSelection();
        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        float textScale = Math.Clamp(0.75f * s, 0.5f, 1.5f);
        float stackScale = Math.Clamp(0.68f * s, 0.45f, 1.3f);

        spriteBatch.End();
        try
        {
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null);

            if (InventoryState.ActiveTab == MobileInventoryTab.Inventory)
            {
                DrawSlotGroup(spriteBatch, atlas, font, player, layout.MainSlots, stackScale);
                DrawSlotGroup(spriteBatch, atlas, font, player, layout.CoinSlots, stackScale);
                DrawSlotGroup(spriteBatch, atlas, font, player, layout.AmmoSlots, stackScale);
                if (player.chest != -1 && layout.ChestSlots.Count > 0)
                    DrawSlotGroup(spriteBatch, atlas, font, player, layout.ChestSlots, stackScale);
                else if (Main.npcShop > 0 && layout.ShopSlots.Count > 0)
                {
                    DrawSlotGroup(spriteBatch, atlas, font, player, layout.ShopSlots, stackScale);
                    DrawShopStatus(spriteBatch, font, player, layout, textScale);
                }
            }
            else if (InventoryState.ActiveTab == MobileInventoryTab.Equipment)
            {
                DrawSlotGroup(spriteBatch, atlas, font, player, BuildEquipmentSlots(layout), stackScale);
            }
            else if (InventoryState.ActiveTab == MobileInventoryTab.Crafting)
            {
                DrawCraftingPanel(spriteBatch, atlas, font, player, layout, textScale, stackScale);
            }

            foreach (var btn in BuildTopTabs(layout))
            {
                HudAtlas.DrawPanel(spriteBatch, btn.Rect, new Color(29, 37, 68, 240));
                HudAtlas.DrawLabel(spriteBatch, font, btn.Label, new Vector2(btn.Rect.X + 8, btn.Rect.Y + 10), Color.White, textScale, outline: true);
            }

            foreach (var btn in BuildActionButtons(layout))
            {
                bool isSplitDisabled = btn.Label == "Dividir" && !MobileInventoryState.CanSplitStack(InventoryState.SelectedIdentity);
                Color panelColor = isSplitDisabled ? new Color(29, 37, 68, 120) : new Color(29, 37, 68, 240);
                Color labelColor = isSplitDisabled ? Color.Gray : Color.White;
                HudAtlas.DrawPanel(spriteBatch, btn.Rect, panelColor);
                HudAtlas.DrawLabel(spriteBatch, font, btn.Label, new Vector2(btn.Rect.X + 8, btn.Rect.Y + 10), labelColor, textScale, outline: true);
            }

            DrawSelectedSummary(spriteBatch, font, player, layout, textScale);

            if (InventoryState.IsSplitOpen)
            {
                var split = GetSplitModalRects(layout);
                HudAtlas.DrawPanel(spriteBatch, split.PanelRect, new Color(22, 28, 52, 245));
                int amt = MobileInventoryState.ComputeSplitAmount(InventoryState.SplitIdentity.Stack, InventoryState.SplitRatio);
                int rem = Math.Max(1, InventoryState.SplitIdentity.Stack - amt);
                HudAtlas.DrawLabel(spriteBatch, font, $"Dividir: {amt} / {rem}", new Vector2(split.PanelRect.X + 12, split.PanelRect.Y + 8), Color.White, textScale, outline: true);

                var trackBar = new Rectangle(split.SliderTrackRect.X, split.SliderTrackRect.Center.Y - 4, split.SliderTrackRect.Width, 8);
                spriteBatch.Draw(atlas, trackBar, new Rectangle(HudAtlasMap.CooldownTrack.X, HudAtlasMap.CooldownTrack.Y, HudAtlasMap.CooldownTrack.Width, HudAtlasMap.CooldownTrack.Height), Color.White);
                int fillW = Math.Max(4, (int)MathF.Round(trackBar.Width * InventoryState.SplitRatio));
                spriteBatch.Draw(atlas, new Rectangle(trackBar.X, trackBar.Y, fillW, trackBar.Height), new Rectangle(HudAtlasMap.CooldownFill.X, HudAtlasMap.CooldownFill.Y, HudAtlasMap.CooldownFill.Width, HudAtlasMap.CooldownFill.Height), Color.Gold);

                HudAtlas.DrawPanel(spriteBatch, split.ConfirmRect, new Color(46, 110, 68, 240));
                HudAtlas.DrawLabel(spriteBatch, font, "Confirmar", new Vector2(split.ConfirmRect.X + 12, split.ConfirmRect.Y + 10), Color.White, textScale, outline: true);
                HudAtlas.DrawPanel(spriteBatch, split.CancelRect, new Color(60, 66, 92, 240));
                HudAtlas.DrawLabel(spriteBatch, font, "Cancelar", new Vector2(split.CancelRect.X + 12, split.CancelRect.Y + 10), Color.White, textScale, outline: true);
            }

            if (InventoryState.IsTrashConfirmOpen)
            {
                var modal = GetTrashModalRects();
                Color destructive = new(0xB5, 0x33, 0x42, 245);
                HudAtlas.DrawPanel(spriteBatch, modal.PanelRect, new Color(26, 22, 36, 248));
                HudAtlas.DrawGlyph(spriteBatch, HudAtlasMap.ActionTrash, new Rectangle(modal.PanelRect.X + 12, modal.PanelRect.Y + 12, 24, 24), destructive);
                Item? trashTarget = ResolveItem(player, InventoryState.TrashSource, InventoryState.TrashSlot);
                string itemName = trashTarget != null && !trashTarget.IsAir ? trashTarget.AffixName() : "Item";
                string prompt = $"Descartar {InventoryState.TrashIdentity.Stack} × {itemName}?";
                HudAtlas.DrawLabel(spriteBatch, font, prompt, new Vector2(modal.PanelRect.X + 44, modal.PanelRect.Y + 14), Color.White, textScale, outline: true);

                HudAtlas.DrawPanel(spriteBatch, modal.ConfirmRect, destructive);
                HudAtlas.DrawLabel(spriteBatch, font, "Descartar item", new Vector2(modal.ConfirmRect.X + 10, modal.ConfirmRect.Y + 10), Color.White, textScale, outline: true);
                HudAtlas.DrawPanel(spriteBatch, modal.CancelRect, new Color(48, 56, 84, 240));
                HudAtlas.DrawLabel(spriteBatch, font, "Manter item", new Vector2(modal.CancelRect.X + 10, modal.CancelRect.Y + 10), Color.White, textScale, outline: true);
            }

            if (_dragged && InventoryState.IsDragging && _lastTouchPos.HasValue)
            {
                Item? dragItem = ResolveItem(player, InventoryState.DragSource, InventoryState.DragSlot);
                Texture2D? dragTex = dragItem != null && !dragItem.IsAir ? HudAtlas.GetItemTexture(dragItem.type) : null;
                if (dragTex != null)
                {
                    int iconSize = Math.Max(28, (int)MathF.Round(40f * s));
                    float scale = MathF.Min((float)iconSize / dragTex.Width, (float)iconSize / dragTex.Height);
                    int w = Math.Max(1, (int)MathF.Round(dragTex.Width * scale));
                    int h = Math.Max(1, (int)MathF.Round(dragTex.Height * scale));
                    PointF p = _lastTouchPos.Value;
                    spriteBatch.Draw(dragTex, new Rectangle((int)MathF.Round(p.X - w * 0.5f), (int)MathF.Round(p.Y - h * 0.5f), w, h), Color.White * 0.85f);
                }
            }

            if (_statusText.Length > 0)
            {
                RectF safe = TouchEngineSystem.CurrentSafeArea;
                HudAtlas.DrawLabel(spriteBatch, font, _statusText, new Vector2(safe.X + 12, layout.ActionsRowRect.Bottom + 6), Color.Gold, textScale, outline: true);
            }
        }
        finally
        {
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.SamplerStateForCursor, null, null);
        }
    }

    private static void DrawSlotGroup(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        DynamicSpriteFont font,
        Player player,
        IReadOnlyList<InventoryGridSlot> slots,
        float stackScale)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            InventoryGridSlot slot = slots[i];
            bool isSelected = InventoryState.SelectedSource == slot.Source && InventoryState.SelectedSlot == slot.SlotIndex;
            AtlasRect bg = isSelected ? HudAtlasMap.HotbarSlotGold : HudAtlasMap.HotbarSlot;
            var dest = new Rectangle((int)MathF.Round(slot.Rect.X), (int)MathF.Round(slot.Rect.Y), (int)MathF.Round(slot.Rect.Width), (int)MathF.Round(slot.Rect.Height));
            spriteBatch.Draw(atlas, dest, new Rectangle(bg.X, bg.Y, bg.Width, bg.Height), Color.White);
            if (isSelected)
                spriteBatch.Draw(atlas, dest, new Rectangle(HudAtlasMap.HotbarSlotBorder.X, HudAtlasMap.HotbarSlotBorder.Y, HudAtlasMap.HotbarSlotBorder.Width, HudAtlasMap.HotbarSlotBorder.Height), new Color(0xF5, 0xC5, 0x42));

            Item? item = ResolveItem(player, slot.Source, slot.SlotIndex);
            if (item == null || item.IsAir || item.type <= 0)
                continue;

            Texture2D? itemTex = HudAtlas.GetItemTexture(item.type);
            if (itemTex != null)
            {
                int pad = Math.Max(4, dest.Width / 8);
                int maxDim = Math.Max(8, dest.Width - pad * 2);
                float scale = MathF.Min((float)maxDim / itemTex.Width, (float)maxDim / itemTex.Height);
                int w = Math.Max(1, (int)MathF.Round(itemTex.Width * scale));
                int h = Math.Max(1, (int)MathF.Round(itemTex.Height * scale));
                var itemDest = new Rectangle(dest.X + (dest.Width - w) / 2, dest.Y + (dest.Height - h) / 2, w, h);
                spriteBatch.Draw(itemTex, itemDest, Color.White);
            }

            if (item.favorited)
            {
                int starSize = Math.Max(10, dest.Width / 4);
                HudAtlas.DrawGlyph(spriteBatch, HudAtlasMap.Star, new Rectangle(dest.X + 3, dest.Y + 3, starSize, starSize), Color.Gold);
            }

            if (item.stack > 1)
            {
                string stackText = HudAtlas.GetStackString(item.stack);
                Vector2 sz = font.MeasureString(stackText) * stackScale;
                HudAtlas.DrawLabel(spriteBatch, font, stackText, new Vector2(dest.Right - sz.X - 4, dest.Bottom - sz.Y - 2), Color.White, stackScale, outline: false);
            }
        }
    }

    private static void DrawSelectedSummary(
        SpriteBatch spriteBatch,
        DynamicSpriteFont font,
        Player player,
        MobileInventoryLayout layout,
        float textScale)
    {
        if (InventoryState.SelectedSource == InventorySlotSource.None || InventoryState.SelectedSlot < 0)
            return;

        Item? item = ResolveItem(player, InventoryState.SelectedSource, InventoryState.SelectedSlot);
        if (item == null || item.IsAir || item.type <= 0)
            return;

        RectF slotRect = default;
        if (InventoryState.SelectedSource == InventorySlotSource.MainInventory && InventoryState.SelectedSlot < layout.MainSlots.Count)
            slotRect = layout.MainSlots[InventoryState.SelectedSlot].Rect;
        else if (InventoryState.SelectedSource == InventorySlotSource.Coins && InventoryState.SelectedSlot is >= 50 and < 54)
            slotRect = layout.CoinSlots[InventoryState.SelectedSlot - 50].Rect;
        else if (InventoryState.SelectedSource == InventorySlotSource.Ammo && InventoryState.SelectedSlot is >= 54 and < 58)
            slotRect = layout.AmmoSlots[InventoryState.SelectedSlot - 54].Rect;
        else if (InventoryState.SelectedSource == InventorySlotSource.Chest && InventoryState.SelectedSlot >= 0 && InventoryState.SelectedSlot < layout.ChestSlots.Count)
            slotRect = layout.ChestSlots[InventoryState.SelectedSlot].Rect;
        else if (InventoryState.SelectedSource == InventorySlotSource.Shop && InventoryState.SelectedSlot >= 0 && InventoryState.SelectedSlot < layout.ShopSlots.Count)
            slotRect = layout.ShopSlots[InventoryState.SelectedSlot].Rect;

        if (slotRect.Width <= 0f)
            return;

        string title = item.stack > 1 ? $"{item.AffixName()} ×{item.stack}" : item.AffixName();
        float maxW = MathF.Min(340f * Math.Max(0.75f, TouchEngineSystem.CurrentResponsiveScale), TouchEngineSystem.CurrentSafeArea.Width * 0.45f);
        IReadOnlyList<string> lines = MobileInventoryLayout.WrapTextByWords(title, maxW - 20f, s => font.MeasureString(s).X * textScale);
        float lineH = font.LineSpacing * textScale;
        float boxH = MathF.Max(48f, lines.Count * lineH + 20f);
        RectF box = MobileInventoryLayout.AnchorSummaryRect(slotRect, maxW, boxH, TouchEngineSystem.CurrentSafeArea, _lastTouchPos);

        var rect = new Rectangle((int)MathF.Round(box.X), (int)MathF.Round(box.Y), (int)MathF.Round(box.Width), (int)MathF.Round(box.Height));
        HudAtlas.DrawPanel(spriteBatch, rect, new Color(29, 37, 68, 240));
        for (int i = 0; i < lines.Count; i++)
            HudAtlas.DrawLabel(spriteBatch, font, lines[i], new Vector2(rect.X + 10, rect.Y + 10 + i * lineH), Color.White, textScale, outline: false);
    }

    public override void PostUpdateInput()
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
        {
            if (CraftHold.IsPressing)
                CraftHold.Stop();
            return;
        }

        if (!CraftHold.IsPressing)
            return;

        if (!IsActive || !Main.hasFocus || InventoryState.ActiveTab != MobileInventoryTab.Crafting || Main.LocalPlayer == null)
        {
            CraftHold.Stop();
            return;
        }

        bool isInside = _lastTouchPos.HasValue && HitTest(_lastTouchPos.Value, out string hitId) && hitId == "inv:craft:btn";
        bool available = IsRecipeAvailable(_selectedRecipeIndex);
        if (CraftHold.StepHold(Environment.TickCount64, isInside, _contextToken, _selectedRecipeIndex, available, out bool shouldCraftNow) && shouldCraftNow)
        {
            if (!TryCraft(_selectedRecipeIndex))
                CraftHold.Stop();
        }
    }

    private static bool IsRecipeAvailable(int recipeIndex)
    {
        if (recipeIndex < 0 || recipeIndex >= Main.recipe.Length)
            return false;

        int count = Math.Min(Main.numAvailableRecipes, Main.availableRecipe.Length);
        for (int i = 0; i < count; i++)
        {
            if (Main.availableRecipe[i] == recipeIndex)
                return true;
        }
        return false;
    }

    public static bool TryCraft(int recipeIndex)
    {
        Player? player = Main.LocalPlayer;
        if (player == null || !IsActive || !Main.hasFocus || InventoryState.ActiveTab != MobileInventoryTab.Crafting)
        {
            CraftHold.Stop();
            return false;
        }

        if (!Main.mouseItem.IsAir)
        {
            CraftHold.Stop();
            _statusText = "Esvazie o cursor antes de fabricar.";
            return false;
        }

        if (!IsRecipeAvailable(recipeIndex))
        {
            CraftHold.Stop();
            _statusText = "Receita indisponível.";
            return false;
        }

        Recipe recipe = Main.recipe[recipeIndex];
        if (recipe == null || recipe.createItem == null || recipe.createItem.IsAir)
        {
            CraftHold.Stop();
            return false;
        }

        if (!player.ItemSpace(recipe.createItem).CanTakeItemToPersonalInventory)
        {
            CraftHold.Stop();
            _statusText = "Sem espaço no destino. Libere um espaço e tente novamente.";
            return false;
        }

        Main.mouseItem = recipe.createItem.Clone();
        Main.mouseItem.Prefix(-1);
        recipe.Create();
        Item leftover = player.GetItem(Main.myPlayer, Main.mouseItem, GetItemSettings.InventoryUIToInventorySettings);
        Main.mouseItem = leftover ?? new Item();
        SoundEngine.PlaySound(SoundID.Grab);
        Recipe.FindRecipes();

        if (!Main.mouseItem.IsAir)
        {
            CraftHold.Stop();
            _statusText = "Sem espaço no destino. Libere um espaço e tente novamente.";
            return false;
        }

        if (!IsRecipeAvailable(_selectedRecipeIndex))
            CraftHold.Stop();

        _statusText = $"Fabricado: {recipe.createItem.AffixName()}";
        return true;
    }

    private static readonly string[] CraftingCategories =
    {
        "Todas", "Armas", "Armaduras", "Acessórios", "Poções", "Blocos", "Estações", "Outros"
    };

    private static bool MatchesCraftingCategory(Item item, string filter)
    {
        if (string.IsNullOrEmpty(filter) || filter == "Todas" || filter == "All")
            return true;

        bool isWeapon = item.damage > 0 && item.pick <= 0 && item.axe <= 0 && item.hammer <= 0;
        bool isArmor = item.headSlot >= 0 || item.bodySlot >= 0 || item.legSlot >= 0;
        bool isAccessory = item.accessory;
        bool isPotion = item.potion || item.healLife > 0 || item.healMana > 0 || item.buffType > 0;
        bool isStation = item.createTile >= 0 && item.createTile < Main.tileFrameImportant.Length && Main.tileFrameImportant[item.createTile];
        bool isBlock = (item.createTile >= 0 || item.createWall >= 0) && !isStation;

        return filter switch
        {
            "Armas" => isWeapon,
            "Armaduras" => isArmor,
            "Acessórios" => isAccessory,
            "Poções" => isPotion,
            "Blocos" => isBlock,
            "Estações" => isStation,
            "Outros" => !isWeapon && !isArmor && !isAccessory && !isPotion && !isBlock && !isStation,
            _ => true
        };
    }

    private readonly record struct CraftingButton(string Label, Rectangle Rect);
    private readonly record struct CraftingRecipeEntry(int RecipeIndex, Rectangle Rect);
    private readonly record struct CraftingPanelUi(
        Rectangle PanelRect,
        IReadOnlyList<CraftingButton> Categories,
        IReadOnlyList<CraftingRecipeEntry> Recipes,
        Rectangle PrevPageRect,
        Rectangle NextPageRect,
        Rectangle CraftButtonRect,
        int TotalFiltered);

    private static CraftingPanelUi BuildCraftingPanel(MobileInventoryLayout layout)
    {
        float s = Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        int panelX = (int)MathF.Round(layout.Grid.OriginX);
        int topTabsBottom = (int)MathF.Round((layout.SecondaryPanelRect.Y > 0 ? layout.SecondaryPanelRect.Y : safe.Y + 8f) + MathF.Max(44f, 44f * s) + 8f);
        int panelY = Math.Max((int)MathF.Round(layout.Grid.OriginY), topTabsBottom);
        int panelW = (int)MathF.Round(MathF.Max(320f * s, safe.Right - panelX));
        int panelH = (int)MathF.Round(MathF.Max(180f * s, layout.ActionsRowRect.Y - panelY - 8f));
        var panelRect = new Rectangle(panelX, panelY, panelW, panelH);

        int btnH = Math.Max(44, (int)MathF.Round(44f * s));
        var cats = new List<CraftingButton>(CraftingCategories.Length);
        int cx = panelX;
        int cy = panelY;
        const int gap = 4;
        for (int i = 0; i < CraftingCategories.Length; i++)
        {
            string label = CraftingCategories[i];
            int w = Math.Max(68, (int)MathF.Round((label.Length * 11f + 20f) * s));
            if (cx + w > panelRect.Right && cx > panelX)
            {
                cx = panelX;
                cy += btnH + gap;
            }
            cats.Add(new CraftingButton(label, new Rectangle(cx, cy, w, btnH)));
            cx += w + gap;
        }

        int listTop = cy + btnH + 8;
        int rowH = Math.Max(44, (int)MathF.Round(46f * s));
        int footerH = btnH + 6;
        int listH = Math.Max(rowH, panelRect.Bottom - listTop - footerH);
        int perPage = Math.Max(1, listH / (rowH + gap));

        var filtered = new List<int>();
        int availCount = Math.Min(Main.numAvailableRecipes, Main.availableRecipe.Length);
        for (int i = 0; i < availCount; i++)
        {
            int idx = Main.availableRecipe[i];
            if (idx < 0 || idx >= Main.recipe.Length)
                continue;
            Recipe r = Main.recipe[idx];
            if (r?.createItem == null || r.createItem.IsAir)
                continue;
            if (MatchesCraftingCategory(r.createItem, InventoryState.CraftingFilter))
                filtered.Add(idx);
        }

        if (_craftPageOffset >= filtered.Count)
            _craftPageOffset = Math.Max(0, filtered.Count - perPage);
        if (_craftPageOffset < 0)
            _craftPageOffset = 0;

        if (filtered.Count > 0 && !filtered.Contains(_selectedRecipeIndex))
            _selectedRecipeIndex = filtered[0];
        else if (filtered.Count == 0)
            _selectedRecipeIndex = -1;

        int listW = (int)MathF.Round(panelW * 0.52f);
        var entries = new List<CraftingRecipeEntry>(perPage);
        for (int i = 0; i < perPage && (_craftPageOffset + i) < filtered.Count; i++)
        {
            int ry = listTop + i * (rowH + gap);
            entries.Add(new CraftingRecipeEntry(filtered[_craftPageOffset + i], new Rectangle(panelX, ry, listW, rowH)));
        }

        int navY = panelRect.Bottom - btnH;
        var prevRect = new Rectangle(panelX, navY, Math.Max(48, (int)MathF.Round(56f * s)), btnH);
        var nextRect = new Rectangle(prevRect.Right + gap, navY, Math.Max(48, (int)MathF.Round(56f * s)), btnH);

        int detailX = panelX + listW + 12;
        int detailW = Math.Max(140, panelRect.Right - detailX);
        var craftBtnRect = new Rectangle(detailX, navY, Math.Min(detailW, Math.Max(140, (int)MathF.Round(180f * s))), btnH);

        return new CraftingPanelUi(panelRect, cats, entries, prevRect, nextRect, craftBtnRect, filtered.Count);
    }

    private static void HandleCraftingTap(string targetId)
    {
        if (targetId.StartsWith("inv:craft:cat:", StringComparison.Ordinal))
        {
            InventoryState.CraftingFilter = targetId["inv:craft:cat:".Length..];
            _craftPageOffset = 0;
            CraftHold.Stop();
            _statusText = string.Empty;
            return;
        }

        if (targetId.StartsWith("inv:craft:recipe:", StringComparison.Ordinal))
        {
            if (int.TryParse(targetId["inv:craft:recipe:".Length..], out int idx))
            {
                _selectedRecipeIndex = idx;
                CraftHold.Stop();
                _statusText = string.Empty;
            }
            return;
        }

        if (targetId == "inv:craft:prev")
        {
            _craftPageOffset = Math.Max(0, _craftPageOffset - 4);
            CraftHold.Stop();
            return;
        }

        if (targetId == "inv:craft:next")
        {
            _craftPageOffset += 4;
            CraftHold.Stop();
        }
    }

    private static void DrawCraftingPanel(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        DynamicSpriteFont font,
        Player player,
        MobileInventoryLayout layout,
        float textScale,
        float stackScale)
    {
        CraftingPanelUi ui = BuildCraftingPanel(layout);

        for (int i = 0; i < ui.Categories.Count; i++)
        {
            var cat = ui.Categories[i];
            bool active = string.Equals(InventoryState.CraftingFilter, cat.Label, StringComparison.Ordinal);
            HudAtlas.DrawPanel(spriteBatch, cat.Rect, active ? new Color(50, 66, 122, 245) : new Color(29, 37, 68, 220));
            HudAtlas.DrawLabel(spriteBatch, font, cat.Label, new Vector2(cat.Rect.X + 8, cat.Rect.Y + 10), active ? new Color(0xF5, 0xC5, 0x42) : Color.White, textScale, outline: true);
        }

        if (ui.TotalFiltered == 0)
        {
            HudAtlas.DrawLabel(
                spriteBatch,
                font,
                "Nenhuma receita nesta categoria. Escolha Todas.",
                new Vector2(ui.PanelRect.X + 8, ui.Categories[^1].Rect.Bottom + 20),
                Color.LightGray,
                textScale,
                outline: true);
        }
        else
        {
            for (int i = 0; i < ui.Recipes.Count; i++)
            {
                var entry = ui.Recipes[i];
                Recipe r = Main.recipe[entry.RecipeIndex];
                bool selected = entry.RecipeIndex == _selectedRecipeIndex;
                HudAtlas.DrawPanel(spriteBatch, entry.Rect, selected ? new Color(50, 66, 122, 245) : new Color(29, 37, 68, 220));
                if (selected)
                {
                    spriteBatch.Draw(atlas, entry.Rect, new Rectangle(HudAtlasMap.HotbarSlotBorder.X, HudAtlasMap.HotbarSlotBorder.Y, HudAtlasMap.HotbarSlotBorder.Width, HudAtlasMap.HotbarSlotBorder.Height), new Color(0xF5, 0xC5, 0x42));
                }

                Texture2D? tex = HudAtlas.GetItemTexture(r.createItem.type);
                if (tex != null)
                {
                    int iconDim = Math.Max(20, entry.Rect.Height - 10);
                    float sc = MathF.Min((float)iconDim / tex.Width, (float)iconDim / tex.Height);
                    int iw = Math.Max(1, (int)MathF.Round(tex.Width * sc));
                    int ih = Math.Max(1, (int)MathF.Round(tex.Height * sc));
                    spriteBatch.Draw(tex, new Rectangle(entry.Rect.X + 8, entry.Rect.Y + (entry.Rect.Height - ih) / 2, iw, ih), Color.White);
                }

                string name = r.createItem.stack > 1 ? $"{r.createItem.Name} ×{r.createItem.stack}" : r.createItem.Name;
                HudAtlas.DrawLabel(spriteBatch, font, name, new Vector2(entry.Rect.X + entry.Rect.Height + 4, entry.Rect.Y + 10), Color.White, textScale, outline: true);
            }
        }

        HudAtlas.DrawPanel(spriteBatch, ui.PrevPageRect, new Color(29, 37, 68, 220));
        HudAtlas.DrawLabel(spriteBatch, font, "<", new Vector2(ui.PrevPageRect.X + 16, ui.PrevPageRect.Y + 10), Color.White, textScale, outline: true);
        HudAtlas.DrawPanel(spriteBatch, ui.NextPageRect, new Color(29, 37, 68, 220));
        HudAtlas.DrawLabel(spriteBatch, font, ">", new Vector2(ui.NextPageRect.X + 16, ui.NextPageRect.Y + 10), Color.White, textScale, outline: true);

        bool canCraft = IsRecipeAvailable(_selectedRecipeIndex);
        if (canCraft)
        {
            Recipe sel = Main.recipe[_selectedRecipeIndex];
            int dx = ui.CraftButtonRect.X;
            int dy = ui.Categories[^1].Rect.Bottom + 10;
            HudAtlas.DrawLabel(spriteBatch, font, sel.createItem.AffixName(), new Vector2(dx, dy), new Color(0xF5, 0xC5, 0x42), textScale, outline: true);
            dy += (int)MathF.Round(font.LineSpacing * textScale + 6);

            for (int i = 0; i < sel.requiredItem.Count; i++)
            {
                Item req = sel.requiredItem[i];
                if (req == null || req.IsAir)
                    continue;

                int owned = player.CountItem(req.type);
                string ingText = $"{req.Name}: {owned}/{req.stack}";
                HudAtlas.DrawLabel(spriteBatch, font, ingText, new Vector2(dx, dy), owned >= req.stack ? Color.White : Color.IndianRed, stackScale, outline: true);
                dy += (int)MathF.Round(font.LineSpacing * stackScale + 4);
                if (dy > ui.CraftButtonRect.Y - 24)
                    break;
            }
        }

        HudAtlas.DrawPanel(spriteBatch, ui.CraftButtonRect, canCraft ? new Color(46, 110, 68, 240) : new Color(29, 37, 68, 120));
        HudAtlas.DrawLabel(spriteBatch, font, "Fabricar", new Vector2(ui.CraftButtonRect.X + 16, ui.CraftButtonRect.Y + 10), canCraft ? Color.White : Color.Gray, textScale, outline: true);
    }

    public static bool TryTrade(TradeOperation operation)
    {
        Player? player = Main.LocalPlayer;
        if (player == null || !IsActive || !Main.hasFocus || Main.npcShop <= 0 || Main.npcShop >= Main.instance.shop.Length)
        {
            TradeGuard.Reset();
            return false;
        }

        if (!Main.mouseItem.IsAir)
        {
            TradeGuard.Reset();
            _statusText = "Esvazie o cursor antes de negociar.";
            return false;
        }

        Chest? shop = Main.instance.shop[Main.npcShop];
        if (shop == null)
        {
            TradeGuard.Reset();
            return false;
        }

        int slot = InventoryState.SelectedSlot;
        if (operation == TradeOperation.Buy)
        {
            if (InventoryState.SelectedSource != InventorySlotSource.Shop || slot < 0 || slot >= shop.item.Length)
            {
                TradeGuard.Reset();
                return false;
            }

            Item shopItem = shop.item[slot];
            if (shopItem == null || shopItem.IsAir || shopItem.type <= 0)
            {
                TradeGuard.Reset();
                return false;
            }

            // Unknown/custom currency: delegate to native ItemSlot handling without custom debit.
            if (shopItem.shopSpecialCurrency != -1)
            {
                TradeGuard.Reset();
                ItemSlot.LeftClick(shop.item, ItemSlot.Context.ShopItem, slot);
                if (!Main.mouseItem.IsAir)
                {
                    Item leftover = player.GetItem(Main.myPlayer, Main.mouseItem, GetItemSettings.InventoryUIToInventorySettings);
                    Main.mouseItem = leftover ?? new Item();
                }
                InventoryState.ReconcileSelection((s, i) => ProbeIdentity(player, s, i));
                Recipe.FindRecipes();
                return true;
            }

            player.GetItemExpectedPrice(shopItem, out _, out long unitBuyCopper);
            const int qty = 1;
            if (!HighValueTradeGuard.TryComputeTotalPriceCopper(unitBuyCopper, qty, out long totalCopper))
            {
                TradeGuard.Reset();
                _statusText = "Valor inválido.";
                return false;
            }

            bool canAfford = player.CanAfford(totalCopper);
            bool hasSpace = player.ItemSpace(shopItem).CanTakeItemToPersonalInventory;
            var selection = new TradeSelection(
                player.talkNPC,
                _contextToken,
                TradeOperation.Buy,
                slot,
                ProbeIdentity(player, InventorySlotSource.Shop, slot),
                qty,
                -1,
                totalCopper);

            TradeGuardResult result = TradeGuard.EvaluateTap(selection, canAfford, hasSpace);
            if (result == TradeGuardResult.Rejected)
            {
                _statusText = !canAfford
                    ? "Moedas insuficientes."
                    : "Sem espaço no destino. Libere um espaço e tente novamente.";
                return false;
            }

            if (result == TradeGuardResult.ArmedNeedsSecondTap)
            {
                _statusText = $"Comprar {qty} × {shopItem.AffixName()} por {FormatCoins(totalCopper)}? Toque em Comprar item novamente.";
                return false;
            }

            ItemSlot.LeftClick(shop.item, ItemSlot.Context.ShopItem, slot);
            if (!Main.mouseItem.IsAir)
            {
                Item leftover = player.GetItem(Main.myPlayer, Main.mouseItem, GetItemSettings.InventoryUIToInventorySettings);
                Main.mouseItem = leftover ?? new Item();
            }
            InventoryState.ReconcileSelection((s, i) => ProbeIdentity(player, s, i));
            Recipe.FindRecipes();
            _statusText = $"Comprado: {shopItem.AffixName()}";
            return true;
        }
        else
        {
            if (InventoryState.SelectedSource != InventorySlotSource.MainInventory || slot < 0 || slot >= 50)
            {
                TradeGuard.Reset();
                return false;
            }

            Item invItem = player.inventory[slot];
            if (invItem == null || invItem.IsAir || invItem.type <= 0 || invItem.favorited)
            {
                TradeGuard.Reset();
                return false;
            }

            player.GetItemExpectedPrice(invItem, out long unitSellCopper, out _);
            int qty = invItem.stack;
            if (!HighValueTradeGuard.TryComputeTotalPriceCopper(unitSellCopper, qty, out long totalCopper))
            {
                TradeGuard.Reset();
                _statusText = "Valor inválido.";
                return false;
            }

            int targetShopSlot = 0;
            for (int i = 0; i < shop.item.Length; i++)
            {
                if (shop.item[i] == null || shop.item[i].IsAir)
                {
                    targetShopSlot = i;
                    break;
                }
            }

            var selection = new TradeSelection(
                player.talkNPC,
                _contextToken,
                TradeOperation.Sell,
                slot,
                ProbeIdentity(player, InventorySlotSource.MainInventory, slot),
                qty,
                -1,
                totalCopper);

            TradeGuardResult result = TradeGuard.EvaluateTap(selection, hasSufficientFunds: true, hasDestinationSpace: true);
            if (result == TradeGuardResult.Rejected)
                return false;

            if (result == TradeGuardResult.ArmedNeedsSecondTap)
            {
                _statusText = $"Vender {qty} × {invItem.AffixName()} por {FormatCoins(totalCopper)}? Toque em Vender item novamente.";
                return false;
            }

            InventoryItemIdentity before = ProbeIdentity(player, InventorySlotSource.MainInventory, slot);
            ItemSlot.LeftClick(player.inventory, ItemSlot.Context.InventoryItem, slot);
            ItemSlot.LeftClick(shop.item, ItemSlot.Context.ShopItem, targetShopSlot);
            if (!Main.mouseItem.IsAir)
                ItemSlot.LeftClick(player.inventory, ItemSlot.Context.InventoryItem, slot);

            InventoryItemIdentity after = ProbeIdentity(player, InventorySlotSource.MainInventory, slot);
            InventoryState.ReconcileSelection((s, i) => ProbeIdentity(player, s, i));
            Recipe.FindRecipes();

            if (after == before)
            {
                _statusText = "O item ou o preço mudou. Confira a seleção e tente novamente.";
                return false;
            }

            _statusText = $"Vendido: {qty} × {invItem.Name}";
            return true;
        }
    }

    private static void DrawShopStatus(
        SpriteBatch spriteBatch,
        DynamicSpriteFont font,
        Player player,
        MobileInventoryLayout layout,
        float textScale)
    {
        if (layout.ShopSlots.Count == 0)
            return;

        long balance = Utils.CoinsCount(out bool overflow, player.inventory, 58, 57, 56, 55, 54);
        string balanceText = overflow ? "Saldo: 999+ Platina" : $"Saldo: {FormatCoins(balance)}";

        string priceText = string.Empty;
        if (InventoryState.SelectedSource == InventorySlotSource.Shop)
        {
            Item? shopItem = ResolveItem(player, InventorySlotSource.Shop, InventoryState.SelectedSlot);
            if (shopItem != null && !shopItem.IsAir)
            {
                if (shopItem.shopSpecialCurrency != -1)
                {
                    priceText = "Preço: moeda especial";
                }
                else
                {
                    player.GetItemExpectedPrice(shopItem, out _, out long buyCopper);
                    priceText = $"Preço: {FormatCoins(buyCopper)}";
                }
            }
        }
        else if (InventoryState.SelectedSource == InventorySlotSource.MainInventory)
        {
            Item? invItem = ResolveItem(player, InventorySlotSource.MainInventory, InventoryState.SelectedSlot);
            if (invItem != null && !invItem.IsAir)
            {
                player.GetItemExpectedPrice(invItem, out long sellCopper, out _);
                if (HighValueTradeGuard.TryComputeTotalPriceCopper(sellCopper, invItem.stack, out long totalSell))
                    priceText = $"Venda ({invItem.stack}): {FormatCoins(totalSell)}";
            }
        }

        float x = layout.ShopSlots[0].Rect.X;
        float y = layout.ShopSlots[^1].Rect.Bottom + 6f;
        HudAtlas.DrawLabel(spriteBatch, font, balanceText, new Vector2(x, y), new Color(0xF5, 0xC5, 0x42), textScale, outline: true);
        if (priceText.Length > 0)
            HudAtlas.DrawLabel(spriteBatch, font, priceText, new Vector2(x, y + font.LineSpacing * textScale + 2f), Color.White, textScale, outline: true);
    }

    private static string FormatCoins(long copperTotal)
    {
        if (copperTotal <= 0)
            return "0 Cobre";

        long plat = copperTotal / 1000000;
        long gold = (copperTotal / 10000) % 100;
        long silver = (copperTotal / 100) % 100;
        long copper = copperTotal % 100;

        var parts = new List<string>(4);
        if (plat > 0) parts.Add($"{plat}p");
        if (gold > 0) parts.Add($"{gold}o");
        if (silver > 0) parts.Add($"{silver}pr");
        if (copper > 0) parts.Add($"{copper}c");
        return string.Join(" ", parts);
    }
}
