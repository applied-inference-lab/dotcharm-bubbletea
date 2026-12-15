using DotCharm.Lipgloss;

namespace DotCharm.BubbleTea;

/// <summary>
/// Terminal progress bar state (OSC 9;4).
/// </summary>
public enum ProgressBarState
{
    None = 0,
    Default = 1,
    Error = 2,
    Indeterminate = 3,
    Warning = 4,
}

/// <summary>
/// Declarative terminal progress bar specification for <see cref="View.ProgressBar"/>.
/// </summary>
public sealed record ProgressBar(ProgressBarState State, int Value = 0);

/// <summary>
/// Requested Kitty keyboard enhancement flags for <see cref="View.KeyboardEnhancements"/>.
/// </summary>
public readonly record struct KeyboardEnhancements(bool ReportEventTypes = false);

/// <summary>
/// Represents a declarative Bubble Tea v2 terminal view returned by <see cref="IModel.View"/>.
/// </summary>
public sealed class View
{
    public View() { }

    public View(string content)
    {
        Content = content;
    }

    /// <summary>
    /// The rendered screen content (plain or ANSI-styled text).
    /// </summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>
    /// Optional mouse message handler bound to this rendered view.
    /// </summary>
    public Func<IMouseMsg, Cmd?>? OnMouse { get; set; }

    /// <summary>
    /// Optional cursor position, shape, blink, and color. When non-null, the cursor is shown.
    /// </summary>
    public Cursor? Cursor { get; set; }

    /// <summary>
    /// Optional terminal background color (OSC 11). Null resets to terminal default.
    /// </summary>
    public ITerminalColor? BackgroundColor { get; set; }

    /// <summary>
    /// Optional terminal foreground color (OSC 10). Null resets to terminal default.
    /// </summary>
    public ITerminalColor? ForegroundColor { get; set; }

    /// <summary>
    /// Sets the terminal window title (OSC 2).
    /// </summary>
    public string? WindowTitle { get; set; }

    /// <summary>
    /// Optional terminal progress bar (OSC 9;4).
    /// </summary>
    public ProgressBar? ProgressBar { get; set; }

    /// <summary>
    /// Enables the alternate screen buffer (full-window mode).
    /// </summary>
    public bool AltScreen { get; set; }

    /// <summary>
    /// Enables terminal focus/blur reporting (<see cref="FocusMsg"/> / <see cref="BlurMsg"/>).
    /// </summary>
    public bool ReportFocus { get; set; }

    /// <summary>
    /// Disables bracketed paste mode when true.
    /// </summary>
    public bool DisableBracketedPasteMode { get; set; }

    /// <summary>
    /// Sets the terminal mouse tracking mode.
    /// </summary>
    public MouseMode MouseMode { get; set; }

    /// <summary>
    /// Requested Kitty keyboard protocol enhancements.
    /// </summary>
    public KeyboardEnhancements KeyboardEnhancements { get; set; }

    /// <summary>
    /// Sets <see cref="Content"/> to <paramref name="content"/>.
    /// </summary>
    public void SetContent(string content) => Content = content ?? string.Empty;

    public static implicit operator View(string content) => new(content ?? string.Empty);
}
