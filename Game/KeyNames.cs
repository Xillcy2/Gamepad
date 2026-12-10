using EngineKey = Meitou.Game.Host.Input.Key;
using SilkKey = Silk.NET.Input.Key;

namespace Gamepad;

/// <summary>
/// The window's key for an engine key: the inverse of the game's <c>KeyMap.Map</c> (MeitouClient, KeyMap.cs), so a replayed window key reaches the
/// game as the engine key the binding names. Checked both ways by the tests.
/// </summary>
public static class KeyNames
{
    public static SilkKey? ToSilk(EngineKey k) => k switch
    {
        >= EngineKey.A and <= EngineKey.Z => SilkKey.A + (k - EngineKey.A),
        >= EngineKey.D0 and <= EngineKey.D9 => SilkKey.Number0 + (k - EngineKey.D0),
        >= EngineKey.F1 and <= EngineKey.F12 => SilkKey.F1 + (k - EngineKey.F1),
        >= EngineKey.Keypad0 and <= EngineKey.Keypad9 => SilkKey.Keypad0 + (k - EngineKey.Keypad0),
        EngineKey.KeypadAdd => SilkKey.KeypadAdd,
        EngineKey.KeypadSubtract => SilkKey.KeypadSubtract,
        EngineKey.Left => SilkKey.Left,
        EngineKey.Right => SilkKey.Right,
        EngineKey.Up => SilkKey.Up,
        EngineKey.Down => SilkKey.Down,
        EngineKey.Space => SilkKey.Space,
        EngineKey.Enter => SilkKey.Enter,
        EngineKey.Escape => SilkKey.Escape,
        EngineKey.Tab => SilkKey.Tab,
        EngineKey.PrintScreen => SilkKey.PrintScreen,
        EngineKey.Backspace => SilkKey.Backspace,
        EngineKey.PageUp => SilkKey.PageUp,
        EngineKey.PageDown => SilkKey.PageDown,
        EngineKey.Home => SilkKey.Home,
        EngineKey.End => SilkKey.End,
        EngineKey.Insert => SilkKey.Insert,
        EngineKey.Delete => SilkKey.Delete,
        EngineKey.LeftShift => SilkKey.ShiftLeft,
        EngineKey.RightShift => SilkKey.ShiftRight,
        EngineKey.LeftControl => SilkKey.ControlLeft,
        EngineKey.RightControl => SilkKey.ControlRight,
        EngineKey.LeftAlt => SilkKey.AltLeft,
        EngineKey.RightAlt => SilkKey.AltRight,
        EngineKey.Semicolon => SilkKey.Semicolon,
        EngineKey.Comma => SilkKey.Comma,
        EngineKey.Period => SilkKey.Period,
        EngineKey.Minus => SilkKey.Minus,
        EngineKey.Equal => SilkKey.Equal,
        EngineKey.Slash => SilkKey.Slash,
        EngineKey.Backslash => SilkKey.BackSlash,
        EngineKey.Grave => SilkKey.GraveAccent,
        EngineKey.LeftBracket => SilkKey.LeftBracket,
        EngineKey.RightBracket => SilkKey.RightBracket,
        EngineKey.Apostrophe => SilkKey.Apostrophe,
        _ => null,
    };

    /// <summary>The engine key for a window key: a copy of the game's KeyMap.Map, for the tests' round trip.</summary>
    public static EngineKey? ToEngine(SilkKey k) => k switch
    {
        >= SilkKey.A and <= SilkKey.Z => EngineKey.A + (k - SilkKey.A),
        >= SilkKey.Number0 and <= SilkKey.Number9 => EngineKey.D0 + (k - SilkKey.Number0),
        >= SilkKey.F1 and <= SilkKey.F12 => EngineKey.F1 + (k - SilkKey.F1),
        >= SilkKey.Keypad0 and <= SilkKey.Keypad9 => EngineKey.Keypad0 + (k - SilkKey.Keypad0),
        SilkKey.KeypadAdd => EngineKey.KeypadAdd,
        SilkKey.KeypadSubtract => EngineKey.KeypadSubtract,
        SilkKey.Left => EngineKey.Left,
        SilkKey.Right => EngineKey.Right,
        SilkKey.Up => EngineKey.Up,
        SilkKey.Down => EngineKey.Down,
        SilkKey.Space => EngineKey.Space,
        SilkKey.Enter => EngineKey.Enter,
        SilkKey.Escape => EngineKey.Escape,
        SilkKey.Tab => EngineKey.Tab,
        SilkKey.PrintScreen => EngineKey.PrintScreen,
        SilkKey.Backspace => EngineKey.Backspace,
        SilkKey.PageUp => EngineKey.PageUp,
        SilkKey.PageDown => EngineKey.PageDown,
        SilkKey.Home => EngineKey.Home,
        SilkKey.End => EngineKey.End,
        SilkKey.Insert => EngineKey.Insert,
        SilkKey.Delete => EngineKey.Delete,
        SilkKey.ShiftLeft => EngineKey.LeftShift,
        SilkKey.ShiftRight => EngineKey.RightShift,
        SilkKey.ControlLeft => EngineKey.LeftControl,
        SilkKey.ControlRight => EngineKey.RightControl,
        SilkKey.AltLeft => EngineKey.LeftAlt,
        SilkKey.AltRight => EngineKey.RightAlt,
        SilkKey.Semicolon => EngineKey.Semicolon,
        SilkKey.Comma => EngineKey.Comma,
        SilkKey.Period => EngineKey.Period,
        SilkKey.Minus => EngineKey.Minus,
        SilkKey.Equal => EngineKey.Equal,
        SilkKey.Slash => EngineKey.Slash,
        SilkKey.BackSlash => EngineKey.Backslash,
        SilkKey.GraveAccent => EngineKey.Grave,
        SilkKey.LeftBracket => EngineKey.LeftBracket,
        SilkKey.RightBracket => EngineKey.RightBracket,
        SilkKey.Apostrophe => EngineKey.Apostrophe,
        _ => null,
    };
}
