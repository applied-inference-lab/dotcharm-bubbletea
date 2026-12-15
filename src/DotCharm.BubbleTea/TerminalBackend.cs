using System.Runtime.InteropServices;
using DotCharm.Lipgloss;

namespace DotCharm.BubbleTea;

/// <summary>
/// Cross-platform terminal raw-mode, window-size, and color-profile helpers.
/// </summary>
internal static partial class TerminalBackend
{
    public static ColorProfile DetectColorProfile(IReadOnlyDictionary<string, string> env, bool isTty)
    {
        if (!isTty)
            return ColorProfile.NoTty;

        if (env.TryGetValue("NO_COLOR", out var noColor) && !string.IsNullOrEmpty(noColor))
            return ColorProfile.Ascii;

        if (env.TryGetValue("CLICOLOR_FORCE", out var force) && force is not "" and not "0")
            return ColorProfile.TrueColor;

        if (env.TryGetValue("COLORTERM", out var colorTerm) &&
            (colorTerm.Contains("truecolor", StringComparison.OrdinalIgnoreCase) ||
             colorTerm.Contains("24bit", StringComparison.OrdinalIgnoreCase)))
        {
            return ColorProfile.TrueColor;
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) &&
            (env.ContainsKey("WT_SESSION") || env.GetValueOrDefault("TERM_PROGRAM") == "vscode"))
        {
            return ColorProfile.TrueColor;
        }

        if (env.TryGetValue("TERM", out var term))
        {
            if (term.Equals("dumb", StringComparison.OrdinalIgnoreCase))
                return ColorProfile.Ascii;
            if (term.Contains("256color", StringComparison.OrdinalIgnoreCase))
                return ColorProfile.Ansi256;
            if (term.Contains("direct", StringComparison.OrdinalIgnoreCase))
                return ColorProfile.TrueColor;
        }

        return RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? ColorProfile.TrueColor
            : ColorProfile.Ansi;
    }

    public static (int Width, int Height) GetWindowSize()
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                nint handle = GetStdHandle(STD_OUTPUT_HANDLE);
                if (handle != IntPtr.Zero && handle != new IntPtr(-1) &&
                    GetConsoleScreenBufferInfo(handle, out var info))
                {
                    int w = info.srWindow.Right - info.srWindow.Left + 1;
                    int h = info.srWindow.Bottom - info.srWindow.Top + 1;
                    if (w > 0 && h > 0)
                        return (w, h);
                }
            }

            if (!Console.IsOutputRedirected)
            {
                int w = Console.WindowWidth;
                int h = Console.WindowHeight;
                if (w > 0 && h > 0)
                    return (w, h);
            }
        }
        catch
        {
            // Fall back to default dimensions when not attached to a console.
        }

        return (80, 24);
    }

    public static ITerminalRawState? EnterRawMode()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            return WindowsRawState.TryEnter();

        return UnixRawState.TryEnter();
    }

    public static unsafe bool WaitForConsoleInput(int timeoutMs)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            nint inHandle = GetStdHandle(STD_INPUT_HANDLE);
            if (inHandle == IntPtr.Zero || inHandle == new IntPtr(-1))
                return false;

            if (WaitForSingleObject(inHandle, (uint)timeoutMs) != 0)
                return false;

            // Drain non-VT records (KeyUp, WindowBufferSize, Menu) so stdin.Read never blocks on them.
            INPUT_RECORD rec = default;
            while (PeekConsoleInputW(inHandle, &rec, 1, out uint count) && count > 0)
            {
                bool isNonByteEvent =
                    (rec.EventType == 0x0001 /* KEY_EVENT */ && rec.bKeyDown == 0) ||
                    rec.EventType == 0x0004 /* WINDOW_BUFFER_SIZE_EVENT */ ||
                    rec.EventType == 0x0008 /* MENU_EVENT */;

                if (!isNonByteEvent)
                    return true;

                ReadConsoleInputW(inHandle, &rec, 1, out _);
            }

            return false;
        }

        PollFd pfd = new() { fd = 0, events = 0x0001 /* POLLIN */, revents = 0 };
        return poll(&pfd, 1, timeoutMs) > 0 && (pfd.revents & 0x0001) != 0;
    }

    public static void CancelConsoleInput()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            nint inHandle = GetStdHandle(STD_INPUT_HANDLE);
            if (inHandle != IntPtr.Zero && inHandle != new IntPtr(-1))
                CancelIoEx(inHandle, IntPtr.Zero);
        }
    }

    public interface ITerminalRawState : IDisposable;

    private sealed class WindowsRawState : ITerminalRawState
    {
        private readonly nint _inHandle;
        private readonly nint _outHandle;
        private readonly uint _origInMode;
        private readonly uint _origOutMode;
        private readonly bool _hasIn;
        private readonly bool _hasOut;
        private bool _disposed;

        private WindowsRawState(nint inHandle, nint outHandle, uint origInMode, uint origOutMode, bool hasIn, bool hasOut)
        {
            _inHandle = inHandle;
            _outHandle = outHandle;
            _origInMode = origInMode;
            _origOutMode = origOutMode;
            _hasIn = hasIn;
            _hasOut = hasOut;
        }

        public static WindowsRawState? TryEnter()
        {
            nint inHandle = GetStdHandle(STD_INPUT_HANDLE);
            nint outHandle = GetStdHandle(STD_OUTPUT_HANDLE);

            uint origIn = 0;
            uint origOut = 0;
            bool hasIn = inHandle != IntPtr.Zero && inHandle != new IntPtr(-1) && GetConsoleMode(inHandle, out origIn);
            bool hasOut = outHandle != IntPtr.Zero && outHandle != new IntPtr(-1) && GetConsoleMode(outHandle, out origOut);

            if (!hasIn && !hasOut)
                return null;

            if (hasIn)
            {
                uint rawIn = (origIn & ~(ENABLE_ECHO_INPUT | ENABLE_LINE_INPUT | ENABLE_PROCESSED_INPUT | ENABLE_QUICK_EDIT_MODE))
                             | ENABLE_VIRTUAL_TERMINAL_INPUT | ENABLE_EXTENDED_FLAGS;
                SetConsoleMode(inHandle, rawIn);
            }

            if (hasOut)
            {
                uint rawOut = origOut | ENABLE_VIRTUAL_TERMINAL_PROCESSING | DISABLE_NEWLINE_AUTO_RETURN;
                SetConsoleMode(outHandle, rawOut);
            }

            return new WindowsRawState(inHandle, outHandle, origIn, origOut, hasIn, hasOut);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_hasIn) SetConsoleMode(_inHandle, _origInMode);
            if (_hasOut) SetConsoleMode(_outHandle, _origOutMode);
        }
    }

    private sealed unsafe class UnixRawState : ITerminalRawState
    {
        private readonly byte[] _origTermios;
        private bool _disposed;

        private UnixRawState(byte[] origTermios)
        {
            _origTermios = origTermios;
        }

        public static UnixRawState? TryEnter()
        {
            if (Console.IsInputRedirected)
                return null;

            // Termios struct size is <= 64 bytes on Linux and macOS.
            byte[] orig = new byte[128];
            fixed (byte* ptr = orig)
            {
                if (tcgetattr(0, ptr) != 0)
                    return null;

                byte[] raw = (byte[])orig.Clone();
                fixed (byte* rawPtr = raw)
                {
                    cfmakeraw(rawPtr);
                    if (tcsetattr(0, 0 /* TCSANOW */, rawPtr) != 0)
                        return null;
                }
            }

            return new UnixRawState(orig);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            fixed (byte* ptr = _origTermios)
            {
                tcsetattr(0, 0 /* TCSANOW */, ptr);
            }
        }
    }

    private const int STD_INPUT_HANDLE = -10;
    private const int STD_OUTPUT_HANDLE = -11;

    private const uint ENABLE_PROCESSED_INPUT = 0x0001;
    private const uint ENABLE_LINE_INPUT = 0x0002;
    private const uint ENABLE_ECHO_INPUT = 0x0004;
    private const uint ENABLE_WINDOW_INPUT = 0x0008;
    private const uint ENABLE_QUICK_EDIT_MODE = 0x0040;
    private const uint ENABLE_EXTENDED_FLAGS = 0x0080;
    private const uint ENABLE_VIRTUAL_TERMINAL_INPUT = 0x0200;

    private const uint ENABLE_VIRTUAL_TERMINAL_PROCESSING = 0x0004;
    private const uint DISABLE_NEWLINE_AUTO_RETURN = 0x0008;

    [StructLayout(LayoutKind.Sequential)]
    private struct COORD
    {
        public short X;
        public short Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SMALL_RECT
    {
        public short Left;
        public short Top;
        public short Right;
        public short Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CONSOLE_SCREEN_BUFFER_INFO
    {
        public COORD dwSize;
        public COORD dwCursorPosition;
        public ushort wAttributes;
        public SMALL_RECT srWindow;
        public COORD dwMaximumWindowSize;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint GetStdHandle(int nStdHandle);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetConsoleMode(nint hConsoleHandle, out uint lpMode);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetConsoleMode(nint hConsoleHandle, uint dwMode);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetConsoleScreenBufferInfo(nint hConsoleOutput, out CONSOLE_SCREEN_BUFFER_INFO lpConsoleScreenBufferInfo);

    [StructLayout(LayoutKind.Sequential)]
    private struct PollFd
    {
        public int fd;
        public short events;
        public short revents;
    }

    [StructLayout(LayoutKind.Explicit, Size = 20)]
    private struct INPUT_RECORD
    {
        [FieldOffset(0)] public ushort EventType;
        [FieldOffset(4)] public int bKeyDown;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static unsafe partial uint WaitForSingleObject(nint hHandle, uint dwMilliseconds);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool PeekConsoleInputW(nint hConsoleInput, INPUT_RECORD* lpBuffer, uint nLength, out uint lpNumberOfEventsRead);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool ReadConsoleInputW(nint hConsoleInput, INPUT_RECORD* lpBuffer, uint nLength, out uint lpNumberOfEventsRead);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CancelIoEx(nint hFile, nint lpOverlapped);

    [LibraryImport("libc", SetLastError = true)]
    private static unsafe partial int poll(PollFd* fds, nuint nfds, int timeout);

    [LibraryImport("libc", SetLastError = true)]
    private static unsafe partial int tcgetattr(int fd, byte* termios);

    [LibraryImport("libc", SetLastError = true)]
    private static unsafe partial int tcsetattr(int fd, int optionalActions, byte* termios);

    [LibraryImport("libc")]
    private static unsafe partial void cfmakeraw(byte* termios);
}
