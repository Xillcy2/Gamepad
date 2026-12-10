using System.Numerics;
using Gamepad.Core;

namespace Gamepad.Tests;

/// <summary>2.1: build mode keeps the plan (confirm, done, a guarded cancel), the screen layers (build window, HUD, saves), floors, pause in windows.</summary>
public class BuildAndLayersTests
{
    readonly Mapper m = new();
    double now;
    ScreenFacts screen;

    static PadFrame Pad(PadButton b = PadButton.None, Vector2 right = default) => new(true, PadKind.Xbox, "Test pad", b, default, right, 0, 0);

    MapResult Step(PadFrame f, PadMode mode, double advance = 1 / 60.0)
    {
        now += advance;
        return m.Update(f, mode, screen, now, (float)Math.Min(advance, 0.1));
    }

    static List<string> Acts(MapResult r) => [.. r.Acts.Select(a => $"{a.Phase} {a.Action}")];

    [Fact]
    public void In_build_mode_X_confirms_and_holding_View_is_done()
    {
        Assert.Equal(["Do build.confirm"], Acts(Step(Pad(PadButton.X), PadMode.Build)));
        Step(Pad(), PadMode.Build);
        Step(Pad(PadButton.View), PadMode.Build);
        Assert.Equal(["Do build.exit"], Acts(Step(Pad(PadButton.View), PadMode.Build, 0.4)));
    }

    [Fact]
    public void A_slow_B_still_undoes_only_a_long_hold_cancels_all()
    {
        Step(Pad(PadButton.B), PadMode.Build);
        var waiting = Step(Pad(PadButton.B), PadMode.Build, 0.5);   // past the hold time, short of the long hold
        Assert.Empty(waiting.Acts);
        Assert.Equal((PadButton.B, Actions.BuildCancel), waiting.LongHoldPending);
        Assert.Equal(["Do build.undo"], Acts(Step(Pad(), PadMode.Build)));   // let go at 0.5 s: an undo, nothing thrown away

        Step(Pad(PadButton.B), PadMode.Build);
        Step(Pad(PadButton.B), PadMode.Build, 0.5);
        Assert.Equal(["Do build.cancel"], Acts(Step(Pad(PadButton.B), PadMode.Build, 0.6)));
        Assert.Empty(Acts(Step(Pad(), PadMode.Build)));
    }

    [Fact]
    public void A_hold_whose_time_passed_during_a_stalled_frame_is_still_a_hold()
    {
        Step(Pad(PadButton.View), PadMode.World);
        Assert.Equal(["Do build"], Acts(Step(Pad(), PadMode.World, 0.6)));   // let go in the frame after a 0.6 s stall: the hold (build mode), not the map
        Step(Pad(PadButton.View), PadMode.World);
        Assert.Equal(["Do map"], Acts(Step(Pad(), PadMode.World, 0.2)));
    }

    [Fact]
    public void The_long_hold_is_never_shorter_than_the_hold_time()
    {
        m.Settings = new MapperSettings { HoldSeconds = 0.8f, LongHoldSeconds = 0.5f };
        Step(Pad(PadButton.B), PadMode.Build);
        Assert.Empty(Acts(Step(Pad(PadButton.B), PadMode.Build, 0.6)));
        Assert.Equal(["Do build.cancel"], Acts(Step(Pad(PadButton.B), PadMode.Build, 0.3)));
    }

    [Fact]
    public void Over_the_build_window_B_undoes_X_confirms_and_Y_jumps_back()
    {
        screen = new ScreenFacts { BuildMode = true, OverWindow = true, BuildWindow = true };
        Step(Pad(), PadMode.Window);
        Assert.Equal(Overlays.BuildWindow, m.OverlayOf(PadMode.Window) & Overlays.BuildWindow);
        var l = m.Layout;
        Assert.Equal(new Slot(Actions.BuildUndo, Actions.BuildCancel), l.Lookup(PadMode.Window, Overlays.BuildWindow, PadButton.B));
        Assert.Equal(Actions.BuildConfirm, l.Lookup(PadMode.Window, Overlays.BuildWindow, PadButton.X).Tap);
        Assert.Equal(Actions.BuildJump, l.Lookup(PadMode.Window, Overlays.BuildWindow, PadButton.Y).Tap);
        Assert.Equal(Actions.Click, l.Lookup(PadMode.Window, Overlays.BuildWindow, PadButton.A).Tap);
        // Any other window: B closes, X pauses.
        Assert.Equal(Actions.Close, l.Lookup(PadMode.Window, Overlays.None, PadButton.B).Tap);
        Assert.Equal(new Slot(Actions.Pause, Actions.SpeedNext), l.Lookup(PadMode.Window, Overlays.None, PadButton.X));
    }

    [Fact]
    public void RB_over_the_map_flips_the_tab_on_a_tap_and_is_Shift_when_held()
    {
        screen = new ScreenFacts { OverWindow = true, Tabs = true };
        Step(Pad(PadButton.RB), PadMode.Window);
        Assert.Equal(["Do tab.next"], Acts(Step(Pad(), PadMode.Window)));
        Step(Pad(PadButton.RB), PadMode.Window);
        Assert.Equal(["Begin shift"], Acts(Step(Pad(PadButton.RB), PadMode.Window, 0.4)));
        Assert.Equal(["End shift"], Acts(Step(Pad(), PadMode.Window)));
    }

    [Fact]
    public void Over_the_HUD_the_D_pad_jumps_and_the_right_stick_scrolls()
    {
        screen = new ScreenFacts { Hud = true };
        Assert.Equal(["Do snap.left"], Acts(Step(Pad(PadButton.DLeft), PadMode.World)));
        Step(Pad(), PadMode.World);
        var r = Step(Pad(right: new Vector2(0, -1)), PadMode.World, 0.1);
        Assert.Equal(Vector2.Zero, r.Camera.Pan);
        Assert.True(r.Scroll > 0);
        // Off the HUD the D-pad is the world's again.
        screen = default;
        Assert.Equal(["Do char.prev"], Acts(Step(Pad(PadButton.DLeft), PadMode.World)));
    }

    [Fact]
    public void LB_and_the_D_pad_change_the_floor_shown()
    {
        Step(Pad(PadButton.LB), PadMode.World);
        Assert.Equal(["Do floor.down"], Acts(Step(Pad(PadButton.LB | PadButton.DLeft), PadMode.World)));
        Assert.Empty(Acts(Step(Pad(PadButton.LB), PadMode.World)));
        Assert.Equal(["Do floor.up"], Acts(Step(Pad(PadButton.LB | PadButton.DRight), PadMode.World)));
    }

    [Fact]
    public void The_save_window_deletes_with_Y()
    {
        screen = new ScreenFacts { OverWindow = true, Saves = true };
        Step(Pad(), PadMode.Window);
        Assert.Equal(Actions.DeleteSave, m.Layout.Lookup(PadMode.Window, m.OverlayOf(PadMode.Window), PadButton.Y).Tap);
    }

    [Fact]
    public void RB_is_the_fine_height_step_in_build_mode()
    {
        Assert.Equal(["Begin shift"], Acts(Step(Pad(PadButton.RB), PadMode.Build)));
        Assert.Equal("Fine", Actions.PromptIn(PadMode.Build, Actions.Shift));
        Assert.Equal("Place", Actions.PromptIn(PadMode.Build, Actions.Click));
        Assert.Equal("Clear", Actions.PromptIn(PadMode.Build, Actions.Command));
        Assert.Equal("Select", Actions.PromptIn(PadMode.World, Actions.Click));
    }

    [Fact]
    public void The_build_strip_lists_the_D_pad_and_the_plan_buttons()
    {
        var prompts = m.Prompts(PadMode.Build, Overlays.None).ToList();
        Assert.Contains(prompts, p => p.Control == PadButton.X && p.Tap == Actions.BuildConfirm);
        Assert.Contains(prompts, p => p.Control == PadButton.B && p.Tap == Actions.BuildUndo && p.Hold == Actions.BuildCancel);
        Assert.Contains(prompts, p => p.Control == PadButton.DLeft && p.Tap == Actions.BuildRotateLeft);
        Assert.Contains(prompts, p => p.Control == PadButton.DUp && p.Tap == Actions.BuildRaise);
        Assert.Contains(prompts, p => p.Control == PadButton.RB && p.Tap == Actions.Shift);
        // The world's strip has no D-pad (its character keys), but the camera button's layer adds its own.
        Assert.DoesNotContain(m.Prompts(PadMode.World, Overlays.None), p => PromptPairs.IsDPad(p.Control));
        var camera = m.Prompts(PadMode.World, Overlays.Camera).ToList();
        Assert.Contains(camera, p => p.Control == PadButton.DUp && p.Tap == Actions.TiltUp);
        Assert.Contains(camera, p => p.Control == PadButton.DLeft && p.Tap == Actions.FloorDown);
    }

    [Fact]
    public void The_D_pad_prompts_merge_into_pairs()
    {
        var turn = PromptPairs.Merge(new Dictionary<PadButton, string>
        {
            [PadButton.DLeft] = "Turn", [PadButton.DRight] = "Turn", [PadButton.DUp] = "Raise", [PadButton.DDown] = "Lower",
        });
        Assert.Equal([(PromptPairs.Horizontal, "Turn"), (PromptPairs.Vertical, "Raise/Lower")], turn);
        var move = PromptPairs.Merge(new Dictionary<PadButton, string>
        {
            [PadButton.DLeft] = "Move", [PadButton.DRight] = "Move", [PadButton.DUp] = "Move", [PadButton.DDown] = "Move",
        });
        Assert.Equal([(PromptPairs.Whole, "Move")], move);
        Assert.Equal("Tilt up/down", PromptPairs.Join("Tilt up", "Tilt down"));
        Assert.Equal([(PadButton.DUp, "Tilt up")], PromptPairs.Merge(new Dictionary<PadButton, string> { [PadButton.DUp] = "Tilt up" }));
        Assert.Equal([PadButton.DLeft, PadButton.DRight], PromptPairs.Pictures(PromptPairs.Horizontal));
        Assert.Equal("dpad", Controls.Glyph(PromptPairs.Whole, PadKind.Xbox));
    }

    [Fact]
    public void A_layout_file_binds_confirm_and_the_hud_jumps()
    {
        var l = Layout.Default();
        var problems = new List<string>();
        Assert.True(l.Apply("""{ "build": { "Y": "build.confirm" }, "world.hud": { "A": "snap.up" } }""", problems));
        Assert.Empty(problems);
        Assert.Equal(Actions.BuildConfirm, l.Own("build", PadButton.Y).Tap);
        Assert.Equal(Actions.SnapUp, l.Own("world.hud", PadButton.A).Tap);
    }
}
