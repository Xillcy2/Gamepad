namespace Gamepad.Core;

/// <summary>
/// How an action follows its control: <see cref="Held"/> starts on the press and ends on the release (a mouse button, a modifier key, a layer);
/// <see cref="Instant"/> happens once; <see cref="Repeat"/> happens on the press and again while the control is held (moving between buttons).
/// </summary>
public enum ActionKind { None, Held, Instant, Repeat }

/// <summary>Where an action belongs, for the settings page's lists and the layout file's checks.</summary>
[Flags]
public enum ActionModes { None = 0, World = 1, Window = 2, Build = 4, Typing = 8, Any = World | Window | Build }

/// <summary>
/// One thing a control can do: its id (the layout file's word), the label the settings page and the help show, a short prompt word. A
/// <see cref="LongHold"/> action, given as a control's hold, needs the long hold time (MapperSettings.LongHoldSeconds): it throws work away.
/// </summary>
public sealed record ActionInfo(string Id, string Label, string Prompt, ActionKind Kind, ActionModes Modes, bool LongHold = false);

/// <summary>
/// The actions the mod knows. What each one does in the game is the actuator's (Game/Actuator.cs): keys are sent by the player's own bindings
/// where the game has an action for it, so a rebind on the Controls page keeps working.
/// </summary>
public static class Actions
{
    public const string None = "none";

    // Held: follow the control.
    public const string Click = "click", Command = "command", Shift = "shift", Highlight = "highlight", CameraLayer = "camera.layer",
        StancesLayer = "layer.stances", MapZoomLayer = "layer.mapzoom", TiltUp = "camera.tiltup", TiltDown = "camera.tiltdown",
        BuildRotateLeft = "build.rotleft", BuildRotateRight = "build.rotright", BuildRaise = "build.raise", BuildLower = "build.lower",
        BuildTiltUp = "build.tiltup", BuildTiltDown = "build.tiltdown",
        KeyBack = "osk.back", KeyCaretLeft = "osk.caretleft", KeyCaretRight = "osk.caretright";

    // Instant.
    public const string Close = "close", Menu = "menu", Pause = "pause", SpeedNext = "speed.next", Speed1 = "speed.1", Speed2 = "speed.2",
        Speed3 = "speed.3", Inventory = "inventory", Stats = "stats", Map = "map", Faction = "faction", Research = "research",
        Crafting = "crafting", Build = "build", Help = "help", SquadNext = "squad.next", SquadAll = "squad.all", CharNext = "char.next",
        CharPrev = "char.prev", CharFocus = "char.focus", CharFollow = "char.follow", Stop = "stop", OpenKeyboard = "keyboard",
        BuildUndo = "build.undo", BuildConfirm = "build.confirm", BuildExit = "build.exit", BuildCancel = "build.cancel", BuildJump = "build.jump",
        FloorUp = "floor.up", FloorDown = "floor.down", DeleteSave = "save.delete", PageUp = "page.up", PageDown = "page.down",
        Context = "context", TabPrev = "tab.prev", TabNext = "tab.next", QuickSave = "quicksave", Screenshot = "screenshot", HideInterface = "hideui",
        OrderBlock = "order.block", OrderHold = "order.hold", OrderPassive = "order.passive", OrderJobs = "order.jobs",
        OrderRanged = "order.ranged", OrderSneak = "order.sneak", OrderTaunt = "order.taunt", OrderRunSpeed = "order.runspeed",
        OrderMedic = "order.medic", OrderRescue = "order.rescue", OrderRest = "order.rest", OrderPutDown = "order.putdown",
        OrderProspect = "order.prospect",
        KeyPress = "osk.press", KeySpace = "osk.space", KeyShift = "osk.shift", KeyEnter = "osk.enter", KeyDone = "osk.done",
        KeySymbols = "osk.symbols";

    // Repeat.
    public const string SnapUp = "snap.up", SnapDown = "snap.down", SnapLeft = "snap.left", SnapRight = "snap.right",
        KeyUp = "osk.up", KeyDown = "osk.down", KeyLeft = "osk.left", KeyRight = "osk.right";

    const ActionModes W = ActionModes.World, Wi = ActionModes.Window, B = ActionModes.Build, T = ActionModes.Typing, Any = ActionModes.Any;

    static readonly ActionInfo[] List =
    [
        new(None, "Nothing", "", ActionKind.None, Any | T),
        new(Click, "Click (left mouse button): select, press, lift", "Select", ActionKind.Held, Any),
        new(Command, "Order (right mouse button): tap for the order, hold for the menu", "Order", ActionKind.Held, Any),
        new(Shift, "Shift: add to the selection, queue the order", "Shift", ActionKind.Held, Any),
        new(Highlight, "Highlight signs, outlines and item labels", "Highlight", ActionKind.Held, W | B),
        new(CameraLayer, "Camera: right stick turns and zooms", "Camera", ActionKind.Held, W | B),
        new(StancesLayer, "Stances: held, the strip shows the stances on the face buttons and the D-pad", "Stances", ActionKind.Held, W),
        new(MapZoomLayer, "Over the map: held, the right stick zooms it instead of panning", "Zoom", ActionKind.Held, Wi),
        new(TiltUp, "Tilt the camera up", "Tilt up", ActionKind.Held, W | B),
        new(TiltDown, "Tilt the camera down", "Tilt down", ActionKind.Held, W | B),
        new(BuildRotateLeft, "Turn the building left", "Turn", ActionKind.Held, B),
        new(BuildRotateRight, "Turn the building right", "Turn", ActionKind.Held, B),
        new(BuildRaise, "Raise the building", "Raise", ActionKind.Held, B),
        new(BuildLower, "Lower the building", "Lower", ActionKind.Held, B),
        new(BuildTiltUp, "Tilt the building up (the game's slope keys)", "Slope", ActionKind.Held, B),
        new(BuildTiltDown, "Tilt the building down (the game's slope keys)", "Slope", ActionKind.Held, B),
        new(KeyBack, "Keyboard: delete the letter before", "Delete", ActionKind.Held, T),
        new(KeyCaretLeft, "Keyboard: move the cursor left", "Cursor", ActionKind.Held, T),
        new(KeyCaretRight, "Keyboard: move the cursor right", "Cursor", ActionKind.Held, T),

        new(Close, "Close the top window", "Close", ActionKind.Instant, Any),
        new(Menu, "Game menu (Esc)", "Menu", ActionKind.Instant, Any),
        new(Pause, "Pause or resume", "Pause", ActionKind.Instant, Any),
        new(SpeedNext, "Next game speed (1x, 2x, 5x)", "Speed", ActionKind.Instant, Any),
        new(Speed1, "Game speed 1x", "1x", ActionKind.Instant, Any),
        new(Speed2, "Game speed 2x", "2x", ActionKind.Instant, Any),
        new(Speed3, "Game speed 5x", "5x", ActionKind.Instant, Any),
        new(Inventory, "Inventory", "Inventory", ActionKind.Instant, Any),
        new(Stats, "Character stats", "Stats", ActionKind.Instant, Any),
        new(Map, "World map", "Map", ActionKind.Instant, Any),
        new(Faction, "Faction", "Faction", ActionKind.Instant, Any),
        new(Research, "Research", "Research", ActionKind.Instant, Any),
        new(Crafting, "Crafting", "Crafting", ActionKind.Instant, Any),
        new(Build, "Build", "Build", ActionKind.Instant, Any),
        new(Help, "Tutorials", "Tutorials", ActionKind.Instant, Any),
        new(SquadNext, "Next squad", "Squad", ActionKind.Instant, W),
        new(SquadAll, "Select the whole squad", "All", ActionKind.Instant, W),
        new(CharNext, "Next character", "Next", ActionKind.Instant, W),
        new(CharPrev, "Previous character", "Previous", ActionKind.Instant, W),
        new(CharFocus, "Centre the camera on the selected character", "Centre", ActionKind.Instant, W | B),
        new(CharFollow, "The camera follows the selected character (again: stops)", "Follow", ActionKind.Instant, W | B),
        new(Stop, "Stop", "Stop", ActionKind.Instant, W),
        new(OpenKeyboard, "On-screen keyboard", "Keyboard", ActionKind.Instant, Wi),
        new(BuildUndo, "Undo the last piece (or the wall being laid)", "Undo", ActionKind.Instant, B | Wi),
        new(BuildConfirm, "Confirm: build what you placed and leave build mode (the build window's Confirm)", "Confirm", ActionKind.Instant, B | Wi),
        new(BuildExit, "Done: build what you placed (if anything) and leave build mode", "Done", ActionKind.Instant, B),
        new(BuildCancel, "Cancel all: leave build mode and throw away what you placed (asks first when something is placed)", "Cancel all",
            ActionKind.Instant, B | Wi, LongHold: true),
        new(BuildJump, "Jump the pointer to the build window's list, and back to the world", "Window", ActionKind.Instant, B | Wi),
        new(FloorUp, "View the floor above (the game's floor up key)", "Floor up", ActionKind.Instant, W),
        new(FloorDown, "View the floor below (the game's floor down key)", "Floor down", ActionKind.Instant, W),
        new(DeleteSave, "Delete the selected save (the save and load windows; the game asks first)", "Delete", ActionKind.Instant, Wi),
        new(PageUp, "Page up (the settings: scroll up a page)", "Page up", ActionKind.Instant, Wi),
        new(PageDown, "Page down (the settings: scroll down a page)", "Page down", ActionKind.Instant, Wi),
        new(Context, "The extra option for what is under the pointer (the strip's second line names it)", "More", ActionKind.Instant, W),
        new(TabPrev, "The previous tab of the window under the pointer", "Tab", ActionKind.Instant, Wi),
        new(TabNext, "The next tab of the window under the pointer", "Tab", ActionKind.Instant, Wi),
        new(QuickSave, "Quicksave", "Save", ActionKind.Instant, Any),
        new(Screenshot, "Screenshot", "Picture", ActionKind.Instant, Any),
        new(HideInterface, "Hide the interface", "Hide UI", ActionKind.Instant, Any),
        new(OrderBlock, "Block", "Block", ActionKind.Instant, W),
        new(OrderHold, "Hold position", "Hold", ActionKind.Instant, W),
        new(OrderPassive, "Passive", "Passive", ActionKind.Instant, W),
        new(OrderJobs, "Jobs", "Jobs", ActionKind.Instant, W),
        new(OrderRanged, "Ranged", "Ranged", ActionKind.Instant, W),
        new(OrderSneak, "Sneak", "Sneak", ActionKind.Instant, W),
        new(OrderTaunt, "Taunt", "Taunt", ActionKind.Instant, W),
        new(OrderRunSpeed, "Run speed", "Run speed", ActionKind.Instant, W),
        new(OrderMedic, "Medic", "Medic", ActionKind.Instant, W),
        new(OrderRescue, "Rescue", "Rescue", ActionKind.Instant, W),
        new(OrderRest, "Rest", "Rest", ActionKind.Instant, W),
        new(OrderPutDown, "Put down", "Put down", ActionKind.Instant, W),
        new(OrderProspect, "Prospect", "Prospect", ActionKind.Instant, W),
        new(KeyPress, "Keyboard: type the key", "Type", ActionKind.Instant, T),
        new(KeySpace, "Keyboard: space", "Space", ActionKind.Instant, T),
        new(KeyShift, "Keyboard: capitals", "Shift", ActionKind.Instant, T),
        new(KeyEnter, "Keyboard: enter", "Enter", ActionKind.Instant, T),
        new(KeyDone, "Keyboard: close it", "Done", ActionKind.Instant, T),
        new(KeySymbols, "Keyboard: symbols", "Symbols", ActionKind.Instant, T),

        new(SnapUp, "Jump the pointer to the button above", "Move", ActionKind.Repeat, Wi),
        new(SnapDown, "Jump the pointer to the button below", "Move", ActionKind.Repeat, Wi),
        new(SnapLeft, "Jump the pointer to the button to the left", "Move", ActionKind.Repeat, Wi),
        new(SnapRight, "Jump the pointer to the button to the right", "Move", ActionKind.Repeat, Wi),
        new(KeyUp, "Keyboard: up", "Move", ActionKind.Repeat, T),
        new(KeyDown, "Keyboard: down", "Move", ActionKind.Repeat, T),
        new(KeyLeft, "Keyboard: left", "Move", ActionKind.Repeat, T),
        new(KeyRight, "Keyboard: right", "Move", ActionKind.Repeat, T),
    ];

    public static readonly IReadOnlyDictionary<string, ActionInfo> ById = List.ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<ActionInfo> AllActions => List;

    public static ActionInfo Info(string id) => ById.TryGetValue(id, out var a) ? a : List[0];

    public static ActionKind Kind(string id) => Info(id).Kind;

    public static bool Exists(string id) => ById.ContainsKey(id);

    /// <summary>
    /// The prompt word for an action in a mode, where the same action does something else there: in build mode the left button places the
    /// building, the right button clears it (or the wall being laid) and Shift is the fine height step; over the build window the jump goes back
    /// to the world.
    /// </summary>
    public static string PromptIn(PadMode mode, string id) => (mode, id) switch
    {
        (PadMode.Build, Click) => "Place",
        (PadMode.Build, Command) => "Clear",
        (PadMode.Build, Shift) => "Fine",
        (PadMode.Window, BuildJump) => "World",
        _ => Info(id).Prompt,
    };

    /// <summary>The actions the mapper handles itself (layers, camera tilt, the keyboard's own keys): they never reach the actuator.</summary>
    public static bool Internal(string id) => id is CameraLayer or StancesLayer or MapZoomLayer or TiltUp or TiltDown
        or KeyPress or KeySpace or KeyShift or KeySymbols or KeyUp or KeyDown or KeyLeft or KeyRight;
}
