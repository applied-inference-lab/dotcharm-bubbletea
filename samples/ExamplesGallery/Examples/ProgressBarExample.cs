using DotCharm.Lipgloss;
using L = DotCharm.Lipgloss.Lipgloss;

namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class ProgressBarExample : IModel
{
    private int _value;
    private ProgressBarState _state = ProgressBarState.Default;

    private static readonly Style Subtle = L.NewStyle().Foreground(L.Color("241"));

    private sealed record ProgressTickMsg : IMsg;
    private static Cmd NextTick() => Tea.Tick(TimeSpan.FromMilliseconds(120), _ => new ProgressTickMsg());

    public Cmd? Init() => NextTick();

    public (IModel Model, Cmd? Command) Update(IMsg msg) => msg switch
    {
        KeyPressMsg kp when kp.Matches("q", "ctrl+c", "esc") => (this, Tea.Quit),
        KeyPressMsg kp when kp.Matches("1") => SetState(ProgressBarState.Default),
        KeyPressMsg kp when kp.Matches("2") => SetState(ProgressBarState.Indeterminate),
        KeyPressMsg kp when kp.Matches("3") => SetState(ProgressBarState.Warning),
        KeyPressMsg kp when kp.Matches("4") => SetState(ProgressBarState.Error),
        ProgressTickMsg => Advance(),
        _ => (this, null),
    };

    private (IModel, Cmd?) SetState(ProgressBarState s) { _state = s; return (this, null); }

    private (IModel, Cmd?) Advance()
    {
        _value = (_value + 3) % 101;
        return (this, NextTick());
    }

    public View View()
    {
        string color = _state switch
        {
            ProgressBarState.Error => "#F38BA8",
            ProgressBarState.Warning => "#F9E2AF",
            ProgressBarState.Indeterminate => "#89B4FA",
            _ => "#A6E3A1",
        };

        const int width = 36;
        int filled = (int)Math.Round(_value / 100.0 * width);
        string bar = L.NewStyle().Foreground(L.Color(color)).Render(new string('█', filled)) +
                     Subtle.Render(new string('░', width - filled));
        string badge = L.NewStyle().Bold().Foreground(L.Color("#1E1E2E")).Background(L.Color(color)).Padding(0, 1).Render(_state.ToString().ToUpperInvariant());

        string content =
            $"\n  OSC 9;4 Terminal Progress Bar: {badge} ({_value}%)\n\n" +
            $"  {bar}\n\n" +
            "  1: Default • 2: Indeterminate • 3: Warning • 4: Error • q: quit\n" +
            Subtle.Render("  (OSC 9;4 updates the terminal tab/taskbar in Windows Terminal, Ghostty, WezTerm, etc.)\n");

        return new View(content)
        {
            ProgressBar = new ProgressBar(_state, _value),
        };
    }
}
