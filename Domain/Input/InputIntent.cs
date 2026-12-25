namespace tModMobile.Domain.Input;

public readonly record struct InputIntent(
    float MoveX,
    float MoveY,
    bool JumpHeld,
    bool JumpPressed,
    bool UseItemHeld,
    float AimX,
    float AimY,
    bool MoveLeft = false,
    bool MoveRight = false,
    bool MoveUp = false,
    bool MoveDown = false,
    bool DropPlatformHeld = false,
    bool GrappleFired = false,
    float GrappleAimX = 0f,
    float GrappleAimY = 0f,
    bool InteractPressed = false,
    bool SmartCursorPressed = false,
    bool LockOnPressed = false,
    bool QuickHealPressed = false,
    bool QuickManaPressed = false,
    bool QuickBuffPressed = false,
    bool QuickMountPressed = false,
    int SelectedHotbarSlot = -1,
    bool AutoSwingPulse = false)
{
    public static InputIntent Empty => new(0f, 0f, false, false, false, 0f, 0f, SelectedHotbarSlot: -1);
}
