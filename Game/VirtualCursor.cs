using System.Numerics;
using System.Text.Json;

namespace Gamepad;

/// <summary>
/// The game's pointer without the real cursor. Normally the pad moves the real (hidden) cursor and the game draws its pointer there. Where a program
/// cannot move the cursor (Wayland), when the player chooses it on the settings page, or in a test run (a recording's <c>@ virtual-cursor</c>, so the
/// run never moves the real mouse), the pad's pointer is given to the game instead: a postfix on Silk's mouse <c>Position</c> getter (read through
/// the IMouse interface everywhere the game asks where the pointer is) returns it, and moves reach the game as mouse-move events only.
/// <para>
/// The real mouse still works: when it moves, the pointer jumps to it. The game's edge scrolling asks the OS for the cursor, so the mod pans at the
/// edge itself (Actuator.EdgePan). With the game's hardware mouse on, the game draws no pointer of its own: the overlay draws one.
/// </para>
/// </summary>
static class VirtualCursor
{
    public static bool On { get; private set; }
    public static string Why { get; private set; } = "";
    public static Vector2 Position;

    /// <summary>The game draws the OS cursor (Settings: Hardware mouse): then the overlay draws the pad's pointer.</summary>
    public static bool HardwareMouse { get; private set; }

    public static void Switch(bool on, string why)
    {
        if (on == On) return;
        On = on;
        Why = why;
        if (on)
        {
            HardwareMouse = ReadHardwareMouse();
            Health.Log($"pointer: the game's pointer only ({why}){(HardwareMouse ? ", drawn by the mod (hardware mouse on)" : "")}");
        }
        else Health.Log($"pointer: the real cursor ({why})");
    }

    /// <summary>The postfix on <c>GlfwMouse.get_Position</c>.</summary>
    public static void AfterPosition(ref Vector2 __result)
    {
        if (On && !Replay.ReadingRealCursor) __result = Position;
    }

    /// <summary>The game's "Hardware mouse" setting, from meitou.user.json (the working folder's first, as the game reads it).</summary>
    static bool ReadHardwareMouse()
    {
        foreach (string path in new[]
                 {
                     Path.Combine(Environment.CurrentDirectory, "meitou.user.json"),
                     Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Meitou", "meitou.user.json"),
                 })
        {
            try
            {
                if (!File.Exists(path)) continue;
                using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
                return doc.RootElement.TryGetProperty("hardwareMouse", out var v) && v.ValueKind == JsonValueKind.True;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
        }
        return false;
    }
}
