#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ModLoader;
using Terraria.UI;
using tModMobile.Common.Config;
using tModMobile.Core.Assets;
using tModMobile.Core.Touch;
using tModMobile.Domain.Editor;
using tModMobile.Domain.Hud;
using InputMode = tModMobile.Domain.Input.InputMode;

namespace tModMobile.Core.Editor;

public static class ModKeybindBridge
{
    public static IReadOnlyDictionary<string, List<string>> GetGroupedKeybinds()
    {
        var grouped = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var mode = PlayerInput.CurrentProfile?.InputModes[Terraria.GameInput.InputMode.Keyboard];
        if (mode == null)
            return grouped;

        foreach (string key in mode.KeyStatus.Keys)
        {
            int slash = key.IndexOf('/');
            string modName = slash > 0 ? key.Substring(0, slash) : "Vanilla";
            string bindName = slash > 0 ? key.Substring(slash + 1) : key;
            if (!grouped.TryGetValue(modName, out List<string>? list))
            {
                list = new List<string>();
                grouped[modName] = list;
            }

            list.Add(bindName);
        }

        return grouped;
    }

    public static void FireKeybind(string modName, string keybindName)
    {
        var mode = PlayerInput.CurrentProfile?.InputModes[Terraria.GameInput.InputMode.Keyboard];
        if (mode == null)
            return;

        string fullKey = modName.Equals("Vanilla", StringComparison.OrdinalIgnoreCase)
            ? keybindName
            : $"{modName}/{keybindName}";

        if (mode.KeyStatus.TryGetValue(fullKey, out List<string>? assigned) && assigned.Count > 0)
            PlayerInput.Triggers.Current.KeyStatus[assigned[0]] = true;
    }
}

public sealed class TouchControlsEditorSystem : ModSystem
{
    private static readonly string SaveFileName = "tModMobile_layouts.json";
    public static LayoutProfileCollection Profiles { get; private set; } = LayoutProfileStore.CreateDefaultCollection();
    public static EditorSessionState Session { get; } = new();
    public static bool IsEditorOpen => Session.IsOpen;

    private static string SaveFilePath => Path.Combine(Main.SavePath, SaveFileName);

    public override void Load()
    {
        if (Main.dedServ)
            return;

        LoadProfiles();
    }

    public override void Unload()
    {
        if (Session.IsOpen)
            Session.Cancel();
    }

    public static void LoadProfiles()
    {
        try
        {
            if (File.Exists(SaveFilePath))
            {
                string json = File.ReadAllText(SaveFilePath);
                Profiles = LayoutProfileStore.DeserializeOrDefault(json);
                return;
            }
        }
        catch (IOException)
        {
        }

        Profiles = LayoutProfileStore.CreateDefaultCollection();
    }

    public static void SaveProfiles()
    {
        try
        {
            string json = LayoutProfileStore.Serialize(Profiles);
            File.WriteAllText(SaveFilePath, json);
        }
        catch (IOException)
        {
        }
    }

    public static void OpenEditor()
    {
        Session.Open(Profiles.ActiveProfile);
    }

    public static void ApplyEditor()
    {
        LayoutProfile? applied = Session.Apply();
        if (applied == null)
            return;

        Profiles.Profiles[Profiles.ActiveIndex] = applied;
        SaveProfiles();
    }

    public static void CancelEditor()
    {
        Session.Cancel();
    }

    public static void CycleActiveProfile()
    {
        Profiles.CycleNext();
        SaveProfiles();
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        int mouseTextIndex = layers.FindIndex(l => l.Name.Equals("Vanilla: Mouse Text", StringComparison.Ordinal));
        int insertIndex = mouseTextIndex >= 0 ? mouseTextIndex : layers.Count;

        layers.Insert(insertIndex, new LegacyGameInterfaceLayer(
            "tModMobile: Controls Editor",
            () =>
            {
                if (!Main.dedServ &&
                    ModContent.GetInstance<MobileConfig>().Enabled &&
                    TouchEngineSystem.CurrentMode == InputMode.Touch &&
                    Session.IsOpen)
                {
                    DrawFunctionalEditorBar(Main.spriteBatch);
                }

                return true;
            },
            InterfaceScaleType.None));
    }

    private static void DrawFunctionalEditorBar(SpriteBatch spriteBatch)
    {
        Texture2D? atlas = HudAtlas.Texture;
        DynamicSpriteFont? font = FontAssets.MouseText?.Value;
        if (atlas == null || font == null)
            return;

        // Functional placeholder bar (final visual design deferred to Phase 6)
        string header = $"[EDITOR] Perfil: {Session.WorkingCopy.Name} | Snap: {(Session.WorkingCopy.SnapToGrid ? "ON" : "OFF")} | Apply / Cancel / Reset";
        spriteBatch.End();
        try
        {
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null);
            var panelRect = new Rectangle(Main.screenWidth / 2 - 260, 24, 520, 40);
            AtlasRect pill = HudAtlasMap.BadgePill;
            spriteBatch.Draw(atlas, panelRect, new Rectangle(pill.X, pill.Y, pill.Width, pill.Height), new Color(20, 28, 48, 220));
            spriteBatch.DrawString(font, header, new Vector2(panelRect.X + 12, panelRect.Y + 10), Color.White);
        }
        finally
        {
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null);
        }
    }
}
