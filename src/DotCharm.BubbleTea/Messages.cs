using System.Diagnostics;
using DotCharm.Lipgloss;

namespace DotCharm.BubbleTea;

/// <summary>
/// Signals the program to exit cleanly.
/// </summary>
public readonly record struct QuitMsg : IMsg;

/// <summary>
/// Signals that the program was interrupted (e.g. SIGINT / Ctrl+C).
/// </summary>
public readonly record struct InterruptMsg : IMsg;

/// <summary>
/// Signals the program to suspend (SIGTSTP on Unix).
/// </summary>
public readonly record struct SuspendMsg : IMsg;

/// <summary>
/// Sent when the program resumes from suspension (SIGCONT on Unix).
/// </summary>
public readonly record struct ResumeMsg : IMsg;

/// <summary>
/// Reports the terminal window dimensions in cells.
/// </summary>
public readonly record struct WindowSizeMsg(int Width, int Height) : IMsg;

/// <summary>
/// Sent when the terminal window gains focus.
/// </summary>
public readonly record struct FocusMsg : IMsg;

/// <summary>
/// Sent when the terminal window loses focus.
/// </summary>
public readonly record struct BlurMsg : IMsg;

/// <summary>
/// Sent when bracketed paste completes with the pasted text.
/// </summary>
public readonly record struct PasteMsg(string Content) : IMsg
{
    public override string ToString() => Content;
}

/// <summary>
/// Sent when a bracketed paste sequence starts.
/// </summary>
public readonly record struct PasteStartMsg : IMsg;

/// <summary>
/// Sent when a bracketed paste sequence ends.
/// </summary>
public readonly record struct PasteEndMsg : IMsg;

/// <summary>
/// Reports the detected or configured terminal <see cref="DotCharm.Lipgloss.ColorProfile"/>.
/// </summary>
public readonly record struct ColorProfileMsg(ColorProfile Profile) : IMsg;

/// <summary>
/// Reports the terminal's background color (OSC 11) and whether it is dark.
/// </summary>
public readonly record struct BackgroundColorMsg(ITerminalColor Color) : IMsg
{
    public bool IsDark()
    {
        var (r, g, b, _) = Color.ToRgba();
        double luminance = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0;
        return luminance < 0.5;
    }
}

/// <summary>
/// Reports the terminal's foreground color (OSC 10).
/// </summary>
public readonly record struct ForegroundColorMsg(ITerminalColor Color) : IMsg;

/// <summary>
/// Reports the terminal's cursor color (OSC 12).
/// </summary>
public readonly record struct CursorColorMsg(ITerminalColor Color) : IMsg;

/// <summary>
/// Reports clipboard contents read via OSC 52.
/// </summary>
public readonly record struct ClipboardMsg(string Content, ClipboardSelection Selection = ClipboardSelection.System) : IMsg
{
    public override string ToString() => Content;
}

/// <summary>
/// Clipboard selection target for OSC 52 operations.
/// </summary>
public enum ClipboardSelection
{
    System = 'c',
    Primary = 'p',
}

/// <summary>
/// Reports the environment variables visible to the program.
/// </summary>
public sealed record EnvMsg(IReadOnlyDictionary<string, string> Env) : IMsg;

/// <summary>
/// Reports the terminal name/version string (XTVERSION).
/// </summary>
public readonly record struct TerminalVersionMsg(string Name) : IMsg;

/// <summary>
/// Reports which Kitty keyboard enhancement flags the terminal supports.
/// </summary>
public readonly record struct KeyboardEnhancementsMsg(bool SupportsKeyDisambiguation, bool SupportsEventTypes) : IMsg;

/// <summary>
/// Reports a terminal mode setting (DECRPM).
/// </summary>
public readonly record struct ModeReportMsg(int Mode, int Value) : IMsg;

/// <summary>
/// Internal message to clear the screen before the next render.
/// </summary>
internal readonly record struct ClearScreenMsg : IMsg;

/// <summary>
/// Internal message containing concurrent commands to execute.
/// </summary>
internal sealed record BatchMsg(IReadOnlyList<Cmd> Commands) : IMsg;

/// <summary>
/// Internal message containing sequential commands to execute in order.
/// </summary>
internal sealed record SequenceMsg(IReadOnlyList<Cmd> Commands) : IMsg;

/// <summary>
/// Internal message to print lines above the inline TUI view.
/// </summary>
internal sealed record PrintLineMsg(string MessageBody) : IMsg;

/// <summary>
/// Internal message to write a raw ANSI/escape sequence directly to the terminal output.
/// </summary>
internal sealed record RawMsg(string Sequence) : IMsg;

/// <summary>
/// Internal message to request cursor position from the terminal (CPR).
/// </summary>
internal readonly record struct RequestCursorPosMsg : IMsg;

/// <summary>
/// Internal message to request background color (OSC 11).
/// </summary>
internal readonly record struct RequestBackgroundColorMsg : IMsg;

/// <summary>
/// Internal message to request foreground color (OSC 10).
/// </summary>
internal readonly record struct RequestForegroundColorMsg : IMsg;

/// <summary>
/// Internal message to request cursor color (OSC 12).
/// </summary>
internal readonly record struct RequestCursorColorMsg : IMsg;

/// <summary>
/// Internal message to request terminal version (XTVERSION).
/// </summary>
internal readonly record struct RequestTerminalVersionMsg : IMsg;

/// <summary>
/// Internal message to set clipboard via OSC 52.
/// </summary>
internal sealed record SetClipboardMsg(string Content, ClipboardSelection Selection = ClipboardSelection.System) : IMsg;

/// <summary>
/// Internal message to read clipboard via OSC 52.
/// </summary>
internal readonly record struct ReadClipboardMsg(ClipboardSelection Selection = ClipboardSelection.System) : IMsg;

/// <summary>
/// Represents an external command that can be executed while Bubble Tea releases the terminal.
/// </summary>
public interface IExecCommand
{
    void SetStdin(Stream stdin);
    void SetStdout(Stream stdout);
    void SetStderr(Stream stderr);
    void Run();
}

/// <summary>
/// Internal message to execute an external command with terminal control released.
/// </summary>
internal sealed record ExecMsg(IExecCommand Command, Func<Exception?, IMsg?>? Callback) : IMsg;

/// <summary>
/// Wraps a <see cref="ProcessStartInfo"/> as an <see cref="IExecCommand"/> for <see cref="Tea.ExecProcess"/>.
/// </summary>
internal sealed class ProcessExecCommand(ProcessStartInfo startInfo) : IExecCommand
{
    public void SetStdin(Stream stdin) { }
    public void SetStdout(Stream stdout) { }
    public void SetStderr(Stream stderr) { }

    public void Run()
    {
        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Failed to start process '{startInfo.FileName}'.");
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"Process '{startInfo.FileName}' exited with code {process.ExitCode}.");
    }
}
