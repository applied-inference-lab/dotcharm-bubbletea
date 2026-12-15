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
    var launcher = new GalleryLauncherModel(examples);
    var result = (GalleryLauncherModel)Tea.NewProgram(launcher).Run();
    if (result.Selected is null)
        break;

    Tea.NewProgram(result.Selected.Create()).Run();
}

namespace DotCharm.BubbleTea.ExamplesGallery
{
    public sealed record ExampleEntry(string Slug, string Category, string Description, Func<IModel> Create);

    public sealed class GalleryLauncherModel(IReadOnlyList<ExampleEntry> examples) : IModel
    {
        private int _cursor;
        private int _height = 24;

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
                    _height = ws.Height;
                    return (this, null);

                case KeyPressMsg kp when kp.Matches("up", "k"):
                    _cursor = (_cursor - 1 + examples.Count) % examples.Count;
                    return (this, null);

                case KeyPressMsg kp when kp.Matches("down", "j"):
                    _cursor = (_cursor + 1) % examples.Count;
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
            int visibleRows = Math.Max(6, _height - 8);
            int start = Math.Clamp(_cursor - visibleRows / 2, 0, Math.Max(0, examples.Count - visibleRows));
            int end = Math.Min(examples.Count, start + visibleRows);

            var sb = new StringBuilder();
            sb.AppendLine(TitleStyle.Render($"DotCharm.BubbleTea v2 Examples Gallery ({examples.Count} examples)"));
            sb.AppendLine();

            for (int i = start; i < end; i++)
            {
                var ex = examples[i];
                bool isSel = i == _cursor;
                string pointer = isSel ? SelectedStyle.Render("▸ ") : "  ";
                string name = isSel ? SelectedStyle.Render($"{ex.Slug,-20}") : $"{ex.Slug,-20}";
                string cat = CategoryStyle.Render($"[{ex.Category}]");
                sb.AppendLine($"{pointer}{name} {cat} {DimStyle.Render(ex.Description)}");
            }

            sb.AppendLine();
            sb.Append(DimStyle.Render("↑/↓ or j/k: navigate • enter: run example • q/esc: exit"));

            return new View(sb.ToString())
            {
                AltScreen = true,
                WindowTitle = "DotCharm.BubbleTea Examples Gallery",
            };
        }
    }
}
