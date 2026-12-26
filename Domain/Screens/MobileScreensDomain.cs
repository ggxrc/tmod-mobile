#nullable enable
using System;
using System.Collections.Generic;
using tModMobile.Domain.Hud;
using tModMobile.Domain.Input;

namespace tModMobile.Domain.Screens;

public enum InventorySlotSource
{
    None = 0,
    MainInventory = 1,
    Coins = 2,
    Ammo = 3,
    Chest = 4,
    Shop = 5,
    Trash = 6,
    Equipment = 7
}

public enum TransferRejectReason
{
    None = 0,
    NoActiveDrag = 1,
    FingerMismatch = 2,
    ContextChanged = 3,
    InvalidTarget = 4,
    SameSlot = 5,
    CursorOccupied = 6,
    OriginChanged = 7,
    DestinationFull = 8,
    FavoritedProtected = 9,
    Cancelled = 10
}

public readonly record struct InventoryItemIdentity(
    int ItemType,
    int Prefix,
    int Stack,
    bool Favorited)
{
    public bool IsEmpty => ItemType <= 0 || Stack <= 0;

    public bool MatchesItem(in InventoryItemIdentity other) =>
        !IsEmpty && !other.IsEmpty && ItemType == other.ItemType && Prefix == other.Prefix;
}

public enum MobileInventoryTab
{
    Inventory = 0,
    Crafting = 1,
    Equipment = 2,
    Housing = 3,
    Bestiary = 4,
    Journey = 5,
    Players = 6
}

public sealed class MobileInventoryState
{
    public MobileInventoryTab ActiveTab { get; set; } = MobileInventoryTab.Inventory;
    public int SelectedSlot { get; set; } = -1;
    public InventorySlotSource SelectedSource { get; set; } = InventorySlotSource.None;
    public InventoryItemIdentity SelectedIdentity { get; set; }
    public int ActiveLoadoutIndex { get; set; }
    public string CraftingFilter { get; set; } = "Todas";

    public static bool IsTabAvailable(MobileInventoryTab tab, bool isJourneyMode, bool isMultiplayer) => tab switch
    {
        MobileInventoryTab.Journey => isJourneyMode,
        MobileInventoryTab.Players => isMultiplayer,
        _ => true
    };

    public bool TryOpenTab(
        MobileInventoryTab tab,
        bool isJourneyMode,
        bool isMultiplayer,
        Func<InventorySlotSource, int, InventoryItemIdentity> probe)
    {
        if (!IsTabAvailable(tab, isJourneyMode, isMultiplayer))
            return false;

        CancelDrag();
        CancelSplit();
        CancelTrash();
        ActiveTab = tab;
        ReconcileSelection(probe);
        return true;
    }

    public bool TrySwitchLoadout(int loadoutIndex)
    {
        if (loadoutIndex < 0 || loadoutIndex > 2)
            return false;

        ActiveLoadoutIndex = loadoutIndex;
        return true;
    }

    public long? DragFingerId { get; private set; }
    public int DragContextToken { get; private set; }
    public InventorySlotSource DragSource { get; private set; } = InventorySlotSource.None;
    public int DragSlot { get; private set; } = -1;
    public InventoryItemIdentity DragIdentity { get; private set; }
    public bool IsDragging => DragFingerId.HasValue && DragSource != InventorySlotSource.None && DragSlot >= 0 && !DragIdentity.IsEmpty;

    public void BeginDrag(long fingerId, int contextToken, InventorySlotSource source, int slotIndex, InventoryItemIdentity identity)
    {
        if (source == InventorySlotSource.None || slotIndex < 0 || identity.IsEmpty)
        {
            CancelDrag(fingerId);
            return;
        }

        DragFingerId = fingerId;
        DragContextToken = contextToken;
        DragSource = source;
        DragSlot = slotIndex;
        DragIdentity = identity;
    }

    public void CancelDrag(long? fingerId = null)
    {
        if (!fingerId.HasValue || DragFingerId == fingerId.Value)
        {
            DragFingerId = null;
            DragContextToken = 0;
            DragSource = InventorySlotSource.None;
            DragSlot = -1;
            DragIdentity = default;
        }
    }

    public bool IsSelectionCurrent(Func<InventorySlotSource, int, InventoryItemIdentity> probe)
    {
        if (SelectedSource == InventorySlotSource.None || SelectedSlot < 0)
            return false;

        InventoryItemIdentity current = probe(SelectedSource, SelectedSlot);
        if (SelectedIdentity.IsEmpty)
            return current.IsEmpty;

        return current == SelectedIdentity;
    }

    public TransferRejectReason ValidateTransfer(
        long fingerId,
        int currentContextToken,
        bool cursorOccupied,
        in InventoryItemIdentity liveOrigin,
        InventorySlotSource dstSource,
        int dstSlot,
        in InventoryItemIdentity liveDst,
        int dstMaxStack,
        bool dstAcceptsItem)
    {
        if (!IsDragging)
            return TransferRejectReason.NoActiveDrag;

        if (DragFingerId != fingerId)
            return TransferRejectReason.FingerMismatch;

        if (DragContextToken != currentContextToken)
            return TransferRejectReason.ContextChanged;

        if (dstSource == InventorySlotSource.None || dstSlot < 0)
            return TransferRejectReason.InvalidTarget;

        if (dstSource == DragSource && dstSlot == DragSlot)
            return TransferRejectReason.SameSlot;

        if (cursorOccupied)
            return TransferRejectReason.CursorOccupied;

        if (DragIdentity.IsEmpty || liveOrigin != DragIdentity)
            return TransferRejectReason.OriginChanged;

        if (dstSource == InventorySlotSource.Trash && DragIdentity.Favorited)
            return TransferRejectReason.FavoritedProtected;

        if (!dstAcceptsItem)
            return TransferRejectReason.DestinationFull;

        if (!liveDst.IsEmpty && liveDst.MatchesItem(DragIdentity) && liveDst.Stack >= dstMaxStack)
            return TransferRejectReason.DestinationFull;

        return TransferRejectReason.None;
    }

    public bool TryApplyConservingTransfer(
        long fingerId,
        int currentContextToken,
        bool cursorOccupied,
        InventoryItemIdentity[] slots,
        int dstSlot,
        int maxStack,
        out TransferRejectReason reason) =>
        TryApplyContainerTransfer(
            fingerId,
            currentContextToken,
            cursorOccupied,
            slots,
            InventorySlotSource.MainInventory,
            slots,
            dstSlot,
            maxStack,
            out reason);

    public bool TryApplyContainerTransfer(
        long fingerId,
        int currentContextToken,
        bool cursorOccupied,
        InventoryItemIdentity[] originSlots,
        InventorySlotSource dstSource,
        InventoryItemIdentity[] dstSlots,
        int dstSlot,
        int maxStack,
        out TransferRejectReason reason)
    {
        if (DragSource == InventorySlotSource.None || DragSlot < 0 || DragSlot >= originSlots.Length)
        {
            reason = TransferRejectReason.InvalidTarget;
            CancelDrag(fingerId);
            return false;
        }

        if (dstSlot < 0 || dstSlot >= dstSlots.Length)
        {
            reason = TransferRejectReason.InvalidTarget;
            CancelDrag(fingerId);
            return false;
        }

        InventoryItemIdentity liveOrigin = originSlots[DragSlot];
        InventoryItemIdentity liveDst = dstSlots[dstSlot];
        reason = ValidateTransfer(
            fingerId,
            currentContextToken,
            cursorOccupied,
            liveOrigin,
            dstSource,
            dstSlot,
            liveDst,
            maxStack,
            dstAcceptsItem: true);

        int srcSlot = DragSlot;
        CancelDrag(fingerId);
        if (reason != TransferRejectReason.None)
            return false;

        if (liveDst.IsEmpty)
        {
            dstSlots[dstSlot] = liveOrigin;
            originSlots[srcSlot] = default;
        }
        else if (liveDst.MatchesItem(liveOrigin) && liveDst.Stack < maxStack)
        {
            int space = maxStack - liveDst.Stack;
            int move = Math.Min(space, liveOrigin.Stack);
            dstSlots[dstSlot] = liveDst with { Stack = liveDst.Stack + move };
            int rem = liveOrigin.Stack - move;
            originSlots[srcSlot] = rem > 0 ? liveOrigin with { Stack = rem } : default;
        }
        else
        {
            dstSlots[dstSlot] = liveOrigin;
            originSlots[srcSlot] = liveDst;
        }

        SelectSlot(dstSource, dstSlot, dstSlots[dstSlot]);
        return true;
    }

    public void SelectSlot(InventorySlotSource source, int slotIndex, InventoryItemIdentity identity)
    {
        if (source == InventorySlotSource.None || slotIndex < 0)
        {
            ClearSelection();
            return;
        }

        SelectedSource = source;
        SelectedSlot = slotIndex;
        SelectedIdentity = identity;
    }

    public void ClearSelection()
    {
        SelectedSource = InventorySlotSource.None;
        SelectedSlot = -1;
        SelectedIdentity = default;
    }

    public bool ReconcileSelection(Func<InventorySlotSource, int, InventoryItemIdentity> probe)
    {
        if (SelectedSource == InventorySlotSource.None || SelectedSlot < 0)
        {
            ClearSelection();
            return false;
        }

        InventoryItemIdentity current = probe(SelectedSource, SelectedSlot);
        if (SelectedIdentity.IsEmpty)
        {
            if (!current.IsEmpty)
            {
                ClearSelection();
                return false;
            }

            return true;
        }

        if (!SelectedIdentity.MatchesItem(current))
        {
            ClearSelection();
            return false;
        }

        SelectedIdentity = current;
        return true;
    }

    public static bool CanTrashItem(bool isFavorited) => !isFavorited;

    public static bool CanSplitStack(in InventoryItemIdentity identity) =>
        !identity.IsEmpty && identity.Stack > 1;

    public static int ComputeSplitAmount(int totalStack, float ratio)
    {
        if (totalStack <= 1)
            return totalStack;

        float safeRatio = float.IsFinite(ratio) ? ratio : 0f;
        float clamped = Math.Clamp(safeRatio, 0f, 1f);
        return Math.Clamp((int)MathF.Round(totalStack * clamped), 1, totalStack - 1);
    }

    public bool IsSplitOpen { get; private set; }
    public InventorySlotSource SplitSource { get; private set; } = InventorySlotSource.None;
    public int SplitSlot { get; private set; } = -1;
    public InventoryItemIdentity SplitIdentity { get; private set; }
    public int SplitContextToken { get; private set; }
    public float SplitRatio { get; private set; } = 0.5f;

    public bool OpenSplit(int contextToken, InventorySlotSource source, int slotIndex, in InventoryItemIdentity identity, float initialRatio = 0.5f)
    {
        if (source != InventorySlotSource.MainInventory || slotIndex < 0 || !CanSplitStack(identity))
        {
            CancelSplit();
            return false;
        }

        CancelTrash();
        IsSplitOpen = true;
        SplitContextToken = contextToken;
        SplitSource = source;
        SplitSlot = slotIndex;
        SplitIdentity = identity;
        SplitRatio = float.IsFinite(initialRatio) ? Math.Clamp(initialRatio, 0f, 1f) : 0.5f;
        return true;
    }

    public int UpdateSplitRatio(float ratio)
    {
        if (!IsSplitOpen)
            return 0;

        SplitRatio = float.IsFinite(ratio) ? Math.Clamp(ratio, 0f, 1f) : 0f;
        return ComputeSplitAmount(SplitIdentity.Stack, SplitRatio);
    }

    public void CancelSplit()
    {
        IsSplitOpen = false;
        SplitSource = InventorySlotSource.None;
        SplitSlot = -1;
        SplitIdentity = default;
        SplitContextToken = 0;
        SplitRatio = 0.5f;
    }

    public bool ConfirmSplit(
        int currentContextToken,
        Func<InventorySlotSource, int, InventoryItemIdentity> probe,
        out int splitAmount,
        out int remainingAmount)
    {
        splitAmount = 0;
        remainingAmount = 0;
        if (!IsSplitOpen || SplitContextToken != currentContextToken || !CanSplitStack(SplitIdentity))
        {
            CancelSplit();
            return false;
        }

        InventoryItemIdentity live = probe(SplitSource, SplitSlot);
        bool matches = live == SplitIdentity;
        int amount = ComputeSplitAmount(SplitIdentity.Stack, SplitRatio);
        int total = SplitIdentity.Stack;
        CancelSplit();

        if (!matches || amount < 1 || amount >= total)
            return false;

        splitAmount = amount;
        remainingAmount = total - amount;
        return true;
    }

    public bool IsTrashConfirmOpen { get; private set; }
    public InventorySlotSource TrashSource { get; private set; } = InventorySlotSource.None;
    public int TrashSlot { get; private set; } = -1;
    public InventoryItemIdentity TrashIdentity { get; private set; }
    public int TrashContextToken { get; private set; }

    public bool RequestTrash(
        int contextToken,
        InventorySlotSource source,
        int slotIndex,
        in InventoryItemIdentity identity,
        out string blockMessage)
    {
        blockMessage = string.Empty;
        if (source != InventorySlotSource.MainInventory || slotIndex < 0 || identity.IsEmpty)
        {
            CancelTrash();
            return false;
        }

        if (!CanTrashItem(identity.Favorited))
        {
            CancelTrash();
            blockMessage = "Remova a estrela para descartar este item.";
            return false;
        }

        CancelSplit();
        IsTrashConfirmOpen = true;
        TrashContextToken = contextToken;
        TrashSource = source;
        TrashSlot = slotIndex;
        TrashIdentity = identity;
        return true;
    }

    public void CancelTrash()
    {
        IsTrashConfirmOpen = false;
        TrashSource = InventorySlotSource.None;
        TrashSlot = -1;
        TrashIdentity = default;
        TrashContextToken = 0;
    }

    public bool ConfirmTrash(
        int currentContextToken,
        Func<InventorySlotSource, int, InventoryItemIdentity> probe,
        out InventorySlotSource confirmedSource,
        out int confirmedSlot,
        out string blockMessage)
    {
        confirmedSource = TrashSource;
        confirmedSlot = TrashSlot;
        blockMessage = string.Empty;

        if (!IsTrashConfirmOpen || TrashContextToken != currentContextToken || TrashIdentity.IsEmpty)
        {
            CancelTrash();
            return false;
        }

        InventoryItemIdentity live = probe(TrashSource, TrashSlot);
        InventoryItemIdentity expected = TrashIdentity;
        CancelTrash();

        if (!CanTrashItem(live.Favorited))
        {
            blockMessage = "Remova a estrela para descartar este item.";
            return false;
        }

        if (live != expected)
        {
            blockMessage = "O item mudou. Confira a seleção.";
            return false;
        }

        return true;
    }

    public bool ReconcileAfterSort(Func<InventorySlotSource, int, InventoryItemIdentity> probe, int mainSlotCount = 50)
    {
        CancelDrag();
        CancelSplit();
        CancelTrash();

        if (SelectedSource != InventorySlotSource.MainInventory || SelectedSlot < 0 || SelectedIdentity.IsEmpty)
        {
            ClearSelection();
            return false;
        }

        int matches = 0;
        for (int i = 0; i < mainSlotCount; i++)
        {
            InventoryItemIdentity candidate = probe(InventorySlotSource.MainInventory, i);
            if (SelectedIdentity.MatchesItem(candidate))
            {
                matches++;
                if (matches > 1)
                {
                    ClearSelection();
                    return false;
                }
            }
        }

        InventoryItemIdentity atSelected = probe(InventorySlotSource.MainInventory, SelectedSlot);
        if (atSelected != SelectedIdentity)
        {
            ClearSelection();
            return false;
        }

        return true;
    }

    public static bool ShouldCraftRepeat(long holdDurationMs, long lastCraftMs, long nowMs, long repeatIntervalMs = 120)
    {
        if (holdDurationMs < 350)
            return false;

        return (nowMs - lastCraftMs) >= repeatIntervalMs;
    }
}

public sealed class CraftingHoldState
{
    private long? _fingerId;
    private int _contextToken;
    private int _recipeIndex = -1;
    private int _resultItemType;
    private long _pressStartMs;
    private long _lastCraftMs;
    private bool _hasRepeated;

    public bool IsPressing => _fingerId.HasValue && _recipeIndex >= 0;
    public long? FingerId => _fingerId;
    public int RecipeIndex => _recipeIndex;

    public void BeginPress(long fingerId, int contextToken, int recipeIndex, int resultItemType, long nowMs)
    {
        if (recipeIndex < 0 || resultItemType <= 0)
        {
            Stop();
            return;
        }

        _fingerId = fingerId;
        _contextToken = contextToken;
        _recipeIndex = recipeIndex;
        _resultItemType = resultItemType;
        _pressStartMs = nowMs;
        _lastCraftMs = nowMs;
        _hasRepeated = false;
    }

    public bool StepHold(
        long nowMs,
        bool isInsideTarget,
        int currentContextToken,
        int currentRecipeIndex,
        bool isRecipeAvailable,
        out bool shouldCraftNow)
    {
        shouldCraftNow = false;
        if (!IsPressing || !isInsideTarget || !isRecipeAvailable ||
            currentContextToken != _contextToken || currentRecipeIndex != _recipeIndex)
        {
            Stop();
            return false;
        }

        long holdDurationMs = Math.Max(0, nowMs - _pressStartMs);
        if (!_hasRepeated)
        {
            if (holdDurationMs < 350)
                return false;

            _hasRepeated = true;
            _lastCraftMs = nowMs;
            shouldCraftNow = true;
            return true;
        }

        if (!MobileInventoryState.ShouldCraftRepeat(holdDurationMs, _lastCraftMs, nowMs, 120))
            return false;

        _lastCraftMs = nowMs;
        shouldCraftNow = true;
        return true;
    }

    public bool OnUp(
        long fingerId,
        bool isInsideTarget,
        int currentContextToken,
        int currentRecipeIndex,
        bool isRecipeAvailable,
        out bool shouldCraftNow)
    {
        shouldCraftNow = false;
        if (!IsPressing || _fingerId != fingerId)
            return false;

        bool canCraftShortTap = !_hasRepeated &&
            isInsideTarget &&
            isRecipeAvailable &&
            currentContextToken == _contextToken &&
            currentRecipeIndex == _recipeIndex;

        Stop();
        if (!canCraftShortTap)
            return false;

        shouldCraftNow = true;
        return true;
    }

    public void Cancel(long? fingerId = null)
    {
        if (!fingerId.HasValue || _fingerId == fingerId.Value)
            Stop();
    }

    public void Stop()
    {
        _fingerId = null;
        _contextToken = 0;
        _recipeIndex = -1;
        _resultItemType = 0;
        _pressStartMs = 0;
        _lastCraftMs = 0;
        _hasRepeated = false;
    }
}

public enum TradeOperation
{
    Buy = 0,
    Sell = 1
}

public enum TradeGuardResult
{
    Rejected = 0,
    ExecuteNow = 1,
    ArmedNeedsSecondTap = 2
}

public readonly record struct TradeSelection(
    int VendorId,
    int ContextToken,
    TradeOperation Operation,
    int SlotIndex,
    InventoryItemIdentity Item,
    int Quantity,
    int CurrencyId,
    long TotalPriceCopper)
{
    public bool IsValid =>
        ContextToken > 0 &&
        SlotIndex >= 0 &&
        !Item.IsEmpty &&
        Quantity > 0 &&
        TotalPriceCopper >= 0;
}

public sealed class HighValueTradeGuard
{
    public long ThresholdCopper { get; set; } = 10000; // 1 Gold default
    public TradeSelection? ArmedSelection { get; private set; }
    public bool IsArmed => ArmedSelection.HasValue;

    public static bool TryComputeTotalPriceCopper(long unitPriceCopper, int quantity, out long totalCopper)
    {
        totalCopper = 0;
        if (unitPriceCopper < 0 || quantity <= 0)
            return false;

        try
        {
            totalCopper = checked(unitPriceCopper * quantity);
            return true;
        }
        catch (OverflowException)
        {
            totalCopper = 0;
            return false;
        }
    }

    public TradeGuardResult EvaluateTap(
        in TradeSelection selection,
        bool hasSufficientFunds,
        bool hasDestinationSpace)
    {
        if (!selection.IsValid || !hasSufficientFunds || !hasDestinationSpace)
        {
            Reset();
            return TradeGuardResult.Rejected;
        }

        if (selection.TotalPriceCopper < ThresholdCopper)
        {
            Reset();
            return TradeGuardResult.ExecuteNow;
        }

        if (ArmedSelection.HasValue && ArmedSelection.Value == selection)
        {
            Reset();
            return TradeGuardResult.ExecuteNow;
        }

        ArmedSelection = selection;
        return TradeGuardResult.ArmedNeedsSecondTap;
    }

    public bool Revalidate(
        in TradeSelection currentSelection,
        bool hasSufficientFunds,
        bool hasDestinationSpace)
    {
        bool ok = ArmedSelection.HasValue &&
            ArmedSelection.Value == currentSelection &&
            currentSelection.IsValid &&
            hasSufficientFunds &&
            hasDestinationSpace;

        Reset();
        return ok;
    }

    public void Reset() => ArmedSelection = null;
}

public sealed class InertialScrollPhysics
{
    public float Position { get; private set; }
    public float Velocity { get; private set; }

    public void SetVelocity(float velocity) => Velocity = velocity;

    public void SetPosition(float position, float minPosition, float maxPosition)
    {
        Position = Math.Clamp(position, minPosition, Math.Max(minPosition, maxPosition));
    }

    public void Reset()
    {
        Position = 0f;
        Velocity = 0f;
    }

    public float Step(float dtSeconds, float minPosition, float maxPosition, float friction = 6.0f)
    {
        Position += Velocity * dtSeconds;
        Velocity *= MathF.Exp(-friction * Math.Max(0f, dtSeconds));
        if (MathF.Abs(Velocity) < 0.5f)
            Velocity = 0f;

        float clamped = Math.Clamp(Position, minPosition, Math.Max(minPosition, maxPosition));
        if (clamped != Position)
        {
            Position = clamped;
            Velocity = 0f;
        }

        return Position;
    }
}

public enum MenuScreenKind
{
    Unknown = 0,
    ClassicTitle = 1,
    CharacterSelect = 2,
    WorldSelect = 3,
    WorldLoad = 4,
    Creation = 5,
    OtherUiState = 6
}

public sealed class MenuTapTracker
{
    private long? _activeFingerId;
    private string _pressedId = string.Empty;
    private int _contextToken;
    private float _downX;
    private float _downY;
    private bool _dragged;

    public bool IsTracking => _activeFingerId.HasValue;
    public string ActiveId => _activeFingerId.HasValue && !_dragged ? _pressedId : string.Empty;

    public void OnDown(long fingerId, string targetId, float x, float y, int contextToken)
    {
        _activeFingerId = fingerId;
        _pressedId = targetId ?? string.Empty;
        _contextToken = contextToken;
        _downX = x;
        _downY = y;
        _dragged = false;
    }

    public bool OnMove(long fingerId, float x, float y, float dragThresholdPx)
    {
        if (_activeFingerId != fingerId)
            return false;

        if (!_dragged)
        {
            float dx = x - _downX;
            float dy = y - _downY;
            if ((dx * dx + dy * dy) > dragThresholdPx * dragThresholdPx)
                _dragged = true;
        }

        return _dragged;
    }

    public bool OnUp(long fingerId, string? currentHitId, int contextToken, out string confirmedId)
    {
        confirmedId = string.Empty;
        if (_activeFingerId != fingerId)
            return false;

        bool valid = !_dragged &&
            contextToken == _contextToken &&
            !string.IsNullOrEmpty(_pressedId) &&
            string.Equals(_pressedId, currentHitId, StringComparison.Ordinal);

        if (valid)
            confirmedId = _pressedId;

        Reset();
        return valid;
    }

    public void OnCancel(long? fingerId = null)
    {
        if (!fingerId.HasValue || _activeFingerId == fingerId.Value)
            Reset();
    }

    public void Reset()
    {
        _activeFingerId = null;
        _pressedId = string.Empty;
        _contextToken = 0;
        _downX = 0f;
        _downY = 0f;
        _dragged = false;
    }
}

public readonly record struct MenuEntrySlot(int Index, RectF DrawRect, RectF HitRect);

public readonly record struct MenuTitleLayout(
    RectF ColumnViewport,
    IReadOnlyList<MenuEntrySlot> Entries,
    float MaxScroll,
    float TextScale);

public readonly record struct SelectPanelItemSlot(
    int Index,
    RectF DrawRect,
    RectF HitRect,
    RectF PlayHitRect,
    RectF DeleteHitRect);

public readonly record struct SelectPanelLayout(
    RectF PanelRect,
    RectF TitlePlaqueRect,
    RectF ListViewport,
    RectF BackButtonRect,
    RectF CreateButtonRect,
    IReadOnlyList<SelectPanelItemSlot> Items,
    float MaxScroll,
    float TextScale,
    float ButtonTextScale);

public readonly record struct WorldLoadSnapshot(
    bool IsGenerating,
    string StageMessage,
    float? OverallProgress,
    float? StageProgress,
    string TipText,
    bool HasErrorOrCancel);

public readonly record struct WorldLoadLayout(
    RectF PanelRect,
    RectF StageTextRect,
    RectF? OverallBarRect,
    RectF? StageBarRect,
    RectF? TipTextRect,
    RectF CancelButtonRect,
    float TextScale,
    float ButtonTextScale);

public readonly record struct SelectCardActionSlots(
    RectF PortraitRect,
    RectF ContentTextRect,
    RectF PlayRect,
    RectF FavoriteRect,
    RectF CloudRect,
    RectF RenameRect,
    RectF SeedRect,
    RectF DeleteRect);

public readonly record struct CreationScreenLayout(
    RectF PanelRect,
    RectF TitlePlaqueRect,
    RectF PreviewRect,
    RectF NameButtonRect,
    RectF RandomButtonRect,
    RectF SecondaryInputRect,
    IReadOnlyList<RectF> OptionButtons,
    RectF SlidersAreaRect,
    RectF BackButtonRect,
    RectF CreateButtonRect,
    float TextScale,
    float ButtonTextScale);

public static class SettingsSliderMath
{
    public static float NormalizedProgress(float value, float min, float max)
    {
        if (!float.IsFinite(value) || !float.IsFinite(min) || !float.IsFinite(max) || max <= min)
            return 0f;

        return Math.Clamp((value - min) / (max - min), 0f, 1f);
    }

    public static float ValueFromDragX(float trackX, float trackWidth, float pointerX, float min, float max, float step)
    {
        if (!float.IsFinite(trackX) || !float.IsFinite(trackWidth) || !float.IsFinite(pointerX) ||
            !float.IsFinite(min) || !float.IsFinite(max) || max <= min || trackWidth <= 0f)
        {
            return float.IsFinite(min) ? min : 0f;
        }

        float t = Math.Clamp((pointerX - trackX) / trackWidth, 0f, 1f);
        float raw = min + t * (max - min);
        if (float.IsFinite(step) && step > 0f)
        {
            float snapped = min + MathF.Round((raw - min) / step) * step;
            return Math.Clamp(snapped, min, max);
        }

        return Math.Clamp(raw, min, max);
    }
}

public static class MobileMenuLayout
{
    public const float TitleStep576 = 108f;
    public const float MinTouchSize = 44f;

    public static float ComputeMenuTextScale(float viewportHeight)
    {
        if (!float.IsFinite(viewportHeight) || viewportHeight <= 0f)
            return 1f;

        return Math.Clamp(viewportHeight / 576f, 0.5f, 3.0f);
    }

    public static RectF ClipToViewport(RectF rect, RectF viewport)
    {
        float x1 = MathF.Max(rect.X, viewport.X);
        float y1 = MathF.Max(rect.Y, viewport.Y);
        float x2 = MathF.Min(rect.Right, viewport.Right);
        float y2 = MathF.Min(rect.Bottom, viewport.Bottom);
        return new RectF(x1, y1, MathF.Max(0f, x2 - x1), MathF.Max(0f, y2 - y1));
    }

    public static MenuTitleLayout ComputeTitleLayout(
        RectF safeArea,
        float viewportHeight,
        float responsiveScale,
        int itemCount,
        float scrollOffset,
        int focusedIndex = -1)
    {
        float s = Math.Max(0.5f, responsiveScale);
        float textScale = ComputeMenuTextScale(viewportHeight);
        float topY = safeArea.Y + safeArea.Height * 0.28f;
        float bottomY = safeArea.Bottom - 24f * s;
        float vpHeight = MathF.Max(MinTouchSize * s, bottomY - topY);
        float colWidth = MathF.Min(safeArea.Width - 32f * s, 560f * s);
        float colX = safeArea.X + (safeArea.Width - colWidth) * 0.5f;
        var viewport = new RectF(colX, topY, colWidth, vpHeight);

        if (itemCount <= 0)
            return new MenuTitleLayout(viewport, Array.Empty<MenuEntrySlot>(), 0f, textScale);

        float step = MathF.Max(MinTouchSize * s, TitleStep576 * s);
        float itemHeight = MathF.Max(MinTouchSize * s, step - 12f * s);
        float contentHeight = itemCount * step;
        float maxScroll = MathF.Max(0f, contentHeight - vpHeight);

        float effectiveScroll = Math.Clamp(scrollOffset, 0f, maxScroll);
        if (focusedIndex >= 0 && focusedIndex < itemCount && maxScroll > 0f)
        {
            float itemTop = focusedIndex * step;
            float itemBottom = itemTop + itemHeight;
            if (itemTop < effectiveScroll)
                effectiveScroll = itemTop;
            else if (itemBottom > effectiveScroll + vpHeight)
                effectiveScroll = Math.Clamp(itemBottom - vpHeight, 0f, maxScroll);
        }

        var entries = new List<MenuEntrySlot>(itemCount);
        for (int i = 0; i < itemCount; i++)
        {
            float y = topY + i * step - effectiveScroll;
            var rawRect = new RectF(colX, y, colWidth, itemHeight);
            RectF clipped = ClipToViewport(rawRect, viewport);
            if (clipped.Width > 0f && clipped.Height > 0f)
                entries.Add(new MenuEntrySlot(i, rawRect, clipped));
        }

        return new MenuTitleLayout(viewport, entries, maxScroll, textScale);
    }

    public static SelectPanelLayout ComputeSelectPanelLayout(
        RectF safeArea,
        float viewportHeight,
        float responsiveScale,
        int itemCount,
        float scrollOffset)
    {
        float s = Math.Max(0.5f, responsiveScale);
        float textScale = ComputeMenuTextScale(viewportHeight);
        float buttonScale = textScale * (20f / 28f);

        float plaqueH = MathF.Max(MinTouchSize * s, 48f * s);
        float topOffset = plaqueH * 0.55f;
        float panelW = MathF.Min(952f * s, safeArea.Width);
        float panelH = MathF.Min(888f * s, MathF.Max(MinTouchSize * 4f * s, safeArea.Height - topOffset));
        float panelX = safeArea.X + (safeArea.Width - panelW) * 0.5f;
        float panelY = safeArea.Y + topOffset + MathF.Max(0f, (safeArea.Height - topOffset - panelH) * 0.5f);
        var panelRect = new RectF(panelX, panelY, panelW, panelH);

        float plaqueW = MathF.Min(panelW * 0.6f, 420f * s);
        var titlePlaqueRect = new RectF(
            panelX + (panelW - plaqueW) * 0.5f,
            panelY - plaqueH * 0.48f,
            plaqueW,
            plaqueH);

        float pad = 20f * s;
        float footerBtnH = MathF.Max(MinTouchSize * s, 52f * s);
        float footerH = footerBtnH + 16f * s;
        float footerY = panelRect.Bottom - footerBtnH - 12f * s;

        float backW = MathF.Min(panelW * 0.36f, MathF.Max(140f * s, MinTouchSize * s));
        float createW = MathF.Min(panelW * 0.48f, MathF.Max(220f * s, MinTouchSize * s));
        var backBtnRect = new RectF(panelX + pad, footerY, backW, footerBtnH);
        var createBtnRect = new RectF(panelRect.Right - pad - createW, footerY, createW, footerBtnH);

        float listTop = panelY + plaqueH * 0.55f + 12f * s;
        float listBottom = panelRect.Bottom - footerH - 8f * s;
        float listHeight = MathF.Max(MinTouchSize * s, listBottom - listTop);
        var listViewport = new RectF(panelX + pad, listTop, MathF.Max(MinTouchSize * s, panelW - pad * 2f), listHeight);

        if (itemCount <= 0)
        {
            return new SelectPanelLayout(
                panelRect,
                titlePlaqueRect,
                listViewport,
                backBtnRect,
                createBtnRect,
                Array.Empty<SelectPanelItemSlot>(),
                0f,
                textScale,
                buttonScale);
        }

        float cardH = MathF.Max(MinTouchSize * s * 2.2f, 132f * s);
        float gap = 10f * s;
        float step = cardH + gap;
        float contentHeight = itemCount * cardH + Math.Max(0, itemCount - 1) * gap;
        float maxScroll = MathF.Max(0f, contentHeight - listHeight);
        float effectiveScroll = Math.Clamp(scrollOffset, 0f, maxScroll);

        float iconBtn = MathF.Max(MinTouchSize * s, 46f * s);
        float btnGap = 6f * s;
        float btnYOffset = cardH - iconBtn - 8f * s;

        var items = new List<SelectPanelItemSlot>(itemCount);
        for (int i = 0; i < itemCount; i++)
        {
            float y = listTop + i * step - effectiveScroll;
            var drawRect = new RectF(listViewport.X, y, listViewport.Width, cardH);
            RectF hitRect = ClipToViewport(drawRect, listViewport);
            if (hitRect.Width <= 0f || hitRect.Height <= 0f)
                continue;

            float btnY = y + btnYOffset;
            float portraitSize = MathF.Max(iconBtn, cardH - 18f * s);
            float stripStartX = drawRect.X + 10f * s + portraitSize + 12f * s;
            var rawPlay = new RectF(stripStartX, btnY, iconBtn, iconBtn);
            var rawDelete = new RectF(drawRect.Right - 10f * s - iconBtn, btnY, iconBtn, iconBtn);

            RectF playHit = ClipToViewport(rawPlay, listViewport);
            RectF deleteHit = ClipToViewport(rawDelete, listViewport);

            items.Add(new SelectPanelItemSlot(i, drawRect, hitRect, playHit, deleteHit));
        }

        return new SelectPanelLayout(
            panelRect,
            titlePlaqueRect,
            listViewport,
            backBtnRect,
            createBtnRect,
            items,
            maxScroll,
            textScale,
            buttonScale);
    }

    public static SelectCardActionSlots ComputeSelectCardActions(
        SelectPanelItemSlot slot,
        bool isWorld,
        float responsiveScale,
        RectF viewport)
    {
        float s = Math.Max(0.5f, responsiveScale);
        RectF draw = slot.DrawRect;
        float pad = 10f * s;
        float iconSize = MathF.Max(MinTouchSize * s, 46f * s);
        float gap = 6f * s;

        float portraitSize = MathF.Min(MathF.Max(MinTouchSize * s, draw.Height - pad * 1.8f), 96f * s);
        var rawPortrait = new RectF(draw.X + pad, draw.Y + (draw.Height - portraitSize) * 0.5f, portraitSize, portraitSize);

        float rightX = rawPortrait.Right + 12f * s;
        float contentW = MathF.Max(44f * s, draw.Right - rightX - pad);
        float btnY = draw.Bottom - iconSize - 8f * s;
        float textH = MathF.Max(24f * s, btnY - draw.Y - 8f * s);
        var rawText = new RectF(rightX, draw.Y + 6f * s, contentW, textH);

        var rawPlay = new RectF(rightX, btnY, iconSize, iconSize);
        var rawFav = new RectF(rawPlay.Right + gap, btnY, iconSize, iconSize);
        var rawCloud = new RectF(rawFav.Right + gap, btnY, iconSize, iconSize);
        var rawRename = new RectF(rawCloud.Right + gap, btnY, iconSize, iconSize);
        var rawSeed = isWorld
            ? new RectF(rawRename.Right + gap, btnY, iconSize, iconSize)
            : default;
        var rawDelete = new RectF(draw.Right - pad - iconSize, btnY, iconSize, iconSize);

        return new SelectCardActionSlots(
            ClipToViewport(rawPortrait, viewport),
            ClipToViewport(rawText, viewport),
            ClipToViewport(rawPlay, viewport),
            ClipToViewport(rawFav, viewport),
            ClipToViewport(rawCloud, viewport),
            ClipToViewport(rawRename, viewport),
            isWorld ? ClipToViewport(rawSeed, viewport) : default,
            ClipToViewport(rawDelete, viewport));
    }

    public static CreationScreenLayout ComputeCreationLayout(
        RectF safeArea,
        float viewportHeight,
        float responsiveScale,
        bool isWorldCreation)
    {
        float s = Math.Max(0.5f, responsiveScale);
        float textScale = ComputeMenuTextScale(viewportHeight);
        float buttonScale = textScale * (20f / 28f);

        float plaqueH = MathF.Max(MinTouchSize * s, 48f * s);
        float topOffset = plaqueH * 0.55f;
        float panelW = MathF.Min(952f * s, safeArea.Width);
        float panelH = MathF.Min(888f * s, MathF.Max(MinTouchSize * 5f * s, safeArea.Height - topOffset));
        float panelX = safeArea.X + (safeArea.Width - panelW) * 0.5f;
        float panelY = safeArea.Y + topOffset + MathF.Max(0f, (safeArea.Height - topOffset - panelH) * 0.5f);
        var panelRect = new RectF(panelX, panelY, panelW, panelH);

        float plaqueW = MathF.Min(panelW * 0.62f, 440f * s);
        var titlePlaqueRect = new RectF(
            panelX + (panelW - plaqueW) * 0.5f,
            panelY - plaqueH * 0.48f,
            plaqueW,
            plaqueH);

        float pad = 20f * s;
        float btnH = MathF.Max(MinTouchSize * s, 52f * s);
        float footerY = panelRect.Bottom - btnH - 12f * s;
        float backW = MathF.Min(panelW * 0.36f, MathF.Max(140f * s, MinTouchSize * s));
        float createW = MathF.Min(panelW * 0.44f, MathF.Max(200f * s, MinTouchSize * s));
        var backRect = new RectF(panelX + pad, footerY, backW, btnH);
        var createRect = new RectF(panelRect.Right - pad - createW, footerY, createW, btnH);

        float bodyTop = panelY + plaqueH * 0.55f + 12f * s;
        float bodyBottom = footerY - 12f * s;
        float bodyH = MathF.Max(MinTouchSize * 2f * s, bodyBottom - bodyTop);
        float innerW = MathF.Max(MinTouchSize * 2f * s, panelW - pad * 2f);
        float gap = 10f * s;

        float previewW = Math.Clamp(innerW * 0.24f, 110f * s, 210f * s);
        var previewRect = new RectF(panelX + pad, bodyTop, previewW, MathF.Min(bodyH, 240f * s));

        float rightX = previewRect.Right + 14f * s;
        float rightW = MathF.Max(MinTouchSize * 2f * s, panelRect.Right - pad - rightX);

        float randomW = MathF.Min(rightW * 0.34f, MathF.Max(130f * s, MinTouchSize * s));
        float nameW = MathF.Max(MinTouchSize * s, rightW - randomW - gap);
        var nameRect = new RectF(rightX, bodyTop, nameW, btnH);
        var randomRect = new RectF(nameRect.Right + gap, bodyTop, randomW, btnH);

        float row2Y = nameRect.Bottom + gap;
        var secondaryRect = new RectF(rightX, row2Y, rightW, btnH);

        var optionButtons = new List<RectF>(isWorldCreation ? 3 : 4);
        float row3Y = secondaryRect.Bottom + gap;
        if (isWorldCreation)
        {
            float optW = (rightW - gap * 2f) / 3f;
            for (int i = 0; i < 3; i++)
                optionButtons.Add(new RectF(rightX + i * (optW + gap), row3Y, MathF.Max(MinTouchSize * s, optW), btnH));

            return new CreationScreenLayout(
                panelRect,
                titlePlaqueRect,
                previewRect,
                nameRect,
                randomRect,
                secondaryRect,
                optionButtons,
                default,
                backRect,
                createRect,
                textScale,
                buttonScale);
        }

        // Character creation: Difficulty + Hair + Style + Color Part buttons, then RGB sliders area below
        float optW2 = (rightW - gap) * 0.5f;
        optionButtons.Add(new RectF(rightX, row3Y, optW2, btnH)); // Difficulty
        optionButtons.Add(new RectF(rightX + optW2 + gap, row3Y, optW2, btnH)); // Color Part
        float row4Y = row3Y + btnH + gap;
        optionButtons.Add(new RectF(rightX, row4Y, optW2, btnH)); // Style
        optionButtons.Add(new RectF(rightX + optW2 + gap, row4Y, optW2, btnH)); // Hair

        float slidersTop = MathF.Max(previewRect.Bottom + gap, row4Y + btnH + gap);
        float slidersH = MathF.Max(0f, bodyBottom - slidersTop);
        var slidersRect = new RectF(panelX + pad, slidersTop, innerW, slidersH);

        return new CreationScreenLayout(
            panelRect,
            titlePlaqueRect,
            previewRect,
            nameRect,
            randomRect,
            secondaryRect,
            optionButtons,
            slidersRect,
            backRect,
            createRect,
            textScale,
            buttonScale);
    }

    public static WorldLoadLayout ComputeWorldLoadLayout(
        RectF safeArea,
        float viewportHeight,
        float responsiveScale,
        in WorldLoadSnapshot snapshot)
    {
        float s = Math.Max(0.5f, responsiveScale);
        float textScale = ComputeMenuTextScale(viewportHeight);
        float buttonScale = textScale * (20f / 28f);

        float panelW = MathF.Min(952f * s, safeArea.Width);
        float panelH = MathF.Min(640f * s, safeArea.Height);
        float panelX = safeArea.X + (safeArea.Width - panelW) * 0.5f;
        float panelY = safeArea.Y + (safeArea.Height - panelH) * 0.5f;
        var panelRect = new RectF(panelX, panelY, panelW, panelH);

        float cancelH = MathF.Max(MinTouchSize * s, 52f * s);
        float cancelW = MathF.Min(panelW * 0.45f, MathF.Max(180f * s, MinTouchSize * s));
        var cancelRect = new RectF(
            panelX + (panelW - cancelW) * 0.5f,
            panelRect.Bottom - cancelH - 16f * s,
            cancelW,
            cancelH);

        float tipH = !string.IsNullOrWhiteSpace(snapshot.TipText) ? 44f * s : 0f;
        RectF? tipRect = tipH > 0f
            ? new RectF(panelX + 24f * s, cancelRect.Y - tipH - 12f * s, panelW - 48f * s, tipH)
            : null;

        float contentBottom = (tipRect?.Y ?? cancelRect.Y) - 12f * s;
        float centerY = panelY + (contentBottom - panelY) * 0.42f;
        float stageH = MathF.Max(48f * s, 64f * s);
        var stageRect = new RectF(panelX + 24f * s, centerY - stageH * 0.5f, panelW - 48f * s, stageH);

        RectF? overallBar = null;
        RectF? stageBar = null;
        if (!snapshot.HasErrorOrCancel)
        {
            float barW = panelW * 0.55f;
            float barH = MathF.Max(16f * s, 24f * s);
            float barX = panelX + (panelW - barW) * 0.5f;
            float nextBarY = stageRect.Bottom + 16f * s;

            if (snapshot.OverallProgress.HasValue && nextBarY + barH <= contentBottom)
            {
                overallBar = new RectF(barX, nextBarY, barW, barH);
                nextBarY += barH + 12f * s;
            }

            if (snapshot.StageProgress.HasValue && nextBarY + barH <= contentBottom)
            {
                stageBar = new RectF(barX, nextBarY, barW, barH);
            }
        }

        return new WorldLoadLayout(
            panelRect,
            stageRect,
            overallBar,
            stageBar,
            tipRect,
            cancelRect,
            textScale,
            buttonScale);
    }
}

public readonly record struct InventoryGridSlot(
    InventorySlotSource Source,
    int SlotIndex,
    int Col,
    int Row,
    RectF Rect);

public sealed record MobileInventoryLayout(
    GridMetrics Grid,
    IReadOnlyList<InventoryGridSlot> MainSlots,
    IReadOnlyList<InventoryGridSlot> CoinSlots,
    IReadOnlyList<InventoryGridSlot> AmmoSlots,
    IReadOnlyList<InventoryGridSlot> ChestSlots,
    IReadOnlyList<InventoryGridSlot> ShopSlots,
    RectF SecondaryPanelRect,
    RectF ActionsRowRect,
    RectF WorldVisibleBottomRect,
    bool PaginateSecondary)
{
    public bool HitTestGrid(PointF pos, out InventorySlotSource source, out int slotIndex)
    {
        for (int i = 0; i < MainSlots.Count; i++)
        {
            if (MainSlots[i].Rect.Contains(pos.X, pos.Y))
            {
                source = MainSlots[i].Source;
                slotIndex = MainSlots[i].SlotIndex;
                return true;
            }
        }

        for (int i = 0; i < CoinSlots.Count; i++)
        {
            if (CoinSlots[i].Rect.Contains(pos.X, pos.Y))
            {
                source = CoinSlots[i].Source;
                slotIndex = CoinSlots[i].SlotIndex;
                return true;
            }
        }

        for (int i = 0; i < AmmoSlots.Count; i++)
        {
            if (AmmoSlots[i].Rect.Contains(pos.X, pos.Y))
            {
                source = AmmoSlots[i].Source;
                slotIndex = AmmoSlots[i].SlotIndex;
                return true;
            }
        }

        for (int i = 0; i < ChestSlots.Count; i++)
        {
            if (ChestSlots[i].Rect.Contains(pos.X, pos.Y))
            {
                source = ChestSlots[i].Source;
                slotIndex = ChestSlots[i].SlotIndex;
                return true;
            }
        }

        for (int i = 0; i < ShopSlots.Count; i++)
        {
            if (ShopSlots[i].Rect.Contains(pos.X, pos.Y))
            {
                source = ShopSlots[i].Source;
                slotIndex = ShopSlots[i].SlotIndex;
                return true;
            }
        }

        source = InventorySlotSource.None;
        slotIndex = -1;
        return false;
    }

    public bool IsInsideGridArea(PointF pos)
    {
        var gridBounds = new RectF(Grid.OriginX, Grid.OriginY, Grid.TotalWidth, Grid.TotalHeight);
        if (gridBounds.Contains(pos.X, pos.Y))
            return true;

        if (CoinSlots.Count > 0 && AmmoSlots.Count > 0)
        {
            float left = CoinSlots[0].Rect.X;
            float top = CoinSlots[0].Rect.Y;
            float right = AmmoSlots[^1].Rect.Right;
            float bottom = AmmoSlots[^1].Rect.Bottom;
            if (new RectF(left, top, right - left, bottom - top).Contains(pos.X, pos.Y))
                return true;
        }

        return false;
    }

    public static MobileInventoryLayout Compute(
        ViewportSnapshot vp,
        RectF safeArea,
        float hudScale,
        float responsiveScale,
        bool isJourneyMode,
        bool hasChest,
        bool hasShop)
    {
        _ = isJourneyMode;

        float s = Math.Max(0.5f, responsiveScale);
        GridMetrics grid = HudLayoutBuilder.ComputeGridMetrics(vp, safeArea, hudScale);

        var mainSlots = new InventoryGridSlot[50];
        for (int col = 0; col < 10; col++)
        {
            for (int row = 0; row < 5; row++)
            {
                int idx = HudLayoutBuilder.SlotIndex(col, row);
                float sx = grid.OriginX + col * grid.Pitch;
                float sy = grid.OriginY + (4 - row) * grid.Pitch;
                mainSlots[idx] = new InventoryGridSlot(
                    InventorySlotSource.MainInventory,
                    idx,
                    col,
                    row,
                    new RectF(sx, sy, grid.CellSize, grid.CellSize));
            }
        }

        float subSize = MathF.Max(grid.MinTactileSize, MathF.Round(grid.CellSize * 0.78f));
        float subPitch = subSize + grid.Gap;
        float coinsX = grid.OriginX + grid.TotalWidth + grid.Gap;
        float ammoX = coinsX + subPitch;

        var coinSlots = new InventoryGridSlot[4];
        var ammoSlots = new InventoryGridSlot[4];
        for (int i = 0; i < 4; i++)
        {
            float sy = grid.OriginY + i * subPitch;
            coinSlots[i] = new InventoryGridSlot(InventorySlotSource.Coins, 50 + i, 10, 4 - i, new RectF(coinsX, sy, subSize, subSize));
            ammoSlots[i] = new InventoryGridSlot(InventorySlotSource.Ammo, 54 + i, 11, 4 - i, new RectF(ammoX, sy, subSize, subSize));
        }

        float secX = ammoX + subPitch + grid.Gap;
        float secW = MathF.Max(0f, safeArea.Right - secX);
        bool paginate = secW < 240f * s;
        var secondaryRect = new RectF(secX, grid.OriginY, secW, grid.TotalHeight);

        IReadOnlyList<InventoryGridSlot> chestSlots = hasChest
            ? BuildSecondaryGrid(InventorySlotSource.Chest, secondaryRect, safeArea, grid, s)
            : Array.Empty<InventoryGridSlot>();
        IReadOnlyList<InventoryGridSlot> shopSlots = hasShop && !hasChest
            ? BuildSecondaryGrid(InventorySlotSource.Shop, secondaryRect, safeArea, grid, s)
            : Array.Empty<InventoryGridSlot>();

        float actionsY = grid.OriginY + grid.TotalHeight + grid.Gap;
        float actionsH = MathF.Max(grid.MinTactileSize, 44f * s);
        var actionsRect = new RectF(grid.OriginX, actionsY, MathF.Max(0f, safeArea.Right - grid.OriginX), actionsH);

        float worldTop = actionsRect.Bottom + grid.Gap;
        float worldH = MathF.Max(0f, safeArea.Bottom - worldTop);
        var worldBottom = new RectF(safeArea.X, worldTop, safeArea.Width, worldH);

        return new MobileInventoryLayout(
            grid,
            mainSlots,
            coinSlots,
            ammoSlots,
            chestSlots,
            shopSlots,
            secondaryRect,
            actionsRect,
            worldBottom,
            paginate);
    }

    private static IReadOnlyList<InventoryGridSlot> BuildSecondaryGrid(
        InventorySlotSource source,
        RectF secondaryRect,
        RectF safeArea,
        GridMetrics grid,
        float s)
    {
        float tabsOffset = MathF.Max(48f, 50f * s);
        float availW = MathF.Max(44f * s, secondaryRect.Width);
        int cols = availW >= (10f * (grid.MinTactileSize + grid.Gap)) ? 10 : 8;
        int rows = cols == 10 ? 4 : 5;
        float cellSize = MathF.Max(grid.MinTactileSize, MathF.Min(grid.CellSize, MathF.Floor((availW - (cols - 1) * grid.Gap) / cols)));
        float pitch = cellSize + grid.Gap;
        float originX = MathF.Min(secondaryRect.X, MathF.Max(safeArea.X, safeArea.Right - cols * pitch));
        float originY = secondaryRect.Y + tabsOffset;

        var result = new InventoryGridSlot[40];
        for (int i = 0; i < 40; i++)
        {
            int col = i % cols;
            int row = i / cols;
            float sx = originX + col * pitch;
            float sy = originY + row * pitch;
            result[i] = new InventoryGridSlot(source, i, col, row, new RectF(sx, sy, cellSize, cellSize));
        }
        return result;
    }

    public static IReadOnlyList<string> WrapTextByWords(string text, float maxWidth, Func<string, float> measureWidth)
    {
        if (string.IsNullOrEmpty(text))
            return Array.Empty<string>();

        float limit = MathF.Max(40f, maxWidth);
        var lines = new List<string>();
        string[] paragraphs = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

        for (int p = 0; p < paragraphs.Length; p++)
        {
            string para = paragraphs[p].Trim();
            if (para.Length == 0)
            {
                lines.Add(string.Empty);
                continue;
            }

            string[] words = para.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string current = string.Empty;

            for (int w = 0; w < words.Length; w++)
            {
                string word = words[w];
                string candidate = current.Length == 0 ? word : $"{current} {word}";
                if (current.Length > 0 && measureWidth(candidate) > limit)
                {
                    lines.Add(current);
                    current = word;
                }
                else
                {
                    current = candidate;
                }
            }

            if (current.Length > 0)
                lines.Add(current);
        }

        return lines;
    }

    public static RectF AnchorSummaryRect(RectF targetSlotRect, float width, float height, RectF safeArea, PointF? fingerPos)
    {
        float w = MathF.Min(MathF.Max(40f, width), MathF.Max(40f, safeArea.Width));
        float h = MathF.Min(MathF.Max(40f, height), MathF.Max(40f, safeArea.Height));
        float pad = 8f;

        // Candidates: right of slot, left of slot, below slot, above slot.
        RectF[] candidates =
        {
            new(targetSlotRect.Right + pad, targetSlotRect.Y, w, h),
            new(targetSlotRect.X - pad - w, targetSlotRect.Y, w, h),
            new(targetSlotRect.X, targetSlotRect.Bottom + pad, w, h),
            new(targetSlotRect.X, targetSlotRect.Y - pad - h, w, h)
        };

        for (int i = 0; i < candidates.Length; i++)
        {
            RectF c = ClampToSafe(candidates[i], safeArea);
            if (!fingerPos.HasValue || !c.Contains(fingerPos.Value.X, fingerPos.Value.Y))
                return c;
        }

        return ClampToSafe(candidates[0], safeArea);
    }

    private static RectF ClampToSafe(RectF rect, RectF safeArea)
    {
        float maxX = MathF.Max(safeArea.X, safeArea.Right - rect.Width);
        float maxY = MathF.Max(safeArea.Y, safeArea.Bottom - rect.Height);
        float x = Math.Clamp(rect.X, safeArea.X, maxX);
        float y = Math.Clamp(rect.Y, safeArea.Y, maxY);
        return new RectF(x, y, rect.Width, rect.Height);
    }
}

public readonly record struct PendingUseRequest(
    InventorySlotSource Source,
    int SlotIndex,
    InventoryItemIdentity Identity,
    int ContextToken);

public sealed class InventoryUseCommand
{
    private long? _downFingerId;
    private int _downContextToken;
    private InventorySlotSource _downSource;
    private int _downSlot = -1;
    private InventoryItemIdentity _downIdentity;
    private bool _dragged;
    private PendingUseRequest? _pending;

    public bool HasPending => _pending.HasValue;

    public static bool CanOfferUseSelected(
        InventorySlotSource source,
        int slotIndex,
        in InventoryItemIdentity identity,
        bool isUsableItem,
        bool isCommonInventory)
    {
        return isCommonInventory
            && source == InventorySlotSource.MainInventory
            && slotIndex >= 0
            && slotIndex < 50
            && !identity.IsEmpty
            && isUsableItem;
    }

    public void BeginDown(
        long fingerId,
        int contextToken,
        InventorySlotSource source,
        int slotIndex,
        in InventoryItemIdentity identity)
    {
        _downFingerId = fingerId;
        _downContextToken = contextToken;
        _downSource = source;
        _downSlot = slotIndex;
        _downIdentity = identity;
        _dragged = false;
    }

    public void MarkDragged(long fingerId)
    {
        if (_downFingerId == fingerId)
            _dragged = true;
    }

    public void Cancel(long? fingerId = null)
    {
        if (!fingerId.HasValue || _downFingerId == fingerId.Value)
        {
            _downFingerId = null;
            _downContextToken = 0;
            _downSource = InventorySlotSource.None;
            _downSlot = -1;
            _downIdentity = default;
            _dragged = false;
        }
    }

    public void ClearPending() => _pending = null;

    public bool TryConfirmOnUp(
        long fingerId,
        bool isUpInsideButton,
        int currentContextToken,
        InventorySlotSource currentSource,
        int currentSlot,
        in InventoryItemIdentity currentIdentity,
        bool isUsableNow,
        out PendingUseRequest request)
    {
        request = default;
        bool valid = _downFingerId == fingerId
            && !_dragged
            && isUpInsideButton
            && _downContextToken == currentContextToken
            && _downSource == InventorySlotSource.MainInventory
            && _downSource == currentSource
            && _downSlot >= 0
            && _downSlot == currentSlot
            && !_downIdentity.IsEmpty
            && _downIdentity.MatchesItem(currentIdentity)
            && isUsableNow;

        Cancel(fingerId);
        if (!valid)
            return false;

        request = new PendingUseRequest(currentSource, currentSlot, currentIdentity, currentContextToken);
        _pending = request;
        return true;
    }

    public bool ConsumePendingUse(
        int currentContextToken,
        Func<InventorySlotSource, int, InventoryItemIdentity> probe,
        out PendingUseRequest request)
    {
        request = default;
        if (!_pending.HasValue)
            return false;

        PendingUseRequest candidate = _pending.Value;
        _pending = null;

        if (candidate.ContextToken != currentContextToken)
            return false;

        InventoryItemIdentity live = probe(candidate.Source, candidate.SlotIndex);
        if (!candidate.Identity.MatchesItem(live))
            return false;

        request = candidate with { Identity = live };
        return true;
    }
}
