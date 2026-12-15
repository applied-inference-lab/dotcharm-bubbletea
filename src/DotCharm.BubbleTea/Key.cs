using System.Text;

namespace DotCharm.BubbleTea;

/// <summary>
/// Modifier keys that can accompany a key or mouse event.
/// </summary>
[Flags]
public enum KeyMod
{
    None = 0,
    Shift = 1 << 0,
    Alt = 1 << 1,
    Ctrl = 1 << 2,
    Meta = 1 << 3,
    Hyper = 1 << 4,
    Super = 1 << 5,
    CapsLock = 1 << 6,
    NumLock = 1 << 7,
}

/// <summary>
/// Special key codes and rune constants for Bubble Tea v2 keyboard events.
/// </summary>
public static class KeyCode
{
    public const int Extended = -1;

    // ASCII control / whitespace keys
    public const int Backspace = 0x08;
    public const int Tab = 0x09;
    public const int Enter = 0x0D;
    public const int Escape = 0x1B;
    public const int Space = 0x20;
    public const int Delete = 0x7F;

    // Special navigation & editing keys (beyond Unicode max 0x10FFFF)
    private const int SpecialBase = 0x110000;
    public const int Up = SpecialBase + 1;
    public const int Down = SpecialBase + 2;
    public const int Right = SpecialBase + 3;
    public const int Left = SpecialBase + 4;
    public const int Begin = SpecialBase + 5;
    public const int Find = SpecialBase + 6;
    public const int Insert = SpecialBase + 7;
    public const int Select = SpecialBase + 8;
    public const int PgUp = SpecialBase + 9;
    public const int PgDown = SpecialBase + 10;
    public const int Home = SpecialBase + 11;
    public const int End = SpecialBase + 12;

    // Function keys F1-F24
    public const int F1 = SpecialBase + 101;
    public const int F2 = SpecialBase + 102;
    public const int F3 = SpecialBase + 103;
    public const int F4 = SpecialBase + 104;
    public const int F5 = SpecialBase + 105;
    public const int F6 = SpecialBase + 106;
    public const int F7 = SpecialBase + 107;
    public const int F8 = SpecialBase + 108;
    public const int F9 = SpecialBase + 109;
    public const int F10 = SpecialBase + 110;
    public const int F11 = SpecialBase + 111;
    public const int F12 = SpecialBase + 112;
    public const int F13 = SpecialBase + 113;
    public const int F14 = SpecialBase + 114;
    public const int F15 = SpecialBase + 115;
    public const int F16 = SpecialBase + 116;
    public const int F17 = SpecialBase + 117;
    public const int F18 = SpecialBase + 118;
    public const int F19 = SpecialBase + 119;
    public const int F20 = SpecialBase + 120;
    public const int F21 = SpecialBase + 121;
    public const int F22 = SpecialBase + 122;
    public const int F23 = SpecialBase + 123;
    public const int F24 = SpecialBase + 124;

    // Keypad keys
    public const int KpEnter = SpecialBase + 200;
    public const int KpEqual = SpecialBase + 201;
    public const int KpMultiply = SpecialBase + 202;
    public const int KpPlus = SpecialBase + 203;
    public const int KpComma = SpecialBase + 204;
    public const int KpMinus = SpecialBase + 205;
    public const int KpDecimal = SpecialBase + 206;
    public const int KpDivide = SpecialBase + 207;
    public const int Kp0 = SpecialBase + 208;
    public const int Kp1 = SpecialBase + 209;
    public const int Kp2 = SpecialBase + 210;
    public const int Kp3 = SpecialBase + 211;
    public const int Kp4 = SpecialBase + 212;
    public const int Kp5 = SpecialBase + 213;
    public const int Kp6 = SpecialBase + 214;
    public const int Kp7 = SpecialBase + 215;
    public const int Kp8 = SpecialBase + 216;
    public const int Kp9 = SpecialBase + 217;

    // Modifier keys as standalone key events (Kitty)
    public const int LeftShift = SpecialBase + 300;
    public const int LeftCtrl = SpecialBase + 301;
    public const int LeftAlt = SpecialBase + 302;
    public const int LeftSuper = SpecialBase + 303;
    public const int RightShift = SpecialBase + 304;
    public const int RightCtrl = SpecialBase + 305;
    public const int RightAlt = SpecialBase + 306;
    public const int RightSuper = SpecialBase + 307;
    public const int CapsLock = SpecialBase + 308;
    public const int NumLock = SpecialBase + 309;
    public const int ScrollLock = SpecialBase + 310;
    public const int PrintScreen = SpecialBase + 311;
    public const int Pause = SpecialBase + 312;
    public const int Menu = SpecialBase + 313;
}

/// <summary>
/// Represents a keyboard key event with text, code, modifiers, and repeat/layout metadata.
/// </summary>
public readonly record struct Key(
    string Text = "",
    int Code = 0,
    KeyMod Mod = KeyMod.None,
    int ShiftedCode = 0,
    int BaseCode = 0,
    bool IsRepeat = false)
{
    /// <summary>
    /// Returns the human-readable key stroke string (e.g. "ctrl+c", "shift+tab", "enter", "a").
    /// </summary>
    public override string ToString()
    {
        var sb = new StringBuilder();
        if (Mod.HasFlag(KeyMod.Ctrl)) sb.Append("ctrl+");
        if (Mod.HasFlag(KeyMod.Alt)) sb.Append("alt+");
        if (Mod.HasFlag(KeyMod.Shift)) sb.Append("shift+");
        if (Mod.HasFlag(KeyMod.Super)) sb.Append("super+");
        if (Mod.HasFlag(KeyMod.Hyper)) sb.Append("hyper+");
        if (Mod.HasFlag(KeyMod.Meta)) sb.Append("meta+");

        sb.Append(KeyName());
        return sb.ToString();
    }

    /// <summary>
    /// Returns the key name without modifier prefixes.
    /// </summary>
    public string KeyName() => Code switch
    {
        KeyCode.Backspace => "backspace",
        KeyCode.Tab => "tab",
        KeyCode.Enter => "enter",
        KeyCode.Escape => "esc",
        KeyCode.Space => "space",
        KeyCode.Delete => "delete",
        KeyCode.Up => "up",
        KeyCode.Down => "down",
        KeyCode.Right => "right",
        KeyCode.Left => "left",
        KeyCode.Begin => "begin",
        KeyCode.Find => "find",
        KeyCode.Insert => "insert",
        KeyCode.Select => "select",
        KeyCode.PgUp => "pgup",
        KeyCode.PgDown => "pgdown",
        KeyCode.Home => "home",
        KeyCode.End => "end",
        KeyCode.F1 => "f1",
        KeyCode.F2 => "f2",
        KeyCode.F3 => "f3",
        KeyCode.F4 => "f4",
        KeyCode.F5 => "f5",
        KeyCode.F6 => "f6",
        KeyCode.F7 => "f7",
        KeyCode.F8 => "f8",
        KeyCode.F9 => "f9",
        KeyCode.F10 => "f10",
        KeyCode.F11 => "f11",
        KeyCode.F12 => "f12",
        KeyCode.F13 => "f13",
        KeyCode.F14 => "f14",
        KeyCode.F15 => "f15",
        KeyCode.F16 => "f16",
        KeyCode.F17 => "f17",
        KeyCode.F18 => "f18",
        KeyCode.F19 => "f19",
        KeyCode.F20 => "f20",
        KeyCode.F21 => "f21",
        KeyCode.F22 => "f22",
        KeyCode.F23 => "f23",
        KeyCode.F24 => "f24",
        KeyCode.KpEnter => "kpenter",
        KeyCode.KpEqual => "kpequal",
        KeyCode.KpMultiply => "kpmultiply",
        KeyCode.KpPlus => "kpplus",
        KeyCode.KpComma => "kpcomma",
        KeyCode.KpMinus => "kpminus",
        KeyCode.KpDecimal => "kpdecimal",
        KeyCode.KpDivide => "kpdivide",
        KeyCode.Kp0 => "kp0",
        KeyCode.Kp1 => "kp1",
        KeyCode.Kp2 => "kp2",
        KeyCode.Kp3 => "kp3",
        KeyCode.Kp4 => "kp4",
        KeyCode.Kp5 => "kp5",
        KeyCode.Kp6 => "kp6",
        KeyCode.Kp7 => "kp7",
        KeyCode.Kp8 => "kp8",
        KeyCode.Kp9 => "kp9",
        _ when !string.IsNullOrEmpty(Text) => Text,
        _ when Code > 0 && Code <= 0x10FFFF && Rune.TryCreate(Code, out var rune) => rune.ToString(),
        _ => "",
    };

    /// <summary>
    /// Checks whether this key matches any of the specified key strings (e.g. "ctrl+c", "q").
    /// </summary>
    public bool Matches(params ReadOnlySpan<string> keys)
    {
        var s = ToString();
        foreach (var k in keys)
        {
            if (string.Equals(s, k, StringComparison.Ordinal))
                return true;
        }
        return false;
    }
}

/// <summary>
/// Represents any keyboard message (press or release).
/// </summary>
public interface IKeyMsg : IMsg
{
    Key Key();
    string String();
}

/// <summary>
/// Sent when a key is pressed.
/// </summary>
public readonly record struct KeyPressMsg(
    string Text = "",
    int Code = 0,
    KeyMod Mod = KeyMod.None,
    int ShiftedCode = 0,
    int BaseCode = 0,
    bool IsRepeat = false) : IKeyMsg
{
    public KeyPressMsg(Key key)
        : this(key.Text, key.Code, key.Mod, key.ShiftedCode, key.BaseCode, key.IsRepeat) { }

    public Key Key() => new(Text, Code, Mod, ShiftedCode, BaseCode, IsRepeat);

    public string String() => Key().ToString();

    public override string ToString() => String();

    public bool Matches(params ReadOnlySpan<string> keys) => Key().Matches(keys);
}

/// <summary>
/// Sent when a key is released (when Kitty keyboard event-type reporting is enabled).
/// </summary>
public readonly record struct KeyReleaseMsg(
    string Text = "",
    int Code = 0,
    KeyMod Mod = KeyMod.None,
    int ShiftedCode = 0,
    int BaseCode = 0) : IKeyMsg
{
    public KeyReleaseMsg(Key key)
        : this(key.Text, key.Code, key.Mod, key.ShiftedCode, key.BaseCode) { }

    public Key Key() => new(Text, Code, Mod, ShiftedCode, BaseCode, false);

    public string String() => Key().ToString();

    public override string ToString() => String();
}
