using System.Text;
using DotCharm.BubbleTea;
using DotCharm.Lipgloss;

namespace DotCharm.BubbleTea.Tests;

public sealed class InputParserTests
{
    [Fact]
    public void DecodesAsciiControlAndUtf8Runes()
    {
        var parser = new InputParser();
        var msgs = parser.Feed(Encoding.UTF8.GetBytes("a\x03\r\t\x7f🚀"));

        Assert.Collection(msgs,
            m => Assert.Equal("a", Assert.IsType<KeyPressMsg>(m).String()),
            m => Assert.Equal("ctrl+c", Assert.IsType<KeyPressMsg>(m).String()),
            m => Assert.Equal("enter", Assert.IsType<KeyPressMsg>(m).String()),
            m => Assert.Equal("tab", Assert.IsType<KeyPressMsg>(m).String()),
            m => Assert.Equal("backspace", Assert.IsType<KeyPressMsg>(m).String()),
            m => Assert.Equal("🚀", Assert.IsType<KeyPressMsg>(m).Text));
    }

    [Fact]
    public void DecodesCsiArrowsFunctionKeysAndModifiers()
    {
        var parser = new InputParser();
        var msgs = parser.Feed("\x1b[A\x1b[1;5C\x1b[Z\x1b[15~\x1bOP"u8);

        Assert.Collection(msgs,
            m => Assert.Equal("up", Assert.IsType<KeyPressMsg>(m).String()),
            m => Assert.Equal("ctrl+right", Assert.IsType<KeyPressMsg>(m).String()),
            m => Assert.Equal("shift+tab", Assert.IsType<KeyPressMsg>(m).String()),
            m => Assert.Equal("f5", Assert.IsType<KeyPressMsg>(m).String()),
            m => Assert.Equal("f1", Assert.IsType<KeyPressMsg>(m).String()));
    }

    [Fact]
    public void DecodesKittyKeyboardPressRepeatReleaseAndQuery()
    {
        var parser = new InputParser();
        var msgs = parser.Feed("\x1b[97;5u\x1b[97;1:2u\x1b[97;1:3u\x1b[?3u"u8);

        Assert.Collection(msgs,
            m => Assert.Equal("ctrl+a", Assert.IsType<KeyPressMsg>(m).String()),
            m => Assert.True(Assert.IsType<KeyPressMsg>(m).IsRepeat),
            m => Assert.Equal("a", Assert.IsType<KeyReleaseMsg>(m).String()),
            m =>
            {
                var caps = Assert.IsType<KeyboardEnhancementsMsg>(m);
                Assert.True(caps.SupportsKeyDisambiguation);
                Assert.True(caps.SupportsEventTypes);
            });
    }

    [Fact]
    public void DecodesSgrMouseClickReleaseWheelAndMotion()
    {
        var parser = new InputParser();
        var msgs = parser.Feed("\x1b[<0;10;5M\x1b[<0;10;5m\x1b[<64;10;5M\x1b[<35;12;6M"u8);

        Assert.Collection(msgs,
            m =>
            {
                var click = Assert.IsType<MouseClickMsg>(m);
                Assert.Equal((9, 4, MouseButton.Left), (click.X, click.Y, click.Button));
            },
            m => Assert.IsType<MouseReleaseMsg>(m),
            m => Assert.Equal(MouseButton.WheelUp, Assert.IsType<MouseWheelMsg>(m).Button),
            m => Assert.Equal((11, 5), (Assert.IsType<MouseMotionMsg>(m).X, Assert.IsType<MouseMotionMsg>(m).Y)));
    }

    [Fact]
    public void DecodesBracketedPasteFocusOscAndDcs()
    {
        var parser = new InputParser();
        string b64 = Convert.ToBase64String("copied!"u8);
        var msgs = parser.Feed(Encoding.UTF8.GetBytes(
            $"\x1b[200~hello\nworld\x1b[201~\x1b[I\x1b[O\x1b[12;34R\x1b]11;rgb:1a1a/1b1b/2626\x1b\\\x1b]52;c;{b64}\x07\x1bP>|WezTerm 2026\x1b\\"));

        Assert.Collection(msgs,
            m => Assert.IsType<PasteStartMsg>(m),
            m => Assert.Equal("hello\nworld", Assert.IsType<PasteMsg>(m).Content),
            m => Assert.IsType<PasteEndMsg>(m),
            m => Assert.IsType<FocusMsg>(m),
            m => Assert.IsType<BlurMsg>(m),
            m => Assert.Equal(new CursorPositionMsg(33, 11), Assert.IsType<CursorPositionMsg>(m)),
            m =>
            {
                var bg = Assert.IsType<BackgroundColorMsg>(m);
                Assert.True(bg.IsDark());
                Assert.Equal(new RgbColor(0x1a, 0x1b, 0x26), bg.Color);
            },
            m => Assert.Equal("copied!", Assert.IsType<ClipboardMsg>(m).Content),
            m => Assert.Equal("WezTerm 2026", Assert.IsType<TerminalVersionMsg>(m).Name));
    }

    [Fact]
    public void FlushesLoneEscape()
    {
        var parser = new InputParser();
        Assert.Empty(parser.Feed("\x1b"u8));
        var flushed = parser.FlushEscape();
        var kp = Assert.IsType<KeyPressMsg>(Assert.Single(flushed));
        Assert.Equal("esc", kp.String());
    }
}
