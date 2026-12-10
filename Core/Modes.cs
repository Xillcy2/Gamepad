namespace Gamepad.Core;

/// <summary>What the screen shows this frame, as the mod read it from the game (Game/Screen.cs); plain values so the rule can be tested.</summary>
public readonly record struct ScreenFacts
{
    /// <summary>No interface to drive yet (the boot, a loading screen).</summary>
    public bool NoInterface { get; init; }
    public bool TextFocus { get; init; }
    public bool SettingsOpen { get; init; }
    public bool Modal { get; init; }
    public bool Title { get; init; }
    public bool ContextMenu { get; init; }
    /// <summary>The pointer is over an open window (not the HUD).</summary>
    public bool OverWindow { get; init; }
    public bool BuildMode { get; init; }
    /// <summary>A window is open that Esc would close (the town panel does not count).</summary>
    public bool CanClose { get; init; }
    /// <summary>Only the title screen is open: Esc there quits the game at once.</summary>
    public bool BareTitle { get; init; }
    /// <summary>The pointer is over something a click acts on (a button, a person an order would go to): it slows down there.</summary>
    public bool OverTarget { get; init; }
    /// <summary>In the world, the pointer is on something with an extra option for Y (Game/Offers.cs): the world.context layer applies.</summary>
    public bool Context { get; init; }
    /// <summary>The pointer is over a window with tabs (the map window): the window.tabs layer applies.</summary>
    public bool Tabs { get; init; }
    /// <summary>Build mode is on, the pointer is over a window and Esc would close the build window (throwing the plan away): window.build applies.</summary>
    public bool BuildWindow { get; init; }
    /// <summary>In the world, the pointer is over the HUD (portraits, orders, the jobs list, a building's panel), not a window: world.hud applies.</summary>
    public bool Hud { get; init; }
    /// <summary>The save, load or import window is the top window (Delete there deletes the selected save): window.saves applies.</summary>
    public bool Saves { get; init; }
    /// <summary>The pointer is over the map of the map window (its tab showing): window.map applies and the right stick pans the map.</summary>
    public bool MapView { get; init; }
}

public static class Modes
{
    /// <summary>
    /// The mode: typing when a text box has the keyboard and the on-screen keyboard is wanted; a window whenever a menu, a message box, the settings
    /// or the title is up, a context menu is open or the pointer is over a window; build mode; else the world. A window under the pointer wins over
    /// build mode, so the build window's buttons work as buttons.
    /// </summary>
    public static PadMode Decide(in ScreenFacts f, bool keyboardWanted)
    {
        if (f.TextFocus && keyboardWanted) return PadMode.Typing;
        if (f.NoInterface || f.SettingsOpen || f.Modal || f.Title || f.ContextMenu || f.OverWindow) return PadMode.Window;
        if (f.BuildMode) return PadMode.Build;
        return PadMode.World;
    }
}
