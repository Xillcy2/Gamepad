using System.Text.Json;
using System.Text.Json.Nodes;

namespace Gamepad.Core;

/// <summary>
/// What the pad is driving, decided each frame from the screen (Core/Modes.cs): the world, a window or menu under the pointer, build mode, or a text
/// box with the on-screen keyboard.
/// </summary>
public enum PadMode { World, Window, Build, Typing }

/// <summary>
/// What one control does in one layer: <see cref="Tap"/> on a press (or a quick press, when there is a <see cref="Hold"/>) and <see cref="Hold"/>
/// once it has been held for the hold time.
/// </summary>
public readonly record struct Slot(string Tap, string Hold = Actions.None)
{
    public static Slot Empty { get; } = new(Actions.None);
    public bool IsEmpty => Tap == Actions.None && Hold == Actions.None;
}

/// <summary>
/// The layers laid over a mode's own: two a button holds (the stances, the camera) and the ones the screen gives: something with options under
/// the pointer, a window with tabs under it, the build window under it (build mode on), the HUD under it, a save list open, the settings open.
/// </summary>
[Flags]
public enum Overlays { None = 0, Camera = 1, Stances = 2, Context = 4, Tabs = 8, BuildWindow = 16, Hud = 32, Saves = 64, Settings = 128, Map = 256 }

/// <summary>
/// The whole control scheme: one table per layer, a mode's own layer plus the layers over it (<see cref="Overlays"/>).
/// <see cref="Default"/> is docs/design-2.0.md's table; a layout file and the settings page change it.
/// </summary>
public sealed class Layout
{
    public const int FileVersion = 2;

    /// <summary>Layers by name: see <see cref="LayerNames"/>.</summary>
    public Dictionary<string, Dictionary<PadButton, Slot>> Layers { get; } = new(StringComparer.OrdinalIgnoreCase);

    public static readonly string[] LayerNames =
    [
        "world", "world.camera", "world.stances", "world.context", "world.hud",
        "window", "window.tabs", "window.map", "window.build", "window.saves", "window.settings",
        "build", "build.camera", "typing",
    ];

    /// <summary>A mode's own layer.</summary>
    public static string LayerName(PadMode mode) => mode switch
    {
        PadMode.World => "world",
        PadMode.Build => "build",
        PadMode.Window => "window",
        _ => "typing",
    };

    /// <summary>The layers a control is looked up in, first to last: held layers (stances before camera), then the screen's, then the mode's own.</summary>
    public static IEnumerable<string> LayersOf(PadMode mode, Overlays overlay)
    {
        switch (mode)
        {
            case PadMode.World:
                if (overlay.HasFlag(Overlays.Stances)) yield return "world.stances";
                if (overlay.HasFlag(Overlays.Camera)) yield return "world.camera";
                if (overlay.HasFlag(Overlays.Context)) yield return "world.context";
                if (overlay.HasFlag(Overlays.Hud)) yield return "world.hud";
                break;
            case PadMode.Build:
                if (overlay.HasFlag(Overlays.Camera)) yield return "build.camera";
                break;
            case PadMode.Window:
                if (overlay.HasFlag(Overlays.Settings)) yield return "window.settings";
                if (overlay.HasFlag(Overlays.Saves)) yield return "window.saves";
                if (overlay.HasFlag(Overlays.BuildWindow)) yield return "window.build";
                if (overlay.HasFlag(Overlays.Map)) yield return "window.map";
                if (overlay.HasFlag(Overlays.Tabs)) yield return "window.tabs";
                break;
        }
        yield return LayerName(mode);
    }

    /// <summary>The slot for a control: the first layer over the mode that has an entry for it, else the mode's own.</summary>
    public Slot Lookup(PadMode mode, Overlays overlay, PadButton control)
    {
        foreach (string name in LayersOf(mode, overlay))
        {
            if (!Layers.TryGetValue(name, out var layer) || !layer.TryGetValue(control, out var slot)) continue;
            // A stance slot set to nothing stops there: with the stances held, that button does nothing (never its world action).
            if (!slot.IsEmpty || name == "world.stances") return slot;
        }
        return Slot.Empty;
    }

    /// <summary>The slot with only the camera button perhaps held (no screen layers).</summary>
    public Slot Lookup(PadMode mode, bool camera, PadButton control) => Lookup(mode, camera ? Overlays.Camera : Overlays.None, control);

    /// <summary>A layer's own entry for a control (no fallback), or empty.</summary>
    public Slot Own(string layer, PadButton control) => Layers.TryGetValue(layer, out var t) && t.TryGetValue(control, out var s) ? s : Slot.Empty;

    public void Set(string layer, PadButton control, Slot slot)
    {
        if (!Layers.TryGetValue(layer, out var table)) Layers[layer] = table = [];
        table[control] = slot;
    }

    public Layout Clone()
    {
        var copy = new Layout();
        foreach (var (name, table) in Layers) copy.Layers[name] = new(table);
        return copy;
    }

    /// <summary>The control scheme (Xbox names; a PlayStation pad uses the same places). docs/design-2.0.md has the table.</summary>
    public static Layout Default()
    {
        var l = new Layout();
        void S(string layer, PadButton c, string tap, string hold = Actions.None) => l.Set(layer, c, new Slot(tap, hold));

        S("world", PadButton.A, Actions.Click);
        S("world", PadButton.RT, Actions.Command);
        S("world", PadButton.B, Actions.Close);
        S("world", PadButton.X, Actions.Pause, Actions.SpeedNext);
        S("world", PadButton.Y, Actions.Inventory, Actions.Stats);
        S("world", PadButton.LT, Actions.StancesLayer);
        S("world", PadButton.RB, Actions.Shift);
        S("world", PadButton.LB, Actions.CameraLayer);
        S("world", PadButton.DLeft, Actions.CharPrev);
        S("world", PadButton.DRight, Actions.CharNext);
        S("world", PadButton.DUp, Actions.SquadAll, Actions.SquadNext);
        S("world", PadButton.DDown, Actions.Stop);
        S("world", PadButton.LS, Actions.Highlight);
        S("world", PadButton.RS, Actions.CharFollow);
        S("world", PadButton.View, Actions.Map, Actions.Build);
        S("world", PadButton.Touchpad, Actions.Map, Actions.Build);
        S("world", PadButton.Menu, Actions.Menu);

        S("world.camera", PadButton.DUp, Actions.TiltUp);
        S("world.camera", PadButton.DDown, Actions.TiltDown);
        // The floors of a building (the game's floor keys, PageUp / PageDown): which floor the view shows outside build mode.
        S("world.camera", PadButton.DLeft, Actions.FloorDown);
        S("world.camera", PadButton.DRight, Actions.FloorUp);

        // LT held: the stances, eight in fixed places (the strip lists them and lights the ones that are on).
        foreach (var (control, stance) in DefaultStances) S("world.stances", control, stance);

        // Something with options under the pointer: Y gives the best extra one (a hold is still the stats).
        S("world.context", PadButton.Y, Actions.Context, Actions.Stats);

        // The pointer over the HUD (portraits, orders, the jobs list, a building's panel): the D-pad jumps between its buttons and the right
        // stick scrolls the list under the pointer, as in a window; every other control stays the world's.
        S("world.hud", PadButton.DUp, Actions.SnapUp);
        S("world.hud", PadButton.DDown, Actions.SnapDown);
        S("world.hud", PadButton.DLeft, Actions.SnapLeft);
        S("world.hud", PadButton.DRight, Actions.SnapRight);

        S("window", PadButton.A, Actions.Click);
        S("window", PadButton.RT, Actions.Command);
        S("window", PadButton.B, Actions.Close);
        S("window", PadButton.X, Actions.Pause, Actions.SpeedNext);
        S("window", PadButton.Y, Actions.Inventory);
        S("window", PadButton.RB, Actions.Shift);
        S("window", PadButton.DUp, Actions.SnapUp);
        S("window", PadButton.DDown, Actions.SnapDown);
        S("window", PadButton.DLeft, Actions.SnapLeft);
        S("window", PadButton.DRight, Actions.SnapRight);
        S("window", PadButton.LS, Actions.OpenKeyboard);
        S("window", PadButton.Menu, Actions.Menu);

        // A window with tabs under the pointer (the map window): the bumpers flip its tabs; RB held is still Shift (the Squads tab swaps people
        // with Shift held).
        S("window.tabs", PadButton.LB, Actions.TabPrev);
        S("window.tabs", PadButton.RB, Actions.TabNext, Actions.Shift);

        // The build window under the pointer in build mode: B undoes (Esc there would close the window and throw the plan away), X confirms,
        // Y jumps back to the world.
        S("window.build", PadButton.B, Actions.BuildUndo, Actions.BuildCancel);
        S("window.build", PadButton.X, Actions.BuildConfirm);
        S("window.build", PadButton.Y, Actions.BuildJump);

        // The pointer over the map itself: the right stick pans it, and with LT held zooms it (the mouse wheel).
        S("window.map", PadButton.LT, Actions.MapZoomLayer);

        // The settings open: the bumpers scroll a page (the panel's own PageUp / PageDown keys); the D-pad jumps between its rows.
        S("window.settings", PadButton.LB, Actions.PageUp);
        S("window.settings", PadButton.RB, Actions.PageDown);

        // The save or load window: Y deletes the selected save (the game asks first).
        S("window.saves", PadButton.Y, Actions.DeleteSave);

        S("build", PadButton.A, Actions.Click);
        S("build", PadButton.RT, Actions.Command);
        S("build", PadButton.B, Actions.BuildUndo, Actions.BuildCancel);
        S("build", PadButton.X, Actions.BuildConfirm);
        S("build", PadButton.Y, Actions.BuildJump);
        S("build", PadButton.RB, Actions.Shift);
        S("build", PadButton.LB, Actions.CameraLayer);
        S("build", PadButton.DLeft, Actions.BuildRotateLeft);
        S("build", PadButton.DRight, Actions.BuildRotateRight);
        S("build", PadButton.DUp, Actions.BuildRaise);
        S("build", PadButton.DDown, Actions.BuildLower);
        S("build", PadButton.View, Actions.Map, Actions.BuildExit);
        S("build", PadButton.Menu, Actions.Menu);

        S("build.camera", PadButton.DUp, Actions.TiltUp);
        S("build.camera", PadButton.DDown, Actions.TiltDown);
        S("build.camera", PadButton.DLeft, Actions.BuildTiltDown);
        S("build.camera", PadButton.DRight, Actions.BuildTiltUp);

        S("typing", PadButton.A, Actions.KeyPress);
        S("typing", PadButton.B, Actions.KeyBack);
        S("typing", PadButton.X, Actions.KeySpace);
        S("typing", PadButton.Y, Actions.KeyShift);
        S("typing", PadButton.LB, Actions.KeyCaretLeft);
        S("typing", PadButton.RB, Actions.KeyCaretRight);
        S("typing", PadButton.LT, Actions.KeySymbols);
        S("typing", PadButton.RT, Actions.KeyEnter);
        S("typing", PadButton.Menu, Actions.KeyEnter);
        S("typing", PadButton.View, Actions.KeyDone);
        S("typing", PadButton.DUp, Actions.KeyUp);
        S("typing", PadButton.DDown, Actions.KeyDown);
        S("typing", PadButton.DLeft, Actions.KeyLeft);
        S("typing", PadButton.DRight, Actions.KeyRight);
        return l;
    }

    /// <summary>The stances layer's controls, in the order the strip lists them.</summary>
    public static readonly PadButton[] StanceControls =
        [PadButton.A, PadButton.B, PadButton.X, PadButton.Y, PadButton.DUp, PadButton.DDown, PadButton.DLeft, PadButton.DRight];

    /// <summary>The default stances: the fighting stances on the face buttons, moving and helping on the D-pad.</summary>
    public static readonly (PadButton Control, string Action)[] DefaultStances =
    [
        (PadButton.A, Actions.OrderBlock), (PadButton.B, Actions.OrderPassive), (PadButton.X, Actions.OrderHold), (PadButton.Y, Actions.OrderRanged),
        (PadButton.DUp, Actions.OrderSneak), (PadButton.DDown, Actions.OrderJobs), (PadButton.DLeft, Actions.OrderMedic), (PadButton.DRight, Actions.OrderRescue),
    ];

    // ------------------------------------------------------------------ the layout file

    static readonly JsonDocumentOptions Reading = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>
    /// Applies a layout file over this layout: <c>{ "world": { "Y": "inventory", "Y.hold": "stats" }, "world.stances": { "A": "order.sneak" } }</c>.
    /// Layers and controls may use either pad's names; an unknown layer, control or action, or an action that does not belong in that layer, is
    /// skipped and described in <paramref name="problems"/> (so an older file's retired actions, such as version 1's wheels, are skipped and named
    /// while the rest applies). Returns false when the text is not JSON at all (the layout is then unchanged).
    /// </summary>
    public bool Apply(string json, List<string> problems)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(json, documentOptions: Reading); }
        catch (JsonException e) { problems.Add($"not readable: {e.Message}"); return false; }
        if (root is not JsonObject obj) { problems.Add("not a JSON object"); return false; }
        foreach (var (key, value) in obj)
        {
            if (key.Equals("version", StringComparison.OrdinalIgnoreCase) || key.StartsWith('#') || key.StartsWith("//")) continue;
            string? layer = LayerNames.FirstOrDefault(n => n.Equals(key, StringComparison.OrdinalIgnoreCase));
            if (layer is null) { problems.Add($"unknown layer '{key}' (layers: {string.Join(", ", LayerNames)})"); continue; }
            if (value is not JsonObject entries) { problems.Add($"{layer}: not an object"); continue; }
            foreach (var (name, actionNode) in entries)
            {
                bool hold = name.EndsWith(".hold", StringComparison.OrdinalIgnoreCase);
                string controlName = hold ? name[..^5] : name;
                if (Controls.Parse(controlName) is not { } control) { problems.Add($"{layer}: unknown control '{controlName}'"); continue; }
                string? id = actionNode is JsonValue v && v.TryGetValue(out string? s) ? s : null;
                if (id is null || !Actions.Exists(id)) { problems.Add($"{layer}.{name}: unknown action '{id}'"); continue; }
                var info = Actions.Info(id);
                if (!Fits(info, layer)) { problems.Add($"{layer}.{name}: '{info.Id}' does not belong in {layer}"); continue; }
                var old = Own(layer, control);
                Set(layer, control, hold ? old with { Hold = info.Id } : old with { Tap = info.Id });
            }
        }
        return true;
    }

    /// <summary>
    /// Whether an action can be bound in a layer (the typing keys only on the keyboard, the build keys only in build mode ...). The HUD layer takes
    /// the world's actions and the window's jumps.
    /// </summary>
    public static bool Fits(ActionInfo info, string layer)
    {
        if (info.Id == Actions.None) return true;
        if (layer.Equals("world.hud", StringComparison.OrdinalIgnoreCase) && info.Modes.HasFlag(ActionModes.Window) && info.Kind == ActionKind.Repeat) return true;
        var mode = layer.StartsWith("world", StringComparison.OrdinalIgnoreCase) ? ActionModes.World
            : layer.StartsWith("build", StringComparison.OrdinalIgnoreCase) ? ActionModes.Build
            : layer.StartsWith("window", StringComparison.OrdinalIgnoreCase) ? ActionModes.Window : ActionModes.Typing;
        return info.Modes.HasFlag(mode);
    }

    /// <summary>The layout as a layout file (every layer, every control), for the example file and the check tool.</summary>
    public string ToJson()
    {
        var root = new JsonObject { ["version"] = FileVersion };
        foreach (string name in LayerNames)
        {
            var table = new JsonObject();
            if (Layers.TryGetValue(name, out var layer))
                foreach (var c in Controls.All)
                    if (layer.TryGetValue(c, out var slot) && !slot.IsEmpty)
                    {
                        if (slot.Tap != Actions.None) table[Controls.FileName(c)!] = slot.Tap;
                        if (slot.Hold != Actions.None) table[Controls.FileName(c) + ".hold"] = slot.Hold;
                    }
            root[name] = table;
        }
        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>The checks a layout must pass to be playable: a way to click, to order and to close in the world and in windows.</summary>
    public List<string> Problems()
    {
        var found = new List<string>();
        foreach (var (layer, needed) in new[] { ("world", Actions.Click), ("world", Actions.Command), ("window", Actions.Click), ("window", Actions.Close) })
            if (!Layers.TryGetValue(layer, out var t) || !t.Values.Any(s => s.Tap == needed || s.Hold == needed))
                found.Add($"{layer} has no control for '{needed}'");
        return found;
    }
}
