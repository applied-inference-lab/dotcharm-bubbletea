namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class SequenceExample : IModel
{
    private bool _done;
    private sealed record SequenceDoneMsg : IMsg;

    public Cmd? Init() => Tea.Sequence(
        Tea.Batch(
            Tea.Println("A (batched)"),
            Tea.Println("B (batched)"),
            Tea.Println("C (batched)")),
        Tea.Println("Z (after batch in sequence)"),
        () => new SequenceDoneMsg());

    public (IModel Model, Cmd? Command) Update(IMsg msg) => msg switch
    {
        SequenceDoneMsg => MarkDone(),
        KeyPressMsg => (this, Tea.Quit),
        _ => (this, null),
    };

    private (IModel, Cmd?) MarkDone() { _done = true; return (this, null); }

    public View View() => _done
        ? "\n  Sequence & Batch complete! Press any key to return.\n"
        : "\n  Running Tea.Sequence + Tea.Batch...\n";
}
