namespace DotCharm.BubbleTea;

/// <summary>
/// Mouse buttons based on X11/SGR mouse encoding.
/// </summary>
public enum MouseButton
{
    None = 0,
    Left = 1,
    Middle = 2,
    Right = 3,
    WheelUp = 4,
    WheelDown = 5,
    WheelLeft = 6,
    WheelRight = 7,
    Backward = 8,
    Forward = 9,
    Button10 = 10,
    Button11 = 11,
}

/// <summary>
/// Terminal mouse tracking mode configured declaratively on <see cref="View"/>.
/// </summary>
public enum MouseMode
{
    None = 0,
    CellMotion = 1,
    AllMotion = 2,
}

/// <summary>
/// Represents a mouse state with 0-based terminal coordinates, button, and modifiers.
/// </summary>
public readonly record struct Mouse(
    int X,
    int Y,
    MouseButton Button = MouseButton.None,
    KeyMod Mod = KeyMod.None)
{
    public override string ToString()
    {
        var prefix = Mod switch
        {
            KeyMod.None => string.Empty,
            _ => $"{Mod.ToString().ToLowerInvariant().Replace(", ", "+")}+",
        };
        return $"{prefix}{Button.ToString().ToLowerInvariant()} ({X},{Y})";
    }
}

/// <summary>
/// Common interface for all mouse messages.
/// </summary>
public interface IMouseMsg : IMsg
{
    Mouse Mouse();
    string String();
}

/// <summary>
/// Sent when a mouse button is pressed.
/// </summary>
public readonly record struct MouseClickMsg(
    int X,
    int Y,
    MouseButton Button = MouseButton.None,
    KeyMod Mod = KeyMod.None) : IMouseMsg
{
    public Mouse Mouse() => new(X, Y, Button, Mod);
    public string String() => Mouse().ToString();
    public override string ToString() => String();
}

/// <summary>
/// Sent when a mouse button is released.
/// </summary>
public readonly record struct MouseReleaseMsg(
    int X,
    int Y,
    MouseButton Button = MouseButton.None,
    KeyMod Mod = KeyMod.None) : IMouseMsg
{
    public Mouse Mouse() => new(X, Y, Button, Mod);
    public string String() => Mouse().ToString();
    public override string ToString() => String();
}

/// <summary>
/// Sent when the mouse wheel is scrolled.
/// </summary>
public readonly record struct MouseWheelMsg(
    int X,
    int Y,
    MouseButton Button = MouseButton.None,
    KeyMod Mod = KeyMod.None) : IMouseMsg
{
    public Mouse Mouse() => new(X, Y, Button, Mod);
    public string String() => Mouse().ToString();
    public override string ToString() => String();
}

/// <summary>
/// Sent when the mouse moves (with or without a button held depending on <see cref="MouseMode"/>).
/// </summary>
public readonly record struct MouseMotionMsg(
    int X,
    int Y,
    MouseButton Button = MouseButton.None,
    KeyMod Mod = KeyMod.None) : IMouseMsg
{
    public Mouse Mouse() => new(X, Y, Button, Mod);
    public string String() => Mouse().ToString();
    public override string ToString() => String();
}
