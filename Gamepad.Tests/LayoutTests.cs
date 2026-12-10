using Gamepad.Core;
using Meitou.Game.Host.Input;
using EngineKey = Meitou.Game.Host.Input.Key;
using SilkKey = Silk.NET.Input.Key;

namespace Gamepad.Tests;

public class LayoutTests
{
    [Fact]
    public void The_default_layout_is_playable_and_every_action_fits_its_layer()
    {
        var l = Layout.Default();
        Assert.Empty(l.Problems());
        foreach (var (layer, table) in l.Layers)
            foreach (var (control, slot) in table)
            {
                Assert.True(Layout.Fits(Actions.Info(slot.Tap), layer), $"{layer}.{control}: {slot.Tap}");
                Assert.True(Layout.Fits(Actions.Info(slot.Hold), layer), $"{layer}.{control} hold: {slot.Hold}");
                Assert.True(Actions.Exists(slot.Tap) && Actions.Exists(slot.Hold));
            }
        Assert.Equal(8, l.Layers["world.stances"].Count);
        Assert.Equal(new Slot(Actions.Context, Actions.Stats), l.Own("world.context", PadButton.Y));
        Assert.Equal(Actions.TabNext, l.Own("window.tabs", PadButton.RB).Tap);
        Assert.Equal(Actions.Pause, l.Lookup(PadMode.World, Overlays.Context, PadButton.X).Tap);   // X is never the option
    }

    [Fact]
    public void Held_layers_win_over_the_screens_and_the_screens_over_the_mode()
    {
        var l = Layout.Default();
        Assert.Equal(Actions.OrderRanged, l.Lookup(PadMode.World, Overlays.Stances | Overlays.Context, PadButton.Y).Tap);
        Assert.Equal(Actions.Context, l.Lookup(PadMode.World, Overlays.Context, PadButton.Y).Tap);
        Assert.Equal(Actions.Inventory, l.Lookup(PadMode.World, Overlays.None, PadButton.Y).Tap);
        Assert.Equal(Actions.Click, l.Lookup(PadMode.World, Overlays.Context, PadButton.A).Tap);   // the layer has no A: the mode's
        Assert.Equal(Actions.Inventory, l.Lookup(PadMode.Window, Overlays.Context, PadButton.Y).Tap);   // the options are the world's only
    }

    [Fact]
    public void A_layout_file_changes_taps_holds_and_stances()
    {
        var l = Layout.Default();
        var problems = new List<string>();
        Assert.True(l.Apply("""
            // comments and trailing commas are fine
            {
              "version": 2,
              "world": { "Triangle": "map", "Y.hold": "faction", "R2": "click", },
              "window": { "View": "inventory" },
              "world.stances": { "Cross": "order.sneak", "DDown": "order.taunt" },
            }
            """, problems));
        Assert.Empty(problems);
        Assert.Equal(new Slot(Actions.Map, Actions.Faction), l.Lookup(PadMode.World, false, PadButton.Y));
        Assert.Equal(Actions.Click, l.Lookup(PadMode.World, false, PadButton.RT).Tap);
        Assert.Equal(Actions.Inventory, l.Lookup(PadMode.Window, false, PadButton.View).Tap);
        Assert.Equal(Actions.OrderSneak, l.Lookup(PadMode.World, Overlays.Stances, PadButton.A).Tap);
        Assert.Equal(Actions.OrderTaunt, l.Lookup(PadMode.World, Overlays.Stances, PadButton.DDown).Tap);
    }

    [Fact]
    public void An_older_file_skips_and_names_its_retired_actions_and_applies_the_rest()
    {
        var l = Layout.Default();
        var before = l.Own("world", PadButton.LT);
        var problems = new List<string>();
        Assert.True(l.Apply("""{ "version": 1, "world": { "LT": "wheel.orders", "RB": "pickup", "B": "order.sneak" }, "ordersWheel": ["order.block", "loot"], "build": { "Y": "build.apply" } }""", problems));
        Assert.Equal(before, l.Own("world", PadButton.LT));   // a version 1 wheel: skipped, the default stays
        Assert.Equal(Actions.Shift, l.Own("world", PadButton.RB).Tap);
        Assert.Equal(Actions.OrderSneak, l.Own("world", PadButton.B).Tap);   // the rest applies
        Assert.Contains(problems, p => p.Contains("unknown action 'wheel.orders'"));
        Assert.Contains(problems, p => p.Contains("unknown action 'pickup'"));
        Assert.Contains(problems, p => p.Contains("unknown action 'build.apply'"));
        Assert.Contains(problems, p => p.Contains("unknown layer 'ordersWheel'"));
    }

    [Fact]
    public void A_layout_file_says_what_it_skipped()
    {
        var l = Layout.Default();
        var problems = new List<string>();
        l.Apply("""{ "world": { "A": "dance", "Q": "map", "B": "osk.press" }, "sky": {}, "window.tabs": { "LB": "order.block" } }""", problems);
        Assert.Contains(problems, p => p.Contains("unknown action 'dance'"));
        Assert.Contains(problems, p => p.Contains("unknown control 'Q'"));
        Assert.Contains(problems, p => p.Contains("does not belong in world"));
        Assert.Contains(problems, p => p.Contains("unknown layer 'sky'"));
        Assert.Contains(problems, p => p.Contains("does not belong in window.tabs"));
        Assert.Equal(Actions.Click, l.Lookup(PadMode.World, false, PadButton.A).Tap);   // unchanged
    }

    [Fact]
    public void Text_that_is_not_json_changes_nothing()
    {
        var l = Layout.Default();
        var problems = new List<string>();
        Assert.False(l.Apply("{ not json", problems));
        Assert.Single(problems);
    }

    [Fact]
    public void The_layout_round_trips_through_its_file()
    {
        var a = Layout.Default();
        var b = new Layout();
        Assert.True(b.Apply(a.ToJson(), []));
        foreach (string layer in Layout.LayerNames)
            foreach (var c in Controls.All)
            {
                var ma = a.Layers.GetValueOrDefault(layer)?.GetValueOrDefault(c) ?? Slot.Empty;
                var mb = b.Layers.GetValueOrDefault(layer)?.GetValueOrDefault(c) ?? Slot.Empty;
                Assert.Equal(ma, mb);
            }
    }

    [Fact]
    public void The_camera_layer_falls_back_to_its_mode()
    {
        var l = Layout.Default();
        Assert.Equal(Actions.TiltUp, l.Lookup(PadMode.World, true, PadButton.DUp).Tap);
        Assert.Equal(Actions.FloorUp, l.Lookup(PadMode.World, true, PadButton.DRight).Tap);   // the camera button's own: the floors
        Assert.Equal(Actions.Click, l.Lookup(PadMode.World, true, PadButton.A).Tap);          // not in the layer: the mode's
        Assert.Equal(Actions.CharNext, l.Lookup(PadMode.World, false, PadButton.DRight).Tap);
    }

    [Theory]
    [InlineData("Cross", PadButton.A)]
    [InlineData("options", PadButton.Menu)]
    [InlineData("L2", PadButton.LT)]
    [InlineData("touchpad", PadButton.Touchpad)]
    public void PlayStation_names_are_understood(string name, PadButton expected) => Assert.Equal(expected, Controls.Parse(name));

    [Fact]
    public void The_settings_page_defaults_match_the_table()
    {
        var page = new SettingsPage().ToOptions();
        var table = Layout.Default();
        foreach (var (control, hold, action) in page.WorldButtons)
        {
            var slot = table.Lookup(PadMode.World, false, control);
            Assert.Equal(hold ? slot.Hold : slot.Tap, action);
        }
    }

    [Fact]
    public void A_button_changed_on_the_settings_page_changes_the_world_layer()
    {
        var page = new SettingsPage { ButtonY = PadAction.Map, ButtonXHold = PadAction.Speed5x };
        var layout = LayoutBuilder.Build(Path.GetTempPath(), page.ToOptions(), _ => { }, _ => { });
        Assert.Equal(Actions.Map, layout.Lookup(PadMode.World, false, PadButton.Y).Tap);
        Assert.Equal(Actions.Speed3, layout.Lookup(PadMode.World, false, PadButton.X).Hold);
        Assert.Equal(Actions.Pause, layout.Lookup(PadMode.World, false, PadButton.X).Tap);
    }

    [Fact]
    public void The_stances_from_the_settings_page_change_the_stances_layer_and_context_can_be_off()
    {
        var page = new SettingsPage { StanceA = PadStance.Taunt, ContextButtons = false };
        var layout = LayoutBuilder.Build(Path.GetTempPath(), page.ToOptions(), _ => { }, _ => { });
        Assert.Equal(Actions.OrderTaunt, layout.Lookup(PadMode.World, Overlays.Stances, PadButton.A).Tap);
        Assert.Equal(Actions.OrderPassive, layout.Lookup(PadMode.World, Overlays.Stances, PadButton.B).Tap);
        Assert.Equal(Actions.Inventory, layout.Lookup(PadMode.World, Overlays.Context, PadButton.Y).Tap);
        var defaults = new SettingsPage().ToOptions();
        Assert.Equal(Layout.DefaultStances, defaults.StanceButtons.ToArray());
    }

    [Fact]
    public void A_stance_set_to_nothing_does_nothing_and_Y_held_keeps_its_setting_over_targets()
    {
        var page = new SettingsPage { StanceA = PadStance.Nothing, ButtonYHold = PadAction.Faction };
        var layout = LayoutBuilder.Build(Path.GetTempPath(), page.ToOptions(), _ => { }, _ => { });
        Assert.True(layout.Lookup(PadMode.World, Overlays.Stances, PadButton.A).IsEmpty);         // not a click
        Assert.Equal(Actions.Command, layout.Lookup(PadMode.World, Overlays.Stances, PadButton.RT).Tap);   // not in the layer: the world's
        Assert.Equal(new Slot(Actions.Context, Actions.Faction), layout.Lookup(PadMode.World, Overlays.Context, PadButton.Y));
    }

    [Fact]
    public void Every_stance_choice_is_a_known_world_action()
    {
        foreach (var s in Enum.GetValues<PadStance>())
        {
            string id = SettingsPage.StanceId(s);
            Assert.True(Actions.Exists(id) && Layout.Fits(Actions.Info(id), "world.stances"), $"{s} -> {id}");
        }
    }

    [Fact]
    public void Every_settings_page_action_is_a_known_world_action()
    {
        foreach (var a in Enum.GetValues<PadAction>())
        {
            string id = SettingsPage.ActionId(a);
            Assert.True(Actions.Exists(id), $"{a} -> {id}");
            Assert.True(Layout.Fits(Actions.Info(id), "world"), $"{a} -> {id} is not a world action");
        }
    }
}

public class ModeTests
{
    [Fact]
    public void Typing_wins_when_the_keyboard_is_wanted()
    {
        var f = new ScreenFacts { TextFocus = true, Modal = true };
        Assert.Equal(PadMode.Typing, Modes.Decide(f, true));
        Assert.Equal(PadMode.Window, Modes.Decide(f, false));
    }

    [Fact]
    public void A_window_under_the_pointer_wins_over_build_mode()
    {
        Assert.Equal(PadMode.Window, Modes.Decide(new ScreenFacts { BuildMode = true, OverWindow = true }, false));
        Assert.Equal(PadMode.Build, Modes.Decide(new ScreenFacts { BuildMode = true }, false));
    }

    [Fact]
    public void Menus_the_title_and_the_settings_are_windows()
    {
        Assert.Equal(PadMode.Window, Modes.Decide(new ScreenFacts { Title = true }, false));
        Assert.Equal(PadMode.Window, Modes.Decide(new ScreenFacts { SettingsOpen = true }, false));
        Assert.Equal(PadMode.Window, Modes.Decide(new ScreenFacts { ContextMenu = true }, false));
        Assert.Equal(PadMode.Window, Modes.Decide(new ScreenFacts { NoInterface = true }, false));
        Assert.Equal(PadMode.World, Modes.Decide(default, false));
    }
}

public class KeyTests
{
    [Fact]
    public void Every_engine_key_has_a_window_key_that_maps_back()
    {
        foreach (var k in Enum.GetValues<EngineKey>())
        {
            var silk = KeyNames.ToSilk(k);
            Assert.True(silk is not null, $"{k} has no window key");
            Assert.Equal(k, KeyNames.ToEngine(silk!.Value));
        }
    }

    [Fact]
    public void Keys_are_sent_by_the_players_binding()
    {
        var b = new InputBindings();
        Assert.Equal(SilkKey.I, Actuator.KeyOf(b, InputAction.ToggleInventory));
        b.Set(InputAction.ToggleInventory, EngineKey.U);
        Assert.Equal(SilkKey.U, Actuator.KeyOf(b, InputAction.ToggleInventory));
        b.Set(InputAction.ToggleInventory, MouseButton.Middle, EngineKey.Tab);
        Assert.Equal(SilkKey.Tab, Actuator.KeyOf(b, InputAction.ToggleInventory));   // a mouse binding does not count
        Assert.Null(Actuator.KeyOf(b, InputAction.ToggleFaction));                   // unbound in the game too
    }
}

public class KeyboardTests
{
    [Fact]
    public void The_highlight_wraps_in_a_row_and_keeps_its_place_across_rows()
    {
        var k = new ScreenKeyboard();
        Assert.Equal('q', k.Current.Char);
        k.Move(-1, 0);
        Assert.Equal('p', k.Current.Char);
        k.Move(0, 3);   // to the special row, the last of six keys
        Assert.Equal(SpecialKey.Done, k.Current.Special);
        k.Move(0, 1);   // wraps to the digits
        Assert.Equal('0', k.Current.Char);
    }

    [Fact]
    public void Special_keys_toggle_and_report()
    {
        var k = new ScreenKeyboard();
        k.Select(4, 1);
        Assert.Equal((null, SpecialKey.Symbols), k.Press());
        Assert.True(k.Symbols);
        k.Select(0, 0);
        Assert.Equal('!', k.Press().Typed);
        k.Select(4, 2);
        Assert.Equal(' ', k.Press().Typed);
    }

    [Fact]
    public void Only_ascii_is_offered()
    {
        var k = new ScreenKeyboard();
        foreach (bool symbols in new[] { false, true })
        {
            if (symbols) k.ToggleSymbols();
            for (int r = 0; r < k.RowCount; r++)
                foreach (var cap in k.KeysOf(r))
                    Assert.True(cap.Char < 128, $"'{cap.Char}' is not ASCII");
        }
    }
}

public class RecordingTests
{
    [Fact]
    public void A_recording_reads_back_what_was_written()
    {
        var f = new PadFrame(true, PadKind.Xbox, "x", PadButton.A | PadButton.RB | PadButton.DUp, new(0.5f, -0.25f), new(0, 1), 0.1f, 0.9f);
        string text = Recording.Header + "\n@ kind xbox\n" + Recording.Format(1.25, f) + "\n";
        var r = Recording.Parse(text);
        var back = r.At(1.3);
        Assert.Equal(f.Buttons, back.Buttons);
        Assert.Equal(f.Left, back.Left);
        Assert.Equal(f.RightTrigger, back.RightTrigger, 3);
        Assert.False(r.At(1.0).Connected);   // before the first line
    }

    [Fact]
    public void Steps_and_options_are_read()
    {
        var r = Recording.Parse("""
            @ kind playstation
            @ ignore-focus
            t=0 b=0 l=0,0 r=0,0 lt=0 rt=0
            ! key F8
            t=2 b=Cross l=0,0 r=0,0 lt=0 rt=0
            ! t=3.5 log done
            """);
        Assert.Equal(PadKind.PlayStation, r.Kind);
        Assert.True(r.Options.ContainsKey("ignore-focus"));
        Assert.Equal(2, r.Steps.Count);
        Assert.Equal(("key", "F8", 0.0), (r.Steps[0].Command, r.Steps[0].Argument, r.Steps[0].Time));
        Assert.Equal(3.5, r.Steps[1].Time);
        Assert.Equal(PadButton.A, r.At(2.5).Buttons);
        Assert.Equal(PadKind.PlayStation, r.At(2.5).Kind);
    }

    [Fact]
    public void A_bad_line_is_reported_and_skipped()
    {
        var problems = new List<string>();
        var r = Recording.Parse("t=0 b=Banana\nt=1 b=A\n", problems);
        Assert.Single(problems);
        Assert.Single(r.Lines);
    }
}
