using tModMobile.Domain.Editor;
using tModMobile.Domain.Hud;
using Xunit;

namespace tModMobile.Domain.Tests;

public class LayoutProfileStoreTests
{
    [Fact]
    public void CreateDefaultCollection_HasFourNamedProfiles()
    {
        LayoutProfileCollection col = LayoutProfileStore.CreateDefaultCollection();
        Assert.Equal(4, col.Profiles.Count);
        Assert.Equal("Combate", col.Profiles[0].Name);
        Assert.Equal("Construção", col.Profiles[1].Name);
        Assert.Equal("Exploração", col.Profiles[2].Name);
        Assert.Equal("Custom", col.Profiles[3].Name);
    }

    [Fact]
    public void JsonRoundTrip_PreservesOverridesAndCustomButtons()
    {
        LayoutProfileCollection col = LayoutProfileStore.CreateDefaultCollection();
        ControlLayoutOverride ov = col.ActiveProfile.GetOrCreateOverride(HudControlId.Jump);
        ov.OffsetX = 12f;
        ov.OffsetY = -8f;
        ov.Scale = 1.4f;
        ov.Opacity = 0.8f;

        col.ActiveProfile.CustomButtons.Add(new CustomKeybindButtonSpec
        {
            ModName = "CalamityMod",
            KeybindName = "Rage",
            Label = "RAGE",
            TriggerMode = KeybindTriggerMode.Hold,
            NormalizedX = 0.8f,
            NormalizedY = 0.4f
        });

        string json = LayoutProfileStore.Serialize(col);
        LayoutProfileCollection restored = LayoutProfileStore.DeserializeOrDefault(json);

        Assert.Equal(4, restored.Profiles.Count);
        ControlLayoutOverride? restoredOv = restored.ActiveProfile.GetOverride(HudControlId.Jump);
        Assert.NotNull(restoredOv);
        Assert.Equal(12f, restoredOv!.OffsetX);
        Assert.Equal(1.4f, restoredOv.Scale);
        Assert.Single(restored.ActiveProfile.CustomButtons);
        Assert.Equal("CalamityMod", restored.ActiveProfile.CustomButtons[0].ModName);
        Assert.Equal(KeybindTriggerMode.Hold, restored.ActiveProfile.CustomButtons[0].TriggerMode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{corrupt json")]
    public void DeserializeOrDefault_ReturnsDefaultsOnInvalidJson(string? input)
    {
        LayoutProfileCollection col = LayoutProfileStore.DeserializeOrDefault(input);
        Assert.Equal(4, col.Profiles.Count);
        Assert.Equal(0, col.ActiveIndex);
    }

    [Fact]
    public void CycleNext_Create_Rename_WorkCorrectly()
    {
        LayoutProfileCollection col = LayoutProfileStore.CreateDefaultCollection();
        Assert.Equal("Construção", col.CycleNext().Name);
        Assert.Equal(1, col.ActiveIndex);

        LayoutProfile added = col.CreateProfile("Boss");
        Assert.Equal("Boss", added.Name);
        Assert.Equal(5, col.Profiles.Count);
        Assert.True(col.RenameProfile(4, "Bosses"));
        Assert.Equal("Bosses", col.Profiles[4].Name);
    }
}
