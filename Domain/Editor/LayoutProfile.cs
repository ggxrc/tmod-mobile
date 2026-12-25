#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using tModMobile.Domain.Hud;

namespace tModMobile.Domain.Editor;

public enum KeybindTriggerMode
{
    Tap = 0,
    Hold = 1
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
    public KeybindTriggerMode TriggerMode { get; set; } = KeybindTriggerMode.Tap;
    public float NormalizedX { get; set; } = 0.72f;
    public float NormalizedY { get; set; } = 0.35f;
    public float Scale { get; set; } = 1.0f;
    public float Opacity { get; set; } = 0.85f;
}

public sealed class LayoutProfile
{
    public string Name { get; set; } = "Custom";
    public bool SnapToGrid { get; set; } = true;
    public int GridSizePx { get; set; } = 16;
    public bool MoveStickSwipeUpJump { get; set; } = true;
    public bool MoveStickSwipeDownDrop { get; set; } = true;
    public bool ShowCycleProfileButton { get; set; } = true;
    public float CycleProfileX { get; set; } = 0.50f;
    public float CycleProfileY { get; set; } = 0.08f;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HotbarOrientation? BaseOrientation { get; set; }
    public List<ControlLayoutOverride> Overrides { get; set; } = new();
    public List<CustomKeybindButtonSpec> CustomButtons { get; set; } = new();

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

    public static LayoutProfileCollection DeserializeOrDefault(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return CreateDefaultCollection();

        try
        {
            LayoutProfileCollection? loaded = JsonSerializer.Deserialize<LayoutProfileCollection>(json, JsonOptions);
            if (loaded == null || loaded.Profiles == null || loaded.Profiles.Count == 0)
                return CreateDefaultCollection();

            Validate(loaded);
            return loaded;
        }
        catch (JsonException)
        {
            return CreateDefaultCollection();
        }
    }

    public static void Validate(LayoutProfileCollection collection)
    {
        if (collection.Profiles == null || collection.Profiles.Count == 0)
            collection.Profiles = CreateDefaultProfiles();

        if (collection.ActiveIndex < 0 || collection.ActiveIndex >= collection.Profiles.Count)
            collection.ActiveIndex = 0;

        foreach (LayoutProfile profile in collection.Profiles)
        {
            if (string.IsNullOrWhiteSpace(profile.Name))
                profile.Name = "Profile";

            profile.GridSizePx = Math.Clamp(profile.GridSizePx, 4, 64);
            profile.CycleProfileX = Math.Clamp(profile.CycleProfileX, 0f, 1f);
            profile.CycleProfileY = Math.Clamp(profile.CycleProfileY, 0f, 1f);
            profile.Overrides ??= new List<ControlLayoutOverride>();
            profile.CustomButtons ??= new List<CustomKeybindButtonSpec>();

            foreach (ControlLayoutOverride ov in profile.Overrides)
            {
                ov.Scale = Math.Clamp(ov.Scale, 0.5f, 2.5f);
                ov.Opacity = Math.Clamp(ov.Opacity, 0.1f, 1.0f);
            }

            foreach (CustomKeybindButtonSpec btn in profile.CustomButtons)
            {
                btn.NormalizedX = Math.Clamp(btn.NormalizedX, 0f, 1f);
                btn.NormalizedY = Math.Clamp(btn.NormalizedY, 0f, 1f);
                btn.Scale = Math.Clamp(btn.Scale, 0.5f, 2.5f);
                btn.Opacity = Math.Clamp(btn.Opacity, 0.1f, 1.0f);
                btn.Label ??= string.Empty;
            }
        }
    }
}
