namespace tModMobile.Domain.Hud;

public enum MovementStickMode
{
    Dynamic = 0,
    Fixed = 1
}

public enum AimUseMode
{
    ByItemType = 0,
    Global = ByItemType,
    AimOnly = 1,
    AlwaysAimOnly = AimOnly,
    AimAndUse = 2,
    AlwaysAimAndUse = AimAndUse
}

public enum HotbarOrientation
{
    Horizontal = 0,
    Vertical = 1,
    TwoColumns = 2
}

public enum HotbarCorner
{
    TopLeft = 0,
    TopRight = 1,
    BottomLeft = 2,
    BottomRight = 3
}

public enum GrappleMode
{
    AimAndRelease = 0,
    OneTap = 1
}

public enum HudControlId
{
    None = 0,
    MoveStick,
    AimStick,
    Jump,
    Grapple,
    Interact,
    SmartCursor,
    LockOn,
    AimModeToggle,
    AutoSwingToggle,
    QuickHeal,
    QuickMana,
    QuickBuff,
    Mount,
    HotbarSlot0,
    HotbarSlot1,
    HotbarSlot2,
    HotbarSlot3,
    HotbarSlot4,
    HotbarSlot5,
    HotbarSlot6,
    HotbarSlot7,
    HotbarSlot8,
    HotbarSlot9,
    HotbarCollapseToggle,
    ZoomIn,
    ZoomOut,
    MapCloseX,
    CycleProfile,
    Backpack,
    Pause,
    Chat,
    UseItem,
    VanillaMinimap,
    VanillaInfoAccs,
    HotbarGroup
}
