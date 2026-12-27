#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;

namespace tModMobile.Domain.Editor;

public enum CustomIconKind
{
    None = 0,
    VanillaItem = 1,
    ModItem = 2,
    VanillaBuff = 3,
    ModBuff = 4,
    AtlasGlyph = 5
}

public readonly record struct ParsedIconKey(
    CustomIconKind Kind,
    string OwnerMod,
    string Name,
    int VanillaId)
{
    public const int MaxLength = 160;
    public static readonly ParsedIconKey None = new(CustomIconKind.None, string.Empty, string.Empty, 0);

    public bool IsNone => Kind == CustomIconKind.None;

    public static bool IsSafeKeyString(string? iconKey)
    {
        if (string.IsNullOrWhiteSpace(iconKey))
            return false;

        string trimmed = iconKey.Trim();
        if (trimmed.Length == 0 || trimmed.Length > MaxLength)
            return false;

        if (trimmed.Contains("..", StringComparison.Ordinal) || trimmed.Contains('\\'))
            return false;

        for (int i = 0; i < trimmed.Length; i++)
        {
            if (char.IsControl(trimmed[i]))
                return false;
        }

        return true;
    }

    private static bool IsSafeToken(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return false;

        string trimmed = token.Trim();
        if (trimmed.Length == 0 || trimmed.Contains("..", StringComparison.Ordinal) || trimmed.Contains('\\') || trimmed.Contains('/'))
            return false;

        for (int i = 0; i < trimmed.Length; i++)
        {
            if (char.IsControl(trimmed[i]))
                return false;
        }

        return true;
    }

    public static ParsedIconKey Parse(string? iconKey)
    {
        if (!IsSafeKeyString(iconKey))
            return None;

        string trimmed = iconKey!.Trim();
        if (string.Equals(trimmed, "none", StringComparison.OrdinalIgnoreCase))
            return None;

        if (trimmed.StartsWith("item:", StringComparison.Ordinal))
            return ParseModOrVanilla("item:", trimmed, CustomIconKind.VanillaItem, CustomIconKind.ModItem);

        if (trimmed.StartsWith("buff:", StringComparison.Ordinal))
            return ParseModOrVanilla("buff:", trimmed, CustomIconKind.VanillaBuff, CustomIconKind.ModBuff);

        if (trimmed.StartsWith("atlas:", StringComparison.Ordinal))
        {
            string glyph = trimmed.Substring("atlas:".Length).Trim();
            return IsSafeToken(glyph)
                ? new ParsedIconKey(CustomIconKind.AtlasGlyph, string.Empty, glyph, 0)
                : None;
        }

        return None;
    }

    private static ParsedIconKey ParseModOrVanilla(
        string prefix,
        string fullKey,
        CustomIconKind vanillaKind,
        CustomIconKind modKind)
    {
        string rest = fullKey.Substring(prefix.Length);
        int slash = rest.IndexOf('/');
        if (slash <= 0 || slash >= rest.Length - 1)
            return None;

        string ownerMod = rest.Substring(0, slash);
        string name = rest.Substring(slash + 1);
        if (!IsSafeToken(ownerMod) || !IsSafeToken(name))
            return None;

        if (string.Equals(ownerMod, "Vanilla", StringComparison.Ordinal))
        {
            if (int.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) && id > 0)
                return new ParsedIconKey(vanillaKind, "Vanilla", id.ToString(CultureInfo.InvariantCulture), id);

            return None;
        }

        return new ParsedIconKey(modKind, ownerMod, name, 0);
    }

    public static ParsedIconKey ResolveEffective(string? iconKey, int legacyVanillaIconId)
    {
        ParsedIconKey parsed = Parse(iconKey);
        if (!parsed.IsNone)
            return parsed;

        if (legacyVanillaIconId > 0)
            return new ParsedIconKey(CustomIconKind.VanillaItem, "Vanilla", legacyVanillaIconId.ToString(CultureInfo.InvariantCulture), legacyVanillaIconId);

        return None;
    }

    public static string FormatVanillaItem(int id) =>
        id > 0 ? $"item:Vanilla/{id.ToString(CultureInfo.InvariantCulture)}" : "none";

    public static string FormatItem(string modName, string itemName) =>
        IsSafeToken(modName) && IsSafeToken(itemName)
            ? FitOrNone($"item:{modName.Trim()}/{itemName.Trim()}")
            : "none";

    public static string FormatVanillaBuff(int id) =>
        id > 0 ? $"buff:Vanilla/{id.ToString(CultureInfo.InvariantCulture)}" : "none";

    public static string FormatBuff(string modName, string buffName) =>
        IsSafeToken(modName) && IsSafeToken(buffName)
            ? FitOrNone($"buff:{modName.Trim()}/{buffName.Trim()}")
            : "none";

    public static string FormatAtlas(string glyphName) =>
        IsSafeToken(glyphName)
            ? FitOrNone($"atlas:{glyphName.Trim()}")
            : "none";

    public static string? NormalizeOrNull(string? iconKey)
    {
        if (string.IsNullOrWhiteSpace(iconKey))
            return null;

        string trimmed = iconKey.Trim();
        if (string.Equals(trimmed, "none", StringComparison.OrdinalIgnoreCase))
            return "none";

        ParsedIconKey parsed = Parse(trimmed);
        return parsed.Kind switch
        {
            CustomIconKind.VanillaItem => FormatVanillaItem(parsed.VanillaId),
            CustomIconKind.ModItem => FormatItem(parsed.OwnerMod, parsed.Name),
            CustomIconKind.VanillaBuff => FormatVanillaBuff(parsed.VanillaId),
            CustomIconKind.ModBuff => FormatBuff(parsed.OwnerMod, parsed.Name),
            CustomIconKind.AtlasGlyph => FormatAtlas(parsed.Name),
            _ => null
        };
    }

    private static string FitOrNone(string formatted) =>
        formatted.Length <= MaxLength ? formatted : "none";
}

public static class CustomButtonVisuals
{
    public const string DarkForegroundHex = "#0A0D12";
    public const string LightForegroundHex = "#F2F6FC";

    public static readonly string[] Palette12Hex =
    {
        "#D7E1F0", // Slate Light
        "#F5C542", // Terraria Gold
        "#E05A47", // Crimson
        "#F29D38", // Amber
        "#4CC97E", // Emerald
        "#38BDF8", // Sky Cyan
        "#3B6CD4", // Cobalt
        "#9B72F2", // Amethyst
        "#F472B6", // Rose
        "#C27B48", // Copper
        "#1E2B44", // Navy
        "#334155"  // Dark Slate
    };

    private static readonly char[] WordSeparators = { ' ', '\t', '_', '-', '/', '.', ':' };

    public static string ResolveInitials(string? explicitInitials, string? label, string? keybindName)
    {
        if (explicitInitials != null)
        {
            string trimmed = explicitInitials.Trim();
            if (trimmed.Length == 0)
                return string.Empty;

            return (trimmed.Length > 4 ? trimmed.Substring(0, 4) : trimmed).ToUpperInvariant();
        }

        string source = !string.IsNullOrWhiteSpace(label) ? label.Trim() : (keybindName ?? string.Empty).Trim();
        if (source.Length == 0)
            return string.Empty;

        string[] words = source.Split(WordSeparators, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length >= 2)
        {
            char[] chars = new char[Math.Min(3, words.Length)];
            for (int i = 0; i < chars.Length; i++)
                chars[i] = words[i][0];

            return new string(chars).ToUpperInvariant();
        }

        string single = words.Length == 1 ? words[0] : source;
        var filtered = new List<char>(3);
        for (int i = 0; i < single.Length && filtered.Count < 3; i++)
        {
            if (char.IsLetterOrDigit(single[i]))
                filtered.Add(single[i]);
        }

        if (filtered.Count == 0)
            return (single.Length > 3 ? single.Substring(0, 3) : single).ToUpperInvariant();

        return new string(filtered.ToArray()).ToUpperInvariant();
    }

    public static string PickContrastForegroundHex(string? bgHex)
    {
        if (!LayoutProfileStore.TryParseHexColor(bgHex, out byte r, out byte g, out byte b))
            return DarkForegroundHex;

        double luminance = (0.2126 * r + 0.7152 * g + 0.0722 * b) / 255.0;
        return luminance > 0.5 ? DarkForegroundHex : LightForegroundHex;
    }

    public static int ScoreSuggestion(
        string? buttonModName,
        string? keybindName,
        string? entryOwnerMod,
        string? entryDisplayName)
    {
        int score = 0;

        string btnMod = (buttonModName ?? string.Empty).Trim();
        string owner = (entryOwnerMod ?? string.Empty).Trim();
        if (btnMod.Length > 0 && string.Equals(btnMod, owner, StringComparison.OrdinalIgnoreCase))
            score += 100;

        string keybind = (keybindName ?? string.Empty).Trim();
        string display = (entryDisplayName ?? string.Empty).Trim();
        if (keybind.Length == 0 || display.Length == 0)
            return score;

        string[] keyTokens = keybind.Split(WordSeparators, StringSplitOptions.RemoveEmptyEntries);
        string[] displayTokens = display.Split(WordSeparators, StringSplitOptions.RemoveEmptyEntries);

        bool exactToken = false;
        for (int i = 0; i < keyTokens.Length && !exactToken; i++)
        {
            for (int j = 0; j < displayTokens.Length; j++)
            {
                if (string.Equals(keyTokens[i], displayTokens[j], StringComparison.OrdinalIgnoreCase))
                {
                    exactToken = true;
                    break;
                }
            }
        }

        if (exactToken)
        {
            score += 50;
            return score;
        }

        bool partialMatch = display.Contains(keybind, StringComparison.OrdinalIgnoreCase)
            || keybind.Contains(display, StringComparison.OrdinalIgnoreCase);

        for (int i = 0; i < keyTokens.Length && !partialMatch; i++)
        {
            if (keyTokens[i].Length >= 2 && display.Contains(keyTokens[i], StringComparison.OrdinalIgnoreCase))
                partialMatch = true;
        }

        if (partialMatch)
            score += 20;

        return score;
    }
}
