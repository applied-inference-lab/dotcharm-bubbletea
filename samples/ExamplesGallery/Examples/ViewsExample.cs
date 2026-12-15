using DotCharm.Lipgloss;
using L = DotCharm.Lipgloss.Lipgloss;

namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class ViewsExample : IModel
{
    private int _choice;
    private bool _chosen;
    private int _ticks = 10;
    private double _progress;
    private bool _loaded;

    private static readonly string[] Tasks = ["Plant carrots", "Go to the market", "Read something", "See friends"];
    private static readonly Style Subtle = L.NewStyle().Foreground(L.Color("241"));
    private static readonly Style Checkbox = L.NewStyle().Foreground(L.Color("212")).Bold();

    private sealed record FrameMsg : IMsg;
    private sealed record TickMsg : IMsg;

    private static Cmd Frame() => Tea.Tick(TimeSpan.FromMilliseconds(16), _ => new FrameMsg());
    private static Cmd Tick() => Tea.Tick(TimeSpan.FromSeconds(1), _ => new TickMsg());

    public Cmd? Init() => Tick();

    public (IModel Model, Cmd? Command) Update(IMsg msg)
    {
        if (msg is KeyPressMsg kp)
        {
            if (kp.Matches("q", "ctrl+c", "esc"))
                return (this, Tea.Quit);

            if (!_chosen)
            {
                if (kp.Matches("j", "down")) _choice = (_choice + 1) % Tasks.Length;
                else if (kp.Matches("k", "up")) _choice = (_choice - 1 + Tasks.Length) % Tasks.Length;
                else if (kp.Matches("enter"))
                {
                    _chosen = true;
                    return (this, Frame());
                }
            }
        }
        else if (msg is TickMsg)
        {
            if (_ticks <= 1)
                return (this, Tea.Quit);
            _ticks--;
            return (this, Tick());
        }
        else if (msg is FrameMsg && _chosen && !_loaded)
        {
            _progress = Math.Min(1.0, _progress + 0.02);
            if (_progress >= 1.0)
            {
                _loaded = true;
                _ticks = 3;
                return (this, Tick());
            }
            return (this, Frame());
        }

        return (this, null);
    }

    public View View()
    {
        if (!_chosen)
        {
            var items = string.Join('\n', Tasks.Select((t, i) =>
                i == _choice ? Checkbox.Render($"[x] {t}") : $"[ ] {t}"));
            return $"\n  What to do today?\n\n{items}\n\n  " +
                   Subtle.Render($"j/k: select • enter: choose • exiting in {_ticks}s • q: quit\n");
        }

        int width = 36;
        int filled = (int)Math.Round(_progress * width);
        string bar = L.NewStyle().Foreground(L.Color("#FF75B5")).Render(new string('█', filled)) +
                     Subtle.Render(new string('░', width - filled));
        string status = _loaded ? $"Done! Exiting in {_ticks}s..." : $"{(int)(_progress * 100)}%";

        return $"\n  {Tasks[_choice]}?\n\n  {bar} {status}\n";
    }
}
