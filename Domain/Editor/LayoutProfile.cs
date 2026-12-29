#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using tModMobile.Domain.Hud;

namespace tModMobile.Domain.Editor;

public enum KeybindTriggerMode
{
    Tap = 0,
    Hold = 1
}

public enum ProfileScope
{
    Global = 0,
    Modpack = 1
}

public sealed class ControlLayoutOverride
{
    public HudControlId ControlId { get; set; }
    public bool Enabled { get; set; } = true;
    public float OffsetX { get; set; }
    public float OffsetY { get; set; }
    public float Scale { get; set; } = 1.0f;
    public float Opacity { get; set; } = 1.0f;
}

public sealed class CustomKeybindButtonSpec
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ModName { get; set; } = string.Empty;
    public string KeybindName { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string ColorHex { get; set; } = "#D7E1F0";
    public int VanillaIconId { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? IconKey { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Initials { get; set; }
    public KeybindTriggerMode TriggerMode { get; set; } = KeybindTriggerMode.Tap;
    public float NormalizedX { get; set; } = 0.72f;
    public float NormalizedY { get; set; } = 0.35f;
    public float Scale { get; set; } = 1.0f;
    public float Opacity { get; set; } = 0.85f;
}

public sealed class VanillaUiElementOverride
{
    public bool Enabled { get; set; } = true;
    public bool UseCustomPosition { get; set; }
    public float NormalizedX { get; set; } = 0.85f;
    public float NormalizedY { get; set; } = 0.25f;
    public float Scale { get; set; } = 1.0f;
}

public sealed class LayoutProfile
{
    public string Name { get; set; } = "Custom";
    public bool ShowGrid { get; set; } = true;
    public bool SnapToGrid { get; set; } = true;
    public int GridSizePx { get; set; } = 16;
    public ProfileScope Scope { get; set; } = ProfileScope.Global;
    public List<string> LinkedMods { get; set; } = new();
    public bool MoveStickSwipeUpJump { get; set; } = true;
    public bool MoveStickSwipeDownDrop { get; set; } = true;
    public float MoveStickActivationScale { get; set; } = HudLayoutBuilder.DefaultMoveStickActivationScale;
    public bool ShowCycleProfileButton { get; set; } = true;
    public float CycleProfileX { get; set; } = 0.50f;
    public float CycleProfileY { get; set; } = 0.08f;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HotbarOrientation? BaseOrientation { get; set; }
    public HotbarCorner HotbarCorner { get; set; } = HotbarCorner.TopLeft;
    public VanillaUiElementOverride Minimap { get; set; } = CreateDefaultMinimapOverride();
    public VanillaUiElementOverride InfoAccs { get; set; } = CreateDefaultInfoAccsOverride();
    public List<ControlLayoutOverride> Overrides { get; set; } = new();
    public List<CustomKeybindButtonSpec> CustomButtons { get; set; } = new();

    public static VanillaUiElementOverride CreateDefaultMinimapOverride() => new()
    {
        Enabled = true,
        UseCustomPosition = false,
        NormalizedX = 0.88f,
        NormalizedY = 0.26f,
        Scale = 0.72f
    };

    public static VanillaUiElementOverride CreateDefaultInfoAccsOverride() => new()
    {
        Enabled = true,
        UseCustomPosition = false,
        NormalizedX = 0.88f,
        NormalizedY = 0.56f,
        Scale = 0.90f
    };

    public ControlLayoutOverride? GetOverride(HudControlId id)
    {
        for (int i = 0; i < Overrides.Count; i++)
        {
            if (Overrides[i].ControlId == id)
                return Overrides[i];
        }

        return null;
    }

    public ControlLayoutOverride GetOrCreateOverride(HudControlId id)
    {
        ControlLayoutOverride? existing = GetOverride(id);
        if (existing != null)
            return existing;

        var created = new ControlLayoutOverride { ControlId = id };
        Overrides.Add(created);
        return created;
    }

    public LayoutProfile Clone()
    {
        string json = JsonSerializer.Serialize(this, LayoutProfileStore.JsonOptions);
        return JsonSerializer.Deserialize<LayoutProfile>(json, LayoutProfileStore.JsonOptions) ?? new LayoutProfile();
    }
}

public enum LayoutLoadStatus
{
    Loaded = 0,
    MissingFile = 1,
    Empty = 2,
    InvalidJson = 3,
    EmptyCollection = 4,
    IoError = 5
}

public sealed class LayoutProfileCollection
{
    public int ActiveIndex { get; set; }
    public List<LayoutProfile> Profiles { get; set; } = new();

    public LayoutProfile ActiveProfile
    {
        get
        {
            if (Profiles.Count == 0)
                Profiles.AddRange(LayoutProfileStore.CreateDefaultProfiles());

            if (ActiveIndex < 0 || ActiveIndex >= Profiles.Count)
                ActiveIndex = 0;

            return Profiles[ActiveIndex];
        }
    }

    public LayoutProfileCollection Clone()
    {
        var copy = new LayoutProfileCollection
        {
            ActiveIndex = ActiveIndex,
            Profiles = new List<LayoutProfile>(Profiles.Count)
        };

        for (int i = 0; i < Profiles.Count; i++)
        {
            if (Profiles[i] != null)
                copy.Profiles.Add(Profiles[i].Clone());
        }

        LayoutProfileStore.Validate(copy);
        return copy;
    }

    public LayoutProfile CycleNext()
    {
        if (Profiles.Count == 0)
            Profiles.AddRange(LayoutProfileStore.CreateDefaultProfiles());

        ActiveIndex = (ActiveIndex + 1) % Profiles.Count;
        return Profiles[ActiveIndex];
    }

    public LayoutProfile CreateProfile(string name)
    {
        string safeName = string.IsNullOrWhiteSpace(name) ? $"Profile {Profiles.Count + 1}" : name.Trim();
        var profile = new LayoutProfile { Name = safeName };
        Profiles.Add(profile);
        ActiveIndex = Profiles.Count - 1;
        return profile;
    }

    public bool RenameProfile(int index, string newName)
    {
        if (index < 0 || index >= Profiles.Count || string.IsNullOrWhiteSpace(newName))
            return false;

        Profiles[index].Name = newName.Trim();
        return true;
    }

    public LayoutProfile DuplicateProfile(int index)
    {
        if (Profiles.Count == 0)
            Profiles.AddRange(LayoutProfileStore.CreateDefaultProfiles());

        int safeIndex = index < 0 || index >= Profiles.Count ? ActiveIndex : index;
        if (safeIndex < 0 || safeIndex >= Profiles.Count)
            safeIndex = 0;

        LayoutProfile copy = Profiles[safeIndex].Clone();
        copy.Name = $"{copy.Name} (Cópia)";
        Profiles.Add(copy);
        ActiveIndex = Profiles.Count - 1;
        return copy;
    }

    public bool DeleteProfile(int index)
    {
        if (Profiles.Count <= 1 || index < 0 || index >= Profiles.Count)
            return false;

        Profiles.RemoveAt(index);
        if (ActiveIndex >= Profiles.Count)
            ActiveIndex = Profiles.Count - 1;
        else if (index < ActiveIndex)
            ActiveIndex--;

        return true;
    }
}

public static class LayoutProfileStore
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public static List<LayoutProfile> CreateDefaultProfiles() => new()
    {
        new LayoutProfile { Name = "Combate" },
        new LayoutProfile { Name = "Construção" },
        new LayoutProfile { Name = "Exploração" },
        new LayoutProfile { Name = "Custom" }
    };

    public static LayoutProfileCollection CreateDefaultCollection() => new()
    {
        ActiveIndex = 0,
        Profiles = CreateDefaultProfiles()
    };

    public static string Serialize(LayoutProfileCollection collection)
    {
        Validate(collection);
        return JsonSerializer.Serialize(collection, JsonOptions);
    }

    public static bool TryDeserialize(
        string? json,
        out LayoutProfileCollection collection,
        out LayoutLoadStatus status)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            status = LayoutLoadStatus.Empty;
            collection = CreateDefaultCollection();
            return false;
        }

        try
        {
            LayoutProfileCollection? loaded = JsonSerializer.Deserialize<LayoutProfileCollection>(json, JsonOptions);
            if (loaded == null || loaded.Profiles == null)
            {
                status = LayoutLoadStatus.InvalidJson;
                collection = CreateDefaultCollection();
                return false;
            }

            loaded.Profiles.RemoveAll(p => p is null);
            if (loaded.Profiles.Count == 0)
            {
                status = LayoutLoadStatus.EmptyCollection;
                collection = CreateDefaultCollection();
                return false;
            }

            Validate(loaded);
            status = LayoutLoadStatus.Loaded;
            collection = loaded;
            return true;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            status = LayoutLoadStatus.InvalidJson;
            collection = CreateDefaultCollection();
            return false;
        }
    }

    public static bool CanSafelyOverwrite(LayoutLoadStatus status) =>
        status is LayoutLoadStatus.Loaded or LayoutLoadStatus.MissingFile;

    public static bool TryLoad(
        string filePath,
        out LayoutProfileCollection collection,
        out LayoutLoadStatus status)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            status = LayoutLoadStatus.MissingFile;
            collection = CreateDefaultCollection();
            return false;
        }

        try
        {
            string json = File.ReadAllText(filePath, Encoding.UTF8);
            return TryDeserialize(json, out collection, out status);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            status = LayoutLoadStatus.IoError;
            collection = CreateDefaultCollection();
            return false;
        }
    }

    public static bool TrySave(
        string filePath,
        LayoutProfileCollection collection,
        out string? errorMessage,
        Action<string, string>? atomicReplace = null)
    {
        if (string.IsNullOrWhiteSpace(filePath) || collection == null)
        {
            errorMessage = "Caminho ou coleção inválida.";
            return false;
        }

        string? tempPath = null;
        try
        {
            string json = Serialize(collection);
            string? dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string targetDir = string.IsNullOrEmpty(dir) ? "." : dir;
            tempPath = Path.Combine(targetDir, $".{Path.GetFileName(filePath)}.{Guid.NewGuid():N}.tmp");

            File.WriteAllText(tempPath, json, new UTF8Encoding(false));

            string written = File.ReadAllText(tempPath, Encoding.UTF8);
            if (!TryDeserialize(written, out _, out _))
                throw new InvalidDataException("Written layout profile failed validation.");

            if (atomicReplace != null)
                atomicReplace(tempPath, filePath);
            else
                File.Move(tempPath, filePath, overwrite: true);

            errorMessage = null;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException)
        {
            if (tempPath != null)
            {
                try
                {
                    if (File.Exists(tempPath))
                        File.Delete(tempPath);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }

            errorMessage = ex.Message;
            return false;
        }
    }

    public static LayoutProfileCollection DeserializeOrDefault(string? json)
    {
        TryDeserialize(json, out LayoutProfileCollection collection, out _);
        return collection;
    }

    public static void Validate(LayoutProfileCollection collection)
    {
        collection.Profiles ??= new List<LayoutProfile>();
        collection.Profiles.RemoveAll(p => p is null);
        if (collection.Profiles.Count == 0)
            collection.Profiles = CreateDefaultProfiles();

        if (collection.ActiveIndex < 0 || collection.ActiveIndex >= collection.Profiles.Count)
            collection.ActiveIndex = 0;

        static float FiniteOr(float value, float fallback) => float.IsFinite(value) ? value : fallback;

        foreach (LayoutProfile profile in collection.Profiles)
        {
            profile.Name = string.IsNullOrWhiteSpace(profile.Name) ? "Profile" : profile.Name.Trim();

            profile.GridSizePx = Math.Clamp(profile.GridSizePx, 4, 64);
            profile.MoveStickActivationScale = Math.Clamp(
                FiniteOr(profile.MoveStickActivationScale, HudLayoutBuilder.DefaultMoveStickActivationScale),
                HudLayoutBuilder.MinMoveStickActivationScale,
                HudLayoutBuilder.MaxMoveStickActivationScale);
            profile.LinkedMods = NormalizeLinkedMods(profile.LinkedMods);
            if (profile.Scope == ProfileScope.Modpack && profile.LinkedMods.Count == 0)
                profile.Scope = ProfileScope.Global;
            profile.CycleProfileX = Math.Clamp(FiniteOr(profile.CycleProfileX, 0.50f), 0f, 1f);
            profile.CycleProfileY = Math.Clamp(FiniteOr(profile.CycleProfileY, 0.08f), 0f, 1f);
            profile.Minimap ??= LayoutProfile.CreateDefaultMinimapOverride();
            profile.InfoAccs ??= LayoutProfile.CreateDefaultInfoAccsOverride();
            NormalizeVanillaOverride(profile.Minimap, 0.88f, 0.26f, 0.72f);
            NormalizeVanillaOverride(profile.InfoAccs, 0.88f, 0.56f, 0.90f);
            profile.Overrides ??= new List<ControlLayoutOverride>();
            profile.Overrides.RemoveAll(o => o is null);
            profile.CustomButtons ??= new List<CustomKeybindButtonSpec>();
            profile.CustomButtons.RemoveAll(b => b is null);

            foreach (ControlLayoutOverride ov in profile.Overrides)
            {
                ov.OffsetX = FiniteOr(ov.OffsetX, 0f);
                ov.OffsetY = FiniteOr(ov.OffsetY, 0f);
                ov.Scale = Math.Clamp(FiniteOr(ov.Scale, 1.0f), 0.5f, 2.5f);
                ov.Opacity = Math.Clamp(FiniteOr(ov.Opacity, 1.0f), 0.1f, 1.0f);
            }

            foreach (CustomKeybindButtonSpec btn in profile.CustomButtons)
                NormalizeCustomButton(btn);
        }
    }

    private static void NormalizeVanillaOverride(VanillaUiElementOverride ov, float defX, float defY, float defScale)
    {
        static float FiniteOr(float value, float fallback) => float.IsFinite(value) ? value : fallback;

        ov.NormalizedX = Math.Clamp(FiniteOr(ov.NormalizedX, defX), 0f, 1f);
        ov.NormalizedY = Math.Clamp(FiniteOr(ov.NormalizedY, defY), 0f, 1f);
        ov.Scale = Math.Clamp(FiniteOr(ov.Scale, defScale), VanillaUiLayoutMath.MinVanillaScale, VanillaUiLayoutMath.MaxVanillaScale);
    }

    public static List<string> NormalizeLinkedMods(IEnumerable<string>? mods)
    {
        var result = new List<string>();
        if (mods == null)
            return result;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string? mod in mods)
        {
            if (string.IsNullOrWhiteSpace(mod))
                continue;

            string trimmed = mod.Trim();
            if (seen.Add(trimmed))
                result.Add(trimmed);
        }

        result.Sort(StringComparer.Ordinal);
        return result;
    }

    public static void NormalizeCustomButton(CustomKeybindButtonSpec btn)
    {
        static float FiniteOr(float value, float fallback) => float.IsFinite(value) ? value : fallback;

        btn.NormalizedX = Math.Clamp(FiniteOr(btn.NormalizedX, 0.72f), 0f, 1f);
        btn.NormalizedY = Math.Clamp(FiniteOr(btn.NormalizedY, 0.35f), 0f, 1f);
        btn.Scale = Math.Clamp(FiniteOr(btn.Scale, 1.0f), 0.5f, 2.5f);
        btn.Opacity = Math.Clamp(FiniteOr(btn.Opacity, 0.85f), 0.1f, 1.0f);
        btn.Label ??= string.Empty;
        btn.ModName ??= string.Empty;
        btn.KeybindName ??= string.Empty;
        btn.VanillaIconId = btn.VanillaIconId < 0 ? 0 : btn.VanillaIconId;
        btn.IconKey = ParsedIconKey.NormalizeOrNull(btn.IconKey);
        if (btn.Initials != null)
        {
            string trimmedInitials = btn.Initials.Trim();
            btn.Initials = trimmedInitials.Length == 0
                ? string.Empty
                : (trimmedInitials.Length > 4 ? trimmedInitials.Substring(0, 4) : trimmedInitials);
        }
        btn.ColorHex = TryParseHexColor(btn.ColorHex, out _, out _, out _)
            ? btn.ColorHex!.Trim()
            : "#D7E1F0";
        if (string.IsNullOrWhiteSpace(btn.Id))
            btn.Id = Guid.NewGuid().ToString("N");
    }

    public static bool TryParseHexColor(string? hex, out byte r, out byte g, out byte b)
    {
        r = 0;
        g = 0;
        b = 0;
        if (string.IsNullOrWhiteSpace(hex))
            return false;

        string trimmed = hex.Trim();
        if (trimmed.Length != 7 || trimmed[0] != '#')
            return false;

        return byte.TryParse(trimmed.AsSpan(1, 2), System.Globalization.NumberStyles.HexNumber, null, out r)
            && byte.TryParse(trimmed.AsSpan(3, 2), System.Globalization.NumberStyles.HexNumber, null, out g)
            && byte.TryParse(trimmed.AsSpan(5, 2), System.Globalization.NumberStyles.HexNumber, null, out b);
    }

    public static bool IsValidVanillaIconId(int iconId, int itemTextureCount) =>
        iconId >= 1 && iconId < itemTextureCount;

    public static string BuildLogicalKeybindName(string modName, string keybindName)
    {
        if (string.IsNullOrEmpty(modName) || string.Equals(modName, "Vanilla", StringComparison.Ordinal))
            return keybindName;

        return $"{modName}/{keybindName}";
    }

    public static bool KeybindMatchesOrdinal(string? fullKey, string modName, string keybindName)
    {
        if (string.IsNullOrEmpty(fullKey))
            return false;

        return string.Equals(fullKey, BuildLogicalKeybindName(modName, keybindName), StringComparison.Ordinal);
    }
}
