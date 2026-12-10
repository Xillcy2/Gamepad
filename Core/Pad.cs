using System.Numerics;

namespace Gamepad.Core;

/// <summary>
/// A pad's buttons as one set of flags. The first fifteen are GLFW's gamepad buttons in GLFW's order (the bit is GLFW's button index), so a GLFW
/// state converts with a shift; the touchpad press and the extra button (Share, mic) come from SDL3 only; LT and RT are the triggers' presses,
/// which the mapper adds from the trigger values (readers never set them).
/// </summary>
[Flags]
public enum PadButton : uint
{
    None = 0,
    A = 1u << 0, B = 1u << 1, X = 1u << 2, Y = 1u << 3,
    LB = 1u << 4, RB = 1u << 5, View = 1u << 6, Menu = 1u << 7, Guide = 1u << 8,
    LS = 1u << 9, RS = 1u << 10,
    DUp = 1u << 11, DRight = 1u << 12, DDown = 1u << 13, DLeft = 1u << 14,
    Touchpad = 1u << 15, Misc = 1u << 16,
    LT = 1u << 17, RT = 1u << 18,
}

/// <summary>Which family of prompts a pad gets: Xbox letters or PlayStation shapes. Generic pads show the Xbox ones.</summary>
public enum PadKind { None, Xbox, PlayStation, Generic }

/// <summary>
/// One reading of a pad. Sticks are -1..1 with y positive DOWN (GLFW's and SDL's convention), raw (no dead zone); triggers 0..1.
/// The touchpad and motion fields are filled by the SDL3 reader only.
/// </summary>
public readonly record struct PadFrame(
    bool Connected,
    PadKind Kind,
    string Name,
    PadButton Buttons,
    Vector2 Left,
    Vector2 Right,
    float LeftTrigger,
    float RightTrigger,
    Vector2? Touch = null,
    int Fingers = 0,
    Vector3? Gyro = null)
{
    public static PadFrame None { get; } = new(false, PadKind.None, "", PadButton.None, Vector2.Zero, Vector2.Zero, 0, 0);

    public bool Has(PadButton b) => (Buttons & b) != 0;
}

/// <summary>The controls as the mod names them, one flag each, in the order prompts and the settings page list them.</summary>
public static class Controls
{
    public static readonly PadButton[] All =
    [
        PadButton.A, PadButton.B, PadButton.X, PadButton.Y, PadButton.LB, PadButton.RB, PadButton.LT, PadButton.RT,
        PadButton.DUp, PadButton.DDown, PadButton.DLeft, PadButton.DRight, PadButton.LS, PadButton.RS, PadButton.View, PadButton.Menu,
        PadButton.Touchpad,
    ];

    /// <summary>The name a layout file uses for a control (the Xbox name), or null for a flag that is not one control.</summary>
    public static string? FileName(PadButton b) => b switch
    {
        PadButton.A => "A", PadButton.B => "B", PadButton.X => "X", PadButton.Y => "Y",
        PadButton.LB => "LB", PadButton.RB => "RB", PadButton.LT => "LT", PadButton.RT => "RT",
        PadButton.DUp => "DUp", PadButton.DDown => "DDown", PadButton.DLeft => "DLeft", PadButton.DRight => "DRight",
        PadButton.LS => "LS", PadButton.RS => "RS", PadButton.View => "View", PadButton.Menu => "Menu", PadButton.Touchpad => "Touchpad",
        _ => null,
    };

    /// <summary>A layout file's control name (also the PlayStation names: Cross, Circle, L1, Options ...), case-insensitive.</summary>
    public static PadButton? Parse(string name) => name.Trim().ToLowerInvariant() switch
    {
        "a" or "cross" => PadButton.A,
        "b" or "circle" => PadButton.B,
        "x" or "square" => PadButton.X,
        "y" or "triangle" => PadButton.Y,
        "lb" or "l1" => PadButton.LB,
        "rb" or "r1" => PadButton.RB,
        "lt" or "l2" => PadButton.LT,
        "rt" or "r2" => PadButton.RT,
        "dup" or "up" => PadButton.DUp,
        "ddown" or "down" => PadButton.DDown,
        "dleft" or "left" => PadButton.DLeft,
        "dright" or "right" => PadButton.DRight,
        "ls" or "l3" => PadButton.LS,
        "rs" or "r3" => PadButton.RS,
        "view" or "back" or "share" or "create" => PadButton.View,
        "menu" or "start" or "options" => PadButton.Menu,
        "touchpad" => PadButton.Touchpad,
        _ => null,
    };

    /// <summary>What the player reads on the pad: Xbox names, or PlayStation names for a PlayStation pad.</summary>
    public static string Label(PadButton b, PadKind kind)
    {
        bool ps = kind == PadKind.PlayStation;
        return b switch
        {
            PadButton.A => ps ? "Cross" : "A",
            PadButton.B => ps ? "Circle" : "B",
            PadButton.X => ps ? "Square" : "X",
            PadButton.Y => ps ? "Triangle" : "Y",
            PadButton.LB => ps ? "L1" : "LB",
            PadButton.RB => ps ? "R1" : "RB",
            PadButton.LT => ps ? "L2" : "LT",
            PadButton.RT => ps ? "R2" : "RT",
            PadButton.DUp => "D-pad up",
            PadButton.DDown => "D-pad down",
            PadButton.DLeft => "D-pad left",
            PadButton.DRight => "D-pad right",
            PadButton.LS => ps ? "L3" : "Left stick press",
            PadButton.RS => ps ? "R3" : "Right stick press",
            PadButton.View => ps ? "Create" : "View",
            PadButton.Menu => ps ? "Options" : "Menu",
            PadButton.Touchpad => "Touchpad press",
            _ => b.ToString(),
        };
    }

    /// <summary>The prompt picture's name in the atlas (tools/make_prompts.py).</summary>
    public static string Glyph(PadButton b, PadKind kind)
    {
        bool ps = kind == PadKind.PlayStation;
        return b switch
        {
            PadButton.A => ps ? "ps.cross" : "xb.a",
            PadButton.B => ps ? "ps.circle" : "xb.b",
            PadButton.X => ps ? "ps.square" : "xb.x",
            PadButton.Y => ps ? "ps.triangle" : "xb.y",
            PadButton.LB => ps ? "ps.l1" : "xb.lb",
            PadButton.RB => ps ? "ps.r1" : "xb.rb",
            PadButton.LT => ps ? "ps.l2" : "xb.lt",
            PadButton.RT => ps ? "ps.r2" : "xb.rt",
            PadButton.DUp => "dpad.up",
            PadButton.DDown => "dpad.down",
            PadButton.DLeft => "dpad.left",
            PadButton.DRight => "dpad.right",
            PadButton.LS => ps ? "ps.l3" : "xb.ls",
            PadButton.RS => ps ? "ps.r3" : "xb.rs",
            PadButton.View => ps ? "ps.create" : "xb.view",
            PadButton.Menu => ps ? "ps.options" : "xb.menu",
            PadButton.Touchpad => "ps.touchpad",
            PromptPairs.Whole => "dpad",
            _ => "xb.a",
        };
    }

    /// <summary>Short text for a prompt when the pictures cannot be drawn.</summary>
    public static string Short(PadButton b, PadKind kind) => b switch
    {
        PadButton.DUp => "Up",
        PadButton.DDown => "Down",
        PadButton.DLeft => "Left",
        PadButton.DRight => "Right",
        PadButton.LS => kind == PadKind.PlayStation ? "L3" : "LS",
        PadButton.RS => kind == PadKind.PlayStation ? "R3" : "RS",
        PadButton.Touchpad => "Pad",
        PromptPairs.Whole => "D-pad",
        _ => Label(b, kind),
    };
}
