using Gamepad.Core;
using Meitou.Modding;

namespace Gamepad;

/// <summary>A world control's action on the settings page (an enum, so the page lists them all; the layout file uses the action ids).</summary>
public enum PadAction
{
    Nothing, Click, Order, Shift, Highlight, CameraButton, Stances, Close, GameMenu, Pause, NextSpeed, Speed1x, Speed2x, Speed5x,
    Inventory, Stats, Map, Faction, Research, Crafting, Build, Tutorials, NextSquad, WholeSquad, NextCharacter, PreviousCharacter, CentreCamera,
    FollowCamera, Stop, Quicksave, Screenshot, HideInterface, Block, HoldPosition, Passive, Jobs, Ranged, Sneak, Taunt, RunSpeed, Medic, Rescue,
    Rest, PutDown, Prospect,
}

/// <summary>A stance slot's choice on the settings page (LT held): one of the game's order toggles or helpers.</summary>
public enum PadStance { Nothing, Block, Passive, HoldPosition, Ranged, Sneak, Taunt, Jobs, RunSpeed, Medic, Rescue, Rest, PutDown, Prospect }

/// <summary>
/// Gamepad's group on the game's Settings &gt; Mod settings page. The game sets these properties on the interface's thread; every change rebuilds
/// <see cref="Options.Current"/>. The button settings change the world controls; the layout file (Gamepad.layout.json) changes any layer.
/// </summary>
public sealed class SettingsPage
{
    [Setting("Controller support", Hint = "Play with an Xbox or PlayStation pad. Off: the pad does nothing.")]
    public bool Enabled { get; set; } = true;

    [Setting("Read the pad with", Options = ["GLFW (built in)", "SDL3 (rumble, touchpad, motion, light bar)", "Recorded file"],
        Hint = "GLFW is the game's own and needs nothing else. SDL3 adds rumble, the PlayStation touchpad, motion aiming and the light bar. Restart to switch.")]
    public string Reader { get; set; } = "GLFW (built in)";

    [Setting("Button prompts", Options = ["While the pad is used", "Always", "Off"], Hint = "The strip at the top that shows what the buttons do here.")]
    public string Prompts { get; set; } = "While the pad is used";

    [Setting("Prompt place", Options = ["Top left", "Top centre", "Bottom centre"], Hint = "Where the prompt strip and the mod's notices go.")]
    public string PromptPlace { get; set; } = "Top left";

    [Setting("Prompt pictures", Options = ["Match the pad", "Xbox", "PlayStation"], Hint = "Which buttons the prompts show.")]
    public string PromptStyle { get; set; } = "Match the pad";

    [Setting("Pointer stick", Options = ["Left", "Right"], Hint = "The stick that moves the pointer; the other one moves the camera or scrolls.")]
    public string PointerStick { get; set; } = "Left";

    [Setting("Pointer", Options = ["Moves the real cursor", "Game's pointer only"],
        Hint = "Game's pointer only: the pad never moves your mouse cursor (for Wayland, remote desktop, or several screens). Chosen by itself where the cursor can't move.")]
    public string PointerMode { get; set; } = "Moves the real cursor";

    [Setting("Pointer speed", Min = 0.3, Max = 3, Step = 0.1, Hint = "Screen heights the pointer crosses in a second at full tilt.")]
    public double PointerSpeed { get; set; } = 1.1;

    [Setting("Pointer precision", Min = 1, Max = 3, Step = 0.1, Hint = "Higher: slower near the centre of the stick, for small moves.")]
    public double PointerCurve { get; set; } = 2;

    [Setting("Slow over buttons and people", Hint = "The pointer slows down over something a click would act on, so it is easy to stop there.")]
    public bool SlowOverTargets { get; set; } = true;

    [Setting("Stick dead zone", Min = 0.05, Max = 0.4, Step = 0.01, Hint = "How far a stick must move before it counts. Raise it if the pointer drifts.")]
    public double DeadZone { get; set; } = 0.15;

    [Setting("Camera move speed", Min = 0.2, Max = 3, Step = 0.1, Hint = "The camera stick's pan speed (the game's camera speed times this).")]
    public double CameraPan { get; set; } = 1;

    [Setting("Camera turn speed", Min = 0.2, Max = 3, Step = 0.1, Hint = "With the camera button held: how fast the stick turns the camera.")]
    public double CameraTurn { get; set; } = 1;

    [Setting("Camera zoom speed", Min = 0.2, Max = 3, Step = 0.1, Hint = "With the camera button held: how fast the stick zooms.")]
    public double CameraZoom { get; set; } = 1;

    [Setting("Invert zoom", Hint = "Push the stick up to zoom out instead of in.")]
    public bool InvertZoom { get; set; }

    [Setting("List scroll speed", Min = 2, Max = 30, Step = 1, Hint = "Wheel notches a second when the stick scrolls a list at full tilt.")]
    public int ScrollRate { get; set; } = 10;

    [Setting("Hold time (seconds)", Min = 0.2, Max = 0.8, Step = 0.05, Hint = "How long a button is held for its second action (X: next speed, Y: stats).")]
    public double HoldSeconds { get; set; } = 0.35;

    [Setting("Y for what you point at", Hint = "Over something with options (a rock, a downed person, a door ...) Y gives its best extra option; the strip's second line names it. Off: Y is always the inventory.")]
    public bool ContextButtons { get; set; } = true;

    [Setting("Pull toward people", Min = 0, Max = 1, Step = 0.1, Hint = "While the stick moves the pointer toward someone, it bends onto them (never holds it back). 0: off.")]
    public double PointerPull { get; set; } = 0.5;

    [Setting("On-screen keyboard", Options = ["When a text box is picked with the pad", "Always", "Off"],
        Hint = "A keyboard on the screen for names. Off: use a real keyboard for text.")]
    public string Keyboard { get; set; } = "When a text box is picked with the pad";

    [Setting("Rumble", Options = ["Off", "When your people are hit", "Also when they land hits"], Hint = "Needs the SDL3 reader and a pad that rumbles.")]
    public string Rumble { get; set; } = "When your people are hit";

    [Setting("Rumble strength", Min = 0, Max = 1, Step = 0.05, Hint = "How strong the rumble is.")]
    public double RumbleStrength { get; set; } = 0.7;

    [Setting("Light bar", Options = ["Kenshi amber", "Red", "Blue", "Green", "White", "Off"], Hint = "A PlayStation pad's light bar colour (SDL3 reader).")]
    public string LightBar { get; set; } = "Kenshi amber";

    [Setting("Flash the light bar on hits", Hint = "The light bar flashes red when one of your people is hit (SDL3 reader).")]
    public bool LightFlash { get; set; } = true;

    [Setting("Touchpad moves the pointer", Hint = "A PlayStation pad's touchpad works as a laptop's (SDL3 reader).")]
    public bool TouchPointer { get; set; } = true;

    [Setting("Touchpad speed", Min = 0.3, Max = 3, Step = 0.1, Hint = "Screen heights the pointer moves for one slide across the touchpad.")]
    public double TouchSpeed { get; set; } = 1.2;

    [Setting("Motion aiming", Hint = "Turning the pad moves the pointer (SDL3 reader, a pad with a gyro: DualShock 4, DualSense, Switch Pro).")]
    public bool Motion { get; set; }

    [Setting("Motion speed", Min = 0.1, Max = 3, Step = 0.1, Hint = "Screen heights the pointer moves for each radian the pad turns.")]
    public double MotionSpeed { get; set; } = 0.6;

    // World controls (the layout file changes these and every other layer).
    [Setting("A / Cross", Hint = "In the world.")] public PadAction ButtonA { get; set; } = PadAction.Click;
    [Setting("B / Circle", Hint = "In the world.")] public PadAction ButtonB { get; set; } = PadAction.Close;
    [Setting("X / Square", Hint = "In the world, a quick press.")] public PadAction ButtonX { get; set; } = PadAction.Pause;
    [Setting("X / Square held", Hint = "In the world, held for the hold time.")] public PadAction ButtonXHold { get; set; } = PadAction.NextSpeed;
    [Setting("Y / Triangle", Hint = "In the world, a quick press.")] public PadAction ButtonY { get; set; } = PadAction.Inventory;
    [Setting("Y / Triangle held", Hint = "In the world, held for the hold time.")] public PadAction ButtonYHold { get; set; } = PadAction.Stats;
    [Setting("LB / L1", Hint = "In the world.")] public PadAction ButtonLB { get; set; } = PadAction.CameraButton;
    [Setting("RB / R1", Hint = "In the world.")] public PadAction ButtonRB { get; set; } = PadAction.Shift;
    [Setting("LT / L2", Hint = "In the world. Held: the stances (below).")] public PadAction ButtonLT { get; set; } = PadAction.Stances;
    [Setting("RT / R2", Hint = "In the world.")] public PadAction ButtonRT { get; set; } = PadAction.Order;
    [Setting("D-pad up", Hint = "In the world, a quick press.")] public PadAction ButtonUp { get; set; } = PadAction.WholeSquad;
    [Setting("D-pad up held", Hint = "In the world, held for the hold time.")] public PadAction ButtonUpHold { get; set; } = PadAction.NextSquad;
    [Setting("D-pad down", Hint = "In the world.")] public PadAction ButtonDown { get; set; } = PadAction.Stop;
    [Setting("D-pad left", Hint = "In the world.")] public PadAction ButtonLeft { get; set; } = PadAction.PreviousCharacter;
    [Setting("D-pad right", Hint = "In the world.")] public PadAction ButtonRight { get; set; } = PadAction.NextCharacter;
    [Setting("Left stick press", Hint = "In the world.")] public PadAction ButtonLS { get; set; } = PadAction.Highlight;
    [Setting("Right stick press", Hint = "In the world.")] public PadAction ButtonRS { get; set; } = PadAction.FollowCamera;
    [Setting("View / Create", Hint = "In the world, a quick press.")] public PadAction ButtonView { get; set; } = PadAction.Map;
    [Setting("View / Create held", Hint = "In the world, held for the hold time.")] public PadAction ButtonViewHold { get; set; } = PadAction.Build;
    [Setting("Menu / Options", Hint = "In the world.")] public PadAction ButtonMenu { get; set; } = PadAction.GameMenu;

    // The stances: with LT held, these eight (the strip shows them, lit when on).
    [Setting("Stance: A / Cross", Hint = "With LT / L2 held.")] public PadStance StanceA { get; set; } = PadStance.Block;
    [Setting("Stance: B / Circle", Hint = "With LT / L2 held.")] public PadStance StanceB { get; set; } = PadStance.Passive;
    [Setting("Stance: X / Square", Hint = "With LT / L2 held.")] public PadStance StanceX { get; set; } = PadStance.HoldPosition;
    [Setting("Stance: Y / Triangle", Hint = "With LT / L2 held.")] public PadStance StanceY { get; set; } = PadStance.Ranged;
    [Setting("Stance: D-pad up", Hint = "With LT / L2 held.")] public PadStance StanceUp { get; set; } = PadStance.Sneak;
    [Setting("Stance: D-pad down", Hint = "With LT / L2 held.")] public PadStance StanceDown { get; set; } = PadStance.Jobs;
    [Setting("Stance: D-pad left", Hint = "With LT / L2 held.")] public PadStance StanceLeft { get; set; } = PadStance.Medic;
    [Setting("Stance: D-pad right", Hint = "With LT / L2 held.")] public PadStance StanceRight { get; set; } = PadStance.Rescue;

    /// <summary>The stance slots the page sets, in the strip's order.</summary>
    internal IEnumerable<(PadButton Control, PadStance Stance)> StanceSlots()
    {
        yield return (PadButton.A, StanceA);
        yield return (PadButton.B, StanceB);
        yield return (PadButton.X, StanceX);
        yield return (PadButton.Y, StanceY);
        yield return (PadButton.DUp, StanceUp);
        yield return (PadButton.DDown, StanceDown);
        yield return (PadButton.DLeft, StanceLeft);
        yield return (PadButton.DRight, StanceRight);
    }

    internal static string StanceId(PadStance s) => s switch
    {
        PadStance.Block => Actions.OrderBlock, PadStance.Passive => Actions.OrderPassive, PadStance.HoldPosition => Actions.OrderHold,
        PadStance.Ranged => Actions.OrderRanged, PadStance.Sneak => Actions.OrderSneak, PadStance.Taunt => Actions.OrderTaunt,
        PadStance.Jobs => Actions.OrderJobs, PadStance.RunSpeed => Actions.OrderRunSpeed, PadStance.Medic => Actions.OrderMedic,
        PadStance.Rescue => Actions.OrderRescue, PadStance.Rest => Actions.OrderRest, PadStance.PutDown => Actions.OrderPutDown,
        PadStance.Prospect => Actions.OrderProspect,
        _ => Actions.None,
    };

    /// <summary>The world controls the page sets, with the property's value (tap or hold).</summary>
    internal IEnumerable<(PadButton Control, bool Hold, PadAction Action)> Buttons()
    {
        yield return (PadButton.A, false, ButtonA);
        yield return (PadButton.B, false, ButtonB);
        yield return (PadButton.X, false, ButtonX);
        yield return (PadButton.X, true, ButtonXHold);
        yield return (PadButton.Y, false, ButtonY);
        yield return (PadButton.Y, true, ButtonYHold);
        yield return (PadButton.LB, false, ButtonLB);
        yield return (PadButton.RB, false, ButtonRB);
        yield return (PadButton.LT, false, ButtonLT);
        yield return (PadButton.RT, false, ButtonRT);
        yield return (PadButton.DUp, false, ButtonUp);
        yield return (PadButton.DUp, true, ButtonUpHold);
        yield return (PadButton.DDown, false, ButtonDown);
        yield return (PadButton.DLeft, false, ButtonLeft);
        yield return (PadButton.DRight, false, ButtonRight);
        yield return (PadButton.LS, false, ButtonLS);
        yield return (PadButton.RS, false, ButtonRS);
        yield return (PadButton.View, false, ButtonView);
        yield return (PadButton.View, true, ButtonViewHold);
        yield return (PadButton.Menu, false, ButtonMenu);
    }

    internal static string ActionId(PadAction a) => a switch
    {
        PadAction.Nothing => Actions.None, PadAction.Click => Actions.Click, PadAction.Order => Actions.Command, PadAction.Shift => Actions.Shift,
        PadAction.Highlight => Actions.Highlight, PadAction.CameraButton => Actions.CameraLayer, PadAction.Stances => Actions.StancesLayer,
        PadAction.Close => Actions.Close, PadAction.GameMenu => Actions.Menu,
        PadAction.Pause => Actions.Pause, PadAction.NextSpeed => Actions.SpeedNext, PadAction.Speed1x => Actions.Speed1,
        PadAction.Speed2x => Actions.Speed2, PadAction.Speed5x => Actions.Speed3, PadAction.Inventory => Actions.Inventory,
        PadAction.Stats => Actions.Stats, PadAction.Map => Actions.Map, PadAction.Faction => Actions.Faction, PadAction.Research => Actions.Research,
        PadAction.Crafting => Actions.Crafting, PadAction.Build => Actions.Build, PadAction.Tutorials => Actions.Help,
        PadAction.NextSquad => Actions.SquadNext, PadAction.WholeSquad => Actions.SquadAll, PadAction.NextCharacter => Actions.CharNext,
        PadAction.PreviousCharacter => Actions.CharPrev, PadAction.CentreCamera => Actions.CharFocus, PadAction.FollowCamera => Actions.CharFollow,
        PadAction.Stop => Actions.Stop, PadAction.Quicksave => Actions.QuickSave,
        PadAction.Screenshot => Actions.Screenshot, PadAction.HideInterface => Actions.HideInterface, PadAction.Block => Actions.OrderBlock,
        PadAction.HoldPosition => Actions.OrderHold, PadAction.Passive => Actions.OrderPassive, PadAction.Jobs => Actions.OrderJobs,
        PadAction.Ranged => Actions.OrderRanged, PadAction.Sneak => Actions.OrderSneak, PadAction.Taunt => Actions.OrderTaunt,
        PadAction.RunSpeed => Actions.OrderRunSpeed, PadAction.Medic => Actions.OrderMedic, PadAction.Rescue => Actions.OrderRescue,
        PadAction.Rest => Actions.OrderRest, PadAction.PutDown => Actions.OrderPutDown, PadAction.Prospect => Actions.OrderProspect,
        _ => Actions.None,
    };

    internal Options ToOptions() => new()
    {
        Enabled = Enabled,
        Reader = Reader.StartsWith("SDL3", StringComparison.Ordinal) ? ReaderKind.Sdl3 : Reader.StartsWith("Recorded", StringComparison.Ordinal) ? ReaderKind.Recorded : ReaderKind.Glfw,
        Prompts = Prompts switch { "Always" => PromptShow.Always, "Off" => PromptShow.Off, _ => PromptShow.WhileUsed },
        PromptPlace = PromptPlace switch { "Top centre" => PromptSpot.TopCentre, "Bottom centre" => PromptSpot.BottomCentre, _ => PromptSpot.TopLeft },
        PromptStyle = PromptStyle switch { "Xbox" => PadKind.Xbox, "PlayStation" => PadKind.PlayStation, _ => PadKind.None },
        Keyboard = Keyboard switch { "Always" => KeyboardShow.Always, "Off" => KeyboardShow.Off, _ => KeyboardShow.WhenPicked },
        Rumble = Rumble switch { "Off" => RumbleWhen.Off, "Also when they land hits" => RumbleWhen.Both, _ => RumbleWhen.Hurt },
        RumbleStrength = (float)RumbleStrength,
        LightBar = LightBar,
        LightFlash = LightFlash,
        VirtualPointer = PointerMode.StartsWith("Game", StringComparison.Ordinal),
        Mapper = new MapperSettings
        {
            DeadZone = (float)DeadZone,
            PointerSpeed = (float)PointerSpeed,
            PointerCurve = (float)PointerCurve,
            SlowOverTargets = SlowOverTargets,
            PointerOnRight = PointerStick == "Right",
            HoldSeconds = (float)HoldSeconds,
            CameraPan = (float)CameraPan,
            CameraTurn = (float)CameraTurn,
            CameraZoom = (float)CameraZoom,
            InvertZoom = InvertZoom,
            ScrollRate = ScrollRate,
            TouchMovesPointer = TouchPointer,
            TouchSpeed = (float)TouchSpeed,
            MotionAiming = Motion,
            MotionSpeed = (float)MotionSpeed,
        },
        WorldButtons = [.. Buttons().Select(b => (b.Control, b.Hold, ActionId(b.Action)))],
        StanceButtons = [.. StanceSlots().Select(b => (b.Control, StanceId(b.Stance)))],
        ContextButtons = ContextButtons,
        PointerPull = (float)PointerPull,
    };
}

public enum ReaderKind { Glfw, Sdl3, Recorded }
public enum PromptShow { WhileUsed, Always, Off }
public enum PromptSpot { TopLeft, TopCentre, BottomCentre }
public enum KeyboardShow { WhenPicked, Always, Off }
public enum RumbleWhen { Off, Hurt, Both }

/// <summary>The settings as the mod reads them: one immutable object, replaced whole when a setting changes. Read anywhere through <see cref="Current"/>.</summary>
public sealed record Options
{
    public static volatile Options Current = new SettingsPage().ToOptions();

    public bool Enabled { get; init; } = true;
    public ReaderKind Reader { get; init; }
    public PromptShow Prompts { get; init; }
    public PromptSpot PromptPlace { get; init; }
    /// <summary>None: match the pad.</summary>
    public PadKind PromptStyle { get; init; }
    public KeyboardShow Keyboard { get; init; }
    public RumbleWhen Rumble { get; init; } = RumbleWhen.Hurt;
    public float RumbleStrength { get; init; } = 0.7f;
    public string LightBar { get; init; } = "Kenshi amber";
    public bool LightFlash { get; init; } = true;
    public bool VirtualPointer { get; init; }
    public MapperSettings Mapper { get; init; } = new();
    public IReadOnlyList<(PadButton Control, bool Hold, string Action)> WorldButtons { get; init; } = [];
    /// <summary>The stances layer's controls as the settings page sets them.</summary>
    public IReadOnlyList<(PadButton Control, string Action)> StanceButtons { get; init; } = [];
    /// <summary>Y gives the extra option for the thing under the pointer (the world.context layer).</summary>
    public bool ContextButtons { get; init; } = true;
    /// <summary>The pull toward people, 0 (off) to 1.</summary>
    public float PointerPull { get; init; } = 0.5f;

    public (byte R, byte G, byte B) LightColour => LightBar switch
    {
        "Red" => (200, 30, 20),
        "Blue" => (30, 70, 220),
        "Green" => (40, 180, 60),
        "White" => (200, 200, 200),
        "Off" => (0, 0, 0),
        _ => (230, 140, 30),
    };

    public string Describe() => !Enabled ? "off" : string.Join(", ", new[]
    {
        Reader switch { ReaderKind.Sdl3 => "SDL3 reader", ReaderKind.Recorded => "recorded pad", _ => "GLFW reader" },
        $"pointer {(Mapper.PointerOnRight ? "right" : "left")} stick at {Mapper.PointerSpeed:0.0}",
        $"dead zone {Mapper.DeadZone:0.00}",
        Prompts switch { PromptShow.Off => "no prompts", PromptShow.Always => "prompts always", _ => "prompts while used" },
        Keyboard switch { KeyboardShow.Off => "no on-screen keyboard", KeyboardShow.Always => "keyboard always", _ => "keyboard when picked" },
        ContextButtons ? "Y for what you point at" : "Y always inventory",
        PointerPull > 0 ? $"pull toward people {PointerPull:0.0}" : "no pull",
    });
}

/// <summary>Builds the layout the mapper plays: the report's table, then the layout file, then the page's world buttons that differ from the table.</summary>
public static class LayoutBuilder
{
    public const string FileName = "Gamepad.layout.json";

    public static Layout Build(string folder, Options options, Action<string> log, Action<string> error)
    {
        var layout = Layout.Default();
        string path = Path.Combine(folder, FileName);
        if (File.Exists(path))
        {
            var problems = new List<string>();
            try
            {
                if (layout.Apply(File.ReadAllText(path), problems)) log($"layout file {FileName} applied");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { problems.Add(e.Message); }
            foreach (string p in problems) error($"layout file: {p}");
        }
        var page = new SettingsPage().ToOptions();
        foreach (var (control, hold, action) in options.WorldButtons)
        {
            if (page.WorldButtons.Contains((control, hold, action))) continue;   // left at the table's: the file's choice stands
            var slot = layout.Own("world", control);
            layout.Set("world", control, hold ? slot with { Hold = action } : slot with { Tap = action });
        }
        foreach (var (control, action) in options.StanceButtons)
        {
            if (page.StanceButtons.Contains((control, action))) continue;
            layout.Set("world.stances", control, new Slot(action));
        }
        if (!options.ContextButtons) layout.Layers.Remove("world.context");
        else if (layout.Own("world.context", PadButton.Y) is { Tap: Actions.Context } context)
            layout.Set("world.context", PadButton.Y, context with { Hold = layout.Own("world", PadButton.Y).Hold });   // Y held keeps its own action
        foreach (string p in layout.Problems()) error($"layout: {p}");
        return layout;
    }
}
