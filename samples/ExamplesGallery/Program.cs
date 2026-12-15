using System.Text;
using DotCharm.BubbleTea;
using DotCharm.BubbleTea.ExamplesGallery;
using DotCharm.Lipgloss;
using L = DotCharm.Lipgloss.Lipgloss;

Console.OutputEncoding = Encoding.UTF8;

var examples = ExampleRegistry.All;

if (args.Length > 0)
{
    if (args[0] is "--list" or "-l")
    {
        foreach (var ex in examples)
            Console.WriteLine($"{ex.Slug,-20} {ex.Category,-10} {ex.Description}");
        return;
    }

    var match = examples.FirstOrDefault(e => string.Equals(e.Slug, args[0], StringComparison.OrdinalIgnoreCase));
    if (match is null)
    {
        Console.Error.WriteLine($"Unknown example '{args[0]}'. Run with --list to see available examples.");
        Environment.ExitCode = 1;
        return;
    }

    Tea.NewProgram(match.Create()).Run();
    return;
}

while (true)
{
    Console.Write("\x1b[2J\x1b[H");
    var launcher = new GalleryLauncherModel(examples);
    var result = (GalleryLauncherModel)Tea.NewProgram(launcher).Run();
    if (result.Selected is null)
        break;

    Console.Write("\x1b[2J\x1b[H");
    Tea.NewProgram(result.Selected.Create()).Run();
}

namespace DotCharm.BubbleTea.ExamplesGallery
{
    public sealed record ExampleEntry(string Slug, string Category, string Description, Func<IModel> Create);

    public sealed class GalleryLauncherModel(IReadOnlyList<ExampleEntry> examples) : IModel
    {
        private int _cursor;
        private int _width = 100;

        public ExampleEntry? Selected { get; private set; }

        private static readonly Style TitleStyle = L.NewStyle().Bold().Foreground(L.Color("#FAFAFA")).Background(L.Color("#7D56F4")).Padding(0, 1);
        private static readonly Style CategoryStyle = L.NewStyle().Foreground(L.Color("#7D56F4")).Bold();
        private static readonly Style SelectedStyle = L.NewStyle().Bold().Foreground(L.Color("#FF75B5"));
        private static readonly Style DimStyle = L.NewStyle().Foreground(L.Color("241"));

        public Cmd? Init() => null;

        public (IModel Model, Cmd? Command) Update(IMsg msg)
        {
            switch (msg)
            {
                case WindowSizeMsg ws:
                    _width = ws.Width;
                    return (this, null);

                case KeyPressMsg kp when kp.Matches("up", "k"):
                    _cursor = (_cursor - 1 + examples.Count) % examples.Count;
                    return (this, null);

                case KeyPressMsg kp when kp.Matches("down", "j"):
                    _cursor = (_cursor + 1) % examples.Count;
                    return (this, null);

                case KeyPressMsg kp when kp.Matches("left", "h"):
                    _cursor = (_cursor - (examples.Count + 1) / 2 + examples.Count) % examples.Count;
                    return (this, null);

                case KeyPressMsg kp when kp.Matches("right", "l"):
                    _cursor = (_cursor + (examples.Count + 1) / 2) % examples.Count;
                    return (this, null);

                case KeyPressMsg kp when kp.Matches("enter", " "):
                    Selected = examples[_cursor];
                    return (this, Tea.Quit);

                case KeyPressMsg kp when kp.Matches("q", "ctrl+c", "esc"):
                    Selected = null;
                    return (this, Tea.Quit);

                default:
                    return (this, null);
            }
        }

        public View View()
        {
            var sb = new StringBuilder();
            sb.AppendLine(TitleStyle.Render($"DotCharm.BubbleTea v2 Examples Gallery ({examples.Count} examples)"));
            sb.AppendLine();

            int rows = (examples.Count + 1) / 2;
            bool twoCol = _width >= 76;

            if (twoCol)
            {
                for (int r = 0; r < rows; r++)
                {
                    string left = FormatCell(r, 36);
                    string right = r + rows < examples.Count ? FormatCell(r + rows, 36) : string.Empty;
                    sb.AppendLine($"{left}  {right}");
                }
            }
            else
            {
                for (int i = 0; i < examples.Count; i++)
                    sb.AppendLine(FormatCell(i, Math.Max(24, _width - 2)));
            }

            var current = examples[_cursor];
            sb.AppendLine();
            sb.AppendLine($"  {CategoryStyle.Render($"[{current.Category}]")} {current.Description}");
            sb.Append(DimStyle.Render("  ↑/↓/←/→ or hjkl: navigate • enter: run example • q/esc: exit"));

            return new View(sb.ToString())
            {
                AltScreen = true,
                WindowTitle = "DotCharm.BubbleTea Examples Gallery",
            };
        }

        private string FormatCell(int idx, int colWidth)
        {
            var ex = examples[idx];
            bool isSel = idx == _cursor;
            string prefix = isSel ? SelectedStyle.Render("▸ ") : "  ";
            string label = $"{ex.Slug,-20} [{ex.Category}]";
            if (label.Length > colWidth - 2)
                label = label[..(colWidth - 2)];
            label = label.PadRight(colWidth - 2);
            return prefix + (isSel ? SelectedStyle.Render(label) : label);
        }
    }
}
