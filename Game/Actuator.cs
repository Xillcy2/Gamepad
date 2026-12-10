using System.Numerics;
using Gamepad.Core;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Game.Host;
using Meitou.Game.Host.Input;
using EngineKey = Meitou.Game.Host.Input.Key;
using EngineButton = Meitou.Game.Host.Input.MouseButton;
using SilkKey = Silk.NET.Input.Key;
using SilkButton = Silk.NET.Input.MouseButton;

namespace Gamepad;

/// <summary>
/// Does what the mapper asked, the way hands on a mouse and keyboard would: presses and keys through the window's events (Replay), each game
/// action by the key the player bound to it (so a rebind on the Controls page keeps working), and a direct call only where no key can carry it
/// (an unbound action, opening the game menu over other windows). Input never touches the simulation: the game's own handlers turn it into commands.
/// </summary>
static class Actuator
{
    const float Deg = MathF.PI / 180;

    /// <summary>Keys tapped this frame, let go next frame (as a real key press, which spans a frame or more).</summary>
    static readonly List<SilkKey> tapsToRelease = [];

    /// <summary>B closed the game's menu while RT still held it: the order button was let go then, so RT's own release sends nothing.</summary>
    static bool commandUpSent;
    /// <summary>D-pad left/right changed the selected character: once the game has moved the selection, the camera goes to them.</summary>
    static (CharacterId? Before, double Until)? focusAfterCycle;

    /// <summary>The camera motion the control tick applies (WorldSession.Ticked, right after the game's own camera step).</summary>
    internal static CameraIntent Camera;
    /// <summary>The pointer pushed against the window's edge in VirtualCursor mode (the game's own edge scrolling cannot see it): right, forward.</summary>
    internal static System.Numerics.Vector2 EdgePan;
    static WorldSession? tickedSession;

    internal static string LastAction = "nothing yet";

    /// <summary>The text box focus the player closed the keyboard for (it stays closed until the focus moves).</summary>
    internal static bool KeyboardDismissed;
    internal static bool KeyboardAsked;

    public static void Apply(MapResult r, in ScreenFacts facts)
    {
        foreach (var k in tapsToRelease) Replay.KeyUp(k);
        tapsToRelease.Clear();
        FocusAfterCycle();
        try { SettingsFollow(); }
        catch (Exception e) when (e is not OutOfMemoryException) { settingsFollow = null; Health.Error("stepping through the settings", e); }

        // B pressed while RT is let go in the same frame: the mapper lists the release first, which would give the row under the pointer.
        if (facts.ContextMenu && r.Acts.Any(a => a.Phase == ActPhase.Do && a.Action == Actions.Close))
            CloseMenu();
        foreach (var act in r.Acts)
        {
            try { Do(act, facts); }
            catch (Exception e) when (e is not OutOfMemoryException) { Health.Error($"action {act.Action}", e); }
        }
        if (r.Scroll != 0) Replay.Scroll(r.Scroll);
        foreach (char c in r.Typed) Replay.Type(c);
        Camera = r.Camera;
        PanMap(r.MapPan);
        WatchTicks();
    }

    static void Do(Act act, in ScreenFacts f)
    {
        if (act.Phase != ActPhase.End) LastAction = $"{act.Phase} {act.Action} ({act.Control})";
        switch (act.Action)
        {
            case Actions.Click: Button(act.Phase, SelectButton()); return;
            case Actions.Command: Order(act.Phase); return;
            case Actions.Shift: HeldKey(act.Phase, SilkKey.ShiftLeft); return;
            case Actions.Highlight: HeldKey(act.Phase, KeyOf(GameActions.Highlight) is { } hk ? hk : SilkKey.AltLeft); return;
            case Actions.BuildRotateLeft: HeldKey(act.Phase, SilkKey.Comma); return;
            case Actions.BuildRotateRight: HeldKey(act.Phase, SilkKey.Period); return;
            case Actions.BuildRaise: HeldKey(act.Phase, SilkKey.Equal); return;
            case Actions.BuildLower: HeldKey(act.Phase, SilkKey.Minus); return;
            case Actions.BuildTiltUp: HeldKey(act.Phase, SilkKey.RightBracket); return;
            case Actions.BuildTiltDown: HeldKey(act.Phase, SilkKey.LeftBracket); return;
            case Actions.KeyBack: HeldKey(act.Phase, SilkKey.Backspace); return;
            case Actions.KeyCaretLeft: HeldKey(act.Phase, SilkKey.Left); return;
            case Actions.KeyCaretRight: HeldKey(act.Phase, SilkKey.Right); return;
        }
        if (act.Phase != ActPhase.Do) return;
        switch (act.Action)
        {
            case Actions.Close: Close(f); break;
            case Actions.Menu: Menu(f); break;
            case Actions.Pause: Pause(); break;
            case Actions.SpeedNext: NextSpeed(); break;
            case Actions.Speed1: Bound(GameActions.Speed1, () => Screen.Session?.Simulation.SetSpeed(1)); break;
            case Actions.Speed2: Bound(GameActions.Speed2, () => Screen.Session?.Simulation.SetSpeed(2)); break;
            case Actions.Speed3: Bound(GameActions.Speed3, () => Screen.Session?.Simulation.SetSpeed(5)); break;
            case Actions.Inventory: Bound(GameActions.ToggleInventory, () => UiAction("inventory")); break;
            case Actions.Stats: Bound(GameActions.ToggleCharacterStats, () => UiAction("stats")); break;
            case Actions.Map: Bound(GameActions.ToggleMap, () => OverviewTab(0)); break;
            case Actions.Faction: Bound(GameActions.ToggleFaction, () => OverviewTab(1)); break;
            case Actions.Research: Bound(GameActions.ToggleResearch, () => OverviewTab(2)); break;
            case Actions.Crafting: Bound(GameActions.ToggleCrafting, () => OverviewTab(3)); break;
            case Actions.Help: Bound(GameActions.ToggleHelp, null); break;
            case Actions.Build:
                // In build mode the build key would leave it and drop the plan: there it is Done (the plan is built).
                if (f.BuildMode) BuildDone(act.Control);
                else Bound(GameActions.ToggleBuild, () => Call(Link.ToggleBuildMode));
                break;
            case Actions.SquadNext: NextSquad(f); break;
            case Actions.SquadAll: Bound(GameActions.SelectAll, null); break;
            case Actions.CharNext: CycleCharacter(GameActions.NextCharacter); break;
            case Actions.CharPrev: CycleCharacter(GameActions.PreviousCharacter); break;
            case Actions.CharFollow: ToggleFollow(); break;
            case Actions.Context: Offers.GiveExtra(Frame.PointerPixels); break;
            case Actions.TabPrev: Tab(-1); break;
            case Actions.TabNext: Tab(1); break;
            case Actions.CharFocus: Bound(GameActions.FocusCharacter, null); break;
            case Actions.Stop: Bound(GameActions.StopMovement, null); break;
            case Actions.QuickSave: Bound(GameActions.QuickSave, null); break;
            case Actions.Screenshot: Bound(GameActions.Screenshot, null); break;
            case Actions.HideInterface: Bound(GameActions.ToggleInterface, null); break;
            case Actions.OrderBlock: Bound(GameActions.ToggleBlock, () => UiAction("order.Block")); break;
            case Actions.OrderHold: Bound(GameActions.ToggleHold, () => UiAction("order.Hold")); break;
            case Actions.OrderPassive: Bound(GameActions.TogglePassive, () => UiAction("order.Passive")); break;
            case Actions.OrderJobs: Bound(GameActions.ToggleJobs, () => UiAction("order.Jobs")); break;
            case Actions.OrderRanged: Bound(GameActions.ToggleRanged, () => UiAction("order.Ranged")); break;
            case Actions.OrderSneak: Bound(GameActions.ToggleSneak, () => UiAction("order.Sneak")); break;
            case Actions.OrderTaunt: Bound(GameActions.ToggleTaunt, () => UiAction("order.Taunt")); break;
            case Actions.OrderRunSpeed: Bound(GameActions.CycleRunSpeed, () => UiAction("runspeed.1")); break;
            case Actions.OrderProspect: Bound(GameActions.Prospect, () => UiAction("prospect")); break;
            case Actions.OrderMedic: Bound(GameActions.Medic, null); break;
            case Actions.OrderRescue: Bound(GameActions.Rescue, null); break;
            case Actions.OrderRest: Bound(GameActions.Rest, null); break;
            case Actions.OrderPutDown: Bound(GameActions.PutDown, null); break;
            case Actions.BuildUndo: Tap(SilkKey.Backspace); break;
            case Actions.BuildConfirm: BuildConfirm(act.Control); break;
            case Actions.BuildExit: BuildDone(act.Control); break;
            case Actions.BuildCancel: BuildCancel(act.Control); break;
            case Actions.BuildJump: BuildJump(f); break;
            case Actions.FloorUp: StepFloor(1); break;
            case Actions.FloorDown: StepFloor(-1); break;
            case Actions.DeleteSave: if (f.Saves) Tap(SilkKey.Delete); break;
            case Actions.PageUp: Tap(SilkKey.PageUp); break;
            case Actions.PageDown: Tap(SilkKey.PageDown); break;
            case Actions.KeyEnter: Tap(SilkKey.Enter); break;
            case Actions.KeyDone:
                KeyboardDismissed = true;
                KeyboardAsked = false;
                if (Screen.Interface is { } ui) Link.Screens?.Invoke(ui)?.Blur();
                break;
            case Actions.OpenKeyboard:
                KeyboardAsked = true;
                KeyboardDismissed = false;
                if (!f.TextFocus) Overlay.Toast("Pick a text box first (A on it), then the keyboard opens.");
                break;
            case Actions.SnapUp: SnapPointer(PadButton.DUp); break;
            case Actions.SnapDown: SnapPointer(PadButton.DDown); break;
            case Actions.SnapLeft: SnapPointer(PadButton.DLeft); break;
            case Actions.SnapRight: SnapPointer(PadButton.DRight); break;
        }
    }

    // ------------------------------------------------------------------ keys by binding

    static WorldSession? Session => Screen.Session;

    /// <summary>The window key for the first key bound to <paramref name="action"/> (a mouse binding does not count), or null when it has none.</summary>
    internal static SilkKey? KeyOf(InputAction action) => KeyOf(Session?.Bindings ?? Defaults, action);

    internal static SilkKey? KeyOf(InputBindings bindings, InputAction action)
    {
        foreach (var b in bindings.Get(action))
            if (!b.IsMouse && KeyNames.ToSilk(b.Key) is { } k) return k;
        return null;
    }

    static readonly InputBindings Defaults = new();

    /// <summary>Taps the key bound to an action; without one, the direct way (if there is one), else a notice saying what to bind.</summary>
    static void Bound(InputAction action, Action? direct)
    {
        if (KeyOf(action) is { } key) { Tap(key); return; }
        if (direct is not null) { direct(); return; }
        Overlay.Toast($"{action} has no key: bind one on the Settings > Controls page.");
    }

    /// <summary>A test run's step: the key bound to a game action.</summary>
    internal static void TapAction(InputAction action) => Bound(action, null);

    /// <summary>A test run's step: a game action's bound key (Pause, ToggleMap ...) or a key by its engine name (F8, Escape ...).</summary>
    internal static void TapKeyName(string name)
    {
        if (Enum.TryParse<InputAction>(name, true, out var action) && Enum.IsDefined(action)) { Bound(action, null); return; }
        if (Enum.TryParse<EngineKey>(name, true, out var key) && Enum.IsDefined(key) && KeyNames.ToSilk(key) is { } k) { Tap(k); return; }
        Health.Warn($"recording: unknown key '{name}'");
    }

    static void Tap(SilkKey key)
    {
        Replay.KeyDown(key, alsoHeld: false);
        tapsToRelease.Add(key);
    }

    static void HeldKey(ActPhase phase, SilkKey key)
    {
        if (phase == ActPhase.Begin) Replay.KeyDown(key);
        else if (phase == ActPhase.End) Replay.KeyUp(key);
        else Tap(key);
    }

    static void UiAction(string action)
    {
        if (Screen.Interface is { } pi && Link.ExecuteUiAction is { } run) run(pi, action, "");
    }

    static void Call(Action<object>? method)
    {
        if (Screen.Interface is { } pi && method is not null) method(pi);
    }

    /// <summary>The map, faction, research and crafting tabs of the overview window, as their keys do: the tab showing closes the window.</summary>
    static void OverviewTab(int tab)
    {
        if (Screen.Interface is not { } pi || Link.Screens?.Invoke(pi) is not { } screens) return;
        if (screens.IsOpen("overview") && screens.GetTab("overview", "TabsMain") == tab) screens.Close("overview");
        else
        {
            screens.Open("overview");
            screens.SetTab("overview", "TabsMain", tab);
        }
    }

    /// <summary>The next speed of 1x, 2x, 5x after the one the game last ran at (paused or not).</summary>
    static void NextSpeed()
    {
        double last = Session?.Simulation.LastNonZeroSpeed ?? 1;
        var (action, value) = last < 1.5 ? (GameActions.Speed2, 2.0) : last < 3.5 ? (GameActions.Speed3, 5.0) : (GameActions.Speed1, 1.0);
        Bound(action, () => Session?.Simulation.SetSpeed(value));
    }

    /// <summary>
    /// B: Esc when there is something for it to close (a window, a menu, the settings); never on the bare title, where Esc quits the game, and
    /// never when Esc would close the build window, which leaves build mode and throws the plan away: there it undoes (the window.build layer
    /// gives B that already; this holds for any layout).
    /// </summary>
    static void Close(in ScreenFacts f)
    {
        if (f.ContextMenu) { CloseMenu(); return; }
        if (f.BareTitle) return;
        if (f.BuildMode && !f.Modal && !f.SettingsOpen && Screen.Interface is { } pi && Link.Screens?.Invoke(pi) is { } screens
            && Screen.EscCloses(screens) == "build")
        {
            Tap(SilkKey.Backspace);
            return;
        }
        if (f.CanClose || f.Modal || f.SettingsOpen) Tap(SilkKey.Escape);
    }

    /// <summary>
    /// X: pause or resume by the player's key, except where the key would do something else: a button or text box with the keyboard's focus (the
    /// Tab key's focus step: Space presses the button) or build mode (Space places the ghost). There the game's pause is called directly, which is
    /// what the key does (Simulation.PauseKey); so in the settings, which take every key (Space presses their focused row). Under a modal window
    /// (the game menu) the key is sent, which the menu keeps.
    /// </summary>
    static void Pause()
    {
        if (Screen.Interface is { } pi && Screen.Session is { } session && Link.Screens?.Invoke(pi) is { } host && !host.HasModal
            && (host.Focus is not null || Link.KeyButton?.Invoke(host) is not null || Link.BuildModeOn?.Invoke(pi) == true
                || Link.SettingsOpen?.Invoke(pi) == true))
        {
            session.Simulation.PauseKey();
            return;
        }
        Bound(GameActions.Pause, () => Screen.Session?.Simulation.PauseKey());
    }

    /// <summary>
    /// The next squad: the player's key, except with a window open, where the game's Tab focus step would take the default key (a name box gets
    /// focus and the keyboard opens): then the squad change the key gives is sent directly (ActiveSquadCommand -1, as the key's handler does).
    /// </summary>
    static void NextSquad(in ScreenFacts f)
    {
        bool tab = KeyOf(GameActions.ChangeSquad) == SilkKey.Tab;
        if ((f.CanClose || !tab) && Screen.Session is { } session && !f.Title)
        {
            var world = session.World;
            world.Commands.Enqueue(new ActiveSquadCommand(-1) { Tick = world.Tick });
            return;
        }
        Bound(GameActions.ChangeSquad, null);
    }

    /// <summary>The floor shown (the game's floor arrows' own call), else the floor keys; a focused list would take those keys.</summary>
    static void StepFloor(int step)
    {
        if (Screen.Interface is { } pi && Link.Floor?.Invoke(pi) is { } floor) { floor.Step(step); return; }
        Bound(step > 0 ? GameActions.FloorUp : GameActions.FloorDown, null);
    }

    // ------------------------------------------------------------------ build mode's plan

    /// <summary>A second "Cancel all" within this time throws the plan away; the first only warns.</summary>
    const double CancelWindow = 6;
    static double cancelArmedUntil = -1;
    /// <summary>Where the pointer was in the world when Y jumped into the build window, and the last place it was in that window.</summary>
    static Vector2? worldSpot, windowSpot;

    static int Placed(object pi) => Link.BuildQueue?.Invoke(pi)?.Count ?? 0;
    static bool LayingWall(object pi) => Link.WallLine?.Invoke(pi) is not null;

    static string Name(PadButton control) => Controls.Label(control, Frame.PromptKindNow);

    /// <summary>
    /// X: builds what was placed, as the build window's Confirm does (the game's only commit: it sends the plan and leaves build mode). A wall
    /// being laid is not placed yet (A at its end places it), and with nothing placed it says what to do.
    /// </summary>
    static void BuildConfirm(PadButton control)
    {
        if (Screen.Interface is not { } pi || Link.BuildModeOn?.Invoke(pi) != true) return;
        if (LayingWall(pi)) { Overlay.Toast("A wall is being laid: A at its end places it (RT drops it), then confirm."); return; }
        int placed = Placed(pi);
        if (placed == 0) { Overlay.Toast("Nothing placed yet: A places the building, then confirm."); return; }
        if (Link.BuildConfirm is not { } confirm)
        {
            Overlay.Toast("The pad cannot reach Confirm in this game: press the build window's Confirm button.");
            return;
        }
        cancelArmedUntil = -1;
        confirm(pi);
        Overlay.Toast(placed == 1 ? "Confirmed: 1 building to build." : $"Confirmed: {placed} buildings to build.", 3);
    }

    /// <summary>Hold View in build mode: done, so what was placed is built (Confirm) and build mode ends; with nothing placed it just ends.</summary>
    static void BuildDone(PadButton control)
    {
        if (Screen.Interface is not { } pi || Link.BuildModeOn?.Invoke(pi) != true) return;
        if (Placed(pi) > 0 && Link.BuildConfirm is not null)
        {
            if (LayingWall(pi)) Overlay.Toast("The wall being laid was not placed (A at its end places it).");
            BuildConfirm(control);
            return;
        }
        LeaveBuildMode();
    }

    /// <summary>
    /// Hold B in build mode (a long hold): "Cancel all". With something placed the first hold only warns (how many, how to build them instead);
    /// a second within <see cref="CancelWindow"/> s throws the plan away and leaves build mode, as the game's Esc does.
    /// </summary>
    static void BuildCancel(PadButton control)
    {
        if (Screen.Interface is not { } pi || Link.BuildModeOn?.Invoke(pi) != true) return;
        int placed = Placed(pi);
        if (placed > 0 && Frame.Now > cancelArmedUntil)
        {
            cancelArmedUntil = Frame.Now + CancelWindow;
            string what = placed == 1 ? "1 building is placed" : $"{placed} buildings are placed";
            Overlay.Toast($"{what}: hold {Name(control)} again to throw them away, or confirm to build them.", CancelWindow);
            return;
        }
        cancelArmedUntil = -1;
        LeaveBuildMode();
        if (placed > 0) Overlay.Toast("Build plan cancelled.", 3);
    }

    static void LeaveBuildMode()
    {
        windowSpot = worldSpot = null;
        if (Link.ToggleBuildMode is not null && Screen.Interface is { } pi) Link.ToggleBuildMode(pi);
        else Bound(GameActions.ToggleBuild, null);
    }

    /// <summary>
    /// Y in build mode: the pointer jumps into the build window (where it last was there, else onto the chosen building's row of the list), and
    /// from the window back to where it was in the world. The D-pad turns the building in the world, so without this only the stick reaches the
    /// window.
    /// </summary>
    static void BuildJump(in ScreenFacts f)
    {
        if (Screen.Interface is not { } pi || Link.BuildModeOn?.Invoke(pi) != true) return;
        if (f.OverWindow)
        {
            windowSpot = Frame.Pointer;
            Frame.MovePointerTo(worldSpot ?? Frame.WindowSize / 2);
            return;
        }
        worldSpot = Frame.Pointer;
        if (BuildWindowSpot() is { } spot) Frame.MovePointerTo(spot);
    }

    /// <summary>The spot in the build window to jump to: the last one, if still inside it, else the chosen row of its building list, else its first row.</summary>
    static Vector2? BuildWindowSpot()
    {
        var rows = Screen.Clickables().Where(x => x.Screen == "build").Select(x => x.Control).ToList();
        if (rows.Count == 0) return null;
        var scale = new Vector2(Math.Max(Frame.PixelScale.X, 1e-3f), Math.Max(Frame.PixelScale.Y, 1e-3f));
        Vector2 Centre(Meitou.Data.Ui.UiControl c) => new Vector2(c.Bounds.X + c.Bounds.Width / 2, c.Bounds.Y + c.Bounds.Height / 2) / scale;
        if (windowSpot is { } last && rows.Any(c => Inside(c, last * scale))) return last;
        var list = rows.Where(c => c.Name.StartsWith("BuildingsList@row", StringComparison.Ordinal)).ToList();
        var chosen = list.FirstOrDefault(c => c.Properties.TryGetValue("Checked", out string? on) && on == "true")
            ?? list.FirstOrDefault(c => c.Background.W > 0) ?? list.OrderBy(c => c.Bounds.Y).FirstOrDefault()
            ?? rows.OrderBy(c => c.Bounds.Y).ThenBy(c => c.Bounds.X).First();
        return Centre(chosen);
    }

    static bool Inside(Meitou.Data.Ui.UiControl c, Vector2 p) =>
        p.X >= c.Bounds.X && p.Y >= c.Bounds.Y && p.X <= c.Bounds.X + c.Bounds.Width && p.Y <= c.Bounds.Y + c.Bounds.Height;

    /// <summary>The game menu: Esc when nothing else would take it, else opened directly over the open windows.</summary>
    static void Menu(in ScreenFacts f)
    {
        if (f.BareTitle) return;
        var screens = Screen.Interface is { } pi ? Link.Screens?.Invoke(pi) : null;
        if (f.SettingsOpen || !f.CanClose || screens?.IsOpen("menu") == true || screens is null) { Tap(SilkKey.Escape); return; }
        screens.Open("menu");
        Call(Link.UpdateMenuPause);
    }

    // ------------------------------------------------------------------ the mouse

    static SilkButton SelectButton() => Physical(GameActions.Select, EngineButton.Left);
    static SilkButton CommandButton() => Physical(GameActions.Command, EngineButton.Right);

    /// <summary>
    /// The window button the game reads as Select (or Command): the first mouse button bound to it, through the game's "swap mouse buttons"
    /// (KeyMap.SwapButtons), which the window's buttons go through before the bindings do.
    /// </summary>
    static SilkButton Physical(InputAction action, EngineButton fallback)
    {
        var engine = fallback;
        foreach (var b in (Session?.Bindings ?? Defaults).Get(action))
            if (b.IsMouse) { engine = b.Button; break; }
        bool swap = Link.SwapButtons?.Invoke() == true;
        return engine switch
        {
            EngineButton.Left => swap ? SilkButton.Right : SilkButton.Left,
            EngineButton.Right => swap ? SilkButton.Left : SilkButton.Right,
            EngineButton.Middle => SilkButton.Middle,
            EngineButton.Button4 => SilkButton.Button4,
            _ => SilkButton.Button5,
        };
    }

    static void Button(ActPhase phase, SilkButton button)
    {
        if (phase == ActPhase.Begin) Replay.MouseDown(button);
        else if (phase == ActPhase.End) Replay.MouseUp(button);
        else { Replay.MouseDown(button); Replay.MouseUp(button); }
    }

    /// <summary>The order button (the right mouse button, or the one bound to Command): a tap gives the quick order, held the game's menu opens.</summary>
    static void Order(ActPhase phase)
    {
        if (phase == ActPhase.Begin) commandUpSent = false;
        else if (phase == ActPhase.End && commandUpSent)
        {
            commandUpSent = false;
            return;
        }
        Button(phase, CommandButton());
    }

    /// <summary>
    /// B on the game's menu (RT held): the pointer moves to the menu's title, which has no order, and the order button is let go there, so the game
    /// closes the menu and gives nothing (its own rule: the menu lives while that button is held).
    /// </summary>
    static void CloseMenu()
    {
        var rows = Screen.ContextRows();
        var scale = Frame.PixelScale;
        if (rows.Count > 0) Frame.MovePointerTo(new Vector2(rows[0].X + rows[0].Width / 2, rows[0].Y - 4) / scale);
        var button = CommandButton();
        if (Replay.IsButtonDown(button))
        {
            Replay.MouseUp(button);
            commandUpSent = true;
        }
    }

    // ------------------------------------------------------------------ characters, the follow camera, tabs

    static CharacterId? LeadId() => Screen.Interface is { } pi && Link.Selected?.Invoke(pi) is { Count: > 0 } s ? s[0].Id : null;

    /// <summary>The next or previous character, by the player's key; the camera goes to them once the game has moved the selection.</summary>
    static void CycleCharacter(InputAction action)
    {
        var before = LeadId();
        Bound(action, null);
        focusAfterCycle = (before, Frame.Now + 0.5);
    }

    static void FocusAfterCycle()
    {
        if (focusAfterCycle is not { } wait) return;
        var now = LeadId();
        if (Nullable.Equals(now, wait.Before) && Frame.Now < wait.Until) return;
        focusAfterCycle = null;
        if (now is not { } lead || Nullable.Equals(now, wait.Before) || Screen.Interface is not { } pi) return;   // nothing changed (one member)
        // A camera that was following someone follows the new one; else it is centred on them (and stays put).
        if (Link.GetFollow?.Invoke(pi) is not null && Link.FollowSelected is { } follow) follow(pi);
        else if (Link.CentreOn is { } centre) centre(pi, lead, false);
        else Bound(GameActions.FocusCharacter, null);
    }

    /// <summary>The right stick press: the camera follows the selected character (until a pan), or stops following.</summary>
    static void ToggleFollow()
    {
        if (Screen.Interface is not { } pi) return;
        if (Link.GetFollow?.Invoke(pi) is not null && Link.SetFollow is { } stop)
        {
            stop(pi, null);
            Overlay.Toast("Camera: free", 2);
            return;
        }
        if (Link.FollowSelected is { } follow && LeadId() is not null)
        {
            follow(pi);
            Overlay.Toast("Camera: following", 2);
        }
        else Bound(GameActions.FocusCharacter, null);
    }

    /// <summary>LB / RB over the map window: its previous or next tab (Map, Faction, Research, Crafting, Squads, Dialogue, AI), wrapping.</summary>
    static void Tab(int step)
    {
        if (Screen.Interface is not { } pi || Link.Screens?.Invoke(pi) is not { } screens || !screens.IsOpen("overview")) return;
        int n = Math.Max(Link.OverviewTabs, 1);
        int tab = screens.GetTab("overview", "TabsMain");
        screens.SetTab("overview", "TabsMain", ((tab + step) % n + n) % n);
    }

    /// <summary>
    /// The D-pad in a window (or over the HUD): the pointer jumps to the nearest button, item or slot that way. Inside a person's grid or a bag the
    /// D-pad steps one cell at a time (empty cells too, to place a lifted item), scrolling a bag one row past its edge; on a list's row, up and
    /// down step through the rows and scroll the list one row past the last one showing. Over a window the jump stays in that window while it has
    /// something that way, then tries the other windows, never the HUD (a jump onto the HUD would hand the D-pad back to the world). In the
    /// settings the D-pad goes row by row through the panel's own rows (<see cref="SettingsStep"/>).
    /// </summary>
    static void SnapPointer(PadButton direction)
    {
        var clickables = Screen.Clickables();
        if (Screen.Interface is { } ui && Link.SettingsOpen?.Invoke(ui) == true)
        {
            if (!SettingsStep(direction) && !Jump(clickables, direction) && direction is PadButton.DUp or PadButton.DDown)
                Replay.Scroll(direction == PadButton.DDown ? -1 : 1);
            return;
        }
        if (clickables.Count == 0) return;
        if (GridStep(clickables, direction)) return;
        if (direction is PadButton.DUp or PadButton.DDown && ListStep(clickables, direction == PadButton.DDown)) return;
        var host = Screen.Interface is { } pi ? Link.Screens?.Invoke(pi) : null;
        string? here = host?.HitTest(Frame.PointerPixels)?.Screen;
        var open = host?.OpenScreens ?? [];
        if (here is not null)
        {
            if (Jump(clickables.Where(c => c.Screen == here), direction)) return;
            Jump(clickables.Where(c => c.Screen != here && open.Contains(c.Screen)), direction);
            return;
        }
        Jump(clickables, direction);
    }

    static Vector2 Scale => new(Frame.PixelScale.X > 0 ? Frame.PixelScale.X : 1, Frame.PixelScale.Y > 0 ? Frame.PixelScale.Y : 1);

    /// <summary>
    /// The pointer onto the nearest candidate that way: a button's centre, or for a grid the cell in line with the pointer on its near edge (a
    /// grid's centre may be far from where the jump came in). False when nothing is that way.
    /// </summary>
    static bool Jump(IEnumerable<(string Screen, Meitou.Data.Ui.UiControl Control)> candidates, PadButton direction)
    {
        var scale = Scale;
        var list = candidates.ToList();
        var boxes = list.Select(c => Screen.Shown(c.Control)).Select(r => new Box(r.X / scale.X, r.Y / scale.Y, r.Width / scale.X, r.Height / scale.Y)).ToList();
        if (boxes.Count == 0) return false;
        int i = Snap.Choose(Frame.Pointer, Snap.Unit(direction), boxes);
        if (i < 0) return false;
        var target = list[i].Control;
        if (Screen.IsSection(target) && Screen.CellGrids.Contains(target.Name) && Screen.CellSize(target) is { } cell)
        {
            var shown = Screen.Shown(target);
            var p = Vector2.Clamp(Frame.PointerPixels, new Vector2(shown.X, shown.Y), new Vector2(shown.X + shown.Width - 1, shown.Y + shown.Height - 1));
            Frame.MovePointerTo(CellCentre(target, cell, p) / scale);
            return true;
        }
        Frame.MovePointerTo(boxes[i].Centre);
        return true;
    }

    /// <summary>The centre of the grid cell holding pixel <paramref name="p"/> (cells counted from the grid's own top left, scrolled or not).</summary>
    static Vector2 CellCentre(Meitou.Data.Ui.UiControl grid, Vector2 cell, Vector2 p)
    {
        float col = MathF.Floor((p.X - grid.Bounds.X) / cell.X), row = MathF.Floor((p.Y - grid.Bounds.Y) / cell.Y);
        return new Vector2(grid.Bounds.X + (col + 0.5f) * cell.X, grid.Bounds.Y + (row + 0.5f) * cell.Y);
    }

    /// <summary>
    /// Inside a person's grid or a bag: one cell that way. Past the edge of a bag's view, while the bag goes on, the bag scrolls one row (the game's
    /// wheel moves a bag 50 px, three cells, a notch: the scroll value is set directly, as the list step does). False when the pointer is not in
    /// such a grid, or is at its edge that way (the jump then leaves it).
    /// </summary>
    static bool GridStep(List<(string Screen, Meitou.Data.Ui.UiControl Control)> clickables, PadButton direction)
    {
        var p = Frame.PointerPixels;
        foreach (var (screen, grid) in clickables)
        {
            if (!Screen.IsSection(grid) || !Screen.CellGrids.Contains(grid.Name) || Screen.CellSize(grid) is not { } cell) continue;
            var shown = Screen.Shown(grid);
            if (p.X < shown.X || p.Y < shown.Y || p.X >= shown.X + shown.Width || p.Y >= shown.Y + shown.Height) continue;
            var step = Snap.Unit(direction) * cell;
            var to = CellCentre(grid, cell, p) + step;
            bool inGrid = to.X > grid.Bounds.X && to.Y > grid.Bounds.Y && to.X < grid.Bounds.X + grid.Bounds.Width && to.Y < grid.Bounds.Y + grid.Bounds.Height;
            if (!inGrid) return false;
            bool inView = to.X > shown.X && to.Y > shown.Y && to.X < shown.X + shown.Width && to.Y < shown.Y + shown.Height;
            if (inView) Frame.MovePointerTo(to / Scale);
            else if (direction is PadButton.DUp or PadButton.DDown)   // the bag goes on: scroll it a row (the wheel, three rows, if that cannot be done)
            {
                if (!ScrollViewBy(screen, p, direction == PadButton.DDown ? cell.Y : -cell.Y)) Replay.Scroll(direction == PadButton.DDown ? -1 : 1);
            }
            else return false;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Up or down on a list's row: the next row showing that way, else the list scrolled one row (the game's own scroll position, one line), so
    /// the next row comes under the pointer. False when the pointer is not on a row, or the list is at its end that way.
    /// </summary>
    static bool ListStep(List<(string Screen, Meitou.Data.Ui.UiControl Control)> clickables, bool down)
    {
        if (Screen.Interface is not { } pi || Link.Screens?.Invoke(pi) is not { } host) return false;
        var p = Frame.PointerPixels;
        if (host.HitTest(p) is not { } hit || !hit.Control.Properties.TryGetValue("ListOwner", out string? owner)) return false;
        var rows = clickables.Where(c => c.Screen == hit.Screen && c.Control.Properties.GetValueOrDefault("ListOwner") == owner)
            .Select(c => c.Control).OrderBy(c => c.Bounds.Y).ToList();
        float y = hit.Control.Bounds.Y;
        var next = down ? rows.FirstOrDefault(r => r.Bounds.Y > y + 0.5f) : rows.LastOrDefault(r => r.Bounds.Y < y - 0.5f);
        var scale = Scale;
        if (next is not null)
        {
            Frame.MovePointerTo(new Vector2(next.Bounds.X + next.Bounds.Width / 2, next.Bounds.Y + next.Bounds.Height / 2) / scale);
            return true;
        }
        // No row showing that way: scroll the list by a row while it can go further.
        var list = host.LastFrame.FirstOrDefault(f => f.Id == hit.Screen)?.Controls
            .FirstOrDefault(c => c.Properties.GetValueOrDefault("ScrollKey") == owner && c.Properties.ContainsKey("ListLine"));
        if (list is null || !float.TryParse(list.Properties["ListLine"], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float line)
            || !float.TryParse(list.Properties.GetValueOrDefault("ScrollMax"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float max)
            || line <= 0) return false;
        float at = host.GetScroll(hit.Screen, owner);
        float to = Math.Clamp(at + (down ? line : -line), 0, max);
        if (Math.Abs(to - at) < 0.5f) return false;
        host.SetScroll(hit.Screen, owner, to);
        return true;
    }

    /// <summary>
    /// Scrolls the innermost scroll view under <paramref name="p"/> by <paramref name="pixels"/> (down positive), as its bar would (the scroll value
    /// set directly, kept between 0 and its end; the game's wheel picks the same view: the last control under the point that scrolls). False when no
    /// view there scrolls, or it is already at its end that way.
    /// </summary>
    static bool ScrollViewBy(string screen, Vector2 p, float pixels)
    {
        if (Screen.Interface is not { } pi || Link.Screens?.Invoke(pi) is not { } host || Screen.ScrollViewAt(screen, p) is not { } view) return false;
        float at = host.GetScroll(screen, view.Key);
        float to = Math.Clamp(at + pixels, 0, view.Max);
        if (Math.Abs(to - at) < 0.5f) return false;
        host.SetScroll(screen, view.Key, to);
        return true;
    }

    // ------------------------------------------------------------------ the settings panel

    /// <summary>The step left to take once the settings panel has drawn itself again after a scroll (it lists a row only once it is fully in view).</summary>
    static (PadButton Direction, int Draws, int Tries, double Until)? settingsFollow;

    /// <summary>
    /// The D-pad in the settings (Core/PanelStep): row by row inside the panel's view; at the view's edge, while the panel goes on that way, the
    /// panel scrolls a notch with the pointer kept on its row, and the step is taken once the panel is drawn again; left and right on a slider move
    /// it one of the panel's arrow-key steps (the pointer follows the knob); a jump onto a slider lands on its knob. False when the panel cannot be
    /// read (the caller then jumps as in any window).
    /// </summary>
    static bool SettingsStep(PadButton direction, bool follow = false, int tries = 0)
    {
        if (Screen.SettingsPanel() is not { Rows.Count: > 0 } panel || panel.View.Width <= 0) return false;
        var scale = Scale;
        var p = Frame.PointerPixels;
        var move = PanelStep.Decide(p, direction, panel.Rows, panel.View, panel.CanScrollUp, panel.CanScrollDown, panel.Overlay, follow);
        switch (move.Kind)
        {
            case PanelMoveKind.Jump:
                Frame.MovePointerTo(move.Point / scale);
                return true;
            case PanelMoveKind.Nudge:
                if (panel.Sliders[move.Row] is not { } slider) return false;
                Link.SliderSetFraction(slider, Link.SliderFraction(slider) + move.Sign * Link.SliderKeyStep(slider));
                if (panel.Rows[move.Row] with { Fraction = Link.SliderFraction(slider) } is var moved && moved.Track is not null)
                    Frame.MovePointerTo(new Vector2(PanelStep.LandingPoint(moved).X, p.Y) / scale);
                return true;
            case PanelMoveKind.Scroll:
                ScrollSettings(panel, p, direction, move.Notches, tries);
                return true;
            default:
                return true;   // nothing that way: the pointer stays
        }
    }

    /// <summary>
    /// Scrolls the settings panel by <paramref name="notches"/> (its own wheel handler). When the page itself moved, the new place is shown at once
    /// (the panel otherwise eases there over a third of a second), the pointer moves with its row, and the step goes on once the panel is drawn
    /// again (at most four notches for one press: a tall row may need two). When something else scrolled (a drop-down's list, the mods page's text)
    /// the pointer stays where it is.
    /// </summary>
    static void ScrollSettings(Screen.SettingsPanelView panel, Vector2 p, PadButton direction, float notches, int tries)
    {
        if (Link.SettingsScroll is not { } scroll || Link.SettingsScrollTarget is not { } target)
        {
            Replay.Scroll(notches);
            return;
        }
        float before = target(panel.Panel);
        scroll(panel.Panel, notches);
        float moved = target(panel.Panel) - before;
        if (Math.Abs(moved) < 0.5f || panel.Overlay) return;
        Link.SettingsScrollOffset?.SetValue(panel.Panel, before + moved);
        var view = panel.View;
        float y = Math.Clamp(p.Y - moved, view.Y + 2, view.Y + view.Height - 3);
        Frame.MovePointerTo(new Vector2(p.X, y) / Scale);
        settingsFollow = tries < 3 ? (direction, Screen.SettingsDraws, tries + 1, Frame.Now + 1) : null;
    }

    /// <summary>Takes the step left after a settings scroll once the panel has drawn its new rows (every frame, before the frame's own acts).</summary>
    static void SettingsFollow()
    {
        if (settingsFollow is not { } f) return;
        if (Frame.Now > f.Until || Screen.Interface is not { } pi || Link.SettingsOpen?.Invoke(pi) != true) { settingsFollow = null; return; }
        if (Screen.SettingsDraws <= f.Draws) return;
        settingsFollow = null;
        SettingsStep(f.Direction, follow: true, tries: f.Tries);
    }

    /// <summary>The right stick over the map: the map's own view pans (as a drag with the mouse does), by screen heights this frame.</summary>
    static void PanMap(Vector2 heights)
    {
        if (heights == Vector2.Zero || Screen.Interface is not { } pi || Link.MapView?.Invoke(pi) is not { } view || Link.MapViewport is not { } port) return;
        try
        {
            var before = view.Centre;
            view.Pan(port(pi), -heights * Frame.WindowSize.Y * Scale.Y);
            // At full zoom-out the game keeps the map's centre where it is (its own drag does not move it either): say how to pan instead.
            if (view.Centre == before && view.Zoom <= 1.001f && heights.LengthSquared() > 1e-8f && Frame.Now - mapZoomNotice > 8)
            {
                mapZoomNotice = Frame.Now;
                string zoom = Frame.ButtonFor("window.map", Actions.MapZoomLayer) is { } held ? $"hold {Name(held)} + right stick" : "the zoom buttons";
                Overlay.Toast($"The map is fully zoomed out: zoom in first ({zoom}), then the right stick pans it.", 4);
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException) { Health.Error("panning the map", e); }
    }

    static double mapZoomNotice = -100;

    // ------------------------------------------------------------------ the camera

    /// <summary>Applies <see cref="Camera"/> in each control tick of the session the interface uses (the event is public, no patch needed).</summary>
    static void WatchTicks()
    {
        var session = Session;
        if (ReferenceEquals(session, tickedSession)) return;
        if (tickedSession is not null) tickedSession.Ticked -= OnTick;
        tickedSession = session;
        if (session is not null) session.Ticked += OnTick;
    }

    static void OnTick(ActionState _)
    {
        var intent = Camera;
        if (EdgePan != Vector2.Zero && tickedSession?.Camera.Settings.EdgeScroll == true)
        {
            var pan = intent.Pan + EdgePan;
            intent = intent with { Pan = pan.Length() > 1 ? Vector2.Normalize(pan) : pan };
        }
        if (!intent.Any || tickedSession is not { } session) return;
        try
        {
            var rig = session.Camera;
            if (rig.IsFree) return;
            var s = rig.Strategy;
            var set = rig.Settings;
            float h = (float)session.Ticks.TickSeconds;
            if (intent.Pan != Vector2.Zero)
            {
                float speed = KenshiCamera.PanSpeed(set.MoveSpeed, s.Distance) * h;
                s.Move(intent.Pan.Y * speed, intent.Pan.X * speed);
                // Panning lets go of the character the camera follows, as the pan keys do.
                if (Screen.Interface is { } pi && Link.GetFollow?.Invoke(pi) is not null) Link.SetFollow?.Invoke(pi, null);
            }
            if (intent.Turn != 0) s.Rotate(intent.Turn * set.RotateSpeedX * KenshiCamera.YawKeyInput * h * Deg * (set.InvertX ? -1 : 1));
            if (intent.Zoom != 0) s.Zoom(intent.Zoom * KenshiCamera.ZoomKeyRate * h / KenshiCamera.WheelNotchInput);
            if (intent.Tilt != 0) s.PitchStep(set.RotateSpeedY * KenshiCamera.TiltKeyInput * intent.Tilt * h * Deg * (set.InvertY ? -1 : 1));
        }
        catch (Exception e) when (e is not OutOfMemoryException) { Health.Error("the analog camera", e); }
    }

    /// <summary>Lets go of everything (the pad or the window went away, the mod was switched off).</summary>
    public static void ReleaseAll()
    {
        commandUpSent = false;
        cancelArmedUntil = -1;
        focusAfterCycle = null;
        Replay.ReleaseEverything();
        tapsToRelease.Clear();
        Camera = default;
        EdgePan = default;
    }
}
