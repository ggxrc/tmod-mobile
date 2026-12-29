using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SDL2;
using Terraria;
using tModMobile.Domain.Input;

namespace tModMobile.Core.Touch;

public sealed class SdlTouchBridge
{
    private static SDL.SDL_EventFilter? _eventWatch;
    private static readonly ConcurrentQueue<RawTouchEvent> TouchQueue = new();
    private static readonly ConcurrentQueue<RawPointerEvent> PointerQueue = new();
    private static bool _isRegistered;
    private static bool? _lastSuppressed;
    private static string? _prevTouchMouseHint;
    private static string? _prevMouseTouchHint;

    public bool IsAvailable => _isRegistered;

    public void Initialize()
    {
        if (Main.dedServ || _isRegistered)
            return;

        ClearQueues();
        try
        {
            _prevTouchMouseHint = SDL.SDL_GetHint(SDL.SDL_HINT_TOUCH_MOUSE_EVENTS);
            _prevMouseTouchHint = SDL.SDL_GetHint(SDL.SDL_HINT_MOUSE_TOUCH_EVENTS);
            // Prevent RALauncher's SDL_MOUSE_TOUCH_EVENTS=1 from echoing mouse/controller cursor moves as fake touches.
            SDL.SDL_SetHint(SDL.SDL_HINT_MOUSE_TOUCH_EVENTS, "0");
            _eventWatch = OnSdlEvent;
            SDL.SDL_AddEventWatch(_eventWatch, IntPtr.Zero);
            _isRegistered = true;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or TypeLoadException)
        {
            _eventWatch = null;
            _isRegistered = false;
        }
    }

    public void SetTouchMouseSuppression(bool suppress)
    {
        if (!_isRegistered || _lastSuppressed == suppress)
            return;

        try
        {
            SDL.SDL_SetHint(SDL.SDL_HINT_TOUCH_MOUSE_EVENTS, suppress ? "0" : (_prevTouchMouseHint ?? "1"));
            _lastSuppressed = suppress;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or TypeLoadException)
        {
        }
    }

    public CameraCutoutSide DetectCameraCutoutSide()
    {
        try
        {
            SDL.SDL_DisplayOrientation orientation = SDL.SDL_GetDisplayOrientation(0);
            return orientation == SDL.SDL_DisplayOrientation.SDL_ORIENTATION_LANDSCAPE_FLIPPED
                ? CameraCutoutSide.Right
                : CameraCutoutSide.Left;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or TypeLoadException)
        {
            return CameraCutoutSide.Left;
        }
    }

    public void DrainTouchEvents(List<RawTouchEvent> buffer)
    {
        buffer.Clear();
        while (TouchQueue.TryDequeue(out RawTouchEvent evt))
            buffer.Add(evt);
    }

    public void DrainPointerEvents(List<RawPointerEvent> buffer)
    {
        buffer.Clear();
        while (PointerQueue.TryDequeue(out RawPointerEvent evt))
            buffer.Add(evt);
    }

    public void Shutdown()
    {
        if (_isRegistered && _eventWatch != null)
        {
            try
            {
                SDL.SDL_DelEventWatch(_eventWatch, IntPtr.Zero);
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or TypeLoadException)
            {
            }
        }

        try
        {
            SDL.SDL_SetHint(SDL.SDL_HINT_TOUCH_MOUSE_EVENTS, _prevTouchMouseHint ?? "1");
            SDL.SDL_SetHint(SDL.SDL_HINT_MOUSE_TOUCH_EVENTS, _prevMouseTouchHint ?? "1");
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or TypeLoadException)
        {
        }

        _eventWatch = null;
        _isRegistered = false;
        _lastSuppressed = null;
        _prevTouchMouseHint = null;
        _prevMouseTouchHint = null;
        ClearQueues();
    }

    private static int OnSdlEvent(IntPtr userdata, IntPtr sdlevent)
    {
        if (sdlevent == IntPtr.Zero)
            return 0;

        SDL.SDL_Event e = Marshal.PtrToStructure<SDL.SDL_Event>(sdlevent);
        double nowMs = Environment.TickCount64;

        switch (e.type)
        {
            case SDL.SDL_EventType.SDL_FINGERDOWN:
                TouchQueue.Enqueue(new RawTouchEvent(
                    e.tfinger.fingerId,
                    TouchPhase.Down,
                    e.tfinger.x,
                    e.tfinger.y,
                    e.tfinger.pressure,
                    nowMs));
                break;

            case SDL.SDL_EventType.SDL_FINGERMOTION:
                TouchQueue.Enqueue(new RawTouchEvent(
                    e.tfinger.fingerId,
                    TouchPhase.Move,
                    e.tfinger.x,
                    e.tfinger.y,
                    e.tfinger.pressure,
                    nowMs));
                break;

            case SDL.SDL_EventType.SDL_FINGERUP:
                TouchQueue.Enqueue(new RawTouchEvent(
                    e.tfinger.fingerId,
                    TouchPhase.Up,
                    e.tfinger.x,
                    e.tfinger.y,
                    e.tfinger.pressure,
                    nowMs));
                break;

            case SDL.SDL_EventType.SDL_MOUSEBUTTONDOWN:
                PointerQueue.Enqueue(new RawPointerEvent(
                    e.button.which == SDL.SDL_TOUCH_MOUSEID,
                    true,
                    false,
                    e.button.x,
                    e.button.y,
                    nowMs));
                break;

            case SDL.SDL_EventType.SDL_MOUSEMOTION:
                PointerQueue.Enqueue(new RawPointerEvent(
                    e.motion.which == SDL.SDL_TOUCH_MOUSEID,
                    false,
                    false,
                    e.motion.x,
                    e.motion.y,
                    nowMs));
                break;

            case SDL.SDL_EventType.SDL_KEYDOWN:
                PointerQueue.Enqueue(new RawPointerEvent(
                    false,
                    false,
                    true,
                    0f,
                    0f,
                    nowMs));
                break;

            case SDL.SDL_EventType.SDL_CONTROLLERBUTTONDOWN:
                PointerQueue.Enqueue(new RawPointerEvent(
                    false,
                    true,
                    false,
                    0f,
                    0f,
                    nowMs));
                break;

            case SDL.SDL_EventType.SDL_CONTROLLERAXISMOTION:
                if (Math.Abs((int)e.caxis.axisValue) > 8000)
                {
                    PointerQueue.Enqueue(new RawPointerEvent(
                        false,
                        true,
                        false,
                        0f,
                        0f,
                        nowMs));
                }
                break;
        }

        return 0;
    }

    private static void ClearQueues()
    {
        while (TouchQueue.TryDequeue(out _)) { }
        while (PointerQueue.TryDequeue(out _)) { }
    }
}
