using System;
using Terraria;
using Terraria.GameInput;
using tModMobile.Domain.Input;

namespace tModMobile.Core.Input;

public sealed class InputInjector
{
    private bool _isPressed;
    private bool _pendingRelease;
    private bool _quickTapHoldFrame;
    private int _lastX;
    private int _lastY;
    private bool _hasPosition;

    public void NotifyQuickTap(PointF screenPos)
    {
        _lastX = (int)MathF.Round(screenPos.X);
        _lastY = (int)MathF.Round(screenPos.Y);
        _hasPosition = true;
        _quickTapHoldFrame = true;
    }

    public void Update(
        bool hasPrimaryUnclaimed,
        PointF primaryScreenPos,
        bool hasUiBlockingClaim,
        bool suppressWorldClick = false,
        bool aimStickOwnsCursor = false,
        bool suppressRightClick = false,
        bool suppressUnclaimedMouseLeft = false)
    {
        if (hasUiBlockingClaim && !Main.gameMenu && Main.LocalPlayer != null)
            Main.LocalPlayer.mouseInterface = true;

        if (suppressRightClick)
        {
            Main.mouseRight = false;
            Main.mouseRightRelease = true;
            PlayerInput.Triggers.Current.MouseRight = false;
        }

        if (suppressWorldClick)
        {
            _quickTapHoldFrame = false;
            SetMouseLeft(pressed: false, justPressed: false);
            _isPressed = false;
            _pendingRelease = false;
            return;
        }

        if (aimStickOwnsCursor)
        {
            // Keep HudRuntimeBridge's AimAndUse / AimOnly cursor intact, but block stray synthetic MouseLeft in AimOnly.
            if (suppressUnclaimedMouseLeft)
                SetMouseLeft(pressed: false, justPressed: false);

            _quickTapHoldFrame = false;
            _isPressed = false;
            _pendingRelease = false;
            return;
        }

        if (suppressUnclaimedMouseLeft && !hasPrimaryUnclaimed && !_quickTapHoldFrame)
        {
            SetMouseLeft(pressed: false, justPressed: false);
            _isPressed = false;
            _pendingRelease = false;
            return;
        }

        if (_quickTapHoldFrame)
        {
            WriteCursor(_lastX, _lastY);
            SetMouseLeft(pressed: true, justPressed: true);
            _isPressed = true;
            _pendingRelease = false;
            _quickTapHoldFrame = false;
            return;
        }

        if (hasPrimaryUnclaimed)
        {
            bool justPressed = !_isPressed;
            _lastX = (int)MathF.Round(primaryScreenPos.X);
            _lastY = (int)MathF.Round(primaryScreenPos.Y);
            _hasPosition = true;
            WriteCursor(_lastX, _lastY);
            SetMouseLeft(pressed: true, justPressed: justPressed);
            _isPressed = true;
            _pendingRelease = false;
            return;
        }

        if (_isPressed)
        {
            if (_hasPosition)
                WriteCursor(_lastX, _lastY);

            SetMouseLeft(pressed: false, justPressed: false);
            _isPressed = false;
            _pendingRelease = true;
            return;
        }

        if (_pendingRelease)
        {
            SetMouseLeft(pressed: false, justPressed: false);
            _pendingRelease = false;
        }
    }

    public void ReleaseAll()
    {
        if (_isPressed || _pendingRelease || _quickTapHoldFrame)
        {
            SetMouseLeft(pressed: false, justPressed: false);
        }

        _isPressed = false;
        _pendingRelease = false;
        _quickTapHoldFrame = false;
        _hasPosition = false;
    }

    private static void SetMouseLeft(bool pressed, bool justPressed)
    {
        // In Terraria, mouseLeftRelease is true on the leading edge of a press (!oldMouseLeft),
        // so buttons check (Main.mouseLeft && Main.mouseLeftRelease) to fire once per click.
        Main.mouseLeft = pressed;
        Main.mouseLeftRelease = !pressed || justPressed;
        PlayerInput.Triggers.Current.MouseLeft = pressed;
        PlayerInput.Triggers.Old.MouseLeft = pressed && !justPressed;
    }

    private static void WriteCursor(int x, int y)
    {
        Main.mouseX = x;
        Main.mouseY = y;
        PlayerInput.MouseX = x;
        PlayerInput.MouseY = y;
        PlayerInput.CacheMousePositionForZoom();
    }
}
