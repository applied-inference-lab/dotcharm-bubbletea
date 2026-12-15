using DotCharm.Lipgloss;
using L = DotCharm.Lipgloss.Lipgloss;

namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class PreventQuitExample : IModel
{
    private string _text = "";
    private bool _hasChanges;
    private bool _quitting;

    private static readonly Style PromptStyle = L.NewStyle().Foreground(L.Color("11")).Bold();
    private static readonly Style DimStyle = L.NewStyle().Foreground(L.Color("241"));

    public Cmd? Init() => null;

    public (IModel Model, Cmd? Command) Update(IMsg msg)
    {
        if (msg is not KeyPressMsg kp)
            return (this, null);

        if (_quitting)
        {
            if (kp.Matches("y"))
                return (this, Tea.Quit);
            _quitting = false;
            return (this, null);
        }

        if (kp.Matches("ctrl+c", "esc"))
        {
            if (_hasChanges)
            {
                _quitting = true;
                return (this, null);
            }
            return (this, Tea.Quit);
        }

        if (kp.Code == KeyCode.Backspace && _text.Length > 0)
        {
            _text = _text[..^1];
            _hasChanges = _text.Length > 0;
        }
        else if (!string.IsNullOrEmpty(kp.Text))
        {
            _text += kp.Text;
            _hasChanges = true;
        }

        return (this, null);
    }

    public View View()
    {
        string prompt = _quitting
            ? PromptStyle.Render("You have unsaved changes. Quit anyway? (y/n)")
            : DimStyle.Render("Type something. Press esc or ctrl+c to quit.");

        return $"\n  Draft: {_text}_\n\n  {prompt}\n";
    }
}
