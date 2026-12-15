namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class SetWindowTitleExample : IModel
{
    private int _ticks;

    private sealed record TitleTickMsg : IMsg;
    private static Cmd NextTick() => Tea.Tick(TimeSpan.FromSeconds(1), _ => new TitleTickMsg());

    public Cmd? Init() => NextTick();

    public (IModel Model, Cmd? Command) Update(IMsg msg) => msg switch
    {
        KeyPressMsg kp when kp.Matches("q", "ctrl+c", "esc") => (this, Tea.Quit),
        TitleTickMsg => Advance(),
        _ => (this, null),
    };

    private (IModel, Cmd?) Advance()
    {
        _ticks++;
        return (this, NextTick());
    }

    public View View() => new($"\n  Look at your terminal tab/window title! (tick #{_ticks})\n\n  Press q to quit.\n")
    {
        WindowTitle = $"DotCharm.BubbleTea • Tick #{_ticks}",
    };
}
