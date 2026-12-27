using System;
using tModMobile.Domain.Input;

namespace tModMobile.Domain.Hud;

public readonly record struct MovementStickOutput(
    float MoveX,
    float MoveY,
    bool MoveLeft,
    bool MoveRight,
    bool SwipeUpJump,
    bool SwipeDownDrop,
    int DashPulseDir,
    bool InjectNeutralBreak);

public sealed class MovementStickLogic
{
    public const float DeadzoneFraction = 0.15f;
    public const float SwipeUpThresholdY = -0.60f;
    public const float SwipeDownThresholdY = 0.70f;
    public const float LateralDashThresholdX = 0.55f;
    public const double DoubleTapWindowMs = 300.0;

    private MovementStickMode _mode;
    private PointF _fixedCenter;
    private int _prevLateralSign;
    private int _lastTapDir;
    private double _lastTapReleaseMs;
    private bool _hasLastTapRelease;
    private double _lastActiveMoveMs = double.NaN;
    private int _pendingDashDir;

    public bool IsActive { get; private set; }
    public PointF AnchorCenter { get; private set; }
    public PointF CurrentKnobOffset { get; private set; }

    public void OnDown(PointF screenPos, MovementStickMode mode, PointF fixedCenter)
    {
        if (IsActive)
            return;

        _mode = mode;
        _fixedCenter = fixedCenter;
        AnchorCenter = mode == MovementStickMode.Dynamic ? screenPos : fixedCenter;
        CurrentKnobOffset = default;
        IsActive = true;
        _prevLateralSign = 0;
        _pendingDashDir = 0;
    }

    public MovementStickOutput OnMove(PointF screenPos, float maxRadiusPx, double nowMs)
    {
        if (!IsActive)
            return default;

        if (double.IsFinite(nowMs))
            _lastActiveMoveMs = nowMs;

        float dx = screenPos.X - AnchorCenter.X;
        float dy = screenPos.Y - AnchorCenter.Y;
        StickOutput stick = JoystickKinematics.Evaluate(dx, dy, maxRadiusPx, DeadzoneFraction);

        CurrentKnobOffset = ClampKnobOffset(dx, dy, maxRadiusPx);

        bool swipeUpJump = stick.Y <= SwipeUpThresholdY;
        bool swipeDownDrop = stick.Y >= SwipeDownThresholdY;
        int lateralSign = stick.X >= LateralDashThresholdX
            ? 1
            : (stick.X <= -LateralDashThresholdX ? -1 : 0);

        if (_pendingDashDir != 0)
        {
            int dashDir = _pendingDashDir;
            _pendingDashDir = 0;
            if (lateralSign == dashDir)
            {
                _prevLateralSign = lateralSign;
                return new MovementStickOutput(
                    stick.X,
                    stick.Y,
                    dashDir < 0,
                    dashDir > 0,
                    swipeUpJump,
                    swipeDownDrop,
                    dashDir,
                    false);
            }
        }

        if (lateralSign == 0)
        {
            if (_prevLateralSign != 0 && double.IsFinite(_lastActiveMoveMs))
            {
                _lastTapDir = _prevLateralSign;
                _lastTapReleaseMs = _lastActiveMoveMs;
                _hasLastTapRelease = true;
            }

            _prevLateralSign = 0;
        }
        else if (_prevLateralSign == 0)
        {
            double dt = nowMs - _lastTapReleaseMs;
            if (_hasLastTapRelease &&
                _lastTapDir == lateralSign &&
                double.IsFinite(nowMs) &&
                dt >= 0.0 &&
                dt <= DoubleTapWindowMs)
            {
                _hasLastTapRelease = false;
                _pendingDashDir = lateralSign;
                _prevLateralSign = lateralSign;
                return new MovementStickOutput(
                    0f,
                    stick.Y,
                    false,
                    false,
                    swipeUpJump,
                    swipeDownDrop,
                    0,
                    true);
            }

            _prevLateralSign = lateralSign;
        }
        else if (lateralSign != _prevLateralSign)
        {
            _hasLastTapRelease = false;
            _prevLateralSign = lateralSign;
        }

        return new MovementStickOutput(
            stick.X,
            stick.Y,
            stick.X < 0f,
            stick.X > 0f,
            swipeUpJump,
            swipeDownDrop,
            0,
            false);
    }

    public void OnUp()
    {
        if (_prevLateralSign != 0 && double.IsFinite(_lastActiveMoveMs))
        {
            _lastTapDir = _prevLateralSign;
            _lastTapReleaseMs = _lastActiveMoveMs;
            _hasLastTapRelease = true;
        }

        IsActive = false;
        CurrentKnobOffset = default;
        AnchorCenter = _mode == MovementStickMode.Fixed ? _fixedCenter : default;
        _prevLateralSign = 0;
        _pendingDashDir = 0;
    }

    public void Reset()
    {
        IsActive = false;
        AnchorCenter = default;
        CurrentKnobOffset = default;
        _mode = MovementStickMode.Dynamic;
        _fixedCenter = default;
        _prevLateralSign = 0;
        _lastTapDir = 0;
        _lastTapReleaseMs = 0.0;
        _hasLastTapRelease = false;
        _lastActiveMoveMs = double.NaN;
        _pendingDashDir = 0;
    }

    private static PointF ClampKnobOffset(float dx, float dy, float maxRadiusPx)
    {
        if (!float.IsFinite(dx) || !float.IsFinite(dy) ||
            !float.IsFinite(maxRadiusPx) || maxRadiusPx <= 0.001f)
        {
            return default;
        }

        float len = MathF.Sqrt(dx * dx + dy * dy);
        if (len <= maxRadiusPx)
            return new PointF(dx, dy);

        float scale = maxRadiusPx / len;
        return new PointF(dx * scale, dy * scale);
    }
}
