using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Gamepad.Core;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Production;

namespace Gamepad;

/// <summary>
/// What the strip's second line shows for the thing under the pointer: its name, RT's word there, Y's option, and how many more options the
/// game's menu (RT held) has. <see cref="OpensMenu"/>: RT's press opens that menu itself (a cage, another faction's locked door);
/// <see cref="NeedsAlt"/>: RT's word holds only with the highlight button held (picking a lock, stealing); <see cref="Select"/>: A's word (a
/// town building, which A selects); <see cref="Hint"/>: a note without a button ("select someone first").
/// </summary>
sealed record Offer(string Title, string? QuickWord, string? ExtraLabel, int More, string Key)
{
    public bool OpensMenu { get; init; }
    public bool NeedsAlt { get; init; }
    public string? Select { get; init; }
    public string? Hint { get; init; }
}

/// <summary>
/// The thing under the pointer and what can be done with it, read from the game's own lists (docs/design-2.0.md "How the target's options are
/// found", docs/design-2.1.md): the right button's pick says what it is, the game's pointer says what a quick right click does (RT's word), the
/// game's builder for that kind of thing gives its options (the rows of the game's menu), and Core/ContextChoice picks Y's. A building's own
/// rules (its function, finished or not) come from its machine; a plain building (house, wall, generator) is found by the game's own site pick;
/// a town building only has a name (Meitou gives it no orders). Nothing here gives an order except <see cref="GiveExtra"/>, which runs the
/// option's own action, as a click on its menu row does (with Shift set for a building's job). The game's press handlers are never called.
/// </summary>
static class Offers
{
    const string Part = "options for what is under the pointer";
    /// <summary>The offer is read again after this long even when the pointer stands still (a door opens, someone falls).</summary>
    const double Refresh = 0.15;
    const double MinInterval = 0.05;
    /// <summary>A town building's name is read at most this often (the game's building pick is a ray test over the level's buildings).</summary>
    const double TownPickEvery = 0.25;

    static Offer? current;
    /// <summary>The offer the strip showed this frame (the frame loop asks <see cref="Update"/> once a frame and draws its answer).</summary>
    static Offer? shown;
    static (string Caption, Action Give)? extra;
    static Vector2 readAt;
    static double readWhen = -1;
    static (bool Shift, bool Alt) readWith;
    /// <summary>Why there is no offer (for F10 > Gamepad: status).</summary>
    static string reason = "nothing read yet";
    static (Vector2 At, double When, object? Building) townPick = (default, -1, null);
    static readonly Dictionary<Type, PropertyInfo?> records = [], menuVerbs = [];

    public static Offer? Current => current;

    /// <summary>Once a frame: the offer under the pointer (framebuffer pixels), read again when the pointer moved or every <see cref="Refresh"/> s.</summary>
    public static Offer? Update(Vector2 pixels, bool wanted)
    {
        shown = ReadIfDue(pixels, wanted);
        return shown;
    }

    static Offer? ReadIfDue(Vector2 pixels, bool wanted)
    {
        if (!wanted || Health.IsOff(Part))
        {
            current = null;
            extra = null;
            readWhen = -1;
            reason = !wanted ? "not in the world" : "switched off after an error";
            return null;
        }
        // At most 20 reads a second while the pointer moves (each read is a few of the game's ray picks), and one every Refresh at rest; at once
        // when Shift or Alt changed (RT's word depends on them).
        double since = Frame.Now - readWhen;
        var with = Modifiers();
        if (readWhen >= 0 && with == readWith && (since < MinInterval || Vector2.DistanceSquared(pixels, readAt) < 1 && since < Refresh)) return current;
        Read(pixels);
        return current;
    }

    static (bool Shift, bool Alt) Modifiers() => Screen.Interface is { } pi
        ? (Link.SlowModifier?.Invoke(pi) == true, Link.AltHeld?.Invoke(pi) == true) : (false, false);

    /// <summary>
    /// Y: reads the thing under the pointer again and gives its extra option, only when it is still the one the strip showed (same thing, same
    /// option): a pointer that drifted onto someone else while Y was held gives nothing.
    /// </summary>
    public static bool GiveExtra(Vector2 pixels)
    {
        if (Health.IsOff(Part)) return false;
        var was = shown;
        Read(pixels);
        if (extra is not { } option || was is null || current is null || current.Key != was.Key || current.ExtraLabel != was.ExtraLabel)
        {
            if (was?.ExtraLabel is not null) Overlay.Toast("Y: the pointer moved off it. Point at it again.", 2);
            return false;
        }
        option.Give();
        return true;
    }

    public static string Describe() => current is { } o
        ? $"'{o.Title}': RT {(o.OpensMenu ? $"options ({o.More})" : o.QuickWord ?? "-")}{(o.NeedsAlt ? " (needs LS held)" : "")}, Y {o.ExtraLabel ?? "-"}, {o.More} more"
            + (o.Hint is { } hint ? $" ({hint})" : "")
        : $"nothing: {reason}";

    static void Read(Vector2 pixels)
    {
        readAt = pixels;
        readWhen = Frame.Now;
        readWith = Modifiers();
        current = null;
        extra = null;
        if (Screen.Interface is not { } pi) { reason = "no interface"; return; }
        try { (current, extra) = Build(pi, pixels); }
        catch (Exception e) when (e is not OutOfMemoryException) { Health.Error(Part, e); reason = "an error (see the log)"; }
    }

    static (Offer?, (string Caption, Action Give)?) None(string why)
    {
        reason = why;
        return (null, null);
    }

    static (Offer?, (string Caption, Action Give)?) Build(object pi, Vector2 p)
    {
        var selection = Link.Selected?.Invoke(pi) ?? [];
        var kind = KindAt(pi, p);
        if (selection.Count == 0) return Unselected(pi, p, kind);
        string? pointer = Link.PointerName?.Invoke(pi);
        if (pointer is "invalidmove") return None("the game's pointer says it cannot go there");
        var (shift, alt) = Modifiers();
        bool carriesSomeone = selection.Any(s => !s.Carrying.IsNone), carriesTarget = false, robot = false, shop = false;
        string title = "", key = kind.ToString();
        object? thing = null;   // the thing itself (its id or place), so Y gives only to the one the strip showed
        string[] refused = [];
        SiteFacts? site = null;
        string? hint = null;
        List<(string Caption, Action Give)>? options = null;
        switch (kind)
        {
            case TargetKind.Character:
                if (pointer is null or "arrow" or "hand") return None("one of your own people, standing (A selects them)");
                if (Link.QuickOrder?.Invoke(pi, p) is ITuple { Length: >= 2 } quick && quick[1] is CharacterId id
                    && Screen.Session?.CurrentSnapshot.Characters.FirstOrDefault(c => c.Id.Equals(id)) is { } target)
                {
                    title = target.Name;
                    key = $"{kind}:{id}";
                    carriesTarget = selection.Any(s => s.Carrying.Equals(id));
                    bool dead = target.Body is { Dead: true };
                    robot = target.Body is { NeedsRobotAid: true };
                    refused = ContextChoice.RefusedFor(target.IsPlayer, target.Down, dead, target.Asleep, target.Prison is not null);
                    if (ContextChoice.OffersFor(target.IsPlayer, target.Down, dead)) options = Link.CharacterVerbs?.Invoke(pi, target);
                }
                break;
            case TargetKind.Rock:
                if (Link.PickRock?.Invoke(pi, p) is { } rock && Link.MineRock is { } mine && Link.SelectedIds?.Invoke(pi) is { Count: > 0 } ids)
                {
                    title = NameOf(pi, rock) ?? "Rock";
                    thing = IdentityOf(rock);
                    options = [("Mine", () => mine(pi, ids, rock, false)), ("Add to jobs", () => mine(pi, ids, rock, true))];
                }
                break;
            case TargetKind.Container:
                if (Link.PickContainer?.Invoke(pi, p) is { } box)
                {
                    title = NameOf(pi, box) ?? "Container";
                    thing = IdentityOf(box);
                    options = Link.ContainerVerbs?.Invoke(pi, box);
                    shop = pointer == "scavenge" && IsShopChest(thing as string);
                }
                break;
            case TargetKind.Door:
                title = "Door";
                if (Link.PickDoor?.Invoke(pi, p) is { } door)
                {
                    thing = door is ITuple { Length: >= 1 } d && d[0] is { } leaf ? IdentityOf(leaf) : null;
                    options = Link.DoorVerbs?.Invoke(pi, door);
                }
                break;
            case TargetKind.Cage:
                title = "Cage";
                if (Link.PickCage?.Invoke(pi, p) is ITuple { Length: >= 1 } picked && picked[0] is { } cage)
                {
                    thing = IdentityOf(cage);
                    options = Link.CageVerbs?.Invoke(pi, cage);
                }
                break;
            case TargetKind.Site:
                if (Link.PickSite?.Invoke(pi, p) is BuildingSnapshot building)
                {
                    title = SiteTitle(pi, building);
                    thing = building.Id;
                    site = FactsOf(pi, building);
                    options = Link.SiteVerbs?.Invoke(pi, building);
                }
                break;
            case TargetKind.Bed:
                title = Link.PickBed?.Invoke(pi, p) is { } bed ? NameOf(pi, bed) ?? "Bed" : "Bed";
                break;
            case TargetKind.Seat: title = "Seat"; break;
            case TargetKind.Dummy: title = "Training dummy"; break;
            case TargetKind.GroundItem:
                (title, thing) = GroundItem(pi, p);
                break;
            case TargetKind.None:
                // A plain building of the player's (house, wall, gate, generator, battery, light): the game's pick gives nothing and its pointer is
                // the arrow, but holding RT opens its menu (Dismantle, the doors, Repair).
                if (PlainBuilding(pi, p) is { } plain)
                {
                    title = SiteTitle(pi, plain);
                    thing = plain.Id;
                    key = "Plain";
                    options = Link.SiteVerbs?.Invoke(pi, plain);
                    if (options is not { Count: > 0 }) return None($"'{title}' has no orders (nothing selected can use it)");
                    break;
                }
                return TownBuilding(pi, p) ?? None("nothing under the pointer");
        }

        if (title.Length == 0) return None($"{kind} under the pointer, but the game's pick for it found nothing");
        IReadOnlyList<(string Caption, Action Give)> list = options is { Count: > 0 } ? Sorted(pi, title, p, options) : [];
        var names = list.Select(v => v.Caption).ToList();
        var order = ContextChoice.QuickFor(new TargetFacts(pointer, kind, carriesTarget, carriesSomeone, alt, shift, robot, site, shop), names);
        int pick = ContextChoice.PickExtra(names, [.. order.Same, .. refused]);
        (string Caption, Action Give)? chosen = pick >= 0 ? list[pick] : null;
        string? label = chosen is { } c ? ContextChoice.Display(c.Caption) : null;
        bool job = false;
        // A building's job: Y gives RT's own option with Shift set (the game's Shift + right click), "Add to jobs" (a furnace has none).
        if (order.Job is { } jobVerb && order.JobLabel is { } jobLabel && Link.SetSlowModifier is not null
            && list.FirstOrDefault(v => ContextChoice.Name(v.Caption) == jobVerb) is { Give: { } give })
        {
            chosen = (jobLabel, () => WithShift(pi, give));
            label = jobLabel;
            job = true;
        }
        if (label is not null && label == order.Word) (chosen, label) = (null, null);   // RB held: RT already does it
        if (kind != TargetKind.Character) key = $"{key}:{title}:{thing}";
        if (order.Word is null && label is null && !order.OpensMenu && list.Count == 0 && hint is null)
            return None($"'{title}': no order the pad can name, and no options");
        int counted = (order.Word is not null && names.Any(n => order.Same.Contains(ContextChoice.Name(n))) ? 1 : 0) + (pick >= 0 && !job ? 1 : 0);
        int more = order.OpensMenu ? list.Count : Math.Max(0, list.Count - counted);
        reason = "";
        return (new Offer(title, order.Word, label, more, key) { OpensMenu = order.OpensMenu, NeedsAlt = order.NeedsAlt, Hint = hint }, chosen);
    }

    /// <summary>Nobody selected: the thing's name and "select someone first" (the game gives no order then); nothing over people (A selects them).</summary>
    static (Offer?, (string Caption, Action Give)?) Unselected(object pi, Vector2 p, TargetKind kind)
    {
        string? title = kind switch
        {
            TargetKind.Rock => Link.PickRock?.Invoke(pi, p) is { } rock ? NameOf(pi, rock) ?? "Rock" : null,
            TargetKind.Container => Link.PickContainer?.Invoke(pi, p) is { } box ? NameOf(pi, box) ?? "Container" : null,
            TargetKind.Site => Link.PickSite?.Invoke(pi, p) is BuildingSnapshot b ? SiteTitle(pi, b) : null,
            TargetKind.GroundItem => GroundItem(pi, p).Title is { Length: > 0 } item ? item : null,
            TargetKind.Door => "Door",
            TargetKind.Cage => "Cage",
            TargetKind.Bed => "Bed",
            TargetKind.Seat => "Seat",
            TargetKind.Dummy => "Training dummy",
            TargetKind.None => PlainBuilding(pi, p) is { } plain ? SiteTitle(pi, plain) : null,
            _ => null,
        };
        if (title is null)
            return kind == TargetKind.None && TownBuilding(pi, p) is { Item1: not null } town ? town : None("nobody selected");
        reason = "";
        return (new Offer(title, null, null, 0, $"Unselected:{kind}:{title}") { Hint = "select someone first" }, null);
    }

    /// <summary>A plain building of the player's under the pointer (the site pick finds it where the right button's pick finds nothing), as the
    /// game's own press decides: not when a person, an item, a chest, a door, a rock, a bed, a dummy or a seat inside it is under the pointer.</summary>
    static BuildingSnapshot? PlainBuilding(object pi, Vector2 p)
    {
        if (Link.PickSite?.Invoke(pi, p) is not BuildingSnapshot site) return null;
        if (Link.SiteIsObject?.Invoke(pi, site) == true) return null;   // a machine: the pick would have said Site
        if (Link.SomethingInsideAt?.Invoke(pi, p) == true) return null;
        return site;
    }

    /// <summary>
    /// A town building (not the player's) under the pointer: only its name and owner, and A to select it (keeping the people selected); Meitou
    /// gives town buildings no orders (game docs/game/ui-input.md: their machines have no window, pointer or order). Read at most every
    /// <see cref="TownPickEvery"/> s (the game's own building pick, which its hover outline uses too).
    /// </summary>
    static (Offer?, (string Caption, Action Give)?)? TownBuilding(object pi, Vector2 p)
    {
        if (Link.PickBuilding is not { } pickBuilding) return null;
        object? building;
        if (Frame.Now - townPick.When < TownPickEvery && Vector2.DistanceSquared(p, townPick.At) < 64) building = townPick.Building;
        else
        {
            building = pickBuilding(pi, p);
            townPick = (p, Frame.Now, building);
        }
        if (building is null) return null;
        var t = building.GetType();
        if (Prop(t, "SiteId")?.GetValue(building) is string { Length: > 0 }) return null;   // the player's own: the site pick's
        string name = Prop(t, "Name")?.GetValue(building) as string ?? "";
        if (name.Length == 0) return null;
        string title = Prop(t, "Owner")?.GetValue(building) is string { Length: > 0 } owner ? $"{name} ({owner})" : name;
        reason = "";
        return (new Offer(title, null, null, 0, $"Town:{title}:{Prop(t, "Instance")?.GetValue(building)}") { Select = "Select", Hint = "no orders here in Meitou" }, null);
    }

    static readonly Dictionary<(Type, string), PropertyInfo?> props = [];

    static PropertyInfo? Prop(Type t, string name)
    {
        if (!props.TryGetValue((t, name), out var p)) props[(t, name)] = p = t.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        return p;
    }

    /// <summary>A ground item's name (the label the game draws for it) and id, from the game's own item pick.</summary>
    static (string Title, object? Id) GroundItem(object pi, Vector2 p)
    {
        if (Link.PickGroundItem?.Invoke(pi, p) is { } id && Screen.Session?.CurrentSnapshot.GroundItems is { } items)
            foreach (var item in items)
                if (item.Id == id) return (item.Name.Length > 0 ? item.Name : "Item", id);
        return ("Item", null);
    }

    static string SiteTitle(object pi, BuildingSnapshot site) =>
        Link.SiteName?.Invoke(pi, site) is { Length: > 0 } name ? name : site.Name.Length > 0 ? site.Name : "Building";

    /// <summary>A site as ContextChoice.Site needs it: the building's state, and its machine's function (finished player buildings have one).</summary>
    static SiteFacts FactsOf(object pi, BuildingSnapshot b)
    {
        var m = Link.Machine?.Invoke(pi, b.Id) as MachineSnapshot;
        bool well = m is { Function: 1 } && (m.Record.Contains("well", StringComparison.OrdinalIgnoreCase) || b.Name.Contains("well", StringComparison.OrdinalIgnoreCase));
        return new SiteFacts(b.Complete, b.Destroyed, b.NeedsWork, b.LevelPlacement is not null, m?.Function ?? -1, m?.Operable == true,
            m?.IsAutomatic == true, m?.IsStorage == true, m?.Farm is not null, well);
    }

    /// <summary>An option given with the game's Shift set, as Shift + a click on its menu row gives it (a job instead of the order); then put back.</summary>
    static void WithShift(object pi, Action give)
    {
        bool before = Link.SlowModifier?.Invoke(pi) == true;
        Link.SetSlowModifier?.Invoke(pi, true);
        try { give(); }
        finally { Link.SetSlowModifier?.Invoke(pi, before); }
    }

    /// <summary>The right button's pick under the pixel, by its kind's name.</summary>
    static TargetKind KindAt(object pi, Vector2 p) =>
        Link.PickAt?.Invoke(pi, p) is ITuple { Length: >= 1 } t && t[0] is Enum kind && Enum.TryParse(kind.ToString(), out TargetKind k) ? k : TargetKind.None;

    /// <summary>The options as the game's menu would list them (its order, an animals-only selection keeps only its orders); as given without it.</summary>
    static IReadOnlyList<(string Caption, Action Give)> Sorted(object pi, string title, Vector2 p, List<(string Caption, Action Give)> options)
    {
        if (Link.Menu is not { } menu) return options;
        if (menu(pi, title, p, options) is not { } built) return [];   // none left (an animal's selection)
        var property = Cached(menuVerbs, built.GetType(), "Verbs");
        return property?.GetValue(built) as IReadOnlyList<(string Caption, Action Give)> ?? options;
    }

    static readonly Dictionary<Type, PropertyInfo?> ids = [], places = [];
    static readonly Dictionary<string, (bool Shop, double When)> shopChests = [];

    /// <summary>
    /// Whether the container is a shop's counter that asks for Alt (<see cref="Link.ShopOf"/>: the simulation's rule for a quick right click there),
    /// remembered for 10 s per container. False when it cannot be told (the world changed while it was read).
    /// </summary>
    static bool IsShopChest(string? id)
    {
        if (id is null || Screen.Session?.World is not { } world) return false;
        if (shopChests.TryGetValue(id, out var known) && Frame.Now - known.When < 10) return known.Shop;
        bool shop;
        try { shop = world.Fixtures.Find(id) is { } fixture && Link.ShopOf(world, fixture); }
        catch (Exception e) when (e is not OutOfMemoryException) { return known.Shop; }
        if (shopChests.Count > 256) shopChests.Clear();
        shopChests[id] = (shop, Frame.Now);
        return shop;
    }

    /// <summary>What tells one thing from another of its kind: its Id, else its place (a rock has no id), else nothing.</summary>
    static object? IdentityOf(object thing) =>
        Cached(ids, thing.GetType(), "Id")?.GetValue(thing) ?? Cached(places, thing.GetType(), "Position")?.GetValue(thing);

    /// <summary>An item's display name from its record (the game's item names), or null.</summary>
    static string? NameOf(object pi, object thing)
    {
        if (Cached(records, thing.GetType(), "Record")?.GetValue(thing) is not string record || record.Length == 0) return null;
        try { return Link.ItemName?.Invoke(pi)?.Invoke(record) is { Length: > 0 } name ? name : record; }
        catch (NullReferenceException) { return record; }   // no build host yet
    }

    static PropertyInfo? Cached(Dictionary<Type, PropertyInfo?> cache, Type type, string name)
    {
        if (!cache.TryGetValue(type, out var property)) cache[type] = property = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        return property;
    }
}

/// <summary>Which stances the lead selected character has on (the game's order toggles), for lighting them on the strip.</summary>
static class Stances
{
    static readonly Dictionary<string, string> OrderNames = new()
    {
        [Actions.OrderBlock] = "Block", [Actions.OrderHold] = "Hold", [Actions.OrderPassive] = "Passive", [Actions.OrderRanged] = "Ranged",
        [Actions.OrderSneak] = "Sneak", [Actions.OrderTaunt] = "Taunt", [Actions.OrderJobs] = "Jobs",
    };

    public static bool On(string action)
    {
        if (!OrderNames.TryGetValue(action, out string? name) || Screen.Interface is not { } pi) return false;
        try
        {
            if (Link.Selected?.Invoke(pi) is not { Count: > 0 } selected) return false;
            Enum orders = selected[0].Orders;
            return Enum.TryParse(orders.GetType(), name, out object? flag) && flag is Enum f && Convert.ToUInt64(f) != 0 && orders.HasFlag(f);
        }
        catch (Exception e) when (e is not OutOfMemoryException) { Health.Error("lighting the stances", e); return false; }
    }
}
