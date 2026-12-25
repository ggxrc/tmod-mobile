#nullable enable
using System;
using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;
using tModMobile.Common.Config;
using tModMobile.Core.Touch;
using tModMobile.Domain.Input;
using tModMobile.Domain.Screens;
using InputMode = tModMobile.Domain.Input.InputMode;

namespace tModMobile.Core.Screens;

public sealed class MobileMainMenuSystem : ModSystem
{
    public static InertialScrollPhysics ScrollPhysics { get; } = new();
    private static long? _dragFingerId;
    private static float _lastY;
    private static float _lastPos;

    public static void CancelContext()
    {
        _dragFingerId = null;
        ScrollPhysics.SetVelocity(0f);
    }

    public static void ProcessTouchEvent(RawTouchEvent evt, PointF pos)
    {
        if (!Main.gameMenu ||
            !ModContent.GetInstance<MobileConfig>().Enabled ||
            TouchEngineSystem.CurrentMode != InputMode.Touch)
        {
            return;
        }

        if (evt.Phase == TouchPhase.Down)
        {
            _dragFingerId = evt.FingerId;
            _lastY = pos.Y;
        }
        else if (evt.Phase == TouchPhase.Move && _dragFingerId == evt.FingerId)
        {
            float dy = pos.Y - _lastY;
            _lastY = pos.Y;
            ScrollPhysics.SetVelocity(dy * 24f);
        }
        else if ((evt.Phase == TouchPhase.Up || evt.Phase == TouchPhase.Cancel) && _dragFingerId == evt.FingerId)
        {
            _dragFingerId = null;
        }
    }

    public override void PostUpdateInput()
    {
        if (Main.dedServ || !Main.gameMenu)
            return;

        float next = ScrollPhysics.Step(1f / 60f, -10000f, 10000f);
        float delta = next - _lastPos;
        _lastPos = next;
        if (MathF.Abs(delta) > 0.5f)
            PlayerInput.ScrollWheelDeltaForUI += (int)MathF.Round(delta * 2f);
    }
}
