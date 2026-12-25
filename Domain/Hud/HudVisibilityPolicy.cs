namespace tModMobile.Domain.Hud;

public readonly record struct HudVisibilityContext(
    bool ModEnabled,
    bool IsTouchMode,
    bool GameMenu,
    bool PlayerInventory,
    bool MapFullscreen,
    bool DrawingPlayerChat,
    int TalkNpc,
    int Chest,
    bool InGameUiOpen,
    int NpcShop = 0,
    bool EditorOpen = false);

public static class HudVisibilityPolicy
{
    public static bool ShouldShowGameplayHud(HudVisibilityContext ctx)
    {
        if (!ctx.ModEnabled || !ctx.IsTouchMode)
            return false;

        return !ctx.GameMenu
            && !ctx.PlayerInventory
            && !ctx.MapFullscreen
            && !ctx.DrawingPlayerChat
            && ctx.TalkNpc < 0
            && ctx.Chest == -1
            && !ctx.InGameUiOpen
            && ctx.NpcShop <= 0
            && !ctx.EditorOpen;
    }

    public static bool CanMoveInInventory(HudVisibilityContext ctx)
    {
        if (!ctx.ModEnabled || !ctx.IsTouchMode)
            return false;

        return ctx.PlayerInventory
            && !ctx.GameMenu
            && !ctx.MapFullscreen
            && !ctx.DrawingPlayerChat
            && ctx.TalkNpc < 0
            && ctx.Chest == -1
            && ctx.NpcShop <= 0
            && !ctx.EditorOpen
            && !ctx.InGameUiOpen;
    }
}
