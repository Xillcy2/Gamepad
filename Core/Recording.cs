using System.Globalization;
using System.Numerics;
using System.Text;

namespace Gamepad.Core;

/// <summary>
/// A recorded pad: one line per change, <c>t=1.250 b=A+RB l=0.50,-0.20 r=0,0 lt=0 rt=0.9</c> (seconds from the start, buttons by name, sticks
/// with y down, triggers 0..1). Lines starting with <c>#</c> are comments; lines starting with <c>!</c> are steps for test runs (<c>! key F8</c>,
/// <c>! log text</c>), played when their time comes; <c>@ name value</c> lines set options (<c>@ kind playstation</c>, <c>@ name Wireless Controller</c>,
/// <c>@ ignore-focus</c>). A test run plays a file instead of a real pad, so it can be repeated exactly.
/// </summary>
public sealed class Recording
{
    public const string Header = "# Gamepad recording 1";

    public sealed record Line(double Time, PadFrame Frame);
    public sealed record Step(double Time, string Command, string Argument);

    public List<Line> Lines { get; } = [];
    public List<Step> Steps { get; } = [];
    public Dictionary<string, string> Options { get; } = new(StringComparer.OrdinalIgnoreCase);

    public PadKind Kind => Options.TryGetValue("kind", out var k) && k.StartsWith("p", StringComparison.OrdinalIgnoreCase) ? PadKind.PlayStation : PadKind.Xbox;
    public string Name => Options.TryGetValue("name", out var n) ? n : Kind == PadKind.PlayStation ? "Recorded PlayStation pad" : "Recorded pad";
    public double Length => Math.Max(Lines.Count > 0 ? Lines[^1].Time : 0, Steps.Count > 0 ? Steps[^1].Time : 0);

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static Recording Parse(string text, List<string>? problems = null)
    {
        var r = new Recording();
        int number = 0;
        foreach (string raw in text.Split('\n'))
        {
            number++;
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            try
            {
                if (line.StartsWith('@'))
                {
                    var parts = line[1..].Trim().Split(' ', 2, StringSplitOptions.TrimEntries);
                    r.Options[parts[0]] = parts.Length > 1 ? parts[1] : "true";
                    continue;
                }
                if (line.StartsWith('!'))
                {
                    // ! [t=1.5] command argument
                    string rest = line[1..].Trim();
                    double at = r.Lines.Count > 0 ? r.Lines[^1].Time : 0;
                    if (rest.StartsWith("t=", StringComparison.Ordinal))
                    {
                        int space = rest.IndexOf(' ');
                        at = double.Parse(space < 0 ? rest[2..] : rest[2..space], Inv);
                        rest = space < 0 ? "" : rest[(space + 1)..].Trim();
                    }
                    var cmd = rest.Split(' ', 2, StringSplitOptions.TrimEntries);
                    r.Steps.Add(new(at, cmd[0].ToLowerInvariant(), cmd.Length > 1 ? cmd[1] : ""));
                    continue;
                }
                r.Lines.Add(new(ReadTime(line), ReadFrame(line, r)));
            }
            catch (Exception e) when (e is FormatException or OverflowException or IndexOutOfRangeException or ArgumentException)
            {
                problems?.Add($"line {number}: {e.Message}");
            }
        }
        r.Lines.Sort((a, b) => a.Time.CompareTo(b.Time));
        r.Steps.Sort((a, b) => a.Time.CompareTo(b.Time));
        // The kind and name lines may come after the first frames: give every frame the file's.
        for (int i = 0; i < r.Lines.Count; i++) r.Lines[i] = r.Lines[i] with { Frame = r.Lines[i].Frame with { Kind = r.Kind, Name = r.Name } };
        return r;
    }

    static double ReadTime(string line)
    {
        foreach (string token in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            if (token.StartsWith("t=", StringComparison.Ordinal)) return double.Parse(token[2..], Inv);
        throw new FormatException("no t= time");
    }

    static PadFrame ReadFrame(string line, Recording r)
    {
        PadButton buttons = PadButton.None;
        Vector2 left = default, right = default;
        float lt = 0, rt = 0;
        foreach (string token in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = token.IndexOf('=');
            if (eq < 0) continue;
            string key = token[..eq], value = token[(eq + 1)..];
            switch (key)
            {
                case "b":
                    if (value is "0" or "") break;
                    foreach (string name in value.Split('+'))
                        buttons |= Controls.Parse(name) is { } b and not (PadButton.LT or PadButton.RT) ? b
                            : name.Equals("guide", StringComparison.OrdinalIgnoreCase) ? PadButton.Guide
                            : throw new FormatException($"unknown button '{name}'");
                    break;
                case "l": left = Pair(value); break;
                case "r": right = Pair(value); break;
                case "lt": lt = float.Parse(value, Inv); break;
                case "rt": rt = float.Parse(value, Inv); break;
                case "t": break;
                default: throw new FormatException($"unknown field '{key}'");
            }
        }
        return new PadFrame(true, r.Kind, r.Name, buttons, left, right, lt, rt);
    }

    static Vector2 Pair(string v)
    {
        var parts = v.Split(',');
        if (parts.Length != 2) throw new FormatException($"'{v}' is not x,y");
        return new(float.Parse(parts[0], Inv), float.Parse(parts[1], Inv));
    }

    /// <summary>The pad as it was at <paramref name="time"/> seconds (the last line at or before it); not connected before the first line.</summary>
    public PadFrame At(double time)
    {
        if (Lines.Count == 0 || time < Lines[0].Time) return PadFrame.None;
        int lo = 0, hi = Lines.Count - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (Lines[mid].Time <= time) lo = mid; else hi = mid - 1;
        }
        return Lines[lo].Frame;
    }

    /// <summary>One recorded line for <paramref name="frame"/> (the recorder writes one only when something changed).</summary>
    public static string Format(double time, PadFrame frame)
    {
        var sb = new StringBuilder();
        sb.Append(Inv, $"t={time:0.000} b=");
        var names = Controls.All.Where(c => c is not (PadButton.LT or PadButton.RT) && frame.Has(c)).Select(c => Controls.FileName(c)!).ToList();
        if (frame.Has(PadButton.Guide)) names.Add("Guide");
        sb.Append(names.Count == 0 ? "0" : string.Join('+', names));
        sb.Append(Inv, $" l={frame.Left.X:0.###},{frame.Left.Y:0.###} r={frame.Right.X:0.###},{frame.Right.Y:0.###}");
        sb.Append(Inv, $" lt={frame.LeftTrigger:0.###} rt={frame.RightTrigger:0.###}");
        return sb.ToString();
    }

    /// <summary>Whether two frames would be written the same (to record only changes).</summary>
    public static bool Same(in PadFrame a, in PadFrame b) =>
        a.Connected == b.Connected && a.Buttons == b.Buttons && Near(a.Left, b.Left) && Near(a.Right, b.Right)
        && MathF.Abs(a.LeftTrigger - b.LeftTrigger) < 0.002f && MathF.Abs(a.RightTrigger - b.RightTrigger) < 0.002f;

    static bool Near(Vector2 a, Vector2 b) => MathF.Abs(a.X - b.X) < 0.002f && MathF.Abs(a.Y - b.Y) < 0.002f;
}
