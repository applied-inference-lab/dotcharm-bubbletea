namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class WindowSizeExample : IModel
{
    private int _width = 80;
    private int _height = 24;

    public Cmd? Init() => Tea.WindowSize();

    public (IModel Model, Cmd? Command) Update(IMsg msg) => msg switch
    {
        WindowSizeMsg ws => SetSize(ws.Width, ws.Height),
        KeyPressMsg kp when kp.Matches(" ", "enter") => (this, Tea.WindowSize()),
        KeyPressMsg kp when kp.Matches("q", "ctrl+c", "esc") => (this, Tea.Quit),
        _ => (this, null),
    };

    private (IModel, Cmd?) SetSize(int w, int h)
    {
        _width = w;
        _height = h;
        return (this, null);
    }

    public View View() =>
        $"\n  Terminal Size: {_width} columns × {_height} rows\n\n" +
        "  Resize your terminal window or press space to query size. Press q to quit.\n";
}
