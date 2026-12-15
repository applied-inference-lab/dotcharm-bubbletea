namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class ProgressBarExample : IModel
{
    private int _value;
    private ProgressBarState _state = ProgressBarState.Default;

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

    public View View() => new(
        $"\n  OSC 9;4 Terminal Progress Bar: {_state} ({_value}%)\n\n" +
        "  1: Default • 2: Indeterminate • 3: Warning • 4: Error • q: quit\n")
    {
        ProgressBar = new ProgressBar(_state, _value),
    };
}
