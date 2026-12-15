# DotCharm.BubbleTea

A **.NET 11** (`net11.0`) feature-for-feature port of [charmbracelet/bubbletea](https://github.com/charmbracelet/bubbletea) (**v2**, `charm.land/bubbletea/v2`) — The Elm Architecture TUI runtime for C#, built on [`DotCharm.Lipgloss`](https://github.com/applied-inference-lab/dotcharm-lipgloss) and paired with [`DotCharm.Harmonica`](https://github.com/applied-inference-lab/dotcharm-harmonica).

[![CI](https://github.com/applied-inference-lab/dotcharm-bubbletea/actions/workflows/ci.yml/badge.svg)](https://github.com/applied-inference-lab/dotcharm-bubbletea/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/DotCharm.BubbleTea.svg)](https://www.nuget.org/packages/DotCharm.BubbleTea/)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

### The `DotCharm` Ecosystem Roadmap

1. **[`DotCharm.Harmonica`](https://github.com/applied-inference-lab/dotcharm-harmonica)** — Damped springs & 2D/3D projectile kinematics.
2. **[`DotCharm.Lipgloss`](https://github.com/applied-inference-lab/dotcharm-lipgloss)** — Terminal styling, borders, layout, tables, trees, lists, and canvas/layer compositing.
3. **`DotCharm.BubbleTea`** *(this repo)* — Elm-architecture TUI runtime (v2).
4. **`DotCharm.Bubbles`** *(planned)* — Reusable TUI components powered by `DotCharm.Lipgloss` and `DotCharm.Harmonica`.

## Features

- **The Elm Architecture (`IModel`)**: Clean `Init()`, `Update(IMsg)`, and `View()` lifecycle with immutable or stateful C# models.
- **Declarative Bubble Tea v2 `View`**: Control `AltScreen`, `MouseMode` (`None`, `CellMotion`, `AllMotion`), `OnMouse` handlers, `Cursor` (position, shape, blink), `WindowTitle`, `ProgressBar` (OSC 9;4), `BackgroundColor`/`ForegroundColor` (OSC 10/11), `ReportFocus`, `DisableBracketedPasteMode`, and `KeyboardEnhancements` directly from `View()`.
- **Rich Command Combinators (`Tea`)**: `Tea.Quit`, `Tea.Batch`, `Tea.Sequence`, `Tea.Tick`, `Tea.Every`, `Tea.RunAsync`, `Tea.Println`/`Tea.Printf` (scrollback-preserving), `Tea.Exec`/`Tea.ExecProcess`, `Tea.SetClipboard`/`Tea.ReadClipboard`, `Tea.RequestBackgroundColor`, and `Tea.RequestCursorPosition`.
- **Cross-Platform Raw Mode & Input Parser**: NativeAOT-compatible Windows Console API and Unix `termios` raw mode, plus full VT/CSI/SS3, Kitty keyboard protocol, SGR/X10 mouse, bracketed paste, focus/blur, OSC 10/11/12/52, and DCS XTVERSION decoding.
- **Synchronized Differential Renderer**: Frame-rate-throttled (`WithFPS`) line-by-line diffing wrapped in `DEC 2026` synchronized updates, with headless `WithInput`/`WithOutput` support for deterministic testing.
- **NativeAOT & Trimming Ready**: `IsAotCompatible` and `IsTrimmable` enabled.

## Installation

```bash
dotnet add package DotCharm.BubbleTea
```

## Usage

```csharp
using DotCharm.BubbleTea;

Tea.NewProgram(new CounterModel(0)).Run();

sealed record CounterModel(int Count) : IModel
{
    public Cmd? Init() => null;

    public (IModel Model, Cmd? Command) Update(IMsg msg) => msg switch
    {
        KeyPressMsg kp when kp.Matches("+", "up") => (this with { Count = Count + 1 }, null),
        KeyPressMsg kp when kp.Matches("-", "down") => (this with { Count = Count - 1 }, null),
        KeyPressMsg kp when kp.Matches("q", "ctrl+c") => (this, Tea.Quit),
        _ => (this, null),
    };

    public View View() => new($"Count: {Count}\n\nPress +/- to change, q to quit.")
    {
        WindowTitle = "Counter",
    };
}
```

## API Parity (Go `bubbletea/v2` → .NET 11)

| Go (`charm.land/bubbletea/v2`) | C# (`DotCharm.BubbleTea`) |
|---|---|
| `tea.Model` (`Init`, `Update`, `View`) | `IModel` (`Init`, `Update`, `View`) |
| `tea.NewView(s)` / `tea.View` | `Tea.NewView(s)` / `View` |
| `tea.NewProgram(model, opts...)` | `Tea.NewProgram(model, opts...)` |
| `tea.Quit` / `tea.Batch` / `tea.Sequence` | `Tea.Quit` / `Tea.Batch` / `Tea.Sequence` |
| `tea.Tick` / `tea.Every` | `Tea.Tick` / `Tea.Every` |
| `tea.Println` / `tea.Printf` | `Tea.Println` / `Tea.Printf` |
| `tea.Exec` / `tea.ExecProcess` | `Tea.Exec` / `Tea.ExecProcess` |
| `tea.KeyPressMsg` / `tea.KeyReleaseMsg` | `KeyPressMsg` / `KeyReleaseMsg` |
| `tea.MouseClickMsg` / `MouseWheelMsg` / `MouseMotionMsg` | `MouseClickMsg` / `MouseWheelMsg` / `MouseMotionMsg` |
| `tea.WindowSizeMsg` / `PasteMsg` / `FocusMsg` / `BlurMsg` | `WindowSizeMsg` / `PasteMsg` / `FocusMsg` / `BlurMsg` |
| `tea.WithInput` / `WithOutput` / `WithFPS` / `WithFilter` | `ProgramOptions.WithInput` / `WithOutput` / `WithFPS` / `WithFilter` |

## Running the Terminal Samples

```bash
dotnet run --project samples/SimpleSample -c Release
dotnet run --project samples/AltScreenToggleSample -c Release
dotnet run --project samples/SpringAnimationSample -c Release   # Uses DotCharm.Harmonica + DotCharm.Lipgloss
dotnet run --project samples/DashboardLayoutSample -c Release   # Uses DotCharm.Lipgloss Table & List
dotnet run --project samples/ExamplesGallery -c Release         # Interactive gallery of 20 ported examples
dotnet run --project samples/ExamplesGallery -c Release -- doom-fire
```

### Visual Parity (Go Original vs .NET 11 Port)

![Simple Parity](docs/images/simple-parity.png)

![AltScreen Toggle Parity](docs/images/altscreen-parity.png)

![DotCharm Ecosystem Showcase](docs/images/ecosystem-showcase.png)

## Building, Testing & Packing

```bash
dotnet test DotCharm.BubbleTea.slnx -c Release
dotnet pack src/DotCharm.BubbleTea/DotCharm.BubbleTea.csproj -c Release
```
