using System.Collections.Generic;
using tModMobile.Domain.Editor;
using Xunit;

namespace tModMobile.Domain.Tests;

public class ProfileMatcherTests
{
    [Fact]
    public void SelectBestProfileIndex_PrefersExactMatchOverSubsetAndGlobal()
    {
        var profiles = new List<LayoutProfile>
        {
            new() { Name = "Combate", Scope = ProfileScope.Global },
            new() { Name = "Calamity", Scope = ProfileScope.Modpack, LinkedMods = { "CalamityMod" } },
            new() { Name = "Calamity+Overhaul", Scope = ProfileScope.Modpack, LinkedMods = { "CalamityMod", "TerrariaOverhaul" } }
        };

        int idx = ProfileMatcher.SelectBestProfileIndex(profiles, new[] { "CalamityMod", "TerrariaOverhaul" }, 0);
        Assert.Equal(2, idx);
    }

    [Fact]
    public void SelectBestProfileIndex_ExtraQolMod_SelectsLargestCompatibleSubset()
    {
        var profiles = new List<LayoutProfile>
        {
            new() { Name = "Combate", Scope = ProfileScope.Global },
            new() { Name = "Calamity", Scope = ProfileScope.Modpack, LinkedMods = { "CalamityMod" } },
            new() { Name = "Calamity+Overhaul", Scope = ProfileScope.Modpack, LinkedMods = { "CalamityMod", "TerrariaOverhaul" } }
        };

        int idx = ProfileMatcher.SelectBestProfileIndex(profiles, new[] { "CalamityMod", "TerrariaOverhaul", "RecipeBrowser" }, 0);
        Assert.Equal(2, idx);
    }

    [Fact]
    public void SelectBestProfileIndex_TieKeepsCurrentIndex()
    {
        var profiles = new List<LayoutProfile>
        {
            new() { Name = "Combate", Scope = ProfileScope.Global },
            new() { Name = "PackA", Scope = ProfileScope.Modpack, LinkedMods = { "ModA" } },
            new() { Name = "PackB", Scope = ProfileScope.Modpack, LinkedMods = { "ModB" } }
        };

        Assert.Equal(2, ProfileMatcher.SelectBestProfileIndex(profiles, new[] { "ModA", "ModB" }, 2));
        Assert.Equal(1, ProfileMatcher.SelectBestProfileIndex(profiles, new[] { "ModA", "ModB" }, 0));
    }

    [Fact]
    public void SelectBestProfileIndex_IncompatibleModpackFallsBackToGlobal()
    {
        var profiles = new List<LayoutProfile>
        {
            new() { Name = "Combate", Scope = ProfileScope.Global },
            new() { Name = "Calamity+Overhaul", Scope = ProfileScope.Modpack, LinkedMods = { "CalamityMod", "TerrariaOverhaul" } }
        };

        Assert.Equal(0, ProfileMatcher.SelectBestProfileIndex(profiles, new[] { "CalamityMod" }, 1));
    }

    [Fact]
    public void SelectBestProfileIndex_KeepsCurrentGlobalWhenNoModpackMatches()
    {
        var profiles = new List<LayoutProfile>
        {
            new() { Name = "Combate", Scope = ProfileScope.Global },
            new() { Name = "Construção", Scope = ProfileScope.Global },
            new() { Name = "Calamity", Scope = ProfileScope.Modpack, LinkedMods = { "CalamityMod" } }
        };

        Assert.Equal(1, ProfileMatcher.SelectBestProfileIndex(profiles, new[] { "OtherMod" }, 1));
    }

    [Fact]
    public void IsButtonModActive_HandlesNullEditorModeVanillaAndInactiveMod()
    {
        var active = new HashSet<string> { "CalamityMod" };

        Assert.True(ProfileMatcher.IsButtonModActive("InactiveMod", null));
        Assert.True(ProfileMatcher.IsButtonModActive("", active));
        Assert.True(ProfileMatcher.IsButtonModActive("Vanilla", active));
        Assert.True(ProfileMatcher.IsButtonModActive("CalamityMod", active));
        Assert.False(ProfileMatcher.IsButtonModActive("InactiveMod", active));
    }
}
