#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.GameInput;
using Terraria.ModLoader;
using Terraria.UI;
using tModMobile.Common.Config;
using tModMobile.Core.Touch;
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

    private static readonly HashSet<string> AlwaysAdaptStateNames = new(StringComparer.Ordinal)
    {
        "UICharacterSelect",
        "UIWorldSelect",
        "UIModConfig",
        "UIModConfigList",
        "UICharacterCreation",
        "UIWorldCreation"
    };

    private sealed class LayoutBackup
    {
        public bool IsAdapted;
        public UIElement? RootContainer;
        public StyleDimension OrigWidth;
        public StyleDimension OrigMaxWidth;
        public StyleDimension OrigTop;
        public StyleDimension OrigHeight;
        public StyleDimension OrigLeft;
        public float OrigHAlign;
        public float OrigVAlign;
        public float OrigMarginLeft;
        public float OrigMarginRight;
        public float OrigMarginTop;
        public float OrigMarginBottom;
        public readonly List<(UIScrollbar Bar, StyleDimension OrigWidth)> Scrollbars = new();
        public readonly List<(UIElement Button, StyleDimension OrigTop, StyleDimension OrigHeight)> BottomButtons = new();
    }

    private static ConditionalWeakTable<UIState, LayoutBackup> _layoutBackups = new();
    private static bool _initialized;
    private static bool _pendingRecalculateUi;
    private static float _lastEffectiveUiScale = -1f;

    public override void Load()
    {
        if (Main.dedServ)
            return;

        if (UiScaleSetMethod != null)
            MonoModHooks.Add(UiScaleSetMethod, (Action<Action<float>, float>)OnSetUiScale);

        On_Main.SetDisplayMode += OnSetDisplayMode;
        On_UserInterface.Update += OnUserInterfaceUpdate;
        On_Main.DrawInterface += OnDrawInterface;
        On_Main.DrawMenu += OnDrawMenu;
    }

    public override void Unload()
    {
        if (!Main.dedServ)
        {
            On_Main.SetDisplayMode -= OnSetDisplayMode;
            On_UserInterface.Update -= OnUserInterfaceUpdate;
            On_Main.DrawInterface -= OnDrawInterface;
            On_Main.DrawMenu -= OnDrawMenu;
        }

        _layoutBackups = new ConditionalWeakTable<UIState, LayoutBackup>();
        _initialized = false;
        _pendingRecalculateUi = false;
        _lastEffectiveUiScale = -1f;
    }

    public override void PostUpdateInput()
    {
        if (Main.dedServ)
            return;

        if (!_initialized)
        {
            _initialized = true;
            EnsureDisplayModesPopulated();
            Main.FixUIScale();
        }

        MobileConfig config = ModContent.GetInstance<MobileConfig>();
        if (config.Enabled && !(Main.gameMenu && Main.SettingDontScaleMainMenuUp))
        {
            float wanted = ReadWantedUiScale();
            var (origW, origH) = GetLogicalScreenSize();
            float expected = NativeUiScaleMath.ComputeAllowedUiScale(wanted, origW, origH);
            if (MathF.Abs(Main.UIScale - expected) > 0.01f)
            {
                ApplyUiScaleFields(expected);
                _lastEffectiveUiScale = expected;
                _pendingRecalculateUi = true;
            }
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

        if (Main.dedServ)
            return;

        MobileConfig config = ModContent.GetInstance<MobileConfig>();
        if (!config.Enabled)
            return;

        var (origW, origH) = GetLogicalScreenSize();
        float effective = NativeUiScaleMath.ComputeAllowedUiScale(value, origW, origH);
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

        if (Main.dedServ)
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
        ConsumeTouchClickEdgesAfterDraw();
    }

    private static void OnDrawMenu(On_Main.orig_DrawMenu orig, Main self, GameTime gameTime)
    {
        orig(self, gameTime);
        ConsumeTouchClickEdgesAfterDraw();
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
        if (ui?.CurrentState == null)
            return;

        int savedW = Main.screenWidth;
        int savedH = Main.screenHeight;
        var (origW, origH) = GetLogicalScreenSize();
        float scale = Main.UIScale > 0.01f ? Main.UIScale : 1f;
        int uiW = Math.Max(1, (int)MathF.Round(origW / scale));
        int uiH = Math.Max(1, (int)MathF.Round(origH / scale));
        Main.screenWidth = uiW;
        Main.screenHeight = uiH;
        try
        {
            ui.Recalculate();
        }
        finally
        {
            Main.screenWidth = savedW;
            Main.screenHeight = savedH;
        }
    }

    private static void OnUserInterfaceUpdate(On_UserInterface.orig_Update orig, UserInterface self, GameTime time)
    {
        if (Main.dedServ)
        {
            orig(self, time);
            return;
        }

        MobileConfig config = ModContent.GetInstance<MobileConfig>();
        if (self.CurrentState != null)
        {
            bool shouldAdapt = config.Enabled && TouchEngineSystem.CurrentMode == InputMode.Touch;
            bool layoutChanged = ApplyOrRestoreStateLayout(self.CurrentState, shouldAdapt);

            var (origW, origH) = GetLogicalScreenSize();
            float uiScale = MathF.Max(0.5f, Main.UIScale);
            float expectedUiW = origW / uiScale;
            float expectedUiH = origH / uiScale;
            CalculatedStyle curDims = self.CurrentState.GetDimensions();
            bool dimsMismatch = MathF.Abs(curDims.Width - expectedUiW) > 2f || MathF.Abs(curDims.Height - expectedUiH) > 2f;
            if (layoutChanged || dimsMismatch)
                RecalculateWithUiZoom(self);
        }

        bool isActiveUi = (Main.gameMenu && self == Main.MenuUI) || (!Main.gameMenu && self == Main.InGameUI);
        if (isActiveUi &&
            config.Enabled &&
            TouchEngineSystem.CurrentMode == InputMode.Touch &&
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
                return true;
            }
            return false;
        }

        if (shouldAdapt && !backup.IsAdapted)
        {
            ApplyBackupSpec(state, backup);
            backup.IsAdapted = true;
            return true;
        }
        else if (!shouldAdapt && backup.IsAdapted)
        {
            RestoreBackup(backup);
            backup.IsAdapted = false;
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
            CollectBottomButtons(state, bottomButtons);

        if (rootContainer == null && scrollbars.Count == 0 && bottomButtons.Count == 0)
            return null;

        var backup = new LayoutBackup { RootContainer = rootContainer };
        if (rootContainer != null)
        {
            backup.OrigWidth = rootContainer.Width;
            backup.OrigMaxWidth = rootContainer.MaxWidth;
            backup.OrigTop = rootContainer.Top;
            backup.OrigHeight = rootContainer.Height;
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

        ApplyBackupSpec(state, backup);
        backup.IsAdapted = true;
        return backup;
    }

    private static void ApplyBackupSpec(UIState state, LayoutBackup backup)
    {
        NativePanelLayoutSpec spec = NativeUiPanelLayoutPolicy.ResolveForState(state.GetType().Name);
        if (backup.RootContainer is { } container)
        {
            var (origW, origH) = GetLogicalScreenSize();
            float uiScale = Main.UIScale > 0.01f ? Main.UIScale : 1f;
            RectF safe = TouchEngineSystem.CurrentSafeArea;
            float safeLeftUi = MathF.Max(0f, safe.X / uiScale);
            float safeRightUi = MathF.Max(0f, (origW - safe.Right) / uiScale);
            float safeTopUi = MathF.Max(0f, safe.Y / uiScale);
            float safeBottomUi = MathF.Max(0f, (origH - safe.Bottom) / uiScale);
            float safeWidthUi = MathF.Max(100f, safe.Width / uiScale);

            float maxUsableWidth = MathF.Max(100f, MathF.Min(spec.MaxWidthPx, safeWidthUi - MathF.Max(safeLeftUi, safeRightUi) * 0.25f));
            var (topInset, totalVertInset) = NativeUiPanelLayoutPolicy.ComputeCenteredVerticalInsets(spec.MaxTopPx, safeTopUi, safeBottomUi);

            container.HAlign = 0.5f;
            container.VAlign = 0.5f;
            container.Left.Set(0f, 0f);
            container.Top.Set(0f, 0f);
            container.MarginLeft = 0f;
            container.MarginRight = 0f;
            container.MarginTop = 0f;
            container.MarginBottom = 0f;
            container.Width.Set(0f, spec.WidthPercent);
            container.MaxWidth.Set(maxUsableWidth, 0f);

            if (container.Height.Percent >= 0.90f)
                container.Height.Set(-totalVertInset, 1f);
            else if (container.MaxHeight.Pixels > 0f)
                container.MaxHeight.Set(MathF.Min(container.MaxHeight.Pixels, MathF.Max(120f, (origH / uiScale) - topInset * 2f)), 0f);
        }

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
            container.Left = backup.OrigLeft;
            container.HAlign = backup.OrigHAlign;
            container.VAlign = backup.OrigVAlign;
            container.MarginLeft = backup.OrigMarginLeft;
            container.MarginRight = backup.OrigMarginRight;
            container.MarginTop = backup.OrigMarginTop;
            container.MarginBottom = backup.OrigMarginBottom;
        }

        for (int i = 0; i < backup.Scrollbars.Count; i++)
            backup.Scrollbars[i].Bar.Width = backup.Scrollbars[i].OrigWidth;

        for (int i = 0; i < backup.BottomButtons.Count; i++)
        {
            var (btn, origTop, origHeight) = backup.BottomButtons[i];
            btn.Top = origTop;
            btn.Height = origHeight;
        }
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

    private static void CollectBottomButtons(UIElement root, List<UIElement> results)
    {
        foreach (UIElement child in root.Children)
        {
            if (child is UITextPanel<string> &&
                (child.VAlign >= 0.9f || child.Top.Pixels < 0f) &&
                child.Height.Pixels > 15f &&
                child.Height.Pixels < 34f)
            {
                results.Add(child);
            }

            CollectBottomButtons(child, results);
        }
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
