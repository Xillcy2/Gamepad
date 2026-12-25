using System.Linq.Expressions;
using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Data.Ui;
using Meitou.Data.World;
using Meitou.Game.Host;
using Meitou.Game.Rendering.Frame;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Locks;

namespace Gamepad;

/// <summary>
/// The game's own pieces the mod uses. Most are internal or private (PlayerInterface and its parts: Build, ContextMenuWindow, PointerPanel,
/// WorldMap, Furniture ...), so they are found by their Meitou 0.23.1 name once at start and compiled into delegates (a reflection call every frame
/// is slow and allocates); public ones are called directly. Each found one is optional: a missing one is null, and only the part that needs it is
/// off (<see cref="Find"/> says which). The hook check (GamepadCheck hooks) finds them all again on a new Meitou.
/// </summary>
static class Link
{
    internal const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    // Types.
    internal static Type? Interface, GlfwWindow, GlfwKeyboard, GlfwMouse, MouseBase, InputPlatform, KeyMap;

    // The interface (PlayerInterface).
    internal static Func<object, WorldSession?>? Session;
    internal static Func<object, MyGuiScreenHost?>? Screens;
    internal static Func<object, bool>? SettingsOpen, UiEditing, ModalOpen, TitleOpen, BuildModeOn, ContextMenuOpen, UiVisible, PointerOverUi;
    internal static Func<object, IReadOnlyList<UiControl>>? UiFrame;
    internal static Func<object, IEnumerable<(string Screen, UiControl Control)>>? UiClickables;
    internal static Action<object, string, string>? ExecuteUiAction;
    internal static Func<object, CharacterId?>? GetFollow;
    internal static Action<object, CharacterId?>? SetFollow;
    internal static Func<object, (CharacterId Id, Vector4 Colour)?>? HoverTarget;
    internal static Action<object>? ToggleBuildMode, UpdateMenuPause, FollowSelected;

    // Build mode's plan (2.1): the build window's Confirm (the only way the game builds what was placed), the queue of placed ghosts and the wall
    // being laid, so the pad confirms, warns before throwing a plan away, and never sends the Esc that would drop it.
    internal static Action<object>? BuildConfirm;
    internal static Func<object, System.Collections.ICollection?>? BuildQueue;
    internal static Func<object, object?>? WallLine;

    // The game's modifier flags (the keyboard's Shift and Alt as the interface reads them): Y's "Add to jobs" gives a site's option with Shift
    // set, and RT's word says what Shift or Alt held changes.
    internal static Func<object, bool>? SlowModifier, AltHeld;
    internal static Action<object, bool>? SetSlowModifier;

    // 2.1, what is under the pointer: a site's machine (its function: RT's word, Y's job), the plain-building rules (no pick, "something inside
    // wins"), a town building's name and owner, a ground item's name.
    internal static Func<object, string?, object?>? Machine;
    internal static Func<object, Vector2, bool>? SomethingInsideAt;
    internal static Func<object, object, bool>? SiteIsObject;
    internal static Func<object, Vector2, object?>? PickBuilding;
    internal static Func<object, Vector2, int?>? PickGroundItem;

    // 2.1, windows: the floor shown (the floor keys' own call), the focused button of a window (the Tab key's focus, which Space presses), the
    // map's view (the right stick pans it), the settings panel (not in the interface's frame: its own rows are the D-pad's targets).
    internal static Func<object, (Func<int> Get, Action<int> Step, Func<(int Min, int Max)> Bounds)?>? Floor;
    internal static Func<object, object?>? KeyButton;
    internal static Func<object, UiMapView?>? MapView;
    internal static Func<object, UiRect>? MapViewport;
    internal static Func<object, Vector2, bool>? OverMap;
    internal static Type? SettingsMenu;
    internal static MethodInfo? SettingsDraw;
    internal static FieldInfo? SettingsHits;

    // The settings panel's view and scroll (the D-pad goes row by row and scrolls the panel at the view's edge, not out of it), a row's slider (the
    // panel's own arrow-key step; a jump lands on the knob), and the game's shop test for a container (a shop's chest is stolen from only with Alt).
    internal static Func<object, UiRect>? SettingsViewport;
    internal static Func<object, float>? SettingsScrollTarget, SettingsMaxScroll;
    internal static FieldInfo? SettingsScrollOffset;
    internal static Func<object, float, bool>? SettingsScroll;
    internal static Func<object, UiRect>? HitBounds;
    internal static Func<object, object?>? HitSlider;
    internal static Func<object, UiRect?>? HitTrack;

    /// <summary>A settings slider's knob (0..1) and its arrow-key step (the game's public <see cref="Slider"/>).</summary>
    internal static readonly Func<object, float> SliderFraction = s => ((Slider)s).Fraction, SliderKeyStep = s => ((Slider)s).KeyStep;

    internal static readonly Action<object, float> SliderSetFraction = (s, t) => ((Slider)s).SetFraction(t);

    /// <summary>
    /// The quick right click's shop rule (ContainerAccess.OpenContainerInput, #784): another faction's container of building function 9
    /// (BF_SHOP, <see cref="TownBuildings.ShopFunction"/>) answers "Hold down the ALT key to steal items"; the player's own, an unowned one or any
    /// other function opens.
    /// </summary>
    internal static readonly Func<World, object, bool> ShopOf = (world, box) =>
        box is Fixture { Function: TownBuildings.ShopFunction, Owner: >= 0 and var owner } && owner != world.Player.Faction;

    // What is under the pointer and what can be done with it (Game/Offers.cs, 2.0): the game's own pick, pointer and option lists.
    internal static Func<object, string>? PointerName;
    internal static Func<object, Vector2, object?>? PickAt, QuickOrder, PickContainer, PickDoor, PickCage, PickBed, PickRock, PickSite;
    internal static Func<object, CharacterSnapshot, List<(string Caption, Action Give)>>? CharacterVerbs;
    internal static Func<object, object, List<(string Caption, Action Give)>>? ContainerVerbs, DoorVerbs, CageVerbs, SiteVerbs;
    internal static Func<object, string, Vector2, List<(string Caption, Action Give)>, object?>? Menu;
    internal static Action<object, IReadOnlyList<CharacterId>, object, bool>? MineRock;
    internal static Func<object, object, string>? SiteName;
    internal static Func<object, Func<string, string>?>? ItemName;
    internal static Func<object, IReadOnlyList<CharacterSnapshot>>? Selected;
    internal static Func<object, IReadOnlyList<CharacterId>>? SelectedIds;
    internal static Action<object, CharacterId, bool>? CentreOn;
    internal static Func<object, Vector3, Vector2?>? Project;
    internal static Func<object, Vector3>? Eye;
    /// <summary>The map window's tab count (its last tab is the squads' AI tab, SquadAiTab.AiTab); 7 on 0.23.1.</summary>
    internal static int OverviewTabs = 7;
    internal static bool OverviewTabsFromGame;
    internal static Func<bool>? SwapButtons;
    internal static string TownScreen = "town";
    internal static bool TownScreenFromGame;

    // Silk.NET's event fields (the events a window raises), and the patch targets.
    internal static FieldInfo? KeyDownField, KeyUpField, KeyCharField, MouseMoveField, ScrollField, MouseDownField, MouseUpField;
    internal static MethodInfo? DoEvents, CreateInput, IsKeyPressed, Steer, PositionGetter, FrameControls;

    /// <summary>
    /// Private <c>UiHost.ArrangeContributions(UiMode, IReadOnlyDictionary&lt;string, UiRect&gt;, UiFrameContext, UiArrangement,
    /// List&lt;UiControl&gt; result, bool hudHidden)</c>, which lays the mods' overlay out into <c>result</c>, the list <c>Arrange</c> returns. The
    /// prompt pictures patch this one: <c>Arrange</c> itself is a short wrapper (69 bytes of IL) that the JIT inlines into
    /// <c>PlayerInterface.ArrangeBase</c> (seen in its disassembly on 0.23.1), so a patch on it may never run.
    /// </summary>
    internal static MethodInfo? ArrangeContributions;

    /// <summary>Finds everything; returns a line per missing piece (empty: all found).</summary>
    internal static List<string> Find()
    {
        var missing = new List<string>();
        T? Need<T>(string what, T? found) where T : class
        {
            if (found is null) missing.Add(what);
            return found;
        }

        Interface = Need("PlayerInterface", TypeOf("Meitou.Game.PlayerInterface", "MeitouClient"));
        KeyMap = TypeOf("Meitou.Game.Host.KeyMap", "MeitouClient");
        GlfwWindow = Need("GlfwWindow", TypeOf("Silk.NET.Windowing.Glfw.GlfwWindow", "Silk.NET.Windowing.Glfw"));
        GlfwKeyboard = Need("GlfwKeyboard", TypeOf("Silk.NET.Input.Glfw.GlfwKeyboard", "Silk.NET.Input.Glfw"));
        GlfwMouse = Need("GlfwMouse", TypeOf("Silk.NET.Input.Glfw.GlfwMouse", "Silk.NET.Input.Glfw"));
        MouseBase = Need("MouseImplementationBase", TypeOf("Silk.NET.Input.Internals.MouseImplementationBase", "Silk.NET.Input.Common"));
        InputPlatform = Need("GlfwInputPlatform", TypeOf("Silk.NET.Input.Glfw.GlfwInputPlatform", "Silk.NET.Input.Glfw"));

        DoEvents = GlfwWindow is null ? null : Need("GlfwWindow.DoEvents", GlfwWindow.GetMethod("DoEvents", Any, Type.EmptyTypes));
        CreateInput = InputPlatform is null ? null : Need("GlfwInputPlatform.CreateInput", AccessTools.Method(InputPlatform, "CreateInput"));
        IsKeyPressed = GlfwKeyboard is null ? null : Need("GlfwKeyboard.IsKeyPressed", AccessTools.Method(GlfwKeyboard, "IsKeyPressed"));
        PositionGetter = GlfwMouse is null ? null : Need("GlfwMouse.Position", AccessTools.PropertyGetter(GlfwMouse, "Position"));
        var arrangement = typeof(UiHost).GetNestedType("UiArrangement", BindingFlags.NonPublic);
        ArrangeContributions = Need("UiHost.ArrangeContributions", arrangement is null ? null : AccessTools.Method(typeof(UiHost), "ArrangeContributions",
            [typeof(UiMode), typeof(IReadOnlyDictionary<string, UiRect>), typeof(UiFrameContext), arrangement, typeof(List<UiControl>), typeof(bool)]));
        KeyDownField = GlfwKeyboard is null ? null : Need("GlfwKeyboard.KeyDown", AccessTools.Field(GlfwKeyboard, "KeyDown"));
        KeyUpField = GlfwKeyboard is null ? null : Need("GlfwKeyboard.KeyUp", AccessTools.Field(GlfwKeyboard, "KeyUp"));
        KeyCharField = GlfwKeyboard is null ? null : Need("GlfwKeyboard.KeyChar", AccessTools.Field(GlfwKeyboard, "KeyChar"));
        MouseMoveField = GlfwMouse is null ? null : Need("GlfwMouse.MouseMove", AccessTools.Field(GlfwMouse, "MouseMove"));
        ScrollField = GlfwMouse is null ? null : Need("GlfwMouse.Scroll", AccessTools.Field(GlfwMouse, "Scroll"));
        MouseDownField = MouseBase is null ? null : Need("Mouse.MouseDown", AccessTools.Field(MouseBase, "MouseDown"));
        MouseUpField = MouseBase is null ? null : Need("Mouse.MouseUp", AccessTools.Field(MouseBase, "MouseUp"));

        if (KeyMap?.GetProperty("SwapButtons", Any) is { GetMethod: { IsStatic: true } swap })
            SwapButtons = Expression.Lambda<Func<bool>>(Expression.Property(null, swap)).Compile();

        if (Interface is { } pi)
        {
            Steer = Need("PlayerInterface.Steer", AccessTools.Method(pi, "Steer"));
            FrameControls = AccessTools.Method(pi, "AddFrameControls");
            if (FrameControls?.GetParameters().FirstOrDefault()?.ParameterType != typeof(List<UiControl>)) FrameControls = null;
            if (FrameControls is null) missing.Add("PlayerInterface.AddFrameControls (the overlay above windows)");
            var fields = AccessTools.GetDeclaredFields(pi);
            // Meitou 0.28: the interface's session is the internal property Session of type ClientSession; a local game's is a WorldSession
            // (a multiplayer client's replica is not driven: Session reads null there, as before a world is loaded).
            var clientSession = AccessTools.Property(pi, "Session") is { } sp && sp.PropertyType == typeof(ClientSession) ? Getter<ClientSession?>(sp) : null;
            Session = Need("PlayerInterface.Session", clientSession is null ? null : new Func<object, WorldSession?>(ui => clientSession(ui) as WorldSession));
            Screens = Need("PlayerInterface.FaithfulScreens", Getter<MyGuiScreenHost?>(fields.FirstOrDefault(f => f.FieldType == typeof(MyGuiScreenHost))));
            SettingsOpen = Need("PlayerInterface.SettingsOpen", Read<bool>(pi, "SettingsOpen"));
            UiEditing = Need("PlayerInterface.UiEditing", Getter<bool>(AccessTools.Property(pi, "UiEditing")));
            ModalOpen = Need("PlayerInterface.ModalOpen", Getter<bool>(AccessTools.Property(pi, "ModalOpen")));
            TitleOpen = Need("PlayerInterface.TitleOpen", Getter<bool>(AccessTools.Property(pi, "TitleOpen")));
            BuildModeOn = Need("PlayerInterface.Build.BuildModeOn", Read<bool>(pi, "Build.BuildModeOn"));
            ContextMenuOpen = Need("PlayerInterface.ContextMenuWindow.ContextMenuOpen", Read<bool>(pi, "ContextMenuWindow.ContextMenuOpen"));
            UiVisible = Need("PlayerInterface.UiVisible", Getter<bool>(AccessTools.Property(pi, "UiVisible")));
            PointerOverUi = Read<bool>(pi, "PointerPanel.PointerOverUi");
            UiFrame = Need("PlayerInterface.UiFrame", Getter<IReadOnlyList<UiControl>>(AccessTools.Property(pi, "UiFrame")));
            if (AccessTools.Method(pi, "UiClickables") is { } clickables && clickables.GetParameters().Length == 0
                && typeof(IEnumerable<(string, UiControl)>).IsAssignableFrom(clickables.ReturnType))
                UiClickables = Call<IEnumerable<(string Screen, UiControl Control)>>(clickables);
            if (UiClickables is null) missing.Add("PlayerInterface.UiClickables (button snapping)");
            ExecuteUiAction = Need("PlayerInterface.ExecuteUiAction", Action2<string, string>(AccessTools.Method(pi, "ExecuteUiAction", [typeof(string), typeof(string)])));
            var follow = AccessTools.Property(pi, "Follow");
            GetFollow = Need("PlayerInterface.Follow", Getter<CharacterId?>(follow));
            SetFollow = Setter<CharacterId?>(follow);
            HoverTarget = Read<(CharacterId, Vector4)?>(pi, "PointerPanel.HoverTarget");
            ToggleBuildMode = CallVia(pi, "Build.ToggleBuildMode");
            BuildConfirm = CallVia(pi, "Build.BuildConfirm");
            BuildQueue = Read<System.Collections.ICollection?>(pi, "Build.BuildQueue");
            WallLine = Read<object?>(pi, "Build.WallLine");
            SlowModifier = Getter<bool>(AccessTools.Property(pi, "SlowModifier"));
            SetSlowModifier = Setter<bool>(AccessTools.Property(pi, "SlowModifier"));
            AltHeld = Read<bool>(pi, "AltHeld");
            Floor = Read<(Func<int> Get, Action<int> Step, Func<(int Min, int Max)> Bounds)?>(pi, "Floor");
            MapView = Read<UiMapView?>(pi, "WorldMap._mapView");
            MapViewport = Read<UiRect>(pi, "WorldMap._mapViewport");
            OverMap = Bind<Func<object, Vector2, bool>>(pi, "WorldMap.OverMap");
            KeyButton = Getter<object?>(AccessTools.Field(typeof(MyGuiScreenHost), "_keyButton"));
            SettingsMenu = TypeOf("Meitou.Game.SettingsMenu", "MeitouClient");
            if (SettingsMenu is { } settings)
            {
                SettingsDraw = settings.GetMethods(Any).FirstOrDefault(m => m.Name == "Draw" && m.GetParameters() is [{ ParameterType: var w }, { ParameterType: var h }, ..]
                    && w == typeof(int) && h == typeof(int));
                SettingsHits = AccessTools.Field(settings, "Hits");
                if (SettingsHits is not null && !typeof(System.Collections.IEnumerable).IsAssignableFrom(SettingsHits.FieldType)) SettingsHits = null;
                SettingsViewport = Read<UiRect>(settings, "Viewport");
                SettingsScrollTarget = Read<float>(settings, "ScrollTarget");
                SettingsMaxScroll = Read<float>(settings, "MaxScroll");
                SettingsScrollOffset = AccessTools.Field(settings, "ScrollOffset");
                if (SettingsScrollOffset?.FieldType != typeof(float)) SettingsScrollOffset = null;
                SettingsScroll = Bind<Func<object, float, bool>>(settings, "Scroll");
                if (AccessTools.Inner(settings, "Hit") is { } hit)
                {
                    HitBounds = Read<UiRect>(hit, "Bounds");
                    HitSlider = Read<object?>(hit, "Slider");
                    HitTrack = Read<UiRect?>(hit, "Track");
                }
            }
            UpdateMenuPause = Action0(AccessTools.Method(pi, "UpdateMenuPause", Type.EmptyTypes));
            if (TypeOf("Meitou.Game.Ui.TownPanel", "MeitouClient") is { } townPanel && AccessTools.Field(townPanel, "TownScreen") is { IsStatic: true } town
                && (town.IsLiteral ? town.GetRawConstantValue() : town.GetValue(null)) is string id)
            {
                TownScreen = id;
                TownScreenFromGame = true;
            }
            FindTargets(pi);
        }
        return missing;
    }

    /// <summary>
    /// The members behind the strip's second line, the follow camera and the pull toward people. Each is optional: without one, only that part is
    /// off (the line, Y's option for that kind of thing, the follow, the pull). Read against Meitou 0.23.1 (on PlayerInterface's parts).
    /// </summary>
    static void FindTargets(Type pi)
    {
        PointerName = Read<string>(pi, "PointerPanel.PointerName");
        PickAt = Bind<Func<object, Vector2, object?>>(pi, "Picking.PickAt");
        QuickOrder = Bind<Func<object, Vector2, object?>>(pi, "QuickOrder");
        PickContainer = Bind<Func<object, Vector2, object?>>(pi, "Furniture.PickContainer");
        PickDoor = Bind<Func<object, Vector2, object?>>(pi, "Furniture.PickDoor");
        PickCage = Bind<Func<object, Vector2, object?>>(pi, "Furniture.PickCageAt");
        PickBed = Bind<Func<object, Vector2, object?>>(pi, "Furniture.PickBed");
        PickRock = Bind<Func<object, Vector2, object?>>(pi, "Furniture.PickRock");
        PickSite = Bind<Func<object, Vector2, object?>>(pi, "Build.PickSite");
        CharacterVerbs = Bind<Func<object, CharacterSnapshot, List<(string Caption, Action Give)>>>(pi, "ContextMenuWindow.Verbs");
        ContainerVerbs = Bind<Func<object, object, List<(string Caption, Action Give)>>>(pi, "ContextMenuWindow.ContainerVerbs");
        DoorVerbs = Bind<Func<object, object, List<(string Caption, Action Give)>>>(pi, "ContextMenuWindow.DoorVerbs");
        CageVerbs = Bind<Func<object, object, List<(string Caption, Action Give)>>>(pi, "Furniture.CageVerbs");
        SiteVerbs = Bind<Func<object, object, List<(string Caption, Action Give)>>>(pi, "Build.SiteVerbs");
        Menu = Bind<Func<object, string, Vector2, List<(string Caption, Action Give)>, object?>>(pi, "ContextMenuWindow.Menu");
        MineRock = Bind<Action<object, IReadOnlyList<CharacterId>, object, bool>>(pi, "Furniture.MineRock");
        SiteName = Bind<Func<object, object, string>>(pi, "Build.SiteName");
        Machine = Bind<Func<object, string?, object?>>(pi, "Production.Machine");
        SomethingInsideAt = Bind<Func<object, Vector2, bool>>(pi, "Build.SomethingInsideAt");
        SiteIsObject = Bind<Func<object, object, bool>>(pi, "Build.SiteIsObject");
        PickBuilding = Bind<Func<object, Vector2, object?>>(pi, "BuildingSelection.PickBuilding");
        PickGroundItem = Bind<Func<object, Vector2, int?>>(pi, "GroundItemPicks.PickGroundItem");
        ItemName = Read<Func<string, string>?>(pi, "Build.BuildHost.ItemName");
        Selected = Bind<Func<object, IReadOnlyList<CharacterSnapshot>>>(pi, "Selected");
        SelectedIds = Bind<Func<object, IReadOnlyList<CharacterId>>>(pi, "SelectedIds");
        FollowSelected = CallVia(pi, "FollowSelected");
        CentreOn = Bind<Action<object, CharacterId, bool>>(pi, "CentreOn");
        Project = Bind<Func<object, Vector3, Vector2?>>(pi, "Project");
        Eye = Read<Vector3>(pi, "Eye");
        if (TypeOf("Meitou.Game.Ui.SquadAiTab", "MeitouClient") is { } squadAi && AccessTools.Field(squadAi, "AiTab") is { IsLiteral: true } ai
            && ai.GetRawConstantValue() is int last && last is > 0 and < 32)
        {
            OverviewTabs = last + 1;
            OverviewTabsFromGame = true;
        }
    }

    /// <summary>The members <see cref="FindTargets"/> could not find, for the hook check and the log.</summary>
    internal static IEnumerable<string> MissingTargets()
    {
        foreach (var (name, found) in new (string, object?)[]
                 {
                     ("PointerPanel.PointerName", PointerName), ("Picking.PickAt", PickAt), ("QuickOrder", QuickOrder),
                     ("Furniture.PickContainer", PickContainer), ("Furniture.PickDoor", PickDoor), ("Furniture.PickCageAt", PickCage),
                     ("Furniture.PickBed", PickBed), ("Furniture.PickRock", PickRock), ("Build.PickSite", PickSite),
                     ("ContextMenuWindow.Verbs", CharacterVerbs), ("ContextMenuWindow.ContainerVerbs", ContainerVerbs),
                     ("ContextMenuWindow.DoorVerbs", DoorVerbs), ("Furniture.CageVerbs", CageVerbs), ("Build.SiteVerbs", SiteVerbs),
                     ("ContextMenuWindow.Menu", Menu), ("Furniture.MineRock", MineRock), ("Build.SiteName", SiteName),
                     ("Build.BuildHost.ItemName", ItemName), ("Selected", Selected), ("SelectedIds", SelectedIds),
                     ("FollowSelected", FollowSelected), ("CentreOn", CentreOn), ("Project", Project), ("Eye", Eye),
                     ("Build.BuildConfirm", BuildConfirm), ("Build.BuildQueue", BuildQueue), ("Build.WallLine", WallLine),
                     ("SlowModifier", SlowModifier), ("SlowModifier setter", SetSlowModifier), ("AltHeld", AltHeld),
                     ("Production.Machine", Machine), ("Build.SomethingInsideAt", SomethingInsideAt), ("Build.SiteIsObject", SiteIsObject),
                     ("BuildingSelection.PickBuilding", PickBuilding), ("GroundItemPicks.PickGroundItem", PickGroundItem),
                     ("Floor", Floor), ("MyGuiScreenHost._keyButton", KeyButton), ("WorldMap._mapView", MapView),
                     ("WorldMap._mapViewport", MapViewport), ("WorldMap.OverMap", OverMap),
                     ("SettingsMenu.Draw", SettingsDraw), ("SettingsMenu.Hits", SettingsHits),
                     ("SettingsMenu.Viewport", SettingsViewport), ("SettingsMenu.ScrollTarget", SettingsScrollTarget),
                     ("SettingsMenu.MaxScroll", SettingsMaxScroll), ("SettingsMenu.ScrollOffset", SettingsScrollOffset),
                     ("SettingsMenu.Scroll", SettingsScroll), ("SettingsMenu.Hit.Bounds", HitBounds), ("SettingsMenu.Hit.Slider", HitSlider),
                     ("SettingsMenu.Hit.Track", HitTrack),
                 })
            if (found is null) yield return name;
    }

    /// <summary>
    /// <paramref name="path"/> ("Method" or "Part.Method") as a compiled call of the delegate type: the first delegate parameter is the interface, the
    /// rest are the method's own, converted to the method's types (object to a game type, a boxed tuple to the tuple), and the result converted to the
    /// delegate's (a game type to object). The method must be the only one of its name with that many parameters, so an overload added later is not
    /// called by mistake (the hook check then reports it missing). A method with more parameters counts when every extra one is optional (it is
    /// called with their defaults) and no method has the exact count: on 0.23.1 ContextMenuWindow.Menu's <c>offered</c> (null: the menu's own
    /// rows), and FurnitureUse.CageVerbs' and MineRock's <c>clicked</c> (false: the orders of a menu row, which is what the pad gives).
    /// </summary>
    internal static TDelegate? Bind<TDelegate>(Type type, string path) where TDelegate : Delegate
    {
        var invoke = typeof(TDelegate).GetMethod("Invoke")!;
        var parameters = invoke.GetParameters();
        int dot = path.LastIndexOf('.');
        List<MemberInfo>? chain = dot < 0 ? [] : Chain(type, path[..dot]);
        if (chain is null) return null;
        Type owner = chain.Count == 0 ? type : TypeOfMember(chain[^1]);
        string name = path[(dot + 1)..];
        int given = parameters.Length - 1;
        var named = owner.GetMethods(Any).Where(m => m.Name == name).ToList();
        var candidates = named.Where(m => m.GetParameters().Length == given).ToList();
        if (candidates.Count == 0)
            candidates = named.Where(m => m.GetParameters() is { } ps && ps.Length > given && ps.Skip(given).All(x => x.IsOptional)).ToList();
        if (candidates.Count != 1) return null;
        var method = candidates[0];
        try
        {
            var args = parameters.Select(p => Expression.Parameter(p.ParameterType)).ToArray();
            Expression at = Expression.Convert(args[0], type);
            foreach (var member in chain) at = Member(at, member);
            var own = method.GetParameters();
            var passed = own.Select((p, i) => i >= given ? DefaultOf(p)
                : args[i + 1].Type == p.ParameterType ? (Expression)args[i + 1] : Expression.Convert(args[i + 1], p.ParameterType));
            Expression call = Expression.Call(method.IsStatic ? null : at, method, passed);
            if (invoke.ReturnType != typeof(void) && call.Type != invoke.ReturnType) call = Expression.Convert(call, invoke.ReturnType);
            return Expression.Lambda<TDelegate>(call, args).Compile();
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return null; }
    }

    /// <summary>An optional parameter's default as an expression (a value type without a stored default: its zero).</summary>
    static Expression DefaultOf(ParameterInfo p)
    {
        if (!p.HasDefaultValue || p.DefaultValue is null or DBNull) return Expression.Default(p.ParameterType);
        var type = Nullable.GetUnderlyingType(p.ParameterType) ?? p.ParameterType;
        object value = type.IsEnum ? Enum.ToObject(type, p.DefaultValue) : p.DefaultValue;   // an enum default may come back as its number
        return Expression.Constant(value, p.ParameterType);
    }

    /// <summary>
    /// A type by name in its assembly. The assembly is loaded by name when the game has not loaded it yet: Silk.NET.Input.Glfw is loaded only when the
    /// input context is made, after the mods are initialised (found in a real run, 2026-11-08); loading it early gives the same assembly the game
    /// then uses (the mod's load context hands shipped names to the default one).
    /// </summary>
    static Type? TypeOf(string name, string assembly)
    {
        var found = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == assembly);
        if (found is null)
        {
            try { found = Assembly.Load(new AssemblyName(assembly)); }
            catch (Exception e) when (e is FileNotFoundException or FileLoadException or BadImageFormatException) { }
        }
        return found?.GetType(name);
    }

    /// <summary>
    /// <paramref name="path"/> read as <typeparamref name="T"/>: "Member", or "Part.Member" through a property or field of <paramref name="type"/>
    /// (the game creates its parts on first use, so a part is never null).
    /// </summary>
    internal static Func<object, T>? Read<T>(Type type, string path)
    {
        if (Chain(type, path) is not { } chain) return null;
        try
        {
            var o = Expression.Parameter(typeof(object));
            Expression at = Expression.Convert(o, type);
            foreach (var member in chain) at = Member(at, member);
            if (at.Type != typeof(T)) at = Expression.Convert(at, typeof(T));
            return Expression.Lambda<Func<object, T>>(at, o).Compile();
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return null; }
    }

    /// <summary><paramref name="path"/> ("Method" or "Part.Method", no parameters) as a call.</summary>
    static Action<object>? CallVia(Type type, string path)
    {
        int dot = path.LastIndexOf('.');
        List<MemberInfo>? chain = dot < 0 ? [] : Chain(type, path[..dot]);
        if (chain is null) return null;
        Type owner = chain.Count == 0 ? type : TypeOfMember(chain[^1]);
        if (AccessTools.Method(owner, path[(dot + 1)..], Type.EmptyTypes) is not { } method) return null;
        try
        {
            var o = Expression.Parameter(typeof(object));
            Expression at = Expression.Convert(o, type);
            foreach (var member in chain) at = Member(at, member);
            return Expression.Lambda<Action<object>>(Expression.Call(method.IsStatic ? null : at, method), o).Compile();
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return null; }
    }

    /// <summary>The members along a dotted path from <paramref name="type"/> (properties first, then fields); null when one is missing.</summary>
    static List<MemberInfo>? Chain(Type type, string path)
    {
        var chain = new List<MemberInfo>();
        Type at = type;
        foreach (string name in path.Split('.'))
        {
            MemberInfo? member = (MemberInfo?)AccessTools.Property(at, name) ?? AccessTools.Field(at, name);
            if (member is null) return null;
            chain.Add(member);
            at = TypeOfMember(member);
        }
        return chain;
    }

    static Type TypeOfMember(MemberInfo member) => member is PropertyInfo p ? p.PropertyType : ((FieldInfo)member).FieldType;

    static Expression Member(Expression target, MemberInfo member) => member switch
    {
        FieldInfo f => Expression.Field(f.IsStatic ? null : target, f),
        PropertyInfo { GetMethod: { } get } p => Expression.Property(get.IsStatic ? null : target, p),
        _ => throw new ArgumentException($"{member.Name} is not readable"),
    };

    internal static Func<object, T>? Getter<T>(MemberInfo? member)
    {
        if (member is null || member.DeclaringType is null) return null;
        try
        {
            var o = Expression.Parameter(typeof(object));
            Expression target = member is FieldInfo { IsStatic: true } or PropertyInfo { GetMethod.IsStatic: true } ? null! : Expression.Convert(o, member.DeclaringType);
            Expression read = member switch
            {
                FieldInfo f => Expression.Field(f.IsStatic ? null : target, f),
                PropertyInfo p when p.GetMethod is not null => Expression.Property(p.GetMethod.IsStatic ? null : target, p),
                _ => throw new ArgumentException("not readable"),
            };
            if (read.Type != typeof(T)) read = Expression.Convert(read, typeof(T));
            return Expression.Lambda<Func<object, T>>(read, o).Compile();
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return null; }
    }

    static Action<object, T>? Setter<T>(PropertyInfo? property)
    {
        if (property?.SetMethod is null || property.DeclaringType is null) return null;
        var o = Expression.Parameter(typeof(object));
        var v = Expression.Parameter(typeof(T));
        Expression value = property.PropertyType == typeof(T) ? v : Expression.Convert(v, property.PropertyType);
        return Expression.Lambda<Action<object, T>>(Expression.Assign(Expression.Property(Expression.Convert(o, property.DeclaringType), property), value), o, v).Compile();
    }

    static Func<object, T>? Call<T>(MethodInfo? method)
    {
        if (method is null || method.DeclaringType is null) return null;
        var o = Expression.Parameter(typeof(object));
        Expression call = Expression.Call(Expression.Convert(o, method.DeclaringType), method);
        if (call.Type != typeof(T)) call = Expression.Convert(call, typeof(T));
        return Expression.Lambda<Func<object, T>>(call, o).Compile();
    }

    static Action<object>? Action0(MethodInfo? method)
    {
        if (method is null || method.DeclaringType is null) return null;
        var o = Expression.Parameter(typeof(object));
        return Expression.Lambda<Action<object>>(Expression.Call(Expression.Convert(o, method.DeclaringType), method), o).Compile();
    }

    static Action<object, A, B>? Action2<A, B>(MethodInfo? method)
    {
        if (method is null || method.DeclaringType is null) return null;
        var o = Expression.Parameter(typeof(object));
        var a = Expression.Parameter(typeof(A));
        var b = Expression.Parameter(typeof(B));
        return Expression.Lambda<Action<object, A, B>>(Expression.Call(Expression.Convert(o, method.DeclaringType), method, a, b), o, a, b).Compile();
    }
}
