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
    public static InventoryUseCommand UseCommand { get; } = new();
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

    public static bool IsActive =>
        !Main.dedServ &&
        !Main.gameMenu &&
        Main.playerInventory &&
        ModContent.GetInstance<MobileConfig>().Enabled &&
        TouchEngineSystem.CurrentMode == InputMode.Touch;

    public static bool IsGridReplaced => IsActive && HudAtlas.IsLoaded && InventoryState.ActiveTab == MobileInventoryTab.Inventory;

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        // SCRN-01 / D-02: Preserve the "Vanilla: Inventory" anchor intact for adjacent mods.
        if (Main.dedServ)
            return;

        int invIndex = layers.FindIndex(l => l.Name.Equals("Vanilla: Inventory", StringComparison.Ordinal));
        if (invIndex >= 0 && IsGridReplaced)
            layers[invIndex].Active = false;

        int insertIndex = invIndex >= 0 ? invIndex + 1 : layers.Count;

        layers.Insert(insertIndex, new LegacyGameInterfaceLayer(
            "tModMobile: Mobile Screens Shell",
            () =>
            {
                if (IsActive && HudAtlas.IsLoaded)
                {
                    RefreshLayoutAndSelection();
                    DrawInventoryContent(Main.spriteBatch);
                    if (TouchEngineSystem.HudBridge.CanMoveInInventory)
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
            }
            InventoryState.ReconcileSelection((src, slot) => ProbeIdentity(player, src, slot));
        }
        else
        {
            InventoryState.CancelDrag();
            InventoryState.ClearSelection();
            UseCommand.Cancel();
            UseCommand.ClearPending();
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

    private static Item? ResolveItem(Player player, InventorySlotSource source, int slotIndex)
    {
        return source switch
        {
            InventorySlotSource.MainInventory when slotIndex >= 0 && slotIndex < 50 => player.inventory[slotIndex],
            InventorySlotSource.Coins when slotIndex >= 50 && slotIndex < 54 => player.inventory[slotIndex],
            InventorySlotSource.Ammo when slotIndex >= 54 && slotIndex < 58 => player.inventory[slotIndex],
            _ => null
        };
    }

    public static bool HitTest(PointF pos, out string targetId)
    {
        targetId = string.Empty;
        if (!IsActive || !HudAtlas.IsLoaded)
            return false;

        MobileInventoryLayout layout = CurrentLayout ?? RefreshLayoutAndSelection();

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

        bool dstAcceptsItem = ResolveSlotContext(player, dstSource, dstSlot, out Item[]? dstArr, out int dstContext, out int dstArrIdx) &&
                              ResolveSlotContext(player, srcSource, srcSlot, out Item[]? srcArr, out int srcContext, out int srcArrIdx);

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
                else if (Main.LocalPlayer != null && TryParseSlotTarget(targetId, out InventorySlotSource downSrc, out int downSlot))
                {
                    InventoryItemIdentity downId = ProbeIdentity(Main.LocalPlayer, downSrc, downSlot);
                    if (!downId.IsEmpty)
                        InventoryState.BeginDrag(evt.FingerId, _contextToken, downSrc, downSlot, downId);
                }
                return;

            case TouchPhase.Move:
                if (_downFingerId == evt.FingerId && !_dragged)
                {
                    float thresh = 14f * Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
                    float dx = pos.X - _downPos.X;
                    float dy = pos.Y - _downPos.Y;
                    if (dx * dx + dy * dy > thresh * thresh)
                    {
                        _dragged = true;
                        UseCommand.MarkDragged(evt.FingerId);
                    }
                }
                return;

            case TouchPhase.Cancel:
                UseCommand.Cancel(evt.FingerId);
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

                MobileInventoryLayout layout = CurrentLayout ?? RefreshLayoutAndSelection();

                if (TryParseSlotTarget(currentTargetId, out var src, out int slotIndex) && Main.LocalPlayer != null)
                {
                    long nowTicks = Environment.TickCount64;
                    bool isDoubleTap = currentTargetId == _lastSlotTapTarget && (nowTicks - _lastSlotTapTicks) <= 320;
                    _lastSlotTapTarget = currentTargetId;
                    _lastSlotTapTicks = nowTicks;

                    if (isDoubleTap &&
                        ResolveSlotContext(Main.LocalPlayer, src, slotIndex, out Item[]? eqArr, out int eqCtx, out int eqIdx))
                    {
                        if (src == InventorySlotSource.MainInventory)
                            ItemSlot.SwapEquip(eqArr!, eqCtx, eqIdx);
                        else if (src == InventorySlotSource.Equipment)
                            ItemSlot.LeftClick(eqArr!, eqCtx, eqIdx);
                        Recipe.FindRecipes();
                    }

                    InventoryItemIdentity identity = ProbeIdentity(Main.LocalPlayer, src, slotIndex);
                    InventoryState.SelectSlot(src, slotIndex, identity);
                    _statusText = string.Empty;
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

    private static List<(string Label, Rectangle Rect, Action OnClick)> BuildTopTabs(MobileInventoryLayout layout)
    {
        RectF sec = layout.SecondaryPanelRect;
        int x = (int)MathF.Round(sec.X > 0 ? sec.X : TouchEngineSystem.CurrentSafeArea.X + 8);
        int y = (int)MathF.Round(sec.Y > 0 ? sec.Y : TouchEngineSystem.CurrentSafeArea.Y + 8);
        int maxRight = (int)MathF.Round(TouchEngineSystem.CurrentSafeArea.Right);
        int h = Math.Max(44, (int)MathF.Round(44f * TouchEngineSystem.CurrentResponsiveScale));
        const int gap = 4;
        var list = new List<(string, Rectangle, Action)>();

        void Add(string label, int w, Action onClick)
        {
            if (layout.PaginateSecondary && x + w > maxRight)
                return;
            list.Add((label, new Rectangle(x, y, w, h), onClick));
            x += w + gap;
        }

        Add("Mochila", 74, () => InventoryState.ActiveTab = MobileInventoryTab.Inventory);
        Add("Criação", 74, () => InventoryState.ActiveTab = MobileInventoryTab.Crafting);
        Add("Equip", 64, () => { InventoryState.ActiveTab = MobileInventoryTab.Equipment; Main.EquipPage = 0; });
        Add("Moradia", 76, () => { InventoryState.ActiveTab = MobileInventoryTab.Housing; Main.EquipPage = 1; });
        Add("Bestiário", 82, () => { InventoryState.ActiveTab = MobileInventoryTab.Bestiary; IngameFancyUI.OpenUIState(Main.BestiaryUI); });
        if (Main.LocalPlayer?.difficulty == 3)
            Add("Jornada", 76, () => { InventoryState.ActiveTab = MobileInventoryTab.Journey; Main.CreativeMenu.ToggleMenu(); });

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

        int targetSlot = InventoryState.SelectedSlot >= 0 && InventoryState.SelectedSlot < 50
            ? InventoryState.SelectedSlot
            : Math.Clamp(player.selectedItem, 0, 49);

        Add("Ordenar", 76, () =>
        {
            ItemSorting.SortInventory();
            InventoryState.ReconcileSelection((src, slot) => ProbeIdentity(player, src, slot));
            _statusText = "Ordenado";
        });
        Add("Estrela", 70, () =>
        {
            player.inventory[targetSlot].favorited = !player.inventory[targetSlot].favorited;
            InventoryState.ReconcileSelection((src, slot) => ProbeIdentity(player, src, slot));
            _statusText = player.inventory[targetSlot].favorited ? "Favorito" : "Sem estrela";
        });
        Add("Descartar", 84, () =>
        {
            if (!MobileInventoryState.CanTrashItem(player.inventory[targetSlot].favorited))
            {
                _statusText = "Remova a estrela para descartar este item.";
                return;
            }
            player.trashItem = player.inventory[targetSlot].Clone();
            player.inventory[targetSlot].TurnToAir();
            InventoryState.ReconcileSelection((src, slot) => ProbeIdentity(player, src, slot));
            _statusText = "Descartado";
        });

        if (InventoryState.ActiveTab == MobileInventoryTab.Equipment)
        {
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Add($"Conj {i + 1}", 64, () => player.TrySwitchingLoadout(idx));
            }
        }

        if (player.chest != -1)
        {
            Add("Empilhar", 82, () => ChestUI.QuickStack(ContainerTransferContext.FromUnknown(player)));
            Add("Depositar", 86, () => ChestUI.DepositAll(ContainerTransferContext.FromUnknown(player)));
            Add("Pegar", 64, () => ChestUI.LootAll());
            Add("Reabast.", 82, () => ChestUI.Restock());
        }

        if (Main.npcShop > 0)
        {
            Add("Comprar", 78, () =>
            {
                int price = player.inventory[targetSlot].value;
                _statusText = TradeGuard.RequiresSecondTap(targetSlot, price) ? "Toque novamente!" : "Confirmado";
            });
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
            }

            foreach (var btn in BuildTopTabs(layout))
            {
                HudAtlas.DrawPanel(spriteBatch, btn.Rect, new Color(29, 37, 68, 240));
                HudAtlas.DrawLabel(spriteBatch, font, btn.Label, new Vector2(btn.Rect.X + 8, btn.Rect.Y + 10), Color.White, textScale, outline: true);
            }

            foreach (var btn in BuildActionButtons(layout))
            {
                HudAtlas.DrawPanel(spriteBatch, btn.Rect, new Color(29, 37, 68, 240));
                HudAtlas.DrawLabel(spriteBatch, font, btn.Label, new Vector2(btn.Rect.X + 8, btn.Rect.Y + 10), Color.White, textScale, outline: true);
            }

            DrawSelectedSummary(spriteBatch, font, player, layout, textScale);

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
}
