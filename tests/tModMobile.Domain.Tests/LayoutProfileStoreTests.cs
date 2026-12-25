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

    [Fact]
    public void ProfileLayoutApplier_AppliesOffsetsDisablesAndCustomButtons()
    {
        var vp = new tModMobile.Domain.Input.ViewportSnapshot(1280, 720, 1f, 1f, 0f, 0f, 1f);
        var safe = new tModMobile.Domain.Input.RectF(40, 20, 1200, 680);
        HudLayout baseLayout = HudLayoutBuilder.Build(vp, safe, 1f, MovementStickMode.Dynamic, HotbarOrientation.Horizontal, true, 0, false, default);

        var profile = new LayoutProfile { Name = "Combate", ShowCycleProfileButton = true, CycleProfileX = 0.5f, CycleProfileY = 0.1f };
        ControlLayoutOverride jumpOv = profile.GetOrCreateOverride(HudControlId.Jump);
        jumpOv.OffsetX = 30f;
        jumpOv.Scale = 1.5f;
        jumpOv.Opacity = 0.5f;
        profile.CustomButtons.Add(new CustomKeybindButtonSpec
        {
            ModName = "TestMod",
            KeybindName = "Dash",
            Label = "DASH",
            NormalizedX = 0.5f,
            NormalizedY = 0.5f,
            Scale = 1.0f
        });

        AppliedHudLayout applied = ProfileLayoutApplier.Apply(baseLayout, profile, safe, 1f);
        Assert.Equal(baseLayout.Jump.Center.X + 30f, applied.Layout.Jump.Center.X);
        Assert.Equal(baseLayout.Jump.VisualRadius * 1.5f, applied.Layout.Jump.VisualRadius);
        Assert.Equal(0.5f, applied.OpacityMultipliers[HudControlId.Jump]);
        Assert.True(applied.CycleProfile.IsVisible);
        Assert.Single(applied.CustomButtons);

        int hit = ProfileLayoutApplier.HitTestCustomButton(applied.CustomButtons, new tModMobile.Domain.Input.PointF(640, 360));
        Assert.Equal(0, hit);
    }
}
