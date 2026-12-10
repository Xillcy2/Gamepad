using Gamepad.Core;

namespace Gamepad.Tests;

/// <summary>2.1: RT's word and Y's option for buildings, cages, doors, locks, stealing, robots and Shift (the game's rules, docs/design-2.1.md).</summary>
public class ContextTargetsTests
{
    static SiteFacts Finished(int function, bool operable = false, bool automatic = false, bool storage = false, bool farm = false, bool well = false) =>
        new(Complete: true, Destroyed: false, NeedsWork: false, Bought: false, function, operable, automatic, storage, farm, well);

    [Fact]
    public void A_machine_is_used_on_RT_and_added_to_jobs_on_Y()
    {
        Assert.Equal(("Use", "Use", "Add to jobs"), ContextChoice.Site(Finished(4, operable: true), shift: false));          // a refinery
        Assert.Equal(("Haul", "Auto-Haul", "Add to jobs"), ContextChoice.Site(Finished(4, operable: true, automatic: true), false));
        Assert.Equal(("Mine", "Use", "Add to jobs"), ContextChoice.Site(Finished(1, operable: true), false));                  // a mine
        Assert.Equal(("Use", "Use", "Add to jobs"), ContextChoice.Site(Finished(1, operable: true, well: true), false));        // a well, not "Mine"
        Assert.Equal(("Farm", "Use", "Add to jobs"), ContextChoice.Site(Finished(1, operable: true, farm: true), false));
    }

    [Fact]
    public void Stores_turrets_dummies_and_chairs_get_their_own_words()
    {
        Assert.Equal(("Open", "Inventory", "Add to jobs"), ContextChoice.Site(Finished(13, storage: true), false));
        Assert.Equal(("Man turret", "Man Turret", "Add to jobs"), ContextChoice.Site(Finished(12), false));
        Assert.Equal(("Train", "Training", "Add to jobs"), ContextChoice.Site(Finished(7), false));
        Assert.Equal(("Sit", "Use", "Add to jobs"), ContextChoice.Site(Finished(17), false));
    }

    [Fact]
    public void A_furnace_opens_and_has_no_job()
    {
        Assert.Equal(("Open", null, null), ContextChoice.Site(Finished(14), false));
        Assert.Equal(("Open", null, null), ContextChoice.Site(Finished(14), true));
    }

    [Fact]
    public void Sites_that_need_work_are_built_or_repaired_and_Y_adds_the_job()
    {
        var unfinished = new SiteFacts(Complete: false, Destroyed: false, NeedsWork: true, Bought: false);
        Assert.Equal(("Build", "Build", "Build job"), ContextChoice.Site(unfinished, false));
        Assert.Equal(("Build + job", null, null), ContextChoice.Site(unfinished, true));
        var damaged = Finished(4, operable: true) with { NeedsWork = true };
        Assert.Equal(("Repair", "Repair", "Repair job"), ContextChoice.Site(damaged, false));
        // Shift on a finished machine is the game's operate job even when it is damaged (its first rule).
        Assert.Equal(("Add to jobs", null, null), ContextChoice.Site(damaged, true));
        var destroyed = new SiteFacts(Complete: false, Destroyed: true, NeedsWork: true, Bought: false);
        Assert.Equal("Repair", ContextChoice.Site(destroyed, false).Word);
    }

    [Fact]
    public void A_plain_building_has_no_quick_word_and_Y_takes_its_doors()
    {
        Assert.Null(ContextChoice.Site(Finished(-1), false).Word);
        string[] house = ["Dismantle", "Open Doors", "Lock Doors"];
        Assert.Equal("Open Doors", house[ContextChoice.PickExtra(house, ContextChoice.SiteOrders)]);
        string[] open = ["Dismantle", "Close Doors", "Lock Doors"];
        Assert.Equal("Close Doors", open[ContextChoice.PickExtra(open, ContextChoice.SiteOrders)]);
        Assert.Equal(-1, ContextChoice.PickExtra(["Dismantle", "Cancel Construction"], ContextChoice.SiteOrders));
    }

    [Fact]
    public void A_sites_own_orders_are_never_Y()
    {
        var order = ContextChoice.QuickFor(new TargetFacts("use", TargetKind.Site, Site: Finished(4, operable: true, automatic: true)), ["Auto-Haul", "Dismantle"]);
        Assert.Equal("Haul", order.Word);
        Assert.Equal(-1, ContextChoice.PickExtra(["Auto-Haul", "Dismantle"], order.Same));
        Assert.Equal("Auto-Haul", order.Job);
    }

    [Fact]
    public void Where_the_press_opens_the_menu_RT_says_options()
    {
        var cage = ContextChoice.QuickFor(new TargetFacts("use", TargetKind.Cage), ["Lock", "Put in"]);
        Assert.True(cage.OpensMenu);
        Assert.Null(cage.Word);
        var door = ContextChoice.QuickFor(new TargetFacts("lockpick", TargetKind.Door), ["Pick Lock\t40", "Smash"]);
        Assert.True(door.OpensMenu);
        Assert.False(ContextChoice.QuickFor(new TargetFacts("lockpick", TargetKind.Door, Shift: true), []).OpensMenu);   // Shift at the press: no menu
    }

    [Fact]
    public void Picking_a_lock_and_stealing_say_they_need_the_highlight_button()
    {
        var box = ContextChoice.QuickFor(new TargetFacts("lockpick", TargetKind.Container), []);
        Assert.Equal("Pick lock", box.Word);
        Assert.True(box.NeedsAlt);
        Assert.False(ContextChoice.QuickFor(new TargetFacts("lockpick", TargetKind.Container, Alt: true), []).NeedsAlt);
        Assert.True(ContextChoice.QuickFor(new TargetFacts("steal", TargetKind.GroundItem), []).NeedsAlt);
        Assert.False(ContextChoice.QuickFor(new TargetFacts("pick_item", TargetKind.GroundItem), []).NeedsAlt);
    }

    [Fact]
    public void A_shops_chest_is_stolen_from_and_needs_the_highlight_button_other_chests_open()
    {
        string[] options = ["Loot", "Use Tools"];
        var shop = ContextChoice.QuickFor(new TargetFacts("scavenge", TargetKind.Container, Shop: true), options);
        Assert.Equal("Steal", shop.Word);
        Assert.True(shop.NeedsAlt);
        Assert.Contains("Loot", shop.Same);   // Y never offers the theft
        var held = ContextChoice.QuickFor(new TargetFacts("scavenge", TargetKind.Container, Alt: true, Shop: true), options);
        Assert.Equal("Steal", held.Word);
        Assert.False(held.NeedsAlt);
        // Another faction's chest that is no shop's opens without Alt; the player's own chest ("search") is never a shop's in the game's rule.
        var other = ContextChoice.QuickFor(new TargetFacts("scavenge", TargetKind.Container), options);
        Assert.Equal("Open", other.Word);
        Assert.False(other.NeedsAlt);
        Assert.Equal("Open", ContextChoice.QuickFor(new TargetFacts("search", TargetKind.Container, Shop: true), options).Word);
    }

    [Fact]
    public void Y_never_loots_a_container_even_before_the_games_pointer_catches_up()
    {
        // Right after a window closes the game's pointer is still the arrow: RT has no word, and Y must not turn into the menu's Loot (a theft).
        var stale = ContextChoice.QuickFor(new TargetFacts("arrow", TargetKind.Container), ["Loot"]);
        Assert.Null(stale.Word);
        Assert.Equal(-1, ContextChoice.PickExtra(["Loot"], stale.Same));
    }

    [Fact]
    public void A_robot_is_repaired_and_Shift_turns_rocks_seats_and_dummies_into_jobs()
    {
        Assert.Equal("Repair", ContextChoice.QuickFor(new TargetFacts("med", TargetKind.Character, Robot: true), []).Word);
        Assert.Equal("First aid", ContextChoice.QuickFor(new TargetFacts("med", TargetKind.Character), []).Word);
        Assert.Equal("Add to jobs", ContextChoice.QuickFor(new TargetFacts("mine", TargetKind.Rock, Shift: true), []).Word);
        Assert.Equal("Add to jobs", ContextChoice.QuickFor(new TargetFacts("use", TargetKind.Seat, Shift: true), []).Word);
        Assert.Equal("Sleep", ContextChoice.QuickFor(new TargetFacts("use", TargetKind.Bed, Shift: true), []).Word);   // a bed has no job
    }

    [Fact]
    public void Your_own_locked_door_offers_Unlock_on_Y()
    {
        string[] options = ["Unlock", "Use Tools", "Use Strength", "Smash"];
        var order = ContextChoice.QuickFor(new TargetFacts("lock", TargetKind.Door), options);
        Assert.Null(order.Word);   // a quick click only walks there: "It's locked."
        Assert.Equal("Unlock", options[ContextChoice.PickExtra(options, order.Same)]);
    }

    [Fact]
    public void Y_never_breaks_out_a_prisoner_or_climbs_into_a_cage_and_puts_in_before_locking()
    {
        Assert.DoesNotContain("Escape", ContextChoice.Allowed);
        Assert.DoesNotContain("Get in", ContextChoice.Allowed);
        string[] cage = ["Lock", "Put in"];
        Assert.Equal("Put in", cage[ContextChoice.PickExtra(cage, [])]);
    }
}
