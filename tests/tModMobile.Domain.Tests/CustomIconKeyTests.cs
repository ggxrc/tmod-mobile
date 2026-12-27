using tModMobile.Domain.Editor;
using Xunit;

namespace tModMobile.Domain.Tests;

public class CustomIconKeyTests
{
    [Fact]
    public void ParseAndFormat_RoundTripsAllSupportedKinds()
    {
        string vi = ParsedIconKey.FormatVanillaItem(123);
        Assert.Equal("item:Vanilla/123", vi);
        Assert.Equal(new ParsedIconKey(CustomIconKind.VanillaItem, "Vanilla", "123", 123), ParsedIconKey.Parse(vi));

        string mi = ParsedIconKey.FormatItem("CalamityMod", "Muramasa");
        Assert.Equal("item:CalamityMod/Muramasa", mi);
        Assert.Equal(new ParsedIconKey(CustomIconKind.ModItem, "CalamityMod", "Muramasa", 0), ParsedIconKey.Parse(mi));

        string vb = ParsedIconKey.FormatVanillaBuff(42);
        Assert.Equal("buff:Vanilla/42", vb);
        Assert.Equal(new ParsedIconKey(CustomIconKind.VanillaBuff, "Vanilla", "42", 42), ParsedIconKey.Parse(vb));

        string mb = ParsedIconKey.FormatBuff("TerrariaOverhaul", "Adrenaline");
        Assert.Equal("buff:TerrariaOverhaul/Adrenaline", mb);
        Assert.Equal(new ParsedIconKey(CustomIconKind.ModBuff, "TerrariaOverhaul", "Adrenaline", 0), ParsedIconKey.Parse(mb));

        string at = ParsedIconKey.FormatAtlas("Jump");
        Assert.Equal("atlas:Jump", at);
        Assert.Equal(new ParsedIconKey(CustomIconKind.AtlasGlyph, string.Empty, "Jump", 0), ParsedIconKey.Parse(at));

        Assert.Equal(ParsedIconKey.None, ParsedIconKey.Parse("none"));
        Assert.Equal("none", ParsedIconKey.NormalizeOrNull("NONE"));
        Assert.Null(ParsedIconKey.NormalizeOrNull("   "));
    }

    [Theory]
    [InlineData("item:../secret")]
    [InlineData("item:Mod\\Item")]
    [InlineData("item:Mod/Item\nBad")]
    [InlineData("item:Vanilla/0")]
    [InlineData("item:Vanilla/-5")]
    [InlineData("item:Vanilla/NotANumber")]
    [InlineData("unknown:foo/bar")]
    [InlineData("atlas:foo/bar")]
    public void Parse_RejectsTraversalBackslashControlAndInvalidKeys(string badKey)
    {
        Assert.Equal(CustomIconKind.None, ParsedIconKey.Parse(badKey).Kind);
        Assert.Null(ParsedIconKey.NormalizeOrNull(badKey));
    }

    [Fact]
    public void Parse_RejectsKeysLongerThanMaxLength()
    {
        string tooLong = "item:Mod/" + new string('A', ParsedIconKey.MaxLength);
        Assert.Equal(CustomIconKind.None, ParsedIconKey.Parse(tooLong).Kind);
        Assert.Null(ParsedIconKey.NormalizeOrNull(tooLong));
    }

    [Fact]
    public void ResolveEffective_FallsBackToLegacyVanillaIconId()
    {
        ParsedIconKey fromLegacy = ParsedIconKey.ResolveEffective(null, 350);
        Assert.Equal(CustomIconKind.VanillaItem, fromLegacy.Kind);
        Assert.Equal(350, fromLegacy.VanillaId);

        ParsedIconKey explicitWins = ParsedIconKey.ResolveEffective("atlas:Grapple", 350);
        Assert.Equal(CustomIconKind.AtlasGlyph, explicitWins.Kind);
        Assert.Equal("Grapple", explicitWins.Name);

        ParsedIconKey noneBoth = ParsedIconKey.ResolveEffective(null, 0);
        Assert.True(noneBoth.IsNone);
    }

    [Fact]
    public void ResolveInitials_HandlesAutoEmptyAndCustomUpTo4Chars()
    {
        Assert.Equal("RA", CustomButtonVisuals.ResolveInitials(null, "Rage Activation", "Rage"));
        Assert.Equal("RBG", CustomButtonVisuals.ResolveInitials(null, "Rage Bar Go", "Rage"));
        Assert.Equal("RAG", CustomButtonVisuals.ResolveInitials(null, "", "RageMode"));
        Assert.Equal(string.Empty, CustomButtonVisuals.ResolveInitials("", "Rage", "Rage"));
        Assert.Equal("ABCD", CustomButtonVisuals.ResolveInitials("abcdef", "Rage", "Rage"));
        Assert.Equal("XY", CustomButtonVisuals.ResolveInitials("  xy  ", "Rage", "Rage"));
    }

    [Fact]
    public void Palette12Hex_HasTwelveColorsWithValidContrastForeground()
    {
        Assert.Equal(12, CustomButtonVisuals.Palette12Hex.Length);
        foreach (string bg in CustomButtonVisuals.Palette12Hex)
        {
            Assert.True(LayoutProfileStore.TryParseHexColor(bg, out _, out _, out _));
            string fg = CustomButtonVisuals.PickContrastForegroundHex(bg);
            Assert.True(fg is CustomButtonVisuals.DarkForegroundHex or CustomButtonVisuals.LightForegroundHex);
        }

        Assert.Equal(CustomButtonVisuals.DarkForegroundHex, CustomButtonVisuals.PickContrastForegroundHex("#F5C542"));
        Assert.Equal(CustomButtonVisuals.LightForegroundHex, CustomButtonVisuals.PickContrastForegroundHex("#1E2B44"));
    }

    [Fact]
    public void ScoreSuggestion_PrioritizesOwnerModThenExactThenSubstring()
    {
        int sameModExact = CustomButtonVisuals.ScoreSuggestion("CalamityMod", "Rage Mode", "CalamityMod", "Rage");
        int sameModPartial = CustomButtonVisuals.ScoreSuggestion("CalamityMod", "Adrenaline", "CalamityMod", "Adrenaline Potion");
        int otherModExact = CustomButtonVisuals.ScoreSuggestion("CalamityMod", "Rage Mode", "Vanilla", "Rage");
        int otherModNone = CustomButtonVisuals.ScoreSuggestion("CalamityMod", "Rage Mode", "Vanilla", "Copper Shortsword");

        Assert.Equal(150, sameModExact);
        Assert.Equal(120, sameModPartial);
        Assert.Equal(50, otherModExact);
        Assert.Equal(0, otherModNone);
    }
}
