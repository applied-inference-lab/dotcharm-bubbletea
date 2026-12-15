using DotCharm.Harmonica;
using DotCharm.Lipgloss;
using L = DotCharm.Lipgloss.Lipgloss;

namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class EyesExample : IModel
{
    private double _openness = 1.0;
    private double _velocity;
    private double _target = 1.0;
    private int _frame;
    private readonly Spring _spring = new(1.0 / 60.0, 10.0, 0.7);

    private sealed record EyeTickMsg : IMsg;
    private static Cmd NextFrame() => Tea.Tick(TimeSpan.FromMilliseconds(16), _ => new EyeTickMsg());

    public Cmd? Init() => NextFrame();

    public (IModel Model, Cmd? Command) Update(IMsg msg)
    {
        if (msg is KeyPressMsg kp && kp.Matches("q", "ctrl+c", "esc"))
            return (this, Tea.Quit);

        if (msg is EyeTickMsg)
        {
            _frame++;
            if (_frame % 150 == 0) _target = 0.0;
            else if (_frame % 150 == 12) _target = 1.0;

            (_openness, _velocity) = _spring.Update(_openness, _velocity, _target);
            return (this, NextFrame());
        }

        return (this, null);
    }

    public View View()
    {
        int height = Math.Clamp((int)Math.Round(_openness * 5), 1, 5);
        string eyeRow = height == 1 ? " ─────── " : " │  ●  │ ";
        string top = " ╭─────╮ ";
        string bot = " ╰─────╯ ";

        var lines = new List<string>();
        if (height > 1) lines.Add($"{top}   {top}");
        for (int i = 0; i < height; i++)
            lines.Add($"{eyeRow}   {eyeRow}");
        if (height > 1) lines.Add($"{bot}   {bot}");

        string art = L.NewStyle().Foreground(L.Color("#F5E0DC")).Bold().Render(string.Join('\n', lines));
        return new View($"\n\n{art}\n\n  Blinking via DotCharm.Harmonica spring • q to quit")
        {
            AltScreen = true,
        };
    }
}
