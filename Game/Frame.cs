using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Gamepad.Core;
using Gamepad.Readers;
using Meitou.Modding;
using Silk.NET.GLFW;
using Silk.NET.Input;
using Silk.NET.Windowing;

namespace Gamepad;

/// <summary>
/// The mod's one loop, run once a frame on the game thread right after the window's events (a postfix on Silk's <c>GlfwWindow.DoEvents</c>, which
/// the game calls at the top of every frame, also under a loading screen and with the settings open): read the pad and the screen, map them to game
/// actions, act. The pointer is where the real cursor is; the pad moves it and the game draws its pointer there.
/// </summary>
static class Frame
{
    static readonly Stopwatch clock = Stopwatch.StartNew();
    public static double Now => clock.Elapsed.TotalSeconds;

    /// <summary>The pointer in window coordinates (GLFW's cursor coordinates), kept as a float so slow moves are not lost to rounding.</summary>
    internal static Vector2 Pointer;
    /// <summary>Framebuffer pixels per window unit (the interface works in framebuffer pixels).</summary>
    internal static Vector2 PixelScale = Vector2.One;
    internal static Vector2 PointerPixels => Pointer * PixelScale;
    static Vector2 windowSize = new(1920, 1080);
    /// <summary>The window's size in window coordinates.</summary>
    internal static Vector2 WindowSize => windowSize;
    /// <summary>The pad pictures the prompts use now (the pad's own, or the one chosen on the settings page).</summary>
    internal static PadKind PromptKindNow => PromptKind(Options.Current);

    internal static FrameView? View;

    static ModContext? context;
    static string folder = ".";
    static IPadReader? reader;
    static readonly Mapper mapper = new();

    /// <summary>The button <paramref name="action"/> is on in <paramref name="layer"/> of the layout in use (tap or hold), for a notice that names it.</summary>
    internal static PadButton? ButtonFor(string layer, string action)
    {
        if (!mapper.Layout.Layers.TryGetValue(layer, out var slots)) return null;
        foreach (var (button, slot) in slots)
            if (slot.Tap == action || slot.Hold == action) return button;
        return null;
    }
    static Options? configured;
    static double last;
    static PadFrame pad;
    static ScreenFacts facts;
    static MapResult? lastResult;
    static double lastPadUse = -100;
    static bool focused = true, wasActive, readyLogged;
    static Vector2? expected;
    static Vector2 lastMove;
    static int doubledFrames;
    static double doubledSince;
    static bool doubledWarned;
    static int stuckMoves;
    static string? focusKey;
    static readonly Queue<(int Row, int Column)> keyClicks = new();
    static StreamWriter? recorder;
    static double recordStart;
    static PadFrame recorded;
    static bool ignoreFocus, recordingWantsVirtual;
    static Vector2? lastReal;
    static string lastMode = "";

    public static void Init(ModContext c)
    {
        context = c;
        folder = c.Folder;
    }

    /// <summary>The postfix on <c>GlfwWindow.DoEvents</c>.</summary>
    public static void Run(object window)
    {
        double now = Now;
        float dt = (float)Math.Min(now - last, 0.25);
        last = now;
        if (window is not IWindow w) return;
        try { Step(w, now, dt); }
        catch (Exception e) when (e is not OutOfMemoryException) { Health.Error("the frame", e); }
    }

    static void Step(IWindow w, double now, float dt)
    {
        var options = Options.Current;
        if (!ReferenceEquals(options, configured)) Configure(options);
        if (!options.Enabled)
        {
            if (wasActive) Deactivate();
            View = null;
            return;
        }
        reader ??= CreateReader(options);
        Measure(w);

        if (reader is RecordedReader rec && !rec.Started && Screen.Interface is { } pi && Link.UiVisible?.Invoke(pi) == true) rec.Start();
        pad = reader.Poll();
        Record(pad, now);
        if (pad.Connected && !readyLogged)
        {
            readyLogged = true;
            Health.Log($"ready: {reader.Name}, '{pad.Name}' ({pad.Kind})");
            Overlay.Toast($"Pad: {pad.Name}");
        }

        if (!Replay.Ready || !focused && !ignoreFocus || !pad.Connected)
        {
            if (wasActive) Deactivate();
            View = Replay.Ready ? new FrameView(PromptKind(options), false, [], null, null, null, null) : null;
            Offers.Update(default, false);
            return;
        }
        wasActive = true;
        FollowRealCursor();
        facts = Screen.Read(PointerPixels);
        var mode = Modes.Decide(facts, KeyboardWanted(options));
        // The thing under the pointer and its options (the strip's second line; Y gives its extra option through the world.context layer).
        // Not over the HUD: a right click there goes to the HUD's button, not to what is behind it.
        var offer = Offers.Update(PointerPixels, options.ContextButtons && mode == PadMode.World && !facts.Hud);
        facts = facts with { Context = offer?.ExtraLabel is not null };
        var result = mapper.Update(pad, mode, facts, now, dt);
        lastResult = result;
        while (keyClicks.TryDequeue(out var click)) mapper.PressKey(click.Row, click.Column, result.Acts, result.Typed);
        if (result.Used) lastPadUse = now;
        MovePointer(result.Pointer, result.Mode);
        JumpIntoMenu(facts);
        LongHoldNotice(result);
        Actuator.Apply(result, facts);
        Steps();
        Feedback.Play(reader, options);
        string modeName = $"{result.Mode}{(result.CameraLayer ? "+camera" : "")}{(result.Stances ? "+stances" : "")}"
            + string.Concat(new[] { Overlays.Context, Overlays.Hud, Overlays.Tabs, Overlays.Map, Overlays.BuildWindow, Overlays.Saves, Overlays.Settings }
                .Where(o => result.Overlay.HasFlag(o)).Select(o => "+" + o.ToString().ToLowerInvariant()));
        if (modeName != lastMode) lastMode = modeName;
        View = new FrameView(PromptKind(options), ShowPrompts(options, facts), Prompts(result), result.Stances ? "Stances" : null, Line2(result, offer), result.Keyboard,
            VirtualCursor.On && VirtualCursor.HardwareMouse ? PointerPixels : null, result.Keyboard is null ? null : Screen.FocusedWindow());
    }

    static void Configure(Options options)
    {
        configured = options;
        if (options.VirtualPointer) VirtualCursor.Switch(true, "chosen on the settings page");
        else if (VirtualCursor.On && VirtualCursor.Why == "chosen on the settings page") VirtualCursor.Switch(false, "chosen on the settings page");
        mapper.Settings = options.Mapper;
        mapper.Layout = LayoutBuilder.Build(folder, options, Health.Log, Health.Warn);
    }

    /// <summary>Lays a new layout (the settings page changed a button, or the layout file was edited and re-read from the F10 row).</summary>
    public static void Reconfigure() => configured = null;

    static void Deactivate()
    {
        wasActive = false;
        var released = mapper.ReleaseAll();
        Actuator.Apply(released, facts);
        Actuator.ReleaseAll();
        expected = null;
    }

    static IPadReader CreateReader(Options options)
    {
        // A test run: a playback file in the game's working folder (a harness's scratch folder) or in the mod folder.
        foreach (string candidate in new[] { Path.Combine(Environment.CurrentDirectory, "Gamepad.playback.txt"), Path.Combine(folder, "Gamepad.playback.txt") })
            if (File.Exists(candidate)) return Recorded(candidate);
        if (options.Reader == ReaderKind.Recorded) return Recorded(Path.Combine(folder, "Gamepad.recording.txt"));
        if (options.Reader == ReaderKind.Sdl3)
        {
            if (Sdl3Reader.TryCreate(folder, out string why) is { } sdl)
            {
                Health.Log("reader: SDL3");
                return sdl;
            }
            Health.Warn($"SDL3 reader unavailable, using GLFW: {why}");
            Overlay.Toast("SDL3 could not start: the pad is read with GLFW (no rumble).", 6);
        }
        Health.Log("reader: GLFW");
        return new GlfwReader();
    }

    static IPadReader Recorded(string file)
    {
        var problems = new List<string>();
        Recording recording;
        try { recording = Recording.Parse(File.ReadAllText(file), problems); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Health.Warn($"recording {file} unreadable: {e.Message}; using GLFW");
            return new GlfwReader();
        }
        foreach (string p in problems) Health.Warn($"recording {Path.GetFileName(file)}: {p}");
        ignoreFocus = recording.Options.ContainsKey("ignore-focus");
        recordingWantsVirtual = recording.Options.ContainsKey("virtual-cursor");
        if (recordingWantsVirtual) VirtualCursor.Switch(true, "the recording asks for it: the real mouse is not moved");
        Health.Log($"reader: PLAYBACK of {file}{(ignoreFocus ? " (window focus ignored)" : "")}");
        return new RecordedReader(recording, file);
    }

    // ------------------------------------------------------------------ the window and the pointer

    static unsafe void Measure(IWindow w)
    {
        var size = w.Size;
        var fb = w.FramebufferSize;
        if (size.X > 0 && size.Y > 0)
        {
            windowSize = new Vector2(size.X, size.Y);
            PixelScale = new Vector2(fb.X / (float)size.X, fb.Y / (float)size.Y);
        }
        try { focused = GlfwProvider.GLFW.Value.GetWindowAttrib((WindowHandle*)w.Handle, WindowAttributeGetter.Focused); }
        catch (Exception e) when (e is not OutOfMemoryException) { focused = true; Health.Error("reading the window focus", e); }
    }

    /// <summary>
    /// The real mouse moved (or another program moved the cursor): the pointer follows it. Moves that keep agreeing with the stick while it moves
    /// the pointer mean a second program turns the same pad into a mouse (Steam's desktop layout, reWASD, JoyToKey): said once.
    /// </summary>
    static void FollowRealCursor()
    {
        if (VirtualCursor.On)
        {
            // The pad's pointer is the game's; the real mouse moving takes it over.
            var now = Replay.RealCursor;
            if (now is { } r && lastReal is { } before && Vector2.DistanceSquared(r, before) > 2.25f && !recordingWantsVirtual)
            {
                Pointer = VirtualCursor.Position = r;
                Replay.MarkRealPointerMove();
            }
            else if (lastReal is null) Pointer = VirtualCursor.Position = now ?? windowSize / 2;
            lastReal = now;
            return;
        }
        if (Replay.Cursor is not { } real) return;
        if (expected is not { } e) { Pointer = real; expected = real; return; }
        var drift = real - e;
        if (drift.LengthSquared() <= 2.25f) return;
        Pointer = real;
        expected = real;
        Replay.MarkRealPointerMove();
        if (lastMove.LengthSquared() > 4 && Vector2.Dot(Vector2.Normalize(drift), Vector2.Normalize(lastMove)) > 0.7f)
        {
            if (Now - doubledSince > 3) { doubledSince = Now; doubledFrames = 0; }
            if (++doubledFrames >= 12 && !doubledWarned)
            {
                doubledWarned = true;
                Overlay.Toast("Another program also moves the pointer with this pad (Steam Input, reWASD, JoyToKey): turn it off for Meitou.", 10);
            }
        }
    }

    static void MovePointer(Vector2 screenHeights, PadMode mode)
    {
        lastMove = screenHeights * windowSize.Y;
        // The pull toward people (Core/Magnet): in the world, while the stick moves the pointer toward someone.
        if (mode == PadMode.World && !facts.OverWindow && Options.Current.PointerPull > 0 && lastMove != Vector2.Zero && lastResult is { } r
            && !Health.IsOff(PullPart))
        {
            try { lastMove = Magnet.Pull(Pointer, lastMove, r.PointerTilt, People(), windowSize.Y * PullRadius, Options.Current.PointerPull); }
            catch (Exception e) when (e is not OutOfMemoryException) { Health.Error(PullPart, e); }
        }
        // The game's edge scrolling reads the OS cursor: with the pad's own pointer, pushing it against the edge pans here.
        var edge = Vector2.Zero;
        if (VirtualCursor.On && mode is PadMode.World or PadMode.Build && !facts.OverWindow)
        {
            var want = Pointer + lastMove;
            if (want.X <= 0 && lastMove.X < 0) edge.X = -1; else if (want.X >= windowSize.X - 1 && lastMove.X > 0) edge.X = 1;
            if (want.Y <= 0 && lastMove.Y < 0) edge.Y = 1; else if (want.Y >= windowSize.Y - 1 && lastMove.Y > 0) edge.Y = -1;
        }
        Actuator.EdgePan = edge;
        if (lastMove == Vector2.Zero || Health.IsOff("moving the pointer")) return;
        if (Replay.Mouse?.Cursor.CursorMode is CursorMode.Disabled or CursorMode.Raw) return;   // the camera is orbiting: the game holds the cursor
        MovePointerTo(Pointer + lastMove);
    }

    /// <summary>Puts the pointer at a window position (clamped to the window): the real cursor moves and the game hears a mouse move.</summary>
    internal static void MovePointerTo(Vector2 to)
    {
        var target = Vector2.Clamp(to, Vector2.Zero, windowSize - Vector2.One);
        var before = Replay.Cursor;
        Pointer = target;
        var rounded = new Vector2(MathF.Round(target.X), MathF.Round(target.Y));
        if (before is { } b && b == rounded) return;
        if (!Replay.MoveCursor(rounded)) return;
        expected = rounded;
        // On Wayland a program cannot move the pointer, and the game draws its pointer at the cursor: say so once instead of trying forever.
        if (VirtualCursor.On) return;
        if (Replay.Cursor is { } after && before is { } was && after == was)
        {
            if (++stuckMoves == 30)
            {
                VirtualCursor.Switch(true, "the window system does not let a program move the cursor (Wayland?)");
                VirtualCursor.Position = target;
                lastReal = Replay.RealCursor;
                Overlay.Toast("This system won't let the pad move the mouse cursor: the pad moves the game's pointer instead.", 8);
            }
        }
        else stuckMoves = 0;
    }

    // ------------------------------------------------------------------ the keyboard, prompts, steps

    static bool KeyboardWanted(Options o)
    {
        // A new text box (or none) forgets the last "Done" and "keyboard please".
        string? key = Screen.Interface is { } pi && Link.Screens?.Invoke(pi)?.Focus is { } f ? f.Screen + "/" + f.Widget : null;
        if (key != focusKey)
        {
            focusKey = key;
            Actuator.KeyboardDismissed = false;
            if (key is null) Actuator.KeyboardAsked = false;
        }
        if (o.Keyboard == KeyboardShow.Off && !Actuator.KeyboardAsked) return false;
        if (Actuator.KeyboardDismissed) return false;
        if (o.Keyboard == KeyboardShow.Always || Actuator.KeyboardAsked) return true;
        return lastPadUse > Replay.LastRealInput || !Replay.RealKeyboardLast && Now - lastPadUse < 2;
    }

    public static void KeyClicked(int row, int column) => keyClicks.Enqueue((row, column));

    static PadKind PromptKind(Options o) => o.PromptStyle != PadKind.None ? o.PromptStyle : pad.Kind == PadKind.PlayStation ? PadKind.PlayStation : PadKind.Xbox;

    static bool ShowPrompts(Options o, in ScreenFacts f) => !f.NoInterface && o.Prompts switch
    {
        PromptShow.Always => true,
        PromptShow.Off => false,
        _ => lastPadUse > Replay.LastRealInput && Now - lastPadUse < 30,
    };

    /// <summary>
    /// The strip's first line: the controls of this screen and layer. Y's extra option is left to the second line; with the stances held, the
    /// stances only, lit when the lead selected character has them on. The D-pad's pairs are one prompt each (left/right, up/down) when both do
    /// the same kind of thing, and one for all four when they all do the same.
    /// </summary>
    static List<Prompt> Prompts(MapResult r)
    {
        var list = new List<Prompt>();
        var labels = new Dictionary<PadButton, string>();
        foreach (var (control, tap, hold) in mapper.Prompts(r.Mode, r.Overlay))
        {
            if (tap == Actions.Context) continue;
            string label = Word(tap, r.Mode);
            if (hold != Actions.None) label = label.Length == 0 ? $"hold: {Word(hold, r.Mode)}" : $"{label} / hold: {Word(hold, r.Mode)}";
            if (label.Length == 0) continue;
            if (!r.Stances && PromptPairs.IsDPad(control)) { labels[control] = label; continue; }
            list.Add(new(control, label, r.Stances && Stances.On(tap)));
        }
        foreach (var (control, label) in PromptPairs.Merge(labels)) list.Add(new(control, label));
        return list;
    }

    static string Word(string action, PadMode mode) =>
        action == Actions.CharFollow && Screen.Interface is { } pi && Link.GetFollow?.Invoke(pi) is not null ? "Unfollow"
        : Actions.Exists(action) ? Actions.PromptIn(mode, action) : action;

    static PadButton? noticedHold;

    /// <summary>A control held past the hold time toward a long hold ("Cancel all"): one notice saying that keeping it held does that.</summary>
    static void LongHoldNotice(MapResult r)
    {
        if (r.LongHoldPending is not { } pending) { noticedHold = null; return; }
        if (noticedHold == pending.Control) return;
        noticedHold = pending.Control;
        Overlay.Toast($"Keep holding {Controls.Label(pending.Control, PromptKindNow)}: {Actions.Info(pending.Action).Prompt.ToLowerInvariant()}", 1.5);
    }

    /// <summary>
    /// The strip's second line, over something with options in the world: its name, what the order button does there, Y's extra option, and how
    /// many more the game's menu (the order button held) has.
    /// </summary>
    static ContextLine? Line2(MapResult r, Offer? offer)
    {
        if (offer is null || r.Mode != PadMode.World || r.Stances) return null;
        PadButton? order = null, extra = null, click = null, highlight = null;
        foreach (var c in Controls.All)
        {
            var slot = mapper.Layout.Lookup(PadMode.World, r.Overlay, c);
            if (order is null && slot.Tap == Actions.Command) order = c;
            if (extra is null && slot.Tap == Actions.Context) extra = c;
            if (click is null && slot.Tap == Actions.Click) click = c;
            if (highlight is null && slot.Tap == Actions.Highlight) highlight = c;
        }
        var items = new List<Prompt>();
        if (offer.Select is { } select && click is { } a) items.Add(new(a, select));
        if (offer.OpensMenu && order is { } menu) items.Add(new(menu, $"Options ({offer.More})"));
        else if (offer.QuickWord is { } word && order is { } o)
            items.Add(new(o, offer.NeedsAlt && highlight is { } alt ? $"{word} (hold {Controls.Label(alt, PromptKindNow)})" : word));
        if (offer.ExtraLabel is { } label && extra is { } y) items.Add(new(y, label));
        if (!offer.OpensMenu && offer.More > 0 && order is { } held)
            items.Add(new(held, items.Any(i => i.Control == held) ? $"held: {offer.More} more" : $"held: {offer.More} options"));
        if (offer.Hint is { } hint) items.Add(new(PadButton.None, hint));
        if (items.Count == 0) return null;
        return new ContextLine(offer.Title, items);
    }

    // ------------------------------------------------------------------ the game's menu and the pull toward people

    static bool menuWasOpen, menuJumpPending;

    /// <summary>
    /// The game's menu opened on the pad's order button: the pointer jumps onto the menu's title, just above its first row (once the rows are
    /// laid out). The title gives no order, so letting go in place closes the menu with nothing given, as with a mouse (some targets open the
    /// menu on the press itself, so a plain tap must not pick a row); D-pad down reaches the first row, and letting go over a row gives it. A
    /// menu opened with the mouse is left alone.
    /// </summary>
    static void JumpIntoMenu(in ScreenFacts f)
    {
        if (!f.ContextMenu)
        {
            menuWasOpen = menuJumpPending = false;
            return;
        }
        if (!menuWasOpen)
        {
            menuWasOpen = true;
            menuJumpPending = mapper.HoldsAction(Actions.Command);
        }
        if (!menuJumpPending || Screen.ContextRows() is not { Count: > 0 } rows) return;
        menuJumpPending = false;
        MovePointerTo(new Vector2(rows[0].X + rows[0].Width / 2, rows[0].Y - Math.Max(4, rows[0].Height / 2)) / PixelScale);
    }

    const string PullPart = "the pull toward people";
    /// <summary>How near (screen heights) a person's body line must be to pull the pointer.</summary>
    const float PullRadius = 0.05f;
    /// <summary>A person's height in world units (10 = 1 m), for their body line on the screen.</summary>
    const float BodyHeight = 17;
    /// <summary>How far from the eye people count (the game's own hover outline reach).</summary>
    const float PullReach = 2000;
    static readonly List<(Vector2 Feet, Vector2 Head)> people = [];

    /// <summary>The body lines (feet to head, window coordinates) of the people on the screen, apart from the selected ones.</summary>
    static List<(Vector2 Feet, Vector2 Head)> People()
    {
        people.Clear();
        if (Screen.Interface is not { } pi || Link.Project is not { } project || Screen.Session?.CurrentSnapshot.Characters is not { } all) return people;
        var eye = Link.Eye?.Invoke(pi);
        var selected = Link.Selected?.Invoke(pi);
        var scale = new Vector2(Math.Max(PixelScale.X, 1e-3f), Math.Max(PixelScale.Y, 1e-3f));
        foreach (var c in all)
        {
            if (eye is { } e && Vector3.DistanceSquared(e, c.Position) > PullReach * PullReach) continue;
            if (selected is not null && selected.Any(s => s.Id.Equals(c.Id))) continue;
            if (project(pi, c.Position) is not { } feet || project(pi, c.Position + new Vector3(0, BodyHeight, 0)) is not { } head) continue;
            feet /= scale;
            head /= scale;
            if (!Inside(feet) && !Inside(head)) continue;
            people.Add((feet, head));
        }
        return people;
    }

    static bool Inside(Vector2 p) => p.X >= 0 && p.Y >= 0 && p.X < windowSize.X && p.Y < windowSize.Y;

    /// <summary>A recording's steps that are due: a key (by name, or a game action's bound key), a log line, a screenshot.</summary>
    static void Steps()
    {
        if (reader is not RecordedReader rec) return;
        while (rec.TryStep(out var step))
        {
            switch (step.Command)
            {
                case "log": Health.Log($"step: {step.Argument}"); break;
                case "shot":
                    if (!RequestScreenshot()) Actuator.TapAction(GameActions.Screenshot);
                    Health.Log($"step: screenshot {step.Argument}");
                    break;
                case "key": Actuator.TapKeyName(step.Argument); break;
                case "pointer":
                    var parts = step.Argument.Split(',');
                    if (parts.Length == 2 && float.TryParse(parts[0], CultureInfo.InvariantCulture, out float fx) && float.TryParse(parts[1], CultureInfo.InvariantCulture, out float fy))
                        MovePointerTo(new Vector2(fx, fy) * windowSize);
                    break;
                case "state": Health.Log($"step: state {Status()}"); break;
                default: Health.Warn($"recording: unknown step '{step.Command}'"); break;
            }
        }
    }

    /// <summary>
    /// A test run's screenshot, asked of the game host directly (its <c>ScreenshotRequested</c>, found through the game's own KeyDown handler on the
    /// keyboard): the screenshot key would be swallowed by a focused text box. Test runs only.
    /// </summary>
    static bool RequestScreenshot()
    {
        try
        {
            if (Replay.Keyboard is null || Link.KeyDownField?.GetValue(Replay.Keyboard) is not Delegate handlers) return false;
            foreach (var d in handlers.GetInvocationList())
            {
                object? host = d.Target;
                if (host is not null && host.GetType().Name != "GameHost")
                    host = host.GetType().GetFields(Link.Any).FirstOrDefault(f => f.FieldType.Name == "GameHost")?.GetValue(host);
                if (host?.GetType().GetField("ScreenshotRequested", Link.Any) is { FieldType: var t } field
                    && t == typeof(bool))
                {
                    field.SetValue(host, true);
                    return true;
                }
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException) { Health.Error("test screenshot", e); }
        return false;
    }

    // ------------------------------------------------------------------ recording and status

    static void Record(in PadFrame frame, double now)
    {
        if (recorder is null || Recording.Same(frame, recorded)) return;
        recorded = frame;
        recorder.WriteLine(Recording.Format(now - recordStart, frame));
    }

    public static string ToggleRecording()
    {
        if (recorder is not null)
        {
            recorder.Dispose();
            recorder = null;
            return "recording stopped";
        }
        string file = Path.Combine(folder, $"Gamepad.recording-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
        try
        {
            recorder = new StreamWriter(file) { AutoFlush = true };
            recorder.WriteLine(Recording.Header);
            recorder.WriteLine($"@ kind {(pad.Kind == PadKind.PlayStation ? "playstation" : "xbox")}");
            if (pad.Name.Length > 0) recorder.WriteLine($"@ name {pad.Name}");
            recordStart = Now;
            recorded = default;
            return $"recording to {Path.GetFileName(file)}";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return $"could not record: {e.Message}"; }
    }

    /// <summary>The F10 row: the reader, the pad, its mapping, live sticks and triggers, the mode and layer, the last action.</summary>
    public static string Status()
    {
        var o = Options.Current;
        if (!o.Enabled) return "off (Settings > Mod settings > Gamepad)";
        var r = lastResult;
        string sticks = pad.Connected
            ? string.Create(CultureInfo.InvariantCulture, $"L {pad.Left.X:+0.00;-0.00} {pad.Left.Y:+0.00;-0.00}  R {pad.Right.X:+0.00;-0.00} {pad.Right.Y:+0.00;-0.00}  LT {pad.LeftTrigger:0.00} RT {pad.RightTrigger:0.00}")
            : "no pad";
        string held = mapper.Held == PadButton.None ? "none" : mapper.Held.ToString();
        string off = Health.OffParts.Count > 0 ? $" | off: {string.Join(", ", Health.OffParts)}" : "";
        return $"{reader?.Name ?? "no reader"}: {reader?.Status ?? "-"} | {sticks} | held {held} | {lastMode}{(focused ? "" : " (window not focused)")}"
            + $" | {Screen.Describe(PointerPixels)}{(VirtualCursor.On ? " (game's pointer only)" : "")}"
            + $" | under the pointer: {Offers.Describe()}{Camera()} | last: {Actuator.LastAction} | input {Replay.Describe()}{off}";
    }

    /// <summary>The follow camera and the map window's tab, for the status line (test runs read them).</summary>
    static string Camera()
    {
        if (Screen.Interface is not { } pi) return "";
        string follow = Link.GetFollow?.Invoke(pi) is not null ? " | camera follows" : "";
        string tab = Link.Screens?.Invoke(pi) is { } screens && screens.IsOpen("overview") ? $" | map tab {screens.GetTab("overview", "TabsMain")}" : "";
        string map = tab.Length > 0 && Link.MapView?.Invoke(pi) is { } view
            ? string.Create(CultureInfo.InvariantCulture, $" centre {view.Centre.X:0.000},{view.Centre.Y:0.000} zoom {view.Zoom:0.00}") : "";
        string settings = "";
        if (Link.SettingsOpen?.Invoke(pi) == true && Screen.SettingsPanel() is { } panel)
        {
            int row = PanelStep.Under(PointerPixels, panel.Rows);
            string slider = row >= 0 && panel.Rows[row].IsSlider ? string.Create(CultureInfo.InvariantCulture, $", a slider at {panel.Rows[row].Fraction:0.000}") : "";
            settings = string.Create(CultureInfo.InvariantCulture,
                $" | settings scroll {Link.SettingsScrollTarget?.Invoke(panel.Panel) ?? -1:0}/{Link.SettingsMaxScroll?.Invoke(panel.Panel) ?? -1:0}, pointer on row {row} of {panel.Rows.Count}{slider}{(panel.Overlay ? ", a list over it" : "")}");
        }
        string build = Link.BuildModeOn?.Invoke(pi) == true
            ? $" | build: {Link.BuildQueue?.Invoke(pi)?.Count ?? -1} placed{(Link.WallLine?.Invoke(pi) is not null ? ", laying a wall" : "")}" : "";
        string floor = Link.Floor?.Invoke(pi) is { } f ? $" | floor {f.Get()}" : "";
        return follow + tab + map + settings + build + floor;
    }

    internal static IPadReader? Reader => reader;
}
