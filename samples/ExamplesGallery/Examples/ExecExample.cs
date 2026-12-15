using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

public sealed class ExecExample : IModel
{
    private string _status = "Press 'e' to run an external shell command, or 'q' to quit.";

    private sealed record ExecFinishedMsg(Exception? Error) : IMsg;

    public Cmd? Init() => null;

    public (IModel Model, Cmd? Command) Update(IMsg msg) => msg switch
    {
        KeyPressMsg kp when kp.Matches("q", "ctrl+c", "esc") => (this, Tea.Quit),
        KeyPressMsg kp when kp.Matches("e") => (this, RunExternalCommand()),
        ExecFinishedMsg ef => SetResult(ef.Error),
        _ => (this, null),
    };

    private (IModel, Cmd?) SetResult(Exception? err)
    {
        _status = err is null
            ? "External command finished cleanly! Press 'e' to run again or 'q' to quit."
            : $"External command failed: {err.Message}";
        return (this, null);
    }

    private static Cmd RunExternalCommand()
    {
        var psi = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? new ProcessStartInfo("cmd", "/c echo Hello from external process! && timeout /t 2 >nul") { UseShellExecute = false }
            : new ProcessStartInfo("sh", "-c \"echo 'Hello from external process!' && sleep 2\"") { UseShellExecute = false };

        return Tea.ExecProcess(psi, err => new ExecFinishedMsg(err));
    }

    public View View() => $"\n  {_status}\n";
}
