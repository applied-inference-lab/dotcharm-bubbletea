namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class FocusBlurExample : IModel
{
    private bool _focused = true;
    private bool _reporting = true;

    public Cmd? Init() => null;

    public (IModel Model, Cmd? Command) Update(IMsg msg) => msg switch
    {
        FocusMsg => SetFocus(true),
        BlurMsg => SetFocus(false),
        KeyPressMsg kp when kp.Matches("t") => ToggleReporting(),
        KeyPressMsg kp when kp.Matches("q", "ctrl+c", "esc") => (this, Tea.Quit),
        _ => (this, null),
    };

    private (IModel, Cmd?) SetFocus(bool focused) { _focused = focused; return (this, null); }
    private (IModel, Cmd?) ToggleReporting() { _reporting = !_reporting; return (this, null); }

    public View View()
    {
        string state = _focused ? "This window is in focus!" : "This window is blurred (out of focus).";
        return new View($"\n  {state}\n\n  Reporting: {(_reporting ? "enabled" : "disabled")} (t: toggle, q: quit)\n")
        {
            ReportFocus = _reporting,
        };
    }
}
