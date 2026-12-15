using DotCharm.Lipgloss;
using L = DotCharm.Lipgloss.Lipgloss;

namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class ClickableExample : IModel
{
    private int _clicks;
    private bool _hovering;

    private sealed record ButtonClickedMsg : IMsg;
    private sealed record ButtonHoverMsg(bool Hovering) : IMsg;

    public Cmd? Init() => null;

    public (IModel Model, Cmd? Command) Update(IMsg msg) => msg switch
    {
        KeyPressMsg kp when kp.Matches("q", "ctrl+c", "esc") => (this, Tea.Quit),
        ButtonClickedMsg => Click(),
        ButtonHoverMsg h => Hover(h.Hovering),
        _ => (this, null),
    };

    private (IModel, Cmd?) Click() { _clicks++; return (this, null); }
    private (IModel, Cmd?) Hover(bool h) { _hovering = h; return (this, null); }

    public View View()
    {
        var btnStyle = L.NewStyle()
            .Bold()
            .Padding(1, 3)
            .MarginLeft(2)
            .Foreground(L.Color("#FAFAFA"))
            .Background(L.Color(_hovering ? "#FF75B5" : "#7D56F4"));

        string btn = btnStyle.Render($"Click Me! ({_clicks})");
        string content = $"\n{btn}\n\n  Move or click the button with your mouse! (q to quit)\n";

        return new View(content)
        {
            MouseMode = MouseMode.AllMotion,
            OnMouse = m =>
            {
                var mouse = m.Mouse();
                bool inside = mouse.Y is >= 1 and <= 3 && mouse.X is >= 2 and <= 24;
                if (m is MouseClickMsg && inside && mouse.Button == MouseButton.Left)
                    return () => new ButtonClickedMsg();
                if (m is MouseMotionMsg)
                    return () => new ButtonHoverMsg(inside);
                return null;
            },
        };
    }
}
