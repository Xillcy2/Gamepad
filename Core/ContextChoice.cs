using System.Globalization;

namespace Gamepad.Core;

/// <summary>What is under the pointer, as the game's own right-button pick names it (WorldPicking.Picked).</summary>
public enum TargetKind { None, Character, GroundItem, Container, Door, Rock, Site, Bed, Cage, Dummy, Seat }

/// <summary>
/// The words and choices behind the strip's second line, from what the game says about the thing under the pointer: RT's word (from the game's own
/// pointer, which is what a quick right click there does) and the one extra option Y gives (from the game's own option list for that thing).
/// Pure: Game/Offers.cs reads the game and asks these.
/// </summary>
public static class ContextChoice
{
    /// <summary>
    /// The options Y may give, best first: everyday things a player does to what they point at. Anything not listed (Attack Unprovoked, Attack
    /// All, Kidnap, Steal, Stealth KO, Dismantle, Throw out, Smash, an option a newer game adds) stays in the game's menu, so one press of Y never
    /// starts a fight or a crime (nor do Pick Lock, Unlock Shackles, Set Free or Attack Target, which are crimes or fights on someone else's
    /// lock, slave, prisoner or person); so do Follow and Bodyguard, which every townsperson offers and nobody wants on a button, and Escape, which
    /// breaks your own prisoner out of a cage (a crime unless the sentence is served). Loot is RT's word on a container (another faction's container
    /// is stolen from by the menu's Loot), so Y never offers it there. "Put in" (a carried person into a cage) comes before the cage's Lock, so an
    /// empty cage offers it while someone is carried. The names are the game's own option names (ContextMenuWindow's labels, English: the menu
    /// translates them when it draws them).
    /// </summary>
    public static readonly string[] Allowed =
    [
        "Pick Up", "Put Down", "Put in Bed", "Put in", "Loot", "First Aid", "Splint Injuries", "Repairs", "Add to jobs",
        "Unlock", "Open", "Close", "Lock", "Talk To", "Trade",
        "Sleep", "Use", "Repair", "Stand Up", "Training", "Man Turret",
        "Auto-Haul", "Corpse Disposal", "Inventory",
        "Close Doors", "Open Doors", "Lock Doors", "Unlock Doors",
    ];

    /// <summary>A site's own orders: RT gives one of them (or its job), so Y never offers them as its extra option.</summary>
    public static readonly string[] SiteOrders = ["Use", "Auto-Haul", "Training", "Man Turret", "Inventory", "Build", "Repair"];

    /// <summary>
    /// RT's word for the game's pointer over a target, and the option names in the target's list that are the same order (so Y does not repeat
    /// RT). Null word: the pointer says nothing a word can tell (the plain arrow, an unknown pointer).
    /// </summary>
    /// <param name="pointer">The game's pointer name (PointerView.PointerName: mine, lift, search, med, attk, talk ...).</param>
    /// <param name="kind">What is under the pointer.</param>
    /// <param name="carriesTarget">A selected character carries the person under the pointer (lift then puts them down).</param>
    /// <param name="carriesSomeone">The lead selected character carries someone (a bed then takes them).</param>
    /// <param name="options">The target's option names (a door's says whether it is open: Open or Close).</param>
    public static (string? Word, string[] Same) Quick(string? pointer, TargetKind kind, bool carriesTarget, bool carriesSomeone, IReadOnlyList<string> options) =>
        pointer switch
        {
            "talk" or "s_talk" => ("Talk", ["Talk To"]),
            "attk" => ("Attack", ["Attack Target"]),
            "med" => ("First aid", ["First Aid", "Repairs"]),
            "lift" => carriesTarget ? ("Put down", ["Put Down"]) : ("Pick up", ["Pick Up"]),
            "search" or "scavenge" => kind == TargetKind.Character ? ("Loot", ["Loot", "Inventory", "Trade"]) : ("Open", ["Loot", "Inventory", "Trade", "Open"]),
            "knockout" => ("Knock out", ["Stealth KO"]),
            // Another faction's locked door opens the game's menu on the press itself (no quick order to name).
            "lockpick" => kind == TargetKind.Door ? (null, ["Pick Lock"]) : ("Pick lock", ["Pick Lock"]),
            // The player's own locked door: a quick right click walks there and says "It's locked", so RT has no word and Y offers Unlock.
            "lock" => (null, []),
            "door" => options.Any(o => Name(o) == "Close") ? ("Close", ["Close"]) : ("Open", ["Open"]),
            "spanner" => ("Repair", ["Repair"]),
            "use" => kind switch
            {
                TargetKind.Bed => carriesSomeone ? ("Put in bed", ["Put in Bed"]) : ("Sleep", ["Sleep"]),
                TargetKind.Seat => ("Sit", ["Use"]),
                TargetKind.Dummy => ("Train", ["Training"]),
                TargetKind.Cage => (null, []),   // a cage opens the game's menu on the press itself (no quick order to name)
                _ => ("Use", ["Use"]),
            },
            "mine" => ("Mine", ["Mine"]),
            "build" => ("Build", ["Build"]),
            "pick_item" => ("Pick up", ["Pick Up"]),
            "steal" => ("Steal", ["Steal"]),
            _ => (null, []),
        };

    /// <summary>
    /// RT's word for the thing under the pointer, with what the game's own rules say a quick right click does there: Alt held or not (picking a
    /// lock, stealing), Shift held or not (a job instead of the order), a robot (repaired, not given first aid), a building's function, and the
    /// targets where the press itself opens the game's menu.
    /// </summary>
    public static QuickOrder QuickFor(in TargetFacts t, IReadOnlyList<string> options)
    {
        if (t.Kind == TargetKind.Site && t.Site is { } site)
        {
            var (word, job, jobLabel) = Site(site, t.Shift);
            return new QuickOrder(word, SiteOrders, Job: job, JobLabel: jobLabel);
        }
        // Another faction's locked door and any cage open the game's menu on the press (unless Shift is held at the press).
        if (!t.Shift && (t.Kind == TargetKind.Cage || t.Kind == TargetKind.Door && t.Pointer == "lockpick"))
            return new QuickOrder(null, t.Kind == TargetKind.Door ? ["Pick Lock"] : [], OpensMenu: true);
        var (w, same) = Quick(t.Pointer, t.Kind, t.CarriesTarget, t.CarriesSomeone, options);
        if (t.Pointer == "med" && t.Robot) w = "Repair";
        if (t.Shift && t.Kind is TargetKind.Rock or TargetKind.Seat or TargetKind.Dummy && w is not null) w = "Add to jobs";
        // A shop's stock chest (another faction's, unlocked): taking from it is stealing, and the game does it only with Alt held; without Alt it
        // walks there and says "Hold down the ALT key to steal items" (PlayerSystem.OpenContainerInput).
        bool shopChest = t.Shop && t.Kind == TargetKind.Container && t.Pointer == "scavenge";
        if (shopChest) w = "Steal";
        // Picking another faction's lock, stealing a ground item and stealing from a shop's chest need Alt held (the pad's highlight button):
        // without it the game only walks there and says so.
        bool needsAlt = t.Pointer == "steal" || t.Pointer == "lockpick" && t.Kind == TargetKind.Container || shopChest;
        // Loot on a container is RT's own order or a theft (the menu's Loot opens another faction's chest with Alt: stealing), so Y never gives it,
        // also while the game's pointer has not caught up (after a window closes it stays the arrow until the pointer moves, found in a run).
        if (t.Kind == TargetKind.Container && !same.Contains("Loot")) same = [.. same, "Loot"];
        return new QuickOrder(w, same, NeedsAlt: needsAlt && !t.Alt);
    }

    /// <summary>
    /// A site's quick right click, in the game's order (BuildMode.SiteRelease): with Shift, a job on a finished machine, store, turret, dummy or
    /// chair; else building or repairing what needs work; operating it (a dummy trains, a chair seats, an automatic machine is hauled for once);
    /// manning a turret; opening a store or furnace; a plain building only walks there (no word). <c>Job</c> is the option whose closure gives
    /// the job when Shift is set (Y's "Add to jobs"), with its label; none for a furnace.
    /// </summary>
    public static (string? Word, string? Job, string? JobLabel) Site(in SiteFacts s, bool shift)
    {
        bool construction = s.NeedsWork && !(s.Bought && s.Destroyed);
        bool operates = s.Operable || s.Function is 7 or 17 or 24;
        bool shiftJob = s.Complete && (operates || s.Storage || s.Function == 12);
        string? jobVerb = !s.Complete || construction && !shiftJob ? (construction ? s.Complete || s.Destroyed ? "Repair" : "Build" : null)
            : s.Function == 12 ? "Man Turret"
            : s.Function == 7 ? "Training"
            : s.Function is 17 or 24 ? "Use"
            : s.Operable ? s.Automatic ? "Auto-Haul" : "Use"
            : s.Storage ? "Inventory"
            : null;
        string? jobLabel = jobVerb is "Repair" ? "Repair job" : jobVerb is "Build" ? "Build job" : jobVerb is null ? null : "Add to jobs";
        if (shift && shiftJob) return ("Add to jobs", null, null);
        if (construction)
        {
            string order = s.Complete || s.Destroyed ? "Repair" : "Build";
            return (shift ? $"{order} + job" : order, shift ? null : order, shift ? null : $"{order} job");
        }
        string? word = s.Function == 7 ? "Train"
            : s.Function is 17 or 24 ? "Sit"
            : s.Operable && s.Automatic ? "Haul"
            : s.Operable && s.Farm ? "Farm"
            : s.Operable && s.Function is 1 or 27 && !s.Well ? "Mine"
            : s.Operable ? "Use"
            : s.Function == 12 ? "Man turret"
            : s.Storage || s.Function == 14 ? "Open"
            : null;
        return (word, shift ? null : jobVerb, shift ? null : jobLabel);
    }

    /// <summary>
    /// The option Y gives: the index in <paramref name="options"/> of the best <see cref="Allowed"/> one that is not RT's own order; -1 when none.
    /// </summary>
    public static int PickExtra(IReadOnlyList<string> options, IReadOnlyCollection<string> sameAsQuick)
    {
        int best = -1, bestRank = int.MaxValue;
        for (int i = 0; i < options.Count; i++)
        {
            string name = Name(options[i]);
            if (sameAsQuick.Contains(name)) continue;
            int rank = Array.IndexOf(Allowed, name);
            if (rank >= 0 && rank < bestRank) (best, bestRank) = (i, rank);
        }
        return best;
    }

    /// <summary>
    /// The options Y must not give for this person, though allowed elsewhere: Loot on anyone awake or asleep (a pickpocket: only the down and the
    /// dead are looted), Pick Up on anyone not down (the game offers it on awake friends: noise on every townsperson), a sleeper or a prisoner
    /// who is not the player's (a kidnapping or a jail break). The player's own people are
    /// never refused.
    /// </summary>
    public static string[] RefusedFor(bool isPlayer, bool down, bool dead, bool asleep, bool imprisoned)
    {
        if (isPlayer) return [];
        var refused = new List<string>();
        if (!dead && (!down || asleep)) refused.Add("Loot");
        if (!dead && (!down || asleep || imprisoned)) refused.Add("Pick Up");
        return [.. refused];
    }

    /// <summary>Whether a person gets options on Y at all: not the player's own standing people (pointing at them is for selecting).</summary>
    public static bool OffersFor(bool isPlayer, bool down, bool dead) => !isPlayer || down || dead;

    /// <summary>An option's name without the chance the game appends after a tab ("Pick Lock\t0.45").</summary>
    public static string Name(string option) => option.IndexOf('\t') is var tab and >= 0 ? option[..tab] : option;

    /// <summary>An option as the strip shows it: its name, and its chance when it has one (the game writes it in percent: "Pick Lock\t45" is "Pick Lock 45%").</summary>
    public static string Display(string option)
    {
        int tab = option.IndexOf('\t');
        if (tab < 0) return option;
        return float.TryParse(option.AsSpan(tab + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float chance)
            ? string.Create(CultureInfo.InvariantCulture, $"{option[..tab]} {Math.Clamp(MathF.Round(chance), 0, 100):0}%")
            : option[..tab];
    }
}

/// <summary>A site as the game's rules for it need it (BuildingSnapshot and its MachineSnapshot): plain values, so the words can be tested.</summary>
public readonly record struct SiteFacts(bool Complete, bool Destroyed, bool NeedsWork, bool Bought, int Function = -1, bool Operable = false,
    bool Automatic = false, bool Storage = false, bool Farm = false, bool Well = false);

/// <summary>
/// What is under the pointer as RT's word needs it: the game's pointer, the kind, and the states that change what a quick click does. <c>Shop</c>:
/// the container is another faction's shop counter, which a quick click steals from only with Alt (Link.ShopOf, the game's rule).
/// </summary>
public readonly record struct TargetFacts(string? Pointer, TargetKind Kind, bool CarriesTarget = false, bool CarriesSomeone = false, bool Alt = false,
    bool Shift = false, bool Robot = false, SiteFacts? Site = null, bool Shop = false);

/// <summary>
/// RT's word and what it means for Y: the options that are RT's own order (never Y's), whether the word needs the highlight button (Alt) held to
/// be true, whether the press opens the game's menu itself, and a site's job (the option that gives it with Shift set, and Y's label for it).
/// </summary>
public readonly record struct QuickOrder(string? Word, string[] Same, bool NeedsAlt = false, bool OpensMenu = false, string? Job = null, string? JobLabel = null);
