using tModMobile.Domain.Hud;
using Xunit;

namespace tModMobile.Domain.Tests;

public class ItemUseClassifierTests
{
    [Fact]
    public void ByItemType_ClassifiesWeaponsToolsFishingChannelAndBlocks_AsAimAndUse()
    {
        Assert.Equal(AimUseMode.AimAndUse, ItemUseClassifier.ResolveEffectiveMode(
            AimUseMode.ByItemType,
            new ItemUseFacts(Type: 4, Damage: 12, CreateTile: -1, CreateWall: -1, MountType: -1)));

        Assert.Equal(AimUseMode.AimAndUse, ItemUseClassifier.ResolveEffectiveMode(
            AimUseMode.ByItemType,
            new ItemUseFacts(Type: 3509, Pick: 35, CreateTile: -1, CreateWall: -1, MountType: -1)));

        Assert.Equal(AimUseMode.AimAndUse, ItemUseClassifier.ResolveEffectiveMode(
            AimUseMode.ByItemType,
            new ItemUseFacts(Type: 3506, Axe: 7, CreateTile: -1, CreateWall: -1, MountType: -1)));

        Assert.Equal(AimUseMode.AimAndUse, ItemUseClassifier.ResolveEffectiveMode(
            AimUseMode.ByItemType,
            new ItemUseFacts(Type: 3505, Hammer: 45, CreateTile: -1, CreateWall: -1, MountType: -1)));

        Assert.Equal(AimUseMode.AimAndUse, ItemUseClassifier.ResolveEffectiveMode(
            AimUseMode.ByItemType,
            new ItemUseFacts(Type: 2289, FishingPole: 15, CreateTile: -1, CreateWall: -1, MountType: -1)));

        Assert.Equal(AimUseMode.AimAndUse, ItemUseClassifier.ResolveEffectiveMode(
            AimUseMode.ByItemType,
            new ItemUseFacts(Type: 113, Channel: true, CreateTile: -1, CreateWall: -1, MountType: -1)));

        Assert.Equal(AimUseMode.AimAndUse, ItemUseClassifier.ResolveEffectiveMode(
            AimUseMode.ByItemType,
            new ItemUseFacts(Type: 2, CreateTile: 0, CreateWall: -1, MountType: -1, Consumable: true)));

        Assert.Equal(AimUseMode.AimAndUse, ItemUseClassifier.ResolveEffectiveMode(
            AimUseMode.ByItemType,
            new ItemUseFacts(Type: 30, CreateTile: -1, CreateWall: 1, MountType: -1, Consumable: true)));
    }

    [Fact]
    public void ByItemType_ClassifiesConsumableWeapons_AsAimAndUse()
    {
        Assert.Equal(AimUseMode.AimAndUse, ItemUseClassifier.ResolveEffectiveMode(
            AimUseMode.ByItemType,
            new ItemUseFacts(Type: 42, Damage: 12, CreateTile: -1, CreateWall: -1, MountType: -1, Consumable: true)));
    }

    [Fact]
    public void ByItemType_ClassifiesEmptyTorchesPotionsConsumablesAndUnknown_AsAimOnly()
    {
        Assert.Equal(AimUseMode.AimOnly, ItemUseClassifier.ResolveEffectiveMode(
            AimUseMode.ByItemType,
            new ItemUseFacts(Type: 0, CreateTile: -1, CreateWall: -1, MountType: -1)));

        Assert.Equal(AimUseMode.AimOnly, ItemUseClassifier.ResolveEffectiveMode(
            AimUseMode.ByItemType,
            new ItemUseFacts(Type: 8, CreateTile: 4, CreateWall: -1, MountType: -1, Consumable: true, IsTorch: true)));

        Assert.Equal(AimUseMode.AimOnly, ItemUseClassifier.ResolveEffectiveMode(
            AimUseMode.ByItemType,
            new ItemUseFacts(Type: 28, HealLife: 50, CreateTile: -1, CreateWall: -1, MountType: -1, Consumable: true)));

        Assert.Equal(AimUseMode.AimOnly, ItemUseClassifier.ResolveEffectiveMode(
            AimUseMode.ByItemType,
            new ItemUseFacts(Type: 110, HealMana: 50, CreateTile: -1, CreateWall: -1, MountType: -1, Consumable: true)));

        Assert.Equal(AimUseMode.AimOnly, ItemUseClassifier.ResolveEffectiveMode(
            AimUseMode.ByItemType,
            new ItemUseFacts(Type: 292, BuffType: 1, CreateTile: -1, CreateWall: -1, MountType: -1, Consumable: true)));

        Assert.Equal(AimUseMode.AimOnly, ItemUseClassifier.ResolveEffectiveMode(
            AimUseMode.ByItemType,
            new ItemUseFacts(Type: 2350, CreateTile: -1, CreateWall: -1, MountType: -1, Consumable: true)));

        Assert.Equal(AimUseMode.AimOnly, ItemUseClassifier.ResolveEffectiveMode(
            AimUseMode.ByItemType,
            new ItemUseFacts(Type: 9999, CreateTile: -1, CreateWall: -1, MountType: -1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void ByItemType_ClassifiesMountSentinelZeroOrPositive_AsAimOnly(int mountType)
    {
        Assert.Equal(AimUseMode.AimOnly, ItemUseClassifier.ResolveEffectiveMode(
            AimUseMode.ByItemType,
            new ItemUseFacts(Type: 2430, Damage: 0, CreateTile: -1, CreateWall: -1, MountType: mountType)));
    }

    [Fact]
    public void ExplicitOverride_AlwaysWinsOverByItemType()
    {
        var sword = new ItemUseFacts(Type: 4, Damage: 25, CreateTile: -1, CreateWall: -1, MountType: -1);
        var torch = new ItemUseFacts(Type: 8, CreateTile: 4, CreateWall: -1, MountType: -1, Consumable: true, IsTorch: true);

        Assert.Equal(AimUseMode.AimOnly, ItemUseClassifier.ResolveEffectiveMode(AimUseMode.AimOnly, sword));
        Assert.Equal(AimUseMode.AimAndUse, ItemUseClassifier.ResolveEffectiveMode(AimUseMode.AimAndUse, torch));
    }

    [Fact]
    public void EmptyItem_AlwaysResolvesToAimOnly_AndAliasesMatchBaseOrdering()
    {
        var empty = new ItemUseFacts(Type: 0, CreateTile: -1, CreateWall: -1, MountType: -1);
        Assert.Equal(AimUseMode.AimOnly, ItemUseClassifier.ResolveEffectiveMode(AimUseMode.Global, empty));
        Assert.Equal(AimUseMode.AimOnly, ItemUseClassifier.ResolveEffectiveMode(AimUseMode.AlwaysAimOnly, empty));
        Assert.Equal(AimUseMode.AimOnly, ItemUseClassifier.ResolveEffectiveMode(AimUseMode.AlwaysAimAndUse, empty));

        var sword = new ItemUseFacts(Type: 4, Damage: 25, CreateTile: -1, CreateWall: -1, MountType: -1);
        var torch = new ItemUseFacts(Type: 8, CreateTile: 4, CreateWall: -1, MountType: -1, Consumable: true, IsTorch: true);
        Assert.Equal(AimUseMode.AimOnly, ItemUseClassifier.ResolveEffectiveMode(AimUseMode.AlwaysAimOnly, sword));
        Assert.Equal(AimUseMode.AimAndUse, ItemUseClassifier.ResolveEffectiveMode(AimUseMode.AlwaysAimAndUse, torch));
        Assert.Equal(AimUseMode.AimAndUse, ItemUseClassifier.ResolveEffectiveMode(AimUseMode.Global, sword));
    }

    [Fact]
    public void WorldTapInteractionPolicy_FollowsToolHammerWallAndDefaultRules()
    {
        var pickaxe = new ItemUseFacts(Type: 3509, Pick: 35, CreateTile: -1, CreateWall: -1, MountType: -1);
        var axe = new ItemUseFacts(Type: 3506, Axe: 7, CreateTile: -1, CreateWall: -1, MountType: -1);
        var block = new ItemUseFacts(Type: 2, CreateTile: 0, CreateWall: -1, MountType: -1, Consumable: true);
        var hammer = new ItemUseFacts(Type: 3505, Hammer: 45, CreateTile: -1, CreateWall: -1, MountType: -1);
        var wall = new ItemUseFacts(Type: 30, CreateTile: -1, CreateWall: 1, MountType: -1, Consumable: true);
        var sword = new ItemUseFacts(Type: 4, Damage: 25, CreateTile: -1, CreateWall: -1, MountType: -1);
        var empty = new ItemUseFacts(Type: 0, CreateTile: -1, CreateWall: -1, MountType: -1);

        Assert.True(WorldTapInteractionPolicy.CanTapInteractWorld(pickaxe, AimCursorMode.PrecisionTile));
        Assert.False(WorldTapInteractionPolicy.CanTapInteractWorld(pickaxe, AimCursorMode.QuickAim));
        Assert.True(WorldTapInteractionPolicy.CanTapInteractWorld(axe, AimCursorMode.PrecisionTile));
        Assert.False(WorldTapInteractionPolicy.CanTapInteractWorld(axe, AimCursorMode.QuickAim));
        Assert.True(WorldTapInteractionPolicy.CanTapInteractWorld(block, AimCursorMode.PrecisionTile));
        Assert.False(WorldTapInteractionPolicy.CanTapInteractWorld(block, AimCursorMode.QuickAim));

        Assert.False(WorldTapInteractionPolicy.CanTapInteractWorld(hammer, AimCursorMode.PrecisionTile));
        Assert.False(WorldTapInteractionPolicy.CanTapInteractWorld(hammer, AimCursorMode.QuickAim));
        Assert.False(WorldTapInteractionPolicy.CanTapInteractWorld(wall, AimCursorMode.PrecisionTile));
        Assert.False(WorldTapInteractionPolicy.CanTapInteractWorld(wall, AimCursorMode.QuickAim));

        Assert.True(WorldTapInteractionPolicy.CanTapInteractWorld(sword, AimCursorMode.PrecisionTile));
        Assert.True(WorldTapInteractionPolicy.CanTapInteractWorld(sword, AimCursorMode.QuickAim));
        Assert.True(WorldTapInteractionPolicy.CanTapInteractWorld(empty, AimCursorMode.QuickAim));
    }
}
