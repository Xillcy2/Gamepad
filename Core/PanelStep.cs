using System.Numerics;

namespace Gamepad.Core;

/// <summary>
/// One row of a panel the D-pad steps through (the settings): the box a click acts on, and for a slider the track it sits on and where its knob
/// is (0..1). All in the same unit as the pointer.
/// </summary>
public readonly record struct PanelRow(Box Box, Box? Track = null, float Fraction = 0)
{
    public bool IsSlider => Track is not null;
}

public enum PanelMoveKind { None, Jump, Scroll, Nudge }

/// <summary>
/// What one D-pad press does in the panel: jump to <see cref="Row"/> (the pointer lands on <see cref="Point"/>), scroll the panel by
/// <see cref="Notches"/> wheel notches (+1 up, -1 down: the wheel's sign) and then step on, or move the slider <see cref="Row"/> by one key step
/// (<see cref="Sign"/> -1 left, +1 right).
/// </summary>
public readonly record struct PanelMove(PanelMoveKind Kind, int Row = -1, Vector2 Point = default, float Notches = 0, int Sign = 0);

/// <summary>
/// The D-pad in a panel that lists only the rows fully inside its view and scrolls the rest (the game's settings). Up and down go row by row inside
/// the view; at its edge, while the panel goes on that way, the panel scrolls (and the caller steps on once it is drawn again) instead of jumping
/// out of the view to the buttons under it (Save, Restore defaults). Left and right on a slider move the slider one step, as the panel's own arrow
/// keys do. A jump onto a slider lands on its knob, so A there grabs the knob and does not set the slider to where the pointer is. While
/// something is shown over the panel (a drop-down's list, a question) the D-pad only jumps between its rows, and past the end the wheel scrolls
/// the list (one option a notch).
/// </summary>
public static class PanelStep
{
    /// <summary>The move for one press.</summary>
    /// <param name="pointer">Where the pointer is.</param>
    /// <param name="direction">The D-pad direction pressed.</param>
    /// <param name="rows">The panel's rows as it drew them last.</param>
    /// <param name="view">The part of the panel that scrolls.</param>
    /// <param name="canScrollUp">The panel is scrolled down (there is more above the view).</param>
    /// <param name="canScrollDown">There is more below the view.</param>
    /// <param name="overlay">Something is shown over the panel (a drop-down's list, a question) and its rows are the only ones.</param>
    /// <param name="stayInView">The step after a scroll: only a row inside the view or another scroll, never a jump out of it.</param>
    public static PanelMove Decide(Vector2 pointer, PadButton direction, IReadOnlyList<PanelRow> rows, Box view, bool canScrollUp, bool canScrollDown,
        bool overlay = false, bool stayInView = false)
    {
        if (rows.Count == 0) return default;
        bool vertical = direction is PadButton.DUp or PadButton.DDown, down = direction == PadButton.DDown;
        var unit = Snap.Unit(direction);

        if (!vertical && !overlay && SliderUnder(pointer, rows) is int slider and >= 0)
            return new PanelMove(PanelMoveKind.Nudge, slider, Sign: direction == PadButton.DLeft ? -1 : 1);

        if (vertical && !overlay && view.Contains(pointer))
        {
            var inside = Enumerable.Range(0, rows.Count).Where(i => view.Contains(rows[i].Box.Centre)).ToList();
            int near = NextRow(pointer, down, [.. inside.Select(i => rows[i].Box)]);
            if (near >= 0) return Jump(rows, inside[near]);
            if (down ? canScrollDown : canScrollUp) return new PanelMove(PanelMoveKind.Scroll, Notches: down ? -1 : 1);
        }
        if (stayInView) return default;

        if (vertical)
        {
            int next = NextRow(pointer, down, [.. rows.Select(r => r.Box)]);
            if (next >= 0) return Jump(rows, next);
        }
        else
        {
            // Left and right keep to the row's height band (at most 45 degrees off): a row with nothing beside it does not jump to Close.
            var level = Enumerable.Range(0, rows.Count).Where(i => Level(pointer, rows[i].Box.Centre)).ToList();
            int any = Snap.Choose(pointer, unit, [.. level.Select(i => rows[i].Box)]);
            if (any >= 0) return Jump(rows, level[any]);
        }
        if (overlay && vertical) return new PanelMove(PanelMoveKind.Scroll, Notches: down ? -1 : 1);
        return default;
    }

    /// <summary>Where the pointer lands on a row: a slider's knob (at its row's middle height), else the row's centre.</summary>
    public static Vector2 LandingPoint(in PanelRow row) => row.Track is { } track
        ? new Vector2(track.X + Math.Clamp(row.Fraction, 0, 1) * track.Width, row.Box.Centre.Y)
        : row.Box.Centre;

    /// <summary>The row under the pointer (the last one drawn wins, as the panel's own click does), or -1.</summary>
    public static int Under(Vector2 pointer, IReadOnlyList<PanelRow> rows)
    {
        for (int i = rows.Count - 1; i >= 0; i--)
            if (rows[i].Box.Contains(pointer)) return i;
        return -1;
    }

    /// <summary>A slider whose box holds the pointer (any of them: its own number box, drawn after it, may overlap its top edge), or -1.</summary>
    public static int SliderUnder(Vector2 pointer, IReadOnlyList<PanelRow> rows)
    {
        for (int i = rows.Count - 1; i >= 0; i--)
            if (rows[i].IsSlider && rows[i].Box.Contains(pointer)) return i;
        return -1;
    }

    /// <summary>
    /// Whether <paramref name="row"/> is the number box of the slider just before it in the panel's list (the game adds a slider's bar, then the
    /// box showing its value, which sits above the bar on the same line): the D-pad treats the two as one row, landing on the bar's knob. The
    /// box stays reachable with the pointer stick (A on it types a number).
    /// </summary>
    public static bool IsSliderValue(in PanelRow previous, in PanelRow row) =>
        previous.IsSlider && !row.IsSlider
        && row.Box.Y < previous.Box.Y + previous.Box.Height && row.Box.Y + row.Box.Height > previous.Box.Y - previous.Box.Height;

    static bool Level(Vector2 from, Vector2 to) => MathF.Abs(to.Y - from.Y) <= MathF.Abs(to.X - from.X);

    /// <summary>
    /// Up or down: the next row, measured to each box's near edge and to its sides rather than its centre. A panel's rows are wide boxes (a slider,
    /// a drop-down) next to narrow ones (an Off / On pair), so by their centres the narrow box in the row after could look nearer than the wide row
    /// in between, and a step skipped a row (a Display page: VSync's Off, then Frame generation's, past Frame limit). A box counts once
    /// its near edge is past the pointer; sideways it counts the distance to the box's span (0 when the pointer is above or below it), weighted as
    /// the jump's own rule does (<see cref="Snap.SideWeight"/>), with the same limit on how far to the side it may be. -1 when there is none.
    /// </summary>
    public static int NextRow(Vector2 pointer, bool down, IReadOnlyList<Box> boxes)
    {
        int best = -1;
        float bestScore = float.MaxValue;
        for (int i = 0; i < boxes.Count; i++)
        {
            var b = boxes[i];
            if (b.Width <= 0 || b.Height <= 0 || b.Contains(pointer)) continue;
            float along = down ? b.Y - pointer.Y : pointer.Y - (b.Y + b.Height);
            if (along <= 0.5f) continue;
            float side = Math.Max(0, Math.Max(b.X - pointer.X, pointer.X - (b.X + b.Width)));
            if (side > along * 4 + 40) continue;
            float score = along + side * Snap.SideWeight;
            if (score < bestScore) (best, bestScore) = (i, score);
        }
        return best;
    }

    static PanelMove Jump(IReadOnlyList<PanelRow> rows, int i) => new(PanelMoveKind.Jump, i, LandingPoint(rows[i]));
}
