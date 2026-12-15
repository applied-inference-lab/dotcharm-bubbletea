using System.Net.Http;

namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class HttpExample : IModel
{
    private const string Url = "https://charm.sh/";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    private int _status;
    private string? _error;

    private sealed record StatusMsg(int Code) : IMsg;
    private sealed record ErrMsg(string Message) : IMsg;

    public Cmd? Init() => Tea.RunAsync(async () =>
    {
        try
        {
            using var resp = await Http.GetAsync(Url);
            return new StatusMsg((int)resp.StatusCode);
        }
        catch (Exception ex)
        {
            return new ErrMsg(ex.Message);
        }
    });

    public (IModel Model, Cmd? Command) Update(IMsg msg) => msg switch
    {
        KeyPressMsg kp when kp.Matches("q", "ctrl+c", "esc") => (this, Tea.Quit),
        StatusMsg s => SetStatus(s.Code),
        ErrMsg e => SetError(e.Message),
        _ => (this, null),
    };

    private (IModel, Cmd?) SetStatus(int code) { _status = code; return (this, Tea.Quit); }
    private (IModel, Cmd?) SetError(string err) { _error = err; return (this, Tea.Quit); }

    public View View()
    {
        if (_error is not null)
            return $"\nSomething went wrong: {_error}\n";
        if (_status != 0)
            return $"\nChecking {Url} ... {_status} OK\n";
        return $"\nChecking {Url} ...\n";
    }
}
