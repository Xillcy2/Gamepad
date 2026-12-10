namespace Gamepad.Core;

/// <summary>
/// The D-pad's prompts on the strip, merged so they take little room: left and right as one prompt (both pictures), up and down as one, and the
/// whole D-pad as one picture when all four do the same thing. "Tilt up" and "Tilt down" read "Tilt up/down"; "Raise" and "Lower" read
/// "Raise/Lower". A merged prompt's control is the pressed controls together (flags), which the overlay draws as their pictures.
/// </summary>
public static class PromptPairs
{
    public const PadButton Horizontal = PadButton.DLeft | PadButton.DRight, Vertical = PadButton.DUp | PadButton.DDown,
        Whole = Horizontal | Vertical;

    public static bool IsDPad(PadButton control) => control is PadButton.DLeft or PadButton.DRight or PadButton.DUp or PadButton.DDown;

    /// <summary>The D-pad's labels (by control) merged into the prompts the strip shows, left/right first, then up/down.</summary>
    public static List<(PadButton Control, string Label)> Merge(IReadOnlyDictionary<PadButton, string> labels)
    {
        var merged = new List<(PadButton, string)>();
        string? Of(PadButton c) => labels.TryGetValue(c, out string? l) && l.Length > 0 ? l : null;
        string? left = Of(PadButton.DLeft), right = Of(PadButton.DRight), up = Of(PadButton.DUp), down = Of(PadButton.DDown);
        if (left is not null && left == right && left == up && left == down)
        {
            merged.Add((Whole, left));
            return merged;
        }
        Pair(merged, PadButton.DLeft, left, PadButton.DRight, right);
        Pair(merged, PadButton.DUp, up, PadButton.DDown, down);
        return merged;
    }

    static void Pair(List<(PadButton, string)> into, PadButton a, string? first, PadButton b, string? second)
    {
        if (first is not null && second is not null) into.Add((a | b, Join(first, second)));
        else if (first is not null) into.Add((a, first));
        else if (second is not null) into.Add((b, second));
    }

    /// <summary>Two labels as one: the same word once, a shared first word once ("Tilt up/down"), else both ("Raise/Lower").</summary>
    public static string Join(string first, string second)
    {
        if (first == second) return first;
        string[] a = first.Split(' ', 2), b = second.Split(' ', 2);
        if (a.Length == 2 && b.Length == 2 && a[0] == b[0]) return $"{a[0]} {a[1]}/{b[1]}";
        return $"{first}/{second}";
    }

    /// <summary>The single controls of a prompt's control, in the order their pictures are drawn (left, right, up, down; one for a single control).</summary>
    public static PadButton[] Pictures(PadButton control) =>
        control == PadButton.None ? []
        : control == Whole ? [Whole]
        : control == Horizontal ? [PadButton.DLeft, PadButton.DRight]
        : control == Vertical ? [PadButton.DUp, PadButton.DDown]
        : [control];
}
