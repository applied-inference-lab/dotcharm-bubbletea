namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class CursorStyleExample : IModel
{
    private CursorShape _shape = CursorShape.Block;
    private bool _blink = true;
    private string _text = "Hello";

    public Cmd? Init() => null;

    public (IModel Model, Cmd? Command) Update(IMsg msg)
    {
        if (msg is not KeyPressMsg kp)
            return (this, null);

        if (kp.Matches("q", "ctrl+c", "esc"))
            return (this, Tea.Quit);
        if (kp.Matches("tab"))
            _shape = (CursorShape)(((int)_shape + 1) % 3);
        else if (kp.Matches("b"))
            _blink = !_blink;
        else if (kp.Code == KeyCode.Backspace && _text.Length > 0)
            _text = _text[..^1];
        else if (!string.IsNullOrEmpty(kp.Text))
            _text += kp.Text;

        return (this, null);
    }

    public View View() => new($"\n  Shape: {_shape} (tab) • Blink: {_blink} (b)\n\n  > {_text}\n\n  esc/q to quit.")
    {
        Cursor = new Cursor(X: 4 + _text.Length, Y: 3)
        {
            Shape = _shape,
            Blink = _blink,
        },
    };
}
