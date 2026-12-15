using System.Buffers;
using System.Globalization;
using System.Text;
using DotCharm.Lipgloss;

namespace DotCharm.BubbleTea;

internal interface IRenderer
{
    void Start();
    void Stop();
    void Kill();
    void Render(View view);
    void Flush();
    void Repaint();
    void ClearScreen();
    void QueueMessageLine(string line);
    void WriteRaw(string sequence);
    void SetSize(int width, int height);
    void ResetLinesRendered();
}

internal sealed class NilRenderer(Stream output) : IRenderer
{
    private readonly object _lock = new();
    private static readonly byte[] NewLineBytes = "\r\n"u8.ToArray();

    public void Start() { }
    public void Stop() { }
    public void Kill() { }
    public void Render(View view) { }
    public void Flush() { lock (_lock) output.Flush(); }
    public void Repaint() { }
    public void ClearScreen() { }
    public void SetSize(int width, int height) { }
    public void ResetLinesRendered() { }

    public void QueueMessageLine(string line)
    {
        lock (_lock)
        {
            WriteUtf8(output, line);
            output.Write(NewLineBytes);
            output.Flush();
        }
    }

    public void WriteRaw(string sequence)
    {
        lock (_lock)
        {
            WriteUtf8(output, sequence);
            output.Flush();
        }
    }

    internal static void WriteUtf8(Stream stream, ReadOnlySpan<char> text)
    {
        if (text.IsEmpty) return;
        int maxBytes = Encoding.UTF8.GetMaxByteCount(text.Length);
        byte[] rented = ArrayPool<byte>.Shared.Rent(maxBytes);
        try
        {
            int written = Encoding.UTF8.GetBytes(text, rented);
            stream.Write(rented.AsSpan(0, written));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }
}

internal sealed class StandardRenderer : IRenderer
{
    private readonly Stream _out;
    private readonly object _lock = new();
    private readonly Queue<string> _queuedLines = new();
    private readonly ArrayBufferWriter<byte> _frameBuf = new(4096);
    private string[] _lastLines = [];
    private int _linesRendered;
    private int _width = 80;
    private int _height = 24;

    private bool _altScreen;
    private MouseMode _mouseMode = MouseMode.None;
    private bool _reportFocus;
    private bool _bracketedPaste = true;
    private bool _cursorVisible = true;
    private string? _windowTitle;
    private ProgressBar? _progressBar;
    private bool _hasBgColor;
    private bool _hasFgColor;
    private bool _started;
    private bool _killed;

    private View? _pendingView;
    private long _lastRenderTimestamp;
    private readonly long _minFrameTicks;

    public StandardRenderer(Stream output, int fps = 60)
    {
        _out = output;
        int clampedFps = fps < 1 ? 60 : Math.Min(fps, 120);
        _minFrameTicks = TimeSpan.FromSeconds(1.0 / clampedFps).Ticks;
    }

    public void Start()
    {
        lock (_lock)
        {
            if (_started) return;
            _started = true;
            _killed = false;

            // Hide cursor and enable bracketed paste by default.
            _out.Write("\x1b[?25l\x1b[?2004h"u8);
            _cursorVisible = false;
            _bracketedPaste = true;
            _out.Flush();
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            if (!_started) return;
            FlushInternal(force: true);

            _frameBuf.Clear();
            if (_mouseMode != MouseMode.None)
                AppendAscii("\x1b[?1002l\x1b[?1003l\x1b[?1006l"u8);
            if (_reportFocus)
                AppendAscii("\x1b[?1004l"u8);
            if (_bracketedPaste)
                AppendAscii("\x1b[?2004l"u8);
            if (_hasBgColor)
                AppendAscii("\x1b]111\x1b\\"u8);
            if (_hasFgColor)
                AppendAscii("\x1b]110\x1b\\"u8);
            if (_progressBar is not null && _progressBar.State != ProgressBarState.None)
                AppendAscii("\x1b]9;4;0;0\x1b\\"u8);
            if (_altScreen)
                AppendAscii("\x1b[?1049l"u8);
            else if (_linesRendered > 0)
                AppendAscii("\r\n"u8);

            AppendAscii("\x1b[?25h"u8);
            _out.Write(_frameBuf.WrittenSpan);
            _out.Flush();

            _altScreen = false;
            _mouseMode = MouseMode.None;
            _reportFocus = false;
            _bracketedPaste = false;
            _cursorVisible = true;
            _started = false;
        }
    }

    public void Kill()
    {
        lock (_lock)
        {
            _killed = true;
            _pendingView = null;
        }
        Stop();
    }

    public void SetSize(int width, int height)
    {
        lock (_lock)
        {
            _width = Math.Max(1, width);
            _height = Math.Max(1, height);
        }
    }

    public void ResetLinesRendered()
    {
        lock (_lock)
        {
            _lastLines = [];
            _linesRendered = 0;
        }
    }

    public void Repaint()
    {
        lock (_lock)
        {
            _lastLines = [];
            FlushInternal(force: true);
        }
    }

    public void ClearScreen()
    {
        lock (_lock)
        {
            _lastLines = [];
            _linesRendered = 0;
            _out.Write("\x1b[2J\x1b[H"u8);
            _out.Flush();
        }
    }

    public void QueueMessageLine(string line)
    {
        lock (_lock)
        {
            foreach (var part in line.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
                _queuedLines.Enqueue(part);
            FlushInternal(force: true);
        }
    }

    public void WriteRaw(string sequence)
    {
        lock (_lock)
        {
            NilRenderer.WriteUtf8(_out, sequence);
            _out.Flush();
        }
    }

    public void Render(View view)
    {
        lock (_lock)
        {
            if (_killed) return;
            _pendingView = view;
            long now = DateTime.UtcNow.Ticks;
            if (now - _lastRenderTimestamp >= _minFrameTicks)
            {
                FlushInternal(force: false);
            }
        }
    }

    public void Flush()
    {
        lock (_lock)
        {
            FlushInternal(force: true);
        }
    }

    private void FlushInternal(bool force)
    {
        if (_killed) return;
        if (_pendingView is null && _queuedLines.Count == 0)
            return;

        long now = DateTime.UtcNow.Ticks;
        if (!force && now - _lastRenderTimestamp < _minFrameTicks && _queuedLines.Count == 0)
            return;

        _lastRenderTimestamp = now;
        _frameBuf.Clear();
        AppendAscii("\x1b[?2026h"u8); // Begin synchronized update

        var view = _pendingView;
        if (view is not null)
            ApplyViewModes(view);

        // Flush any Tea.Println / Tea.Printf lines above inline view
        if (!_altScreen && _queuedLines.Count > 0)
        {
            if (_linesRendered > 1)
                AppendCursorUp(_linesRendered - 1);
            AppendByte((byte)'\r');

            while (_queuedLines.Count > 0)
            {
                AppendAscii("\x1b[2K"u8);
                AppendUtf8(_queuedLines.Dequeue());
                AppendAscii("\r\n"u8);
            }

            _lastLines = [];
            _linesRendered = 0;
        }
        else if (_altScreen)
        {
            _queuedLines.Clear();
        }

        if (view is not null)
        {
            RenderLines(view);
            RenderCursor(view);
        }

        AppendAscii("\x1b[?2026l"u8); // End synchronized update
        _out.Write(_frameBuf.WrittenSpan);
        _out.Flush();
    }

    private void ApplyViewModes(View view)
    {
        if (view.AltScreen != _altScreen)
        {
            _altScreen = view.AltScreen;
            _lastLines = [];
            _linesRendered = 0;
            AppendAscii(_altScreen ? "\x1b[?1049h\x1b[2J\x1b[H"u8 : "\x1b[?1049l"u8);
        }

        if (view.MouseMode != _mouseMode)
        {
            _mouseMode = view.MouseMode;
            AppendAscii(_mouseMode switch
            {
                MouseMode.CellMotion => "\x1b[?1002h\x1b[?1006h"u8,
                MouseMode.AllMotion => "\x1b[?1003h\x1b[?1006h"u8,
                _ => "\x1b[?1002l\x1b[?1003l\x1b[?1006l"u8,
            });
        }

        if (view.ReportFocus != _reportFocus)
        {
            _reportFocus = view.ReportFocus;
            AppendAscii(_reportFocus ? "\x1b[?1004h"u8 : "\x1b[?1004l"u8);
        }

        bool wantPaste = !view.DisableBracketedPasteMode;
        if (wantPaste != _bracketedPaste)
        {
            _bracketedPaste = wantPaste;
            AppendAscii(_bracketedPaste ? "\x1b[?2004h"u8 : "\x1b[?2004l"u8);
        }

        if (view.WindowTitle is not null && !string.Equals(view.WindowTitle, _windowTitle, StringComparison.Ordinal))
        {
            _windowTitle = view.WindowTitle;
            AppendAscii("\x1b]2;"u8);
            AppendUtf8(_windowTitle);
            AppendAscii("\x1b\\"u8);
        }

        if (!Equals(view.ProgressBar, _progressBar))
        {
            _progressBar = view.ProgressBar;
            if (_progressBar is null || _progressBar.State == ProgressBarState.None)
                AppendAscii("\x1b]9;4;0;0\x1b\\"u8);
            else
                AppendUtf8(string.Create(CultureInfo.InvariantCulture, $"\x1b]9;4;{(int)_progressBar.State};{Math.Clamp(_progressBar.Value, 0, 100)}\x1b\\"));
        }

        if (view.BackgroundColor is not null)
        {
            var (r, g, b, _) = view.BackgroundColor.ToRgba();
            AppendUtf8(string.Create(CultureInfo.InvariantCulture, $"\x1b]11;rgb:{r:x2}{r:x2}/{g:x2}{g:x2}/{b:x2}{b:x2}\x1b\\"));
            _hasBgColor = true;
        }
        else if (_hasBgColor)
        {
            AppendAscii("\x1b]111\x1b\\"u8);
            _hasBgColor = false;
        }

        if (view.ForegroundColor is not null)
        {
            var (r, g, b, _) = view.ForegroundColor.ToRgba();
            AppendUtf8(string.Create(CultureInfo.InvariantCulture, $"\x1b]10;rgb:{r:x2}{r:x2}/{g:x2}{g:x2}/{b:x2}{b:x2}\x1b\\"));
            _hasFgColor = true;
        }
        else if (_hasFgColor)
        {
            AppendAscii("\x1b]110\x1b\\"u8);
            _hasFgColor = false;
        }
    }

    private void RenderLines(View view)
    {
        string normalized = (view.Content ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal);
        string[] lines = normalized.Split('\n');

        if (_altScreen && lines.Length > _height)
            lines = lines[.._height];

        if (!_altScreen && _linesRendered > 1)
            AppendCursorUp(_linesRendered - 1);

        if (_altScreen)
            AppendAscii("\x1b[H"u8);
        else
            AppendByte((byte)'\r');

        int maxLines = Math.Max(lines.Length, _lastLines.Length);
        for (int i = 0; i < maxLines; i++)
        {
            string? newLine = i < lines.Length ? lines[i] : null;
            string? oldLine = i < _lastLines.Length ? _lastLines[i] : null;

            bool changed = !string.Equals(newLine, oldLine, StringComparison.Ordinal);
            if (newLine is null && !_altScreen)
            {
                // Advance to the leftover line before clearing it.
                AppendAscii("\r\n\x1b[2K"u8);
                continue;
            }

            if (changed || _lastLines.Length == 0)
            {
                if (_altScreen)
                    AppendUtf8(string.Create(CultureInfo.InvariantCulture, $"\x1b[{i + 1};1H"));
                else
                    AppendByte((byte)'\r');

                AppendAscii("\x1b[2K"u8);
                if (newLine is not null)
                    AppendUtf8(newLine);
            }

            if (i < lines.Length - 1 && !_altScreen)
                AppendAscii("\r\n"u8);
        }

        if (!_altScreen && lines.Length < _lastLines.Length && lines.Length > 0)
            AppendCursorUp(_lastLines.Length - lines.Length);

        _lastLines = lines;
        _linesRendered = lines.Length;
    }

    private void RenderCursor(View view)
    {
        if (view.Cursor is null)
        {
            if (_cursorVisible)
            {
                AppendAscii("\x1b[?25l"u8);
                _cursorVisible = false;
            }
            return;
        }

        int shapeCode = (view.Cursor.Shape, view.Cursor.Blink) switch
        {
            (CursorShape.Block, true) => 1,
            (CursorShape.Block, false) => 2,
            (CursorShape.Underline, true) => 3,
            (CursorShape.Underline, false) => 4,
            (CursorShape.Bar, true) => 5,
            (CursorShape.Bar, false) => 6,
            _ => 1,
        };

        AppendUtf8(string.Create(CultureInfo.InvariantCulture, $"\x1b[{shapeCode} q\x1b[{view.Cursor.Y + 1};{view.Cursor.X + 1}H"));
        if (!_cursorVisible)
        {
            AppendAscii("\x1b[?25h"u8);
            _cursorVisible = true;
        }
    }

    private void AppendCursorUp(int count) =>
        AppendUtf8(string.Create(CultureInfo.InvariantCulture, $"\x1b[{count}A"));

    private void AppendByte(byte b)
    {
        var span = _frameBuf.GetSpan(1);
        span[0] = b;
        _frameBuf.Advance(1);
    }

    private void AppendAscii(ReadOnlySpan<byte> ascii)
    {
        var span = _frameBuf.GetSpan(ascii.Length);
        ascii.CopyTo(span);
        _frameBuf.Advance(ascii.Length);
    }

    private void AppendUtf8(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty) return;
        int maxBytes = Encoding.UTF8.GetMaxByteCount(text.Length);
        var span = _frameBuf.GetSpan(maxBytes);
        int written = Encoding.UTF8.GetBytes(text, span);
        _frameBuf.Advance(written);
    }
}
