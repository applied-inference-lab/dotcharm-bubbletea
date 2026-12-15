namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class RealtimeExample : IModel
{
    private static readonly string[] Frames = ["⠋", "⠙", "⠹", "⠸", "⠼", "⠴", "⠦", "⠧", "⠇", "⠏"];
    private int _spinnerIdx;
    private int _responses;

    private sealed record SpinMsg : IMsg;
    private sealed record ActivityMsg : IMsg;

    private static Cmd SpinTick() => Tea.Tick(TimeSpan.FromMilliseconds(80), _ => new SpinMsg());
    private static Cmd ActivityTick() => Tea.Tick(TimeSpan.FromMilliseconds(650), _ => new ActivityMsg());

    public Cmd? Init() => Tea.Batch(SpinTick(), ActivityTick());

    public (IModel Model, Cmd? Command) Update(IMsg msg) => msg switch
    {
        KeyPressMsg kp when kp.Matches("q", "ctrl+c", "esc") => (this, Tea.Quit),
        SpinMsg => NextSpin(),
        ActivityMsg => NextActivity(),
        _ => (this, null),
    };

    private (IModel, Cmd?) NextSpin()
    {
        _spinnerIdx = (_spinnerIdx + 1) % Frames.Length;
        return (this, SpinTick());
    }

    private (IModel, Cmd?) NextActivity()
    {
        _responses++;
        return (this, ActivityTick());
    }

    public View View() =>
        $"\n  {Frames[_spinnerIdx]} Events received: {_responses}\n\n  Press any key (q/esc) to exit.\n";
}
