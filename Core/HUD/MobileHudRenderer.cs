#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using tModMobile.Common.Config;
using tModMobile.Core.Assets;
using tModMobile.Core.Editor;
using tModMobile.Core.Touch;
using tModMobile.Domain.Editor;
using tModMobile.Domain.Hud;
using tModMobile.Domain.Input;

namespace tModMobile.Core.HUD;

public static class MobileHudRenderer
{
    private const float GrapplePreviewWorldRange = 360f;
    private const float GrappleDotStepDp = 18f;
    private const float GrappleDotStartOffsetDp = 24f;
    private const float PressedIconScale = 0.94f;
    private const float ManaSicknessBarHeightDp = 4f;
    private const float GhostAlphaRatio = 0.54f;

    // Full RGB, non-premultiplied base colors; SpriteBatch tint (`color * alpha`) handles premultiplication.
    private static readonly Color BorderColor = new(0xD7, 0xE1, 0xF0);
    private static readonly Color BevelDark = new(0x0A, 0x0D, 0x12);
    private static readonly Color GlyphLight = new(0xF2, 0xF6, 0xFC);
    private static readonly Color GoldAccent = new(0xF5, 0xC5, 0x42);
    private static readonly Color GoldBright = new(0xFF, 0xE0, 0x7D);
    private static readonly Color CooldownRed = new(0xD9, 0x4A, 0x4A);
    private static readonly Color ManaBlue = new(0x4A, 0x90, 0xE2);

    public static void DrawGameplayHud(SpriteBatch spriteBatch, HudRuntimeBridge bridge, MobileConfig config)
    {
        if (!TouchEngineSystem.IsTouchActive || !bridge.IsGameplayHudVisible || Main.LocalPlayer == null)
            return;

        Texture2D? atlas = HudAtlas.Texture;
        if (atlas == null)
        {
            HudAtlas.LogMissingOnce();
            return;
        }

        Player player = Main.LocalPlayer;
        HudLayout layout = bridge.CurrentLayout;
        ViewportSnapshot vp = TouchEngineSystem.CurrentViewport;
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float s = layout.Scale;

        float idleAlpha = Math.Clamp(config.ControlsOpacity, 0.2f, 1.0f);
        float pressedAlpha = Math.Clamp(idleAlpha + 0.25f, idleAlpha, 1.0f);
        float microScale = Math.Clamp(0.70f * s, 0.45f, 2.0f);
        float labelScale = Math.Clamp(0.80f * s, 0.45f, 2.0f);

        BeginPointClamp(spriteBatch);
        try
        {
            DrawAimCursor(spriteBatch, atlas, bridge, vp, s, idleAlpha);
            DrawMovementStick(spriteBatch, atlas, layout, bridge, idleAlpha, pressedAlpha);
            DrawGrapplePreview(spriteBatch, atlas, player, bridge, vp, s, idleAlpha, pressedAlpha);
            DrawLockOnReticle(spriteBatch, atlas, bridge, vp, s, idleAlpha);
            DrawAimStick(spriteBatch, atlas, layout, bridge, idleAlpha, pressedAlpha);
            DrawActionArc(spriteBatch, atlas, font, player, layout, bridge, s, idleAlpha, pressedAlpha, microScale);
            DrawQuickActions(spriteBatch, atlas, font, player, layout, bridge, s, idleAlpha, pressedAlpha, labelScale);
            DrawHotbar(spriteBatch, atlas, font, player, layout, bridge, s, idleAlpha, pressedAlpha, microScale);

            if (config.ShowZoomButtons)
                DrawZoomButtons(spriteBatch, atlas, layout, bridge, s, idleAlpha, pressedAlpha);

            if (layout.Backpack.IsVisible)
                DrawSmallGlyphButton(spriteBatch, atlas, layout.Backpack, bridge.IsControlPressed(HudControlId.Backpack), HudAtlasMap.Backpack, idleAlpha, pressedAlpha);
            if (layout.Pause.IsVisible)
                DrawSmallGlyphButton(spriteBatch, atlas, layout.Pause, bridge.IsControlPressed(HudControlId.Pause), HudAtlasMap.Pause, idleAlpha, pressedAlpha);
            if (layout.Chat.IsVisible)
                DrawSmallGlyphButton(spriteBatch, atlas, layout.Chat, bridge.IsControlPressed(HudControlId.Chat), HudAtlasMap.Chat, idleAlpha, pressedAlpha);

            DrawCycleProfileAndCustomButtons(spriteBatch, atlas, font, bridge, idleAlpha, labelScale);

            if (!string.IsNullOrEmpty(bridge.StatusLabelText))
            {
                DrawStatusLabel(
                    spriteBatch,
                    font,
                    bridge.StatusLabelText,
                    new PointF(vp.ScreenWidth * 0.5f, layout.SafeArea.Y + 24f * s),
                    s,
                    MathF.Min(1f, idleAlpha + 0.25f));
            }
        }
        finally
        {
            RestoreVanillaBatch(spriteBatch);
        }
    }

    public static void DrawInventorySticks(SpriteBatch spriteBatch, HudRuntimeBridge bridge, MobileConfig config)
    {
        if (!TouchEngineSystem.IsTouchActive || !bridge.CanMoveInInventory || Main.LocalPlayer == null)
            return;

        Texture2D? atlas = HudAtlas.Texture;
        if (atlas == null)
        {
            HudAtlas.LogMissingOnce();
            return;
        }

        HudLayout layout = bridge.CurrentLayout;
        float idleAlpha = Math.Clamp(config.ControlsOpacity, 0.2f, 1.0f);
        float pressedAlpha = Math.Clamp(idleAlpha + 0.25f, idleAlpha, 1.0f);

        BeginPointClamp(spriteBatch);
        try
        {
            DrawMovementStick(spriteBatch, atlas, layout, bridge, idleAlpha, pressedAlpha);
        }
        finally
        {
            RestoreVanillaBatch(spriteBatch);
        }
    }

    public static void DrawFullscreenMapCloseButton(
        SpriteBatch spriteBatch,
        RectControl mapCloseX,
        bool pressed,
        MobileConfig config)
    {
        if (!TouchEngineSystem.IsTouchActive || !mapCloseX.IsVisible)
            return;

        Texture2D? atlas = HudAtlas.Texture;
        if (atlas == null)
        {
            HudAtlas.LogMissingOnce();
            return;
        }

        float idleAlpha = Math.Clamp(config.ControlsOpacity, 0.2f, 1.0f);
        float pressedAlpha = Math.Clamp(idleAlpha + 0.25f, idleAlpha, 1.0f);
        float fillAlpha = pressed ? pressedAlpha : idleAlpha;
        float borderAlpha = MathF.Min(1.0f, fillAlpha + 0.20f);
        float iconScale = pressed ? PressedIconScale : 1.0f;

        BeginPointClamp(spriteBatch);
        try
        {
            // Accessibility fallback label: "Close Map"
            Rectangle rect = ToRect(mapCloseX.VisualRect);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.SmallBtnBase, rect, Color.White * fillAlpha);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.SmallBtnBorder, rect, BorderColor * borderAlpha);
            DrawCenteredSprite(spriteBatch, atlas, HudAtlasMap.GlyphMapClose, rect, 0.56f * iconScale, GlyphLight * fillAlpha);
        }
        finally
        {
            RestoreVanillaBatch(spriteBatch);
        }
    }

    private static void DrawCycleProfileAndCustomButtons(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        DynamicSpriteFont font,
        HudRuntimeBridge bridge,
        float idleAlpha,
        float labelScale)
    {
        RectControl cycle = bridge.CurrentCycleProfile;
        if (cycle.IsVisible)
        {
            Rectangle rect = ToRect(cycle.VisualRect);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.BadgePill, rect, Color.White * idleAlpha);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.BadgePillBorder, rect, BorderColor * MathF.Min(1f, idleAlpha + 0.2f));
            string name = TouchControlsEditorSystem.ActiveProfileForHud.Name;
            float nameScale = labelScale * 0.85f;
            Vector2 rawNameSize = font.MeasureString(name);
            float availNameW = MathF.Max(12f, rect.Width - 10f);
            if (rawNameSize.X * nameScale > availNameW)
                nameScale = Math.Clamp(availNameW / MathF.Max(1f, rawNameSize.X), 0.35f, nameScale);
            Vector2 nameSize = rawNameSize * nameScale;
            var namePos = new Vector2(
                rect.X + (rect.Width - nameSize.X) * 0.5f,
                rect.Y + (rect.Height - nameSize.Y) * 0.5f);
            HudAtlas.DrawLabel(spriteBatch, font, name, namePos, GlyphLight, nameScale, outline: true);
        }

        CustomButtonLayout[] custom = bridge.CurrentCustomButtons;
        for (int i = 0; i < custom.Length; i++)
            DrawCustomButton(spriteBatch, atlas, font, custom[i], labelScale, isSelected: false, isConflicting: false);
    }

    private static void DrawCustomButton(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        DynamicSpriteFont font,
        CustomButtonLayout btn,
        float labelScale,
        bool isSelected,
        bool isConflicting,
        bool isInactiveMod = false)
    {
        CustomKeybindButtonSpec spec = btn.Spec;
        Rectangle rect = ToRect(btn.VisualRect);
        bool available = !isInactiveMod && ModKeybindBridge.IsKeybindAvailable(spec.ModName, spec.KeybindName);
        float baseAlpha = Math.Clamp(float.IsFinite(spec.Opacity) ? spec.Opacity : 0.85f, 0.1f, 1.0f);
        float alpha = available ? baseAlpha : baseAlpha * GhostAlphaRatio;

        Color accentColor = BorderColor;
        if (LayoutProfileStore.TryParseHexColor(spec.ColorHex, out byte r, out byte g, out byte b))
            accentColor = new Color(r, g, b);

        Color border = (isConflicting || isInactiveMod)
            ? CooldownRed
            : (isSelected ? GoldAccent : accentColor);

        float borderAlpha = (isSelected || isConflicting || isInactiveMod) ? 1.0f : MathF.Min(1f, alpha + 0.2f);
        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.CircleBtnBase, rect, Color.White * alpha);

        ParsedIconKey parsed = ParsedIconKey.ResolveEffective(spec.IconKey, spec.VanillaIconId);
        Texture2D? iconTex = ResolveCustomIconTexture(parsed, out Rectangle iconSrc);

        if (iconTex != null && iconSrc.Width > 0 && iconSrc.Height > 0)
        {
            // D-16: valid icon renders cleanly with NO overlaid text/initials.
            float maxSide = MathF.Max(8f, MathF.Min(rect.Width, rect.Height) - 10f);
            float fit = MathF.Min(maxSide / iconSrc.Width, maxSide / iconSrc.Height);
            Vector2 origin = new(iconSrc.Width * 0.5f, iconSrc.Height * 0.5f);
            spriteBatch.Draw(iconTex, new Vector2(rect.Center.X, rect.Center.Y), iconSrc, Color.White * alpha, 0f, origin, fit, SpriteEffects.None, 0f);
        }
        else
        {
            // Fallback: chosen background color + optional initials with automatic contrast.
            int inset = Math.Max(3, Math.Min(rect.Width, rect.Height) / 8);
            var coreRect = new Rectangle(rect.X + inset, rect.Y + inset, Math.Max(1, rect.Width - inset * 2), Math.Max(1, rect.Height - inset * 2));
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.WhitePixel, coreRect, accentColor * (alpha * 0.90f));

            string initials = CustomButtonVisuals.ResolveInitials(spec.Initials, spec.Label, spec.KeybindName);
            if (!string.IsNullOrEmpty(initials))
            {
                string fgHex = CustomButtonVisuals.PickContrastForegroundHex(spec.ColorHex);
                Color fg = GlyphLight;
                if (LayoutProfileStore.TryParseHexColor(fgHex, out byte fr, out byte fgg, out byte fb))
                    fg = new Color(fr, fgg, fb);

                float initScale = labelScale * 0.80f;
                Vector2 measured = font.MeasureString(initials) * initScale;
                float tx = rect.X + (rect.Width - measured.X) * 0.5f;
                float ty = rect.Y + (rect.Height - measured.Y) * 0.5f;
                HudAtlas.DrawLabel(spriteBatch, font, initials, new Vector2(tx, ty), fg * alpha, initScale, outline: false);
            }
        }

        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.CircleBtnBorder, rect, border * borderAlpha);
        if (isSelected)
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.CircleBtnGoldRing, rect, Color.White);

        if (isInactiveMod)
        {
            float badgeScale = Math.Max(0.45f, labelScale * 0.62f);
            const string tag = "Inativo";
            Vector2 tagSize = font.MeasureString(tag) * badgeScale;
            var tagRect = CenteredRect(rect.Center.X, rect.Bottom + tagSize.Y * 0.5f + 2f, tagSize.X + 8f, tagSize.Y + 2f);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.BadgePill, tagRect, CooldownRed * 0.88f);
            HudAtlas.DrawLabel(spriteBatch, font, tag, new Vector2(tagRect.X + 4f, tagRect.Y + 1f), GlyphLight, badgeScale, outline: true);
        }
    }

    private static Texture2D? ResolveCustomIconTexture(ParsedIconKey parsed, out Rectangle srcRect)
    {
        srcRect = default;
        if (parsed.IsNone)
            return null;

        if (parsed.Kind == CustomIconKind.AtlasGlyph)
        {
            if (TouchControlsEditorSystem.TryGetAtlasGlyph(parsed.Name, out AtlasRect glyph))
            {
                srcRect = ToSourceRect(glyph);
                return HudAtlas.Texture;
            }
            return null;
        }

        Texture2D? tex = null;
        if (parsed.Kind == CustomIconKind.VanillaItem)
        {
            tex = HudAtlas.GetItemTexture(parsed.VanillaId);
        }
        else if (parsed.Kind == CustomIconKind.VanillaBuff)
        {
            if (TextureAssets.Buff != null && parsed.VanillaId > 0 && parsed.VanillaId < TextureAssets.Buff.Length)
            {
                Asset<Texture2D>? asset = TextureAssets.Buff[parsed.VanillaId];
                if (asset != null && !asset.IsLoaded && !string.IsNullOrEmpty(asset.Name))
                    Main.Assets.Request<Texture2D>(asset.Name, AssetRequestMode.AsyncLoad);
                tex = TryGetLoadedAsset(asset);
            }
        }
        else if (parsed.Kind == CustomIconKind.ModItem)
        {
            if (ModContent.TryFind<ModItem>($"{parsed.OwnerMod}/{parsed.Name}", out ModItem mi) &&
                TextureAssets.Item != null && mi.Type > 0 && mi.Type < TextureAssets.Item.Length)
            {
                tex = HudAtlas.GetItemTexture(mi.Type);
            }
        }
        else if (parsed.Kind == CustomIconKind.ModBuff)
        {
            if (ModContent.TryFind<ModBuff>($"{parsed.OwnerMod}/{parsed.Name}", out ModBuff mb) &&
                TextureAssets.Buff != null && mb.Type > 0 && mb.Type < TextureAssets.Buff.Length)
            {
                Asset<Texture2D>? asset = TextureAssets.Buff[mb.Type];
                if (asset != null && !asset.IsLoaded && !string.IsNullOrEmpty(mb.Texture))
                    ModContent.RequestIfExists<Texture2D>(mb.Texture, out _, AssetRequestMode.AsyncLoad);
                tex = TryGetLoadedAsset(asset);
            }
        }

        if (tex == null || !(tex.Width <= 128 && tex.Height <= 128))
            return null;

        int side = Math.Min(tex.Width, tex.Height);
        srcRect = new Rectangle(0, 0, side, side);
        return tex;
    }

    public static void DrawPreview(
        SpriteBatch spriteBatch,
        AppliedHudLayout applied,
        MobileConfig config,
        HudControlId selectedControl = HudControlId.None,
        string? selectedCustomId = null,
        IReadOnlyList<(HudControlId A, HudControlId B)>? builtInConflicts = null,
        IReadOnlySet<string>? customConflicts = null,
        EditorTab tab = EditorTab.Custom)
    {
        Texture2D? atlas = HudAtlas.Texture;
        DynamicSpriteFont? font = FontAssets.MouseText?.Value;
        if (atlas == null || font == null)
        {
            if (atlas == null)
                HudAtlas.LogMissingOnce();
            return;
        }

        HudLayout layout = applied.Layout;
        float s = layout.Scale;
        float globalIdle = Math.Clamp(config.ControlsOpacity, 0.2f, 1.0f);
        float labelScale = Math.Clamp(0.80f * s, 0.45f, 2.0f);

        bool IsConflicting(HudControlId id)
        {
            if (builtInConflicts == null)
                return false;
            for (int i = 0; i < builtInConflicts.Count; i++)
            {
                if (builtInConflicts[i].A == id || builtInConflicts[i].B == id)
                    return true;
            }
            return false;
        }

        float AlphaFor(HudControlId id) =>
            applied.OpacityMultipliers.TryGetValue(id, out float mult)
                ? Math.Clamp(globalIdle * mult, 0.1f, 1.0f)
                : globalIdle;

        void DrawPreviewCircle(CircleControl ctrl, AtlasRect glyph)
        {
            if (ctrl.VisualRadius <= 0f)
                return;
            bool sel = selectedControl == ctrl.Id;
            bool conf = IsConflicting(ctrl.Id);
            float a = AlphaFor(ctrl.Id);
            Rectangle rect = ToCircleRect(ctrl);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.CircleBtnBase, rect, Color.White * a);
            Color bCol = conf ? CooldownRed : (sel ? GoldAccent : BorderColor);
            float bAlpha = (sel || conf) ? 1f : MathF.Min(1f, a + 0.2f);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.CircleBtnBorder, rect, bCol * bAlpha);
            if (sel)
                DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.CircleBtnGoldRing, rect, Color.White);
            DrawCenteredSprite(spriteBatch, atlas, glyph, rect, 0.50f, (sel ? GoldBright : GlyphLight) * a);
        }

        void DrawPreviewSmall(RectControl ctrl, AtlasRect glyph)
        {
            if (!ctrl.IsVisible)
                return;
            bool sel = selectedControl == ctrl.Id;
            bool conf = IsConflicting(ctrl.Id);
            float a = AlphaFor(ctrl.Id);
            Rectangle rect = ToRect(ctrl.VisualRect);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.SmallBtnBase, rect, Color.White * a);
            Color bCol = conf ? CooldownRed : (sel ? GoldAccent : BorderColor);
            float bAlpha = (sel || conf) ? 1f : MathF.Min(1f, a + 0.2f);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.SmallBtnBorder, rect, bCol * bAlpha);
            if (sel)
                DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.SmallBtnGoldRing, rect, Color.White);
            DrawCenteredSprite(spriteBatch, atlas, glyph, rect, 0.52f, (sel ? GoldBright : GlyphLight) * a);
        }

        void DrawPreviewStick(CircleControl stick, float thumbRadius)
        {
            if (stick.VisualRadius <= 0f)
                return;
            bool sel = selectedControl == stick.Id;
            bool conf = IsConflicting(stick.Id);
            float a = AlphaFor(stick.Id);
            Rectangle baseRect = CenteredRect(stick.Center.X, stick.Center.Y, stick.VisualRadius * 2f, stick.VisualRadius * 2f);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.JoystickBase, baseRect, Color.White * a);
            Color bCol = conf ? CooldownRed : (sel ? GoldAccent : BorderColor);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.JoystickBorder, baseRect, bCol * ((sel || conf) ? 1f : MathF.Min(1f, a + 0.2f)));
            DrawCenteredSprite(spriteBatch, atlas, HudAtlasMap.StickCenterCross, baseRect, 0.25f, BorderColor * (a * 0.85f));
            Rectangle thumbRect = CenteredRect(stick.Center.X, stick.Center.Y, thumbRadius * 2f, thumbRadius * 2f);
            DrawSpriteRect(spriteBatch, atlas, sel ? HudAtlasMap.JoystickThumbGold : HudAtlasMap.JoystickThumb, thumbRect, Color.White * a);
        }

        void DrawPreviewQuick(RectControl ctrl, int itemType, AtlasRect fallbackGlyph)
        {
            if (!ctrl.IsVisible)
                return;
            bool sel = selectedControl == ctrl.Id;
            bool conf = IsConflicting(ctrl.Id);
            float a = AlphaFor(ctrl.Id);
            Rectangle rect = ToRect(ctrl.VisualRect);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.CircleBtnBase, rect, Color.White * a);
            Color bCol = conf ? CooldownRed : (sel ? GoldAccent : BorderColor);
            float bAlpha = (sel || conf) ? 1f : MathF.Min(1f, a + 0.2f);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.CircleBtnBorder, rect, bCol * bAlpha);
            if (sel)
                DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.CircleBtnGoldRing, rect, Color.White);
            Texture2D? itemTex = HudAtlas.GetItemTexture(itemType);
            if (itemTex != null)
                DrawItemCentered(spriteBatch, itemTex, itemType, rect, s, 1.0f, a);
            else
                DrawCenteredSprite(spriteBatch, atlas, fallbackGlyph, rect, 0.50f, (sel ? GoldBright : GlyphLight) * a);
        }

        // Basics (Simple, Advanced, Custom)
        float moveAoeR = HudLayoutBuilder.GetEffectiveMoveStickActivationRadius(layout);
        if (layout.MoveStick.VisualRadius > 0f && moveAoeR > 0f)
        {
            bool selMove = selectedControl == HudControlId.MoveStick;
            Color aoeColor = selMove ? GoldAccent : new Color(0x6C, 0xD4, 0xFF);
            Rectangle aoeRect = CenteredRect(layout.MoveStick.Center.X, layout.MoveStick.Center.Y, moveAoeR * 2f, moveAoeR * 2f);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.CircleBtnBase, aoeRect, aoeColor * (selMove ? 0.14f : 0.06f));

            const int segments = 48;
            int thick = Math.Max(2, (int)MathF.Round(3f * s));
            Color ringColor = aoeColor * (selMove ? 0.85f : 0.42f);
            float step = MathHelper.TwoPi / segments;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * step;
                float a1 = (i + 1) * step;
                var p0 = new Vector2(layout.MoveStick.Center.X + MathF.Cos(a0) * moveAoeR, layout.MoveStick.Center.Y + MathF.Sin(a0) * moveAoeR);
                var p1 = new Vector2(layout.MoveStick.Center.X + MathF.Cos(a1) * moveAoeR, layout.MoveStick.Center.Y + MathF.Sin(a1) * moveAoeR);
                Vector2 diff = p1 - p0;
                float len = diff.Length();
                float rot = MathF.Atan2(diff.Y, diff.X);
                spriteBatch.Draw(atlas, p0, ToSourceRect(HudAtlasMap.WhitePixel), ringColor, rot, new Vector2(0f, 0.5f), new Vector2(len + 1f, thick), SpriteEffects.None, 0f);
            }

            if (selMove)
            {
                const string aoeLabel = "Área de ativação";
                float aoeTextScale = Math.Clamp(labelScale * 0.85f, 0.45f, 1.4f);
                Vector2 aoeTextSize = font.MeasureString(aoeLabel) * aoeTextScale;
                float lx = Math.Clamp(layout.MoveStick.Center.X - aoeTextSize.X * 0.5f, 8f, MathF.Max(8f, Main.screenWidth - aoeTextSize.X - 8f));
                float ly = Math.Clamp(layout.MoveStick.Center.Y - moveAoeR - aoeTextSize.Y - 4f, 8f, MathF.Max(8f, Main.screenHeight - aoeTextSize.Y - 8f));
                HudAtlas.DrawLabel(spriteBatch, font, aoeLabel, new Vector2(lx, ly), GoldBright, aoeTextScale, outline: true);
            }
        }

        DrawPreviewStick(layout.MoveStick, layout.MoveStickThumbRadius);
        DrawPreviewStick(layout.AimStick, layout.AimStickThumbRadius);
        DrawPreviewCircle(layout.Jump, HudAtlasMap.GlyphJump);
        DrawPreviewCircle(layout.Grapple, HudAtlasMap.GlyphGrapple);
        DrawPreviewCircle(layout.Interact, HudAtlasMap.GlyphInteract);
        DrawPreviewQuick(layout.QuickHeal, ItemID.HealingPotion, HudAtlasMap.ActionRestock);
        DrawPreviewQuick(layout.QuickMana, ItemID.ManaPotion, HudAtlasMap.ActionRestock);
        DrawPreviewQuick(layout.QuickBuff, ItemID.IronskinPotion, HudAtlasMap.ActionRestock);
        DrawPreviewQuick(layout.Mount, ItemID.SlimySaddle, HudAtlasMap.GlyphJump);
        DrawPreviewSmall(layout.Backpack, HudAtlasMap.Backpack);
        DrawPreviewSmall(layout.Pause, HudAtlasMap.Pause);
        DrawPreviewSmall(layout.Chat, HudAtlasMap.Chat);

        for (int i = 0; i < layout.HotbarSlots.Length; i++)
        {
            RectControl slot = layout.HotbarSlots[i];
            if (!slot.IsVisible)
                continue;
            Rectangle sr = ToRect(slot.VisualRect);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.HotbarSlot, sr, Color.White * globalIdle);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.HotbarSlotBorder, sr, BorderColor * MathF.Min(1f, globalIdle + 0.2f));
        }
        if (selectedControl == HudControlId.HotbarGroup)
        {
            RectF hbBounds = HudLayoutBuilder.GetHotbarBounds(layout);
            if (hbBounds.Width > 0f && hbBounds.Height > 0f)
            {
                var pad = new Rectangle(
                    (int)MathF.Round(hbBounds.X - 4f),
                    (int)MathF.Round(hbBounds.Y - 4f),
                    (int)MathF.Round(hbBounds.Width + 8f),
                    (int)MathF.Round(hbBounds.Height + 8f));
                DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.BadgePillBorder, pad, GoldAccent);
            }
        }

        // Advanced & Custom: toggles, gestures & secondary actions
        if (tab != EditorTab.Simple)
        {
            DrawPreviewCircle(layout.SmartCursor, HudAtlasMap.GlyphSmartCursor);
            DrawPreviewCircle(layout.LockOn, HudAtlasMap.GlyphLockOn);
            DrawPreviewCircle(layout.UseItem, HudAtlasMap.UseItem);
            if (layout.AimModeToggle.IsVisible)
            {
                DrawPreviewCircle(new CircleControl(HudControlId.AimModeToggle, layout.AimModeToggle.VisualRect.Center, layout.AimModeToggle.VisualRect.Width * 0.5f, layout.AimModeToggle.HitRect.Width * 0.5f), HudAtlasMap.GlyphAimOnly);
            }
            if (layout.AutoSwingToggle.IsVisible)
            {
                DrawPreviewCircle(new CircleControl(HudControlId.AutoSwingToggle, layout.AutoSwingToggle.VisualRect.Center, layout.AutoSwingToggle.VisualRect.Width * 0.5f, layout.AutoSwingToggle.HitRect.Width * 0.5f), HudAtlasMap.GlyphAutoSwing);
            }
            if (config.ShowZoomButtons)
            {
                DrawPreviewSmall(layout.ZoomIn, HudAtlasMap.GlyphZoomIn);
                DrawPreviewSmall(layout.ZoomOut, HudAtlasMap.GlyphZoomOut);
            }
        }

        // Custom: CycleProfile + CustomButtons
        if (tab == EditorTab.Custom)
        {
            RectControl cycle = applied.CycleProfile;
            if (cycle.IsVisible)
            {
                bool sel = selectedControl == HudControlId.CycleProfile;
                bool conf = IsConflicting(HudControlId.CycleProfile);
                Rectangle cr = ToRect(cycle.VisualRect);
                DrawSpriteRect(spriteBatch, atlas, sel ? HudAtlasMap.BadgePillGold : HudAtlasMap.BadgePill, cr, Color.White * globalIdle);
                Color bCol = conf ? CooldownRed : (sel ? GoldAccent : BorderColor);
                DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.BadgePillBorder, cr, bCol * ((sel || conf) ? 1f : MathF.Min(1f, globalIdle + 0.2f)));
                string cycleName = TouchControlsEditorSystem.ActiveProfileForHud.Name;
                float cycleScale = labelScale * 0.85f;
                Vector2 rawCycleSize = font.MeasureString(cycleName);
                float availCycleW = MathF.Max(12f, cr.Width - 10f);
                if (rawCycleSize.X * cycleScale > availCycleW)
                    cycleScale = Math.Clamp(availCycleW / MathF.Max(1f, rawCycleSize.X), 0.35f, cycleScale);
                Vector2 cycleSize = rawCycleSize * cycleScale;
                var cyclePos = new Vector2(
                    cr.X + (cr.Width - cycleSize.X) * 0.5f,
                    cr.Y + (cr.Height - cycleSize.Y) * 0.5f);
                HudAtlas.DrawLabel(spriteBatch, font, cycleName, cyclePos, GlyphLight, cycleScale, outline: true);
            }

            HashSet<string> activeMods = TouchControlsEditorSystem.GetActiveModNames();
            for (int i = 0; i < applied.CustomButtons.Length; i++)
            {
                CustomButtonLayout cb = applied.CustomButtons[i];
                bool sel = string.Equals(selectedCustomId, cb.Spec.Id, StringComparison.Ordinal);
                bool conf = customConflicts != null && customConflicts.Contains(cb.Spec.Id);
                bool inactiveMod = !ProfileMatcher.IsButtonModActive(cb.Spec.ModName, activeMods);
                DrawCustomButton(spriteBatch, atlas, font, cb, labelScale, sel, conf, inactiveMod);
            }
        }
    }

    public static void DrawStatusLabel(
        SpriteBatch spriteBatch,
        DynamicSpriteFont font,
        string text,
        PointF center,
        float s,
        float alpha)
    {
        if (string.IsNullOrEmpty(text) || HudAtlas.Texture is not { } atlas)
            return;

        float labelScale = Math.Clamp(0.85f * s, 0.55f, 2.0f);
        float maxTextW = MathF.Max(120f, Main.screenWidth - 48f);
        Vector2 rawSize = font.MeasureString(text);
        if (rawSize.X * labelScale > maxTextW)
            labelScale = Math.Clamp(maxTextW / MathF.Max(1f, rawSize.X), 0.40f, labelScale);
        Vector2 size = rawSize * labelScale;
        int padX = Math.Max(8, (int)MathF.Round(12f * s));
        int padY = Math.Max(4, (int)MathF.Round(6f * s));
        int w = (int)MathF.Ceiling(size.X) + padX * 2;
        int h = (int)MathF.Ceiling(size.Y) + padY * 2;
        Rectangle bg = CenteredRect(center.X, center.Y, w, h);

        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.BadgePill, bg, Color.White * (alpha * 0.90f));
        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.BadgePillBorder, bg, BorderColor * MathF.Min(1f, alpha));
        Vector2 textPos = new(
            MathF.Round(bg.X + (bg.Width - size.X) * 0.5f),
            MathF.Round(bg.Y + (bg.Height - size.Y) * 0.5f));
        HudAtlas.DrawLabel(spriteBatch, font, text, textPos, GlyphLight * alpha, labelScale, outline: true);
    }

    private static void BeginPointClamp(SpriteBatch spriteBatch)
    {
        spriteBatch.End();
        spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.PointClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity);
    }

    private static void RestoreVanillaBatch(SpriteBatch spriteBatch)
    {
        spriteBatch.End();
        spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            Main.SamplerStateForCursor,
            DepthStencilState.None,
            RasterizerState.CullCounterClockwise,
            null,
            Matrix.Identity);
    }

    private static void DrawMovementStick(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        HudLayout layout,
        HudRuntimeBridge bridge,
        float idleAlpha,
        float pressedAlpha)
    {
        bool active = bridge.MoveStick.IsActive;
        bool isDynamic = layout.MoveMode == MovementStickMode.Dynamic;
        PointF center = active && isDynamic ? bridge.MoveStick.AnchorCenter : layout.MoveStick.Center;

        float ctrlIdle = ControlIdleAlpha(bridge, HudControlId.MoveStick, idleAlpha);
        float ctrlPressed = ControlPressedAlpha(ctrlIdle);
        float fillAlpha = active ? ctrlPressed : (isDynamic ? ctrlIdle * GhostAlphaRatio : ctrlIdle);
        float borderAlpha = isDynamic && !active
            ? MathF.Min(1.0f, fillAlpha + 0.15f)
            : MathF.Min(1.0f, fillAlpha + 0.20f);

        Rectangle baseRect = CenteredRect(center.X, center.Y, layout.MoveStick.VisualRadius * 2f, layout.MoveStick.VisualRadius * 2f);
        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.JoystickBase, baseRect, Color.White * fillAlpha);
        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.JoystickBorder, baseRect, BorderColor * borderAlpha);

        if (active || !isDynamic)
            DrawCenteredSprite(spriteBatch, atlas, HudAtlasMap.StickCenterCross, baseRect, 0.25f, BorderColor * (fillAlpha * 0.85f));

        if (layout.HotbarOrientation == HotbarOrientation.TwoColumns && (active || !isDynamic))
        {
            float arrowDist = layout.MoveStick.VisualRadius * 0.62f;
            float arrowScale = MathF.Max(0.45f, MathF.Round(12f * layout.Scale) / 16f);
            Rectangle src = ToSourceRect(HudAtlasMap.GlyphChevron);
            Vector2 origin = new(src.Width * 0.5f, src.Height * 0.5f);
            Color arrowColor = GlyphLight * (fillAlpha * 0.85f);
            spriteBatch.Draw(atlas, new Vector2(center.X + arrowDist, center.Y), src, arrowColor, 0f, origin, arrowScale, SpriteEffects.None, 0f);
            spriteBatch.Draw(atlas, new Vector2(center.X - arrowDist, center.Y), src, arrowColor, MathHelper.Pi, origin, arrowScale, SpriteEffects.None, 0f);
            spriteBatch.Draw(atlas, new Vector2(center.X, center.Y + arrowDist), src, arrowColor, MathHelper.PiOver2, origin, arrowScale, SpriteEffects.None, 0f);
            spriteBatch.Draw(atlas, new Vector2(center.X, center.Y - arrowDist), src, arrowColor, -MathHelper.PiOver2, origin, arrowScale, SpriteEffects.None, 0f);
        }

        PointF knobOffset = active ? bridge.MoveStick.CurrentKnobOffset : default;
        Rectangle thumbRect = CenteredRect(
            center.X + knobOffset.X,
            center.Y + knobOffset.Y,
            layout.MoveStickThumbRadius * 2f,
            layout.MoveStickThumbRadius * 2f);
        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.JoystickThumb, thumbRect, Color.White * fillAlpha);
    }

    private static void DrawAimStick(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        HudLayout layout,
        HudRuntimeBridge bridge,
        float idleAlpha,
        float pressedAlpha)
    {
        bool active = bridge.AimStickActive;
        bool isAimUse = bridge.EffectiveAimMode == AimUseMode.AimAndUse;
        float ctrlIdle = ControlIdleAlpha(bridge, HudControlId.AimStick, idleAlpha);
        float ctrlPressed = ControlPressedAlpha(ctrlIdle);
        float fillAlpha = active ? ctrlPressed : ctrlIdle;
        float borderAlpha = MathF.Min(1.0f, fillAlpha + 0.20f);
        float goldAlpha = MathF.Max(0.95f, borderAlpha);

        PointF center = layout.AimStick.Center;
        Rectangle baseRect = CenteredRect(center.X, center.Y, layout.AimStick.VisualRadius * 2f, layout.AimStick.VisualRadius * 2f);
        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.JoystickBase, baseRect, Color.White * fillAlpha);
        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.JoystickBorder, baseRect, BorderColor * borderAlpha);

        if (layout.HotbarOrientation == HotbarOrientation.TwoColumns)
        {
            // Cardinal marks around the AimStick ring in TwoColumns mode.
            int tickLong = Math.Max(4, (int)MathF.Round(6f * layout.Scale));
            int tickShort = Math.Max(2, (int)MathF.Round(2f * layout.Scale));
            float rTick = MathF.Max(8f, layout.AimStick.VisualRadius - 8f * layout.Scale);
            Color tickColor = BorderColor * (fillAlpha * 0.85f);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.WhitePixel, CenteredRect(center.X, center.Y - rTick, tickShort, tickLong), tickColor);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.WhitePixel, CenteredRect(center.X, center.Y + rTick, tickShort, tickLong), tickColor);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.WhitePixel, CenteredRect(center.X - rTick, center.Y, tickLong, tickShort), tickColor);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.WhitePixel, CenteredRect(center.X + rTick, center.Y, tickLong, tickShort), tickColor);
        }
        else
        {
            DrawCenteredSprite(spriteBatch, atlas, HudAtlasMap.StickCenterCross, baseRect, 0.25f, BorderColor * (fillAlpha * 0.85f));
        }

        PointF knobOffset = active ? bridge.AimStickOffset : default;
        Rectangle thumbRect = CenteredRect(
            center.X + knobOffset.X,
            center.Y + knobOffset.Y,
            layout.AimStickThumbRadius * 2f,
            layout.AimStickThumbRadius * 2f);

        if (isAimUse)
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.JoystickThumbGold, thumbRect, Color.White * goldAlpha);
        else
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.JoystickThumb, thumbRect, Color.White * fillAlpha);

        if (layout.HotbarOrientation == HotbarOrientation.TwoColumns)
        {
            Item? held = Main.LocalPlayer?.HeldItem;
            Texture2D? heldTex = held != null && held.type > 0 ? HudAtlas.GetItemTexture(held.type) : null;
            if (heldTex != null)
                DrawItemCentered(spriteBatch, heldTex, held!.type, thumbRect, layout.Scale, 0.85f, isAimUse ? goldAlpha : fillAlpha);
            else
                DrawCenteredSprite(spriteBatch, atlas, HudAtlasMap.StickCenterCross, thumbRect, 0.45f, BorderColor * (fillAlpha * 0.85f));
        }
    }

    private static void DrawAimCursor(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        HudRuntimeBridge bridge,
        ViewportSnapshot vp,
        float s,
        float idleAlpha)
    {
        if (!bridge.HasAimCursor || bridge.GrapplePreviewActive || vp.ScreenWidth <= 0f || vp.ScreenHeight <= 0f)
            return;

        float liveZoom = Main.GameViewMatrix?.Zoom.X ?? vp.CameraZoom;
        float liveGravDir = (!Main.gameMenu && Main.LocalPlayer != null) ? Main.LocalPlayer.gravDir : vp.GravDir;
        var liveVp = new ViewportSnapshot(
            Main.screenWidth > 0 ? Main.screenWidth : vp.ScreenWidth,
            Main.screenHeight > 0 ? Main.screenHeight : vp.ScreenHeight,
            Main.UIScale,
            liveZoom,
            Main.screenPosition.X,
            Main.screenPosition.Y,
            liveGravDir);
        PointF livePos = CoordinateMapper.WorldToScreen(bridge.AimCursorWorldPos, liveVp);
        var pos = new PointF(MathF.Round(livePos.X), MathF.Round(livePos.Y));
        float alpha = MathF.Max(0.85f, MathF.Min(1.0f, idleAlpha + 0.25f));
        Color tint = (bridge.LastIntent.UseItemHeld || bridge.AimStickActive)
            ? GoldBright * alpha
            : GlyphLight * alpha;
        Color outline = BevelDark * alpha;

        if (bridge.IsQuickAimMode)
        {
            int diam = Math.Max(14, (int)MathF.Round(26f * s));
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.CircleBtnBorder, CenteredRect(pos.X, pos.Y, diam + 2, diam + 2), outline * 0.7f);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.CircleBtnBorder, CenteredRect(pos.X, pos.Y, diam, diam), tint);
            int dot = Math.Max(2, (int)MathF.Round(3f * s));
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.WhitePixel, CenteredRect(pos.X, pos.Y, dot + 2, dot + 2), outline);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.WhitePixel, CenteredRect(pos.X, pos.Y, dot, dot), tint);
            return;
        }

        if (bridge.AimCursorIsTileTarget)
        {
            float zoom = float.IsFinite(liveVp.CameraZoom) && liveVp.CameraZoom > 0.01f ? liveVp.CameraZoom : 1f;
            int tilePx = Math.Max(8, (int)MathF.Round(16f * zoom));
            int border = Math.Max(1, (int)MathF.Round(1.5f * s));
            Rectangle tileRect = CenteredRect(pos.X, pos.Y, tilePx, tilePx);
            Color boxCol = tint * 0.65f;
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.WhitePixel, new Rectangle(tileRect.X, tileRect.Y, tileRect.Width, border), boxCol);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.WhitePixel, new Rectangle(tileRect.X, tileRect.Bottom - border, tileRect.Width, border), boxCol);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.WhitePixel, new Rectangle(tileRect.X, tileRect.Y, border, tileRect.Height), boxCol);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.WhitePixel, new Rectangle(tileRect.Right - border, tileRect.Y, border, tileRect.Height), boxCol);
        }

        int len = Math.Max(10, (int)MathF.Round(20f * s));
        int thick = Math.Max(2, (int)MathF.Round(2.5f * s));
        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.WhitePixel, CenteredRect(pos.X, pos.Y, len + 2, thick + 2), outline);
        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.WhitePixel, CenteredRect(pos.X, pos.Y, thick + 2, len + 2), outline);
        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.WhitePixel, CenteredRect(pos.X, pos.Y, len, thick), tint);
        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.WhitePixel, CenteredRect(pos.X, pos.Y, thick, len), tint);
    }

    private static void DrawGrapplePreview(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        Player player,
        HudRuntimeBridge bridge,
        ViewportSnapshot vp,
        float s,
        float idleAlpha,
        float pressedAlpha)
    {
        if (!bridge.GrapplePreviewActive || vp.ScreenWidth <= 0f || vp.ScreenHeight <= 0f)
            return;

        PointF dir = bridge.GrapplePreviewDir;
        float dirLen = MathF.Sqrt(dir.X * dir.X + dir.Y * dir.Y);
        if (dirLen <= 0.001f)
            return;

        dir = new PointF(dir.X / dirLen, dir.Y / dirLen);
        PointF start = CoordinateMapper.WorldToScreen(new PointF(player.Center.X, player.Center.Y), vp);
        PointF rawEnd = CoordinateMapper.WorldToScreen(
            new PointF(player.Center.X + dir.X * GrapplePreviewWorldRange, player.Center.Y + dir.Y * GrapplePreviewWorldRange),
            vp);
        PointF end = ClampSegmentToViewport(start, rawEnd, vp.ScreenWidth, vp.ScreenHeight);

        float segX = end.X - start.X;
        float segY = end.Y - start.Y;
        float segLen = MathF.Sqrt(segX * segX + segY * segY);
        if (segLen <= 1f)
            return;

        float goldAlpha = MathF.Max(0.95f, MathF.Min(1.0f, pressedAlpha + 0.20f));
        float dotSize = MathF.Max(4f, MathF.Round(6f * s));
        float startOffset = GrappleDotStartOffsetDp * s;
        float step = MathF.Max(8f, GrappleDotStepDp * s);
        float invLen = 1f / segLen;
        Color dotColor = GoldBright * MathF.Max(goldAlpha, idleAlpha);

        for (float d = startOffset; d < segLen - 10f * s; d += step)
        {
            float px = start.X + segX * invLen * d;
            float py = start.Y + segY * invLen * d;
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.GrapplePreviewDot, CenteredRect(px, py, dotSize, dotSize), dotColor);
        }

        float reticleSize = MathF.Max(16f, MathF.Round(24f * s));
        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.GrappleReticle, CenteredRect(end.X, end.Y, reticleSize, reticleSize), Color.White * goldAlpha);
    }

    private static void DrawLockOnReticle(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        HudRuntimeBridge bridge,
        ViewportSnapshot vp,
        float s,
        float idleAlpha)
    {
        int npcIndex = bridge.LockedNpcIndex;
        if (npcIndex < 0 || Main.npc == null || npcIndex >= Main.npc.Length)
            return;

        NPC npc = Main.npc[npcIndex];
        if (!npc.active || !npc.CanBeChasedBy())
            return;

        PointF screenPos = CoordinateMapper.WorldToScreen(new PointF(npc.Center.X, npc.Center.Y), vp);
        if (screenPos.X < -48f || screenPos.Y < -48f || screenPos.X > vp.ScreenWidth + 48f || screenPos.Y > vp.ScreenHeight + 48f)
            return;

        float reticleSize = MathF.Round(48f * s);
        float goldAlpha = MathF.Max(0.95f, MathF.Min(1.0f, idleAlpha + 0.30f));
        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.LockOnReticle, CenteredRect(screenPos.X, screenPos.Y, reticleSize, reticleSize), Color.White * goldAlpha);
    }

    private static void DrawActionArc(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        DynamicSpriteFont font,
        Player player,
        HudLayout layout,
        HudRuntimeBridge bridge,
        float s,
        float idleAlpha,
        float pressedAlpha,
        float microScale)
    {
        float jumpIdle = ControlIdleAlpha(bridge, HudControlId.Jump, idleAlpha);
        DrawCircleGlyphButton(spriteBatch, atlas, layout.Jump, bridge.IsControlPressed(HudControlId.Jump), false, HudAtlasMap.GlyphJump, jumpIdle, ControlPressedAlpha(jumpIdle));

        // Grapple: show equipped/inventory hook item icon when loaded, else GlyphGrapple fallback; golden ring while dragging preview.
        bool grapplePressed = bridge.IsControlPressed(HudControlId.Grapple);
        float grappleIdle = ControlIdleAlpha(bridge, HudControlId.Grapple, idleAlpha);
        float grappleFill = grapplePressed ? ControlPressedAlpha(grappleIdle) : grappleIdle;
        float grappleBorder = MathF.Min(1.0f, grappleFill + 0.20f);
        Rectangle grappleRect = ToCircleRect(layout.Grapple);
        DrawCircleBase(spriteBatch, atlas, grappleRect, grappleFill, grappleBorder, bridge.GrapplePreviewActive);

        int grappleItemType = FindGrappleItemType(player);
        Texture2D? grappleTex = grappleItemType > 0 ? HudAtlas.GetItemTexture(grappleItemType) : null;
        if (grappleTex != null)
            DrawItemCentered(spriteBatch, grappleTex, grappleItemType, grappleRect, s, grapplePressed ? PressedIconScale : 1.0f, 1.0f);
        else
            DrawCenteredSprite(spriteBatch, atlas, HudAtlasMap.GlyphGrapple, grappleRect, 0.50f * (grapplePressed ? PressedIconScale : 1.0f), GlyphLight * grappleFill);

        float interactIdle = ControlIdleAlpha(bridge, HudControlId.Interact, idleAlpha);
        DrawCircleGlyphButton(spriteBatch, atlas, layout.Interact, bridge.IsControlPressed(HudControlId.Interact), false, HudAtlasMap.GlyphInteract, interactIdle, ControlPressedAlpha(interactIdle));

        // Smart Cursor / Aim Mode: '+' (bloco por bloco) vs '○' (mira rápida).
        bool smartPressed = bridge.IsControlPressed(HudControlId.SmartCursor);
        bool smartActive = bridge.IsQuickAimMode;
        float smartIdle = ControlIdleAlpha(bridge, HudControlId.SmartCursor, idleAlpha);
        float smartFill = smartPressed ? ControlPressedAlpha(smartIdle) : smartIdle;
        float smartBorder = MathF.Min(1.0f, smartFill + 0.20f);
        Rectangle smartRect = ToCircleRect(layout.SmartCursor);
        DrawCircleBase(spriteBatch, atlas, smartRect, smartFill, smartBorder, smartActive);

        float iconMult = smartPressed ? PressedIconScale : 1.0f;
        Color glyphTint = smartActive ? GoldBright * MathF.Max(0.95f, smartBorder) : GlyphLight * smartFill;
        if (smartActive)
        {
            int ringSize = Math.Max(10, (int)MathF.Round(smartRect.Width * 0.44f * iconMult));
            Rectangle ringRect = CenteredRect(smartRect.Center.X, smartRect.Center.Y, ringSize, ringSize);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.CircleBtnBorder, ringRect, glyphTint);
            int dotSize = Math.Max(2, (int)MathF.Round(3f * s));
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.WhitePixel, CenteredRect(smartRect.Center.X, smartRect.Center.Y, dotSize, dotSize), glyphTint);
        }
        else
        {
            int arm = Math.Max(8, (int)MathF.Round(smartRect.Width * 0.42f * iconMult));
            int thick = Math.Max(2, (int)MathF.Round(2.5f * s));
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.WhitePixel, CenteredRect(smartRect.Center.X, smartRect.Center.Y, arm, thick), glyphTint);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.WhitePixel, CenteredRect(smartRect.Center.X, smartRect.Center.Y, thick, arm), glyphTint);
        }

        float lockIdle = ControlIdleAlpha(bridge, HudControlId.LockOn, idleAlpha);
        DrawCircleGlyphButton(
            spriteBatch,
            atlas,
            layout.LockOn,
            bridge.IsControlPressed(HudControlId.LockOn),
            bridge.LockedNpcIndex >= 0,
            HudAtlasMap.GlyphLockOn,
            lockIdle,
            ControlPressedAlpha(lockIdle));

        if (layout.UseItem.VisualRadius > 0f)
        {
            bool usePressed = bridge.IsControlPressed(HudControlId.UseItem);
            bool hasHeldItem = player.HeldItem != null && player.HeldItem.type > 0;
            float useIdle = ControlIdleAlpha(bridge, HudControlId.UseItem, idleAlpha);
            float useFill = usePressed ? ControlPressedAlpha(useIdle) : useIdle;
            float useBorder = MathF.Min(1.0f, useFill + 0.20f);
            Rectangle useRect = ToCircleRect(layout.UseItem);
            DrawCircleBase(spriteBatch, atlas, useRect, useFill, useBorder, usePressed && hasHeldItem);
            Color useGlyphColor = hasHeldItem
                ? GlyphLight * useFill
                : GlyphLight * (useIdle * GhostAlphaRatio);
            DrawCenteredSprite(spriteBatch, atlas, HudAtlasMap.UseItem, useRect, 0.52f * (usePressed ? PressedIconScale : 1.0f), useGlyphColor);
        }

        // Compact mode badges ("AIM" / "USE" and "AUTO") with upper glyph + BadgePill mask.
        bool aimIsUse = bridge.EffectiveAimMode == AimUseMode.AimAndUse;
        float aimToggleIdle = ControlIdleAlpha(bridge, HudControlId.AimModeToggle, idleAlpha);
        DrawModeToggle(
            spriteBatch,
            atlas,
            font,
            layout.AimModeToggle,
            bridge.IsControlPressed(HudControlId.AimModeToggle),
            aimIsUse,
            aimIsUse ? HudAtlasMap.GlyphAimAndUse : HudAtlasMap.GlyphAimOnly,
            aimIsUse ? "USE" : "AIM",
            s,
            aimToggleIdle,
            ControlPressedAlpha(aimToggleIdle),
            microScale);

        bool autoActive = bridge.EffectiveAutoSwing && aimIsUse;
        float autoToggleIdle = ControlIdleAlpha(bridge, HudControlId.AutoSwingToggle, idleAlpha);
        DrawModeToggle(
            spriteBatch,
            atlas,
            font,
            layout.AutoSwingToggle,
            bridge.IsControlPressed(HudControlId.AutoSwingToggle),
            autoActive,
            HudAtlasMap.GlyphAutoSwing,
            "AUTO",
            s,
            autoToggleIdle,
            ControlPressedAlpha(autoToggleIdle),
            microScale);
    }

    private static void DrawQuickActions(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        DynamicSpriteFont font,
        Player player,
        HudLayout layout,
        HudRuntimeBridge bridge,
        float s,
        float idleAlpha,
        float pressedAlpha,
        float labelScale)
    {
        float unavailableAlpha = idleAlpha * GhostAlphaRatio;

        // 1. Quick Heal + Potion Sickness radial overlay & cached "{seconds}s".
        float healIdle = ControlIdleAlpha(bridge, HudControlId.QuickHeal, idleAlpha);
        Item? healItem = player.QuickHeal_GetItemToUse();
        bool hasHeal = healItem != null && healItem.type > 0;
        int healType = hasHeal ? healItem!.type : ItemID.HealingPotion;
        Rectangle healRect = DrawQuickActionButton(spriteBatch, atlas, layout.QuickHeal, bridge.IsControlPressed(HudControlId.QuickHeal), false, healType, hasHeal ? healIdle : healIdle * GhostAlphaRatio, s, healIdle, ControlPressedAlpha(healIdle));

        int potionSicknessIdx = player.FindBuffIndex(BuffID.PotionSickness);
        int remaining = potionSicknessIdx >= 0 ? player.buffTime[potionSicknessIdx] : player.potionDelay;
        int baseline = Math.Max(player.potionDelayTime, remaining);
        CooldownState cd = CooldownMath.Evaluate(remaining, baseline);
        if (cd.IsActive)
        {
            int inset = Math.Max(2, (int)MathF.Round(2f * s));
            Rectangle radialRect = new(
                healRect.X + inset,
                healRect.Y + inset,
                Math.Max(1, healRect.Width - inset * 2),
                Math.Max(1, healRect.Height - inset * 2));
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.GetCooldownRadial(cd.RadialFrameIndex), radialRect, CooldownRed * 0.68f);

            string cdText = HudAtlas.GetCooldownString(cd.SecondsRemaining);
            DrawFittedOutlinedText(spriteBatch, font, cdText, healRect, s, labelScale, Color.White, 4f * s);
        }

        // 2. Quick Mana + subtle non-blocking Mana Sickness 4dp bottom bar.
        float manaIdle = ControlIdleAlpha(bridge, HudControlId.QuickMana, idleAlpha);
        Item? manaItem = player.QuickMana_GetItemToUse();
        bool hasMana = manaItem != null && manaItem.type > 0;
        int manaType = hasMana ? manaItem!.type : ItemID.ManaPotion;
        Rectangle manaRect = DrawQuickActionButton(spriteBatch, atlas, layout.QuickMana, bridge.IsControlPressed(HudControlId.QuickMana), false, manaType, hasMana ? manaIdle : manaIdle * GhostAlphaRatio, s, manaIdle, ControlPressedAlpha(manaIdle));

        int manaSicknessIdx = player.FindBuffIndex(BuffID.ManaSickness);
        if (manaSicknessIdx >= 0 && player.buffTime[manaSicknessIdx] > 0)
        {
            int manaRem = player.buffTime[manaSicknessIdx];
            int manaBase = Math.Max(Player.manaSickTimeMax, manaRem);
            float frac = Math.Clamp((float)manaRem / Math.Max(1, manaBase), 0f, 1f);
            int barH = Math.Max(2, (int)MathF.Round(ManaSicknessBarHeightDp * s));
            int padX = Math.Max(2, (int)MathF.Round(6f * s));
            int trackW = Math.Max(1, manaRect.Width - padX * 2);
            int barY = manaRect.Bottom - barH - Math.Max(1, (int)MathF.Round(4f * s));
            Rectangle trackRect = new(manaRect.X + padX, barY, trackW, barH);
            Rectangle fillRect = new(trackRect.X, barY, Math.Max(1, (int)MathF.Round(trackW * frac)), barH);

            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.CooldownTrack, trackRect, Color.White * 0.45f);
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.CooldownFill, fillRect, ManaBlue * 0.45f);
        }

        // 3. Quick Buff
        float buffIdle = ControlIdleAlpha(bridge, HudControlId.QuickBuff, idleAlpha);
        int buffItemType = FindBuffPotionItemType(player);
        bool hasBuff = buffItemType > 0;
        DrawQuickActionButton(spriteBatch, atlas, layout.QuickBuff, bridge.IsControlPressed(HudControlId.QuickBuff), false, hasBuff ? buffItemType : ItemID.IronskinPotion, hasBuff ? buffIdle : buffIdle * GhostAlphaRatio, s, buffIdle, ControlPressedAlpha(buffIdle));

        // 4. Mount (golden ring while mounted)
        float mountIdle = ControlIdleAlpha(bridge, HudControlId.Mount, idleAlpha);
        Item? mountItem = player.QuickMount_GetItemToUse();
        bool hasMount = mountItem != null && mountItem.type > 0;
        int mountType = hasMount ? mountItem!.type : ItemID.SlimySaddle;
        DrawQuickActionButton(spriteBatch, atlas, layout.Mount, bridge.IsControlPressed(HudControlId.Mount), player.mount.Active, mountType, hasMount ? mountIdle : mountIdle * GhostAlphaRatio, s, mountIdle, ControlPressedAlpha(mountIdle));
    }

    private static void DrawHotbar(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        DynamicSpriteFont font,
        Player player,
        HudLayout layout,
        HudRuntimeBridge bridge,
        float s,
        float idleAlpha,
        float pressedAlpha,
        float microScale)
    {
        for (int i = 0; i < layout.HotbarSlots.Length; i++)
        {
            RectControl slot = layout.HotbarSlots[i];
            if (!slot.IsVisible)
                continue;

            bool selected = i == player.selectedItem;
            bool pressed = bridge.IsControlPressed(slot.Id);
            float fillAlpha = pressed ? pressedAlpha : idleAlpha;
            float borderAlpha = MathF.Min(1.0f, fillAlpha + 0.20f);
            float goldAlpha = MathF.Max(0.95f, borderAlpha);

            Rectangle rect = ToRect(slot.VisualRect);
            if (selected)
            {
                DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.HotbarSlot, rect, GoldAccent * MathF.Max(0.85f, fillAlpha));
                DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.HotbarSlotBorder, rect, BevelDark * goldAlpha);
                DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.HotbarSlotGold, rect, Color.White * goldAlpha);
            }
            else
            {
                DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.HotbarSlot, rect, Color.White * fillAlpha);
                DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.HotbarSlotBorder, rect, BorderColor * borderAlpha);
            }

            if (player.inventory == null || i >= player.inventory.Length)
                continue;

            Item? item = player.inventory[i];
            if (item == null || item.type <= 0)
                continue;

            Texture2D? itemTex = HudAtlas.GetItemTexture(item.type);
            if (itemTex != null)
            {
                DrawItemCentered(spriteBatch, itemTex, item.type, rect, s, pressed ? PressedIconScale : 1.0f, 1.0f);
            }
            else
            {
                // Pending icon fallback: keep frame and short label so the slot stays readable.
                DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.HotbarSlotBorder, rect, BorderColor * borderAlpha);
                string fallback = string.IsNullOrWhiteSpace(item.Name)
                    ? "?"
                    : (item.Name.Length > 3 ? item.Name.Substring(0, 3) : item.Name);
                Vector2 fbSize = font.MeasureString(fallback) * microScale;
                Vector2 fbPos = new(
                    MathF.Round(rect.Center.X - fbSize.X * 0.5f),
                    MathF.Round(rect.Center.Y - fbSize.Y * 0.5f));
                spriteBatch.DrawString(font, fallback, new Vector2(fbPos.X + 1f, fbPos.Y + 1f), BevelDark, 0f, Vector2.Zero, microScale, SpriteEffects.None, 0f);
                spriteBatch.DrawString(font, fallback, fbPos, GlyphLight, 0f, Vector2.Zero, microScale, SpriteEffects.None, 0f);
            }

            if (item.stack > 1)
            {
                string stackText = HudAtlas.GetStackString(item.stack);
                Vector2 rawSize = font.MeasureString(stackText);
                float maxW = MathF.Max(1f, rect.Width - 6f * s);
                float textScale = MathF.Min(microScale, maxW / MathF.Max(1f, rawSize.X));
                Vector2 drawnSize = rawSize * textScale;
                Vector2 pos = new(
                    MathF.Round(rect.Right - drawnSize.X - 4f * s),
                    MathF.Round(rect.Bottom - drawnSize.Y - 2f * s));
                spriteBatch.DrawString(font, stackText, new Vector2(pos.X + 1f, pos.Y + 1f), BevelDark, 0f, Vector2.Zero, textScale, SpriteEffects.None, 0f);
                spriteBatch.DrawString(font, stackText, pos, Color.White, 0f, Vector2.Zero, textScale, SpriteEffects.None, 0f);
            }
        }

        // Collapse/Expand chevron (Accessibility fallback labels: "Collapse Hotbar" / "Expand Hotbar").
        RectControl toggle = layout.HotbarCollapseToggle;
        bool togglePressed = bridge.IsControlPressed(HudControlId.HotbarCollapseToggle);
        float chevFill = togglePressed ? pressedAlpha : idleAlpha;
        float chevBorder = MathF.Min(1.0f, chevFill + 0.20f);
        Rectangle chevRect = ToRect(toggle.VisualRect);
        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.SmallBtnBase, chevRect, Color.White * chevFill);
        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.SmallBtnBorder, chevRect, BorderColor * chevBorder);

        float chevRotation = layout.HotbarOrientation switch
        {
            HotbarOrientation.Vertical => bridge.HotbarExpanded ? MathHelper.PiOver2 : -MathHelper.PiOver2,
            HotbarOrientation.TwoColumns => bridge.HotbarExpanded ? -MathHelper.PiOver2 : MathHelper.PiOver2,
            _ => bridge.HotbarExpanded ? 0f : MathHelper.Pi
        };
        float chevScale = MathF.Round(16f * s) / 16f * (togglePressed ? PressedIconScale : 1.0f);
        Rectangle src = ToSourceRect(HudAtlasMap.GlyphChevron);
        spriteBatch.Draw(
            atlas,
            new Vector2(chevRect.Center.X, chevRect.Center.Y),
            src,
            GlyphLight * chevFill,
            chevRotation,
            new Vector2(src.Width * 0.5f, src.Height * 0.5f),
            MathF.Max(0.5f, chevScale),
            SpriteEffects.None,
            0f);
    }

    private static void DrawZoomButtons(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        HudLayout layout,
        HudRuntimeBridge bridge,
        float s,
        float idleAlpha,
        float pressedAlpha)
    {
        // Accessibility fallback labels: "Zoom In" / "Zoom Out".
        float zoomInIdle = ControlIdleAlpha(bridge, HudControlId.ZoomIn, idleAlpha);
        float zoomOutIdle = ControlIdleAlpha(bridge, HudControlId.ZoomOut, idleAlpha);
        DrawSmallGlyphButton(spriteBatch, atlas, layout.ZoomIn, bridge.IsControlPressed(HudControlId.ZoomIn), HudAtlasMap.GlyphZoomIn, zoomInIdle, ControlPressedAlpha(zoomInIdle));
        DrawSmallGlyphButton(spriteBatch, atlas, layout.ZoomOut, bridge.IsControlPressed(HudControlId.ZoomOut), HudAtlasMap.GlyphZoomOut, zoomOutIdle, ControlPressedAlpha(zoomOutIdle));
    }

    private static float ControlIdleAlpha(HudRuntimeBridge bridge, HudControlId id, float globalIdle) =>
        bridge.CurrentOpacities.TryGetValue(id, out float mult)
            ? Math.Clamp(globalIdle * mult, 0.1f, 1.0f)
            : globalIdle;

    private static float ControlPressedAlpha(float ctrlIdle) =>
        Math.Clamp(ctrlIdle + 0.25f, ctrlIdle, 1.0f);

    private static void DrawCircleGlyphButton(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        CircleControl ctrl,
        bool pressed,
        bool activeGold,
        AtlasRect glyph,
        float idleAlpha,
        float pressedAlpha)
    {
        float fillAlpha = pressed ? pressedAlpha : idleAlpha;
        float borderAlpha = MathF.Min(1.0f, fillAlpha + 0.20f);
        Rectangle rect = ToCircleRect(ctrl);
        DrawCircleBase(spriteBatch, atlas, rect, fillAlpha, borderAlpha, activeGold);
        Color glyphColor = activeGold ? GoldBright * MathF.Max(0.95f, borderAlpha) : GlyphLight * fillAlpha;
        DrawCenteredSprite(spriteBatch, atlas, glyph, rect, 0.50f * (pressed ? PressedIconScale : 1.0f), glyphColor);
    }

    private static void DrawSmallGlyphButton(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        RectControl ctrl,
        bool pressed,
        AtlasRect glyph,
        float idleAlpha,
        float pressedAlpha)
    {
        if (!ctrl.IsVisible)
            return;

        float fillAlpha = pressed ? pressedAlpha : idleAlpha;
        float borderAlpha = MathF.Min(1.0f, fillAlpha + 0.20f);
        Rectangle rect = ToRect(ctrl.VisualRect);
        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.SmallBtnBase, rect, Color.White * fillAlpha);
        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.SmallBtnBorder, rect, BorderColor * borderAlpha);
        DrawCenteredSprite(spriteBatch, atlas, glyph, rect, 0.52f * (pressed ? PressedIconScale : 1.0f), GlyphLight * fillAlpha);
    }

    private static Rectangle DrawQuickActionButton(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        RectControl ctrl,
        bool pressed,
        bool activeGold,
        int itemType,
        float iconAlpha,
        float s,
        float idleAlpha,
        float pressedAlpha)
    {
        float fillAlpha = pressed ? pressedAlpha : idleAlpha;
        float borderAlpha = MathF.Min(1.0f, fillAlpha + 0.20f);
        Rectangle rect = ToRect(ctrl.VisualRect);
        DrawCircleBase(spriteBatch, atlas, rect, fillAlpha, borderAlpha, activeGold);

        Texture2D? itemTex = itemType > 0 ? HudAtlas.GetItemTexture(itemType) : null;
        if (itemTex != null)
            DrawItemCentered(spriteBatch, itemTex, itemType, rect, s, pressed ? PressedIconScale : 1.0f, iconAlpha);

        return rect;
    }

    private static void DrawCircleBase(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        Rectangle rect,
        float fillAlpha,
        float borderAlpha,
        bool activeGold)
    {
        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.CircleBtnBase, rect, Color.White * fillAlpha);
        if (activeGold)
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.CircleBtnGoldRing, rect, Color.White * MathF.Max(0.95f, borderAlpha));
        else
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.CircleBtnBorder, rect, BorderColor * borderAlpha);
    }

    private static void DrawModeToggle(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        DynamicSpriteFont font,
        RectControl ctrl,
        bool pressed,
        bool activeGold,
        AtlasRect glyph,
        string label,
        float s,
        float idleAlpha,
        float pressedAlpha,
        float microScale)
    {
        float fillAlpha = pressed ? pressedAlpha : idleAlpha;
        float borderAlpha = MathF.Min(1.0f, fillAlpha + 0.20f);
        float goldAlpha = MathF.Max(0.95f, borderAlpha);
        Rectangle rect = ToRect(ctrl.VisualRect);

        // Upper glyph inside 40x36dp toggle rect.
        int glyphSize = Math.Max(10, (int)MathF.Round(14f * s * (pressed ? PressedIconScale : 1.0f)));
        Rectangle glyphRect = new(
            rect.Center.X - glyphSize / 2,
            rect.Y + Math.Max(1, (int)MathF.Round(1f * s)),
            glyphSize,
            glyphSize);
        DrawSpriteRect(spriteBatch, atlas, glyph, glyphRect, (activeGold ? GoldBright * goldAlpha : GlyphLight * fillAlpha));

        // Lower BadgePill with exact Option A border mask or golden active overlay.
        int maxPillH = Math.Max(0, rect.Height);
        int pillH = Math.Clamp((int)MathF.Round(18f * s), Math.Min(12, maxPillH), maxPillH);
        Rectangle pillRect = new(rect.X, rect.Bottom - pillH, rect.Width, pillH);
        DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.BadgePill, pillRect, Color.White * fillAlpha);
        if (activeGold)
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.BadgePillGold, pillRect, Color.White * goldAlpha);
        else
            DrawSpriteRect(spriteBatch, atlas, HudAtlasMap.BadgePillBorder, pillRect, BorderColor * borderAlpha);

        Vector2 rawSize = font.MeasureString(label);
        float maxW = MathF.Max(1f, pillRect.Width - 6f * s);
        float maxH = MathF.Max(1f, pillRect.Height - 2f * s);
        float fitScale = MathF.Min(microScale, MathF.Min(maxW / MathF.Max(1f, rawSize.X), maxH / MathF.Max(1f, rawSize.Y)));
        Vector2 size = rawSize * fitScale;
        Vector2 pos = new(
            MathF.Round(pillRect.X + (pillRect.Width - size.X) * 0.5f),
            MathF.Round(pillRect.Y + (pillRect.Height - size.Y) * 0.5f));
        spriteBatch.DrawString(font, label, new Vector2(pos.X + 1f, pos.Y + 1f), BevelDark, 0f, Vector2.Zero, fitScale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, pos, activeGold ? GoldBright * goldAlpha : GlyphLight * fillAlpha, 0f, Vector2.Zero, fitScale, SpriteEffects.None, 0f);
    }

    private static void DrawItemCentered(
        SpriteBatch spriteBatch,
        Texture2D tex,
        int itemType,
        Rectangle destRect,
        float s,
        float scaleMultiplier,
        float alpha)
    {
        Rectangle frame = (Main.itemAnimations != null && itemType > 0 && itemType < Main.itemAnimations.Length && Main.itemAnimations[itemType] != null)
            ? Main.itemAnimations[itemType].GetFrame(tex)
            : tex.Bounds;

        float maxSide = MathF.Max(8f, MathF.Min(destRect.Width, destRect.Height) - 10f * s) * scaleMultiplier;
        float fit = MathF.Min(maxSide / Math.Max(1, frame.Width), maxSide / Math.Max(1, frame.Height));
        Vector2 origin = new(frame.Width * 0.5f, frame.Height * 0.5f);
        Vector2 pos = new(destRect.Center.X, destRect.Center.Y);
        spriteBatch.Draw(tex, pos, frame, Color.White * alpha, 0f, origin, fit, SpriteEffects.None, 0f);
    }

    private static void DrawFittedOutlinedText(
        SpriteBatch spriteBatch,
        DynamicSpriteFont font,
        string text,
        Rectangle bounds,
        float s,
        float targetScale,
        Color color,
        float padPx)
    {
        Vector2 rawSize = font.MeasureString(text);
        float maxW = MathF.Max(1f, bounds.Width - padPx * 2f);
        float scale = MathF.Min(targetScale, maxW / MathF.Max(1f, rawSize.X));
        Vector2 size = rawSize * scale;
        Vector2 pos = new(
            MathF.Round(bounds.X + (bounds.Width - size.X) * 0.5f),
            MathF.Round(bounds.Y + (bounds.Height - size.Y) * 0.5f));
        float o = MathF.Max(1f, MathF.Round(s));
        spriteBatch.DrawString(font, text, new Vector2(pos.X - o, pos.Y), BevelDark, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, text, new Vector2(pos.X + o, pos.Y), BevelDark, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, text, new Vector2(pos.X, pos.Y - o), BevelDark, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, text, new Vector2(pos.X, pos.Y + o), BevelDark, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, text, pos, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
    }

    private static void DrawSpriteRect(SpriteBatch spriteBatch, Texture2D atlas, AtlasRect sprite, Rectangle dest, Color color) =>
        spriteBatch.Draw(atlas, dest, ToSourceRect(sprite), color);

    private static void DrawCenteredSprite(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        AtlasRect sprite,
        Rectangle bounds,
        float sizeFraction,
        Color color)
    {
        int size = Math.Max(4, (int)MathF.Round(MathF.Min(bounds.Width, bounds.Height) * sizeFraction));
        Rectangle dest = new(bounds.Center.X - size / 2, bounds.Center.Y - size / 2, size, size);
        DrawSpriteRect(spriteBatch, atlas, sprite, dest, color);
    }

    private static Texture2D? TryGetLoadedAsset(Asset<Texture2D>? asset) =>
        asset != null && asset.IsLoaded ? asset.Value : null;

    private static int FindGrappleItemType(Player player)
    {
        if (player.miscEquips != null && player.miscEquips.Length > 4)
        {
            Item? equipped = player.miscEquips[4];
            if (equipped != null && equipped.type > 0 && equipped.shoot > 0 &&
                equipped.shoot < Main.projHook.Length && Main.projHook[equipped.shoot])
            {
                return equipped.type;
            }
        }

        if (player.inventory != null)
        {
            for (int i = 0; i < player.inventory.Length; i++)
            {
                Item? item = player.inventory[i];
                if (item != null && item.type > 0 && item.stack > 0 && item.shoot > 0 &&
                    item.shoot < Main.projHook.Length && Main.projHook[item.shoot])
                {
                    return item.type;
                }
            }
        }

        return 0;
    }

    private static int FindBuffPotionItemType(Player player)
    {
        if (player.inventory == null)
            return 0;

        for (int i = 0; i < player.inventory.Length; i++)
        {
            Item? item = player.inventory[i];
            if (item != null && item.type > 0 && item.stack > 0 && item.buffType > 0 &&
                item.consumable && item.damage <= 0 && item.healLife <= 0 && item.healMana <= 0)
            {
                return item.type;
            }
        }

        return 0;
    }

    private static PointF ClampSegmentToViewport(PointF start, PointF end, float width, float height)
    {
        float dx = end.X - start.X;
        float dy = end.Y - start.Y;
        float t = 1f;

        if (dx < -0.001f && end.X < 0f)
            t = MathF.Min(t, -start.X / dx);
        else if (dx > 0.001f && end.X > width)
            t = MathF.Min(t, (width - start.X) / dx);

        if (dy < -0.001f && end.Y < 0f)
            t = MathF.Min(t, -start.Y / dy);
        else if (dy > 0.001f && end.Y > height)
            t = MathF.Min(t, (height - start.Y) / dy);

        t = Math.Clamp(t, 0f, 1f);
        return new PointF(start.X + dx * t, start.Y + dy * t);
    }

    private static Rectangle ToSourceRect(AtlasRect r) => new(r.X, r.Y, r.Width, r.Height);

    private static Rectangle ToRect(RectF r) => new(
        (int)MathF.Round(r.X),
        (int)MathF.Round(r.Y),
        Math.Max(0, (int)MathF.Round(r.Width)),
        Math.Max(0, (int)MathF.Round(r.Height)));

    private static Rectangle ToCircleRect(CircleControl c) =>
        CenteredRect(c.Center.X, c.Center.Y, c.VisualRadius * 2f, c.VisualRadius * 2f);

    private static Rectangle CenteredRect(float cx, float cy, float width, float height)
    {
        int w = Math.Max(0, (int)MathF.Round(width));
        int h = Math.Max(0, (int)MathF.Round(height));
        return new Rectangle((int)MathF.Round(cx - w * 0.5f), (int)MathF.Round(cy - h * 0.5f), w, h);
    }
}
