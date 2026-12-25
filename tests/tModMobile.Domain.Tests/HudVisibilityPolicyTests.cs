using tModMobile.Domain.Hud;
using Xunit;

namespace tModMobile.Domain.Tests;

public class HudVisibilityPolicyTests
{
    private static HudVisibilityContext ClearContext() => new(
        ModEnabled: true,
        IsTouchMode: true,
        GameMenu: false,
        PlayerInventory: false,
        MapFullscreen: false,
        DrawingPlayerChat: false,
        TalkNpc: -1,
        Chest: -1,
        InGameUiOpen: false);

    [Fact]
    public void ClearGameplayContext_ShowsHudEvenWithPassiveModOverlays()
    {
        // Passive mod HUD overlays do not populate any of the 7 D-16 modal triggers.
        Assert.True(HudVisibilityPolicy.ShouldShowGameplayHud(ClearContext()));
    }

    [Fact]
    public void ModDisabled_OrNonTouchMode_HidesHud()
    {
        Assert.False(HudVisibilityPolicy.ShouldShowGameplayHud(ClearContext() with { ModEnabled = false }));
        Assert.False(HudVisibilityPolicy.ShouldShowGameplayHud(ClearContext() with { IsTouchMode = false }));
    }

    [Theory]
    [InlineData("GameMenu")]
    [InlineData("PlayerInventory")]
    [InlineData("MapFullscreen")]
    [InlineData("DrawingPlayerChat")]
    [InlineData("TalkNpc")]
    [InlineData("ChestWorld")]
    [InlineData("ChestPortable")]
    [InlineData("InGameUiOpen")]
    public void EachD16Trigger_HidesHudIndividually(string trigger)
    {
        HudVisibilityContext ctx = trigger switch
        {
            "GameMenu" => ClearContext() with { GameMenu = true },
            "PlayerInventory" => ClearContext() with { PlayerInventory = true },
            "MapFullscreen" => ClearContext() with { MapFullscreen = true },
            "DrawingPlayerChat" => ClearContext() with { DrawingPlayerChat = true },
            "TalkNpc" => ClearContext() with { TalkNpc = 0 },
            "ChestWorld" => ClearContext() with { Chest = 0 },
            "ChestPortable" => ClearContext() with { Chest = -2 },
            "InGameUiOpen" => ClearContext() with { InGameUiOpen = true },
            _ => ClearContext()
        };

        Assert.False(HudVisibilityPolicy.ShouldShowGameplayHud(ctx));
    }
}
