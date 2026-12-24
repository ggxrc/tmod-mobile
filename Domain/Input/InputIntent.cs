namespace tModMobile.Domain.Input;

public readonly record struct InputIntent(
    float MoveX,
    float MoveY,
    bool JumpHeld,
    bool JumpPressed,
    bool UseItemHeld,
    float AimX,
    float AimY)
{
    public static InputIntent Empty => default;
}
