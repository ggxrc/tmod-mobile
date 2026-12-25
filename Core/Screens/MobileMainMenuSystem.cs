#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.States;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using tModMobile.Common.Config;
using tModMobile.Core.Assets;
using tModMobile.Core.Touch;
using tModMobile.Domain.Hud;
using tModMobile.Domain.Input;
using tModMobile.Domain.Screens;
using InputMode = tModMobile.Domain.Input.InputMode;

namespace tModMobile.Core.Screens;

public sealed class MobileMainMenuSystem : ModSystem
{
    public static InertialScrollPhysics ScrollPhysics { get; } = new();
    private static readonly MenuTapTracker TapTracker = new();

    private static long? _dragFingerId;
    private static float _lastDragY;
    private static int _contextToken;
    private static int _focusedIndex = -1;
    private static string _lastA1Key = string.Empty;
    private static bool _isTransitioning;

    private readonly record struct TitleEntry(string Label, Action Execute);

    public static bool IsActive =>
        !Main.dedServ &&
        Main.gameMenu &&
        ModContent.GetInstance<MobileConfig>().Enabled &&
        TouchEngineSystem.CurrentMode == InputMode.Touch &&
        HudAtlas.IsLoaded;

    public static MenuScreenKind CurrentScreenKind
    {
        get
        {
            if (!Main.gameMenu)
                return MenuScreenKind.Unknown;

            UIState? state = Main.MenuUI?.CurrentState;
            if (state is UICharacterSelect)
                return MenuScreenKind.CharacterSelect;
            if (state is UIWorldSelect)
                return MenuScreenKind.WorldSelect;
            if (state is UIWorldLoad)
                return MenuScreenKind.WorldLoad;
            if (state is UICharacterCreation || state is UIWorldCreation)
                return MenuScreenKind.Creation;
            if (state != null)
                return MenuScreenKind.OtherUiState;

            return Main.menuMode == 0 ? MenuScreenKind.ClassicTitle : MenuScreenKind.Unknown;
        }
    }

    public static void CancelContext() => ResetContext();

    public static void ResetContext()
    {
        _contextToken++;
        _dragFingerId = null;
        _lastDragY = 0f;
        _focusedIndex = -1;
        _isTransitioning = false;
        TapTracker.Reset();
        ScrollPhysics.Reset();

        if (!Main.gameMenu)
            _lastA1Key = string.Empty;
    }

    public override void Unload()
    {
        ResetContext();
        _lastA1Key = string.Empty;
    }

    public override void PostUpdateInput()
    {
        if (Main.dedServ || !Main.gameMenu)
            return;

        RecordA1TransitionIfChanged();

        if (!IsActive)
            return;

        MenuScreenKind kind = CurrentScreenKind;
        if (kind == MenuScreenKind.ClassicTitle)
        {
            MenuTitleLayout layout = BuildCurrentTitleLayout(out _);
            ScrollPhysics.Step(1f / 60f, 0f, layout.MaxScroll);
        }
    }

    public static bool HitTest(PointF pos, out string targetId, out bool isConsumed)
    {
        targetId = string.Empty;
        isConsumed = false;

        if (!IsActive)
            return false;

        MenuScreenKind kind = CurrentScreenKind;
        if (kind == MenuScreenKind.ClassicTitle)
        {
            MenuTitleLayout layout = BuildCurrentTitleLayout(out _);
            foreach (MenuEntrySlot entry in layout.Entries)
            {
                if (entry.HitRect.Contains(pos.X, pos.Y))
                {
                    targetId = $"menu:title:{entry.Index}";
                    isConsumed = true;
                    return true;
                }
            }

            if (layout.ColumnViewport.Contains(pos.X, pos.Y))
            {
                targetId = "menu:title:scroll";
                isConsumed = true;
                return true;
            }
        }

        return false;
    }

    public static void ProcessTouchEvent(RawTouchEvent evt, PointF pos, string targetId = "")
    {
        if (!IsActive)
            return;

        MenuScreenKind kind = CurrentScreenKind;
        if (kind != MenuScreenKind.ClassicTitle)
            return;

        float dragSlop = 14f * Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);

        switch (evt.Phase)
        {
            case TouchPhase.Down:
                _dragFingerId = evt.FingerId;
                _lastDragY = pos.Y;
                ScrollPhysics.SetVelocity(0f);
                if (targetId.StartsWith("menu:title:", StringComparison.Ordinal) && targetId != "menu:title:scroll")
                    TapTracker.OnDown(evt.FingerId, targetId, pos.X, pos.Y, _contextToken);
                break;

            case TouchPhase.Move:
                if (_dragFingerId == evt.FingerId)
                {
                    float dy = pos.Y - _lastDragY;
                    _lastDragY = pos.Y;
                    if (TapTracker.OnMove(evt.FingerId, pos.X, pos.Y, dragSlop) || targetId == "menu:title:scroll")
                    {
                        MenuTitleLayout layout = BuildCurrentTitleLayout(out _);
                        if (layout.MaxScroll > 0f)
                        {
                            ScrollPhysics.SetPosition(ScrollPhysics.Position - dy, 0f, layout.MaxScroll);
                            ScrollPhysics.SetVelocity(-dy * 24f);
                        }
                    }
                }
                break;

            case TouchPhase.Up:
                if (_dragFingerId == evt.FingerId)
                    _dragFingerId = null;

                HitTest(pos, out string currentHit, out _);
                if (TapTracker.OnUp(evt.FingerId, currentHit, _contextToken, out string confirmedId) && !_isTransitioning)
                    ExecuteTitleAction(confirmedId);
                break;

            case TouchPhase.Cancel:
                if (_dragFingerId == evt.FingerId)
                    _dragFingerId = null;
                TapTracker.OnCancel(evt.FingerId);
                break;
        }
    }

    public static void DrawMenuContent(SpriteBatch spriteBatch)
    {
        if (!IsActive)
            return;

        RecordA1TransitionIfChanged();

        if (HudAtlas.Texture is not { } atlas || FontAssets.MouseText?.Value is not { } font)
            return;

        if (CurrentScreenKind == MenuScreenKind.ClassicTitle)
            DrawClassicTitle(spriteBatch, atlas, font);
    }

    private static void DrawClassicTitle(SpriteBatch spriteBatch, Texture2D atlas, DynamicSpriteFont font)
    {
        MenuTitleLayout layout = BuildCurrentTitleLayout(out IReadOnlyList<TitleEntry> entries);
        Rectangle whiteSrc = new(
            HudAtlasMap.WhitePixel.X,
            HudAtlasMap.WhitePixel.Y,
            HudAtlasMap.WhitePixel.Width,
            HudAtlasMap.WhitePixel.Height);

        Rectangle colRect = ToRect(layout.ColumnViewport);
        if (colRect.Width <= 0 || colRect.Height <= 0)
            return;

        // Neutralize only the classic menu list region with a subtle backdrop while keeping theme, logo & version visible.
        spriteBatch.Draw(atlas, colRect, whiteSrc, new Color(10, 13, 18) * 0.64f);
        HudAtlas.DrawPanel(spriteBatch, colRect, new Color(29, 37, 68) * 0.85f, borderScale: TouchEngineSystem.CurrentResponsiveScale);

        string pressedId = TapTracker.ActiveId;
        foreach (MenuEntrySlot slot in layout.Entries)
        {
            if (slot.Index < 0 || slot.Index >= entries.Count)
                continue;

            Rectangle clipped = ToRect(slot.HitRect);
            if (clipped.Width <= 0 || clipped.Height < 12)
                continue;

            string slotId = $"menu:title:{slot.Index}";
            bool isPressed = pressedId == slotId;
            Color bg = isPressed ? new Color(76, 97, 162) * 0.90f : new Color(50, 66, 122) * 0.72f;
            spriteBatch.Draw(atlas, clipped, whiteSrc, bg);

            Color border = isPressed ? new Color(245, 197, 66) : new Color(215, 225, 240) * 0.85f;
            HudAtlas.DrawPanel(spriteBatch, clipped, border, borderScale: TouchEngineSystem.CurrentResponsiveScale);

            string label = entries[slot.Index].Label;
            float maxTextW = Math.Max(32f, clipped.Width - 24f);
            Vector2 measured = font.MeasureString(label);
            float scale = Math.Min(layout.TextScale * 0.95f, maxTextW / Math.Max(1f, measured.X));
            scale = Math.Clamp(scale, 0.45f, 2.2f);
            Vector2 textSize = measured * scale;
            Vector2 pos = new(
                clipped.X + (clipped.Width - textSize.X) * 0.5f,
                clipped.Y + (clipped.Height - textSize.Y) * 0.5f);

            Color textColor = isPressed ? new Color(255, 224, 125) : new Color(242, 246, 252);
            HudAtlas.DrawLabel(spriteBatch, font, label, pos, textColor, scale, outline: true);
        }
    }

    private static MenuTitleLayout BuildCurrentTitleLayout(out IReadOnlyList<TitleEntry> entries)
    {
        entries = GetClassicTitleEntries();
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float h = Main.screenHeight > 0 ? Main.screenHeight : 1080f;
        float s = TouchEngineSystem.CurrentResponsiveScale;
        return MobileMenuLayout.ComputeTitleLayout(safe, h, s, entries.Count, ScrollPhysics.Position, _focusedIndex);
    }

    private static IReadOnlyList<TitleEntry> GetClassicTitleEntries() => new TitleEntry[]
    {
        new(SafeMenuText(12, "Single Player"), () =>
        {
            SoundEngine.PlaySound(SoundID.MenuOpen);
            Main.OpenCharacterSelectUI();
        }),
        new(SafeMenuText(13, "Multiplayer"), () =>
        {
            SoundEngine.PlaySound(SoundID.MenuOpen);
            Main.menuMode = 12;
        }),
        new("Mods", () =>
        {
            SoundEngine.PlaySound(SoundID.MenuOpen);
            Main.menuMode = 10000;
        }),
        new(SafeMenuText(131, "Achievements"), () =>
        {
            SoundEngine.PlaySound(SoundID.MenuOpen);
            Main.OpenAchievements();
        }),
        new(SafeMenuText(14, "Settings"), () =>
        {
            SoundEngine.PlaySound(SoundID.MenuOpen);
            Main.menuMode = 11;
        }),
        new(SafeMenuText(15, "Exit"), () =>
        {
            SoundEngine.PlaySound(SoundID.MenuClose);
            Main.instance.Exit();
        })
    };

    private static string SafeMenuText(int index, string fallback)
    {
        if (Lang.menu != null && index >= 0 && index < Lang.menu.Length)
        {
            string? val = Lang.menu[index]?.Value;
            if (!string.IsNullOrWhiteSpace(val))
                return val;
        }

        return fallback;
    }

    private static void ExecuteTitleAction(string confirmedId)
    {
        if (!confirmedId.StartsWith("menu:title:", StringComparison.Ordinal))
            return;

        if (!int.TryParse(confirmedId.AsSpan("menu:title:".Length), out int index))
            return;

        IReadOnlyList<TitleEntry> entries = GetClassicTitleEntries();
        if (index < 0 || index >= entries.Count)
            return;

        _focusedIndex = index;
        _isTransitioning = true;
        entries[index].Execute();
    }

    private static void RecordA1TransitionIfChanged()
    {
        MenuScreenKind kind = CurrentScreenKind;
        string stateName = Main.MenuUI?.CurrentState?.GetType().Name ?? "None";
        int playerCount = Main.PlayerList?.Count ?? 0;
        int worldCount = Main.WorldList?.Count ?? 0;
        string key = $"{kind}:{Main.menuMode}:{stateName}:{playerCount}:{worldCount}";
        if (key == _lastA1Key)
            return;

        _lastA1Key = key;
        if (ModLoader.TryGetMod("tModMobile", out Mod mod))
            mod.Logger.Info($"[A1] Menu={kind} mode={Main.menuMode} state={stateName} players={playerCount} worlds={worldCount}");
    }

    private static Rectangle ToRect(RectF r) => new(
        (int)MathF.Round(r.X),
        (int)MathF.Round(r.Y),
        Math.Max(0, (int)MathF.Round(r.Width)),
        Math.Max(0, (int)MathF.Round(r.Height)));
}
