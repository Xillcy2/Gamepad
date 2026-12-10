using System.Numerics;
using Gamepad.Core;

namespace Gamepad.Tests;

public class ShapingTests
{
    [Fact]
    public void Inside_the_dead_zone_is_still()
    {
        Assert.Equal(Vector2.Zero, Stick.Shape(new(0.1f, 0.05f), 0.15f));
        Assert.Equal(Vector2.Zero, Stick.Shape(new(float.NaN, 0), 0.15f));
    }

    [Fact]
    public void Past_the_dead_zone_starts_at_zero_and_keeps_the_direction()
    {
        var just = Stick.Shape(new(0.16f, 0), 0.15f);
        Assert.InRange(just.Length(), 0.001f, 0.02f);
        var diagonal = Stick.Shape(new(0.5f, 0.5f), 0.15f);
        Assert.Equal(diagonal.X, diagonal.Y, 4);
    }

    [Fact]
    public void Beyond_the_outer_edge_is_full_tilt()
    {
        Assert.Equal(1f, Stick.Shape(new(1, 0), 0.15f).Length(), 4);
        Assert.Equal(1f, Stick.Shape(new(0.96f, 0), 0.15f).Length(), 4);
    }

    [Fact]
    public void The_curve_slows_small_moves()
    {
        Assert.Equal(0.25f, Stick.Curve(new(0.5f, 0), 2).Length(), 4);
        Assert.Equal(1f, Stick.Curve(new(1, 0), 2).Length(), 4);
        Assert.Equal(Vector2.Zero, Stick.Curve(Vector2.Zero, 2));
    }

    [Fact]
    public void A_stick_as_a_d_pad_picks_the_main_direction()
    {
        Assert.Equal(PadButton.DRight, Stick.Direction(new(0.8f, 0.3f), 0.5f));
        Assert.Equal(PadButton.DUp, Stick.Direction(new(0.2f, -0.9f), 0.5f));
        Assert.Null(Stick.Direction(new(0.3f, 0), 0.5f));
    }

    [Fact]
    public void A_trigger_needs_to_rest_once_before_it_counts()
    {
        var gate = new TriggerGate();
        Assert.False(gate.Update(0.5f));   // a DirectInput trigger that reads half until moved
        Assert.False(gate.Update(0.9f));
        Assert.False(gate.Update(0.05f));  // at rest: armed
        Assert.True(gate.Update(0.6f));
    }

    [Fact]
    public void A_trigger_lets_go_only_below_the_release_point()
    {
        var gate = new TriggerGate();
        gate.Update(0);
        Assert.False(gate.Update(0.45f));
        Assert.True(gate.Update(0.5f));
        Assert.True(gate.Update(0.35f));    // between release (0.3) and press (0.5): still down
        Assert.False(gate.Update(0.25f));
        Assert.False(gate.Update(0.45f));   // and up again needs the press point
    }
}

public class MagnetTests
{
    static readonly List<(Vector2 Feet, Vector2 Head)> OnePerson = [(new(500, 400), new(500, 330))];

    [Fact]
    public void A_pointer_at_rest_is_never_moved() =>
        Assert.Equal(Vector2.Zero, Magnet.Pull(new(480, 380), Vector2.Zero, 0.3f, OnePerson, 54, 1));

    [Fact]
    public void A_move_toward_a_person_bends_onto_them_by_at_most_its_own_length_times_the_strength()
    {
        var move = new Vector2(4, 4);
        var bent = Magnet.Pull(new(470, 340), move, 0.4f, OnePerson, 54, 0.5f);
        Assert.True(bent.X > move.X, "toward the body line");
        Assert.True(Vector2.Distance(bent, move) <= move.Length() * 0.5f + 1e-3f);
    }

    [Fact]
    public void A_move_away_is_never_held_back()
    {
        var move = new Vector2(-4, 0);
        Assert.Equal(move, Magnet.Pull(new(495, 360), move, 0.4f, OnePerson, 54, 1));
    }

    [Fact]
    public void Far_people_a_full_sweep_and_strength_zero_do_nothing()
    {
        var move = new Vector2(4, 0);
        Assert.Equal(move, Magnet.Pull(new(300, 360), move, 0.4f, OnePerson, 54, 1));      // 196 px away
        Assert.Equal(move, Magnet.Pull(new(470, 360), move, 0.95f, OnePerson, 54, 1));     // sweeping
        Assert.Equal(move, Magnet.Pull(new(470, 360), move, 0.4f, OnePerson, 54, 0));      // off
    }

    [Fact]
    public void The_nearest_point_of_a_body_line_is_on_it()
    {
        Assert.Equal(new Vector2(500, 360), Magnet.Closest(new(500, 400), new(500, 330), new(450, 360)));
        Assert.Equal(new Vector2(500, 330), Magnet.Closest(new(500, 400), new(500, 330), new(500, 100)));
    }
}

public class ContextChoiceTests
{
    [Fact]
    public void A_rock_mines_on_RT_and_adds_to_jobs_on_Y()
    {
        string[] options = ["Mine", "Add to jobs"];
        var (word, same) = ContextChoice.Quick("mine", TargetKind.Rock, false, false, options);
        Assert.Equal("Mine", word);
        Assert.Equal(1, ContextChoice.PickExtra(options, same));
    }

    [Fact]
    public void A_downed_stranger_is_looted_on_RT_and_picked_up_on_Y()
    {
        string[] options = ["First Aid", "Loot", "Pick Up", "Stealth KO"];
        var (word, same) = ContextChoice.Quick("search", TargetKind.Character, false, false, options);
        Assert.Equal("Loot", word);
        Assert.Equal("Pick Up", options[ContextChoice.PickExtra(options, same)]);
    }

    [Fact]
    public void A_carried_person_is_put_down_on_RT()
    {
        var (word, _) = ContextChoice.Quick("lift", TargetKind.Character, carriesTarget: true, carriesSomeone: true, ["Put Down", "Loot"]);
        Assert.Equal("Put down", word);
    }

    [Fact]
    public void A_bed_takes_the_carried_person_or_is_slept_in()
    {
        Assert.Equal("Put in bed", ContextChoice.Quick("use", TargetKind.Bed, false, true, []).Word);
        Assert.Equal("Sleep", ContextChoice.Quick("use", TargetKind.Bed, false, false, []).Word);
    }

    [Fact]
    public void A_door_says_whether_it_opens_or_closes()
    {
        Assert.Equal("Close", ContextChoice.Quick("door", TargetKind.Door, false, false, ["Lock", "Close"]).Word);
        Assert.Equal("Open", ContextChoice.Quick("door", TargetKind.Door, false, false, ["Lock", "Open"]).Word);
    }

    [Fact]
    public void Y_never_starts_a_fight_or_a_crime()
    {
        // A neutral stranger: the only options left besides talking are hostile ones, which stay in the game's menu.
        string[] options = ["Talk To", "Attack Unprovoked", "Stealth KO", "Kidnap", "Steal"];
        var (_, same) = ContextChoice.Quick("talk", TargetKind.Character, false, false, options);
        Assert.Equal(-1, ContextChoice.PickExtra(options, same));
        Assert.Equal(-1, ContextChoice.PickExtra(["Dismantle", "Throw out of town", "Attack All", "Some new order"], []));
        Assert.Equal(-1, ContextChoice.PickExtra(["Follow", "Bodyguard"], []));
        // A shop's chest: Loot there is theft, and it is RT's word, so never Y's.
        string[] chest = ["Loot", "Use Tools"];
        var (_, sameChest) = ContextChoice.Quick("scavenge", TargetKind.Container, false, false, chest);
        Assert.Equal(-1, ContextChoice.PickExtra(chest, sameChest));
    }

    [Fact]
    public void Y_does_not_repeat_RT()
    {
        string[] options = ["Loot", "Pick Up"];
        Assert.Equal(1, ContextChoice.PickExtra(options, ["Loot"]));
        Assert.Equal(-1, ContextChoice.PickExtra(["Loot"], ["Loot"]));
    }

    [Fact]
    public void Chances_are_read_and_shown_as_percentages()
    {
        Assert.Equal("Pick Lock", ContextChoice.Name("Pick Lock\t45"));
        Assert.Equal("Pick Lock 45%", ContextChoice.Display("Pick Lock\t45"));   // the game writes the chance in percent
        Assert.Equal(-1, ContextChoice.PickExtra(["Pick Lock\t30"], []));          // picking someone's lock stays in the menu
        Assert.Equal("Loot", ContextChoice.Display("Loot"));
    }

    [Fact]
    public void Y_never_pickpockets_kidnaps_a_sleeper_or_breaks_out_a_prisoner()
    {
        string[] options = ["Loot", "Pick Up", "Talk To"];
        // An awake stranger, a sleeper, a prisoner in someone's cage: none of Loot or Pick Up.
        Assert.Equal("Talk To", options[ContextChoice.PickExtra(options, ContextChoice.RefusedFor(false, false, false, false, false))]);
        Assert.Equal("Talk To", options[ContextChoice.PickExtra(options, ContextChoice.RefusedFor(false, true, false, true, false))]);
        Assert.Equal("Loot", options[ContextChoice.PickExtra(options, ContextChoice.RefusedFor(false, true, false, false, true))]);
        // A downed stranger and the dead are fair game; the player's own people are never refused.
        Assert.Equal("Pick Up", options[ContextChoice.PickExtra(options, ContextChoice.RefusedFor(false, true, false, false, false))]);
        Assert.Empty(ContextChoice.RefusedFor(true, false, false, true, true));
        Assert.Empty(ContextChoice.RefusedFor(false, false, true, false, true));
        Assert.Equal(-1, ContextChoice.PickExtra(["Unlock Shackles", "Set Free", "Attack Target"], []));
    }

    [Fact]
    public void Where_a_tap_opens_the_menu_RT_names_nothing()
    {
        Assert.Null(ContextChoice.Quick("use", TargetKind.Cage, false, false, []).Word);
        Assert.Null(ContextChoice.Quick("lockpick", TargetKind.Door, false, false, []).Word);
        Assert.Equal("Pick lock", ContextChoice.Quick("lockpick", TargetKind.Container, false, false, []).Word);
    }

    [Fact]
    public void Own_standing_people_get_no_options_but_downed_ones_and_others_do()
    {
        Assert.False(ContextChoice.OffersFor(isPlayer: true, down: false, dead: false));
        Assert.True(ContextChoice.OffersFor(isPlayer: true, down: true, dead: false));
        Assert.True(ContextChoice.OffersFor(isPlayer: false, down: false, dead: false));
    }

    [Fact]
    public void An_unknown_pointer_has_no_word() => Assert.Null(ContextChoice.Quick("arrow", TargetKind.None, false, false, []).Word);

    [Fact]
    public void Every_kind_matches_the_games_pick_names()
    {
        string[] game = ["None", "Character", "GroundItem", "Container", "Door", "Rock", "Site", "Bed", "Cage", "Dummy", "Seat"];
        Assert.Equal(game, Enum.GetNames<TargetKind>());
    }
}

public class SnapTests
{
    static readonly List<Box> Grid =
    [
        new(100, 100, 50, 30), new(200, 100, 50, 30), new(300, 100, 50, 30),
        new(100, 200, 50, 30), new(200, 200, 50, 30), new(300, 200, 50, 30),
    ];

    [Fact]
    public void Right_goes_to_the_next_in_the_row_not_the_nearer_diagonal()
    {
        var from = Grid[0].Centre;
        Assert.Equal(1, Snap.Choose(from, Snap.Unit(PadButton.DRight), Grid));
    }

    [Fact]
    public void Down_goes_to_the_one_below()
    {
        Assert.Equal(4, Snap.Choose(Grid[1].Centre, Snap.Unit(PadButton.DDown), Grid));
    }

    [Fact]
    public void Nothing_that_way_gives_nothing()
    {
        Assert.Equal(-1, Snap.Choose(Grid[2].Centre, Snap.Unit(PadButton.DRight), Grid));
        Assert.Equal(-1, Snap.Choose(Grid[0].Centre, Snap.Unit(PadButton.DUp), Grid));
    }

    [Fact]
    public void From_empty_space_the_nearest_ahead_is_chosen()
    {
        Assert.Equal(0, Snap.Choose(new(20, 115), Snap.Unit(PadButton.DRight), Grid));
    }
}
