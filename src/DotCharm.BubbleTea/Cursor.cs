using DotCharm.Lipgloss;

namespace DotCharm.BubbleTea;

/// <summary>
/// Represents a 0-based cell position in the terminal.
/// </summary>
public readonly record struct Position(int X, int Y);

/// <summary>
/// Terminal cursor shape.
/// </summary>
public enum CursorShape
{
    Block = 0,
    Underline = 1,
    Bar = 2,
}

/// <summary>
/// Declarative cursor configuration attached to a <see cref="View"/>.
/// </summary>
public sealed record Cursor(int X = 0, int Y = 0)
{
    public CursorShape Shape { get; init; } = CursorShape.Block;
    public bool Blink { get; init; } = true;
    public ITerminalColor? Color { get; init; }
}

/// <summary>
/// Reported in response to <see cref="Tea.RequestCursorPosition"/>.
/// </summary>
public readonly record struct CursorPositionMsg(int X, int Y) : IMsg;
