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

internal sealed class NilRenderer(TextWriter output) : IRenderer
{
    private readonly object _lock = new();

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
            output.WriteLine(line);
            output.Flush();
        }
    }

    public void WriteRaw(string sequence)
    {
        lock (_lock)
        {
            output.Write(sequence);
            output.Flush();
        }
    }
}

internal sealed class StandardRenderer : IRenderer
{
    private readonly TextWriter _out;
    private readonly object _lock = new();
    private readonly Queue<string> _queuedLines = new();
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

    public StandardRenderer(TextWriter output, int fps = 60)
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
            _out.Write("\x1b[?25l\x1b[?2004h");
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

            var sb = new StringBuilder();
            if (_mouseMode != MouseMode.None)
                sb.Append("\x1b[?1002l\x1b[?1003l\x1b[?1006l");
            if (_reportFocus)
                sb.Append("\x1b[?1004l");
            if (_bracketedPaste)
                sb.Append("\x1b[?2004l");
            if (_hasBgColor)
                sb.Append("\x1b]111\x1b\\");
            if (_hasFgColor)
                sb.Append("\x1b]110\x1b\\");
            if (_progressBar is not null && _progressBar.State != ProgressBarState.None)
                sb.Append("\x1b]9;4;0;0\x1b\\");
            if (_altScreen)
            {
                sb.Append("\x1b[?1049l");
            }
            else if (_linesRendered > 0)
            {
                sb.Append("\r\n");
            }

            sb.Append("\x1b[?25h");
            _out.Write(sb.ToString());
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
            _out.Write("\x1b[2J\x1b[H");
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
            _out.Write(sequence);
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
        var sb = new StringBuilder();
        sb.Append("\x1b[?2026h"); // Begin synchronized update

        var view = _pendingView;
        if (view is not null)
            ApplyViewModes(sb, view);

        // Flush any Tea.Println / Tea.Printf lines above inline view
        if (!_altScreen && _queuedLines.Count > 0)
        {
            if (_linesRendered > 1)
                sb.Append($"\x1b[{_linesRendered - 1}A");
            sb.Append('\r');

            while (_queuedLines.Count > 0)
            {
                sb.Append("\x1b[2K");
                sb.Append(_queuedLines.Dequeue());
                sb.Append("\r\n");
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
            RenderLines(sb, view);
            RenderCursor(sb, view);
        }

        sb.Append("\x1b[?2026l"); // End synchronized update
        _out.Write(sb.ToString());
        _out.Flush();
    }

    private void ApplyViewModes(StringBuilder sb, View view)
    {
        if (view.AltScreen != _altScreen)
        {
            _altScreen = view.AltScreen;
            _lastLines = [];
            _linesRendered = 0;
            sb.Append(_altScreen ? "\x1b[?1049h\x1b[2J\x1b[H" : "\x1b[?1049l");
        }

        if (view.MouseMode != _mouseMode)
        {
            _mouseMode = view.MouseMode;
            sb.Append(_mouseMode switch
            {
                MouseMode.CellMotion => "\x1b[?1002h\x1b[?1006h",
                MouseMode.AllMotion => "\x1b[?1003h\x1b[?1006h",
                _ => "\x1b[?1002l\x1b[?1003l\x1b[?1006l",
            });
        }

        if (view.ReportFocus != _reportFocus)
        {
            _reportFocus = view.ReportFocus;
            sb.Append(_reportFocus ? "\x1b[?1004h" : "\x1b[?1004l");
        }

        bool wantPaste = !view.DisableBracketedPasteMode;
        if (wantPaste != _bracketedPaste)
        {
            _bracketedPaste = wantPaste;
            sb.Append(_bracketedPaste ? "\x1b[?2004h" : "\x1b[?2004l");
        }

        if (view.WindowTitle is not null && !string.Equals(view.WindowTitle, _windowTitle, StringComparison.Ordinal))
        {
            _windowTitle = view.WindowTitle;
            sb.Append($"\x1b]2;{_windowTitle}\x1b\\");
        }

        if (!Equals(view.ProgressBar, _progressBar))
        {
            _progressBar = view.ProgressBar;
            if (_progressBar is null || _progressBar.State == ProgressBarState.None)
                sb.Append("\x1b]9;4;0;0\x1b\\");
            else
                sb.Append(string.Create(CultureInfo.InvariantCulture, $"\x1b]9;4;{(int)_progressBar.State};{Math.Clamp(_progressBar.Value, 0, 100)}\x1b\\"));
        }

        if (view.BackgroundColor is not null)
        {
            var (r, g, b, _) = view.BackgroundColor.ToRgba();
            sb.Append(string.Create(CultureInfo.InvariantCulture, $"\x1b]11;rgb:{r:x2}{r:x2}/{g:x2}{g:x2}/{b:x2}{b:x2}\x1b\\"));
            _hasBgColor = true;
        }
        else if (_hasBgColor)
        {
            sb.Append("\x1b]111\x1b\\");
            _hasBgColor = false;
        }

        if (view.ForegroundColor is not null)
        {
            var (r, g, b, _) = view.ForegroundColor.ToRgba();
            sb.Append(string.Create(CultureInfo.InvariantCulture, $"\x1b]10;rgb:{r:x2}{r:x2}/{g:x2}{g:x2}/{b:x2}{b:x2}\x1b\\"));
            _hasFgColor = true;
        }
        else if (_hasFgColor)
        {
            sb.Append("\x1b]110\x1b\\");
            _hasFgColor = false;
        }
    }

    private void RenderLines(StringBuilder sb, View view)
    {
        string normalized = (view.Content ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal);
        string[] lines = normalized.Split('\n');

        if (_altScreen && lines.Length > _height)
            lines = lines[.._height];

        if (!_altScreen && _linesRendered > 1)
            sb.Append($"\x1b[{_linesRendered - 1}A");

        if (_altScreen)
            sb.Append("\x1b[H");
        else
            sb.Append('\r');

        int maxLines = Math.Max(lines.Length, _lastLines.Length);
        for (int i = 0; i < maxLines; i++)
        {
            string? newLine = i < lines.Length ? lines[i] : null;
            string? oldLine = i < _lastLines.Length ? _lastLines[i] : null;

            bool changed = !string.Equals(newLine, oldLine, StringComparison.Ordinal);
            if (changed || _lastLines.Length == 0)
            {
                if (_altScreen)
                    sb.Append($"\x1b[{i + 1};1H");
                else
                    sb.Append('\r');

                sb.Append("\x1b[2K");
                if (newLine is not null)
                    sb.Append(newLine);
            }

            if (i < lines.Length - 1 && !_altScreen)
                sb.Append("\r\n");
        }

        if (!_altScreen && lines.Length < _lastLines.Length && lines.Length > 0)
        {
            int extra = _lastLines.Length - lines.Length;
            sb.Append($"\x1b[{extra}A");
        }

        _lastLines = lines;
        _linesRendered = lines.Length;
    }

    private void RenderCursor(StringBuilder sb, View view)
    {
        if (view.Cursor is null)
        {
            if (_cursorVisible)
            {
                sb.Append("\x1b[?25l");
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

        sb.Append(string.Create(CultureInfo.InvariantCulture, $"\x1b[{shapeCode} q"));
        sb.Append(string.Create(CultureInfo.InvariantCulture, $"\x1b[{view.Cursor.Y + 1};{view.Cursor.X + 1}H"));
        if (!_cursorVisible)
        {
            sb.Append("\x1b[?25h");
            _cursorVisible = true;
        }
    }
}
