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

    [Fact]
    public void CanMoveInInventory_AllowsOnlyCommonInventory_EvenWithPassiveModOverlays()
    {
        HudVisibilityContext commonInv = ClearContext() with { PlayerInventory = true };
        Assert.True(HudVisibilityPolicy.CanMoveInInventory(commonInv));
        Assert.False(HudVisibilityPolicy.ShouldShowGameplayHud(commonInv));
    }

    [Theory]
    [InlineData("GameplayNoInventory")]
    [InlineData("ModDisabled")]
    [InlineData("NonTouchMode")]
    [InlineData("GameMenu")]
    [InlineData("MapFullscreen")]
    [InlineData("DrawingPlayerChat")]
    [InlineData("TalkNpc")]
    [InlineData("ChestWorld")]
    [InlineData("ChestPortable")]
    [InlineData("NpcShop")]
    [InlineData("EditorOpen")]
    [InlineData("InGameUiOpen")]
    public void CanMoveInInventory_BlocksAllNonCommonOrModalContexts(string trigger)
    {
        HudVisibilityContext baseInv = ClearContext() with { PlayerInventory = true };
        HudVisibilityContext ctx = trigger switch
        {
            "GameplayNoInventory" => ClearContext(),
            "ModDisabled" => baseInv with { ModEnabled = false },
            "NonTouchMode" => baseInv with { IsTouchMode = false },
            "GameMenu" => baseInv with { GameMenu = true },
            "MapFullscreen" => baseInv with { MapFullscreen = true },
            "DrawingPlayerChat" => baseInv with { DrawingPlayerChat = true },
            "TalkNpc" => baseInv with { TalkNpc = 0 },
            "ChestWorld" => baseInv with { Chest = 0 },
            "ChestPortable" => baseInv with { Chest = -2 },
            "NpcShop" => baseInv with { NpcShop = 1 },
            "EditorOpen" => baseInv with { EditorOpen = true },
            "InGameUiOpen" => baseInv with { InGameUiOpen = true },
            _ => baseInv
        };

        Assert.False(HudVisibilityPolicy.CanMoveInInventory(ctx));
    }
}
