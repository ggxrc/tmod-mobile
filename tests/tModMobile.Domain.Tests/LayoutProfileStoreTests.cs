using System;
using System.IO;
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
        jumpOv.OffsetX = -30f;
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
        Assert.Equal(baseLayout.Jump.Center.X - 30f, applied.Layout.Jump.Center.X);
        Assert.Equal(baseLayout.Jump.VisualRadius * 1.5f, applied.Layout.Jump.VisualRadius);
        Assert.Equal(0.5f, applied.OpacityMultipliers[HudControlId.Jump]);
        Assert.True(applied.CycleProfile.IsVisible);
        Assert.Single(applied.CustomButtons);

        int hit = ProfileLayoutApplier.HitTestCustomButton(applied.CustomButtons, new tModMobile.Domain.Input.PointF(640, 360));
        Assert.Equal(0, hit);
    }

    [Theory]
    [InlineData(3, 4)]
    [InlineData(4, 4)]
    [InlineData(64, 64)]
    [InlineData(65, 64)]
    public void Validate_ClampsGridSizeAndInvalidActiveIndex(int inputGrid, int expectedGrid)
    {
        var col = new LayoutProfileCollection
        {
            ActiveIndex = 99,
            Profiles = { new LayoutProfile { Name = "Combate", GridSizePx = inputGrid } }
        };

        LayoutProfileStore.Validate(col);

        Assert.Equal(0, col.ActiveIndex);
        Assert.Equal(expectedGrid, col.Profiles[0].GridSizePx);
    }

    [Fact]
    public void TryLoad_DistinguishesMissingEmptyInvalidUnitAndEmptyCollection()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tmod-mobile-e26-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string missingPath = Path.Combine(tempDir, "missing.json");
            Assert.False(LayoutProfileStore.TryLoad(missingPath, out LayoutProfileCollection missingCol, out LayoutLoadStatus missingStatus));
            Assert.Equal(LayoutLoadStatus.MissingFile, missingStatus);
            Assert.True(LayoutProfileStore.CanSafelyOverwrite(missingStatus));
            Assert.Equal(4, missingCol.Profiles.Count);
            Assert.False(File.Exists(missingPath));

            string emptyPath = Path.Combine(tempDir, "empty.json");
            File.WriteAllText(emptyPath, "   ");
            Assert.False(LayoutProfileStore.TryLoad(emptyPath, out _, out LayoutLoadStatus emptyStatus));
            Assert.Equal(LayoutLoadStatus.Empty, emptyStatus);
            Assert.False(LayoutProfileStore.CanSafelyOverwrite(emptyStatus));

            string invalidPath = Path.Combine(tempDir, "invalid.json");
            File.WriteAllText(invalidPath, "{corrupt");
            Assert.False(LayoutProfileStore.TryLoad(invalidPath, out _, out LayoutLoadStatus invalidStatus));
            Assert.Equal(LayoutLoadStatus.InvalidJson, invalidStatus);
            Assert.False(LayoutProfileStore.CanSafelyOverwrite(invalidStatus));

            string emptyArrPath = Path.Combine(tempDir, "empty-col.json");
            File.WriteAllText(emptyArrPath, "{\"activeIndex\":0,\"profiles\":[]}");
            Assert.False(LayoutProfileStore.TryLoad(emptyArrPath, out _, out LayoutLoadStatus emptyColStatus));
            Assert.Equal(LayoutLoadStatus.EmptyCollection, emptyColStatus);
            Assert.False(LayoutProfileStore.CanSafelyOverwrite(emptyColStatus));

            string unitPath = Path.Combine(tempDir, "unit.json");
            File.WriteAllText(unitPath, "{\"activeIndex\":0,\"profiles\":[{\"name\":\"Único\"}]}");
            Assert.True(LayoutProfileStore.TryLoad(unitPath, out LayoutProfileCollection unitCol, out LayoutLoadStatus unitStatus));
            Assert.Equal(LayoutLoadStatus.Loaded, unitStatus);
            Assert.True(LayoutProfileStore.CanSafelyOverwrite(unitStatus));
            Assert.Single(unitCol.Profiles);
            Assert.Equal("Único", unitCol.Profiles[0].Name);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void TrySaveAndTryLoad_RoundTripsUtf8NamesFractionalOffsetsScaleAndOrientation()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tmod-mobile-e27-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string filePath = Path.Combine(tempDir, "tModMobile_layouts.json");
            LayoutProfileCollection col = LayoutProfileStore.CreateDefaultCollection();
            LayoutProfile custom = col.CreateProfile("  Construção — Ação 🚀  ");
            custom.BaseOrientation = HotbarOrientation.Horizontal;
            ControlLayoutOverride jump = custom.GetOrCreateOverride(HudControlId.Jump);
            jump.OffsetX = 12.375f;
            jump.OffsetY = -4.625f;
            jump.Scale = 1.65f;

            Assert.False(col.RenameProfile(col.ActiveIndex, "   \t  "));
            Assert.True(LayoutProfileStore.TrySave(filePath, col, out string? error));
            Assert.Null(error);

            Assert.True(LayoutProfileStore.TryLoad(filePath, out LayoutProfileCollection reloaded, out LayoutLoadStatus status));
            Assert.Equal(LayoutLoadStatus.Loaded, status);
            Assert.Equal(4, reloaded.ActiveIndex);
            Assert.Equal("Construção — Ação 🚀", reloaded.ActiveProfile.Name);
            Assert.Equal(HotbarOrientation.Horizontal, reloaded.ActiveProfile.BaseOrientation);

            ControlLayoutOverride? reloadedJump = reloaded.ActiveProfile.GetOverride(HudControlId.Jump);
            Assert.NotNull(reloadedJump);
            Assert.Equal(12.375f, reloadedJump!.OffsetX);
            Assert.Equal(-4.625f, reloadedJump.OffsetY);
            Assert.Equal(1.65f, reloadedJump.Scale);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void TrySave_WhenAtomicReplaceFails_PreservesOriginalFileAndCleansTempFile()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tmod-mobile-e30-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string filePath = Path.Combine(tempDir, "tModMobile_layouts.json");
            LayoutProfileCollection original = LayoutProfileStore.CreateDefaultCollection();
            Assert.True(LayoutProfileStore.TrySave(filePath, original, out _));
            string originalBytes = File.ReadAllText(filePath);

            LayoutProfileCollection updated = original.Clone();
            updated.CreateProfile("Novo");

            bool saved = LayoutProfileStore.TrySave(
                filePath,
                updated,
                out string? error,
                atomicReplace: (_, _) => throw new IOException("Simulated disk full"));

            Assert.False(saved);
            Assert.NotNull(error);
            Assert.Equal(originalBytes, File.ReadAllText(filePath));
            Assert.Empty(Directory.GetFiles(tempDir, "*.tmp"));
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void CustomButtonValidation_EnforcesBoundsEncodingPrecisionAndConflicts()
    {
        // E31: VanillaIconId bounds [1, itemCount - 1]
        Assert.False(LayoutProfileStore.IsValidVanillaIconId(0, 5400));
        Assert.False(LayoutProfileStore.IsValidVanillaIconId(-5, 5400));
        Assert.True(LayoutProfileStore.IsValidVanillaIconId(1, 5400));
        Assert.True(LayoutProfileStore.IsValidVanillaIconId(5399, 5400));
        Assert.False(LayoutProfileStore.IsValidVanillaIconId(5400, 5400));

        // E33: Ordinal keybind comparison and preserved graphemes/accents
        Assert.True(LayoutProfileStore.KeybindMatchesOrdinal("CalamityMod/Rage", "CalamityMod", "Rage"));
        Assert.False(LayoutProfileStore.KeybindMatchesOrdinal("calamitymod/rage", "CalamityMod", "Rage"));
        Assert.True(LayoutProfileStore.KeybindMatchesOrdinal("Jump", "Vanilla", "Jump"));

        // E34: Non-finite and out-of-range clamping, invalid hex fallback
        var btn = new CustomKeybindButtonSpec
        {
            ModName = "CalamityMod",
            KeybindName = "AçãoEspecial",
            Label = "Ação é ç 🛡️",
            ColorHex = "not-a-hex",
            VanillaIconId = -3,
            NormalizedX = float.NaN,
            NormalizedY = 2.5f,
            Scale = float.PositiveInfinity,
            Opacity = 0.01f
        };
        LayoutProfileStore.NormalizeCustomButton(btn);
        Assert.Equal("Ação é ç 🛡️", btn.Label);
        Assert.Equal("#D7E1F0", btn.ColorHex);
        Assert.Equal(0, btn.VanillaIconId);
        Assert.Equal(0.72f, btn.NormalizedX, 3);
        Assert.Equal(1.0f, btn.NormalizedY);
        Assert.Equal(1.0f, btn.Scale);
        Assert.Equal(0.1f, btn.Opacity);

        // T-06-21 / Conflict detection on overlapping custom buttons
        var vp = new tModMobile.Domain.Input.ViewportSnapshot(2400f, 1080f, 1f, 1f, 0f, 0f, 1f);
        var safe = new tModMobile.Domain.Input.RectF(96f, 32f, 2208f, 1015f);
        HudLayout baseLayout = HudLayoutBuilder.Build(vp, safe, 1f, MovementStickMode.Dynamic, HotbarOrientation.TwoColumns, true, 0, false, default);
        var profile = new LayoutProfile { ShowCycleProfileButton = false };
        profile.CustomButtons.Add(new CustomKeybindButtonSpec { Id = "a", NormalizedX = 0.5f, NormalizedY = 0.5f });
        profile.CustomButtons.Add(new CustomKeybindButtonSpec { Id = "b", NormalizedX = 0.5f, NormalizedY = 0.5f });
        AppliedHudLayout applied = ProfileLayoutApplier.Apply(baseLayout, profile, safe, 1f);
        Assert.True(ProfileLayoutApplier.HasAnyConflict(applied, out _, out var customConflicts));
        Assert.Contains("a", customConflicts);
        Assert.Contains("b", customConflicts);
    }

    [Fact]
    public void LegacyJsonWithoutNewPhase7Fields_LoadsWithSafeDefaults()
    {
        const string legacyJson = """
        {
          "activeIndex": 0,
          "profiles": [
            {
              "name": "Legado",
              "snapToGrid": false,
              "gridSizePx": 32,
              "customButtons": [
                {
                  "id": "legacy1",
                  "modName": "Vanilla",
                  "keybindName": "Jump",
                  "label": "JMP",
                  "vanillaIconId": 100
                }
              ]
            }
          ]
        }
        """;

        Assert.True(LayoutProfileStore.TryDeserialize(legacyJson, out LayoutProfileCollection col, out LayoutLoadStatus status));
        Assert.Equal(LayoutLoadStatus.Loaded, status);
        LayoutProfile p = col.ActiveProfile;
        Assert.Equal("Legado", p.Name);
        Assert.True(p.ShowGrid);
        Assert.False(p.SnapToGrid);
        Assert.Equal(32, p.GridSizePx);
        Assert.Equal(ProfileScope.Global, p.Scope);
        Assert.Empty(p.LinkedMods);

        CustomKeybindButtonSpec btn = Assert.Single(p.CustomButtons);
        Assert.Equal(100, btn.VanillaIconId);
        Assert.Null(btn.IconKey);
        Assert.Null(btn.Initials);
    }

    [Fact]
    public void Validate_NormalizesScopeLinkedModsIconKeyAndInitials()
    {
        var col = new LayoutProfileCollection
        {
            ActiveIndex = 0,
            Profiles =
            {
                new LayoutProfile
                {
                    Name = "EmptyPack",
                    Scope = ProfileScope.Modpack,
                    LinkedMods = { "   ", "" }
                },
                new LayoutProfile
                {
                    Name = "RealPack",
                    Scope = ProfileScope.Modpack,
                    LinkedMods = { "ZMod", "  AMod  ", "ZMod", "" },
                    ShowGrid = false,
                    CustomButtons =
                    {
                        new CustomKeybindButtonSpec { IconKey = "item:../bad", Initials = "abcdef" },
                        new CustomKeybindButtonSpec { IconKey = "item:CalamityMod/Muramasa", Initials = "" }
                    }
                }
            }
        };

        LayoutProfileStore.Validate(col);

        Assert.Equal(ProfileScope.Global, col.Profiles[0].Scope);
        Assert.Empty(col.Profiles[0].LinkedMods);

        Assert.Equal(ProfileScope.Modpack, col.Profiles[1].Scope);
        Assert.Equal(new[] { "AMod", "ZMod" }, col.Profiles[1].LinkedMods);
        Assert.False(col.Profiles[1].ShowGrid);
        Assert.Null(col.Profiles[1].CustomButtons[0].IconKey);
        Assert.Equal("abcd", col.Profiles[1].CustomButtons[0].Initials);
        Assert.Equal("item:CalamityMod/Muramasa", col.Profiles[1].CustomButtons[1].IconKey);
        Assert.Equal(string.Empty, col.Profiles[1].CustomButtons[1].Initials);
    }

    [Fact]
    public void DuplicateProfile_And_DeleteProfile_MaintainValidActiveIndex()
    {
        LayoutProfileCollection col = LayoutProfileStore.CreateDefaultCollection();
        col.ActiveIndex = 1;
        col.ActiveProfile.ShowGrid = false;

        LayoutProfile dup = col.DuplicateProfile(1);
        Assert.Equal("Construção (Cópia)", dup.Name);
        Assert.False(dup.ShowGrid);
        Assert.Equal(5, col.Profiles.Count);
        Assert.Equal(4, col.ActiveIndex);

        Assert.True(col.DeleteProfile(4));
        Assert.Equal(4, col.Profiles.Count);
        Assert.Equal(3, col.ActiveIndex);

        Assert.True(col.DeleteProfile(0));
        Assert.True(col.DeleteProfile(0));
        Assert.True(col.DeleteProfile(0));
        Assert.Single(col.Profiles);
        Assert.False(col.DeleteProfile(0));
        Assert.Single(col.Profiles);
    }

    [Fact]
    public void VanillaUiOverrides_RoundTripDefaultSafelyAndClampBounds()
    {
        // Legacy JSON missing Minimap/InfoAccs loads with mobile-friendly defaults.
        LayoutProfileCollection legacy = LayoutProfileStore.DeserializeOrDefault("{\"activeIndex\":0,\"profiles\":[{\"name\":\"Old\"}]}");
        Assert.True(legacy.ActiveProfile.Minimap.Enabled);
        Assert.False(legacy.ActiveProfile.Minimap.UseCustomPosition);
        Assert.Equal(0.72f, legacy.ActiveProfile.Minimap.Scale, 3);
        Assert.True(legacy.ActiveProfile.InfoAccs.Enabled);
        Assert.False(legacy.ActiveProfile.InfoAccs.UseCustomPosition);
        Assert.Equal(0.90f, legacy.ActiveProfile.InfoAccs.Scale, 3);

        // Out-of-bounds and NaN values clamp cleanly on Validate.
        legacy.ActiveProfile.Minimap.NormalizedX = float.NaN;
        legacy.ActiveProfile.Minimap.NormalizedY = 2.0f;
        legacy.ActiveProfile.Minimap.Scale = 0.05f;
        legacy.ActiveProfile.InfoAccs.Scale = 9.0f;
        string json = LayoutProfileStore.Serialize(legacy);
        LayoutProfileCollection reloaded = LayoutProfileStore.DeserializeOrDefault(json);

        Assert.Equal(0.88f, reloaded.ActiveProfile.Minimap.NormalizedX, 3);
        Assert.Equal(1.0f, reloaded.ActiveProfile.Minimap.NormalizedY, 3);
        Assert.Equal(VanillaUiLayoutMath.MinVanillaScale, reloaded.ActiveProfile.Minimap.Scale, 3);
        Assert.Equal(VanillaUiLayoutMath.MaxVanillaScale, reloaded.ActiveProfile.InfoAccs.Scale, 3);

        var safe = new tModMobile.Domain.Input.RectF(96f, 32f, 2208f, 1016f);
        tModMobile.Domain.Input.RectF mmDefault = VanillaUiLayoutMath.ComputeMinimapRect(
            LayoutProfile.CreateDefaultMinimapOverride(), safe, 1.5f, 2400f, 1080f);
        Assert.True(mmDefault.X >= 0f && mmDefault.X + mmDefault.Width <= 2400f);
        Assert.True(mmDefault.Y >= 0f && mmDefault.Y + mmDefault.Height <= 1080f);

        var customInfo = new VanillaUiElementOverride { Enabled = true, UseCustomPosition = true, NormalizedX = 0.1f, NormalizedY = 0.2f, Scale = 0.8f };
        tModMobile.Domain.Input.RectF infoCustom = VanillaUiLayoutMath.ComputeInfoAccsRect(customInfo, safe, 1.5f, 2400f, 1080f, true);
        Assert.True(infoCustom.X >= 0f && infoCustom.X + infoCustom.Width <= 2400f);
        Assert.True(infoCustom.Y >= 0f && infoCustom.Y + infoCustom.Height <= 1080f);
        Assert.True(infoCustom.X < 600f);
    }

    [Fact]
    public void KeybindTriggerTracker_EmitsExactJustPressedAndJustReleasedTransitions()
    {
        var tracker = new KeybindTriggerTracker();
        const string key = "TerrariaOverhaul/Dodgeroll";

        // Tap: Tick 1 fire -> JustPressed=true, Current=true, Old=false; Tick 2 release.
        tracker.BeginTick();
        KeybindTriggerState tapDown = tracker.Fire(key);
        Assert.True(tapDown.Current);
        Assert.False(tapDown.Old);
        Assert.True(tapDown.JustPressed);
        Assert.False(tapDown.JustReleased);
        Assert.Empty(tracker.CollectReleased());

        tracker.BeginTick();
        Assert.Equal(new[] { key }, tracker.CollectReleased());
        Assert.Empty(tracker.OwnedKeys);

        // Hold: Tick 1 JustPressed=true; Tick 2 held (Current=true, Old=true, JustPressed=false); Tick 3 release.
        tracker.BeginTick();
        Assert.True(tracker.Fire(key).JustPressed);
        Assert.Empty(tracker.CollectReleased());

        tracker.BeginTick();
        KeybindTriggerState held = tracker.Fire(key);
        Assert.True(held.Current);
        Assert.True(held.Old);
        Assert.False(held.JustPressed);
        Assert.False(held.JustReleased);
        Assert.Empty(tracker.CollectReleased());

        Assert.Equal(new[] { key }, tracker.ReleaseAll());
        Assert.Empty(tracker.OwnedKeys);
    }

    [Fact]
    public void MoveStickActivationScale_DefaultsClampsSanitizesAndRoundTrips()
    {
        // Legacy JSON missing moveStickActivationScale gets default 1.60f
        LayoutProfileCollection legacy = LayoutProfileStore.DeserializeOrDefault("{\"activeIndex\":0,\"profiles\":[{\"name\":\"Old\"}]}");
        Assert.Equal(HudLayoutBuilder.DefaultMoveStickActivationScale, legacy.ActiveProfile.MoveStickActivationScale, 3);

        // Valid custom value round-trips
        legacy.ActiveProfile.MoveStickActivationScale = 2.25f;
        LayoutProfileCollection reloaded = LayoutProfileStore.DeserializeOrDefault(LayoutProfileStore.Serialize(legacy));
        Assert.Equal(2.25f, reloaded.ActiveProfile.MoveStickActivationScale, 3);

        // Out-of-bounds and NaN values clamp safely
        reloaded.ActiveProfile.MoveStickActivationScale = 0.1f;
        LayoutProfileStore.Validate(reloaded);
        Assert.Equal(HudLayoutBuilder.MinMoveStickActivationScale, reloaded.ActiveProfile.MoveStickActivationScale, 3);

        reloaded.ActiveProfile.MoveStickActivationScale = 9.0f;
        LayoutProfileStore.Validate(reloaded);
        Assert.Equal(HudLayoutBuilder.MaxMoveStickActivationScale, reloaded.ActiveProfile.MoveStickActivationScale, 3);

        reloaded.ActiveProfile.MoveStickActivationScale = float.NaN;
        LayoutProfileStore.Validate(reloaded);
        Assert.Equal(HudLayoutBuilder.DefaultMoveStickActivationScale, reloaded.ActiveProfile.MoveStickActivationScale, 3);
    }
}
