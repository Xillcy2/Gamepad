using System.Numerics;
using Gamepad.Core;

namespace Gamepad.Tests;

/// <summary>The mapper driven with plain frames: a clock in seconds, one frame each 1/60 s unless a test moves the clock itself.</summary>
public class MapperTests
{
    readonly Mapper m = new();
    double now;
    const float Dt = 1 / 60f;
    ScreenFacts screen;

    static PadFrame Pad(PadButton b = PadButton.None, Vector2 left = default, Vector2 right = default, float lt = 0, float rt = 0) =>
        new(true, PadKind.Xbox, "Test pad", b, left, right, lt, rt);

    MapResult Step(PadFrame f, PadMode mode = PadMode.World, double advance = Dt)
    {
        now += advance;
        return m.Update(f, mode, screen, now, (float)advance);
    }

    static List<string> Acts(MapResult r) => [.. r.Acts.Select(a => $"{a.Phase} {a.Action}")];

    [Fact]
    public void A_is_the_left_mouse_button_held_for_as_long_as_it_is()
    {
        Assert.Equal(["Begin click"], Acts(Step(Pad(PadButton.A))));
        Assert.Empty(Acts(Step(Pad(PadButton.A))));
        Assert.Equal(["End click"], Acts(Step(Pad())));
    }

    [Fact]
    public void A_quick_press_gives_the_tap_on_release()
    {
        Assert.Empty(Acts(Step(Pad(PadButton.X))));
        Assert.Equal(["Do pause"], Acts(Step(Pad())));
    }

    [Fact]
    public void A_held_press_gives_the_hold_once_and_nothing_on_release()
    {
        Step(Pad(PadButton.X));
        Assert.Equal(["Do speed.next"], Acts(Step(Pad(PadButton.X), advance: 0.4)));
        Assert.Empty(Acts(Step(Pad(PadButton.X), advance: 0.4)));
        Assert.Empty(Acts(Step(Pad())));
    }

    [Fact]
    public void A_press_with_no_hold_acts_at_once()
    {
        Assert.Equal(["Do stop"], Acts(Step(Pad(PadButton.DDown))));
    }

    [Fact]
    public void A_held_action_ends_with_its_control_even_after_the_mode_changed()
    {
        Assert.Equal(["Begin click"], Acts(Step(Pad(PadButton.A), PadMode.World)));
        Assert.Equal(["End click"], Acts(Step(Pad(), PadMode.Window)));
    }

    [Fact]
    public void The_right_trigger_is_the_order_button_with_hysteresis()
    {
        Step(Pad());   // the trigger at rest arms it
        Assert.Equal(["Begin command"], Acts(Step(Pad(rt: 0.9f))));
        Assert.Empty(Acts(Step(Pad(rt: 0.4f))));
        Assert.Equal(["End command"], Acts(Step(Pad(rt: 0.1f))));
    }

    [Fact]
    public void RB_holds_shift()
    {
        Assert.Equal(["Begin shift"], Acts(Step(Pad(PadButton.RB))));
        Assert.Equal(["End shift"], Acts(Step(Pad())));
    }

    [Fact]
    public void The_right_stick_pans_and_with_LB_turns_and_zooms()
    {
        var r = Step(Pad(right: new(0, -1)));
        Assert.True(r.Camera.Pan.Y > 0.9f);
        Assert.Equal(0, r.Camera.Zoom);
        Step(Pad(PadButton.LB));
        r = Step(Pad(PadButton.LB, right: new(1, -1)));
        Assert.Equal(Vector2.Zero, r.Camera.Pan);
        Assert.True(r.Camera.Turn > 0.5f);
        Assert.True(r.Camera.Zoom > 0.5f);
        Assert.True(r.CameraLayer);
    }

    [Fact]
    public void LB_and_the_d_pad_tilt_the_camera_without_an_action()
    {
        Step(Pad(PadButton.LB));
        var r = Step(Pad(PadButton.LB | PadButton.DUp));
        Assert.Empty(r.Acts);
        Assert.Equal(1, r.Camera.Tilt);
        r = Step(Pad(PadButton.LB | PadButton.DDown));
        Assert.Equal(-1, r.Camera.Tilt);
    }

    [Fact]
    public void The_left_stick_moves_the_pointer_by_screen_heights()
    {
        m.Settings = m.Settings with { PointerSpeed = 1.2f, PointerCurve = 2 };
        var r = Step(Pad(left: new(1, 0)), advance: 0.1);
        Assert.Equal(0.12f, r.Pointer.X, 3);
        Assert.Equal(0, r.Pointer.Y, 3);
    }

    [Fact]
    public void The_pointer_slows_over_a_target_but_not_at_full_tilt()
    {
        screen = new ScreenFacts { OverTarget = true };
        var slow = Step(Pad(left: new(0.6f, 0)), advance: 0.1).Pointer.X;
        screen = default;
        var normal = Step(Pad(left: new(0.6f, 0)), advance: 0.1).Pointer.X;
        Assert.Equal(normal * m.Settings.TargetSlowdown, slow, 4);
        screen = new ScreenFacts { OverTarget = true };
        var full = Step(Pad(left: new(1, 0)), advance: 0.1).Pointer.X;
        Assert.Equal(m.Settings.PointerSpeed * 0.1f, full, 3);
    }

    [Fact]
    public void Pointer_on_the_right_stick_swaps_the_sticks()
    {
        m.Settings = m.Settings with { PointerOnRight = true };
        var r = Step(Pad(left: new(0, -1), right: new(1, 0)), advance: 0.1);
        Assert.True(r.Pointer.X > 0);
        Assert.True(r.Camera.Pan.Y > 0.9f);
    }

    [Fact]
    public void In_a_window_the_other_stick_scrolls_in_whole_notches()
    {
        int total = 0;
        for (int i = 0; i < 60; i++) total += Step(Pad(right: new(0, -1)), PadMode.Window).Scroll;
        Assert.InRange(total, 8, 11);   // about 10 notches in a second at full tilt
        int down = 0;
        for (int i = 0; i < 30; i++) down += Step(Pad(right: new(0, 1)), PadMode.Window).Scroll;
        Assert.True(down < 0);
    }

    [Fact]
    public void In_a_window_the_d_pad_jumps_and_repeats_while_held()
    {
        Assert.Equal(["Do snap.right"], Acts(Step(Pad(PadButton.DRight), PadMode.Window)));
        Assert.Empty(Acts(Step(Pad(PadButton.DRight), PadMode.Window, 0.2)));
        Assert.Equal(["Do snap.right"], Acts(Step(Pad(PadButton.DRight), PadMode.Window, 0.25)));
        Assert.Equal(["Do snap.right"], Acts(Step(Pad(PadButton.DRight), PadMode.Window, 0.13)));
        Assert.Empty(Acts(Step(Pad(), PadMode.Window)));
    }

    [Fact]
    public void LT_holds_the_stances_and_the_face_buttons_and_d_pad_give_them()
    {
        Step(Pad());
        var r = Step(Pad(lt: 1));
        Assert.True(r.Stances);
        Assert.Empty(Acts(r));
        Assert.Equal(["Do order.block"], Acts(Step(Pad(PadButton.A, lt: 1))));      // not a click
        Assert.Empty(Acts(Step(Pad(lt: 1))));
        Assert.Equal(["Do order.sneak"], Acts(Step(Pad(PadButton.DUp, lt: 1))));    // not the squad
        Step(Pad(lt: 1));
        r = Step(Pad());
        Assert.False(r.Stances);
        Assert.Equal(["Begin click"], Acts(Step(Pad(PadButton.A))));                 // LT let go: A selects again
    }

    [Fact]
    public void The_stances_strip_lists_the_eight_stances_only()
    {
        var prompts = m.Prompts(PadMode.World, Overlays.Stances).ToList();
        Assert.Equal(Layout.StanceControls, prompts.Select(p => p.Control).ToArray());
        Assert.Equal(Layout.DefaultStances.Select(s => s.Action).ToArray(), prompts.Select(p => p.Tap).ToArray());
    }

    [Fact]
    public void Over_something_with_options_Y_gives_its_option_and_held_still_the_stats()
    {
        screen = new ScreenFacts { Context = true };
        Step(Pad(PadButton.Y));
        Assert.Equal(["Do context"], Acts(Step(Pad())));
        Step(Pad(PadButton.Y));
        Assert.Equal(["Do stats"], Acts(Step(Pad(PadButton.Y), advance: 0.4)));
        Step(Pad());
        screen = new ScreenFacts();
        Step(Pad(PadButton.Y));
        Assert.Equal(["Do inventory"], Acts(Step(Pad())));
    }

    [Fact]
    public void The_options_layer_is_the_worlds_only_and_X_never_changes()
    {
        screen = new ScreenFacts { Context = true };
        Assert.Equal(["Do inventory"], Acts(Step(Pad(PadButton.Y), PadMode.Window)));   // a window's Y has no hold: at once
        Step(Pad(), PadMode.Window);
        Step(Pad(PadButton.X));
        Assert.Equal(["Do pause"], Acts(Step(Pad())));
    }

    [Fact]
    public void Over_a_window_with_tabs_the_bumpers_flip_them()
    {
        screen = new ScreenFacts { Tabs = true, OverWindow = true };
        Assert.Equal(["Do tab.prev"], Acts(Step(Pad(PadButton.LB), PadMode.Window)));
        Step(Pad(), PadMode.Window);
        Step(Pad(PadButton.RB), PadMode.Window);
        Assert.Equal(["Do tab.next"], Acts(Step(Pad(), PadMode.Window)));   // on the release: RB held is Shift (the Squads tab's swap)
        screen = new ScreenFacts { OverWindow = true };
        Assert.Equal(["Begin shift"], Acts(Step(Pad(PadButton.RB), PadMode.Window)));   // no tabs: RB is Shift (a whole stack)
    }

    [Fact]
    public void D_pad_up_selects_the_whole_squad_and_held_the_next_squad()
    {
        Step(Pad(PadButton.DUp));
        Assert.Equal(["Do squad.all"], Acts(Step(Pad())));
        Step(Pad(PadButton.DUp));
        Assert.Equal(["Do squad.next"], Acts(Step(Pad(PadButton.DUp), advance: 0.4)));
    }

    [Fact]
    public void Holding_View_opens_build_mode_and_the_right_stick_press_follows()
    {
        Step(Pad(PadButton.View));
        Assert.Equal(["Do build"], Acts(Step(Pad(PadButton.View), advance: 0.4)));
        Step(Pad());
        Assert.Equal(["Do char.follow"], Acts(Step(Pad(PadButton.RS))));
    }

    [Fact]
    public void The_pointer_tilt_is_reported_for_the_pull()
    {
        var r = Step(Pad(left: new(0.6f, 0)));
        Assert.InRange(r.PointerTilt, 0.4f, 0.6f);
        Assert.Equal(0, Step(Pad()).PointerTilt);
    }

    [Fact]
    public void A_quick_View_opens_the_map()
    {
        Step(Pad(PadButton.View));
        Assert.Equal(["Do map"], Acts(Step(Pad())));
    }

    [Fact]
    public void A_lost_pad_lets_go_of_everything_held()
    {
        Step(Pad());
        Step(Pad(PadButton.A | PadButton.RB, rt: 1));
        var acts = Acts(m.Update(PadFrame.None, PadMode.World, screen, now += Dt, Dt));
        Assert.Contains("End click", acts);
        Assert.Contains("End shift", acts);
        Assert.Contains("End command", acts);
    }

    [Fact]
    public void Typing_moves_the_highlight_types_and_deletes()
    {
        var r = Step(Pad(), PadMode.Typing);
        Assert.NotNull(r.Keyboard);
        Step(Pad(PadButton.DRight), PadMode.Typing);       // q -> w
        Step(Pad(), PadMode.Typing);
        r = Step(Pad(PadButton.A), PadMode.Typing);
        Assert.Equal(['w'], r.Typed);
        Step(Pad(), PadMode.Typing);
        Assert.Equal(["Begin osk.back"], Acts(Step(Pad(PadButton.B), PadMode.Typing)));
        Assert.Equal(["End osk.back"], Acts(Step(Pad(), PadMode.Typing)));
        Assert.Equal([' '], Step(Pad(PadButton.X), PadMode.Typing).Typed);
    }

    [Fact]
    public void Shift_on_the_keyboard_types_one_capital()
    {
        Step(Pad(), PadMode.Typing);
        Step(Pad(PadButton.Y), PadMode.Typing);
        Step(Pad(), PadMode.Typing);
        Assert.Equal(['Q'], Step(Pad(PadButton.A), PadMode.Typing).Typed);
        Step(Pad(), PadMode.Typing);
        Assert.Equal(['q'], Step(Pad(PadButton.A), PadMode.Typing).Typed);
    }

    [Fact]
    public void Done_closes_the_keyboard_and_tells_the_actuator()
    {
        Step(Pad(), PadMode.Typing);
        var r = Step(Pad(PadButton.View), PadMode.Typing);
        Assert.Equal(["Do osk.done"], Acts(r));
        Assert.False(m.KeyboardOpen);
    }

    [Fact]
    public void The_stick_moves_the_keyboard_highlight_with_repeat()
    {
        Step(Pad(), PadMode.Typing);
        Assert.Equal(0, m.Keyboard.Column);
        Step(Pad(left: new(1, 0)), PadMode.Typing);
        Assert.Equal(1, m.Keyboard.Column);
        Step(Pad(left: new(1, 0)), PadMode.Typing, 0.2);
        Assert.Equal(1, m.Keyboard.Column);
        Step(Pad(left: new(1, 0)), PadMode.Typing, 0.25);
        Assert.Equal(2, m.Keyboard.Column);
    }

    [Fact]
    public void Leaving_typing_closes_the_keyboard()
    {
        Step(Pad(), PadMode.Typing);
        Assert.True(m.KeyboardOpen);
        Assert.Null(Step(Pad(), PadMode.Window).Keyboard);
        Assert.False(m.KeyboardOpen);
    }

    [Fact]
    public void A_mouse_click_on_a_key_types_it()
    {
        Step(Pad(), PadMode.Typing);
        var acts = new List<Act>();
        var typed = new List<char>();
        m.PressKey(2, 0, acts, typed);
        Assert.Equal(['a'], typed);
        m.PressKey(4, 3, acts, typed);   // Delete
        Assert.Equal(Actions.KeyBack, acts.Single().Action);
    }

    [Fact]
    public void Build_mode_holds_the_build_keys()
    {
        Assert.Equal(["Begin build.rotright"], Acts(Step(Pad(PadButton.DRight), PadMode.Build)));
        Assert.Equal(["End build.rotright"], Acts(Step(Pad(), PadMode.Build)));
        Assert.Equal(["Do build.confirm"], Acts(Step(Pad(PadButton.X), PadMode.Build)));   // X builds the plan (2.0 sent the place key)
    }

    [Fact]
    public void The_prompts_follow_the_mode()
    {
        var world = m.Prompts(PadMode.World, false).Select(p => p.Control).ToList();
        Assert.Equal(PadButton.A, world[0]);
        Assert.Contains(PadButton.LT, world);
        Assert.Contains(PadButton.RS, world);
        var window = m.Prompts(PadMode.Window, false).ToList();
        Assert.DoesNotContain(window, p => p.Control == PadButton.LT);
        Assert.Contains(window, p => p.Control == PadButton.B && p.Tap == Actions.Close);
    }
}
