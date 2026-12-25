#nullable enable
using System;

namespace tModMobile.Domain.Screens;

public enum MobileInventoryTab
{
    Inventory = 0,
    Crafting = 1,
    Equipment = 2,
    Housing = 3,
    Bestiary = 4,
    Journey = 5
}

public sealed class MobileInventoryState
{
    public MobileInventoryTab ActiveTab { get; set; } = MobileInventoryTab.Inventory;
    public int SelectedSlot { get; set; } = -1;
    public int ActiveLoadoutIndex { get; set; }
    public string CraftingFilter { get; set; } = "All";

    public static bool CanTrashItem(bool isFavorited) => !isFavorited;

    public static int ComputeSplitAmount(int totalStack, float ratio)
    {
        if (totalStack <= 1)
            return totalStack;

        float clamped = Math.Clamp(ratio, 0f, 1f);
        return Math.Clamp((int)MathF.Round(totalStack * clamped), 1, totalStack - 1);
    }

    public static bool ShouldCraftRepeat(long holdDurationMs, long lastCraftMs, long nowMs, long repeatIntervalMs = 120)
    {
        if (holdDurationMs < 350)
            return false;

        return (nowMs - lastCraftMs) >= repeatIntervalMs;
    }
}

public sealed class HighValueTradeGuard
{
    public int ThresholdCopper { get; set; } = 10000; // 1 Gold default
    private int _armedSlot = -1;

    public bool RequiresSecondTap(int slotIndex, int priceCopper)
    {
        if (priceCopper < ThresholdCopper)
        {
            _armedSlot = -1;
            return false;
        }

        if (_armedSlot == slotIndex)
        {
            _armedSlot = -1;
            return false;
        }

        _armedSlot = slotIndex;
        return true;
    }

    public void Reset() => _armedSlot = -1;
}

public sealed class InertialScrollPhysics
{
    public float Position { get; private set; }
    public float Velocity { get; private set; }

    public void SetVelocity(float velocity) => Velocity = velocity;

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
