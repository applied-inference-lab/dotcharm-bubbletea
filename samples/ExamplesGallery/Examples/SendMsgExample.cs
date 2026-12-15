namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class SendMsgExample : IModel
{
    private readonly List<string> _foodLog = [];
    private int _idx;
    private static readonly string[] Foods = ["taco", "ramen", "dumplings", "boba", "matcha"];

    private sealed record FoodMsg(string Food) : IMsg;

    private Cmd NextFood() => Tea.Tick(TimeSpan.FromMilliseconds(500), _ =>
    {
        var food = Foods[_idx % Foods.Length];
        _idx++;
        return new FoodMsg(food);
    });

    public Cmd? Init() => NextFood();

    public (IModel Model, Cmd? Command) Update(IMsg msg)
    {
        switch (msg)
        {
            case KeyPressMsg kp when kp.Matches("q", "ctrl+c", "esc"):
                return (this, Tea.Quit);

            case FoodMsg f:
                _foodLog.Add($"🍕 Ate {f.Food} at {DateTime.Now:HH:mm:ss}");
                if (_foodLog.Count > 6)
                    _foodLog.RemoveAt(0);
                return (this, NextFood());

            default:
                return (this, null);
        }
    }

    public View View() =>
        "\n  Eating food every 500ms...\n\n  " +
        string.Join("\n  ", _foodLog) +
        "\n\n  Press q to quit.\n";
}
