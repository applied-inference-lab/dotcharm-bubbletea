namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class PrintKeyExample : IModel
{
    private string _lastKey = "Press any key (or paste text)...";

    public Cmd? Init() => null;

    public (IModel Model, Cmd? Command) Update(IMsg msg) => msg switch
    {
        KeyPressMsg kp when kp.Matches("ctrl+c", "esc") => (this, Tea.Quit),
        KeyPressMsg kp => Log($"KeyPress: '{kp}' (code=0x{kp.Code:X}, mod={kp.Mod})"),
        KeyReleaseMsg kr => Log($"KeyRelease: '{kr}'"),
        PasteMsg p => Log($"Paste ({p.Content.Length} chars): {p.Content}"),
        _ => (this, null),
    };

    private (IModel, Cmd?) Log(string text)
    {
        _lastKey = text;
        return (this, Tea.Println(text));
    }

    public View View() => $"\n  {_lastKey}\n\n  Press esc or ctrl+c to quit.\n";
}
