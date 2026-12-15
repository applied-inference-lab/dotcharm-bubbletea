using System.Globalization;
using System.Text;
using DotCharm.Lipgloss;

namespace DotCharm.BubbleTea;

/// <summary>
/// Decodes raw terminal byte streams (UTF-8, VT/CSI/SS3, Kitty keyboard, SGR/X10 mouse,
/// bracketed paste, focus, CPR, DECRPM, OSC 10/11/12/52, DCS XTVERSION) into <see cref="IMsg"/> events.
/// </summary>
public sealed class InputParser
{
    private readonly List<byte> _buf = [];
    private bool _inPaste;
    private readonly StringBuilder _pasteBuf = new();

    /// <summary>
    /// Feeds raw bytes into the parser and emits decoded <see cref="IMsg"/> instances.
    /// </summary>
    public IReadOnlyList<IMsg> Feed(ReadOnlySpan<byte> bytes)
    {
        for (int i = 0; i < bytes.Length; i++)
            _buf.Add(bytes[i]);

        var events = new List<IMsg>();
        Drain(events, flushLoneEscape: false);
        return events;
    }

    /// <summary>
    /// Flushes a lone trailing ESC byte as an Escape key press (call after an inter-byte timeout).
    /// </summary>
    public IReadOnlyList<IMsg> FlushEscape()
    {
        var events = new List<IMsg>();
        Drain(events, flushLoneEscape: true);
        return events;
    }

    private void Drain(List<IMsg> events, bool flushLoneEscape)
    {
        Span<byte> utf8Scratch = stackalloc byte[4];
        while (_buf.Count > 0)
        {
            if (_inPaste)
            {
                if (!TryConsumePaste(events))
                    break;
                continue;
            }

            byte b = _buf[0];
            if (b == 0x1B)
            {
                if (_buf.Count == 1)
                {
                    if (!flushLoneEscape)
                        break;

                    _buf.RemoveAt(0);
                    events.Add(new KeyPressMsg(Code: KeyCode.Escape));
                    continue;
                }

                int consumed = TryParseEscapeSequence(events, flushLoneEscape);
                if (consumed == 0)
                    break;

                _buf.RemoveRange(0, consumed);
                continue;
            }

            if (b < 0x80)
            {
                _buf.RemoveAt(0);
                events.Add(DecodeAsciiByte(b));
                continue;
            }

            // UTF-8 multi-byte rune
            int expectedLen = GetUtf8Length(b);
            if (expectedLen <= 1)
            {
                _buf.RemoveAt(0);
                continue;
            }

            if (_buf.Count < expectedLen)
                break;

            var utf8 = utf8Scratch[..expectedLen];
            for (int i = 0; i < expectedLen; i++)
                utf8[i] = _buf[i];
            _buf.RemoveRange(0, expectedLen);

            string text = Encoding.UTF8.GetString(utf8);
            if (Rune.DecodeFromUtf8(utf8, out var rune, out _) == System.Buffers.OperationStatus.Done)
                events.Add(new KeyPressMsg(Text: text, Code: rune.Value));
            else
                events.Add(new KeyPressMsg(Text: text, Code: KeyCode.Extended));
        }
    }

    private bool TryConsumePaste(List<IMsg> events)
    {
        // Look for \e[201~
        ReadOnlySpan<byte> endSeq = "\x1b[201~"u8;
        for (int i = 0; i <= _buf.Count - endSeq.Length; i++)
        {
            bool match = true;
            for (int j = 0; j < endSeq.Length; j++)
            {
                if (_buf[i + j] != endSeq[j])
                {
                    match = false;
                    break;
                }
            }

            if (match)
            {
                if (i > 0)
                {
                    byte[] chunk = [.. _buf.Take(i)];
                    _pasteBuf.Append(Encoding.UTF8.GetString(chunk));
                }
                _buf.RemoveRange(0, i + endSeq.Length);
                _inPaste = false;
                events.Add(new PasteMsg(_pasteBuf.ToString()));
                events.Add(new PasteEndMsg());
                _pasteBuf.Clear();
                return true;
            }
        }

        // Keep up to endSeq.Length - 1 bytes in case the end marker spans chunks
        int safeCount = Math.Max(0, _buf.Count - (endSeq.Length - 1));
        if (safeCount > 0)
        {
            byte[] chunk = [.. _buf.Take(safeCount)];
            _pasteBuf.Append(Encoding.UTF8.GetString(chunk));
            _buf.RemoveRange(0, safeCount);
        }

        return false;
    }

    private int TryParseEscapeSequence(List<IMsg> events, bool flushLoneEscape)
    {
        byte next = _buf[1];

        // CSI: \e[
        if (next == (byte)'[')
            return TryParseCsi(events);

        // SS3: \eO
        if (next == (byte)'O')
            return TryParseSs3(events);

        // OSC: \e]
        if (next == (byte)']')
            return TryParseOsc(events);

        // DCS: \eP
        if (next == (byte)'P')
            return TryParseDcs(events);

        // Alt + CSI / ASCII / UTF-8
        if (next == 0x1B && _buf.Count == 2 && !flushLoneEscape)
            return 0;

        if (next < 0x80)
        {
            var inner = DecodeAsciiByte(next);
            if (inner is KeyPressMsg kp)
                events.Add(kp with { Mod = kp.Mod | KeyMod.Alt });
            return 2;
        }

        int utf8Len = GetUtf8Length(next);
        if (_buf.Count < 1 + utf8Len)
            return 0;

        Span<byte> utf8 = stackalloc byte[utf8Len];
        for (int i = 0; i < utf8Len; i++)
            utf8[i] = _buf[1 + i];

        string text = Encoding.UTF8.GetString(utf8);
        int code = Rune.DecodeFromUtf8(utf8, out var rune, out _) == System.Buffers.OperationStatus.Done
            ? rune.Value
            : KeyCode.Extended;

        events.Add(new KeyPressMsg(Text: text, Code: code, Mod: KeyMod.Alt));
        return 1 + utf8Len;
    }

    private int TryParseSs3(List<IMsg> events)
    {
        if (_buf.Count < 3)
            return 0;

        byte final = _buf[2];
        int code = final switch
        {
            (byte)'A' => KeyCode.Up,
            (byte)'B' => KeyCode.Down,
            (byte)'C' => KeyCode.Right,
            (byte)'D' => KeyCode.Left,
            (byte)'H' => KeyCode.Home,
            (byte)'F' => KeyCode.End,
            (byte)'P' => KeyCode.F1,
            (byte)'Q' => KeyCode.F2,
            (byte)'R' => KeyCode.F3,
            (byte)'S' => KeyCode.F4,
            _ => 0,
        };

        if (code != 0)
            events.Add(new KeyPressMsg(Code: code));

        return 3;
    }

    private int TryParseCsi(List<IMsg> events)
    {
        // X10 mouse: \e[M + 3 bytes
        if (_buf.Count >= 3 && _buf[2] == (byte)'M')
        {
            if (_buf.Count < 6)
                return 0;

            int cb = _buf[3] - 32;
            int x = _buf[4] - 33;
            int y = _buf[5] - 33;
            EmitX10Mouse(events, cb, x, y);
            return 6;
        }

        // Standard CSI terminates at 0x40..0x7E
        int endIdx = -1;
        for (int i = 2; i < _buf.Count; i++)
        {
            byte c = _buf[i];
            if (c >= 0x40 && c <= 0x7E)
            {
                endIdx = i;
                break;
            }
        }

        if (endIdx == -1)
            return 0;

        byte final = _buf[endIdx];
        string body = Encoding.ASCII.GetString([.. _buf.Skip(2).Take(endIdx - 2)]);
        int consumed = endIdx + 1;

        // SGR mouse: \e[<btn;x;yM or \e[<btn;x;ym
        if (body.StartsWith('<') && (final == (byte)'M' || final == (byte)'m'))
        {
            TryEmitSgrMouse(events, body[1..], isRelease: final == (byte)'m');
            return consumed;
        }

        // Bracketed paste start: \e[200~
        if (body == "200" && final == (byte)'~')
        {
            _inPaste = true;
            _pasteBuf.Clear();
            events.Add(new PasteStartMsg());
            return consumed;
        }

        // Focus in / out
        if (body == "" && final == (byte)'I')
        {
            events.Add(new FocusMsg());
            return consumed;
        }
        if (body == "" && final == (byte)'O')
        {
            events.Add(new BlurMsg());
            return consumed;
        }

        // DECRPM: \e[?mode;value$y
        if (body.StartsWith('?') && body.EndsWith('$') && final == (byte)'y')
        {
            var parts = body[1..^1].Split(';');
            if (parts.Length == 2 &&
                int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int mode) &&
                int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int val))
            {
                events.Add(new ModeReportMsg(mode, val));
            }
            return consumed;
        }

        // Kitty keyboard query response: \e[?flags u
        if (body.StartsWith('?') && final == (byte)'u')
        {
            if (int.TryParse(body[1..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int flags))
            {
                events.Add(new KeyboardEnhancementsMsg(
                    SupportsKeyDisambiguation: (flags & 1) != 0,
                    SupportsEventTypes: (flags & 2) != 0));
            }
            return consumed;
        }

        // Kitty keyboard key event: \e[code[:shifted[:base]];mod[:event]u
        if (final == (byte)'u')
        {
            TryEmitKittyKey(events, body);
            return consumed;
        }

        // Cursor Position Report: \e[row;colR
        if (final == (byte)'R' && body.Contains(';'))
        {
            var parts = body.Split(';');
            if (parts.Length == 2 &&
                int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int row) &&
                int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int col))
            {
                events.Add(new CursorPositionMsg(Math.Max(0, col - 1), Math.Max(0, row - 1)));
                return consumed;
            }
        }

        // Shift+Tab: \e[Z
        if (final == (byte)'Z' && body == "")
        {
            events.Add(new KeyPressMsg(Code: KeyCode.Tab, Mod: KeyMod.Shift));
            return consumed;
        }

        // Standard CSI navigation/function keys with optional modifier (;mod)
        EmitCsiKey(events, body, final);
        return consumed;
    }

    private static void EmitCsiKey(List<IMsg> events, string body, byte final)
    {
        var parts = body.Split(';');
        int p1 = parts.Length >= 1 && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int v1) ? v1 : 1;
        int p2 = parts.Length >= 2 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int v2) ? v2 : 1;
        var mod = DecodeCsiModifiers(p2);

        int code = (final, p1) switch
        {
            ((byte)'A', _) => KeyCode.Up,
            ((byte)'B', _) => KeyCode.Down,
            ((byte)'C', _) => KeyCode.Right,
            ((byte)'D', _) => KeyCode.Left,
            ((byte)'E', _) => KeyCode.Begin,
            ((byte)'F', _) => KeyCode.End,
            ((byte)'H', _) => KeyCode.Home,
            ((byte)'P', _) => KeyCode.F1,
            ((byte)'Q', _) => KeyCode.F2,
            ((byte)'R', _) => KeyCode.F3,
            ((byte)'S', _) => KeyCode.F4,
            ((byte)'~', 1) => KeyCode.Home,
            ((byte)'~', 2) => KeyCode.Insert,
            ((byte)'~', 3) => KeyCode.Delete,
            ((byte)'~', 4) => KeyCode.End,
            ((byte)'~', 5) => KeyCode.PgUp,
            ((byte)'~', 6) => KeyCode.PgDown,
            ((byte)'~', 7) => KeyCode.Home,
            ((byte)'~', 8) => KeyCode.End,
            ((byte)'~', 11) => KeyCode.F1,
            ((byte)'~', 12) => KeyCode.F2,
            ((byte)'~', 13) => KeyCode.F3,
            ((byte)'~', 14) => KeyCode.F4,
            ((byte)'~', 15) => KeyCode.F5,
            ((byte)'~', 17) => KeyCode.F6,
            ((byte)'~', 18) => KeyCode.F7,
            ((byte)'~', 19) => KeyCode.F8,
            ((byte)'~', 20) => KeyCode.F9,
            ((byte)'~', 21) => KeyCode.F10,
            ((byte)'~', 23) => KeyCode.F11,
            ((byte)'~', 24) => KeyCode.F12,
            _ => 0,
        };

        if (code != 0)
            events.Add(new KeyPressMsg(Code: code, Mod: mod));
    }

    private static void TryEmitKittyKey(List<IMsg> events, string body)
    {
        var parts = body.Split(';');
        var codeParts = parts[0].Split(':');
        if (!int.TryParse(codeParts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int code))
            return;

        int shifted = codeParts.Length > 1 && int.TryParse(codeParts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int sc) ? sc : 0;
        int baseCode = codeParts.Length > 2 && int.TryParse(codeParts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int bc) ? bc : 0;

        KeyMod mod = KeyMod.None;
        int eventType = 1; // 1=press, 2=repeat, 3=release
        if (parts.Length > 1)
        {
            var modParts = parts[1].Split(':');
            if (int.TryParse(modParts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int modVal))
                mod = DecodeCsiModifiers(modVal);
            if (modParts.Length > 1 && int.TryParse(modParts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int ev))
                eventType = ev;
        }

        int mappedCode = code switch
        {
            9 => KeyCode.Tab,
            13 => KeyCode.Enter,
            27 => KeyCode.Escape,
            127 => KeyCode.Backspace,
            _ => code,
        };

        string text = mappedCode is >= 0x20 and <= 0x10FFFF && mappedCode != KeyCode.Backspace && Rune.TryCreate(mappedCode, out var r)
            ? r.ToString()
            : string.Empty;

        if (eventType == 3)
            events.Add(new KeyReleaseMsg(text, mappedCode, mod, shifted, baseCode));
        else
            events.Add(new KeyPressMsg(text, mappedCode, mod, shifted, baseCode, IsRepeat: eventType == 2));
    }

    private static void TryEmitSgrMouse(List<IMsg> events, string body, bool isRelease)
    {
        var parts = body.Split(';');
        if (parts.Length != 3)
            return;

        if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int cb) ||
            !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x) ||
            !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y))
        {
            return;
        }

        x = Math.Max(0, x - 1);
        y = Math.Max(0, y - 1);

        var mod = KeyMod.None;
        if ((cb & 4) != 0) mod |= KeyMod.Shift;
        if ((cb & 8) != 0) mod |= KeyMod.Alt;
        if ((cb & 16) != 0) mod |= KeyMod.Ctrl;

        bool isMotion = (cb & 32) != 0;
        int low = cb & 3;
        bool isWheel = (cb & 64) != 0;
        bool isExtra = (cb & 128) != 0;

        MouseButton button;
        if (isWheel)
        {
            button = low switch
            {
                0 => MouseButton.WheelUp,
                1 => MouseButton.WheelDown,
                2 => MouseButton.WheelLeft,
                3 => MouseButton.WheelRight,
                _ => MouseButton.None,
            };
            events.Add(new MouseWheelMsg(x, y, button, mod));
            return;
        }

        if (isExtra)
        {
            button = low switch
            {
                0 => MouseButton.Backward,
                1 => MouseButton.Forward,
                2 => MouseButton.Button10,
                3 => MouseButton.Button11,
                _ => MouseButton.None,
            };
        }
        else
        {
            button = low switch
            {
                0 => MouseButton.Left,
                1 => MouseButton.Middle,
                2 => MouseButton.Right,
                _ => MouseButton.None,
            };
        }

        if (isMotion)
            events.Add(new MouseMotionMsg(x, y, button, mod));
        else if (isRelease)
            events.Add(new MouseReleaseMsg(x, y, button, mod));
        else
            events.Add(new MouseClickMsg(x, y, button, mod));
    }

    private static void EmitX10Mouse(List<IMsg> events, int cb, int x, int y)
    {
        x = Math.Max(0, x);
        y = Math.Max(0, y);

        var mod = KeyMod.None;
        if ((cb & 4) != 0) mod |= KeyMod.Shift;
        if ((cb & 8) != 0) mod |= KeyMod.Alt;
        if ((cb & 16) != 0) mod |= KeyMod.Ctrl;

        int low = cb & 3;
        if ((cb & 64) != 0)
        {
            var wheelBtn = low == 0 ? MouseButton.WheelUp : MouseButton.WheelDown;
            events.Add(new MouseWheelMsg(x, y, wheelBtn, mod));
            return;
        }

        if ((cb & 32) != 0)
        {
            var btn = low switch { 0 => MouseButton.Left, 1 => MouseButton.Middle, 2 => MouseButton.Right, _ => MouseButton.None };
            events.Add(new MouseMotionMsg(x, y, btn, mod));
            return;
        }

        if (low == 3)
            events.Add(new MouseReleaseMsg(x, y, MouseButton.None, mod));
        else
            events.Add(new MouseClickMsg(x, y, (MouseButton)(low + 1), mod));
    }

    private int TryParseOsc(List<IMsg> events)
    {
        // Terminated by BEL (\x07) or ST (\e\\)
        int endIdx = -1;
        int termLen = 0;
        for (int i = 2; i < _buf.Count; i++)
        {
            if (_buf[i] == 0x07)
            {
                endIdx = i;
                termLen = 1;
                break;
            }
            if (_buf[i] == 0x1B && i + 1 < _buf.Count && _buf[i + 1] == (byte)'\\')
            {
                endIdx = i;
                termLen = 2;
                break;
            }
        }

        if (endIdx == -1)
            return 0;

        string payload = Encoding.UTF8.GetString([.. _buf.Skip(2).Take(endIdx - 2)]);
        int consumed = endIdx + termLen;

        if (payload.StartsWith("10;rgb:", StringComparison.Ordinal) && TryParseOscRgb(payload[7..], out var fg))
            events.Add(new ForegroundColorMsg(fg));
        else if (payload.StartsWith("11;rgb:", StringComparison.Ordinal) && TryParseOscRgb(payload[7..], out var bg))
            events.Add(new BackgroundColorMsg(bg));
        else if (payload.StartsWith("12;rgb:", StringComparison.Ordinal) && TryParseOscRgb(payload[7..], out var cur))
            events.Add(new CursorColorMsg(cur));
        else if (payload.StartsWith("52;", StringComparison.Ordinal))
        {
            var parts = payload.Split(';', 3);
            if (parts.Length == 3)
            {
                var sel = parts[1].Contains('p') ? ClipboardSelection.Primary : ClipboardSelection.System;
                try
                {
                    var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(parts[2]));
                    events.Add(new ClipboardMsg(decoded, sel));
                }
                catch
                {
                    // Ignore malformed base64 clipboard reply.
                }
            }
        }

        return consumed;
    }

    private int TryParseDcs(List<IMsg> events)
    {
        for (int i = 2; i < _buf.Count - 1; i++)
        {
            if (_buf[i] == 0x1B && _buf[i + 1] == (byte)'\\')
            {
                string payload = Encoding.UTF8.GetString([.. _buf.Skip(2).Take(i - 2)]);
                if (payload.StartsWith(">|", StringComparison.Ordinal))
                    events.Add(new TerminalVersionMsg(payload[2..]));
                return i + 2;
            }
        }

        return 0;
    }

    private static bool TryParseOscRgb(string spec, out ITerminalColor color)
    {
        color = default(NoColor);
        var parts = spec.Split('/');
        if (parts.Length != 3)
            return false;

        if (!TryParseHexComponent(parts[0], out byte r) ||
            !TryParseHexComponent(parts[1], out byte g) ||
            !TryParseHexComponent(parts[2], out byte b))
            return false;

        color = new RgbColor(r, g, b);
        return true;
    }

    private static bool TryParseHexComponent(string hex, out byte value)
    {
        value = 0;
        if (hex.Length == 0 || !uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint raw))
            return false;

        value = hex.Length switch
        {
            1 => (byte)(raw * 17),
            2 => (byte)raw,
            3 => (byte)(raw >> 4),
            _ => (byte)(raw >> 8),
        };
        return true;
    }

    private static KeyMod DecodeCsiModifiers(int param)
    {
        int m = Math.Max(0, param - 1);
        var mod = KeyMod.None;
        if ((m & 1) != 0) mod |= KeyMod.Shift;
        if ((m & 2) != 0) mod |= KeyMod.Alt;
        if ((m & 4) != 0) mod |= KeyMod.Ctrl;
        if ((m & 8) != 0) mod |= KeyMod.Super;
        if ((m & 16) != 0) mod |= KeyMod.Hyper;
        if ((m & 32) != 0) mod |= KeyMod.Meta;
        if ((m & 64) != 0) mod |= KeyMod.CapsLock;
        if ((m & 128) != 0) mod |= KeyMod.NumLock;
        return mod;
    }

    private static IMsg DecodeAsciiByte(byte b) => b switch
    {
        0x00 => new KeyPressMsg(Code: KeyCode.Space, Mod: KeyMod.Ctrl),
        0x08 => new KeyPressMsg(Code: KeyCode.Backspace),
        0x09 => new KeyPressMsg(Code: KeyCode.Tab),
        0x0A or 0x0D => new KeyPressMsg(Code: KeyCode.Enter),
        0x1B => new KeyPressMsg(Code: KeyCode.Escape),
        0x7F => new KeyPressMsg(Code: KeyCode.Backspace),
        >= 0x01 and <= 0x1A => new KeyPressMsg(
            Text: ((char)('a' + b - 1)).ToString(),
            Code: 'a' + b - 1,
            Mod: KeyMod.Ctrl),
        0x20 => new KeyPressMsg(Text: " ", Code: KeyCode.Space),
        _ => new KeyPressMsg(Text: ((char)b).ToString(), Code: b),
    };

    private static int GetUtf8Length(byte lead) => lead switch
    {
        < 0x80 => 1,
        >= 0xC2 and <= 0xDF => 2,
        >= 0xE0 and <= 0xEF => 3,
        >= 0xF0 and <= 0xF4 => 4,
        _ => 1,
    };
}
