using System.Numerics;
using Gamepad.Core;
using Silk.NET.GLFW;

namespace Gamepad.Readers;

/// <summary>
/// Reads a pad through GLFW 3.4's gamepad API, already in the game for its window (no extra files). XInput pads (Xbox, up to 4) and the
/// PlayStation pads in GLFW's built-in mappings (DualShock 4 both versions, Sony's wireless adapter, DualSense) read as standard gamepads; one
/// mapping line added at start covers the DualSense Edge. GLFW has no rumble, never reports the Xbox Guide button, and reads a released trigger as -1.
/// <para>
/// The first pad with a mapping is used; another pad takes over when a button is pressed on it. A joystick without a mapping is named in the F10
/// row so the player knows why it does nothing.
/// </para>
/// </summary>
sealed class GlfwReader : IPadReader
{
    /// <summary>
    /// The DualSense Edge (054C:0DF2), missing from GLFW 3.4's mappings: every DualSense line of GLFW 3.4's mappings.h (GUID e60c) with the Edge's
    /// product id, unchanged otherwise (Windows, macOS, Linux).
    /// </summary>
    internal const string ExtraMappings =
        "030000004c050000f20d000000000000,DualSense Edge,a:b1,b:b2,back:b8,dpdown:h0.4,dpleft:h0.8,dpright:h0.2,dpup:h0.1,guide:b12,leftshoulder:b4,leftstick:b10,lefttrigger:a3,leftx:a0,lefty:a1,misc1:b13,rightshoulder:b5,rightstick:b11,righttrigger:a4,rightx:a2,righty:a5,start:b9,x:b0,y:b3,platform:Windows,\n"
        + "050000004c050000f20d000000010000,DualSense Edge,a:b1,b:b2,back:b8,dpdown:h0.4,dpleft:h0.8,dpright:h0.2,dpup:h0.1,guide:b12,leftshoulder:b4,leftstick:b10,lefttrigger:a3,leftx:a0,lefty:a1,misc1:b13,rightshoulder:b5,rightstick:b11,righttrigger:a4,rightx:a2,righty:a5,start:b9,x:b0,y:b3,platform:Mac OS X,\n"
        + "030000004c050000f20d000000010000,DualSense Edge,a:b1,b:b2,back:b8,dpdown:h0.4,dpleft:h0.8,dpright:h0.2,dpup:h0.1,guide:b12,leftshoulder:b4,leftstick:b10,lefttrigger:a3,leftx:a0,lefty:a1,rightshoulder:b5,rightstick:b11,righttrigger:a4,rightx:a2,righty:a5,start:b9,x:b0,y:b3,platform:Mac OS X,\n"
        + "030000004c050000f20d000011010000,DualSense Edge,a:b1,b:b2,back:b8,dpdown:h0.4,dpleft:h0.8,dpright:h0.2,dpup:h0.1,guide:b12,leftshoulder:b4,leftstick:b10,lefttrigger:a3,leftx:a0,lefty:a1,misc1:b13,rightshoulder:b5,rightstick:b11,righttrigger:a4,rightx:a2,righty:a5,start:b9,x:b0,y:b3,platform:Linux,\n"
        + "050000004c050000f20d000000010000,DualSense Edge,a:b1,b:b2,back:b8,dpdown:h0.4,dpleft:h0.8,dpright:h0.2,dpup:h0.1,guide:b12,leftshoulder:b4,leftstick:b10,lefttrigger:a3,leftx:a0,lefty:a1,misc1:b13,rightshoulder:b5,rightstick:b11,righttrigger:a4,rightx:a2,righty:a5,start:b9,x:b0,y:b3,platform:Linux,\n"
        + "030000004c050000f20d000011810000,DualSense Edge,a:b0,b:b1,back:b8,dpdown:h0.4,dpleft:h0.8,dpright:h0.2,dpup:h0.1,guide:b10,leftshoulder:b4,leftstick:b11,lefttrigger:a2,leftx:a0,lefty:a1,rightshoulder:b5,rightstick:b12,righttrigger:a5,rightx:a3,righty:a4,start:b9,x:b3,y:b2,platform:Linux,\n"
        + "050000004c050000f20d000000810000,DualSense Edge,a:b0,b:b1,back:b8,dpdown:h0.4,dpleft:h0.8,dpright:h0.2,dpup:h0.1,guide:b10,leftshoulder:b4,leftstick:b11,lefttrigger:a2,leftx:a0,lefty:a1,rightshoulder:b5,rightstick:b12,righttrigger:a5,rightx:a3,righty:a4,start:b9,x:b3,y:b2,platform:Linux,\n";

    const int MaxJoysticks = 16;
    readonly Glfw glfw;
    int current = -1;
    string status = "no pad";
    double nextScan;

    public GlfwReader()
    {
        glfw = GlfwProvider.GLFW.Value;
        try
        {
            if (!glfw.UpdateGamepadMappings(ExtraMappings)) Health.Warn("GLFW refused the DualSense Edge mapping");
        }
        catch (Exception e) when (e is not OutOfMemoryException) { Health.Warn($"GLFW mappings not added: {e.Message}"); }
    }

    public string Name => "GLFW";
    public string Status => status;
    public bool CanRumble => false;
    public bool CanLight => false;

    public PadFrame Poll()
    {
        // A pad in use stays in use; otherwise, at most four times a second, look for one (and for a button pressed on another).
        if (current >= 0 && !glfw.JoystickIsGamepad(current)) current = -1;
        if (current < 0 || Frame.Now >= nextScan)
        {
            nextScan = Frame.Now + 0.25;
            Scan();
        }
        if (current < 0 || !glfw.GetGamepadState(current, out var state)) return PadFrame.None;
        return Convert(state, Kind(current), glfw.GetGamepadName(current) ?? "Gamepad");
    }

    void Scan()
    {
        int first = -1, pressed = -1;
        var unmapped = new List<string>();
        for (int jid = 0; jid < MaxJoysticks; jid++)
        {
            if (!glfw.JoystickPresent(jid)) continue;
            if (!glfw.JoystickIsGamepad(jid))
            {
                unmapped.Add($"'{glfw.GetJoystickName(jid)}' ({glfw.GetJoystickGUID(jid)})");
                continue;
            }
            if (first < 0) first = jid;
            if (jid != current && glfw.GetGamepadState(jid, out var s) && AnyButton(s)) pressed = jid;
        }
        int was = current;
        if (pressed >= 0) current = pressed;
        else if (current < 0) current = first;
        if (current != was && current >= 0) Health.Log($"pad: GLFW {current}, '{glfw.GetGamepadName(current)}' ({Kind(current)}, {glfw.GetJoystickGUID(current)})");
        status = current >= 0 ? $"'{glfw.GetGamepadName(current)}', mapped ({Kind(current)}, GLFW pad {current})"
            : unmapped.Count > 0 ? $"no mapping for {string.Join(", ", unmapped)}: GLFW can't read it as a gamepad"
            : "no pad";
    }

    static unsafe bool AnyButton(in GamepadState s)
    {
        for (int i = 0; i < 15; i++)
            if (s.Buttons[i] != 0) return true;
        return false;
    }

    PadKind Kind(int jid) => KindOf(glfw.GetJoystickGUID(jid), glfw.GetGamepadName(jid));

    /// <summary>
    /// The prompt family from GLFW's GUID (bytes 4-5 are the USB vendor, little-endian: 4c05 is Sony's 054C) or, failing that, the mapping's name.
    /// XInput pads have an "xinput" GUID and are Xbox pads.
    /// </summary>
    internal static PadKind KindOf(string? guid, string? name)
    {
        if (guid is { Length: >= 12 } && guid.Substring(8, 4).Equals("4c05", StringComparison.OrdinalIgnoreCase)) return PadKind.PlayStation;
        string n = name ?? "";
        if (n.Contains("PS", StringComparison.Ordinal) || n.Contains("DualSense", StringComparison.OrdinalIgnoreCase)
            || n.Contains("DualShock", StringComparison.OrdinalIgnoreCase) || n.Contains("Sony", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Wireless Controller", StringComparison.OrdinalIgnoreCase)) return PadKind.PlayStation;
        if (guid is { } g && g.StartsWith("78696e707574", StringComparison.OrdinalIgnoreCase)) return PadKind.Xbox;   // "xinput"
        return n.Contains("Xbox", StringComparison.OrdinalIgnoreCase) || n.Contains("XInput", StringComparison.OrdinalIgnoreCase) ? PadKind.Xbox : PadKind.Generic;
    }

    /// <summary>GLFW's state as a frame: buttons by index (the flags follow GLFW's order), triggers from -1..1 to 0..1.</summary>
    internal static unsafe PadFrame Convert(in GamepadState s, PadKind kind, string name)
    {
        PadButton buttons = PadButton.None;
        for (int i = 0; i < 15; i++)
            if (s.Buttons[i] != 0) buttons |= (PadButton)(1u << i);
        static float Trigger(float v) => float.IsFinite(v) ? Math.Clamp((v + 1) / 2, 0, 1) : 0;
        return new PadFrame(true, kind, name, buttons, new Vector2(s.Axes[0], s.Axes[1]), new Vector2(s.Axes[2], s.Axes[3]),
            Trigger(s.Axes[4]), Trigger(s.Axes[5]));
    }

    public void Rumble(float low, float high, int milliseconds) { }
    public void Light(byte r, byte g, byte b) { }
    public void Dispose() { }
}
