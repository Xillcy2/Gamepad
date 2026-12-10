namespace Gamepad.Core;

/// <summary>A key of the on-screen keyboard: a character, or one of the special keys of its bottom row.</summary>
public enum SpecialKey { None, Shift, Symbols, Space, Back, Enter, Done }

public readonly record struct KeyCap(string Text, char Char, SpecialKey Special = SpecialKey.None);

/// <summary>
/// The on-screen keyboard (for a save name, a character or squad name): four rows of characters and a row of special keys, a highlighted key the
/// D-pad or stick moves, Shift for one capital, and a page of symbols. Only ASCII: the game's fonts cover nothing else.
/// </summary>
public sealed class ScreenKeyboard
{
    static readonly string[] Lower = ["1234567890", "qwertyuiop", "asdfghjkl'", "zxcvbnm,.-"];
    static readonly string[] Upper = ["1234567890", "QWERTYUIOP", "ASDFGHJKL\"", "ZXCVBNM;:_"];
    static readonly string[] Signs = ["!@#$%^&*()", "+=/\\|~`<>?", "[]{}'\";:,.", "-_ 0123456"];

    static readonly KeyCap[] Bottom =
    [
        new("Shift", '\0', SpecialKey.Shift), new("?123", '\0', SpecialKey.Symbols), new("Space", ' ', SpecialKey.Space),
        new("Delete", '\0', SpecialKey.Back), new("Enter", '\0', SpecialKey.Enter), new("Done", '\0', SpecialKey.Done),
    ];

    public int Row { get; private set; } = 1;
    public int Column { get; private set; }
    public bool Shift { get; private set; }
    public bool Symbols { get; private set; }

    public int RowCount => 5;

    public IReadOnlyList<KeyCap> KeysOf(int row)
    {
        if (row == 4) return Bottom;
        string chars = (Symbols ? Signs : Shift ? Upper : Lower)[row];
        return [.. chars.Select(c => new KeyCap(c == ' ' ? "Space" : c.ToString(), c, c == ' ' ? SpecialKey.Space : SpecialKey.None))];
    }

    public KeyCap Current => KeysOf(Row)[Math.Min(Column, KeysOf(Row).Count - 1)];

    /// <summary>Moves the highlight: left and right wrap within the row, up and down keep the place across rows of different lengths.</summary>
    public void Move(int dx, int dy)
    {
        if (dy != 0)
        {
            int oldCount = KeysOf(Row).Count;
            float place = (Column + 0.5f) / oldCount;
            Row = ((Row + dy) % RowCount + RowCount) % RowCount;
            Column = Math.Clamp((int)(place * KeysOf(Row).Count), 0, KeysOf(Row).Count - 1);
        }
        if (dx != 0)
        {
            int count = KeysOf(Row).Count;
            Column = ((Column + dx) % count + count) % count;
        }
    }

    public void Select(int row, int column)
    {
        Row = Math.Clamp(row, 0, RowCount - 1);
        Column = Math.Clamp(column, 0, KeysOf(Row).Count - 1);
    }

    public void ToggleShift() => Shift = !Shift;
    public void ToggleSymbols() => Symbols = !Symbols;

    /// <summary>Presses the highlighted key: the character to type (null for a special key), and what special key it was.</summary>
    public (char? Typed, SpecialKey Special) Press() => Press(Current);

    public (char? Typed, SpecialKey Special) Press(KeyCap key)
    {
        switch (key.Special)
        {
            case SpecialKey.Shift: ToggleShift(); return (null, key.Special);
            case SpecialKey.Symbols: ToggleSymbols(); return (null, key.Special);
            case SpecialKey.Space: return (' ', key.Special);
            case SpecialKey.None:
                char c = key.Char;
                if (Shift && !Symbols) Shift = false;   // one capital, as a phone keyboard
                return (c, SpecialKey.None);
            default: return (null, key.Special);
        }
    }

    public void Reset()
    {
        Row = 1;
        Column = 0;
        Shift = Symbols = false;
    }
}

/// <summary>The keyboard as the overlay draws it: the rows' key captions, the highlighted key, and the state of Shift and the symbols page.</summary>
public sealed record KeyboardView(IReadOnlyList<IReadOnlyList<KeyCap>> Rows, int Row, int Column, bool Shift, bool Symbols);
