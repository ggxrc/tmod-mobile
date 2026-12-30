#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.UI.Chat;
using tModMobile.Common.Config;
using tModMobile.Core.Editor;
using tModMobile.Core.Touch;
using tModMobile.Domain.Editor;
using tModMobile.Domain.Input;
using tModMobile.Domain.ModUi;
using InputMode = tModMobile.Domain.Input.InputMode;

namespace tModMobile.Core.ModUi;

public sealed class NativeUiAdaptationSystem : ModSystem
{
    private static readonly FieldInfo? UiScaleWantedField =
        typeof(Main).GetField("_uiScaleWanted", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
    private static readonly FieldInfo? UiScaleUsedField =
        typeof(Main).GetField("_uiScaleUsed", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
    private static readonly FieldInfo? UiScaleMatrixField =
        typeof(Main).GetField("_uiScaleMatrix", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
    private static readonly MethodInfo? UiScaleSetMethod =
        typeof(Main).GetProperty(nameof(Main.UIScale), BindingFlags.Static | BindingFlags.Public)?.SetMethod;
    private static readonly Type? UiModConfigType =
        typeof(Main).Assembly.GetType("Terraria.ModLoader.Config.UI.UIModConfig");
    private static readonly Type? BooleanElementType =
        typeof(Main).Assembly.GetType("Terraria.ModLoader.Config.UI.BooleanElement");
    private static readonly Type? ConfigElementType =
        typeof(Main).Assembly.GetType("Terraria.ModLoader.Config.UI.ConfigElement");
    private static readonly Type? RangeElementType =
        typeof(Main).Assembly.GetType("Terraria.ModLoader.Config.UI.RangeElement");
    private static readonly FieldInfo? ModConfigMessageField =
        UiModConfigType?.GetField("message", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
    private static readonly MethodInfo? BooleanElementDrawSelfMethod =
        BooleanElementType?.GetMethod("DrawSelf", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly MethodInfo? ConfigElementDrawSelfMethod =
        ConfigElementType?.GetMethod("DrawSelf", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly MethodInfo? MenuLoaderUpdateInnerMethod =
        typeof(MenuLoader).GetMethod("UpdateAndDrawModMenuInner", BindingFlags.Static | BindingFlags.NonPublic);
    private static readonly MethodInfo? MainDrawVersionNumberMethod =
        typeof(Main).GetMethod("DrawVersionNumber", BindingFlags.Static | BindingFlags.NonPublic);
    private static readonly MethodInfo? MainHandleNewsMethod =
        typeof(Main).GetMethod("HandleNews", BindingFlags.Static | BindingFlags.NonPublic);
    private static readonly FieldInfo? MainNewsTextField =
        typeof(Main).GetField("newsText", BindingFlags.Static | BindingFlags.NonPublic);
    private static readonly FieldInfo? UiTextPanelStringScaleField =
        typeof(UITextPanel<string>).GetField("_textScale", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo? UiTextPanelStringSizeField =
        typeof(UITextPanel<string>).GetField("_textSize", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo? UiTextPanelLocalizedScaleField =
        typeof(UITextPanel<LocalizedText>).GetField("_textScale", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo? UiTextPanelLocalizedSizeField =
        typeof(UITextPanel<LocalizedText>).GetField("_textSize", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo? MainMhField =
        typeof(Main).GetField("mH", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
    private static readonly FieldInfo? MinimapLeftOffsetField =
        typeof(Main).GetField("_minimapTopRightAnchorOffsetTowardsLeft", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
    private static readonly FieldInfo? MinimapBottomOffsetField =
        typeof(Main).GetField("_minimapTopRightAnchorOffsetTowardsBottom", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

    private static readonly HashSet<string> AlwaysAdaptStateNames = new(StringComparer.Ordinal)
    {
        "UICharacterSelect",
        "UIWorldSelect",
        "UIModConfig",
        "UIModConfigList",
        "UICharacterCreation",
        "UIWorldCreation",
        "UIWorkshopHub",
        "UIAchievementsMenu",
        "UIManageMods",
        "UIModBrowser",
        "UIModSources",
        "UIModPacks",
        "UIResourcePacks",
        "UIInfoMessage",
        "UIErrorMessage"
    };

    private sealed class LayoutBackup
    {
        public bool IsAdapted;
        public UIElement? RootContainer;
        public StyleDimension OrigWidth;
        public StyleDimension OrigMaxWidth;
        public StyleDimension OrigTop;
        public StyleDimension OrigHeight;
        public StyleDimension OrigMaxHeight;
        public StyleDimension OrigLeft;
        public float OrigHAlign;
        public float OrigVAlign;
        public float OrigMarginLeft;
        public float OrigMarginRight;
        public float OrigMarginTop;
        public float OrigMarginBottom;
        public int LastOrigW;
        public int LastOrigH;
        public float LastUiScale;
        public RectF LastSafeArea;
        public int LastChildCount = -1;
        public readonly List<(UIScrollbar Bar, StyleDimension OrigWidth)> Scrollbars = new();
        public readonly List<(UIElement Button, StyleDimension OrigTop, StyleDimension OrigHeight)> BottomButtons = new();
        public readonly List<(UIElement Panel, StyleDimension OrigMinWidth)> PercentTextPanels = new();
        public readonly List<(UIElement El, StyleDimension OrigLeft, StyleDimension OrigWidth, StyleDimension OrigMinWidth, StyleDimension OrigMaxWidth, float OrigHAlign)> AdjustedSiblings = new();
        public readonly List<(UIElement El, StyleDimension OrigLeft, StyleDimension OrigTop)> ClampedFloating = new();
    }

    private static ConditionalWeakTable<UIState, LayoutBackup> _layoutBackups = new();
    private static WeakReference<UIState>? _activeFitState;
    private static float? _activeFitUiScale;
    private static bool _initialized;
    private static bool _pendingRecalculateUi;
    private static int _adaptedStateCount;
    private static float _lastEffectiveUiScale = -1f;
    private static float _lastMenuSwapScale = 1f;
    private static float _lastMenuSwapMaxWidth = float.PositiveInfinity;

    public override void Load()
    {
        if (Main.dedServ)
            return;

        if (UiScaleSetMethod != null)
            MonoModHooks.Add(UiScaleSetMethod, (Action<Action<float>, float>)OnSetUiScale);
        if (BooleanElementDrawSelfMethod != null)
            MonoModHooks.Modify(BooleanElementDrawSelfMethod, OnBooleanElementDrawSelfIl);
        if (ConfigElementDrawSelfMethod != null)
            MonoModHooks.Modify(ConfigElementDrawSelfMethod, OnConfigElementDrawSelfIl);
        if (MenuLoaderUpdateInnerMethod != null)
            MonoModHooks.Modify(MenuLoaderUpdateInnerMethod, OnMenuLoaderDrawIl);
        if (MainDrawVersionNumberMethod != null)
            MonoModHooks.Modify(MainDrawVersionNumberMethod, OnDrawVersionNumberIl);
        if (MainHandleNewsMethod != null)
            MonoModHooks.Modify(MainHandleNewsMethod, OnHandleNewsIl);

        On_Main.SetDisplayMode += OnSetDisplayMode;
        On_Main.PreDrawMenu += OnPreDrawMenu;
        On_Main.UpdateMinimapAnchors += OnUpdateMinimapAnchors;
        On_Main.DrawMap += OnDrawMap;
        On_Main.DrawInterface_16_MapOrMinimap += OnDrawInterfaceMapOrMinimap;
        On_Main.DrawInterface_28_InfoAccs += OnDrawInterfaceInfoAccs;
        On_UserInterface.Update += OnUserInterfaceUpdate;
        On_UserInterface.Draw += OnUserInterfaceDraw;
        On_Main.DrawInterface += OnDrawInterface;
        On_Main.DrawMenu += OnDrawMenu;
        IL_Main.DrawMenu += OnDrawMenuIl;
        Main.OnPostDraw += OnPostDraw;
        TouchEngineSystem.TouchModeChanged += NotifyTouchModeChanged;
    }

    public override void Unload()
    {
        if (!Main.dedServ)
        {
            TouchEngineSystem.TouchModeChanged -= NotifyTouchModeChanged;
            On_Main.SetDisplayMode -= OnSetDisplayMode;
            On_Main.PreDrawMenu -= OnPreDrawMenu;
            On_Main.UpdateMinimapAnchors -= OnUpdateMinimapAnchors;
            On_Main.DrawMap -= OnDrawMap;
            On_Main.DrawInterface_16_MapOrMinimap -= OnDrawInterfaceMapOrMinimap;
            On_Main.DrawInterface_28_InfoAccs -= OnDrawInterfaceInfoAccs;
            On_UserInterface.Update -= OnUserInterfaceUpdate;
            On_UserInterface.Draw -= OnUserInterfaceDraw;
            On_Main.DrawInterface -= OnDrawInterface;
            On_Main.DrawMenu -= OnDrawMenu;
            IL_Main.DrawMenu -= OnDrawMenuIl;
            Main.OnPostDraw -= OnPostDraw;
        }

        _layoutBackups = new ConditionalWeakTable<UIState, LayoutBackup>();
        _activeFitState = null;
        _activeFitUiScale = null;
        _initialized = false;
        _pendingRecalculateUi = false;
        _adaptedStateCount = 0;
        _lastEffectiveUiScale = -1f;
        _lastMenuSwapScale = 1f;
        _lastMenuSwapMaxWidth = float.PositiveInfinity;
    }

    public static void NotifyTouchModeChanged(bool isTouchActive)
    {
        if (Main.dedServ)
            return;

        if (!isTouchActive)
        {
            _activeFitState = null;
            _activeFitUiScale = null;
            _lastEffectiveUiScale = -1f;
            _pendingRecalculateUi = false;
            TryRestoreStateIfAdapted(Main.MenuUI);
            TryRestoreStateIfAdapted(Main.InGameUI);

            float wanted = ReadWantedUiScale();
            Main.UIScale = wanted;
            Main.FixUIScale();
            RecalculateWithUiZoom(Main.MenuUI);
            RecalculateWithUiZoom(Main.InGameUI);
        }
        else
        {
            _pendingRecalculateUi = true;
        }
    }

    private static void TryRestoreStateIfAdapted(UserInterface? ui)
    {
        UIState? state = ui?.CurrentState;
        if (state == null)
            return;

        if (_layoutBackups.TryGetValue(state, out LayoutBackup? backup) &&
            backup.IsAdapted &&
            ApplyOrRestoreStateLayout(state, shouldAdapt: false))
        {
            RecalculateWithUiZoom(ui);
        }
    }

    public override void PostUpdateInput()
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return;

        if (!_initialized)
        {
            _initialized = true;
            EnsureDisplayModesPopulated();
            Main.FixUIScale();
        }

        UIState? currentState = Main.gameMenu ? Main.MenuUI?.CurrentState : Main.InGameUI?.CurrentState;
        ClearActiveFitIfStateChanged(currentState);

        float wanted = ReadWantedUiScale();
        var (origW, origH) = GetLogicalScreenSize();
        float expected = NativeUiScaleMath.ResolveTargetUiScale(
            Main.gameMenu,
            Main.SettingDontScaleMainMenuUp,
            wanted,
            origW,
            origH);
        if (_activeFitUiScale.HasValue && expected > _activeFitUiScale.Value)
            expected = _activeFitUiScale.Value;
        if (MathF.Abs(Main.UIScale - expected) > 0.005f)
        {
            ApplyUiScaleFields(expected);
            _lastEffectiveUiScale = expected;
            _pendingRecalculateUi = true;
        }

        if (_pendingRecalculateUi)
        {
            _pendingRecalculateUi = false;
            RecalculateWithUiZoom(Main.MenuUI);
            RecalculateWithUiZoom(Main.InGameUI);
        }
    }

    public static bool IsPointOverScrollbar(PointF screenPos)
    {
        if (Main.dedServ)
            return false;

        UIState? state = Main.gameMenu ? Main.MenuUI?.CurrentState : Main.InGameUI?.CurrentState;
        if (state == null)
            return false;

        PointF ui = CoordinateMapper.ScreenToUi(screenPos, Main.UIScale);
        UIElement? hit = state.GetElementAt(new Vector2(ui.X, ui.Y));
        return hit is UIScrollbar;
    }

    public static void EnsureDisplayModesPopulated()
    {
        if (Main.dedServ || Main.numDisplayModes > 1)
            return;

        int nativeW = Main.screenWidth;
        int nativeH = Main.screenHeight;
        try
        {
            DisplayMode? current = GraphicsAdapter.DefaultAdapter?.CurrentDisplayMode;
            if (current != null && current.Width > 0 && current.Height > 0)
            {
                nativeW = current.Width;
                nativeH = current.Height;
            }
        }
        catch (Exception)
        {
        }

        var existing = new List<ResolutionMode>(Math.Max(0, Main.numDisplayModes));
        for (int i = 0; i < Main.numDisplayModes && i < Main.displayWidth.Length; i++)
            existing.Add(new ResolutionMode(Main.displayWidth[i], Main.displayHeight[i]));

        int maxW = Math.Max(Main.maxScreenW, nativeW);
        int maxH = Math.Max(Main.maxScreenH, nativeH);
        List<ResolutionMode> modes = DisplayResolutionCatalog.BuildModes(
            nativeW,
            nativeH,
            Main.minScreenW,
            Main.minScreenH,
            maxW,
            maxH,
            existing,
            Main.displayWidth.Length);

        for (int i = 0; i < modes.Count; i++)
        {
            Main.displayWidth[i] = modes[i].Width;
            Main.displayHeight[i] = modes[i].Height;
        }

        Main.numDisplayModes = modes.Count;
    }

    private static void OnSetUiScale(Action<float> orig, float value)
    {
        orig(value);

        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return;

        var (origW, origH) = GetLogicalScreenSize();
        float effective = NativeUiScaleMath.ResolveTargetUiScale(
            Main.gameMenu,
            Main.SettingDontScaleMainMenuUp,
            value,
            origW,
            origH);
        UIState? currentState = Main.gameMenu ? Main.MenuUI?.CurrentState : Main.InGameUI?.CurrentState;
        ClearActiveFitIfStateChanged(currentState);
        if (_activeFitUiScale.HasValue && effective > _activeFitUiScale.Value)
            effective = _activeFitUiScale.Value;
        ApplyUiScaleFields(effective);

        if (MathF.Abs(effective - _lastEffectiveUiScale) > 0.005f)
        {
            _lastEffectiveUiScale = effective;
            _pendingRecalculateUi = true;
        }
    }

    private static void OnSetDisplayMode(On_Main.orig_SetDisplayMode orig, int width, int height, bool fullscreen)
    {
        orig(width, height, fullscreen);

        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return;

        if (fullscreen &&
            (Main.screenWidth != width || Main.screenHeight != height) &&
            width >= Main.minScreenW &&
            height >= Main.minScreenH)
        {
            // RAL's fullscreen patch stretches the window backbuffer to the screen while honoring the chosen resolution.
            orig(width, height, false);
        }

        EnsureDisplayModesPopulated();
        Main.FixUIScale();
    }

    private static void OnDrawInterface(On_Main.orig_DrawInterface orig, Main self, GameTime gameTime)
    {
        orig(self, gameTime);
        if (!Main.dedServ && TouchEngineSystem.IsTouchActive)
            ConsumeTouchClickEdgesAfterDraw();
    }

    private static void OnDrawMenu(On_Main.orig_DrawMenu orig, Main self, GameTime gameTime)
    {
        orig(self, gameTime);
        if (!Main.dedServ && TouchEngineSystem.IsTouchActive)
            ConsumeTouchClickEdgesAfterDraw();
    }

    private static void OnPreDrawMenu(
        On_Main.orig_PreDrawMenu orig,
        Main self,
        out Point screenSizeCache,
        out Point screenSizeCacheAfterScaling)
    {
        orig(self, out screenSizeCache, out screenSizeCacheAfterScaling);

        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return;

        var (fallbackW, fallbackH) = GetLogicalScreenSize();
        int origW = screenSizeCache.X > 0 ? screenSizeCache.X : fallbackW;
        int origH = screenSizeCache.Y > 0 ? screenSizeCache.Y : fallbackH;
        float wanted = ReadWantedUiScale();
        float target = NativeUiScaleMath.ResolveTargetUiScale(
            isGameMenu: true,
            Main.SettingDontScaleMainMenuUp,
            wanted,
            origW,
            origH);
        ClearActiveFitIfStateChanged(Main.MenuUI?.CurrentState);
        if (_activeFitUiScale.HasValue && target > _activeFitUiScale.Value)
            target = _activeFitUiScale.Value;

        if (MathF.Abs(Main.UIScale - target) > 0.002f)
        {
            PlayerInput.SetZoom_Unscaled();
            ApplyUiScaleFields(target);
            PlayerInput.SetZoom_UI();
            screenSizeCacheAfterScaling = Main.ScreenSize;
            _lastEffectiveUiScale = target;
            if (Main.MenuUI?.CurrentState != null)
                RecalculateWithUiZoom(Main.MenuUI);
        }
    }

    private static void OnBooleanElementDrawSelfIl(ILContext il)
    {
        var cursor = new ILCursor(il);
        // BooleanElement.DrawSelf hardcodes right - 60f for "On"/"Off", colliding with the toggle icon in longer strings like "Desligado".
        if (cursor.TryGotoNext(MoveType.Before, i => i.MatchLdcR4(60f)))
        {
            cursor.Remove();
            cursor.Emit(OpCodes.Ldarg_0);
            cursor.EmitDelegate<Func<object, float>>(ComputeBooleanLabelRightOffset);
        }
    }

    private static float ComputeBooleanLabelRightOffset(object element)
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return 60f;

        bool on = element.GetType().GetProperty("Value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(element) is true;
        string text = on ? Lang.menu[126].Value : Lang.menu[124].Value;
        float textW = FontAssets.ItemStack.Value.MeasureString(text).X * 0.8f;
        return MathF.Max(60f, textW + 40f);
    }

    private static float ScaleMainMenuLogo(float rawLogoScale) =>
        NativeUiScaleMath.ScaleMainMenuLogo(rawLogoScale, !Main.dedServ && TouchEngineSystem.IsTouchActive);

    private static void OnDrawMenuIl(ILContext il)
    {
        var cursor = new ILCursor(il);
        if (!cursor.TryGotoNext(MoveType.Before, i =>
                i.OpCode == OpCodes.Call &&
                i.Operand is MethodReference mr &&
                mr.DeclaringType.Name == "MenuLoader" &&
                mr.Name == "UpdateAndDrawModMenu"))
        {
            return;
        }

        FieldReference? logoField = null;
        int logoLocal = -1;
        Instruction? prev = cursor.Prev;
        while (prev != null && prev.OpCode == OpCodes.Nop)
            prev = prev.Previous;

        if (prev != null)
        {
            if (prev.MatchLdloc(out int idx))
                logoLocal = idx;
            else if ((prev.OpCode == OpCodes.Ldfld || prev.OpCode == OpCodes.Ldsfld) && prev.Operand is FieldReference fr)
                logoField = fr;
        }

        cursor.EmitDelegate<Func<float, float>>(ScaleMainMenuLogo);
        cursor.Index++;

        if (logoLocal < 0 && logoField == null)
            return;

        var targets = new List<Instruction>(6);
        Instruction? scan = cursor.Next;
        int scanned = 0;
        while (scan != null && scanned < 300 && targets.Count < 6)
        {
            scanned++;
            bool matchesLoad = (logoLocal >= 0 && scan.MatchLdloc(out int curIdx) && curIdx == logoLocal) ||
                               (logoField != null &&
                                (scan.OpCode == OpCodes.Ldfld || scan.OpCode == OpCodes.Ldsfld) &&
                                scan.Operand is FieldReference curFr &&
                                curFr.FullName == logoField.FullName);

            if (matchesLoad)
            {
                Instruction? ahead = scan.Next;
                for (int step = 0; step < 4 && ahead != null; step++, ahead = ahead.Next)
                {
                    if (ahead.OpCode == OpCodes.Callvirt &&
                        ahead.Operand is MethodReference callMr &&
                        callMr.DeclaringType.Name == "SpriteBatch" &&
                        callMr.Name == "Draw")
                    {
                        targets.Add(scan);
                        break;
                    }
                }
            }

            scan = scan.Next;
        }

        for (int i = 0; i < targets.Count; i++)
        {
            cursor.Goto(targets[i], MoveType.After);
            cursor.EmitDelegate<Func<float, float>>(ScaleMainMenuLogo);
        }
    }

    private static MainMenuFooterLayout ComputeCurrentMainMenuFooterLayout(float themeRawW, float themeRawH)
    {
        float sw = MathF.Max(1f, Main.screenWidth);
        float sh = MathF.Max(1f, Main.screenHeight);
        if (FontAssets.MouseText?.Value is not { } font)
            return MainMenuFooterLayoutMath.Compute(sw, sh, 0f, themeRawW, themeRawH, 260f, 24f, 260f, 24f);

        string supportMsg = Language.GetTextValue("tModLoader.PatreonSupport");
        float leftW = 10f + font.MeasureString(ModLoader.versionedName ?? string.Empty).X;
        leftW = MathF.Max(leftW, font.MeasureString(supportMsg).X + 10f + font.MeasureString("patreon.com/tModLoader").X);
        leftW = MathF.Max(leftW, 18f + 30f * 6f);

        string switchText = Language.GetTextValue("tModLoader.SwitchVersionInfoButton");
        Vector2 switchSize = font.MeasureString(switchText);

        string rawNews = MainNewsTextField?.GetValue(null) as string ?? "December 2026 Stable Update";
        string newsText = Language.GetTextValue("tModLoader.LatestNews", rawNews);
        Vector2 newsSize = ChatManager.GetStringSize(font, newsText, Vector2.One);

        return MainMenuFooterLayoutMath.Compute(
            sw,
            sh,
            leftW,
            themeRawW,
            themeRawH,
            switchSize.X,
            switchSize.Y,
            newsSize.X,
            newsSize.Y);
    }

    private static void OnMenuLoaderDrawIl(ILContext il)
    {
        var cursor = new ILCursor(il);
        if (!cursor.TryGotoNext(MoveType.After, i =>
                i.OpCode == OpCodes.Call &&
                i.Operand is MethodReference mr &&
                mr.DeclaringType.Name == "ChatManager" &&
                mr.Name == "GetStringSize"))
        {
            return;
        }

        if (cursor.TryGotoNext(MoveType.After, i => i.MatchNewobj<Rectangle>()))
            cursor.EmitDelegate<Func<Rectangle, Rectangle>>(AdjustMenuSwapRect);

        if (cursor.TryGotoNext(MoveType.Before, i =>
                i.OpCode == OpCodes.Call &&
                i.Operand is MethodReference mr &&
                mr.DeclaringType.Name == "ChatManager" &&
                mr.Name == "DrawColorCodedStringWithShadow" &&
                mr.Parameters.Count == 10))
        {
            cursor.Remove();
            cursor.EmitDelegate<Func<SpriteBatch, DynamicSpriteFont, string, Vector2, Color, float, Vector2, Vector2, float, float, Vector2>>(DrawFittedMenuSwapText);
        }
    }

    private static Rectangle AdjustMenuSwapRect(Rectangle raw)
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive || raw.Width <= 0 || raw.Height <= 0)
        {
            _lastMenuSwapScale = 1f;
            _lastMenuSwapMaxWidth = float.PositiveInfinity;
            return raw;
        }

        MainMenuFooterLayout layout = ComputeCurrentMainMenuFooterLayout(raw.Width, raw.Height);
        _lastMenuSwapScale = layout.ThemeScale;
        _lastMenuSwapMaxWidth = layout.ThemeMaxWidth;
        return new Rectangle(
            (int)MathF.Round(layout.ThemeRect.X),
            (int)MathF.Round(layout.ThemeRect.Y),
            Math.Max(1, (int)MathF.Round(layout.ThemeRect.Width)),
            Math.Max(1, (int)MathF.Round(layout.ThemeRect.Height)));
    }

    private static Vector2 DrawFittedMenuSwapText(
        SpriteBatch sb,
        DynamicSpriteFont font,
        string text,
        Vector2 position,
        Color baseColor,
        float rotation,
        Vector2 origin,
        Vector2 baseScale,
        float maxWidth,
        float spread)
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return ChatManager.DrawColorCodedStringWithShadow(sb, font, text, position, baseColor, rotation, origin, baseScale, maxWidth, spread);

        Vector2 scaled = baseScale * _lastMenuSwapScale;
        string display = text;
        float drawMaxW = maxWidth;
        if (float.IsFinite(_lastMenuSwapMaxWidth) && _lastMenuSwapMaxWidth > 20f)
        {
            if (text.IndexOf('[') < 0)
            {
                if (ChatManager.GetStringSize(font, display, scaled).X > _lastMenuSwapMaxWidth)
                {
                    while (display.Length > 4 && ChatManager.GetStringSize(font, display + "…", scaled).X > _lastMenuSwapMaxWidth)
                        display = display.Substring(0, display.Length - 1);
                    display += "…";
                }
            }
            else
            {
                drawMaxW = _lastMenuSwapMaxWidth;
            }
        }

        return ChatManager.DrawColorCodedStringWithShadow(sb, font, display, position, baseColor, rotation, origin, scaled, drawMaxW, spread);
    }

    private static void OnDrawVersionNumberIl(ILContext il)
    {
        var cursor = new ILCursor(il);
        while (cursor.TryGotoNext(MoveType.Before, i => i.MatchLdcR4(1.2f)))
        {
            cursor.Remove();
            cursor.EmitDelegate<Func<float>>(ComputeSwitchVersionScale);
        }
    }

    private static float ComputeSwitchVersionScale()
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return 1.2f;

        return ComputeCurrentMainMenuFooterLayout(260f, 24f).SwitchVersionScale;
    }

    private static void OnHandleNewsIl(ILContext il)
    {
        var cursor = new ILCursor(il);
        while (cursor.TryGotoNext(MoveType.Before, i => i.MatchLdcR4(1.2f)))
        {
            cursor.Remove();
            cursor.EmitDelegate<Func<float>>(ComputeNewsScale);
        }

        cursor.Index = 0;
        while (cursor.TryGotoNext(MoveType.Before, i => i.MatchLdcR4(38f)))
        {
            cursor.Remove();
            cursor.EmitDelegate<Func<float>>(ComputeNewsBottomOffset);
        }
    }

    private static float ComputeNewsScale()
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return 1.2f;

        return ComputeCurrentMainMenuFooterLayout(260f, 24f).NewsScale;
    }

    private static float ComputeNewsBottomOffset()
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return 38f;

        return ComputeCurrentMainMenuFooterLayout(260f, 24f).NewsBottomOffset;
    }

    private static void FitOverflowingTextPanels(
        UIElement root,
        ref List<(UIElement Panel, FieldInfo ScaleField, FieldInfo SizeField, float OrigScale, Vector2 OrigSize)>? fitted)
    {
        FieldInfo? scaleField = null;
        FieldInfo? sizeField = null;
        if (root is UITextPanel<string>)
        {
            scaleField = UiTextPanelStringScaleField;
            sizeField = UiTextPanelStringSizeField;
        }
        else if (root is UITextPanel<LocalizedText>)
        {
            scaleField = UiTextPanelLocalizedScaleField;
            sizeField = UiTextPanelLocalizedSizeField;
        }

        if (scaleField != null && sizeField != null)
        {
            CalculatedStyle inner = root.GetInnerDimensions();
            if (inner.Width > 8f &&
                scaleField.GetValue(root) is float origScale &&
                sizeField.GetValue(root) is Vector2 origSize &&
                origSize.X > inner.Width)
            {
                float ratio = MathF.Max(0.45f, (inner.Width - 2f) / origSize.X);
                fitted ??= new List<(UIElement, FieldInfo, FieldInfo, float, Vector2)>();
                fitted.Add((root, scaleField, sizeField, origScale, origSize));
                scaleField.SetValue(root, origScale * ratio);
                sizeField.SetValue(root, origSize * ratio);
            }
        }

        foreach (UIElement child in root.Children)
            FitOverflowingTextPanels(child, ref fitted);
    }

    private static void OnConfigElementDrawSelfIl(ILContext il)
    {
        var cursor = new ILCursor(il);
        if (!cursor.TryGotoNext(MoveType.Before, i =>
                i.OpCode == OpCodes.Call &&
                i.Operand is MethodReference mr &&
                mr.DeclaringType.Name == "ChatManager" &&
                mr.Name == "DrawColorCodedStringWithShadow" &&
                mr.Parameters.Count == 10))
        {
            return;
        }

        cursor.Remove();
        cursor.Emit(OpCodes.Ldarg_0);
        cursor.EmitDelegate<Func<SpriteBatch, DynamicSpriteFont, string, Vector2, Color, float, Vector2, Vector2, float, float, object, Vector2>>(DrawFittedConfigLabel);
    }

    private static Vector2 DrawFittedConfigLabel(
        SpriteBatch sb,
        DynamicSpriteFont font,
        string text,
        Vector2 pos,
        Color color,
        float rotation,
        Vector2 origin,
        Vector2 baseScale,
        float maxWidth,
        float spread,
        object element)
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return ChatManager.DrawColorCodedStringWithShadow(sb, font, text, pos, color, rotation, origin, baseScale, maxWidth, spread);

        float reserve = 0f;
        if (BooleanElementType?.IsInstanceOfType(element) == true)
        {
            reserve = ComputeBooleanLabelRightOffset(element) + 12f;
        }
        else if (RangeElementType?.IsInstanceOfType(element) == true)
        {
            reserve = MathF.Min(maxWidth * 0.45f, 196f);
        }
        else if (element is UIElement uiEl)
        {
            CalculatedStyle elDim = uiEl.GetDimensions();
            foreach (UIElement child in uiEl.Children)
            {
                CalculatedStyle childDim = child.GetDimensions();
                if (childDim.Width > 0f && childDim.X - elDim.X >= elDim.Width * 0.35f)
                    reserve = MathF.Max(reserve, elDim.X + elDim.Width - childDim.X + 8f);
            }
        }

        float availW = MathF.Max(60f, maxWidth - reserve - 16f);
        Vector2 measured = ChatManager.GetStringSize(font, text, baseScale);
        if (measured.X > availW)
        {
            float nextScale = Math.Clamp(baseScale.X * (availW / MathF.Max(1f, measured.X)), 0.55f, baseScale.X);
            baseScale = new Vector2(nextScale, nextScale);
        }

        return ChatManager.DrawColorCodedStringWithShadow(sb, font, text, pos, color, rotation, origin, baseScale, availW, spread);
    }

    private static void OnDrawInterfaceMapOrMinimap(On_Main.orig_DrawInterface_16_MapOrMinimap orig, Main self)
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
        {
            orig(self);
            return;
        }

        if (!Main.mapFullscreen &&
            Main.mapStyle == 1 &&
            !TouchControlsEditorSystem.ActiveProfileForHud.Minimap.Enabled)
        {
            MainMhField?.SetValue(null, 0);
            PlayerInput.SetZoom_UI();
            return;
        }

        orig(self);
    }

    private static void OnDrawMap(On_Main.orig_DrawMap orig, Main self, GameTime gameTime)
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
        {
            orig(self, gameTime);
            return;
        }

        if (Main.mapFullscreen || Main.mapStyle != 1)
        {
            orig(self, gameTime);
            return;
        }

        VanillaUiElementOverride mm = TouchControlsEditorSystem.ActiveProfileForHud.Minimap;
        if (!mm.Enabled)
            return;

        float savedMapScale = Main.MapScale;
        Main.MapScale = Math.Clamp(mm.Scale, VanillaUiLayoutMath.MinVanillaScale, VanillaUiLayoutMath.MaxVanillaScale);
        try
        {
            orig(self, gameTime);
        }
        finally
        {
            Main.MapScale = savedMapScale;
        }
    }

    private static void OnUpdateMinimapAnchors(On_Main.orig_UpdateMinimapAnchors orig)
    {
        orig();

        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
            return;

        if (Main.mapFullscreen || Main.mapStyle != 1)
            return;

        VanillaUiElementOverride mm = TouchControlsEditorSystem.ActiveProfileForHud.Minimap;
        if (!mm.UseCustomPosition)
            return;

        var (origW, origH) = GetLogicalScreenSize();
        float uiScale = MathF.Max(0.5f, Main.UIScale);
        RectF target = VanillaUiLayoutMath.ComputeMinimapRect(mm, TouchEngineSystem.CurrentSafeArea, uiScale, origW, origH);
        int leftOffset = (int)MathF.Round((origW - target.X) / uiScale);
        int bottomOffset = (int)MathF.Round(target.Y / uiScale);
        MinimapLeftOffsetField?.SetValue(null, leftOffset);
        MinimapBottomOffsetField?.SetValue(null, bottomOffset);
    }

    private static void OnDrawInterfaceInfoAccs(On_Main.orig_DrawInterface_28_InfoAccs orig, Main self)
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
        {
            orig(self);
            return;
        }

        if (Main.playerInventory)
        {
            orig(self);
            return;
        }

        LayoutProfile profile = TouchControlsEditorSystem.ActiveProfileForHud;
        VanillaUiElementOverride info = profile.InfoAccs;
        if (!info.Enabled)
            return;

        float infoScale = Math.Clamp(info.Scale, VanillaUiLayoutMath.MinVanillaScale, VanillaUiLayoutMath.MaxVanillaScale);
        if (!info.UseCustomPosition && MathF.Abs(infoScale - 1.0f) <= 0.005f)
        {
            orig(self);
            return;
        }

        var (origW, origH) = GetLogicalScreenSize();
        float uiScale = MathF.Max(0.5f, Main.UIScale);
        bool minimapOn = Main.mapStyle == 1 && Main.mapEnabled;
        RectF target = VanillaUiLayoutMath.ComputeInfoAccsRect(
            info,
            TouchEngineSystem.CurrentSafeArea,
            uiScale,
            origW,
            origH,
            minimapOn && profile.Minimap.Enabled);

        float vanillaAnchorUiX = Main.screenWidth - 280f;
        float vanillaAnchorUiY = (minimapOn ? 229f : -32f) + 122f;
        Matrix transform =
            Matrix.CreateTranslation(-vanillaAnchorUiX, -vanillaAnchorUiY, 0f) *
            Matrix.CreateScale(uiScale * infoScale, uiScale * infoScale, 1f) *
            Matrix.CreateTranslation(target.X, target.Y, 0f);

        int savedMouseX = Main.mouseX;
        int savedMouseY = Main.mouseY;
        if (info.UseCustomPosition)
        {
            Main.mouseX = -10000;
            Main.mouseY = -10000;
        }

        Main.spriteBatch.End();
        Main.spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            Main.SamplerStateForCursor,
            DepthStencilState.None,
            RasterizerState.CullCounterClockwise,
            null,
            transform);
        try
        {
            orig(self);
        }
        finally
        {
            Main.mouseX = savedMouseX;
            Main.mouseY = savedMouseY;
            Main.spriteBatch.End();
            Main.spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                Main.SamplerStateForCursor,
                DepthStencilState.None,
                RasterizerState.CullCounterClockwise,
                null,
                Main.UIScaleMatrix);
        }
    }

    private static void OnPostDraw(GameTime gameTime)
    {
        if (Main.dedServ || !Main.gameMenu || !TouchEngineSystem.IsTouchActive)
            return;

        if (PlayerInput.RealScreenWidth > 0 && PlayerInput.RealScreenHeight > 0)
            PlayerInput.SetZoom_Unscaled();
    }

    private static void OnUserInterfaceDraw(On_UserInterface.orig_Draw orig, UserInterface self, SpriteBatch spriteBatch, GameTime time)
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
        {
            if (!Main.dedServ && _adaptedStateCount > 0 && self.CurrentState != null)
                TryRestoreStateIfAdapted(self);
            orig(self, spriteBatch, time);
            return;
        }

        EnsureStateAdaptedAndSized(self);

        List<(UIElement Panel, FieldInfo ScaleField, FieldInfo SizeField, float OrigScale, Vector2 OrigSize)>? fitted = null;
        if (self.CurrentState != null)
            FitOverflowingTextPanels(self.CurrentState, ref fitted);

        try
        {
            orig(self, spriteBatch, time);
        }
        finally
        {
            if (fitted != null)
            {
                for (int i = 0; i < fitted.Count; i++)
                {
                    var (panel, scaleField, sizeField, origScale, origSize) = fitted[i];
                    scaleField.SetValue(panel, origScale);
                    sizeField.SetValue(panel, origSize);
                }
            }
        }
    }

    private static void ConsumeTouchClickEdgesAfterDraw()
    {
        if (Main.dedServ ||
            TouchEngineSystem.CurrentMode != InputMode.Touch ||
            ModContent.GetInstance<MobileConfig>() is not { Enabled: true })
        {
            return;
        }

        if (Main.mouseLeft)
            Main.mouseLeftRelease = false;
        if (Main.mouseRight)
            Main.mouseRightRelease = false;
    }

    private static void RecalculateWithUiZoom(UserInterface? ui)
    {
        if (ui?.CurrentState == null || PlayerInput.RealScreenWidth <= 0 || PlayerInput.RealScreenHeight <= 0)
            return;

        int savedW = Main.screenWidth;
        int savedH = Main.screenHeight;
        UserInterface? prevActive = UserInterface.ActiveInstance;
        var (origW, origH) = GetLogicalScreenSize();
        float scale = Main.UIScale > 0.01f ? Main.UIScale : 1f;
        int uiW = Math.Max(1, (int)MathF.Round(origW / scale));
        int uiH = Math.Max(1, (int)MathF.Round(origH / scale));
        Main.screenWidth = uiW;
        Main.screenHeight = uiH;
        UserInterface.ActiveInstance = ui;
        try
        {
            ui.Recalculate();
        }
        finally
        {
            UserInterface.ActiveInstance = prevActive;
            Main.screenWidth = savedW;
            Main.screenHeight = savedH;
        }
    }

    private static void EnsureStateAdaptedAndSized(UserInterface self)
    {
        if (self.CurrentState == null)
        {
            if (Main.gameMenu && self == Main.MenuUI || !Main.gameMenu && self == Main.InGameUI)
                ClearActiveFitIfStateChanged(null);
            return;
        }

        UIState state = self.CurrentState;
        bool isActiveUi = (Main.gameMenu && self == Main.MenuUI) || (!Main.gameMenu && self == Main.InGameUI);
        if (isActiveUi)
            ClearActiveFitIfStateChanged(state);

        MobileConfig config = ModContent.GetInstance<MobileConfig>();
        bool shouldAdapt = config.Enabled && TouchEngineSystem.CurrentMode == InputMode.Touch;
        bool layoutChanged = ApplyOrRestoreStateLayout(state, shouldAdapt);

        var (origW, origH) = GetLogicalScreenSize();
        if (origW <= 0 || origH <= 0)
            return;

        float uiScale = MathF.Max(0.5f, Main.UIScale);
        float expectedUiW = origW / uiScale;
        float expectedUiH = origH / uiScale;
        CalculatedStyle curDims = state.GetDimensions();
        bool dimsMismatch = MathF.Abs(curDims.Width - expectedUiW) > 2f || MathF.Abs(curDims.Height - expectedUiH) > 2f;
        LayoutBackup? backup = null;
        bool childCountChanged = false;
        if (_layoutBackups.TryGetValue(state, out backup) && backup.IsAdapted && backup.RootContainer != null)
            childCountChanged = CountChildren(backup.RootContainer) != backup.LastChildCount;

        if (!layoutChanged && !dimsMismatch && !childCountChanged)
            return;

        RecalculateWithUiZoom(self);

        if (!shouldAdapt || backup is not { IsAdapted: true })
            return;

        RectF safe = GetEffectiveSafeArea(origW, origH);

        // 1. Resolve horizontal sibling overlaps inside adapted containers (e.g. Back vs Clear Achievements, search X vs placeholder).
        if (backup.RootContainer != null)
        {
            if (ResolveSiblingOverlaps(backup.RootContainer, backup))
                RecalculateWithUiZoom(self);
        }

        // 2. Measure recursive content bounds and proportionally auto-fit UIScale if the UI overflows the safe viewport.
        if (isActiveUi && backup.RootContainer is { } fitRoot)
        {
            if (TryMeasureRecursiveBounds(fitRoot, out float mLeft, out float mTop, out float mRight, out float mBottom))
            {
                float contentW = mRight - mLeft;
                float contentH = mBottom - mTop;
                float maxScale = NativeUiScaleMath.ResolveTargetUiScale(
                    Main.gameMenu,
                    Main.SettingDontScaleMainMenuUp,
                    ReadWantedUiScale(),
                    origW,
                    origH);
                float fitScale = UiViewportFitMath.ComputeFitScale(
                    contentW,
                    contentH,
                    safe.Width,
                    safe.Height,
                    uiScale,
                    NativeUiScaleMath.MinUiScale,
                    maxScale,
                    fillRatioW: 0.94f,
                    fillRatioH: 0.90f);

                if (fitScale < uiScale - 0.01f)
                {
                    _activeFitState = new WeakReference<UIState>(state);
                    _activeFitUiScale = fitScale;
                    _lastEffectiveUiScale = fitScale;
                    ApplyUiScaleFields(fitScale);
                    uiScale = fitScale;
                    expectedUiH = origH / uiScale;
                    backup.LastUiScale = uiScale;
                    RecalculateWithUiZoom(self);
                }
            }
        }

        // 3. Re-center modal vertically on the safe area using full recursive visual bounds (logo stays behind modal).
        if (backup.RootContainer is { } container)
        {
            if (TryMeasureRecursiveBounds(container, out _, out float visTop, out _, out float visBottom))
            {
                float safeTopUi = MathF.Max(0f, safe.Y / uiScale);
                float safeBottomUi = MathF.Max(0f, (origH - safe.Bottom) / uiScale);
                float newTopPx = NativeUiPanelLayoutPolicy.ComputeVisualCenterTopOffset(
                    container.Top.Pixels,
                    visTop,
                    visBottom,
                    expectedUiH,
                    safeTopUi,
                    safeBottomUi);
                if (MathF.Abs(newTopPx - container.Top.Pixels) > 0.75f)
                {
                    container.Top.Set(newTopPx, 0f);
                    RecalculateWithUiZoom(self);
                }
            }

            backup.LastChildCount = CountChildren(container);
        }
        else if (isActiveUi)
        {
            // 4. Non-modal floating UIs: clamp direct children inside the safe viewport without resizing their anchor role.
            float safeLeftUi = MathF.Max(0f, safe.X / uiScale);
            float safeRightUi = MathF.Min(expectedUiW, safe.Right / uiScale);
            float safeTopUi = MathF.Max(0f, safe.Y / uiScale);
            float safeBottomUi = MathF.Min(expectedUiH, safe.Bottom / uiScale);
            bool clampedAny = false;
            foreach (UIElement child in state.Children)
            {
                CalculatedStyle cd = child.GetOuterDimensions();
                if (cd.Width <= 1f || cd.Height <= 1f)
                    continue;
                if (cd.Width >= expectedUiW * 0.95f && cd.Height >= expectedUiH * 0.95f)
                    continue;

                float dx = 0f;
                float dy = 0f;
                if (cd.X < safeLeftUi) dx = safeLeftUi - cd.X;
                else if (cd.X + cd.Width > safeRightUi) dx = safeRightUi - (cd.X + cd.Width);
                if (cd.Y < safeTopUi) dy = safeTopUi - cd.Y;
                else if (cd.Y + cd.Height > safeBottomUi) dy = safeBottomUi - (cd.Y + cd.Height);

                if (MathF.Abs(dx) > 1f || MathF.Abs(dy) > 1f)
                {
                    RecordFloatingBackup(backup, child);
                    child.Left.Set(child.Left.Pixels + dx, child.Left.Percent);
                    child.Top.Set(child.Top.Pixels + dy, child.Top.Percent);
                    clampedAny = true;
                }
            }

            if (clampedAny)
                RecalculateWithUiZoom(self);
        }
    }

    private static void ClearActiveFitIfStateChanged(UIState? currentState)
    {
        if (_activeFitState == null)
            return;

        if (currentState == null || !_activeFitState.TryGetTarget(out UIState? fitState) || !ReferenceEquals(fitState, currentState))
        {
            _activeFitState = null;
            _activeFitUiScale = null;
        }
    }

    private static bool TryMeasureRecursiveBounds(
        UIElement root,
        out float minLeft,
        out float minTop,
        out float maxRight,
        out float maxBottom)
    {
        float localMinL = float.MaxValue;
        float localMinT = float.MaxValue;
        float localMaxR = float.MinValue;
        float localMaxB = float.MinValue;
        bool hasBounds = false;

        void Visit(UIElement el, bool isRoot)
        {
            CalculatedStyle d = el.GetOuterDimensions();
            if (d.Width > 0.5f && d.Height > 0.5f)
            {
                if (!isRoot || el is UIPanel)
                {
                    if (d.X < localMinL) localMinL = d.X;
                    if (d.Y < localMinT) localMinT = d.Y;
                    if (d.X + d.Width > localMaxR) localMaxR = d.X + d.Width;
                    if (d.Y + d.Height > localMaxB) localMaxB = d.Y + d.Height;
                    hasBounds = true;
                }
            }

            if (el is UIList || el.OverflowHidden)
                return;

            foreach (UIElement child in el.Children)
                Visit(child, false);
        }

        Visit(root, true);
        minLeft = localMinL;
        minTop = localMinT;
        maxRight = localMaxR;
        maxBottom = localMaxB;
        return hasBounds;
    }

    private static bool ResolveSiblingOverlaps(UIElement root, LayoutBackup backup)
    {
        bool changedAny = false;

        void Visit(UIElement container)
        {
            if (container is UIList)
                return;

            CalculatedStyle parentInner = container.GetInnerDimensions();
            if (parentInner.Width > 40f && parentInner.Height > 16f)
            {
                var candidates = new List<(UIElement El, CalculatedStyle D)>();
                foreach (UIElement child in container.Children)
                {
                    CalculatedStyle cd = child.GetOuterDimensions();
                    if (cd.Width <= 4f || cd.Height <= 4f)
                        continue;
                    if (cd.Width >= parentInner.Width * 0.95f && cd.Height >= parentInner.Height * 0.95f)
                        continue;
                    if (child is UIScrollbar)
                        continue;
                    candidates.Add((child, cd));
                }

                if (candidates.Count >= 1)
                {
                    var visited = new bool[candidates.Count];
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        if (visited[i])
                            continue;

                        var row = new List<int> { i };
                        visited[i] = true;
                        float rowTop = candidates[i].D.Y;
                        float rowBot = rowTop + candidates[i].D.Height;

                        for (int j = i + 1; j < candidates.Count; j++)
                        {
                            if (visited[j])
                                continue;
                            float jTop = candidates[j].D.Y;
                            float jBot = jTop + candidates[j].D.Height;
                            float overlapY = MathF.Min(rowBot, jBot) - MathF.Max(rowTop, jTop);
                            float minH = MathF.Min(rowBot - rowTop, jBot - jTop);
                            if (minH > 0f && overlapY >= minH * 0.5f)
                            {
                                row.Add(j);
                                visited[j] = true;
                            }
                        }

                        var slots = new HorizontalSlot[row.Count];
                        for (int k = 0; k < row.Count; k++)
                        {
                            CalculatedStyle d = candidates[row[k]].D;
                            slots[k] = new HorizontalSlot(d.X - parentInner.X, d.Width);
                        }

                        HorizontalRowResolution res = UiSiblingOverlapMath.ResolveHorizontalRow(slots, parentInner.Width, gapPx: 6f);
                        if (!res.Changed)
                            continue;

                        for (int k = 0; k < row.Count; k++)
                        {
                            UIElement el = candidates[row[k]].El;
                            RecordSiblingBackup(backup, el);
                            el.HAlign = 0f;
                            el.MinWidth.Set(0f, 0f);
                            el.MaxWidth.Set(res.Slots[k].Width, 0f);
                            el.Left.Set(res.Slots[k].Left, 0f);
                            el.Width.Set(res.Slots[k].Width, 0f);
                            changedAny = true;
                        }
                    }
                }
            }

            foreach (UIElement child in container.Children)
                Visit(child);
        }

        Visit(root);
        return changedAny;
    }

    private static void RecordSiblingBackup(LayoutBackup backup, UIElement el)
    {
        for (int i = 0; i < backup.AdjustedSiblings.Count; i++)
        {
            if (ReferenceEquals(backup.AdjustedSiblings[i].El, el))
                return;
        }
        backup.AdjustedSiblings.Add((el, el.Left, el.Width, el.MinWidth, el.MaxWidth, el.HAlign));
    }

    private static void RecordFloatingBackup(LayoutBackup backup, UIElement el)
    {
        for (int i = 0; i < backup.ClampedFloating.Count; i++)
        {
            if (ReferenceEquals(backup.ClampedFloating[i].El, el))
                return;
        }
        backup.ClampedFloating.Add((el, el.Left, el.Top));
    }

    private static void OnUserInterfaceUpdate(On_UserInterface.orig_Update orig, UserInterface self, GameTime time)
    {
        if (Main.dedServ || !TouchEngineSystem.IsTouchActive)
        {
            if (!Main.dedServ && _adaptedStateCount > 0 && self.CurrentState != null)
                TryRestoreStateIfAdapted(self);
            orig(self, time);
            return;
        }

        EnsureStateAdaptedAndSized(self);

        bool isActiveUi = (Main.gameMenu && self == Main.MenuUI) || (!Main.gameMenu && self == Main.InGameUI);
        if (isActiveUi &&
            self.CurrentState != null &&
            UniversalModUiSystem.ConsumePendingUiScroll(out float scrollDeltaUiPx, out Vector2 scrollPosUi))
        {
            UIScrollbar? targetBar = FindBestScrollbar(self.CurrentState, scrollPosUi);
            float beforePos = targetBar?.ViewPosition ?? 0f;
            PlayerInput.ScrollWheelDeltaForUI += (int)MathF.Round(scrollDeltaUiPx);
            orig(self, time);
            if (targetBar != null && MathF.Abs(targetBar.ViewPosition - beforePos) < 0.01f)
                targetBar.ViewPosition -= scrollDeltaUiPx;
            return;
        }

        orig(self, time);
    }

    private static bool ApplyOrRestoreStateLayout(UIState state, bool shouldAdapt)
    {
        if (!_layoutBackups.TryGetValue(state, out LayoutBackup? backup))
        {
            if (!shouldAdapt)
                return false;

            backup = CaptureAndAdapt(state);
            if (backup != null)
            {
                _layoutBackups.Add(state, backup);
                _adaptedStateCount++;
                return true;
            }
            return false;
        }

        if (shouldAdapt && !backup.IsAdapted)
        {
            ApplyBackupSpec(state, backup);
            backup.IsAdapted = true;
            _adaptedStateCount++;
            return true;
        }
        else if (shouldAdapt && backup.IsAdapted)
        {
            var (origW, origH) = GetLogicalScreenSize();
            float uiScale = Main.UIScale > 0.01f ? Main.UIScale : 1f;
            RectF safe = GetEffectiveSafeArea(origW, origH);
            if (origW != backup.LastOrigW ||
                origH != backup.LastOrigH ||
                MathF.Abs(uiScale - backup.LastUiScale) > 0.005f ||
                safe != backup.LastSafeArea)
            {
                ApplyBackupSpec(state, backup);
                return true;
            }
        }
        else if (!shouldAdapt && backup.IsAdapted)
        {
            RestoreBackup(backup);
            backup.IsAdapted = false;
            if (_adaptedStateCount > 0)
                _adaptedStateCount--;
            return true;
        }

        return false;
    }

    private static LayoutBackup? CaptureAndAdapt(UIState state)
    {
        string typeName = state.GetType().Name;
        bool isKnownState = AlwaysAdaptStateNames.Contains(typeName);
        NativePanelLayoutSpec spec = NativeUiPanelLayoutPolicy.ResolveForState(typeName);

        UIElement? rootContainer = FindRootContainer(state, isKnownState);
        var scrollbars = new List<UIScrollbar>();
        if (spec.WidenScrollbars)
            CollectDescendants(state, scrollbars);

        var bottomButtons = new List<UIElement>();
        if (spec.EnlargeBottomButtons)
        {
            UIElement? messagePanel = UiModConfigType != null && UiModConfigType.IsInstanceOfType(state) ? ModConfigMessageField?.GetValue(state) as UIElement : null;
            CollectBottomButtons(state, bottomButtons, messagePanel);
        }

        var percentTextPanels = new List<UIElement>();
        CollectPercentTextPanels(state, percentTextPanels);

        if (rootContainer == null && scrollbars.Count == 0 && bottomButtons.Count == 0 && percentTextPanels.Count == 0)
            return null;

        var backup = new LayoutBackup { RootContainer = rootContainer };
        if (rootContainer != null)
        {
            backup.OrigWidth = rootContainer.Width;
            backup.OrigMaxWidth = rootContainer.MaxWidth;
            backup.OrigTop = rootContainer.Top;
            backup.OrigHeight = rootContainer.Height;
            backup.OrigMaxHeight = rootContainer.MaxHeight;
            backup.OrigLeft = rootContainer.Left;
            backup.OrigHAlign = rootContainer.HAlign;
            backup.OrigVAlign = rootContainer.VAlign;
            backup.OrigMarginLeft = rootContainer.MarginLeft;
            backup.OrigMarginRight = rootContainer.MarginRight;
            backup.OrigMarginTop = rootContainer.MarginTop;
            backup.OrigMarginBottom = rootContainer.MarginBottom;
        }

        foreach (UIScrollbar bar in scrollbars)
        {
            if (bar.Width.Pixels < 26f)
                backup.Scrollbars.Add((bar, bar.Width));
        }

        foreach (UIElement btn in bottomButtons)
            backup.BottomButtons.Add((btn, btn.Top, btn.Height));

        foreach (UIElement panel in percentTextPanels)
            backup.PercentTextPanels.Add((panel, panel.MinWidth));

        ApplyBackupSpec(state, backup);
        backup.IsAdapted = true;
        return backup;
    }

    private static RectF GetEffectiveSafeArea(int origW, int origH)
    {
        RectF safe = TouchEngineSystem.CurrentSafeArea;
        if (safe.Width <= 1f || safe.Height <= 1f)
            return new RectF(0f, 0f, origW, origH);
        return safe;
    }

    private static void ApplyBackupSpec(UIState state, LayoutBackup backup)
    {
        NativePanelLayoutSpec spec = NativeUiPanelLayoutPolicy.ResolveForState(state.GetType().Name);
        var (origW, origH) = GetLogicalScreenSize();
        float uiScale = Main.UIScale > 0.01f ? Main.UIScale : 1f;
        RectF safe = GetEffectiveSafeArea(origW, origH);
        backup.LastOrigW = origW;
        backup.LastOrigH = origH;
        backup.LastUiScale = uiScale;
        backup.LastSafeArea = safe;

        if (backup.RootContainer is { } container)
        {
            float safeWidthUi = MathF.Max(100f, safe.Width / uiScale);
            float safeHeightUi = MathF.Max(100f, safe.Height / uiScale);

            // Center modal in the safe viewport while preserving its intrinsic proportions (auto-fit handles overflow).
            container.HAlign = 0.5f;
            container.VAlign = 0.5f;
            container.Left.Set(0f, 0f);
            container.Top.Set(0f, 0f);
            container.MarginLeft = 0f;
            container.MarginRight = 0f;
            container.MarginTop = 0f;
            container.MarginBottom = 0f;

            if (backup.OrigWidth.Percent > 0.01f)
                container.Width.Set(backup.OrigWidth.Pixels, MathF.Min(backup.OrigWidth.Percent, 0.94f));
            if (backup.OrigMaxWidth.Pixels > 0f)
                container.MaxWidth.Set(MathF.Min(backup.OrigMaxWidth.Pixels, safeWidthUi * 0.96f), 0f);
            else if (backup.OrigWidth.Percent > 0.01f)
                container.MaxWidth.Set(MathF.Min(spec.MaxWidthPx / 0.85f, safeWidthUi * 0.96f), 0f);

            if (backup.OrigHeight.Percent >= 0.90f)
                container.Height.Set(0f, 0.88f);
            else
                container.Height = backup.OrigHeight;

            if (backup.OrigMaxHeight.Pixels > 0f)
                container.MaxHeight.Set(MathF.Min(backup.OrigMaxHeight.Pixels, safeHeightUi * 0.94f), 0f);

            backup.LastChildCount = -1;
        }

        for (int i = 0; i < backup.PercentTextPanels.Count; i++)
            backup.PercentTextPanels[i].Panel.MinWidth.Set(0f, 0f);

        for (int i = 0; i < backup.Scrollbars.Count; i++)
            backup.Scrollbars[i].Bar.Width.Set(26f, 0f);

        for (int i = 0; i < backup.BottomButtons.Count; i++)
        {
            var (btn, origTop, origHeight) = backup.BottomButtons[i];
            float newH = 38f;
            float delta = newH - origHeight.Pixels;
            btn.Height.Set(newH, 0f);
            if (origTop.Pixels < 0f && delta > 0f)
                btn.Top.Set(origTop.Pixels - delta, origTop.Percent);
        }
    }

    private static void RestoreBackup(LayoutBackup backup)
    {
        if (backup.RootContainer is { } container)
        {
            container.Width = backup.OrigWidth;
            container.MaxWidth = backup.OrigMaxWidth;
            container.Top = backup.OrigTop;
            container.Height = backup.OrigHeight;
            container.MaxHeight = backup.OrigMaxHeight;
            container.Left = backup.OrigLeft;
            container.HAlign = backup.OrigHAlign;
            container.VAlign = backup.OrigVAlign;
            container.MarginLeft = backup.OrigMarginLeft;
            container.MarginRight = backup.OrigMarginRight;
            container.MarginTop = backup.OrigMarginTop;
            container.MarginBottom = backup.OrigMarginBottom;
        }

        for (int i = 0; i < backup.PercentTextPanels.Count; i++)
            backup.PercentTextPanels[i].Panel.MinWidth = backup.PercentTextPanels[i].OrigMinWidth;

        for (int i = 0; i < backup.Scrollbars.Count; i++)
            backup.Scrollbars[i].Bar.Width = backup.Scrollbars[i].OrigWidth;

        for (int i = 0; i < backup.BottomButtons.Count; i++)
        {
            var (btn, origTop, origHeight) = backup.BottomButtons[i];
            btn.Top = origTop;
            btn.Height = origHeight;
        }

        for (int i = 0; i < backup.AdjustedSiblings.Count; i++)
        {
            var (el, origLeft, origWidth, origMinWidth, origMaxWidth, origHAlign) = backup.AdjustedSiblings[i];
            el.Left = origLeft;
            el.Width = origWidth;
            el.MinWidth = origMinWidth;
            el.MaxWidth = origMaxWidth;
            el.HAlign = origHAlign;
        }
        backup.AdjustedSiblings.Clear();

        for (int i = 0; i < backup.ClampedFloating.Count; i++)
        {
            var (el, origLeft, origTop) = backup.ClampedFloating[i];
            el.Left = origLeft;
            el.Top = origTop;
        }
        backup.ClampedFloating.Clear();
    }

    private static UIElement? FindRootContainer(UIState state, bool isKnownState)
    {
        foreach (UIElement child in state.Children)
        {
            if (NativeUiPanelLayoutPolicy.IsCenteredModalCandidate(
                    isKnownState,
                    child.HAlign,
                    child.VAlign,
                    child.MaxWidth.Pixels,
                    child.Width.Pixels,
                    child.Width.Percent,
                    child.Height.Percent))
            {
                return child;
            }
        }

        return null;
    }

    private static void CollectDescendants<T>(UIElement root, List<T> results) where T : UIElement
    {
        foreach (UIElement child in root.Children)
        {
            if (child is T typed)
                results.Add(typed);

            CollectDescendants(child, results);
        }
    }

    private static void CollectBottomButtons(UIElement root, List<UIElement> results, UIElement? exclude)
    {
        foreach (UIElement child in root.Children)
        {
            if (ReferenceEquals(child, exclude))
                continue;

            if (child is UITextPanel<string> &&
                child.Top.Pixels >= -30f &&
                (child.VAlign >= 0.9f || child.Top.Pixels < 0f) &&
                child.Height.Pixels > 15f &&
                child.Height.Pixels < 34f)
            {
                results.Add(child);
            }

            CollectBottomButtons(child, results, exclude);
        }
    }

    private static void CollectPercentTextPanels(UIElement root, List<UIElement> results)
    {
        foreach (UIElement child in root.Children)
        {
            if ((child is UITextPanel<string> || child is UITextPanel<LocalizedText>) && child.Width.Percent > 0.05f)
                results.Add(child);

            CollectPercentTextPanels(child, results);
        }
    }

    private static int CountChildren(UIElement root)
    {
        int count = 0;
        foreach (UIElement child in root.Children)
            count += 1 + CountChildren(child);
        return count;
    }

    private static UIScrollbar? FindBestScrollbar(UIState state, Vector2 scrollPosUi)
    {
        var bars = new List<UIScrollbar>();
        CollectDescendants(state, bars);

        UIScrollbar? firstScrollable = null;
        for (int i = 0; i < bars.Count; i++)
        {
            UIScrollbar bar = bars[i];
            if (!bar.CanScroll)
                continue;

            firstScrollable ??= bar;
            UIElement? parent = bar.Parent;
            if (parent != null && parent.GetDimensions().ToRectangle().Contains((int)scrollPosUi.X, (int)scrollPosUi.Y))
                return bar;
        }

        return firstScrollable;
    }

    private static float ReadWantedUiScale()
    {
        try
        {
            if (UiScaleWantedField?.GetValue(null) is float wanted && float.IsFinite(wanted))
                return wanted;
        }
        catch (Exception)
        {
        }

        return Main.UIScaleWanted;
    }

    private static (int Width, int Height) GetLogicalScreenSize()
    {
        if (PlayerInput.RealScreenWidth > 0 && PlayerInput.RealScreenHeight > 0)
            return (PlayerInput.RealScreenWidth, PlayerInput.RealScreenHeight);
        if (Main.graphics?.GraphicsDevice?.Viewport is { Width: > 0, Height: > 0 } vp)
            return (vp.Width, vp.Height);
        return (Main.screenWidth, Main.screenHeight);
    }

    private static void ApplyUiScaleFields(float scale)
    {
        try
        {
            UiScaleUsedField?.SetValue(null, scale);
            UiScaleMatrixField?.SetValue(null, Matrix.CreateScale(scale, scale, 1f));
        }
        catch (Exception)
        {
        }
    }
}
