using System.Text;
using DotCharm.BubbleTea;
using DotCharm.Harmonica;
using DotCharm.Lipgloss;
using L = DotCharm.Lipgloss.Lipgloss;

namespace DotCharm.BubbleTea.Tests;

public sealed class ProgramAndCommandTests
{
    private sealed record CounterModel(int Count) : IModel
    {
        public Cmd? Init() => null;

        public (IModel Model, Cmd? Command) Update(IMsg msg) => msg switch
        {
            KeyPressMsg kp when kp.Matches("+", "up") => (this with { Count = Count + 1 }, null),
            KeyPressMsg kp when kp.Matches("-", "down") => (this with { Count = Count - 1 }, null),
            KeyPressMsg kp when kp.Matches("q", "ctrl+c") => (this, Tea.Quit),
            _ => (this, null),
        };

        public View View() => Tea.NewView($"Count: {Count}");
    }

    [Fact]
    public void RunsCounterModelWithScriptedInputAndOutput()
    {
        using var input = new MemoryStream("++q"u8.ToArray());
        using var output = new StringWriter();

        var program = Tea.NewProgram(
            new CounterModel(0),
            ProgramOptions.WithInput(input),
            ProgramOptions.WithOutput(output),
            ProgramOptions.WithWindowSize(80, 24),
            ProgramOptions.WithoutSignalHandler());

        var final = Assert.IsType<CounterModel>(program.Run());
        Assert.Equal(2, final.Count);
        Assert.Contains("Count: 2", output.ToString(), StringComparison.Ordinal);
    }

    private sealed record StepMsg(int Step) : IMsg;

    private sealed class SequenceModel : IModel
    {
        public List<int> Steps { get; } = [];

        public Cmd? Init() => Tea.Sequence(
            () => new StepMsg(1),
            () => new StepMsg(2),
            () => new StepMsg(3),
            Tea.Quit);

        public (IModel Model, Cmd? Command) Update(IMsg msg)
        {
            if (msg is StepMsg s)
                Steps.Add(s.Step);
            return (this, null);
        }

        public View View() => "Sequence";
    }

    [Fact]
    public void SequenceRunsCommandsInOrder()
    {
        using var output = new StringWriter();
        var model = new SequenceModel();

        var program = Tea.NewProgram(
            model,
            ProgramOptions.WithInput(null),
            ProgramOptions.WithOutput(output),
            ProgramOptions.WithoutRenderer(),
            ProgramOptions.WithoutSignalHandler());

        program.Run();
        Assert.Equal([1, 2, 3], model.Steps);
    }

    private sealed class FilterModel(bool blockFirstQuit) : IModel
    {
        public int QuitAttempts { get; set; }
        public bool BlockFirstQuit { get; set; } = blockFirstQuit;

        public Cmd? Init() => null;

        public (IModel Model, Cmd? Command) Update(IMsg msg) => msg switch
        {
            KeyPressMsg kp when kp.Matches("q") => (this, Tea.Quit),
            _ => (this, null),
        };

        public View View() => "Filter";
    }

    [Fact]
    public void WithFilterCanInterceptQuitMsg()
    {
        using var input = new MemoryStream("qq"u8.ToArray());
        using var output = new StringWriter();
        var model = new FilterModel(blockFirstQuit: true);

        var program = Tea.NewProgram(
            model,
            ProgramOptions.WithInput(input),
            ProgramOptions.WithOutput(output),
            ProgramOptions.WithoutRenderer(),
            ProgramOptions.WithoutSignalHandler(),
            ProgramOptions.WithFilter((m, msg) =>
            {
                if (msg is QuitMsg && m is FilterModel fm)
                {
                    fm.QuitAttempts++;
                    if (fm.BlockFirstQuit)
                    {
                        fm.BlockFirstQuit = false;
                        return null;
                    }
                }
                return msg;
            }));

        program.Run();
        Assert.Equal(2, model.QuitAttempts);
    }

    [Fact]
    public void CancellationTokenThrowsProgramKilledException()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
        using var output = new StringWriter();

        var program = Tea.NewProgram(
            new CounterModel(0),
            ProgramOptions.WithInput(null),
            ProgramOptions.WithOutput(output),
            ProgramOptions.WithContext(cts.Token),
            ProgramOptions.WithoutRenderer(),
            ProgramOptions.WithoutSignalHandler());

        Assert.Throws<ProgramKilledException>(() => program.Run());
    }

    [Fact]
    public void ViewEmitsAltScreenTitleProgressBarAndCursorSequences()
    {
        using var input = new MemoryStream("q"u8.ToArray());
        using var output = new StringWriter();

        var model = new RichViewModel();
        var program = Tea.NewProgram(
            model,
            ProgramOptions.WithInput(input),
            ProgramOptions.WithOutput(output),
            ProgramOptions.WithWindowSize(80, 24),
            ProgramOptions.WithoutSignalHandler());

        program.Run();
        string rendered = output.ToString();

        Assert.Contains("\x1b[?1049h", rendered, StringComparison.Ordinal); // AltScreen enter
        Assert.Contains("\x1b[?1049l", rendered, StringComparison.Ordinal); // AltScreen exit
        Assert.Contains("\x1b]2;DotCharm Parity\x1b\\", rendered, StringComparison.Ordinal); // Title
        Assert.Contains("\x1b]9;4;1;75\x1b\\", rendered, StringComparison.Ordinal); // Progress bar
        Assert.Contains("\x1b[5 q", rendered, StringComparison.Ordinal); // Blinking bar cursor
    }

    [Fact]
    public void DirectStreamOutputWritesUtf8WithoutTextWriter()
    {
        using var input = new MemoryStream("q"u8.ToArray());
        using var output = new MemoryStream();

        var program = Tea.NewProgram(
            new CounterModel(42),
            ProgramOptions.WithInput(input),
            ProgramOptions.WithOutput(output),
            ProgramOptions.WithWindowSize(80, 24),
            ProgramOptions.WithoutSignalHandler());

        program.Run();
        string rendered = Encoding.UTF8.GetString(output.ToArray());
        Assert.Contains("Count: 42", rendered, StringComparison.Ordinal);
    }

    private sealed class ShrinkingViewModel : IModel
    {
        private bool _shrunk;
        private sealed record ShrinkMsg : IMsg;

        public Cmd? Init() => Tea.Tick(TimeSpan.FromMilliseconds(25), static _ => new ShrinkMsg());

        public (IModel Model, Cmd? Command) Update(IMsg msg) => msg switch
        {
            ShrinkMsg => Shrink(),
            _ => (this, null),
        };

        private (IModel, Cmd?) Shrink()
        {
            _shrunk = true;
            return (this, Tea.Tick(TimeSpan.FromMilliseconds(25), static _ => Tea.Quit()));
        }

        public View View() => _shrunk
            ? "Short1\nShort2"
            : "Long1\nLong2\nLong3\nLong4\nLong5";
    }

    [Fact]
    public void InlineRendererClearsLeftoverLinesWhenViewShrinks()
    {
        using var output = new MemoryStream();

        var program = Tea.NewProgram(
            new ShrinkingViewModel(),
            ProgramOptions.WithInput(null),
            ProgramOptions.WithOutput(output),
            ProgramOptions.WithFPS(120),
            ProgramOptions.WithWindowSize(80, 24),
            ProgramOptions.WithoutSignalHandler());

        program.Run();
        string rendered = Encoding.UTF8.GetString(output.ToArray());

        Assert.Contains("Long5", rendered, StringComparison.Ordinal);
        Assert.Contains("Short1", rendered, StringComparison.Ordinal);
        Assert.Contains("Short2", rendered, StringComparison.Ordinal);
        Assert.Contains("\r\n\x1b[2K", rendered, StringComparison.Ordinal);
        Assert.Contains("\x1b[3A", rendered, StringComparison.Ordinal);
    }

    private sealed class RichViewModel : IModel
    {
        private readonly Spring _spring = new(1.0 / 60.0, 6.0, 0.5);

        public Cmd? Init() => null;

        public (IModel Model, Cmd? Command) Update(IMsg msg)
        {
            if (msg is KeyPressMsg kp && kp.Matches("q"))
                return (this, Tea.Quit);
            return (this, null);
        }

        public View View()
        {
            var (pos, _) = _spring.Update(0.0, 0.0, 10.0);
            var styled = L.NewStyle().Bold().Foreground(L.Color("#7D56F4")).Render($"Spring: {pos:F2}");
            return new View(styled)
            {
                AltScreen = true,
                WindowTitle = "DotCharm Parity",
                ProgressBar = new ProgressBar(ProgressBarState.Default, 75),
                Cursor = new Cursor(X: 2, Y: 0) { Shape = CursorShape.Bar, Blink = true },
            };
        }
    }
}
