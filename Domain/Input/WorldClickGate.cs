#nullable enable

namespace tModMobile.Domain.Input;

public static class WorldClickGate
{
    public static bool ShouldSuppressMouseLeft(
        bool isTouchMode,
        bool useItemAuthorized,
        bool hasUnclaimedPrimary,
        bool quickTapPending,
        bool uiClickAuthorized = false)
    {
        if (!isTouchMode)
            return false;

        return !useItemAuthorized && !hasUnclaimedPrimary && !quickTapPending && !uiClickAuthorized;
    }
}
