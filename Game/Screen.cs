using System.Numerics;
using Gamepad.Core;
using Meitou.Data.Ui;
using Meitou.Game.Host;
using Meitou.Game.Ui;

namespace Gamepad;

/// <summary>
/// What the game's interface shows, read each frame from the interface (PlayerInterface) the patch on <c>Steer</c> found: open windows, the
/// settings, build mode, a focused text box, the context menu, and whether the pointer is over something a click acts on.
/// </summary>
static class Screen
{
    /// <summary>The game's interface, from the last <c>Steer</c> (it runs every frame of a world or the title).</summary>
    internal static object? Interface;
    /// <summary>The interface's world session (bindings, camera, speed, snapshot).</summary>
    internal static WorldSession? Session => Interface is { } pi && Link.Session is { } s ? s(pi) : null;

    /// <summary>Set by the patch after the game's own <c>Steer</c>: the pointer was over a button or a person an order goes to.</summary>
    internal static bool OverTarget;
    static List<UiControl>? lastControls;
    static double controlsAt;

    public static ScreenFacts Read(Vector2 pointerPixels)
    {
        if (Interface is not { } pi || Link.UiVisible is null || !Link.UiVisible(pi)) return new ScreenFacts { NoInterface = true };
        var screens = Link.Screens?.Invoke(pi);
        var open = screens?.OpenScreens ?? [];
        bool title = Link.TitleOpen?.Invoke(pi) == true;
        bool settings = Link.SettingsOpen?.Invoke(pi) == true, modal = Link.ModalOpen?.Invoke(pi) == true;
        bool overWindow = screens is not null && screens.Contains(pointerPixels) && !(open.Count == 1 && open[0] == Link.TownScreen);
        bool build = Link.BuildModeOn?.Invoke(pi) == true;
        bool contextMenu = Link.ContextMenuOpen?.Invoke(pi) == true;
        return new ScreenFacts
        {
            TextFocus = Link.UiEditing?.Invoke(pi) == true,
            SettingsOpen = settings,
            Modal = modal,
            Title = title,
            ContextMenu = contextMenu,
            OverWindow = overWindow,
            Tabs = screens?.HitTest(pointerPixels) is { } hit && hit.Screen == "overview",
            BuildMode = build,
            CanClose = open.Any(id => id != Link.TownScreen && !(title && id == "title")),
            BareTitle = title && open.Count == 1,
            OverTarget = OverTarget,
            BuildWindow = build && overWindow && screens is not null && EscCloses(screens) == "build",
            Hud = !overWindow && !settings && !modal && !title && !contextMenu && OverHud,
            Saves = open.Count > 0 && open[^1] is "load" or "save" or "import",
            MapView = Link.OverMap?.Invoke(pi, pointerPixels) == true,
        };
    }

    /// <summary>
    /// The window Esc would close now (the game's MyGuiScreenHost.Escape: the top window of the last frame that is not a panel; the town panel is
    /// the game's only panel), or null.
    /// </summary>
    internal static string? EscCloses(MyGuiScreenHost screens) =>
        screens.LastFrame.LastOrDefault(f => f.Id != Link.TownScreen)?.Id ?? screens.OpenScreens.LastOrDefault(id => id != Link.TownScreen);

    /// <summary>Set by the patch after the game's own <c>Steer</c>: the pointer is over a HUD control (the game's pointer-over-interface, no window).</summary>
    internal static bool OverHud;

    /// <summary>
    /// After the game's <c>Steer</c> (once a frame): the interface, and whether the pointer is over a target, from the game's own pointer state (the
    /// pointer is over a control, read from its last arrangement; or over a person an order would go to).
    /// </summary>
    public static void Sample(object pi)
    {
        Interface = pi;
        try
        {
            bool overUi = Link.PointerOverUi?.Invoke(pi) == true;
            // Over the HUD: the game's pointer-over-interface with no window under it (the town panel counts as HUD: it is the game's only panel).
            OverHud = overUi && (Link.Screens?.Invoke(pi)?.HitTest(Frame.PointerPixels) is not { } window || window.Screen == Link.TownScreen);
            if (overUi)
            {
                OverTarget = ControlUnderPointer(pi) is { } c && (c.Type == "Button" || c.Action.Length > 0);
                return;
            }
            OverTarget = Link.HoverTarget?.Invoke(pi) is not null;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { Health.Error("reading the pointer's target", e); }
    }

    /// <summary>The control under the pointer: from the open windows (cheap), else the HUD's last arrangement (made again at most 5 times a second).</summary>
    static UiControl? ControlUnderPointer(object pi)
    {
        var p = Frame.PointerPixels;
        if (Link.Screens?.Invoke(pi)?.HitTest(p) is { } hit) return hit.Control;
        if (Link.UiFrame is null) return null;
        if (lastControls is null || Frame.Now - controlsAt > 0.2)
        {
            lastControls = [.. Link.UiFrame(pi)];
            controlsAt = Frame.Now;
        }
        return MyGuiPresentation.HitTest(lastControls, p.X, p.Y);
    }

    /// <summary>The window holding the focused text box (the union of its controls), for placing the keyboard clear of it; null without a focus.</summary>
    public static UiRect? FocusedWindow()
    {
        if (Interface is not { } pi || Link.Screens?.Invoke(pi) is not { Focus: { } f } host) return null;
        var frame = host.LastFrame.FirstOrDefault(x => x.Id == f.Screen);
        if (frame is null || frame.Controls.Count == 0) return null;
        float x0 = frame.Controls.Min(c => c.Bounds.X), y0 = frame.Controls.Min(c => c.Bounds.Y);
        float x1 = frame.Controls.Max(c => c.Bounds.X + c.Bounds.Width), y1 = frame.Controls.Max(c => c.Bounds.Y + c.Bounds.Height);
        return new UiRect(x0, y0, x1 - x0, y1 - y0);
    }

    /// <summary>The pointer and what is under it, for the F10 row and test logs.</summary>
    public static string Describe(System.Numerics.Vector2 pixels)
    {
        if (Interface is not { } pi) return "no interface";
        string under = Link.Screens?.Invoke(pi)?.HitTest(pixels) is { } hit ? $"{hit.Screen}/{hit.Control.Name}" + (hit.Control.Caption.Length > 0 ? $" '{hit.Control.Caption}'" : "")
            : OverTarget ? "a target" : "the world";
        string text = Link.Screens?.Invoke(pi) is { Focus: { } f } host ? $", typing in {f.Screen}/{f.Widget} '{host.GetText(f.Screen, f.Widget)}'" : "";
        string scrolled = Link.Screens?.Invoke(pi)?.HitTest(pixels) is { } at && ScrollViewAt(at.Screen, pixels) is { } view && Link.Screens?.Invoke(pi) is { } screens
            ? FormattableString.Invariant($", in {view.Key} scrolled {screens.GetScroll(at.Screen, view.Key):0}/{view.Max:0}") : "";
        return FormattableString.Invariant($"pointer {pixels.X:0},{pixels.Y:0} over {under}{text}{scrolled}");
    }

    /// <summary>
    /// The innermost scroll view of <paramref name="screen"/> under <paramref name="p"/> that can scroll (its scroll key and end), as the game's
    /// wheel picks it (MyGuiScreenHost.WheelWidget: the last control under the point that scrolls; bars and combo boxes are not views), or null.
    /// </summary>
    internal static (string Key, float Max)? ScrollViewAt(string screen, System.Numerics.Vector2 p)
    {
        if (Interface is not { } pi || Link.Screens?.Invoke(pi)?.LastFrame.FirstOrDefault(f => f.Id == screen)?.Controls is not { } controls) return null;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        for (int i = controls.Count - 1; i >= 0; i--)
        {
            var c = controls[i];
            if (!c.Bounds.Contains(p.X, p.Y) || c.Clip is { } clip && !clip.Contains(p.X, p.Y)) continue;
            if (c.Properties.ContainsKey("BarKey") || c.Properties.ContainsKey("ComboCount")) continue;
            if (c.Properties.TryGetValue("ScrollKey", out string? key)
                && float.TryParse(c.Properties.GetValueOrDefault("ScrollMax"), System.Globalization.NumberStyles.Float, inv, out float max) && max > 0)
                return (key, max);
        }
        return null;
    }

    /// <summary>The game's menu (RT held) rows, top to bottom, in framebuffer pixels: the controls whose action is the menu's own.</summary>
    public static List<UiRect> ContextRows()
    {
        var rows = new List<UiRect>();
        if (Interface is not { } pi) return rows;
        IEnumerable<UiControl> controls = Link.UiFrame?.Invoke(pi) ?? [];
        foreach (var c in controls)
            if (c.Action == MenuRowAction && c.Bounds.Width > 1 && c.Bounds.Height > 1) rows.Add(c.Bounds);
        rows.Sort((a, b) => a.Y.CompareTo(b.Y));
        return rows;
    }

    /// <summary>The action the game gives its menu's rows (ContextMenuWindow).</summary>
    const string MenuRowAction = "meitou:context";

    // ------------------------------------------------------------------ the settings panel

    static object? settingsPanel;
    static double settingsDrawnAt = -1;

    /// <summary>How many times the settings panel has drawn itself (a step after a scroll waits for the next drawing, which lists the new rows).</summary>
    internal static int SettingsDraws { get; private set; }

    /// <summary>The settings panel drew itself this frame (the postfix on its Draw): its rows are the D-pad's targets while it is open.</summary>
    internal static void SettingsDrawn(object panel)
    {
        settingsPanel = panel;
        settingsDrawnAt = Frame.Now;
        SettingsDraws++;
    }

    /// <summary>
    /// The settings panel as the D-pad steps through it (framebuffer pixels): its rows (its own hit list: the buttons, sliders and choices fully
    /// inside its view, with a slider's track and knob), the part that scrolls, whether it can scroll up or down, and whether something is shown
    /// over it (a drop-down's list or a question: the game then lists only those rows, so the page list on the left is gone). Null when it is not
    /// open, was not drawn lately, or this game hides its hit list.
    /// </summary>
    internal sealed record SettingsPanelView(object Panel, List<PanelRow> Rows, List<object?> Sliders, Box View, bool CanScrollUp, bool CanScrollDown, bool Overlay);

    internal static SettingsPanelView? SettingsPanel()
    {
        if (settingsPanel is not { } panel || Frame.Now - settingsDrawnAt > 0.5 || Link.SettingsHits?.GetValue(panel) is not System.Collections.IEnumerable hits) return null;
        var rows = new List<PanelRow>();
        var sliders = new List<object?>();
        foreach (object? hit in hits)
        {
            if (hit is null || BoundsOf(hit) is not { } r || r.Width <= 1 || r.Height <= 1) continue;
            object? slider = Link.HitSlider?.Invoke(hit);
            UiRect? track = slider is null ? null : Link.HitTrack?.Invoke(hit);
            float fraction = slider is not null ? Link.SliderFraction(slider) : 0;
            var row = new PanelRow(new Box(r.X, r.Y, r.Width, r.Height), track is { } t && t.Width > 0 ? new Box(t.X, t.Y, t.Width, t.Height) : null, fraction);
            if (rows.Count > 0 && PanelStep.IsSliderValue(rows[^1], row)) continue;   // a slider's number box: one row with its bar
            rows.Add(row);
            sliders.Add(slider);
        }
        var v = Link.SettingsViewport?.Invoke(panel) ?? default;
        var view = new Box(v.X, v.Y, v.Width, v.Height);
        float target = Link.SettingsScrollTarget?.Invoke(panel) ?? 0, max = Link.SettingsMaxScroll?.Invoke(panel) ?? 0;
        bool overlay = rows.Count > 0 && !rows.Any(row => row.Box.Centre.X < view.X);
        return new SettingsPanelView(panel, rows, sliders, view, target > 0.5f, target < max - 0.5f, overlay);
    }

    static UiRect? BoundsOf(object hit) => Link.HitBounds is { } bounds ? bounds(hit) : null;

    /// <summary>
    /// The settings panel's rows as controls (the D-pad's targets and what the pointer is over); empty when it is not open or was not drawn lately.
    /// The panel is drawn outside the interface's frame, so the frame's controls are behind it.
    /// </summary>
    static List<(string Screen, UiControl Control)> SettingsRows() =>
        SettingsPanel() is { } panel
            ? [.. panel.Rows.Select(row => ("settings", new UiControl("settings-row", "Button", new UiRect(row.Box.X, row.Box.Y, row.Box.Width, row.Box.Height),
                "", "", "", true, new Dictionary<string, string>(), default)))]
            : [];

    // ------------------------------------------------------------------ inventory cells and grids

    /// <summary>The properties that mark a cell holding an item (inventory, bag, loot and limbs; trade stock; a machine's slots).</summary>
    static readonly string[] ItemKeys = ["InventoryItem", "TradeItem", "MachineItem"];

    /// <summary>The grids the D-pad steps through cell by cell (a person's main grid, a bag, a box, a trader's stock); other sections are slots.</summary>
    internal static readonly HashSet<string> CellGrids = ["main", "backpack_content"];

    internal static bool IsItemCell(UiControl c) => c.Pickable != false && ItemKeys.Any(c.Properties.ContainsKey);

    /// <summary>An inventory section (a grid, or an equipment or limb slot): its control carries the cell size; a closed slot is disabled.</summary>
    internal static bool IsSection(UiControl c) => c.Properties.ContainsKey("TileSize") && c.Properties.GetValueOrDefault("State") != "disabled";

    /// <summary>A section's cell size in pixels ("TileSize" = "w h").</summary>
    internal static Vector2? CellSize(UiControl c)
    {
        var parts = c.Properties.GetValueOrDefault("TileSize")?.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts is not { Length: >= 2 }) return null;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        return float.TryParse(parts[0], System.Globalization.NumberStyles.Float, inv, out float w) && float.TryParse(parts[1], System.Globalization.NumberStyles.Float, inv, out float h)
            && w > 1 && h > 1 ? new Vector2(w, h) : null;
    }

    /// <summary>The part of a control that shows (its bounds inside its clip: a scrolled bag's grid is taller than its view).</summary>
    internal static UiRect Shown(UiControl c)
    {
        if (c.Clip is not { } clip) return c.Bounds;
        float x0 = Math.Max(c.Bounds.X, clip.X), y0 = Math.Max(c.Bounds.Y, clip.Y);
        float x1 = Math.Min(c.Bounds.X + c.Bounds.Width, clip.X + clip.Width), y1 = Math.Min(c.Bounds.Y + c.Bounds.Height, clip.Y + clip.Height);
        return new UiRect(x0, y0, Math.Max(0, x1 - x0), Math.Max(0, y1 - y0));
    }

    /// <summary>
    /// The item cells and inventory sections of the open windows (the game's clickables leave them out: a cell is a TextBox with no action, a grid
    /// or slot is found by its name). A cell counts when it is the topmost control at its centre, a section when its window is the top one there.
    /// </summary>
    static IEnumerable<(string Screen, UiControl Control)> CellsAndSections(object pi)
    {
        if (Link.Screens?.Invoke(pi) is not { } host || Link.UiFrame?.Invoke(pi) is not { } controls) yield break;
        var owner = new Dictionary<UiControl, string>(ReferenceEqualityComparer.Instance);
        foreach (var screen in host.LastFrame)
            foreach (var c in screen.Controls) owner[c] = screen.Id;
        foreach (var c in controls)
        {
            bool cell = IsItemCell(c), section = !cell && IsSection(c);
            if (!cell && !section || !owner.TryGetValue(c, out string? id)) continue;
            var r = Shown(c);
            if (r.Width < 2 || r.Height < 2) continue;
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            if (cell ? MyGuiPresentation.HitTest(controls, cx, cy) is { } top && ReferenceEquals(top, c) : host.HitTest(new Vector2(cx, cy))?.Screen == id)
                yield return (id, c);
        }
    }

    /// <summary>
    /// The widgets a click can reach (the game's own list, UiClickables: the topmost control at its own centre), for the D-pad's jumps. With a modal
    /// window up, only that window's widgets.
    /// </summary>
    public static List<(string Screen, UiControl Control)> Clickables()
    {
        var list = new List<(string, UiControl)>();
        if (Interface is not { } pi) return list;
        if (Link.UiClickables is { } own) list.AddRange(own(pi));
        // The settings panel open: its own rows only (the frame's controls are behind it).
        if (Link.SettingsOpen?.Invoke(pi) == true && SettingsRows() is { Count: > 0 } settings) return settings;
        // Item cells and the inventory's grids and slots, which the game's own list leaves out.
        try { list.AddRange(CellsAndSections(pi)); }
        catch (Exception e) when (e is not OutOfMemoryException) { Health.Error("finding the item cells", e); }
        // The game's menu open (RT held): its rows only, so the D-pad steps through the orders and never leaves the menu.
        if (Link.ContextMenuOpen?.Invoke(pi) == true && list.Where(x => x.Item2.Action == MenuRowAction).ToList() is { Count: > 0 } menuRows) return menuRows;
        if (Link.ModalOpen?.Invoke(pi) == true && Link.Screens?.Invoke(pi) is { } host
            && host.OpenScreens.LastOrDefault(id => host.IsModal(id)) is { } modal)
            list.RemoveAll(x => x.Item1 != modal);
        return list;
    }
}
