using System.Collections;
using System.Text;
using System.Threading.Channels;
using DotCharm.Lipgloss;

namespace DotCharm.BubbleTea;

public sealed class ProgramPanicException(string message, Exception innerException)
    : Exception(message, innerException);

public sealed class ProgramKilledException()
    : Exception("program was killed");

public sealed class ProgramInterruptedException()
    : Exception("program was interrupted");

/// <summary>
/// Runs an Elm-architecture Bubble Tea v2 terminal application.
/// </summary>
public sealed class Program
{
    private IModel _model;
    private readonly Channel<IMsg> _msgs = Channel.CreateUnbounded<IMsg>(new UnboundedChannelOptions
    {
        SingleReader = true,
        SingleWriter = false,
    });

    private CancellationTokenSource? _cts;
    private readonly ManualResetEventSlim _finished = new(false);
    private TerminalBackend.ITerminalRawState? _rawState;
    private IRenderer? _renderer;
    private View? _lastView;
    private int _width = 80;
    private int _height = 24;
    private bool _hasExplicitWindowSize;

    internal CancellationToken ExternalCancellationToken { get; set; }
    internal Stream? CustomOutputStream { get; set; }
    internal Stream? CustomInputStream { get; set; }
    internal bool DisableInput { get; set; }
    internal IReadOnlyDictionary<string, string>? CustomEnv { get; set; }
    internal bool DisableSignalHandler { get; set; }
    internal bool IgnoreSignals { get; set; }
    internal bool DisableCatchPanics { get; set; }
    internal bool DisableRenderer { get; set; }
    internal Func<IModel, IMsg, IMsg?>? Filter { get; set; }
    internal int Fps { get; set; } = 60;
    internal ColorProfile? ForcedColorProfile { get; set; }
    internal int InitialWidth
    {
        set
        {
            _width = Math.Max(1, value);
            _hasExplicitWindowSize = true;
        }
    }
    internal int InitialHeight
    {
        set
        {
            _height = Math.Max(1, value);
            _hasExplicitWindowSize = true;
        }
    }

    public Program(IModel initialModel, params ProgramOption[] options)
    {
        _model = initialModel ?? throw new ArgumentNullException(nameof(initialModel));
        foreach (var opt in options)
            opt?.Invoke(this);
    }

    /// <summary>
    /// Runs the program synchronously and returns the final model.
    /// </summary>
    public IModel Run() => RunAsync().GetAwaiter().GetResult();

    /// <summary>
    /// Runs the program asynchronously and returns the final model.
    /// </summary>
    public async Task<IModel> RunAsync(CancellationToken cancellationToken = default)
    {
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ExternalCancellationToken, cancellationToken);
        _cts = linkedCts;
        var ct = linkedCts.Token;

        if (CustomOutputStream is null)
            Console.OutputEncoding = Encoding.UTF8;

        var output = CustomOutputStream ?? Console.OpenStandardOutput();
        _renderer = DisableRenderer ? new NilRenderer(output) : new StandardRenderer(output, Fps);

        bool isRealTty = CustomInputStream is null && !DisableInput && !Console.IsInputRedirected;
        if (isRealTty)
            _rawState = TerminalBackend.EnterRawMode();

        if (!_hasExplicitWindowSize)
        {
            var (w, h) = TerminalBackend.GetWindowSize();
            _width = w;
            _height = h;
        }
        _renderer.SetSize(_width, _height);
        _renderer.Start();

        var env = BuildEnvironment();
        var profile = ForcedColorProfile ?? TerminalBackend.DetectColorProfile(env, isRealTty || CustomOutputStream is null);

        ConsoleCancelEventHandler? cancelHandler = null;
        if (!DisableSignalHandler)
        {
            cancelHandler = (_, e) =>
            {
                e.Cancel = true;
                if (!IgnoreSignals)
                    Send(new InterruptMsg());
            };
            Console.CancelKeyPress += cancelHandler;
        }

        Task? inputTask = null;
        IDisposable? stdinSubscription = null;
        Task? resizeTask = null;
        Exception? fatalError = null;

        try
        {
            // Startup environment, color profile, and initial window size
            Send(new EnvMsg(env));
            Send(new ColorProfileMsg(profile));
            Send(new WindowSizeMsg(_width, _height));

            var initCmd = _model.Init();
            if (initCmd is not null)
                ExecuteCmd(initCmd, ct);

            _lastView = _model.View();
            _renderer.Render(_lastView);
            _renderer.Flush();

            if (!DisableInput)
            {
                if (CustomInputStream is not null)
                {
                    inputTask = Task.Run(() => ReadInputLoop(CustomInputStream, ct), CancellationToken.None);
                }
                else
                {
                    var parser = new InputParser();
                    stdinSubscription = ConsoleInputRouter.Subscribe(
                        onBytes: span =>
                        {
                            foreach (var ev in parser.Feed(span))
                                Send(ev);
                        },
                        onIdle: () =>
                        {
                            foreach (var ev in parser.FlushEscape())
                                Send(ev);
                        });
                }
            }

            if (isRealTty && !_hasExplicitWindowSize)
            {
                resizeTask = Task.Run(() => PollResizeLoop(ct), CancellationToken.None);
            }

            // Event loop
            while (true)
            {
                IMsg msg;
                try
                {
                    msg = await _msgs.Reader.ReadAsync(ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    fatalError = new ProgramKilledException();
                    break;
                }
                catch (ChannelClosedException)
                {
                    break;
                }

                if (Filter is not null)
                {
                    var filtered = Filter(_model, msg);
                    if (filtered is null)
                        continue;
                    msg = filtered;
                }

                if (msg is QuitMsg)
                    break;

                if (msg is InterruptMsg)
                {
                    var (nextModel, nextCmd) = _model.Update(msg);
                    _model = nextModel;
                    if (nextCmd is not null)
                        ExecuteCmd(nextCmd, ct);

                    fatalError = new ProgramInterruptedException();
                    break;
                }

                if (HandleInternalMsg(msg, ct))
                    continue;

                if (msg is IMouseMsg mouseMsg && _lastView?.OnMouse is { } onMouse)
                {
                    var mouseCmd = onMouse(mouseMsg);
                    if (mouseCmd is not null)
                        ExecuteCmd(mouseCmd, ct);
                }

                if (msg is WindowSizeMsg ws)
                {
                    _width = ws.Width;
                    _height = ws.Height;
                    _renderer.SetSize(_width, _height);
                }

                var (updatedModel, cmd) = _model.Update(msg);
                _model = updatedModel;

                if (cmd is not null)
                    ExecuteCmd(cmd, ct);

                _lastView = _model.View();
                _renderer.Render(_lastView);
            }
        }
        catch (Exception ex) when (!DisableCatchPanics)
        {
            fatalError = new ProgramPanicException("Bubble Tea program threw an unhandled exception.", ex);
        }
        finally
        {
            if (cancelHandler is not null)
                Console.CancelKeyPress -= cancelHandler;

            linkedCts.Cancel();
            stdinSubscription?.Dispose();
            _msgs.Writer.TryComplete();

            _renderer?.Flush();
            _renderer?.Stop();
            _rawState?.Dispose();
            _rawState = null;
            _finished.Set();

            if (resizeTask is not null)
                await Task.WhenAny(resizeTask, Task.Delay(100)).ConfigureAwait(false);
            if (inputTask is not null)
                await Task.WhenAny(inputTask, Task.Delay(100)).ConfigureAwait(false);
        }

        if (fatalError is not null)
            throw fatalError;

        return _model;
    }

    private bool HandleInternalMsg(IMsg msg, CancellationToken ct)
    {
        switch (msg)
        {
            case BatchMsg batch:
                foreach (var c in batch.Commands)
                    ExecuteCmd(c, ct);
                return true;

            case SequenceMsg seq:
                _ = Task.Run(() =>
                {
                    foreach (var c in seq.Commands)
                    {
                        if (ct.IsCancellationRequested) break;
                        try
                        {
                            var res = c();
                            if (res is not null)
                                Send(res);
                        }
                        catch
                        {
                            if (DisableCatchPanics) throw;
                        }
                    }
                }, CancellationToken.None);
                return true;

            case PrintLineMsg print:
                _renderer?.QueueMessageLine(print.MessageBody);
                return true;

            case RawMsg raw:
                _renderer?.WriteRaw(raw.Sequence);
                return true;

            case ClearScreenMsg:
                _renderer?.ClearScreen();
                return true;

            case WindowSizeQueryMsg:
                var (w, h) = TerminalBackend.GetWindowSize();
                Send(new WindowSizeMsg(w, h));
                return true;

            case RequestCursorPosMsg:
                if (!DisableInput)
                    _renderer?.WriteRaw("\x1b[6n");
                return true;

            case RequestBackgroundColorMsg:
                if (!DisableInput)
                    _renderer?.WriteRaw("\x1b]11;?\x1b\\");
                return true;

            case RequestForegroundColorMsg:
                if (!DisableInput)
                    _renderer?.WriteRaw("\x1b]10;?\x1b\\");
                return true;

            case RequestCursorColorMsg:
                if (!DisableInput)
                    _renderer?.WriteRaw("\x1b]12;?\x1b\\");
                return true;

            case RequestTerminalVersionMsg:
                if (!DisableInput)
                    _renderer?.WriteRaw("\x1b[>0q");
                return true;

            case SetClipboardMsg setClip:
                string b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(setClip.Content));
                char selChar = (char)setClip.Selection;
                _renderer?.WriteRaw($"\x1b]52;{selChar};{b64}\x1b\\");
                return true;

            case ReadClipboardMsg readClip:
                if (!DisableInput)
                    _renderer?.WriteRaw($"\x1b]52;{(char)readClip.Selection};?\x1b\\");
                return true;

            case ExecMsg exec:
                ExecuteExternal(exec);
                return true;

            default:
                return false;
        }
    }

    private void ExecuteExternal(ExecMsg exec)
    {
        ReleaseTerminal();
        Exception? error = null;
        try
        {
            exec.Command.Run();
        }
        catch (Exception ex)
        {
            error = ex;
        }
        finally
        {
            RestoreTerminal();
        }

        if (exec.Callback is not null)
        {
            var result = exec.Callback(error);
            if (result is not null)
                Send(result);
        }
    }

    private void ExecuteCmd(Cmd cmd, CancellationToken ct)
    {
        _ = Task.Run(() =>
        {
            if (ct.IsCancellationRequested) return;
            try
            {
                var result = cmd();
                if (result is not null && !ct.IsCancellationRequested)
                    Send(result);
            }
            catch
            {
                if (DisableCatchPanics) throw;
            }
        }, CancellationToken.None);
    }

    private void ReadInputLoop(Stream input, CancellationToken ct)
    {
        var parser = new InputParser();
        byte[] buffer = new byte[1024];

        try
        {
            while (!ct.IsCancellationRequested)
            {
                int read = input.Read(buffer, 0, buffer.Length);
                if (read <= 0)
                {
                    foreach (var ev in parser.FlushEscape())
                        Send(ev);
                    break;
                }

                foreach (var ev in parser.Feed(buffer.AsSpan(0, read)))
                    Send(ev);

                if (input is MemoryStream)
                {
                    foreach (var ev in parser.FlushEscape())
                        Send(ev);
                }
            }
        }
        catch
        {
            // Stream closed or cancelled during shutdown.
        }
    }

    private async Task PollResizeLoop(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(100, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            var (w, h) = TerminalBackend.GetWindowSize();
            if (w != _width || h != _height)
                Send(new WindowSizeMsg(w, h));
        }
    }

    private IReadOnlyDictionary<string, string> BuildEnvironment()
    {
        if (CustomEnv is not null)
            return CustomEnv;

        var dict = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
        {
            if (entry.Key is string k && entry.Value is string v)
                dict[k] = v;
        }
        return dict;
    }

    /// <summary>
    /// Sends a message to the running program's event loop from another thread.
    /// </summary>
    public void Send(IMsg msg)
    {
        if (msg is null) return;
        _msgs.Writer.TryWrite(msg);
    }

    /// <summary>
    /// Requests the program to quit cleanly.
    /// </summary>
    public void Quit() => Send(new QuitMsg());

    /// <summary>
    /// Immediately cancels and kills the program, restoring the terminal.
    /// </summary>
    public void Kill()
    {
        _cts?.Cancel();
        _renderer?.Kill();
    }

    /// <summary>
    /// Blocks until the program has finished running and restored the terminal.
    /// </summary>
    public void Wait() => _finished.Wait();

    /// <summary>
    /// Releases terminal control (exits raw mode and stops renderer).
    /// </summary>
    public void ReleaseTerminal()
    {
        ConsoleInputRouter.SetPaused(true);
        _renderer?.Stop();
        _rawState?.Dispose();
        _rawState = null;
    }

    /// <summary>
    /// Restores terminal control (re-enters raw mode and restarts renderer).
    /// </summary>
    public void RestoreTerminal()
    {
        if (CustomInputStream is null && !DisableInput && !Console.IsInputRedirected)
            _rawState = TerminalBackend.EnterRawMode();

        _renderer?.ResetLinesRendered();
        _renderer?.Start();
        if (_lastView is not null)
        {
            _renderer?.Render(_lastView);
            _renderer?.Flush();
        }
        ConsoleInputRouter.SetPaused(false);
    }
}

/// <summary>
/// Single process-wide stdin reader so sequential <see cref="Program"/> instances
/// never compete on <see cref="Console.OpenStandardInput()"/>.
/// </summary>
internal static class ConsoleInputRouter
{
    public delegate void BytesHandler(ReadOnlySpan<byte> bytes);

    private static readonly object Gate = new();
    private static (BytesHandler OnBytes, Action OnIdle)? _active;
    private static bool _paused;
    private static bool _started;

    public static void SetPaused(bool paused)
    {
        lock (Gate) _paused = paused;
    }

    public static IDisposable Subscribe(BytesHandler onBytes, Action onIdle)
    {
        lock (Gate)
        {
            _active = (onBytes, onIdle);
            if (!_started)
            {
                _started = true;
                var thread = new Thread(PumpLoop)
                {
                    IsBackground = true,
                    Name = "DotCharm.BubbleTea.StdinPump",
                };
                thread.Start();
            }
        }

        return new Subscription();
    }

    private static void PumpLoop()
    {
        Stream stdin = Console.OpenStandardInput();
        byte[] buffer = new byte[1024];

        try
        {
            while (true)
            {
                bool hasSubscriber;
                lock (Gate) hasSubscriber = _active is not null && !_paused;
                if (!hasSubscriber)
                {
                    Thread.Sleep(25);
                    continue;
                }

                if (!Console.IsInputRedirected && !TerminalBackend.WaitForConsoleInput(25))
                {
                    Action? onIdle;
                    lock (Gate) onIdle = _active?.OnIdle;
                    onIdle?.Invoke();
                    continue;
                }

                int read = stdin.Read(buffer, 0, buffer.Length);
                if (read <= 0)
                {
                    Action? onIdle;
                    lock (Gate) onIdle = _active?.OnIdle;
                    onIdle?.Invoke();
                    break;
                }

                BytesHandler? onBytes;
                lock (Gate) onBytes = _active?.OnBytes;
                onBytes?.Invoke(buffer.AsSpan(0, read));
            }
        }
        catch
        {
            // Stdin closed on process exit.
        }
    }

    private sealed class Subscription : IDisposable
    {
        public void Dispose()
        {
            lock (Gate) _active = null;
        }
    }
}
