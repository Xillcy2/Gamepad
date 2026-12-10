using Meitou.Modding;

namespace Gamepad;

/// <summary>
/// The log and the parts that are off. Every hook is checked at start; a missing one switches off only what needs it, with one line saying what
/// and why. A part that throws while playing is logged once (with the count of later throws) and switched off, so a broken game update never spams the
/// log or the game.
/// </summary>
static class Health
{
    static ModContext? context;
    static readonly Dictionary<string, int> errors = [];
    static readonly HashSet<string> off = [];

    public static void Init(ModContext c) => context = c;

    public static void Log(string message)
    {
        if (context is not null) context.Log(message);
        else Console.WriteLine($"mod       Gamepad: {message}");
    }

    public static void Warn(string message)
    {
        if (context is not null) context.LogError(message);
        else Console.Error.WriteLine($"mod       Gamepad: {message}");
    }

    /// <summary>Switches a part off for the session (logged once).</summary>
    public static void Off(string part, string why)
    {
        lock (off)
            if (!off.Add(part)) return;
        Warn($"{part} off: {why}");
    }

    public static bool IsOff(string part)
    {
        lock (off) return off.Contains(part);
    }

    public static IReadOnlyCollection<string> OffParts
    {
        get { lock (off) return [.. off]; }
    }

    /// <summary>An exception in a part: logged the first time (and every hundredth), the part switched off after 20.</summary>
    public static void Error(string part, Exception e)
    {
        int n;
        lock (errors) errors[part] = n = errors.GetValueOrDefault(part) + 1;
        if (n == 1 || n % 100 == 0) Warn($"{part} failed ({n}x): {e.GetType().Name}: {e.Message}{(n == 1 ? "\n" + e.StackTrace : "")}");
        if (n == 20) Off(part, "it kept failing");
    }
}
