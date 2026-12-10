using System.Numerics;
using Gamepad.Core;

namespace Gamepad.Tests;

/// <summary>
/// 2.1: the D-pad in the settings panel (Core/PanelStep), on a panel laid out like the game's at 1280x720: page buttons on the left, the view that
/// scrolls, Save under it, Close above it. The game lists only the rows fully inside the view.
/// </summary>
public class PanelStepTests
{
    static readonly Box View = new(360, 150, 710, 455);   // bottom at 605
    static readonly PanelRow Page = new(new Box(208, 160, 125, 26));
    static readonly PanelRow Close = new(new Box(1047, 77, 25, 26));
    static readonly PanelRow Save = new(new Box(960, 621, 110, 22));
    static readonly PanelRow A = new(new Box(740, 400, 330, 22));
    static readonly PanelRow B = new(new Box(740, 450, 330, 22));
    static readonly PanelRow Slider = new(new Box(740, 540, 330, 13), new Box(746, 547, 318, 2), 0.25f);
    static readonly PanelRow D = new(new Box(740, 575, 330, 22));   // the last row fully in the view
    static readonly PanelRow[] Rows = [Page, Close, A, B, Slider, D, Save];
    const int IndexClose = 1, IndexA = 2, IndexSlider = 4, IndexSave = 6;

    static PanelMove Step(Vector2 from, PadButton direction, bool up = false, bool down = false, bool stayInView = false) =>
        PanelStep.Decide(from, direction, Rows, View, up, down, overlay: false, stayInView);

    [Fact]
    public void Down_inside_the_view_goes_to_the_next_row_and_lands_on_a_sliders_knob()
    {
        var move = Step(B.Box.Centre, PadButton.DDown);
        Assert.Equal(PanelMoveKind.Jump, move.Kind);
        Assert.Equal(IndexSlider, move.Row);
        Assert.Equal(new Vector2(746 + 0.25f * 318, Slider.Box.Centre.Y), move.Point);   // the knob: A there does not move the slider
    }

    [Fact]
    public void At_the_views_bottom_row_down_scrolls_while_the_page_goes_on_and_only_then_reaches_Save()
    {
        var more = Step(D.Box.Centre, PadButton.DDown, down: true);
        Assert.Equal(PanelMoveKind.Scroll, more.Kind);
        Assert.Equal(-1, more.Notches);   // the wheel's sign: down is negative

        var end = Step(D.Box.Centre, PadButton.DDown, down: false);
        Assert.Equal(PanelMoveKind.Jump, end.Kind);
        Assert.Equal(IndexSave, end.Row);
    }

    [Fact]
    public void At_the_views_top_row_up_scrolls_back_and_at_the_top_leaves_the_view()
    {
        var more = Step(A.Box.Centre, PadButton.DUp, up: true);
        Assert.Equal(PanelMoveKind.Scroll, more.Kind);
        Assert.Equal(1, more.Notches);

        var top = Step(A.Box.Centre, PadButton.DUp);
        Assert.Equal(PanelMoveKind.Jump, top.Kind);
        Assert.Equal(IndexClose, top.Row);
    }

    [Fact]
    public void The_step_after_a_scroll_never_leaves_the_view()
    {
        Assert.Equal(PanelMoveKind.None, Step(D.Box.Centre, PadButton.DDown, stayInView: true).Kind);
        Assert.Equal(PanelMoveKind.Scroll, Step(D.Box.Centre, PadButton.DDown, down: true, stayInView: true).Kind);   // a tall row: another notch
        Assert.Equal(PanelMoveKind.Jump, Step(B.Box.Centre, PadButton.DDown, stayInView: true).Kind);
    }

    [Fact]
    public void Left_and_right_on_a_slider_move_it_one_step()
    {
        var knob = PanelStep.LandingPoint(Slider);
        Assert.Equal(new PanelMove(PanelMoveKind.Nudge, IndexSlider, Sign: 1), Step(knob, PadButton.DRight));
        Assert.Equal(new PanelMove(PanelMoveKind.Nudge, IndexSlider, Sign: -1), Step(knob, PadButton.DLeft));
        Assert.Equal(PanelMoveKind.Jump, Step(B.Box.Centre, PadButton.DLeft).Kind);   // not a slider: the jump (to the page list)
    }

    [Fact]
    public void From_the_page_list_the_jump_goes_into_the_rows()
    {
        var move = Step(Page.Box.Centre + new Vector2(0, 240), PadButton.DRight);
        Assert.Equal(PanelMoveKind.Jump, move.Kind);
        Assert.True(View.Contains(Rows[move.Row].Box.Centre));
    }

    [Fact]
    public void Over_a_drop_downs_list_the_D_pad_jumps_and_past_its_end_the_list_scrolls_a_notch()
    {
        PanelRow[] options = [new(new Box(743, 300, 328, 19)), new(new Box(743, 322, 328, 19)), new(new Box(743, 344, 328, 19))];
        var next = PanelStep.Decide(options[0].Box.Centre, PadButton.DDown, options, View, true, true, overlay: true);
        Assert.Equal(new PanelMove(PanelMoveKind.Jump, 1, options[1].Box.Centre), next);
        var past = PanelStep.Decide(options[2].Box.Centre, PadButton.DDown, options, View, false, false, overlay: true);
        Assert.Equal(PanelMoveKind.Scroll, past.Kind);
        Assert.Equal(-1, past.Notches);
        Assert.Equal(PanelMoveKind.None, PanelStep.Decide(options[0].Box.Centre, PadButton.DRight, options, View, false, false, overlay: true).Kind);
    }

    [Fact]
    public void Down_goes_to_the_next_row_even_when_a_narrow_box_further_down_lines_up_better()
    {
        // A Display page: VSync's Off / On, then Frame limit's wide slider, then Frame generation's Off / On.
        var vsyncOff = new PanelRow(new Box(928, 185, 72, 17));
        var vsyncOn = new PanelRow(new Box(1000, 185, 72, 17));
        var frameLimit = new PanelRow(new Box(740, 225, 330, 13), new Box(746, 230, 318, 2), 150 / 360f);
        var genOff = new PanelRow(new Box(928, 261, 72, 17));
        var genOn = new PanelRow(new Box(1000, 261, 72, 17));
        PanelRow[] rows = [Page, vsyncOff, vsyncOn, frameLimit, genOff, genOn, Save];
        var down = PanelStep.Decide(vsyncOff.Box.Centre, PadButton.DDown, rows, View, false, false);
        Assert.Equal(new PanelMove(PanelMoveKind.Jump, 3, PanelStep.LandingPoint(frameLimit)), down);
        Assert.Equal(4, PanelStep.Decide(PanelStep.LandingPoint(frameLimit), PadButton.DDown, rows, View, false, false).Row);
        Assert.Equal(3, PanelStep.Decide(genOff.Box.Centre, PadButton.DUp, rows, View, false, false).Row);   // and up comes back to it
    }

    [Fact]
    public void Left_or_right_with_nothing_level_that_way_stays_put()
    {
        // From a row in the middle, right: Close (up in the corner) and Save (far below) are more than 45 degrees off.
        Assert.Equal(PanelMoveKind.None, Step(B.Box.Centre, PadButton.DRight).Kind);
    }

    [Fact]
    public void A_sliders_number_box_is_one_row_with_its_bar()
    {
        var value = new PanelRow(new Box(918, 527, 152, 16));   // above the bar, on the same line (the game draws it first, lists it after)
        Assert.True(PanelStep.IsSliderValue(Slider, value));
        Assert.False(PanelStep.IsSliderValue(Slider, D));           // the next row
        Assert.False(PanelStep.IsSliderValue(B, value));            // not after a slider
        // The knob counts as the slider even where its number box overlaps the bar's top edge.
        PanelRow[] rows = [Slider, value with { Box = new Box(918, 527, 152, 16) }];
        Assert.Equal(0, PanelStep.SliderUnder(new Vector2(1000, 541), rows));
    }

    [Fact]
    public void The_row_under_the_pointer_is_the_last_one_drawn_there()
    {
        PanelRow[] rows = [new(new Box(0, 0, 100, 100)), new(new Box(40, 40, 20, 20))];
        Assert.Equal(1, PanelStep.Under(new Vector2(50, 50), rows));
        Assert.Equal(0, PanelStep.Under(new Vector2(10, 10), rows));
        Assert.Equal(-1, PanelStep.Under(new Vector2(500, 500), rows));
        Assert.Equal(IndexA, PanelStep.Under(A.Box.Centre, Rows));
    }
}
