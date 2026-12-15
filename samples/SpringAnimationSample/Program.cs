using DotCharm.BubbleTea;
using DotCharm.Harmonica;
using DotCharm.Lipgloss;
using L = DotCharm.Lipgloss.Lipgloss;

Tea.NewProgram(new SpringModel()).Run();

sealed record FrameTickMsg(DateTimeOffset Time) : IMsg;

sealed class SpringModel : IModel
{
    private const int TrackWidth = 44;
    private double _position;
    private double _velocity;
    private double _target = TrackWidth - 1;
    private double _damping = 0.35;
    private double _frequency = 6.0;
    private Spring _spring = new(Harmonica.Fps(60), 6.0, 0.35);

    private static readonly Style TitleStyle = L.NewStyle().Bold().Foreground(L.Color("#FAFAFA")).Background(L.Color("#7D56F4")).Padding(0, 1);
    private static readonly Style BoxStyle = L.NewStyle().Border(L.RoundedBorder()).BorderForeground(L.Color("#7D56F4")).Padding(1, 2);
    private static readonly Style HelpStyle = L.NewStyle().Foreground(L.Color("241"));

    private static Cmd NextFrame() => Tea.Tick(TimeSpan.FromMilliseconds(16), static t => new FrameTickMsg(t));

    public Cmd? Init() => NextFrame();

    public (IModel Model, Cmd? Command) Update(IMsg msg)
    {
        switch (msg)
        {
            case KeyPressMsg kp when kp.Matches("q", "ctrl+c", "esc"):
                return (this, Tea.Quit);

            case KeyPressMsg kp when kp.Matches("space"):
                _target = _target > TrackWidth / 2.0 ? 0 : TrackWidth - 1;
                return (this, null);

            case KeyPressMsg kp when kp.Matches("up"):
                _damping = Math.Min(1.2, _damping + 0.05);
                _spring = new Spring(Harmonica.Fps(60), _frequency, _damping);
                return (this, null);

            case KeyPressMsg kp when kp.Matches("down"):
                _damping = Math.Max(0.1, _damping - 0.05);
                _spring = new Spring(Harmonica.Fps(60), _frequency, _damping);
                return (this, null);

            case FrameTickMsg:
                (_position, _velocity) = _spring.Update(_position, _velocity, _target);
                return (this, NextFrame());

            default:
                return (this, null);
        }
    }

    public View View()
    {
        int clamped = Math.Clamp((int)Math.Round(_position), 0, TrackWidth - 1);
        var track = new string('─', clamped) + "●" + new string('─', TrackWidth - 1 - clamped);
        var ballStyled = L.NewStyle().Foreground(L.Color("#FF5F87")).Bold().Render(track);

        string body =
            $"{TitleStyle.Render("DotCharm.BubbleTea + Harmonica + Lipgloss")}\n\n" +
            $"  {ballStyled}\n\n" +
            $"  Position: {_position,6:F2}   Velocity: {_velocity,7:F2}   Damping: {_damping:F2}\n\n" +
            HelpStyle.Render("  space: flip target • up/down: damping • q: quit");

        return new View(BoxStyle.Render(body))
        {
            WindowTitle = "DotCharm Spring Animation",
        };
    }
}
