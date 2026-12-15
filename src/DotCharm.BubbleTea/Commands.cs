using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace DotCharm.BubbleTea;

/// <summary>
/// Static entry points for creating Bubble Tea programs, views, and commands.
/// </summary>
public static class Tea
{
    /// <summary>
    /// Creates a new <see cref="View"/> with the given content.
    /// </summary>
    public static View NewView(string content) => new(content);

    /// <summary>
    /// Creates a new <see cref="Program"/> with the specified initial model and options.
    /// </summary>
    public static Program NewProgram(IModel initialModel, params ProgramOption[] options) =>
        new(initialModel, options);

    /// <summary>
    /// Command that tells the program to quit.
    /// </summary>
    public static IMsg Quit() => new QuitMsg();

    /// <summary>
    /// Command that interrupts the program.
    /// </summary>
    public static IMsg Interrupt() => new InterruptMsg();

    /// <summary>
    /// Command that suspends the program.
    /// </summary>
    public static IMsg Suspend() => new SuspendMsg();

    /// <summary>
    /// Command that clears the screen before the next render.
    /// </summary>
    public static IMsg ClearScreen() => new ClearScreenMsg();

    /// <summary>
    /// Command that requests the current terminal window size.
    /// </summary>
    public static Cmd WindowSize() => static () => new WindowSizeQueryMsg();

    /// <summary>
    /// Runs multiple commands concurrently with no ordering guarantees.
    /// </summary>
    public static Cmd? Batch(params Cmd?[] cmds) => CompactCmds(cmds, static valid => new BatchMsg(valid));

    /// <summary>
    /// Runs multiple commands one at a time, in order.
    /// </summary>
    public static Cmd? Sequence(params Cmd?[] cmds) => CompactCmds(cmds, static valid => new SequenceMsg(valid));

    private static Cmd? CompactCmds(Cmd?[] cmds, Func<IReadOnlyList<Cmd>, IMsg> wrapper)
    {
        List<Cmd>? valid = null;
        foreach (var c in cmds)
        {
            if (c is null) continue;
            valid ??= [];
            valid.Add(c);
        }

        return valid switch
        {
            null or { Count: 0 } => null,
            { Count: 1 } => valid[0],
            _ => () => wrapper(valid),
        };
    }

    /// <summary>
    /// Produces a command that waits for <paramref name="duration"/> and then invokes <paramref name="fn"/>.
    /// </summary>
    public static Cmd Tick(TimeSpan duration, Func<DateTimeOffset, IMsg> fn)
    {
        ArgumentNullException.ThrowIfNull(fn);
        return () =>
        {
            if (duration > TimeSpan.Zero)
                Thread.Sleep(duration);
            return fn(DateTimeOffset.Now);
        };
    }

    /// <summary>
    /// Produces a command that ticks in sync with the system clock aligned to <paramref name="duration"/>.
    /// </summary>
    public static Cmd Every(TimeSpan duration, Func<DateTimeOffset, IMsg> fn)
    {
        ArgumentNullException.ThrowIfNull(fn);
        if (duration <= TimeSpan.Zero)
            return () => fn(DateTimeOffset.Now);

        var now = DateTimeOffset.Now;
        long ticks = duration.Ticks;
        long nextTicks = ((now.Ticks / ticks) + 1) * ticks;
        var delay = TimeSpan.FromTicks(nextTicks - now.Ticks);

        return () =>
        {
            if (delay > TimeSpan.Zero)
                Thread.Sleep(delay);
            return fn(DateTimeOffset.Now);
        };
    }

    /// <summary>
    /// Wraps an async function as a Bubble Tea <see cref="Cmd"/>.
    /// </summary>
    public static Cmd RunAsync(Func<Task<IMsg?>> asyncWork)
    {
        ArgumentNullException.ThrowIfNull(asyncWork);
        return () => asyncWork().GetAwaiter().GetResult();
    }

    /// <summary>
    /// Prints a line above the inline TUI view, preserving scrollback.
    /// </summary>
    public static Cmd Println(params object?[] args) =>
        () => new PrintLineMsg(string.Join(' ', args.Select(static a => a?.ToString() ?? string.Empty)));

    /// <summary>
    /// Prints formatted text above the inline TUI view, preserving scrollback.
    /// </summary>
    public static Cmd Printf(string format, params object?[] args) =>
        () => new PrintLineMsg(string.Format(CultureInfo.InvariantCulture, format, args));

    /// <summary>
    /// Writes a raw ANSI/escape sequence directly to the terminal output.
    /// </summary>
    public static Cmd Raw(string sequence) => () => new RawMsg(sequence);

    /// <summary>
    /// Requests the current cursor position (<see cref="CursorPositionMsg"/>).
    /// </summary>
    public static IMsg RequestCursorPosition() => new RequestCursorPosMsg();

    /// <summary>
    /// Requests the terminal background color (<see cref="BackgroundColorMsg"/>).
    /// </summary>
    public static IMsg RequestBackgroundColor() => new RequestBackgroundColorMsg();

    /// <summary>
    /// Requests the terminal foreground color (<see cref="ForegroundColorMsg"/>).
    /// </summary>
    public static IMsg RequestForegroundColor() => new RequestForegroundColorMsg();

    /// <summary>
    /// Requests the terminal cursor color (<see cref="CursorColorMsg"/>).
    /// </summary>
    public static IMsg RequestCursorColor() => new RequestCursorColorMsg();

    /// <summary>
    /// Requests the terminal name/version (<see cref="TerminalVersionMsg"/>).
    /// </summary>
    public static IMsg RequestTerminalVersion() => new RequestTerminalVersionMsg();

    /// <summary>
    /// Sets the system clipboard using OSC 52.
    /// </summary>
    public static Cmd SetClipboard(string content) =>
        () => new SetClipboardMsg(content, ClipboardSelection.System);

    /// <summary>
    /// Sets the X11 primary clipboard using OSC 52.
    /// </summary>
    public static Cmd SetPrimaryClipboard(string content) =>
        () => new SetClipboardMsg(content, ClipboardSelection.Primary);

    /// <summary>
    /// Requests the system clipboard contents via OSC 52 (<see cref="ClipboardMsg"/>).
    /// </summary>
    public static IMsg ReadClipboard() => new ReadClipboardMsg(ClipboardSelection.System);

    /// <summary>
    /// Requests the X11 primary clipboard contents via OSC 52 (<see cref="ClipboardMsg"/>).
    /// </summary>
    public static IMsg ReadPrimaryClipboard() => new ReadClipboardMsg(ClipboardSelection.Primary);

    /// <summary>
    /// Releases the terminal, runs an external <see cref="IExecCommand"/>, and restores the terminal.
    /// </summary>
    public static Cmd Exec(IExecCommand command, Func<Exception?, IMsg?>? callback = null) =>
        () => new ExecMsg(command, callback);

    /// <summary>
    /// Releases the terminal, runs a process, and restores the terminal.
    /// </summary>
    public static Cmd ExecProcess(ProcessStartInfo startInfo, Func<Exception?, IMsg?>? callback = null) =>
        () => new ExecMsg(new ProcessExecCommand(startInfo), callback);

    /// <summary>
    /// Opens a URL in the user's default browser.
    /// </summary>
    public static Cmd OpenUrl(string url) => () =>
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                Process.Start("open", url);
            }
            else
            {
                Process.Start("xdg-open", url);
            }
        }
        catch
        {
            // Best-effort browser launch.
        }
        return null;
    };
}

internal readonly record struct WindowSizeQueryMsg : IMsg;
