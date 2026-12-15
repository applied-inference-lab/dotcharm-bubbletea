using DotCharm.BubbleTea;
using DotCharm.Lipgloss;
using L = DotCharm.Lipgloss.Lipgloss;

Tea.NewProgram(new AltScreenModel()).Run();

sealed record AltScreenModel(bool AltScreen = false, bool Quitting = false, bool Suspending = false) : IModel
{
    private static readonly Style KeywordStyle = L.NewStyle().Foreground(L.Color("204")).Background(L.Color("235"));
    private static readonly Style HelpStyle = L.NewStyle().Foreground(L.Color("241"));

    public Cmd? Init() => null;

    public (IModel Model, Cmd? Command) Update(IMsg msg) => msg switch
    {
        ResumeMsg => (this with { Suspending = false }, null),
        KeyPressMsg kp when kp.Matches("q", "ctrl+c", "esc") => (this with { Quitting = true }, Tea.Quit),
        KeyPressMsg kp when kp.Matches("ctrl+z") => (this with { Suspending = true }, Tea.Suspend),
        KeyPressMsg kp when kp.Matches("space") => (this with { AltScreen = !AltScreen }, null),
        _ => (this, null),
    };

    public View View()
    {
        if (Suspending)
            return new View("") { AltScreen = AltScreen };

        if (Quitting)
            return new View("Bye!\n") { AltScreen = AltScreen };

        string mode = AltScreen ? " altscreen mode " : " inline mode ";
        string content =
            $"\n\n  You're in {KeywordStyle.Render(mode)}\n\n\n" +
            HelpStyle.Render("  space: switch modes • ctrl-z: suspend • q: exit\n");

        return new View(content) { AltScreen = AltScreen };
    }
}
