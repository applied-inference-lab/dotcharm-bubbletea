using DotCharm.Lipgloss;
using L = DotCharm.Lipgloss.Lipgloss;

namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class TabsExample : IModel
{
    private static readonly string[] TabNames = ["Lipgloss", "BubbleTea", "Harmonica", "Bubbles"];
    private static readonly string[] TabBodies =
    [
        "Declarative terminal styling, borders, tables, lists, trees, and CIELAB gradients.",
        "The Elm Architecture TUI runtime for .NET 11 with declarative View v2 and Stream rendering.",
        "Damped harmonic springs and 2D/3D projectile kinematics for smooth 60 FPS terminal motion.",
        "Reusable TUI components (coming next to the DotCharm ecosystem!).",
    ];

    private int _activeTab;

    public Cmd? Init() => null;

    public (IModel Model, Cmd? Command) Update(IMsg msg) => msg switch
    {
        KeyPressMsg kp when kp.Matches("q", "ctrl+c", "esc") => (this, Tea.Quit),
        KeyPressMsg kp when kp.Matches("right", "l", "tab") => Move(1),
        KeyPressMsg kp when kp.Matches("left", "h", "shift+tab") => Move(-1),
        _ => (this, null),
    };

    private (IModel, Cmd?) Move(int delta)
    {
        _activeTab = (_activeTab + delta + TabNames.Length) % TabNames.Length;
        return (this, null);
    }

    public View View()
    {
        var activeStyle = L.NewStyle().Bold().Foreground(L.Color("#FAFAFA")).Background(L.Color("#7D56F4")).Padding(0, 2);
        var inactiveStyle = L.NewStyle().Foreground(L.Color("245")).Border(L.RoundedBorder()).Padding(0, 1);

        var renderedTabs = TabNames.Select((name, idx) =>
            idx == _activeTab ? activeStyle.Render(name) : inactiveStyle.Render(name)).ToArray();

        string header = L.JoinHorizontal(DotCharm.Lipgloss.Position.Center, renderedTabs);
        string body = L.NewStyle()
            .Border(L.RoundedBorder())
            .BorderForeground(L.Color("#7D56F4"))
            .Width(64)
            .Padding(1, 2)
            .Render(TabBodies[_activeTab]);

        return $"\n{header}\n{body}\n\n  ←/→ or tab: switch tabs • q: quit\n";
    }
}
