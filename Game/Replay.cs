using System.Numerics;
using Silk.NET.Input;
using SilkKey = Silk.NET.Input.Key;
using SilkButton = Silk.NET.Input.MouseButton;

namespace Gamepad;

/// <summary>
/// The pad drives the game the way a mouse and keyboard do: it raises the same Silk.NET events the window raises (KeyDown, KeyUp, KeyChar,
/// MouseDown, MouseUp, MouseMove, Scroll) on the keyboard and mouse the game listens to, and moves the real (hidden) cursor, where the game draws
/// its pointer. Every screen then works as it does with a mouse. Keys the pad holds also read as held to <c>IsKeyPressed</c> (the game asks the
/// physical keyboard for Ctrl and Alt), through the patch in Hooks.
/// </summary>
static class Replay
{
    internal static IInputContext? Context;
    internal static IKeyboard? Keyboard;
    internal static IMouse? Mouse;

    /// <summary>True while the mod raises an event (the watchers below then know it was not a real key or click).</summary>
    internal static bool Replaying { get; private set; }

    /// <summary>Keys the pad holds that <c>IsKeyPressed</c> reports as down.</summary>
    static readonly HashSet<SilkKey> virtualHeld = [];
    /// <summary>Keys the pad has sent down (with KeyDown) and not yet up: let go when the pad or the window goes away.</summary>
    static readonly HashSet<SilkKey> sentDown = [];
    static readonly HashSet<SilkButton> buttonsDown = [];

    /// <summary>When the player last used the real keyboard or mouse (the prompts hide, the keyboard does not pop up).</summary>
    internal static double LastRealInput;
    internal static bool RealKeyboardLast;

    public static bool Ready => Keyboard is not null && Mouse is not null;

    /// <summary>The game's input context, from the patch on Silk's CreateInput (the game makes it after the mods are initialised).</summary>
    public static void Capture(IInputContext context)
    {
        if (ReferenceEquals(Context, context)) return;
        Context = context;
        Keyboard = context.Keyboards.Count > 0 ? context.Keyboards[0] : null;
        Mouse = context.Mice.Count > 0 ? context.Mice[0] : null;
        if (Keyboard is not null) Keyboard.KeyDown += (_, _, _) => { if (!Replaying) Real(true); };
        if (Mouse is not null)
        {
            Mouse.MouseDown += (_, _) => { if (!Replaying) Real(false); };
            Mouse.Scroll += (_, _) => { if (!Replaying) Real(false); };
        }
        Health.Log($"input: the game's keyboard and mouse captured ({context.Keyboards.Count} keyboard(s), {context.Mice.Count} mouse/mice)");
    }

    static void Real(bool keyboard)
    {
        LastRealInput = Frame.Now;
        RealKeyboardLast = keyboard;
    }

    public static void MarkRealPointerMove() => LastRealInput = Frame.Now;

    public static bool IsVirtuallyHeld(SilkKey key) => virtualHeld.Contains(key);

    /// <summary>Whether the pad holds a mouse button down (sent MouseDown, no MouseUp yet).</summary>
    public static bool IsButtonDown(SilkButton button) => buttonsDown.Contains(button);

    // ------------------------------------------------------------------ keys

    public static void KeyDown(SilkKey key, bool alsoHeld = true)
    {
        if (Keyboard is null || Link.KeyDownField?.GetValue(Keyboard) is not Action<IKeyboard, SilkKey, int> raise) return;
        if (alsoHeld) virtualHeld.Add(key);
        sentDown.Add(key);
        Raise(() => raise(Keyboard, key, 0));
    }

    public static void KeyUp(SilkKey key)
    {
        virtualHeld.Remove(key);
        if (!sentDown.Remove(key)) return;
        if (Keyboard is null || Link.KeyUpField?.GetValue(Keyboard) is not Action<IKeyboard, SilkKey, int> raise) return;
        Raise(() => raise(Keyboard, key, 0));
    }

    /// <summary>A key read as held by <c>IsKeyPressed</c> only, with no KeyDown (Ctrl for a pick-up, Alt for a loot: the game reads them from the keyboard).</summary>
    public static void HoldOnly(SilkKey key, bool held)
    {
        if (held) virtualHeld.Add(key); else virtualHeld.Remove(key);
    }

    public static void Type(char c)
    {
        if (Keyboard is null || Link.KeyCharField?.GetValue(Keyboard) is not Action<IKeyboard, char> raise) return;
        Raise(() => raise(Keyboard, c));
    }

    // ------------------------------------------------------------------ the mouse

    public static void MouseDown(SilkButton button)
    {
        if (Mouse is null || Link.MouseDownField?.GetValue(Mouse) is not Action<IMouse, SilkButton> raise) return;
        buttonsDown.Add(button);
        Raise(() => raise(Mouse, button));
    }

    public static void MouseUp(SilkButton button)
    {
        if (!buttonsDown.Remove(button)) return;
        if (Mouse is null || Link.MouseUpField?.GetValue(Mouse) is not Action<IMouse, SilkButton> raise) return;
        Raise(() => raise(Mouse, button));
    }

    public static void Scroll(float notches)
    {
        if (Mouse is null || notches == 0 || Link.ScrollField?.GetValue(Mouse) is not Action<IMouse, ScrollWheel> raise) return;
        Raise(() => raise(Mouse, new ScrollWheel(0, notches)));
    }

    /// <summary>Where the game's pointer is, in window coordinates (the real cursor, or the pad's pointer in VirtualCursor mode).</summary>
    public static Vector2? Cursor => Mouse?.Position;

    internal static bool ReadingRealCursor;

    /// <summary>Where the real cursor is, whatever the mode (the VirtualCursor patch steps aside for this read).</summary>
    public static Vector2? RealCursor
    {
        get
        {
            ReadingRealCursor = true;
            try { return Mouse?.Position; }
            finally { ReadingRealCursor = false; }
        }
    }

    /// <summary>Moves the real cursor (the game draws its pointer there) and tells the game at once, as the window would on its next poll.</summary>
    public static bool MoveCursor(Vector2 to)
    {
        if (Mouse is null) return false;
        if (VirtualCursor.On)
        {
            VirtualCursor.Position = to;
            if (Link.MouseMoveField?.GetValue(Mouse) is Action<IMouse, Vector2> move) Raise(() => move(Mouse, to));
            return true;
        }
        try { Mouse.Position = to; }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Health.Error("moving the pointer", e);
            return false;
        }
        if (Link.MouseMoveField?.GetValue(Mouse) is Action<IMouse, Vector2> raise) Raise(() => raise(Mouse, to));
        return true;
    }

    static void Raise(Action a)
    {
        bool was = Replaying;
        Replaying = true;
        try { a(); }
        finally { Replaying = was; }
    }

    /// <summary>Lets go of every key and button the pad holds (the pad or the window went away, the mod was switched off).</summary>
    public static void ReleaseEverything()
    {
        foreach (var b in buttonsDown.ToArray()) MouseUp(b);
        foreach (var k in sentDown.ToArray()) KeyUp(k);
        virtualHeld.Clear();
    }

    public static string Describe() =>
        $"{(Ready ? "captured" : "not captured")}; held {(virtualHeld.Count == 0 ? "nothing" : string.Join("+", virtualHeld))}"
        + (buttonsDown.Count > 0 ? $", mouse {string.Join("+", buttonsDown)}" : "");
}
