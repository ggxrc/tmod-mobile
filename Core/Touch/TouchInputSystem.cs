using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.ModLoader;
using tModMobile.Common.Config;

namespace tModMobile.Core.Touch;

/// <summary>
/// Translates pointer/touch input into Terraria-friendly gestures (tap, drag, long-press right-click).
/// Virtual HUD elements call <see cref="ClaimPointer"/> to prevent world clicks underneath them.
/// </summary>
public class TouchInputSystem : ModSystem
{
    public static bool PointerClaimedByHud { get; private set; }
    public static bool IsLongPressActive { get; private set; }
    public static Vector2 PointerPosition => new(Main.mouseX, Main.mouseY);

    private bool _wasDown;
    private double _downTimeMs;
    private Vector2 _downPos;
    private const float DragThresholdPx = 14f;

    public static void ClaimPointer() => PointerClaimedByHud = true;

    public override void PostUpdateInput()
    {
        PointerClaimedByHud = false;

        var config = ModContent.GetInstance<MobileConfig>();
        if (!config.Enabled || Main.dedServ)
        {
            ResetGesture();
            return;
        }

        var mouse = Mouse.GetState();
        bool isDown = mouse.LeftButton == ButtonState.Pressed;
        double nowMs = Main.gameTimeCache.TotalGameTime.TotalMilliseconds;

        if (isDown && !_wasDown)
        {
            _downTimeMs = nowMs;
            _downPos = PointerPosition;
            IsLongPressActive = false;
        }
        else if (isDown && _wasDown)
        {
            float moved = Vector2.Distance(PointerPosition, _downPos);
            if (!IsLongPressActive && moved < DragThresholdPx && nowMs - _downTimeMs >= config.LongPressMs)
            {
                IsLongPressActive = true;
            }
        }
        else if (!isDown)
        {
            ResetGesture();
        }

        _wasDown = isDown;
    }

    private void ResetGesture()
    {
        _wasDown = false;
        IsLongPressActive = false;
    }
}
