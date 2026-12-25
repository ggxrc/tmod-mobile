namespace tModMobile.Domain.Input;

public enum TouchPhase
{
    Down,
    Move,
    Up,
    Cancel
}

public enum TouchLayer
{
    Editor = 0,
    Ui = 1,
    Hud = 2,
    Map = 3,
    World = 4
}

public enum InputMode
{
    MouseKeyboard = 0,
    Touch = 1
}

public readonly record struct PointF(float X, float Y);

public readonly record struct RectF(float X, float Y, float Width, float Height)
{
    public float Right => X + Width;
    public float Bottom => Y + Height;
    public PointF Center => new(X + Width * 0.5f, Y + Height * 0.5f);

    public bool Contains(float x, float y) =>
        x >= X && x < X + Width && y >= Y && y < Y + Height;
}

public readonly record struct RawTouchEvent(
    long FingerId,
    TouchPhase Phase,
    float NormX,
    float NormY,
    float Pressure,
    double TimestampMs);

public readonly record struct RawPointerEvent(
    bool IsSyntheticTouchMouse,
    bool IsButtonDown,
    bool IsKeyDown,
    float ScreenX,
    float ScreenY,
    double TimestampMs);
