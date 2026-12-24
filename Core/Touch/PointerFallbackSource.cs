using System.Collections.Generic;
using Microsoft.Xna.Framework.Input;
using Terraria;
using tModMobile.Domain.Input;

namespace tModMobile.Core.Touch;

public sealed class PointerFallbackSource
{
    public const long FallbackFingerId = -1L;

    private bool _wasDown;
    private int _lastX;
    private int _lastY;

    public void Poll(List<RawTouchEvent> buffer, double nowMs)
    {
        buffer.Clear();
        MouseState mouse = Mouse.GetState();
        bool isDown = mouse.LeftButton == ButtonState.Pressed;

        float w = Main.screenWidth > 0 ? Main.screenWidth : 1f;
        float h = Main.screenHeight > 0 ? Main.screenHeight : 1f;
        float normX = mouse.X / w;
        float normY = mouse.Y / h;

        if (isDown && !_wasDown)
        {
            buffer.Add(new RawTouchEvent(FallbackFingerId, TouchPhase.Down, normX, normY, 1f, nowMs));
        }
        else if (isDown && (mouse.X != _lastX || mouse.Y != _lastY))
        {
            buffer.Add(new RawTouchEvent(FallbackFingerId, TouchPhase.Move, normX, normY, 1f, nowMs));
        }
        else if (!isDown && _wasDown)
        {
            buffer.Add(new RawTouchEvent(FallbackFingerId, TouchPhase.Up, normX, normY, 0f, nowMs));
        }

        _wasDown = isDown;
        _lastX = mouse.X;
        _lastY = mouse.Y;
    }

    public void Reset()
    {
        _wasDown = false;
        _lastX = 0;
        _lastY = 0;
    }
}
