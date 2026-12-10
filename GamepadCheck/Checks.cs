using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using Gamepad;
using Gamepad.Core;
using Gamepad.Readers;
using HarmonyLib;
using Silk.NET.GLFW;
using Silk.NET.Input;
using MouseButton = Silk.NET.Input.MouseButton;
using Key = Silk.NET.Input.Key;

namespace GamepadCheck;

static class Checks
{
    static int failures;

    static void Check(bool ok, string what)
    {
        Console.WriteLine($"  {(ok ? "PASS" : "FAIL")}  {what}");
        if (!ok) failures++;
    }

    /// <summary>Everything the mod looks up by name, found in this game; every patch applied for real, then removed.</summary>
    public static int Hooks(string game)
    {
        // Only what the game has loaded when the mods start (MeitouClient, which holds the UI); Silk's input DLLs are found by the mod itself, as in
        // the game (a real run showed Silk.NET.Input.Glfw is not loaded yet at Initialize).
        Assembly.LoadFrom(Path.Combine(game, "MeitouClient.dll"));
        Check(!AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "Silk.NET.Input.Glfw"), "Silk.NET.Input.Glfw not loaded before the mod looks (as at Initialize)");

        Console.WriteLine("members:");
        var missing = Link.Find();
        foreach (string m in missing) Check(false, $"found {m}");
        Check(missing.Count == 0, $"all members found ({missing.Count} missing)");
        Check(Link.KeyDownField?.FieldType == typeof(Action<IKeyboard, Key, int>), "GlfwKeyboard.KeyDown is Action<IKeyboard, Key, int>");
        Check(Link.KeyUpField?.FieldType == typeof(Action<IKeyboard, Key, int>), "GlfwKeyboard.KeyUp is Action<IKeyboard, Key, int>");
        Check(Link.KeyCharField?.FieldType == typeof(Action<IKeyboard, char>), "GlfwKeyboard.KeyChar is Action<IKeyboard, char>");
        Check(Link.MouseDownField?.FieldType == typeof(Action<IMouse, MouseButton>), "Mouse.MouseDown is Action<IMouse, MouseButton>");
        Check(Link.MouseUpField?.FieldType == typeof(Action<IMouse, MouseButton>), "Mouse.MouseUp is Action<IMouse, MouseButton>");
        Check(Link.MouseMoveField?.FieldType == typeof(Action<IMouse, Vector2>), "GlfwMouse.MouseMove is Action<IMouse, Vector2>");
        Check(Link.ScrollField?.FieldType == typeof(Action<IMouse, ScrollWheel>), "GlfwMouse.Scroll is Action<IMouse, ScrollWheel>");
        Check(Link.SwapButtons is not null, "KeyMap.SwapButtons (the game's swapped mouse buttons)");
        Check(Link.UiClickables is not null, "PlayerInterface.UiClickables (the widgets the D-pad jumps between)");
        Check(Link.TownScreenFromGame && Link.TownScreen.Length > 0, $"the town panel's id from the game: '{Link.TownScreen}'");
        // Optional members: a missing one switches off only a small part, silently in the game, so the check names each.
        Check(Link.PointerOverUi is not null, "PlayerInterface.PointerPanel.PointerOverUi (the pointer over a window)");
        Check(Link.HoverTarget is not null, "PlayerInterface.PointerPanel.HoverTarget (a character under the pointer)");
        Check(Link.ToggleBuildMode is not null, "PlayerInterface.Build.ToggleBuildMode (the build button, held B leaves build mode)");
        Check(Link.UpdateMenuPause is not null, "PlayerInterface.UpdateMenuPause");
        Check(Link.SetFollow is not null, "PlayerInterface.Follow setter");
        Check(Link.UiFrame is not null, "PlayerInterface.UiFrame");
        // 2.0: the strip's second line, Y's option, the follow camera and the pull toward people (each optional, each named).
        var targets = Link.MissingTargets().ToList();
        foreach (string m in targets) Check(false, $"found {m} (2.0/2.1: what is under the pointer, build mode's plan, windows)");
        Check(targets.Count == 0, $"every member behind the options under the pointer, the build plan and the windows ({targets.Count} missing)");
        Check(Link.OverviewTabsFromGame && Link.OverviewTabs == 7, $"the map window has {Link.OverviewTabs} tabs (SquadAiTab.AiTab + 1, {(Link.OverviewTabsFromGame ? "read from the game" : "NOT read: the mod's default")}; 7 expected)");

        Console.WriteLine("inlining (a patched method must be reached through an interface or be large):");
        foreach (var (name, method, viaInterface) in new[]
                 {
                     ("GlfwWindow.DoEvents", Link.DoEvents, true), ("GlfwInputPlatform.CreateInput", Link.CreateInput, true),
                     ("GlfwKeyboard.IsKeyPressed", Link.IsKeyPressed, true), ("PlayerInterface.Steer", Link.Steer, false), ("UiHost.ArrangeContributions (prompt pictures)", Link.ArrangeContributions, false),
                     ("GlfwMouse.get_Position", Link.PositionGetter, true), ("PlayerInterface.AddFrameControls", Link.FrameControls, false),
                     ("SettingsMenu.Draw", Link.SettingsDraw, false),
                 })
        {
            int il = method?.GetMethodBody()?.GetILAsByteArray()?.Length ?? -1;
            bool virtualOrInterface = method is { IsVirtual: true } || viaInterface;
            Check(method is not null && (virtualOrInterface || il > 100), $"{name}: IL {il} bytes{(virtualOrInterface ? ", called through an interface" : "")}");
        }

        // The game's key actions the pad presses carry the RUNNING game's numbers, found by name (GameActions: a Meitou that inserts actions into
        // InputAction, as 0.22.0 did, renumbers the ones after them); the order buttons must also find their own default keys.
        Console.WriteLine("key actions (the running game's numbers, found by name; the order buttons' default keys):");
        var actionType = typeof(Meitou.Game.Host.Input.InputAction);
        var defaults = new Meitou.Game.Host.Input.InputBindings();
        int actions = 0, wrong = 0;
        foreach (var f in typeof(GameActions).GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
        {
            actions++;
            int value = Convert.ToInt32(f.GetValue(null), CultureInfo.InvariantCulture);
            if (Enum.TryParse(actionType, f.Name, out var live) && Convert.ToInt32(live, CultureInfo.InvariantCulture) == value) continue;
            wrong++;
            Check(false, $"GameActions.{f.Name} is {value}, the game's {f.Name} is {live}");
        }
        Check(actions > 30 && wrong == 0, $"{actions} actions, each with this game's own number ({wrong} wrong)");
        foreach (var (what, action, key) in new[]
                 {
                     ("Block", GameActions.ToggleBlock, Key.Keypad0), ("Run speed", GameActions.CycleRunSpeed, Key.Keypad6), ("Medic", GameActions.Medic, Key.Keypad7),
                     ("Rest", GameActions.Rest, Key.L), ("Put down", GameActions.PutDown, Key.K),
                 })
            Check(Actuator.KeyOf(defaults, action) == key, $"the {what} button presses its default key {key} (it would press {Actuator.KeyOf(defaults, action)?.ToString() ?? "none"})");

        Console.WriteLine("patches (applied to this game's DLLs, then removed):");
        var harmony = new Harmony("gamepad.check");
        PromptArt.Check(FindModRoot());   // as Initialize does: the picture patch is made only when the atlas is there
        bool frame = Gamepad.Hooks.Apply(harmony);
        Check(frame, "the frame loop (DoEvents) patched");
        foreach (var method in new[] { Link.DoEvents, Link.CreateInput, Link.IsKeyPressed, Link.Steer, Link.ArrangeContributions, Link.PositionGetter, Link.FrameControls, Link.SettingsDraw })
        {
            if (method is null) continue;
            var info = Harmony.GetPatchInfo(method);
            Check(info?.Postfixes.Any(p => p.owner == "gamepad.check") == true, $"{method.DeclaringType?.Name}.{method.Name} has the postfix");
        }
        harmony.UnpatchAll("gamepad.check");
        Check(Health.OffParts.Count == 0, $"no part off{(Health.OffParts.Count > 0 ? ": " + string.Join(", ", Health.OffParts) : "")}");

        Console.WriteLine("prompt pictures:");
        string root = FindModRoot();
        string atlas = Path.Combine(root, PromptAtlas.Texture);
        Check(File.Exists(atlas), $"{PromptAtlas.Texture} in {root}");
        foreach (var kind in new[] { PadKind.Xbox, PadKind.PlayStation })
            foreach (var c in Controls.All)
                Check(PromptAtlas.Rects.ContainsKey(Controls.Glyph(c, kind)), $"picture for {Controls.Label(c, kind)} ({Controls.Glyph(c, kind)})");
        foreach (var (name, rect) in PromptAtlas.Rects)
        {
            var n = rect.Split(' ').Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray();
            if (n[0] + n[2] > PromptAtlas.Width || n[1] + n[3] > PromptAtlas.Height) Check(false, $"{name} lies outside the atlas");
        }

        Console.WriteLine("layout:");
        Check(Gamepad.Core.Layout.Default().Problems().Count == 0, "the default layout is playable");
        Console.WriteLine(failures == 0 ? "ALL PASS" : $"{failures} FAILED");
        return failures == 0 ? 0 : 1;
    }

    static string FindModRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "meitou.json"))) return d.FullName;
        return AppContext.BaseDirectory;
    }

    /// <summary>The pads GLFW sees in this game's glfw3 (and SDL3's with --sdl), then their buttons and sticks live for a few seconds.</summary>
    public static unsafe int Pads(string game, string[] args)
    {
        double seconds = args.Skip(1).Select(a => double.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out double s) ? s : -1).FirstOrDefault(s => s >= 0, 5);
        string native = OperatingSystem.IsWindows() ? "glfw3.dll" : OperatingSystem.IsMacOS() ? "libglfw.3.dylib" : "libglfw.so.3";
        if (File.Exists(Path.Combine(game, native))) NativeLibrary.Load(Path.Combine(game, native));
        var glfw = GlfwProvider.GLFW.Value;
        Console.WriteLine($"GLFW {glfw.GetVersionString()}");
        var reader = new GlfwReader();
        Console.WriteLine($"  DualSense Edge mapping added: {glfw.UpdateGamepadMappings(GlfwReader.ExtraMappings)}");
        int found = 0;
        for (int jid = 0; jid < 16; jid++)
        {
            if (!glfw.JoystickPresent(jid)) continue;
            found++;
            bool mapped = glfw.JoystickIsGamepad(jid);
            Console.WriteLine($"  joystick {jid}: '{glfw.GetJoystickName(jid)}' GUID {glfw.GetJoystickGUID(jid)} -> " +
                (mapped ? $"gamepad '{glfw.GetGamepadName(jid)}' ({GlfwReader.KindOf(glfw.GetJoystickGUID(jid), glfw.GetGamepadName(jid))})" : "NO MAPPING (GLFW can't read it as a gamepad)"));
        }
        if (found == 0) Console.WriteLine("  no joystick connected");
        if (args.Contains("--sdl"))
        {
            string mod = args.SkipWhile(a => a != "--mod").Skip(1).FirstOrDefault() ?? AppContext.BaseDirectory;
            var sdl = Sdl3Reader.TryCreate(mod, out string why);
            Console.WriteLine($"SDL3 (natives from {mod}): {(sdl is not null ? "started" : why)}");
            if (sdl is not null)
            {
                var f = sdl.Poll();
                Console.WriteLine($"  {sdl.Status}; connected {f.Connected}");
                sdl.Dispose();
            }
        }
        if (seconds > 0 && found > 0)
        {
            Console.WriteLine($"live for {seconds:0} s (press buttons, move sticks):");
            var start = DateTime.UtcNow;
            PadFrame last = default;
            while ((DateTime.UtcNow - start).TotalSeconds < seconds)
            {
                glfw.PollEvents();
                var f = reader.Poll();
                if (!Recording.Same(f, last)) Console.WriteLine($"  {Recording.Format((DateTime.UtcNow - start).TotalSeconds, f)}");
                last = f;
                Thread.Sleep(16);
            }
        }
        return 0;
    }

    /// <summary>A recording through the mapper at 60 frames a second, printing every action and the pointer's travel.</summary>
    public static int Replay(string[] args)
    {
        string? file = args.Skip(1).FirstOrDefault(File.Exists);
        if (file is null) { Console.Error.WriteLine("replay: give a recording file"); return 2; }
        var mode = args.Select(a => Enum.TryParse<PadMode>(a, true, out var m) ? (PadMode?)m : null).LastOrDefault(m => m is not null) ?? PadMode.World;
        var problems = new List<string>();
        var rec = Recording.Parse(File.ReadAllText(file), problems);
        foreach (string p in problems) Console.WriteLine($"  problem: {p}");
        var mapper = new Mapper();
        Vector2 pointer = Vector2.Zero;
        for (double t = 0; t <= rec.Length + 0.5; t += 1 / 60.0)
        {
            var r = mapper.Update(rec.At(t), mode, default, t, 1 / 60f);
            pointer += r.Pointer;
            foreach (var a in r.Acts) Console.WriteLine($"  {t,7:0.000}  {a.Phase,-5} {a.Action} ({Controls.Label(a.Control, rec.Kind)})");
            foreach (char c in r.Typed) Console.WriteLine($"  {t,7:0.000}  type '{c}'");
            if (r.Scroll != 0) Console.WriteLine($"  {t,7:0.000}  scroll {r.Scroll}");
        }
        Console.WriteLine($"pointer travelled {pointer.X:0.000}, {pointer.Y:0.000} screen heights; mode {mode}");
        return 0;
    }

    /// <summary>A layout file checked over the default (problems listed), or the default written out with --example.</summary>
    public static int Layout(string[] args)
    {
        var layout = Gamepad.Core.Layout.Default();
        int example = Array.IndexOf(args, "--example");
        if (example >= 0 && example + 1 < args.Length)
        {
            File.WriteAllText(args[example + 1], layout.ToJson());
            Console.WriteLine($"wrote {args[example + 1]}");
            return 0;
        }
        string? file = args.Skip(1).FirstOrDefault(File.Exists);
        var problems = new List<string>();
        if (file is not null) layout.Apply(File.ReadAllText(file), problems);
        problems.AddRange(layout.Problems());
        foreach (string p in problems) Console.WriteLine($"  problem: {p}");
        Console.WriteLine(layout.ToJson());
        return problems.Count == 0 ? 0 : 1;
    }
}
