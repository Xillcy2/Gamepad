using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using Gamepad.Core;
using SDL;
using static SDL.SDL3;

namespace Gamepad.Readers;

/// <summary>
/// Reads a pad through SDL3 (the ppy.SDL3-CS bindings, MIT, and SDL3's own library, zlib, shipped in the mod's natives folder). Over GLFW it adds
/// rumble, the PlayStation touchpad, the gyro, the light bar and Sony's own button labels, over USB and Bluetooth, through SDL's drivers.
/// <para>
/// SDL needs no window of its own: <c>SDL_Init</c> for gamepads and sensors, then <c>SDL_UpdateGamepads</c> once a frame on the game thread; no
/// video subsystem, so SDL never reads the game window's messages. GLFW is not read while SDL3 is in use: SDL switches a Bluetooth PlayStation pad to
/// its "enhanced reports", which break DirectInput (GLFW's way in) until the pad is turned off and on, so the two must never share a pad.
/// </para>
/// </summary>
sealed unsafe class Sdl3Reader : IPadReader
{
    static bool resolverSet;
    SDL_Gamepad* pad;
    PadKind kind = PadKind.None;
    string name = "";
    bool hasTouch, hasGyro;
    string status = "no pad";
    double nextScan;

    Sdl3Reader() { }

    /// <summary>SDL3 started, or null with why (no library for this system, SDL refused to start).</summary>
    public static Sdl3Reader? TryCreate(string modFolder, out string why)
    {
        try
        {
            SetResolver(modFolder);
            SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS", "1");   // the mod checks the game window's focus itself
            if (!SDL_Init(SDL_InitFlags.SDL_INIT_GAMEPAD | SDL_InitFlags.SDL_INIT_SENSOR))
            {
                why = $"SDL3 did not start: {SDL_GetError()}";
                return null;
            }
            why = "";
            return new Sdl3Reader();
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or TypeLoadException)
        {
            why = $"the SDL3 library could not be loaded ({e.GetType().Name}: {e.Message})";
            return null;
        }
    }

    /// <summary>SDL3-CS loads "SDL3"; the mod keeps one copy per system in natives/&lt;system&gt;/, so the right one is picked here.</summary>
    static void SetResolver(string modFolder)
    {
        if (resolverSet) return;
        resolverSet = true;
        NativeLibrary.SetDllImportResolver(typeof(SDL3).Assembly, (library, _, _) =>
        {
            if (!library.Contains("SDL3", StringComparison.OrdinalIgnoreCase)) return 0;
            string rid = RuntimeInformation.RuntimeIdentifier;
            string arch = RuntimeInformation.ProcessArchitecture switch { Architecture.Arm64 => "arm64", Architecture.X86 => "x86", _ => "x64" };
            string os = OperatingSystem.IsWindows() ? "win" : OperatingSystem.IsMacOS() ? "osx" : "linux";
            string file = OperatingSystem.IsWindows() ? "SDL3.dll" : OperatingSystem.IsMacOS() ? "libSDL3.dylib" : "libSDL3.so";
            // The mod folder's natives/<system>/; the build output's runtimes/<system>/native/ (the check tool).
            foreach (string folder in new[] { $"{os}-{arch}", rid })
                foreach (string path in new[] { Path.Combine(modFolder, "natives", folder, file), Path.Combine(modFolder, "runtimes", folder, "native", file) })
                    if (File.Exists(path) && NativeLibrary.TryLoad(path, out var handle)) return handle;
            return 0;
        });
    }

    public string Name => "SDL3";
    public string Status => status;
    public bool CanRumble => pad != null;
    public bool CanLight => pad != null && kind == PadKind.PlayStation;

    public PadFrame Poll()
    {
        SDL_UpdateGamepads();
        if (pad != null && !SDL_GamepadConnected(pad))
        {
            Health.Log($"pad: SDL3 '{name}' disconnected");
            SDL_CloseGamepad(pad);
            pad = null;
        }
        if (pad == null && Frame.Now >= nextScan)
        {
            nextScan = Frame.Now + 0.5;
            Open();
        }
        if (pad == null) return PadFrame.None;

        PadButton buttons = PadButton.None;
        void B(SDL_GamepadButton b, PadButton flag) { if (SDL_GetGamepadButton(pad, b)) buttons |= flag; }
        B(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH, PadButton.A);
        B(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_EAST, PadButton.B);
        B(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_WEST, PadButton.X);
        B(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_NORTH, PadButton.Y);
        B(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_LEFT_SHOULDER, PadButton.LB);
        B(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_RIGHT_SHOULDER, PadButton.RB);
        B(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_BACK, PadButton.View);
        B(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_START, PadButton.Menu);
        B(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_GUIDE, PadButton.Guide);
        B(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_LEFT_STICK, PadButton.LS);
        B(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_RIGHT_STICK, PadButton.RS);
        B(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_UP, PadButton.DUp);
        B(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_DOWN, PadButton.DDown);
        B(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_LEFT, PadButton.DLeft);
        B(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_RIGHT, PadButton.DRight);
        B(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_TOUCHPAD, PadButton.Touchpad);
        B(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_MISC1, PadButton.Misc);
        float A(SDL_GamepadAxis axis) => SDL_GetGamepadAxis(pad, axis) / 32767f;
        var left = new Vector2(A(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX), A(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTY));
        var right = new Vector2(A(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTX), A(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTY));
        float lt = Math.Clamp(A(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFT_TRIGGER), 0, 1), rt = Math.Clamp(A(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHT_TRIGGER), 0, 1);

        Vector2? touch = null;
        int fingers = 0;
        if (hasTouch)
        {
            for (int f = 0; f < 2; f++)
            {
                SDLBool down;
                float x, y, pressure;
                if (SDL_GetGamepadTouchpadFinger(pad, 0, f, &down, &x, &y, &pressure) && down)
                {
                    fingers++;
                    if (f == 0) touch = new Vector2(x, y);
                }
            }
        }
        Vector3? gyro = null;
        if (hasGyro)
        {
            float* g = stackalloc float[3];
            if (SDL_GetGamepadSensorData(pad, SDL_SensorType.SDL_SENSOR_GYRO, g, 3)) gyro = new Vector3(g[0], g[1], g[2]);
        }
        return new PadFrame(true, kind, name, buttons, left, right, lt, rt, touch, fingers, gyro);
    }

    void Open()
    {
        int count;
        SDL_JoystickID* ids = SDL_GetGamepads(&count);
        try
        {
            if (ids == null || count == 0) { status = "no pad"; return; }
            pad = SDL_OpenGamepad(ids[0]);
            if (pad == null) { status = $"pad found but not opened: {SDL_GetError()}"; return; }
        }
        finally { if (ids != null) SDL_free(ids); }
        name = SDL_GetGamepadName(pad) ?? "Gamepad";
        var type = SDL_GetGamepadType(pad);
        kind = type is SDL_GamepadType.SDL_GAMEPAD_TYPE_PS3 or SDL_GamepadType.SDL_GAMEPAD_TYPE_PS4 or SDL_GamepadType.SDL_GAMEPAD_TYPE_PS5
                || SDL_GetGamepadButtonLabel(pad, SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH) == SDL_GamepadButtonLabel.SDL_GAMEPAD_BUTTON_LABEL_CROSS
            ? PadKind.PlayStation
            : type is SDL_GamepadType.SDL_GAMEPAD_TYPE_XBOX360 or SDL_GamepadType.SDL_GAMEPAD_TYPE_XBOXONE ? PadKind.Xbox : PadKind.Generic;
        hasTouch = SDL_GetNumGamepadTouchpads(pad) > 0;
        hasGyro = SDL_GamepadHasSensor(pad, SDL_SensorType.SDL_SENSOR_GYRO) && SDL_SetGamepadSensorEnabled(pad, SDL_SensorType.SDL_SENSOR_GYRO, true);
        status = $"'{name}' ({kind}, {type}{(hasTouch ? ", touchpad" : "")}{(hasGyro ? ", gyro" : "")})";
        Health.Log($"pad: SDL3 {status}");
    }

    public void Rumble(float low, float high, int milliseconds)
    {
        if (pad == null) return;
        SDL_RumbleGamepad(pad, (ushort)(Math.Clamp(low, 0, 1) * 65535), (ushort)(Math.Clamp(high, 0, 1) * 65535), (uint)Math.Max(milliseconds, 0));
    }

    public void Light(byte r, byte g, byte b)
    {
        if (pad != null) SDL_SetGamepadLED(pad, r, g, b);
    }

    public void Dispose()
    {
        if (pad != null)
        {
            SDL_RumbleGamepad(pad, 0, 0, 0);
            SDL_CloseGamepad(pad);
            pad = null;
        }
    }
}
