using Gamepad.Core;

namespace Gamepad.Readers;

/// <summary>
/// One way of reading a pad. Readers all give the same <see cref="PadFrame"/>, so the mapper and the actuator never know which one is in use: SDL3
/// can replace GLFW, or a recorded file a real pad. Every call is made on the game thread (GLFW's and SDL's joystick calls must be).
/// </summary>
interface IPadReader : IDisposable
{
    string Name { get; }
    /// <summary>The pad's own name, whether it has a button mapping, and anything else the F10 row should show.</summary>
    string Status { get; }
    bool CanRumble { get; }
    bool CanLight { get; }
    PadFrame Poll();
    void Rumble(float low, float high, int milliseconds);
    void Light(byte r, byte g, byte b);
}
