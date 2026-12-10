using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace GamepadCheck;

/// <summary>
/// Offline checks of the Gamepad mod against a real install, without starting the game. Run after every new Meitou:
/// <code>
///   GamepadCheck hooks [game folder]          every member found by name, every patch applied for real and removed, the prompt atlas
///   GamepadCheck pads [game folder] [seconds] [--sdl] [--mod folder]   the pads GLFW sees (and SDL3 with --sdl: never both on one PlayStation pad you play with)
///   GamepadCheck replay recording.txt [world|window|build|typing]      a recording through the mapper, printing what it would do
///   GamepadCheck layout [Gamepad.layout.json] [--example out.json]     a layout file checked, or the default layout written out
///   GamepadCheck offers [game folder]         the strip's second line read for real on a headless world (the bound members called, not only found)
/// </code>
/// The game folder defaults to the newest the Meitou launcher installed. The game's DLLs are loaded from it, so the check runs against that build.
/// </summary>
static class Program
{
    static int Main(string[] args)
    {
        string command = args.Length > 0 ? args[0] : "hooks";
        string game = args.Skip(1).FirstOrDefault(a => Directory.Exists(a) && File.Exists(Path.Combine(a, "MeitouClient.dll"))) ?? NewestGame();
        if (!File.Exists(Path.Combine(game, "MeitouClient.dll")))
        {
            Console.Error.WriteLine($"no game folder (MeitouClient.dll) at '{game}'");
            return 2;
        }
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string path = Path.Combine(game, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        };
        Console.WriteLine($"game: {game} ({VersionOf(game)})");
        return command switch
        {
            "hooks" => Checks.Hooks(game),
            "pads" => Checks.Pads(game, args),
            "replay" => Checks.Replay(args),
            "layout" => Checks.Layout(args),
            "offers" => OffersCheck.Run(game),
            _ => Usage(),
        };
    }

    static int Usage()
    {
        Console.Error.WriteLine("usage: GamepadCheck hooks|pads|replay|layout|offers ... (see Program.cs)");
        return 2;
    }

    static string NewestGame()
    {
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Meitou", "versions");
        return Directory.Exists(root) ? Directory.GetDirectories(root).OrderBy(d => d, StringComparer.Ordinal).LastOrDefault() ?? root : root;
    }

    static string VersionOf(string game)
    {
        try { return System.Diagnostics.FileVersionInfo.GetVersionInfo(Path.Combine(game, "MeitouClient.dll")).ProductVersion ?? "?"; }
        catch (IOException) { return "?"; }
    }
}
