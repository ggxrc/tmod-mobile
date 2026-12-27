#nullable enable
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.ModLoader.Config.UI;
using Terraria.UI;

namespace tModMobile.Core.Editor;

public sealed class OpenLayoutEditorConfigElement : ConfigElement
{
    private static readonly Color IdleBg = new(29, 37, 68, 240);
    private static readonly Color HoverBg = new(44, 54, 92, 245);
    private static readonly Color IdleBorder = new(110, 128, 165, 220);
    private static readonly Color GoldAccent = new(0xF5, 0xC5, 0x42, 255);

    private UITextPanel<string>? _button;

    public override void OnBind()
    {
        base.OnBind();

        Height.Set(44f, 0f);

        _button = new UITextPanel<string>("Abrir Editor de Layout", 0.82f, large: false)
        {
            Width = StyleDimension.FromPixelsAndPercent(-8f, 1f),
            Height = StyleDimension.FromPixels(36f),
            HAlign = 0.5f,
            VAlign = 0.5f,
            BackgroundColor = IdleBg,
            BorderColor = IdleBorder
        };

        _button.OnMouseOver += (_, _) =>
        {
            if (_button != null)
            {
                _button.BackgroundColor = HoverBg;
                _button.BorderColor = GoldAccent;
            }
        };

        _button.OnMouseOut += (_, _) =>
        {
            if (_button != null)
            {
                _button.BackgroundColor = IdleBg;
                _button.BorderColor = IdleBorder;
            }
        };

        _button.OnLeftClick += OnOpenEditorClicked;
        Append(_button);
    }

    private static void OnOpenEditorClicked(UIMouseEvent evt, UIElement listeningElement)
    {
        if (!Main.gameMenu)
            IngameFancyUI.Close();
        else
            Main.menuMode = 0;

        TouchControlsEditorSystem.OpenEditor();
    }

    protected override void DrawSelf(SpriteBatch spriteBatch)
    {
        // Rendered via the styled child UITextPanel so there is no duplicate ConfigElement label or raw box.
    }
}
