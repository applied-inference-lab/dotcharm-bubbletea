namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class ResultExample : IModel
{
    private static readonly string[] Choices = ["Taro", "Coffee", "Lychee", "Matcha"];
    private int _cursor;
    private string? _choice;

    public Cmd? Init() => null;

    public (IModel Model, Cmd? Command) Update(IMsg msg)
    {
        if (_choice is not null)
            return msg is KeyPressMsg ? (this, Tea.Quit) : (this, null);

        return msg switch
        {
            KeyPressMsg kp when kp.Matches("q", "ctrl+c", "esc") => (this, Tea.Quit),
            KeyPressMsg kp when kp.Matches("up", "k") => Move(-1),
            KeyPressMsg kp when kp.Matches("down", "j") => Move(1),
            KeyPressMsg kp when kp.Matches("enter") => Choose(),
            _ => (this, null),
        };
    }

    private (IModel, Cmd?) Move(int delta)
    {
        _cursor = (_cursor + delta + Choices.Length) % Choices.Length;
        return (this, null);
    }

    private (IModel, Cmd?) Choose()
    {
        _choice = Choices[_cursor];
        return (this, null);
    }

    public View View()
    {
        if (_choice is not null)
            return $"\n  ---\n  You chose {_choice}!\n\n  Press any key to return.\n";

        var lines = Choices.Select((c, i) => i == _cursor ? $"(•) {c}" : $"( ) {c}");
        return "What kind of Bubble Tea would you like to order?\n\n" +
               string.Join('\n', lines) +
               "\n\n(press enter to select, q to quit)\n";
    }
}
