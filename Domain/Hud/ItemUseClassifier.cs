namespace tModMobile.Domain.Hud;

public readonly record struct ItemUseFacts(
    int Type = 0,
    int Damage = 0,
    int Pick = 0,
    int Axe = 0,
    int Hammer = 0,
    int CreateTile = -1,
    int CreateWall = -1,
    int FishingPole = 0,
    bool Channel = false,
    int HealLife = 0,
    int HealMana = 0,
    int BuffType = 0,
    int MountType = -1,
    bool Consumable = false,
    bool IsTorch = false);

public static class ItemUseClassifier
{
    public static AimUseMode ResolveEffectiveMode(AimUseMode configuredOrOverride, ItemUseFacts item)
    {
        if (item.Type <= 0)
            return AimUseMode.AimOnly;

        if (configuredOrOverride is AimUseMode.AimOnly or AimUseMode.AimAndUse)
            return configuredOrOverride;

        if (item.IsTorch ||
            item.HealLife > 0 ||
            item.HealMana > 0 ||
            item.MountType >= 0 ||
            (item.BuffType > 0 && item.Consumable && item.Damage <= 0) ||
            (item.Consumable && item.Damage <= 0 && item.CreateTile < 0 && item.CreateWall < 0))
        {
            return AimUseMode.AimOnly;
        }

        if (item.Pick > 0 ||
            item.Axe > 0 ||
            item.Hammer > 0 ||
            item.Damage > 0 ||
            item.FishingPole > 0 ||
            item.Channel ||
            item.CreateTile >= 0 ||
            item.CreateWall >= 0)
        {
            return AimUseMode.AimAndUse;
        }

        return AimUseMode.AimOnly;
    }
}

public static class WorldTapInteractionPolicy
{
    public static bool CanTapInteractWorld(ItemUseFacts heldItem, AimCursorMode cursorMode)
    {
        if (heldItem.Hammer > 0 || heldItem.CreateWall >= 0)
            return false;

        if (heldItem.Pick > 0 || heldItem.Axe > 0 || heldItem.CreateTile >= 0)
            return cursorMode == AimCursorMode.PrecisionTile;

        return true;
    }
}
