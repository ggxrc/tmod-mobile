#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace tModMobile.Core.Assets;

public static class HudAtlas
{
    public const string AssetPath = "tModMobile/Assets/Textures/MobileHudAtlas";
    public const string MissingLogMessage = "MobileHudAtlas failed to load — HUD sprites suspended. Verify Assets/Textures/MobileHudAtlas.png is packaged.";

    private const int MaxCachedCooldownSeconds = 120;
    private const int MaxCachedStack = 999;
    private const int MaxDynamicCacheEntries = 512;

    private static Asset<Texture2D>? _atlasAsset;
    private static bool _loggedMissing;

    private static readonly string[] CooldownStrings = BuildCooldownStrings();
    private static readonly string[] StackStrings = BuildStackStrings();
    private static readonly Dictionary<int, string> ExtraCooldownStrings = new();
    private static readonly Dictionary<int, string> ExtraStackStrings = new();

    public static bool IsLoaded => _atlasAsset != null && _atlasAsset.IsLoaded;

    public static Texture2D? Texture => IsLoaded ? _atlasAsset!.Value : null;

    public static void Load(Mod? mod = null)
    {
        if (Main.dedServ)
            return;

        _loggedMissing = false;
        try
        {
            _atlasAsset = ModContent.Request<Texture2D>(AssetPath, AssetRequestMode.AsyncLoad);
        }
        catch (Exception)
        {
            _atlasAsset = null;
            LogMissingOnce(mod);
        }
    }

    public static void Unload()
    {
        _atlasAsset = null;
        _loggedMissing = false;
        ExtraCooldownStrings.Clear();
        ExtraStackStrings.Clear();
    }

    public static void LogMissingOnce(Mod? mod = null)
    {
        if (_loggedMissing)
            return;

        _loggedMissing = true;
        try
        {
            Mod? target = mod;
            if (target == null && ModLoader.TryGetMod("tModMobile", out Mod found))
                target = found;
            target?.Logger.Error(MissingLogMessage);
        }
        catch (Exception)
        {
        }
    }

    public static Texture2D? GetItemTexture(int itemType)
    {
        if (Main.dedServ || itemType <= 0 || TextureAssets.Item == null || itemType >= TextureAssets.Item.Length)
            return null;

        Asset<Texture2D>? asset = TextureAssets.Item[itemType];
        if (asset == null)
            return null;

        if (!asset.IsLoaded)
        {
            Main.instance.LoadItem(itemType);
            asset = TextureAssets.Item[itemType];
        }

        return asset != null && asset.IsLoaded ? asset.Value : null;
    }

    public static string GetCooldownString(int seconds)
    {
        if (seconds < 0)
            seconds = 0;

        if (seconds <= MaxCachedCooldownSeconds)
            return CooldownStrings[seconds];

        if (seconds > 999)
            seconds = 999;

        if (ExtraCooldownStrings.TryGetValue(seconds, out string? cached))
            return cached;

        string text = $"{seconds}s";
        if (ExtraCooldownStrings.Count < MaxDynamicCacheEntries)
            ExtraCooldownStrings[seconds] = text;

        return text;
    }

    public static string GetStackString(int stack)
    {
        if (stack < 0)
            stack = 0;

        if (stack <= MaxCachedStack)
            return StackStrings[stack];

        if (ExtraStackStrings.TryGetValue(stack, out string? cached))
            return cached;

        string text = stack.ToString();
        if (ExtraStackStrings.Count < MaxDynamicCacheEntries)
            ExtraStackStrings[stack] = text;

        return text;
    }

    private static string[] BuildCooldownStrings()
    {
        var table = new string[MaxCachedCooldownSeconds + 1];
        for (int i = 0; i < table.Length; i++)
            table[i] = $"{i}s";
        return table;
    }

    private static string[] BuildStackStrings()
    {
        var table = new string[MaxCachedStack + 1];
        for (int i = 0; i < table.Length; i++)
            table[i] = i.ToString();
        return table;
    }
}
