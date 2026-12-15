namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class SequenceExample : IModel
{
    public Cmd? Init() => Tea.Sequence(
        Tea.Batch(
            Tea.Println("A (batched)"),
            Tea.Println("B (batched)"),
            Tea.Println("C (batched)")),
        Tea.Println("Z (after batch in sequence)"),
        Tea.Tick(TimeSpan.FromMilliseconds(200), _ => Tea.Quit()));

    public (IModel Model, Cmd? Command) Update(IMsg msg) => msg switch
    {
        KeyPressMsg kp when kp.Matches("q", "ctrl+c") => (this, Tea.Quit),
        _ => (this, null),
    };

    public View View() => "Running Tea.Sequence + Tea.Batch...\n";
}
