using DotCharm.Lipgloss;
using L = DotCharm.Lipgloss.Lipgloss;

namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class SetTerminalColorExample : IModel
{
    private int _preset;
    private static readonly (string Name, ITerminalColor? Bg, ITerminalColor? Fg)[] Presets =
    [
        ("Default", null, null),
        ("Midnight Violet", L.Color("#1E1B2E"), L.Color("#F4EFFA")),
        ("Solarized Dark", L.Color("#002B36"), L.Color("#93A1A1")),
        ("Forest", L.Color("#0F2419"), L.Color("#D8F3DC")),
    ];

    public Cmd? Init() => null;

    public (IModel Model, Cmd? Command) Update(IMsg msg) => msg switch
    {
        KeyPressMsg kp when kp.Matches("q", "ctrl+c", "esc") => (this, Tea.Quit),
        KeyPressMsg kp when kp.Matches("space", "right", "enter") => NextPreset(),
        _ => (this, null),
    };

    private (IModel, Cmd?) NextPreset()
    {
        _preset = (_preset + 1) % Presets.Length;
        return (this, null);
    }

    public View View()
    {
        var (name, bg, fg) = Presets[_preset];
        return new View($"\n  Terminal Theme: {name}\n\n  Press space to cycle OSC 10/11 colors, q to quit.\n")
        {
            BackgroundColor = bg,
            ForegroundColor = fg,
        };
    }
}
