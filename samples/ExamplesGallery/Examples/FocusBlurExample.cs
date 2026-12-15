using DotCharm.Lipgloss;
using L = DotCharm.Lipgloss.Lipgloss;

namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class FocusBlurExample : IModel
{
    private bool _focused = true;
    private bool _reporting = true;
    private int _focusCount;
    private int _blurCount;
    private string _lastEvent = "Waiting for terminal focus/blur event...";

    private static readonly Style FocusedBadge = L.NewStyle().Bold().Foreground(L.Color("#1E1E2E")).Background(L.Color("#A6E3A1")).Padding(0, 1);
    private static readonly Style BlurredBadge = L.NewStyle().Bold().Foreground(L.Color("#1E1E2E")).Background(L.Color("#F9E2AF")).Padding(0, 1);
    private static readonly Style DimStyle = L.NewStyle().Foreground(L.Color("241"));

    public Cmd? Init() => null;

    public (IModel Model, Cmd? Command) Update(IMsg msg) => msg switch
    {
        FocusMsg => RecordFocus(true),
        BlurMsg => RecordFocus(false),
        KeyPressMsg kp when kp.Matches("t") => ToggleReporting(),
        KeyPressMsg kp when kp.Matches("q", "ctrl+c", "esc") => (this, Tea.Quit),
        _ => (this, null),
    };

    private (IModel, Cmd?) RecordFocus(bool focused)
    {
        _focused = focused;
        if (focused) _focusCount++;
        else _blurCount++;
        _lastEvent = $"{(focused ? "FocusMsg" : "BlurMsg")} at {DateTime.Now:HH:mm:ss}";
        return (this, null);
    }

    private (IModel, Cmd?) ToggleReporting()
    {
        _reporting = !_reporting;
        return (this, null);
    }

    public View View()
    {
        string badge = _focused ? FocusedBadge.Render("FOCUSED") : BlurredBadge.Render("BLURRED");
        string content =
            $"\n  Terminal State: {badge}\n\n" +
            $"  Focus events: {_focusCount}  •  Blur events: {_blurCount}\n" +
            $"  Last event:   {_lastEvent}\n\n" +
            DimStyle.Render("  Click outside this terminal window and back in to trigger FocusMsg/BlurMsg.") + "\n" +
            DimStyle.Render($"  Reporting: {(_reporting ? "enabled" : "disabled")} (t: toggle • q: quit)") + "\n";

        return new View(content)
        {
            ReportFocus = _reporting,
        };
    }
}
