using System.Numerics;
using System.Reflection;
using Gamepad;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Ogre;
using Meitou.Data.Ui;
using Meitou.Data.World;
using Meitou.Game.Host;
using Meitou.Game.Rendering.Frame;
using Meitou.Simulation;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Player;

namespace GamepadCheck;

/// <summary>
/// The strip's second line read for real, without the game window: a headless world (the game's own WorldSession), the game's interface made by
/// reflection (PlayerInterface is internal) and pointed at a stranger, at empty ground, with and without someone selected; then Offers reads it
/// through the members Link bound, as in the game, and Y's option is given. This calls the bound members (the hook check only finds them), so a
/// member whose signature or meaning changed shows up here as an exception or a wrong line. The interface's layouts are read from the Kenshi
/// install, as the game's own interface tests do (GameInstall.Locate).
/// </summary>
static class OffersCheck
{
    static int failures;

    static void Check(bool ok, string what)
    {
        Console.WriteLine($"  {(ok ? "PASS" : "FAIL")}  {what}");
        if (!ok) failures++;
    }

    public static int Run(string game)
    {
        Assembly.LoadFrom(Path.Combine(game, "MeitouClient.dll"));
        var missing = Link.Find();
        Check(Link.Interface is not null, "PlayerInterface found");
        if (Link.Interface is not { } piType) return 1;
        foreach (string m in Link.MissingTargets()) Check(false, $"bound {m}");

        using var session = new WorldSession(Vector3.Zero, (-100, -100, 100, 100), (_, _) => 0, systems: [new PlayerSystem()]);
        var world = session.World;
        var own = world.Characters.Spawn(new() { Position = new(-3, 0, 0) }, new() { Name = "Player", IsPlayer = true }, 0);
        var stranger = world.Characters.Spawn(new() { Position = new(3, 0, 0) }, new() { Name = "Stranger", Faction = 3 }, 0);
        world.Player.Faction = 0;
        world.Player.Selection.Add(own);
        world.RunTick();

        object ui;
        try
        {
            ui = Activator.CreateInstance(piType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null,
                [session, (Func<float, float, float>)((_, _) => 0f), (Func<CharacterSnapshot, Vector3>)(c => c.Position)], null)!;
        }
        catch (Exception e)
        {
            Check(false, $"the interface made headless: {e.GetBaseException().Message}");
            return 1;
        }
        if (GameInstall.Locate() is not { } install)
        {
            Check(false, "the Kenshi install found (GameInstall.Locate), for the interface's layouts");
            return 1;
        }
        var resources = OgreScriptResources.ForInstall(install, LoadOrder.FromInstall(install));
        piType.GetMethod("LoadUi", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, [typeof(UiMode), typeof(Func<string, string?>)])!
            .Invoke(ui, [UiMode.Faithful, (Func<string, string?>)(name => resources.Find(name))]);
        Set(ui, "Width", 1600);
        Set(ui, "Height", 900);
        var eye = new Vector3(0, 6, -14);
        Set(ui, "Eye", eye);
        Set(ui, "ViewProjection", Matrix4x4.CreateLookAt(eye, new(0, 1, 0), Vector3.UnitY) * DepthConvention.Perspective(1, 1600 / 900f, 0.1f, 1000));
        Screen.Interface = ui;

        Console.WriteLine("a stranger under the pointer, one of ours selected:");
        var at = Link.Project?.Invoke(ui, new Vector3(3, 1, 0));
        Check(at is not null, $"Project gives the stranger's pixel ({at})");
        if (at is not { } pixel) return 1;
        Point(ui, pixel);
        Check(Link.PointerName?.Invoke(ui) is { } name && name.Length > 0, $"the game's pointer there: '{Link.PointerName?.Invoke(ui)}'");
        var offer = Offers.Update(pixel, true);
        Console.WriteLine($"    {Offers.Describe()}");
        Check(offer?.Title == "Stranger", "the second line names the stranger");
        // A stranger of a faction with no relations is hostile here (the game's own test gives it an attack order): the pointer is "attk".
        string expected = Gamepad.Core.ContextChoice.Quick(Link.PointerName?.Invoke(ui), Gamepad.Core.TargetKind.Character, false, false, []).Word ?? "none";
        Check(offer?.QuickWord == expected, $"RT's word follows the game's pointer: {offer?.QuickWord ?? "none"} (expected {expected})");
        Check(offer is null || offer.ExtraLabel is null or "Trade" or "Talk To", $"Y offers nothing hostile ({offer?.ExtraLabel ?? "none"})");

        Console.WriteLine("Shift held (RB) and restored:");
        bool before = Link.SlowModifier?.Invoke(ui) ?? false;
        Link.SetSlowModifier?.Invoke(ui, true);
        Check(Link.SlowModifier?.Invoke(ui) == true, "SlowModifier set through the bound setter");
        Link.SetSlowModifier?.Invoke(ui, before);
        Check(Link.SlowModifier?.Invoke(ui) == before, "and restored");

        Console.WriteLine("empty ground under the pointer:");
        var ground = Link.Project?.Invoke(ui, new Vector3(0, 0, 30)) ?? new Vector2(800, 200);
        Point(ui, ground);
        Thread.Sleep(200);   // past the reader's own throttle (20 reads a second while the pointer moves)
        Offers.Update(ground + new Vector2(5, 0), true);
        Console.WriteLine($"    {Offers.Describe()}");
        Check(Offers.Current is null, "no second line over bare ground");

        Console.WriteLine("nobody selected, pointing at the stranger:");
        world.Player.Selection.Clear();
        world.RunTick();
        Point(ui, pixel);
        Thread.Sleep(200);
        Offers.Update(pixel + new Vector2(0, 1), true);
        Console.WriteLine($"    {Offers.Describe()}");
        Check(Offers.Current is null || Offers.Current.QuickWord is null, "no order offered without someone selected");

        Console.WriteLine("build mode members on a fresh interface:");
        Check(Link.BuildModeOn?.Invoke(ui) == false, "build mode is off");
        Check(Link.BuildQueue?.Invoke(ui)?.Count == 0, "the build queue reads, empty");
        Check(Link.WallLine?.Invoke(ui) is null, "no wall being laid");

        Console.WriteLine("a settings slider's step and the shop test (the bound members called):");
        SliderStep();
        ShopTest(world);

        try { piType.GetMethod("DisposeUi", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes)?.Invoke(ui, null); }
        catch (TargetInvocationException) { }
        Console.WriteLine(failures == 0 ? "ALL PASS" : $"{failures} FAILED");
        return failures == 0 ? 0 : 1;
    }

    /// <summary>
    /// A slider as the settings make it (the type their hit list carries): its knob, its arrow-key step, and one step right through SetFraction, as
    /// the D-pad's right does on a slider row.
    /// </summary>
    static void SliderStep()
    {
        var type = Link.SettingsMenu?.GetNestedType("Hit", BindingFlags.Public | BindingFlags.NonPublic)?.GetProperty("Slider")?.PropertyType;
        Check(type == typeof(Slider), $"the settings' hit list carries the game's Slider ({type?.FullName ?? "not found"})");
        float value = 5;
        object slider = new Slider("Check", 0, 10, () => value, v => value = v);
        float fraction = Link.SliderFraction(slider), step = Link.SliderKeyStep(slider);
        Check(Math.Abs(fraction - 0.5f) < 1e-4f && step > 0, $"a slider's knob and arrow step read ({fraction}, {step})");
        Link.SliderSetFraction(slider, fraction + step);
        Check(Math.Abs(value - 10 * (0.5f + step)) < 1e-3f, $"one step right sets its value ({value})");
    }

    /// <summary>
    /// The shop rule of a quick right click (Link.ShopOf, as ContainerAccess.OpenContainerInput): only another faction's shop counter (building
    /// function 9) asks for Alt; an unowned box, the player's own counter and another faction's plain box open.
    /// </summary>
    static void ShopTest(World world)
    {
        int player = world.Player.Faction, other = player + 3;
        Fixture Box(int function, int owner) => new() { Id = "check-box", Building = "check-building", Kind = FixtureKind.Container, Function = function, Owner = owner };
        try
        {
            Check(Link.ShopOf(world, Box(TownBuildings.ShopFunction, other)), "another faction's shop counter asks for Alt");
            Check(!Link.ShopOf(world, Box(TownBuildings.ShopFunction, -1)), "an unowned shop counter does not");
            Check(!Link.ShopOf(world, Box(TownBuildings.ShopFunction, player)), "the player's own shop counter does not");
            Check(!Link.ShopOf(world, Box(TownBuildings.GeneralStorageFunction, other)), "another faction's storage box does not");
        }
        catch (Exception e) when (e is not OutOfMemoryException) { Check(false, $"the shop test runs: {e.GetBaseException().Message}"); }
    }

    /// <summary>The pointer at a pixel as the host moves it (MouseMove), then the interface's frame arranged (hover hit test), as each frame does.</summary>
    static void Point(object ui, Vector2 pixel)
    {
        var move = ui.GetType().GetMethod("MouseMove", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, [typeof(Vector2)]);
        move?.Invoke(ui, [pixel]);
        try { _ = Link.UiFrame?.Invoke(ui); } catch (Exception e) when (e is not OutOfMemoryException) { Console.WriteLine($"    (no frame without the UI loaded: {e.GetBaseException().Message})"); }
    }

    static void Set(object target, string name, object value)
    {
        var t = target.GetType();
        if (t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) is { CanWrite: true } p) p.SetValue(target, value);
        else if (t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) is { } f) f.SetValue(target, value);
        else Check(false, $"PlayerInterface.{name} settable");
    }
}
