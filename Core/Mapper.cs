using System.Numerics;

namespace Gamepad.Core;

/// <summary>The feel settings the mapper uses (copied from the settings page; plain values so the tests can set them).</summary>
public sealed record MapperSettings
{
    public float DeadZone { get; init; } = 0.15f;
    public float OuterZone { get; init; } = 0.95f;
    /// <summary>Pointer speed at full tilt, in screen heights per second (the same feel at 1080p and 4K).</summary>
    public float PointerSpeed { get; init; } = 1.1f;
    public float PointerCurve { get; init; } = 2f;
    public bool SlowOverTargets { get; init; } = true;
    public float TargetSlowdown { get; init; } = 0.45f;
    public bool PointerOnRight { get; init; }
    public float HoldSeconds { get; init; } = 0.35f;
    /// <summary>The hold time of an action that throws work away (Actions: LongHold, the build plan's "Cancel all"): a slow tap never reaches it.</summary>
    public float LongHoldSeconds { get; init; } = 1f;
    public float RepeatDelay { get; init; } = 0.4f;
    public float RepeatEvery { get; init; } = 0.12f;
    public float CameraPan { get; init; } = 1f;
    public float CameraTurn { get; init; } = 1f;
    public float CameraZoom { get; init; } = 1f;
    public bool InvertZoom { get; init; }
    /// <summary>Wheel notches per second at full tilt, when the stick scrolls a list.</summary>
    public float ScrollRate { get; init; } = 10f;
    public bool TouchMovesPointer { get; init; } = true;
    /// <summary>Screen heights the pointer moves for one width of the touchpad.</summary>
    public float TouchSpeed { get; init; } = 1.2f;
    public bool MotionAiming { get; init; }
    /// <summary>Screen heights per radian of turning the pad.</summary>
    public float MotionSpeed { get; init; } = 0.6f;
    public float TriggerPress { get; init; } = 0.5f;
    public float TriggerRelease { get; init; } = 0.3f;
}

public enum ActPhase { Begin, End, Do }

/// <summary>One thing for the actuator to do: start or end a held action, or do an instant one, with the control that caused it.</summary>
public readonly record struct Act(ActPhase Phase, string Action, PadButton Control);

/// <summary>How the camera should move this frame, each in -1..1 (applied in the game's control tick): pan right/forward, turn, zoom in, tilt up.</summary>
public readonly record struct CameraIntent(Vector2 Pan, float Turn, float Zoom, float Tilt)
{
    public bool Any => Pan != Vector2.Zero || Turn != 0 || Zoom != 0 || Tilt != 0;
}

/// <summary>What one frame of the pad asks for.</summary>
public sealed class MapResult
{
    public List<Act> Acts { get; } = [];
    /// <summary>Pointer movement this frame, in screen heights (x right, y down).</summary>
    public Vector2 Pointer { get; set; }
    /// <summary>Whole wheel notches to scroll this frame (positive away from the user, as a mouse wheel).</summary>
    public int Scroll { get; set; }
    /// <summary>Over the map: how far its view moves this frame, in screen heights (x right, y down; the map's content moves the other way).</summary>
    public Vector2 MapPan { get; set; }
    public CameraIntent Camera { get; set; }
    /// <summary>Characters the on-screen keyboard typed this frame.</summary>
    public List<char> Typed { get; } = [];
    public PadMode Mode { get; set; }
    public bool CameraLayer { get; set; }
    /// <summary>The stances button is held: the strip shows the stances.</summary>
    public bool Stances { get; set; }
    /// <summary>The layers over the mode's own this frame.</summary>
    public Overlays Overlay { get; set; }
    /// <summary>How far the pointer stick is pushed (0..1, after the dead zone): the pull toward people works only while it moves.</summary>
    public float PointerTilt { get; set; }
    public KeyboardView? Keyboard { get; set; }
    /// <summary>Whether the pad did anything this frame (the prompts show while it is in use).</summary>
    public bool Used { get; set; }
    /// <summary>A control held past the hold time toward a long-hold action (not reached yet): the frame loop says what keeping it held will do.</summary>
    public (PadButton Control, string Action)? LongHoldPending { get; set; }

    internal void Clear()
    {
        Acts.Clear();
        Typed.Clear();
        Pointer = default;
        Scroll = 0;
        MapPan = default;
        Camera = default;
        PointerTilt = 0;
        Keyboard = null;
        Used = false;
        LongHoldPending = null;
    }
}

/// <summary>
/// The pad's state machine, one <see cref="Update"/> a frame: buttons into actions by the layout (tap, hold, held and repeat; a control's layer is
/// the first <see cref="Overlays"/> that has it), the sticks into pointer motion, camera motion or scrolling, and the on-screen keyboard. No game
/// calls: everything it decides comes back in a <see cref="MapResult"/>, so the tests drive it with plain frames and screens.
/// <para>
/// A held action is ended by the control that began it, whatever the mode is by then (a drag from the world into a window still lets go of the
/// mouse button); a control's slot is looked up when it is pressed.
/// </para>
/// </summary>
public sealed class Mapper
{
    abstract record Active(PadButton Control);
    sealed record Holding(PadButton Control, string Action) : Active(Control);
    sealed record Waiting(PadButton Control, Slot Slot, double Since) : Active(Control);
    sealed record Repeating(PadButton Control, string Action, double Next) : Active(Control);
    sealed record Spent(PadButton Control) : Active(Control);

    readonly Dictionary<PadButton, Active> active = [];
    readonly TriggerGate left = new(), right = new();
    readonly MapResult result = new();
    readonly ScreenKeyboard keyboard = new();
    ScreenFacts facts;
    PadButton previous;
    float scrollCarry;
    Vector2? lastTouch;
    double stickNavNext;
    PadButton? stickNavHeld;
    bool keyboardOpen;

    public Layout Layout { get; set; } = Layout.Default();
    public MapperSettings Settings { get; set; } = new();

    /// <summary>Whether the on-screen keyboard is showing (the mode then is typing).</summary>
    public bool KeyboardOpen => keyboardOpen;
    public ScreenKeyboard Keyboard => keyboard;
    public PadButton Held => previous;

    /// <summary>Whether a control is held as the given action (RT as the order button while the game's menu is open ...).</summary>
    public bool Holds(PadButton control, string action) => active.TryGetValue(control, out var a) && a is Holding h && h.Action == action;

    /// <summary>One frame. <paramref name="now"/> is in seconds (any clock), <paramref name="dt"/> the frame's length.</summary>
    public MapResult Update(in PadFrame pad, PadMode mode, in ScreenFacts screen, double now, float dt)
    {
        result.Clear();
        dt = Math.Clamp(float.IsFinite(dt) ? dt : 0, 0, 0.1f);
        if (!pad.Connected)
        {
            ReleaseAll(result.Acts);
            left.Reset();
            right.Reset();
            result.Mode = mode;
            return result;
        }
        left.Press = right.Press = Settings.TriggerPress;
        left.Release = right.Release = Settings.TriggerRelease;
        var buttons = pad.Buttons & ~(PadButton.LT | PadButton.RT);
        if (left.Update(pad.LeftTrigger)) buttons |= PadButton.LT;
        if (right.Update(pad.RightTrigger)) buttons |= PadButton.RT;

        // The keyboard closes when the text box lets go of the keyboard (Enter, a click elsewhere) or with Done.
        if (keyboardOpen && mode != PadMode.Typing) CloseKeyboard();
        if (mode == PadMode.Typing && !keyboardOpen) OpenKeyboard();
        result.Mode = mode;
        facts = screen;

        var pressed = buttons & ~previous;
        var released = previous & ~buttons;
        result.Used = buttons != PadButton.None || pad.Left.Length() > Settings.DeadZone || pad.Right.Length() > Settings.DeadZone
            || pad.Touch is not null || pressed != 0 || released != 0;

        foreach (var c in Controls.All)
            if ((released & c) != 0) Release(c, now);
        foreach (var c in Controls.All)
            if ((pressed & c) != 0) Press(c, mode, now);
        foreach (var a in active.Values.ToArray()) Tick(a, now);

        bool cameraLayer = HeldAction(Actions.CameraLayer);
        result.CameraLayer = cameraLayer;
        result.Stances = mode == PadMode.World && HeldAction(Actions.StancesLayer);
        result.Overlay = OverlayOf(mode);
        Sticks(pad, mode, screen, now, dt, cameraLayer);

        previous = buttons;
        result.Keyboard = keyboardOpen ? KeyboardViewOf() : null;
        return result;
    }

    /// <summary>Ends everything held (the window lost focus, the pad went away, the mod was switched off).</summary>
    public void ReleaseAll(List<Act> into)
    {
        foreach (var a in active.Values)
            if (a is Holding h && !Actions.Internal(h.Action)) into.Add(new(ActPhase.End, h.Action, h.Control));
        active.Clear();
        previous = PadButton.None;
        stickNavHeld = null;
        lastTouch = null;
    }

    public MapResult ReleaseAll()
    {
        result.Clear();
        ReleaseAll(result.Acts);
        return result;
    }

    // ------------------------------------------------------------------ buttons

    /// <summary>
    /// The layers over the mode's own now: the held stances and camera buttons, then what the screen offers (something with options under the
    /// pointer in the world, a window with tabs under it).
    /// </summary>
    public Overlays OverlayOf(PadMode mode)
    {
        var o = Overlays.None;
        if (HeldAction(Actions.StancesLayer)) o |= Overlays.Stances;
        if (HeldAction(Actions.CameraLayer)) o |= Overlays.Camera;
        if (mode == PadMode.World && facts.Context) o |= Overlays.Context;
        if (mode == PadMode.World && facts.Hud) o |= Overlays.Hud;
        if (mode == PadMode.Window && facts.Tabs) o |= Overlays.Tabs;
        if (mode == PadMode.Window && facts.BuildWindow) o |= Overlays.BuildWindow;
        if (mode == PadMode.Window && facts.Saves) o |= Overlays.Saves;
        if (mode == PadMode.Window && facts.SettingsOpen) o |= Overlays.Settings;
        if (mode == PadMode.Window && facts.MapView) o |= Overlays.Map;
        return o;
    }

    void Press(PadButton c, PadMode mode, double now)
    {
        var slot = Layout.Lookup(mode, OverlayOf(mode), c);
        if (slot.IsEmpty) { active[c] = new Spent(c); return; }
        var kind = Actions.Kind(slot.Tap);
        if (slot.Hold != Actions.None && kind != ActionKind.Held)
        {
            active[c] = new Waiting(c, slot, now);
            return;
        }
        Start(c, slot.Tap, now);
    }

    void Start(PadButton c, string action, double now)
    {
        switch (Actions.Kind(action))
        {
            case ActionKind.Held:
                Begin(c, action);
                active[c] = new Holding(c, action);
                break;
            case ActionKind.Repeat:
                Emit(ActPhase.Do, action, c);
                active[c] = new Repeating(c, action, now + Settings.RepeatDelay);
                break;
            case ActionKind.Instant:
                Emit(ActPhase.Do, action, c);
                active[c] = new Spent(c);
                break;
            default:
                active[c] = new Spent(c);
                break;
        }
    }

    void Release(PadButton c, double now)
    {
        if (!active.Remove(c, out var a)) return;
        switch (a)
        {
            case Holding h: End(c, h.Action); break;
            case Waiting w:
                // Held for its hold time though no frame came while it crossed it (the game stalled): the hold, never the tap.
                string action = now - w.Since >= HoldTime(w.Slot.Hold) ? w.Slot.Hold : w.Slot.Tap;
                Start(c, action, now);
                if (active.Remove(c, out var started) && started is Holding again) End(c, again.Action);
                break;
        }
    }

    /// <summary>How long a control must be held for this hold action: the long hold time for one that throws work away.</summary>
    float HoldTime(string holdAction) => Actions.Info(holdAction).LongHold ? Math.Max(Settings.LongHoldSeconds, Settings.HoldSeconds) : Settings.HoldSeconds;

    void Tick(Active a, double now)
    {
        switch (a)
        {
            case Waiting w when now - w.Since >= HoldTime(w.Slot.Hold):
                active.Remove(w.Control);
                Start(w.Control, w.Slot.Hold, now);
                break;
            case Waiting w when now - w.Since >= Settings.HoldSeconds && Actions.Info(w.Slot.Hold).LongHold:
                result.LongHoldPending = (w.Control, w.Slot.Hold);
                break;
            case Repeating r when now >= r.Next:
                Emit(ActPhase.Do, r.Action, r.Control);
                active[r.Control] = r with { Next = Math.Max(r.Next + Settings.RepeatEvery, now) };
                break;
        }
    }

    bool HeldAction(string action) => active.Values.Any(a => a is Holding h && h.Action == action);

    /// <summary>Whether any control holds this action now (the order button held: the game's menu is the pad's).</summary>
    public bool HoldsAction(string action) => HeldAction(action);

    void Begin(PadButton c, string action)
    {
        if (!Actions.Internal(action)) Emit(ActPhase.Begin, action, c);
    }

    void End(PadButton c, string action)
    {
        if (!Actions.Internal(action)) Emit(ActPhase.End, action, c);
    }

    void Emit(ActPhase phase, string action, PadButton c)
    {
        if (phase == ActPhase.Do && KeyboardAction(action)) return;
        if (phase == ActPhase.Do && action == Actions.OpenKeyboard) { OpenKeyboard(); return; }
        if (phase == ActPhase.Do && action == Actions.KeyDone) CloseKeyboard();
        result.Acts.Add(new(phase, action, c));
    }

    // ------------------------------------------------------------------ the on-screen keyboard

    void OpenKeyboard()
    {
        if (keyboardOpen) return;
        keyboardOpen = true;
        keyboard.Reset();
    }

    void CloseKeyboard() => keyboardOpen = false;

    /// <summary>The keyboard's own keys (moving, typing, Shift, symbols); false for the ones the actuator does (Delete, Enter, Done).</summary>
    bool KeyboardAction(string action)
    {
        switch (action)
        {
            case Actions.KeyUp: keyboard.Move(0, -1); return true;
            case Actions.KeyDown: keyboard.Move(0, 1); return true;
            case Actions.KeyLeft: keyboard.Move(-1, 0); return true;
            case Actions.KeyRight: keyboard.Move(1, 0); return true;
            case Actions.KeyShift: keyboard.ToggleShift(); return true;
            case Actions.KeySymbols: keyboard.ToggleSymbols(); return true;
            case Actions.KeySpace: result.Typed.Add(' '); return true;
            case Actions.KeyPress:
                var (typed, special) = keyboard.Press();
                if (typed is { } ch) result.Typed.Add(ch);
                else if (special == SpecialKey.Back) { result.Acts.Add(new(ActPhase.Do, Actions.KeyBack, PadButton.A)); }
                else if (special == SpecialKey.Enter) result.Acts.Add(new(ActPhase.Do, Actions.KeyEnter, PadButton.A));
                else if (special == SpecialKey.Done) { CloseKeyboard(); result.Acts.Add(new(ActPhase.Do, Actions.KeyDone, PadButton.A)); }
                return true;
        }
        return false;
    }

    /// <summary>A key pressed on the keyboard with the mouse (the overlay's buttons): typed as if chosen with the pad.</summary>
    public void PressKey(int row, int column, List<Act> acts, List<char> typed)
    {
        if (!keyboardOpen) return;
        keyboard.Select(row, column);
        var (ch, special) = keyboard.Press();
        if (ch is { } c) typed.Add(c);
        else if (special == SpecialKey.Back) acts.Add(new(ActPhase.Do, Actions.KeyBack, PadButton.None));
        else if (special == SpecialKey.Enter) acts.Add(new(ActPhase.Do, Actions.KeyEnter, PadButton.None));
        else if (special == SpecialKey.Done) { CloseKeyboard(); acts.Add(new(ActPhase.Do, Actions.KeyDone, PadButton.None)); }
    }

    KeyboardView KeyboardViewOf() =>
        new([.. Enumerable.Range(0, keyboard.RowCount).Select(r => keyboard.KeysOf(r))], keyboard.Row, keyboard.Column, keyboard.Shift, keyboard.Symbols);

    // ------------------------------------------------------------------ sticks

    void Sticks(in PadFrame pad, PadMode mode, in ScreenFacts screen, double now, float dt, bool cameraLayer)
    {
        var s = Settings;
        var pointerRaw = s.PointerOnRight ? pad.Right : pad.Left;
        var otherRaw = s.PointerOnRight ? pad.Left : pad.Right;
        var pointerStick = Stick.Shape(pointerRaw, s.DeadZone, s.OuterZone);
        var otherStick = Stick.Shape(otherRaw, s.DeadZone, s.OuterZone);

        if (mode == PadMode.Typing)
        {
            // The pointer stick moves the highlighted key, with the D-pad's repeat.
            var dir = Stick.Direction(pointerStick, 0.55f);
            if (dir != stickNavHeld)
            {
                stickNavHeld = dir;
                if (dir is { } d) { StepKey(d); stickNavNext = now + Settings.RepeatDelay; }
            }
            else if (dir is { } d && now >= stickNavNext)
            {
                StepKey(d);
                stickNavNext = now + Settings.RepeatEvery;
            }
            lastTouch = null;
            return;
        }
        stickNavHeld = null;

        var move = Stick.Curve(pointerStick, s.PointerCurve) * s.PointerSpeed * dt;
        if (s.SlowOverTargets && screen.OverTarget && pointerStick.Length() < 0.98f) move *= s.TargetSlowdown;
        // The touchpad moves the pointer as a laptop's does: by how far the finger slid.
        if (s.TouchMovesPointer && pad.Touch is { } touch && pad.Fingers == 1)
        {
            if (lastTouch is { } before) move += (touch - before) * new Vector2(s.TouchSpeed * 16f / 9f, s.TouchSpeed);
            lastTouch = touch;
        }
        else lastTouch = null;
        if (s.MotionAiming && pad.Gyro is { } gyro)
        {
            // Turning the pad left (yaw) moves the pointer left, tilting it back (pitch up) moves it up; a little noise is ignored.
            var turn = new Vector2(-gyro.Y, -gyro.X);
            if (turn.Length() > 0.02f) move += turn * s.MotionSpeed * dt;
        }
        result.Pointer = move;
        result.PointerTilt = Math.Min(pointerStick.Length(), 1);

        if (mode == PadMode.Window && screen.MapView && !HeldAction(Actions.MapZoomLayer))
        {
            // Over the map: the other stick pans it (LT held: it zooms, as the wheel).
            scrollCarry = 0;
            result.MapPan = Stick.Curve(otherStick, 1.6f) * s.CameraPan * MapPanRate * dt;
            return;
        }
        if (mode == PadMode.Window || mode == PadMode.World && screen.Hud)
        {
            // The other stick scrolls the list under the pointer, in whole notches (a window's, or the HUD's jobs list and squad bar).
            float rate = Stick.Axis(-otherRaw.Y, s.DeadZone);
            scrollCarry += MathF.Sign(rate) * rate * rate * s.ScrollRate * dt;
            if (rate == 0) scrollCarry = 0;
            int notches = (int)MathF.Truncate(scrollCarry);
            scrollCarry -= notches;
            result.Scroll = notches;
            return;
        }
        scrollCarry = 0;
        float tilt = (HeldAction(Actions.TiltUp) ? 1 : 0) - (HeldAction(Actions.TiltDown) ? 1 : 0);
        var curved = Stick.Curve(otherStick, 1.6f);
        result.Camera = cameraLayer
            ? new CameraIntent(Vector2.Zero, curved.X * s.CameraTurn, -curved.Y * s.CameraZoom * (s.InvertZoom ? -1 : 1), tilt)
            : new CameraIntent(new(curved.X * s.CameraPan, -curved.Y * s.CameraPan), 0, 0, tilt);
    }

    void StepKey(PadButton d)
    {
        switch (d)
        {
            case PadButton.DUp: keyboard.Move(0, -1); break;
            case PadButton.DDown: keyboard.Move(0, 1); break;
            case PadButton.DLeft: keyboard.Move(-1, 0); break;
            default: keyboard.Move(1, 0); break;
        }
    }

    // ------------------------------------------------------------------ prompts

    /// <summary>Screen heights a second the map pans at full tilt (times the camera move speed setting).</summary>
    const float MapPanRate = 0.9f;

    static readonly PadButton[] DPad = [PadButton.DLeft, PadButton.DRight, PadButton.DUp, PadButton.DDown];

    /// <summary>
    /// The controls worth showing for a mode and its layers, in the order a prompt strip lists them: (control, tap action, hold action). With the
    /// stances held, only the stances layer's own controls (the strip then lists the stances and nothing else). Build mode lists its D-pad (turn,
    /// raise and lower); elsewhere the D-pad is listed only where a layer over the mode gives it something (the camera button's tilt and floors,
    /// the HUD's jumps, the settings' keys), never the world's own character keys.
    /// </summary>
    public IEnumerable<(PadButton Control, string Tap, string Hold)> Prompts(PadMode mode, Overlays overlay)
    {
        if (mode == PadMode.World && overlay.HasFlag(Overlays.Stances))
        {
            foreach (var c in Layout.StanceControls)
                if (Layout.Own("world.stances", c) is { IsEmpty: false } own) yield return (c, own.Tap, own.Hold);
            yield break;
        }
        PadButton[] order = mode switch
        {
            PadMode.Typing => [PadButton.A, PadButton.B, PadButton.X, PadButton.Y, PadButton.LT, PadButton.Menu, PadButton.View],
            PadMode.Build => [PadButton.A, PadButton.RT, PadButton.B, PadButton.X, PadButton.Y, .. DPad, PadButton.RB, PadButton.LB, PadButton.View],
            _ => [PadButton.A, PadButton.RT, PadButton.B, PadButton.X, PadButton.Y, PadButton.LT, PadButton.RB, PadButton.LB, PadButton.View, PadButton.RS, PadButton.LS],
        };
        foreach (var c in order)
        {
            var slot = Layout.Lookup(mode, overlay, c);
            if (slot.IsEmpty) continue;
            yield return (c, slot.Tap, slot.Hold);
        }
        if (mode is PadMode.Build or PadMode.Typing) yield break;
        // The D-pad, where a layer over the mode gives it something of its own.
        var over = Layout.LayersOf(mode, overlay).Where(n => n != Layout.LayerName(mode)).ToList();
        foreach (var c in DPad)
        {
            if (!over.Any(n => !Layout.Own(n, c).IsEmpty)) continue;
            var slot = Layout.Lookup(mode, overlay, c);
            if (!slot.IsEmpty) yield return (c, slot.Tap, slot.Hold);
        }
    }

    /// <summary>The prompts with only the camera button perhaps held.</summary>
    public IEnumerable<(PadButton Control, string Tap, string Hold)> Prompts(PadMode mode, bool cameraLayer) =>
        Prompts(mode, cameraLayer ? Overlays.Camera : Overlays.None);
}
