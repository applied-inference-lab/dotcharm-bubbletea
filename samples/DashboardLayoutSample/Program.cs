using DotCharm.BubbleTea;
using DotCharm.Lipgloss;
using DotCharm.Lipgloss.List;
using DotCharm.Lipgloss.Table;
using L = DotCharm.Lipgloss.Lipgloss;

Tea.NewProgram(new DashboardModel()).Run();

sealed class DashboardModel : IModel
{
    private int _width = 80;
    private int _height = 24;
    private int _selectedRow;
    private string _lastMouse = "Move or click the mouse";

    private static readonly string[][] Rows =
    [
        ["DotCharm.Harmonica", "1.0.0", "NuGet Live"],
        ["DotCharm.Lipgloss",  "1.0.0", "NuGet Live"],
        ["DotCharm.BubbleTea", "1.0.0", "Parity Ready"],
    ];

    public Cmd? Init() => null;

    public (IModel Model, Cmd? Command) Update(IMsg msg)
    {
        switch (msg)
        {
            case WindowSizeMsg ws:
                _width = ws.Width;
                _height = ws.Height;
                return (this, null);

            case IMouseMsg m:
                _lastMouse = m.String();
                return (this, null);

            case KeyPressMsg kp when kp.Matches("up", "k"):
                _selectedRow = Math.Max(0, _selectedRow - 1);
                return (this, null);

            case KeyPressMsg kp when kp.Matches("down", "j"):
                _selectedRow = Math.Min(Rows.Length - 1, _selectedRow + 1);
                return (this, null);

            case KeyPressMsg kp when kp.Matches("enter"):
                return (this, Tea.Println($"Selected package: {Rows[_selectedRow][0]} ({Rows[_selectedRow][1]})"));

            case KeyPressMsg kp when kp.Matches("q", "ctrl+c", "esc"):
                return (this, Tea.Quit);

            default:
                return (this, null);
        }
    }

    public View View()
    {
        var table = Table.New()
            .Border(L.RoundedBorder())
            .Headers("PACKAGE", "VERSION", "STATUS")
            .Rows(Rows)
            .StyleFunc((row, col) =>
            {
                if (row == Table.HeaderRow)
                    return L.NewStyle().Bold().Foreground(L.Color("#FAFAFA")).Background(L.Color("#7D56F4")).Padding(0, 1);
                if (row == _selectedRow)
                    return L.NewStyle().Bold().Foreground(L.Color("#FF75B5")).Padding(0, 1);
                return L.NewStyle().Padding(0, 1);
            });

        var features = List.New(
            "Elm Architecture (Init/Update/View)",
            "Declarative View v2 (AltScreen, Title, Mouse)",
            "VT / Kitty / SGR Mouse Input Decoder",
            "Synchronized Differential Renderer");

        var sidePanel = L.NewStyle()
            .Border(L.RoundedBorder())
            .BorderForeground(L.Color("#5A56E0"))
            .Padding(0, 1)
            .Render(L.NewStyle().Bold().Render("Bubble Tea v2 Features") + "\n" + features.Render());

        var mainRow = L.JoinHorizontal(DotCharm.Lipgloss.Position.Top, table.Render(), "  ", sidePanel);
        var footer = L.NewStyle().Foreground(L.Color("241")).Render(
            $"Window: {_width}x{_height} • Mouse: {_lastMouse} • j/k: select • enter: log • q: quit");

        return new View(mainRow + "\n\n" + footer)
        {
            MouseMode = MouseMode.AllMotion,
            WindowTitle = "DotCharm.BubbleTea Dashboard",
        };
    }
}
