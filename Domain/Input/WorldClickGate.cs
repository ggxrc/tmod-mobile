#nullable enable

namespace tModMobile.Domain.Input;

public static class WorldClickGate
{
    public static bool ShouldSuppressMouseLeft(
        bool isTouchMode,
        bool gameplayHudVisible,
        bool aimStickActive,
        bool hasUnclaimedPrimary,
        bool quickTapPending)
    {
        if (!isTouchMode || !gameplayHudVisible)
            return false;

        return !aimStickActive && !hasUnclaimedPrimary && !quickTapPending;
    }
}
