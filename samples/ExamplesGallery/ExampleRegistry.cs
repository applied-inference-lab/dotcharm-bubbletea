using DotCharm.BubbleTea.ExamplesGallery.Examples;

namespace DotCharm.BubbleTea.ExamplesGallery;

public static class ExampleRegistry
{
    public static IReadOnlyList<ExampleEntry> All { get; } =
    [
        new("http", "Async", "Async HTTP GET via Tea.RunAsync", () => new HttpExample()),
        new("exec", "Lifecycle", "Release terminal to run an external process (Tea.ExecProcess)", () => new ExecExample()),
        new("prevent-quit", "Lifecycle", "Confirm before quitting when unsaved changes exist", () => new PreventQuitExample()),
        new("sequence", "Commands", "Ordered Tea.Sequence + concurrent Tea.Batch + Tea.Println", () => new SequenceExample()),
        new("realtime", "Commands", "Concurrent spinner and background activity ticks", () => new RealtimeExample()),
        new("vanish", "Lifecycle", "Clear the view on exit so nothing remains in scrollback", () => new VanishExample()),
        new("result", "Lifecycle", "Interactive selection list returning a final choice", () => new ResultExample()),
        new("send-msg", "Commands", "Periodic message feed with scrolling history", () => new SendMsgExample()),
        new("print-key", "Input", "Inspect every KeyPressMsg, KeyReleaseMsg, and PasteMsg", () => new PrintKeyExample()),
        new("focus-blur", "Terminal", "Track terminal FocusMsg and BlurMsg events", () => new FocusBlurExample()),
        new("cursor-style", "Terminal", "Cycle CursorShape (Block/Underline/Bar) and Blink", () => new CursorStyleExample()),
        new("window-size", "Terminal", "Query and react to WindowSizeMsg dimensions", () => new WindowSizeExample()),
        new("set-terminal-color", "Terminal", "Set OSC 10/11 ForegroundColor and BackgroundColor", () => new SetTerminalColorExample()),
        new("set-window-title", "Terminal", "Update terminal tab/window title dynamically", () => new SetWindowTitleExample()),
        new("views", "Layout", "Multi-stage menu + animated progress bar", () => new ViewsExample()),
        new("tabs", "Layout", "Keyboard-navigable tabs styled with DotCharm.Lipgloss", () => new TabsExample()),
        new("clickable", "Mouse", "Mouse hover & click hit-testing via View.OnMouse", () => new ClickableExample()),
        new("progress-bar", "Terminal", "OSC 9;4 terminal progress bar states", () => new ProgressBarExample()),
        new("eyes", "Animation", "Blinking eyes animated with DotCharm.Harmonica springs", () => new EyesExample()),
        new("doom-fire", "Animation", "60 FPS 24-bit TrueColor fire shader for Stream throughput", () => new DoomFireExample()),
    ];
}
