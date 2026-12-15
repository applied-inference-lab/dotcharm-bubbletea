namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class VanishExample : IModel
{
    private bool _quitting;

    public Cmd? Init() => null;

    public (IModel Model, Cmd? Command) Update(IMsg msg)
    {
        if (msg is KeyPressMsg)
        {
            _quitting = true;
            return (this, Tea.Quit);
        }
        return (this, null);
    }

    public View View() => _quitting
        ? ""
        : "\n  Press any key to quit — this view will vanish cleanly!\n";
}
