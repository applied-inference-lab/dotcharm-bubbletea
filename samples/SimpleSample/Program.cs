using DotCharm.BubbleTea;

Tea.NewProgram(new CountdownModel(5)).Run();

sealed record TickMsg(DateTimeOffset Time) : IMsg;

sealed record CountdownModel(int SecondsLeft) : IModel
{
    private static Cmd DoTick() => Tea.Tick(TimeSpan.FromSeconds(1), static t => new TickMsg(t));

    public Cmd? Init() => DoTick();

    public (IModel Model, Cmd? Command) Update(IMsg msg) => msg switch
    {
        KeyPressMsg kp when kp.Matches("ctrl+c", "q") => (this, Tea.Quit),
        KeyPressMsg kp when kp.Matches("ctrl+z") => (this, Tea.Suspend),
        TickMsg => SecondsLeft <= 1
            ? (this with { SecondsLeft = 0 }, Tea.Quit)
            : (this with { SecondsLeft = SecondsLeft - 1 }, DoTick()),
        _ => (this, null),
    };

    public View View() => Tea.NewView(
        $"Hi. This program will exit in {SecondsLeft} seconds.\n\n" +
        "To quit sooner press ctrl-c, or press ctrl-z to suspend...\n");
}
