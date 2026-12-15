using System.Text;

namespace DotCharm.BubbleTea.ExamplesGallery.Examples;

/// <summary>
/// 60 FPS 24-bit TrueColor fire shader stress-testing DotCharm.BubbleTea's Stream renderer.
/// </summary>
public sealed class DoomFireExample : IModel
{
    private const int Width = 64;
    private const int Height = 20;
    private readonly int[] _pixels = new int[Width * Height];
    private readonly Random _rng = new();

    private static readonly (byte R, byte G, byte B)[] Palette =
    [
        (7,7,7), (31,7,7), (47,15,7), (71,15,7), (87,23,7), (103,31,7), (119,31,7), (143,39,7),
        (159,47,7), (175,63,7), (191,71,7), (199,71,7), (223,79,7), (223,87,7), (223,87,7), (215,95,7),
        (215,103,15), (207,111,15), (207,119,15), (207,127,15), (207,135,23), (199,135,23), (199,143,23), (199,151,31),
        (191,159,31), (191,159,31), (191,167,39), (191,167,39), (191,175,47), (183,175,47), (183,183,47), (183,183,55),
        (207,207,111), (223,223,159), (239,239,199), (255,255,255),
    ];

    private sealed record FireTickMsg : IMsg;
    private static Cmd NextFrame() => Tea.Tick(TimeSpan.FromMilliseconds(16), _ => new FireTickMsg());

    public DoomFireExample()
    {
        for (int x = 0; x < Width; x++)
            _pixels[(Height - 1) * Width + x] = Palette.Length - 1;
    }

    public Cmd? Init() => NextFrame();

    public (IModel Model, Cmd? Command) Update(IMsg msg)
    {
        if (msg is KeyPressMsg kp && kp.Matches("q", "ctrl+c", "esc"))
            return (this, Tea.Quit);

        if (msg is FireTickMsg)
        {
            for (int x = 0; x < Width; x++)
            {
                for (int y = 1; y < Height; y++)
                {
                    int src = y * Width + x;
                    int decay = _rng.Next(0, 3);
                    int dstX = Math.Clamp(x - decay + 1, 0, Width - 1);
                    int dst = (y - 1) * Width + dstX;
                    _pixels[dst] = Math.Max(0, _pixels[src] - (decay & 1));
                }
            }
            return (this, NextFrame());
        }

        return (this, null);
    }

    public View View()
    {
        var sb = new StringBuilder(Width * Height * 16);
        for (int y = 0; y < Height; y += 2)
        {
            for (int x = 0; x < Width; x++)
            {
                var (r1, g1, b1) = Palette[_pixels[y * Width + x]];
                var (r2, g2, b2) = Palette[_pixels[(y + 1) * Width + x]];
                sb.Append($"\x1b[38;2;{r1};{g1};{b1};48;2;{r2};{g2};{b2}m▀");
            }
            sb.Append("\x1b[0m\n");
        }
        sb.Append("DOOM Fire (24-bit TrueColor Stream) • q/esc to quit");
        return new View(sb.ToString()) { AltScreen = true };
    }
}
