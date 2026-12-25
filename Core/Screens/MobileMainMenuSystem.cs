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
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.WorldBuilding;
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
    private static int _selectedIndex;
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
            if (state is UIWorldLoad || Main.menuMode == 10)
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
        _selectedIndex = 0;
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
        else if (kind == MenuScreenKind.CharacterSelect || kind == MenuScreenKind.WorldSelect)
        {
            SelectPanelLayout layout = BuildCurrentSelectLayout(kind);
            if (layout.MaxScroll > 0f)
                ScrollPhysics.Step(1f / 60f, 0f, layout.MaxScroll);
            else
                ScrollPhysics.Reset();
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
        else if (kind == MenuScreenKind.CharacterSelect || kind == MenuScreenKind.WorldSelect)
        {
            SelectPanelLayout layout = BuildCurrentSelectLayout(kind);
            if (layout.BackButtonRect.Contains(pos.X, pos.Y))
            {
                targetId = "menu:select:back";
                isConsumed = true;
                return true;
            }

            if (layout.CreateButtonRect.Contains(pos.X, pos.Y))
            {
                targetId = "menu:select:create";
                isConsumed = true;
                return true;
            }

            foreach (SelectPanelItemSlot item in layout.Items)
            {
                if (item.PlayHitRect.Contains(pos.X, pos.Y))
                {
                    targetId = $"menu:select:play:{item.Index}";
                    isConsumed = true;
                    return true;
                }

                if (item.DeleteHitRect.Contains(pos.X, pos.Y))
                {
                    targetId = $"menu:select:delete:{item.Index}";
                    isConsumed = true;
                    return true;
                }

                if (item.HitRect.Contains(pos.X, pos.Y))
                {
                    targetId = $"menu:select:row:{item.Index}";
                    isConsumed = true;
                    return true;
                }
            }

            if (layout.ListViewport.Contains(pos.X, pos.Y))
            {
                targetId = "menu:select:scroll";
                isConsumed = true;
                return true;
            }

            if (layout.PanelRect.Contains(pos.X, pos.Y))
            {
                targetId = "menu:select:panel";
                isConsumed = true;
                return true;
            }
        }
        else if (kind == MenuScreenKind.WorldLoad)
        {
            WorldLoadLayout layout = BuildCurrentWorldLoadLayout(out _);
            if (layout.CancelButtonRect.Contains(pos.X, pos.Y))
            {
                targetId = "menu:worldload:cancel";
                isConsumed = true;
                return true;
            }

            targetId = "menu:worldload:panel";
            isConsumed = true;
            return true;
        }

        return false;
    }

    public static void ProcessTouchEvent(RawTouchEvent evt, PointF pos, string targetId = "")
    {
        if (!IsActive)
            return;

        MenuScreenKind kind = CurrentScreenKind;
        if (kind == MenuScreenKind.WorldLoad)
        {
            switch (evt.Phase)
            {
                case TouchPhase.Down:
                    if (targetId == "menu:worldload:cancel")
                        TapTracker.OnDown(evt.FingerId, targetId, pos.X, pos.Y, _contextToken);
                    break;
                case TouchPhase.Move:
                    float slop = 14f * Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);
                    TapTracker.OnMove(evt.FingerId, pos.X, pos.Y, slop);
                    break;
                case TouchPhase.Up:
                    HitTest(pos, out string currentHit, out _);
                    if (TapTracker.OnUp(evt.FingerId, currentHit, _contextToken, out string confirmed) &&
                        confirmed == "menu:worldload:cancel")
                    {
                        SoundEngine.PlaySound(SoundID.MenuClose);
                        if (!InvokeNativeFooterButton(isCreate: false))
                            Main.menuMode = 6;
                    }
                    break;
                case TouchPhase.Cancel:
                    TapTracker.OnCancel(evt.FingerId);
                    break;
            }
            return;
        }

        if (kind != MenuScreenKind.ClassicTitle &&
            kind != MenuScreenKind.CharacterSelect &&
            kind != MenuScreenKind.WorldSelect)
        {
            return;
        }

        float dragSlop = 14f * Math.Max(0.5f, TouchEngineSystem.CurrentResponsiveScale);

        switch (evt.Phase)
        {
            case TouchPhase.Down:
                _dragFingerId = evt.FingerId;
                _lastDragY = pos.Y;
                ScrollPhysics.SetVelocity(0f);
                if (!string.IsNullOrEmpty(targetId) &&
                    targetId != "menu:title:scroll" &&
                    targetId != "menu:select:scroll" &&
                    targetId != "menu:select:panel")
                {
                    TapTracker.OnDown(evt.FingerId, targetId, pos.X, pos.Y, _contextToken);
                }
                break;

            case TouchPhase.Move:
                if (_dragFingerId == evt.FingerId)
                {
                    float dy = pos.Y - _lastDragY;
                    _lastDragY = pos.Y;
                    if (TapTracker.OnMove(evt.FingerId, pos.X, pos.Y, dragSlop) ||
                        targetId == "menu:title:scroll" ||
                        targetId == "menu:select:scroll")
                    {
                        if (kind == MenuScreenKind.ClassicTitle)
                        {
                            MenuTitleLayout layout = BuildCurrentTitleLayout(out _);
                            if (layout.MaxScroll > 0f)
                            {
                                ScrollPhysics.SetPosition(ScrollPhysics.Position - dy, 0f, layout.MaxScroll);
                                ScrollPhysics.SetVelocity(-dy * 24f);
                            }
                        }
                        else
                        {
                            SelectPanelLayout layout = BuildCurrentSelectLayout(kind);
                            if (layout.MaxScroll > 0f && layout.ListViewport.Contains(pos.X, pos.Y))
                            {
                                ScrollPhysics.SetPosition(ScrollPhysics.Position - dy, 0f, layout.MaxScroll);
                                ScrollPhysics.SetVelocity(-dy * 24f);
                            }
                        }
                    }
                }
                break;

            case TouchPhase.Up:
                if (_dragFingerId == evt.FingerId)
                    _dragFingerId = null;

                HitTest(pos, out string currentHit, out _);
                if (TapTracker.OnUp(evt.FingerId, currentHit, _contextToken, out string confirmedId) && !_isTransitioning)
                {
                    if (kind == MenuScreenKind.ClassicTitle)
                        ExecuteTitleAction(confirmedId);
                    else
                        ExecuteSelectAction(kind, confirmedId);
                }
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

        MenuScreenKind kind = CurrentScreenKind;
        if (kind == MenuScreenKind.ClassicTitle)
            DrawClassicTitle(spriteBatch, atlas, font);
        else if (kind == MenuScreenKind.CharacterSelect || kind == MenuScreenKind.WorldSelect)
            DrawSelectPanel(spriteBatch, atlas, font, kind);
        else if (kind == MenuScreenKind.WorldLoad)
            DrawWorldLoad(spriteBatch, atlas, font);
    }

    private static void DrawWorldLoad(SpriteBatch spriteBatch, Texture2D atlas, DynamicSpriteFont font)
    {
        WorldLoadLayout layout = BuildCurrentWorldLoadLayout(out WorldLoadSnapshot snapshot);
        float s = TouchEngineSystem.CurrentResponsiveScale;

        Rectangle whiteSrc = new(
            HudAtlasMap.WhitePixel.X,
            HudAtlasMap.WhitePixel.Y,
            HudAtlasMap.WhitePixel.Width,
            HudAtlasMap.WhitePixel.Height);

        int sw = Math.Max(1, Main.screenWidth);
        int sh = Math.Max(1, Main.screenHeight);
        spriteBatch.Draw(atlas, new Rectangle(0, 0, sw, sh), whiteSrc, new Color(10, 13, 18) * 0.64f);

        Rectangle panelRect = ToRect(layout.PanelRect);
        spriteBatch.Draw(atlas, panelRect, whiteSrc, new Color(29, 37, 68) * 0.94f);
        HudAtlas.DrawPanel(spriteBatch, panelRect, new Color(215, 225, 240), borderScale: s);

        string stageText = string.IsNullOrWhiteSpace(snapshot.StageMessage)
            ? (snapshot.IsGenerating ? "Gerando mundo…" : "Carregando mundo…")
            : snapshot.StageMessage;
        DrawCenteredLabel(spriteBatch, font, stageText, ToRect(layout.StageTextRect), new Color(242, 246, 252), layout.TextScale, outline: true);

        if (layout.OverallBarRect.HasValue && snapshot.OverallProgress.HasValue)
            DrawProgressBar(spriteBatch, atlas, whiteSrc, ToRect(layout.OverallBarRect.Value), snapshot.OverallProgress.Value, new Color(74, 144, 226), s);

        if (layout.StageBarRect.HasValue && snapshot.StageProgress.HasValue)
            DrawProgressBar(spriteBatch, atlas, whiteSrc, ToRect(layout.StageBarRect.Value), snapshot.StageProgress.Value, new Color(245, 197, 66), s);

        if (layout.TipTextRect.HasValue && !string.IsNullOrWhiteSpace(snapshot.TipText))
            DrawCenteredLabel(spriteBatch, font, snapshot.TipText, ToRect(layout.TipTextRect.Value), new Color(215, 225, 240), layout.ButtonTextScale * 0.85f, outline: false);

        string cancelLabel = SafeMenuText(51, "Cancelar");
        bool isPressed = TapTracker.ActiveId == "menu:worldload:cancel";
        DrawFooterButton(spriteBatch, atlas, font, whiteSrc, ToRect(layout.CancelButtonRect), cancelLabel, isPressed, layout.ButtonTextScale, s);
    }

    private static void DrawProgressBar(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        Rectangle whiteSrc,
        Rectangle barRect,
        float progress,
        Color fillColor,
        float s)
    {
        if (barRect.Width <= 4 || barRect.Height <= 4)
            return;

        spriteBatch.Draw(atlas, barRect, whiteSrc, new Color(18, 22, 30) * 0.90f);
        int fillW = (int)MathF.Round((barRect.Width - 4) * Math.Clamp(progress, 0f, 1f));
        if (fillW > 0)
            spriteBatch.Draw(atlas, new Rectangle(barRect.X + 2, barRect.Y + 2, fillW, Math.Max(1, barRect.Height - 4)), whiteSrc, fillColor);

        HudAtlas.DrawPanel(spriteBatch, barRect, new Color(215, 225, 240), borderScale: s * 0.8f);
    }

    private static WorldLoadLayout BuildCurrentWorldLoadLayout(out WorldLoadSnapshot snapshot)
    {
        snapshot = CaptureWorldLoadSnapshot();
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float h = Main.screenHeight > 0 ? Main.screenHeight : 1080f;
        float s = TouchEngineSystem.CurrentResponsiveScale;
        return MobileMenuLayout.ComputeWorldLoadLayout(safe, h, s, in snapshot);
    }

    private static WorldLoadSnapshot CaptureWorldLoadSnapshot()
    {
        bool generating = WorldGen.generatingWorld;
        GenerationProgress? prog = generating ? WorldGenerator.CurrentGenerationProgress : null;
        string status = Main.statusText ?? string.Empty;
        string stageMsg = (prog != null && !string.IsNullOrWhiteSpace(prog.Message)) ? prog.Message : status;

        float? overall = prog != null && double.IsFinite(prog.TotalProgress)
            ? (float)Math.Clamp(prog.TotalProgress, 0.0, 1.0)
            : null;
        float? stage = prog != null && double.IsFinite(prog.Value)
            ? (float)Math.Clamp(prog.Value, 0.0, 1.0)
            : null;

        bool hasError = !generating && !string.IsNullOrWhiteSpace(status) &&
            (status.Contains("failed", StringComparison.OrdinalIgnoreCase) ||
             status.Contains("error", StringComparison.OrdinalIgnoreCase) ||
             status.Contains("falha", StringComparison.OrdinalIgnoreCase) ||
             status.Contains("erro", StringComparison.OrdinalIgnoreCase));

        return new WorldLoadSnapshot(generating, stageMsg, overall, stage, string.Empty, hasError);
    }

    private static void DrawSelectPanel(SpriteBatch spriteBatch, Texture2D atlas, DynamicSpriteFont font, MenuScreenKind kind)
    {
        bool isPlayer = kind == MenuScreenKind.CharacterSelect;
        int? itemCount = isPlayer ? Main.PlayerList?.Count : Main.WorldList?.Count;
        SelectPanelLayout layout = BuildCurrentSelectLayout(kind);
        float s = TouchEngineSystem.CurrentResponsiveScale;

        Rectangle whiteSrc = new(
            HudAtlasMap.WhitePixel.X,
            HudAtlasMap.WhitePixel.Y,
            HudAtlasMap.WhitePixel.Width,
            HudAtlasMap.WhitePixel.Height);

        int sw = Math.Max(1, Main.screenWidth);
        int sh = Math.Max(1, Main.screenHeight);
        spriteBatch.Draw(atlas, new Rectangle(0, 0, sw, sh), whiteSrc, new Color(10, 13, 18) * 0.64f);

        Rectangle panelRect = ToRect(layout.PanelRect);
        spriteBatch.Draw(atlas, panelRect, whiteSrc, new Color(29, 37, 68) * 0.94f);
        HudAtlas.DrawPanel(spriteBatch, panelRect, new Color(215, 225, 240), borderScale: s);

        Rectangle plaqueRect = ToRect(layout.TitlePlaqueRect);
        spriteBatch.Draw(atlas, plaqueRect, whiteSrc, new Color(50, 66, 122) * 0.96f);
        HudAtlas.DrawPanel(spriteBatch, plaqueRect, new Color(215, 225, 240), borderScale: s);
        string title = isPlayer ? "Selecionar Personagem" : "Selecionar Mundo";
        DrawCenteredLabel(spriteBatch, font, title, plaqueRect, new Color(242, 246, 252), layout.ButtonTextScale, outline: true);

        string activeId = TapTracker.ActiveId;
        Rectangle vpRect = ToRect(layout.ListViewport);
        spriteBatch.Draw(atlas, vpRect, whiteSrc, new Color(18, 22, 30) * 0.55f);

        if (!itemCount.HasValue)
        {
            string loading = isPlayer ? "Carregando personagens…" : "Carregando mundos…";
            DrawCenteredLabel(spriteBatch, font, loading, vpRect, new Color(242, 246, 252), layout.ButtonTextScale, outline: false);
        }
        else if (itemCount.Value == 0)
        {
            string emptyHead = isPlayer ? "Nenhum personagem criado" : "Nenhum mundo criado";
            string emptyBody = isPlayer ? "Toque em Criar personagem para começar." : "Toque em Criar mundo para começar.";
            var headRect = new Rectangle(vpRect.X, vpRect.Y + vpRect.Height / 2 - (int)(36 * s), vpRect.Width, (int)(36 * s));
            var bodyRect = new Rectangle(vpRect.X, vpRect.Y + vpRect.Height / 2 + (int)(4 * s), vpRect.Width, (int)(36 * s));
            DrawCenteredLabel(spriteBatch, font, emptyHead, headRect, new Color(242, 246, 252), layout.ButtonTextScale, outline: true);
            DrawCenteredLabel(spriteBatch, font, emptyBody, bodyRect, new Color(215, 225, 240), layout.ButtonTextScale * 0.85f, outline: false);
        }
        else
        {
            int count = itemCount.Value;
            if (_selectedIndex < 0 || _selectedIndex >= count)
                _selectedIndex = 0;

            foreach (SelectPanelItemSlot slot in layout.Items)
            {
                if (slot.Index < 0 || slot.Index >= count)
                    continue;

                Rectangle cardRect = ToRect(slot.HitRect);
                if (cardRect.Width <= 0 || cardRect.Height < 14)
                    continue;

                bool isSelected = slot.Index == _selectedIndex;
                bool isRowPressed = activeId == $"menu:select:row:{slot.Index}";
                Color cardBg = isSelected
                    ? new Color(76, 97, 162) * 0.90f
                    : (isRowPressed ? new Color(62, 80, 140) * 0.85f : new Color(50, 66, 122) * 0.72f);

                spriteBatch.Draw(atlas, cardRect, whiteSrc, cardBg);
                Color cardBorder = isSelected ? new Color(245, 197, 66) : new Color(215, 225, 240) * 0.85f;
                HudAtlas.DrawPanel(spriteBatch, cardRect, cardBorder, borderScale: s);

                int badgeSize = Math.Min(cardRect.Height - 12, (int)(52 * s));
                if (badgeSize >= 18)
                {
                    var badgeRect = new Rectangle(cardRect.X + 10, cardRect.Y + (cardRect.Height - badgeSize) / 2, badgeSize, badgeSize);
                    spriteBatch.Draw(atlas, badgeRect, whiteSrc, new Color(29, 37, 68) * 0.9f);
                    HudAtlas.DrawPanel(spriteBatch, badgeRect, cardBorder, borderScale: s * 0.8f);
                    string badgeChar = isPlayer ? GetPlayerInitial(slot.Index) : GetWorldInitial(slot.Index);
                    DrawCenteredLabel(spriteBatch, font, badgeChar, badgeRect, new Color(242, 246, 252), layout.ButtonTextScale, outline: true);
                }

                int textLeft = cardRect.X + (badgeSize >= 18 ? badgeSize + 20 : 12);
                int textRight = Math.Max(textLeft + 40, (int)slot.DeleteHitRect.X - 8);
                if (cardRect.Height >= 32)
                {
                    string name = isPlayer ? GetPlayerName(slot.Index) : GetWorldName(slot.Index);
                    string meta = isPlayer ? GetPlayerMeta(slot.Index) : GetWorldMeta(slot.Index);

                    float nameScale = Math.Clamp(layout.ButtonTextScale, 0.45f, 1.8f);
                    float maxNameW = Math.Max(32f, textRight - textLeft);
                    string clippedName = EllipsizeToWidth(font, name, nameScale, maxNameW);
                    HudAtlas.DrawLabel(spriteBatch, font, clippedName, new Vector2(textLeft, cardRect.Y + 10), new Color(242, 246, 252), nameScale, outline: true);

                    if (!string.IsNullOrEmpty(meta) && cardRect.Height >= 56)
                    {
                        float metaScale = Math.Clamp(layout.ButtonTextScale * 0.78f, 0.4f, 1.4f);
                        string clippedMeta = EllipsizeToWidth(font, meta, metaScale, maxNameW);
                        HudAtlas.DrawLabel(spriteBatch, font, clippedMeta, new Vector2(textLeft, cardRect.Y + 10 + font.LineSpacing * nameScale + 4), new Color(215, 225, 240), metaScale, outline: false);
                    }
                }

                Rectangle delRect = ToRect(slot.DeleteHitRect);
                if (delRect.Width >= 20 && delRect.Height >= 20)
                {
                    bool delPressed = activeId == $"menu:select:delete:{slot.Index}";
                    spriteBatch.Draw(atlas, delRect, whiteSrc, new Color(181, 51, 66) * (delPressed ? 0.95f : 0.75f));
                    HudAtlas.DrawPanel(spriteBatch, delRect, new Color(215, 225, 240), borderScale: s * 0.8f);
                    DrawCenteredLabel(spriteBatch, font, "X", delRect, Color.White, layout.ButtonTextScale * 0.85f, outline: true);
                }

                Rectangle playRect = ToRect(slot.PlayHitRect);
                if (playRect.Width >= 32 && playRect.Height >= 20)
                {
                    bool playPressed = activeId == $"menu:select:play:{slot.Index}";
                    Color playBg = playPressed ? new Color(76, 97, 162) : new Color(40, 117, 62) * 0.90f;
                    spriteBatch.Draw(atlas, playRect, whiteSrc, playBg);
                    HudAtlas.DrawPanel(spriteBatch, playRect, isSelected ? new Color(245, 197, 66) : new Color(215, 225, 240), borderScale: s * 0.8f);
                    string playLabel = isPlayer ? "Jogar com este personagem" : "Entrar no mundo";
                    DrawCenteredLabel(spriteBatch, font, playLabel, playRect, new Color(242, 246, 252), layout.ButtonTextScale * 0.85f, outline: true);
                }
            }
        }

        DrawFooterButton(spriteBatch, atlas, font, whiteSrc, ToRect(layout.BackButtonRect), "Voltar", activeId == "menu:select:back", layout.ButtonTextScale, s);
        string createLabel = isPlayer ? "Criar personagem" : "Criar mundo";
        DrawFooterButton(spriteBatch, atlas, font, whiteSrc, ToRect(layout.CreateButtonRect), createLabel, activeId == "menu:select:create", layout.ButtonTextScale, s);
    }

    private static void DrawFooterButton(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        DynamicSpriteFont font,
        Rectangle whiteSrc,
        Rectangle rect,
        string label,
        bool isPressed,
        float textScale,
        float s)
    {
        if (rect.Width <= 0 || rect.Height <= 0)
            return;

        spriteBatch.Draw(atlas, rect, whiteSrc, (isPressed ? new Color(76, 97, 162) : new Color(50, 66, 122)) * 0.92f);
        HudAtlas.DrawPanel(spriteBatch, rect, isPressed ? new Color(245, 197, 66) : new Color(215, 225, 240), borderScale: s);
        DrawCenteredLabel(spriteBatch, font, label, rect, isPressed ? new Color(255, 224, 125) : new Color(242, 246, 252), textScale, outline: true);
    }

    private static void DrawCenteredLabel(
        SpriteBatch spriteBatch,
        DynamicSpriteFont font,
        string text,
        Rectangle rect,
        Color color,
        float preferredScale,
        bool outline)
    {
        if (string.IsNullOrEmpty(text) || rect.Width <= 8 || rect.Height <= 8)
            return;

        Vector2 measured = font.MeasureString(text);
        float maxW = Math.Max(16f, rect.Width - 16f);
        float maxH = Math.Max(12f, rect.Height - 8f);
        float scale = Math.Min(preferredScale, Math.Min(maxW / Math.Max(1f, measured.X), maxH / Math.Max(1f, measured.Y)));
        scale = Math.Clamp(scale, 0.35f, 2.2f);
        Vector2 size = measured * scale;
        Vector2 pos = new(rect.X + (rect.Width - size.X) * 0.5f, rect.Y + (rect.Height - size.Y) * 0.5f);
        HudAtlas.DrawLabel(spriteBatch, font, text, pos, color, scale, outline);
    }

    private static string EllipsizeToWidth(DynamicSpriteFont font, string text, float scale, float maxWidth)
    {
        if (string.IsNullOrEmpty(text) || font.MeasureString(text).X * scale <= maxWidth)
            return text;

        const string ellipsis = "...";
        int len = text.Length;
        while (len > 1)
        {
            len--;
            string candidate = text.Substring(0, len) + ellipsis;
            if (font.MeasureString(candidate).X * scale <= maxWidth)
                return candidate;
        }

        return ellipsis;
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
            Main.menuMode = 888;
            Main.MenuUI.SetState(Main.AchievementsMenu);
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

    private static SelectPanelLayout BuildCurrentSelectLayout(MenuScreenKind kind)
    {
        int count = kind == MenuScreenKind.CharacterSelect
            ? (Main.PlayerList?.Count ?? 0)
            : (Main.WorldList?.Count ?? 0);
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        float h = Main.screenHeight > 0 ? Main.screenHeight : 1080f;
        float s = TouchEngineSystem.CurrentResponsiveScale;
        return MobileMenuLayout.ComputeSelectPanelLayout(safe, h, s, count, ScrollPhysics.Position);
    }

    private static void ExecuteSelectAction(MenuScreenKind kind, string confirmedId)
    {
        if (confirmedId == "menu:select:back")
        {
            _isTransitioning = true;
            SoundEngine.PlaySound(SoundID.MenuClose);
            if (!InvokeNativeFooterButton(isCreate: false))
            {
                if (kind == MenuScreenKind.WorldSelect)
                    Main.OpenCharacterSelectUI();
                else
                {
                    Main.menuMode = 0;
                    Main.MenuUI?.SetState(null);
                }
            }
            return;
        }

        if (confirmedId == "menu:select:create")
        {
            _isTransitioning = true;
            SoundEngine.PlaySound(SoundID.MenuOpen);
            InvokeNativeFooterButton(isCreate: true);
            return;
        }

        if (confirmedId.StartsWith("menu:select:row:", StringComparison.Ordinal) &&
            int.TryParse(confirmedId.AsSpan("menu:select:row:".Length), out int rowIndex))
        {
            int count = kind == MenuScreenKind.CharacterSelect ? (Main.PlayerList?.Count ?? 0) : (Main.WorldList?.Count ?? 0);
            if (rowIndex >= 0 && rowIndex < count)
            {
                _selectedIndex = rowIndex;
                SoundEngine.PlaySound(SoundID.MenuTick);
            }
            return;
        }

        if (confirmedId.StartsWith("menu:select:play:", StringComparison.Ordinal) &&
            int.TryParse(confirmedId.AsSpan("menu:select:play:".Length), out int playIndex))
        {
            if (kind == MenuScreenKind.CharacterSelect &&
                Main.PlayerList != null &&
                playIndex >= 0 &&
                playIndex < Main.PlayerList.Count)
            {
                PlayerFileData player = Main.PlayerList[playIndex];
                if (player != null)
                {
                    _selectedIndex = playIndex;
                    _isTransitioning = true;
                    SoundEngine.PlaySound(SoundID.MenuOpen);
                    Main.SelectPlayer(player);
                }
            }
            else if (kind == MenuScreenKind.WorldSelect &&
                     Main.WorldList != null &&
                     playIndex >= 0 &&
                     playIndex < Main.WorldList.Count)
            {
                WorldFileData world = Main.WorldList[playIndex];
                if (world != null && world.IsValid)
                {
                    _selectedIndex = playIndex;
                    _isTransitioning = true;
                    SoundEngine.PlaySound(SoundID.MenuOpen);
                    Main.ActiveWorldFileData = world;
                    WorldGen.playWorld();
                }
            }
            return;
        }

        if (confirmedId.StartsWith("menu:select:delete:", StringComparison.Ordinal) &&
            int.TryParse(confirmedId.AsSpan("menu:select:delete:".Length), out int delIndex))
        {
            SoundEngine.PlaySound(SoundID.MenuTick);
            InvokeNativeListItemDelete(kind, delIndex);
        }
    }

    private static bool InvokeNativeFooterButton(bool isCreate)
    {
        UIState? state = Main.MenuUI?.CurrentState;
        if (state == null)
            return false;

        var candidates = new List<UIElement>();
        CollectElementsByTypeName(state, "UITextPanel", candidates);
        if (candidates.Count == 0)
            return false;

        // Bottom-most panels in UICharacterSelect / UIWorldSelect are Back (left) and New (right).
        UIElement? best = null;
        float bestY = float.MinValue;
        foreach (UIElement elem in candidates)
        {
            CalculatedStyle dims = elem.GetDimensions();
            if (dims.Width <= 0f || dims.Height <= 0f)
                continue;

            if (dims.Y > bestY + 4f)
            {
                bestY = dims.Y;
                best = elem;
            }
            else if (MathF.Abs(dims.Y - bestY) <= 4f && best != null)
            {
                float bestX = best.GetDimensions().X;
                if (isCreate ? dims.X > bestX : dims.X < bestX)
                    best = elem;
            }
        }

        if (best == null)
            return false;

        CalculatedStyle targetDims = best.GetDimensions();
        var center = new Vector2(targetDims.X + targetDims.Width * 0.5f, targetDims.Y + targetDims.Height * 0.5f);
        best.LeftClick(new UIMouseEvent(best, center));
        return true;
    }

    private static void InvokeNativeListItemDelete(MenuScreenKind kind, int index)
    {
        UIState? state = Main.MenuUI?.CurrentState;
        if (state == null)
            return;

        string itemTypeName = kind == MenuScreenKind.CharacterSelect ? "UICharacterListItem" : "UIWorldListItem";
        var items = new List<UIElement>();
        CollectElementsByTypeName(state, itemTypeName, items);
        if (index < 0 || index >= items.Count)
            return;

        UIElement item = items[index];
        var buttons = new List<UIElement>();
        CollectElementsByTypeName(item, "UIImageButton", buttons);

        // In vanilla UICharacterListItem / UIWorldListItem, the rightmost UIImageButton is Delete.
        UIElement? rightmost = null;
        float maxX = float.MinValue;
        foreach (UIElement btn in buttons)
        {
            CalculatedStyle dims = btn.GetDimensions();
            if (dims.X > maxX)
            {
                maxX = dims.X;
                rightmost = btn;
            }
        }

        if (rightmost == null)
            return;

        CalculatedStyle d = rightmost.GetDimensions();
        rightmost.LeftClick(new UIMouseEvent(rightmost, new Vector2(d.X + d.Width * 0.5f, d.Y + d.Height * 0.5f)));
    }

    private static void CollectElementsByTypeName(UIElement root, string typeNameContains, List<UIElement> results)
    {
        foreach (UIElement child in root.Children)
        {
            if (child.GetType().Name.Contains(typeNameContains, StringComparison.Ordinal))
                results.Add(child);

            CollectElementsByTypeName(child, typeNameContains, results);
        }
    }

    private static string GetPlayerInitial(int index)
    {
        string name = GetPlayerName(index);
        return string.IsNullOrWhiteSpace(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
    }

    private static string GetWorldInitial(int index)
    {
        string name = GetWorldName(index);
        return string.IsNullOrWhiteSpace(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
    }

    private static string GetPlayerName(int index)
    {
        if (Main.PlayerList == null || index < 0 || index >= Main.PlayerList.Count)
            return string.Empty;

        string? name = Main.PlayerList[index]?.Name;
        return string.IsNullOrWhiteSpace(name) ? "Personagem" : name;
    }

    private static string GetPlayerMeta(int index)
    {
        if (Main.PlayerList == null || index < 0 || index >= Main.PlayerList.Count)
            return string.Empty;

        PlayerFileData? data = Main.PlayerList[index];
        Player? p = data?.Player;
        if (p == null)
            return string.Empty;

        string diff = p.difficulty switch
        {
            1 => "Médio",
            2 => "Hardcore",
            3 => "Jornada",
            _ => "Clássico"
        };
        return $"{p.statLifeMax} HP · {p.statManaMax} MP · {diff}";
    }

    private static string GetWorldName(int index)
    {
        if (Main.WorldList == null || index < 0 || index >= Main.WorldList.Count)
            return string.Empty;

        string? name = Main.WorldList[index]?.Name;
        return string.IsNullOrWhiteSpace(name) ? "Mundo" : name;
    }

    private static string GetWorldMeta(int index)
    {
        if (Main.WorldList == null || index < 0 || index >= Main.WorldList.Count)
            return string.Empty;

        WorldFileData? w = Main.WorldList[index];
        if (w == null)
            return string.Empty;

        string mode = w.GameMode switch
        {
            1 => "Perito",
            2 => "Mestre",
            3 => "Jornada",
            _ => "Clássico"
        };
        string size = string.IsNullOrWhiteSpace(w.WorldSizeName) ? string.Empty : $"{w.WorldSizeName} · ";
        return $"{size}{mode}";
    }

    private static void RecordA1TransitionIfChanged()
    {
        MenuScreenKind kind = CurrentScreenKind;
        string stateName = Main.MenuUI?.CurrentState?.GetType().Name ?? "None";
        int playerCount = Main.PlayerList?.Count ?? 0;
        int worldCount = Main.WorldList?.Count ?? 0;
        bool gen = WorldGen.generatingWorld;
        bool hasProg = gen && WorldGenerator.CurrentGenerationProgress != null;
        string key = $"{kind}:{Main.menuMode}:{stateName}:{playerCount}:{worldCount}:{gen}:{hasProg}";
        if (key == _lastA1Key)
            return;

        _lastA1Key = key;
        if (ModLoader.TryGetMod("tModMobile", out Mod mod))
            mod.Logger.Info($"[A1] Menu={kind} mode={Main.menuMode} state={stateName} players={playerCount} worlds={worldCount} gen={gen} hasProg={hasProg}");
    }

    private static Rectangle ToRect(RectF r) => new(
        (int)MathF.Round(r.X),
        (int)MathF.Round(r.Y),
        Math.Max(0, (int)MathF.Round(r.Width)),
        Math.Max(0, (int)MathF.Round(r.Height)));
}
