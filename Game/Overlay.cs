using System.Globalization;
using System.Numerics;
using Gamepad.Core;
using Meitou.Data.Ui;
using Meitou.Game.Ui;

namespace Gamepad;

/// <summary>
/// What the mod draws over the game (AddUi, rebuilt every frame): the prompt strip (what the buttons do here, in the pad's own pictures; a second
/// line for the thing under the pointer; the stances while LT is held, lit when on), the on-screen keyboard, and short notices. Drawn on the HUD's overlay slot; only the keyboard takes clicks (its keys
/// work with a mouse too), everything else lets them through to the game.
/// </summary>
sealed class Overlay : IUiExtension
{
    public string Id => "Gamepad";

    static readonly List<(string Text, double Until)> toasts = [];

    /// <summary>A short notice under the prompt strip for a few seconds (also written to the log).</summary>
    public static void Toast(string text, double seconds = 4)
    {
        lock (toasts)
        {
            toasts.RemoveAll(t => t.Text == text);
            toasts.Add((text, Frame.Now + seconds));
            if (toasts.Count > 3) toasts.RemoveAt(0);
        }
        Health.Log($"notice: {text}");
    }

    public void Register(UiRegistration r) => new Scope(r).Register();

    /// <summary>Whether a control is the mod's (every overlay node's id starts "gp." or is a prompt picture).</summary>
    public static bool Owns(string name) => name.StartsWith("gp.", StringComparison.Ordinal) || name.StartsWith(PromptArt.Prefix, StringComparison.Ordinal);

    /// <summary>One interface's registration: its styles, made per screen-size step (a style's text scale is fixed).</summary>
    sealed class Scope(UiRegistration r)
    {
        readonly Dictionary<int, Styles> styles = [];
        string keyAction = "";

        sealed record Styles(string Panel, string Text, string Dim, string Title, string Lit, string Key, string KeyOn, string Clear);

        public void Register()
        {
            keyAction = r.RegisterAction("key", ctx =>
            {
                var parts = ctx.Argument.Split(',');
                if (parts.Length == 2 && int.TryParse(parts[0], CultureInfo.InvariantCulture, out int row) && int.TryParse(parts[1], CultureInfo.InvariantCulture, out int col))
                    Frame.KeyClicked(row, col);
            });
            r.Contribute(UiSlots.Overlay, Build, order: 900);
        }

        Styles StylesFor(float scale)
        {
            int bucket = Math.Clamp((int)MathF.Round(scale * 4), 2, 16);
            if (styles.TryGetValue(bucket, out var s)) return s;
            float t = bucket / 4f;
            var ink = new Vector4(0.93f, 0.90f, 0.83f, 1);
            var gold = new Vector4(0.92f, 0.72f, 0.32f, 1);
            string Reg(string name, UiStyle style) => r.RegisterStyle($"{name}{bucket}", style);
            s = new Styles(
                Reg("panel", new UiStyle { Background = new(0.08f, 0.07f, 0.06f, 0.80f), Text = ink, TextScale = t }),
                Reg("text", new UiStyle { Background = Vector4.Zero, Text = ink, TextScale = t, TextAlign = "Left VCenter" }),
                Reg("dim", new UiStyle { Background = Vector4.Zero, Text = new(0.72f, 0.68f, 0.60f, 1), TextScale = t * 0.9f, TextAlign = "Center" }),
                Reg("title", new UiStyle { Background = Vector4.Zero, Text = gold, TextScale = t * 1.1f, TextAlign = "Center" }),
                Reg("lit", new UiStyle { Background = new(0.55f, 0.40f, 0.14f, 0.95f), Text = new(1, 0.97f, 0.88f, 1), TextScale = t, TextAlign = "Center" }),
                Reg("key", new UiStyle { Background = new(0.14f, 0.13f, 0.11f, 0.92f), Hover = new(0.25f, 0.22f, 0.18f, 0.95f), Text = ink, TextScale = t, TextAlign = "Center" }),
                Reg("keyon", new UiStyle { Background = new(0.62f, 0.45f, 0.16f, 1), Text = new(1, 0.97f, 0.88f, 1), TextScale = t * 1.05f, TextAlign = "Center" }),
                Reg("clear", new UiStyle { Background = Vector4.Zero, Text = ink, TextScale = t }));
            styles[bucket] = s;
            return s;
        }

        UiNode Build(UiFrameContext ctx)
        {
            var view = ctx.Viewport;
            float scale = Math.Clamp(view.Height / 1080f, 0.6f, 4f);
            var s = StylesFor(scale);
            var root = new UiNode("gp.root") { Placement = UiPlacement.Fill, Pickable = false, Style = s.Clear };
            var state = Frame.View;
            if (state is null) return root;
            // The strip and the notices: top left by default (clear of the game's PAUSED banner and the HUD), or as chosen.
            var spot = Options.Current.PromptPlace;
            float top = spot == PromptSpot.BottomCentre ? view.Height - 290 * scale : 6 * scale;
            float Left(float w) => spot == PromptSpot.TopLeft ? 8 * scale : (view.Width - w) / 2;
            if (state.ShowPrompts && state.Prompts.Count > 0)
            {
                root.Children.Add(Placed(Strip("gp.strip", state.StripTitle, state.Prompts, state.Kind, s, scale, view.Width, top), Left));
                top += spot == PromptSpot.BottomCentre ? -36 * scale : 40 * scale;
                if (state.Line2 is { } line)
                {
                    root.Children.Add(Placed(Strip("gp.line2", line.Title, line.Items, state.Kind, s, scale, view.Width, top), Left));
                    top += spot == PromptSpot.BottomCentre ? -36 * scale : 40 * scale;
                }
            }
            lock (toasts)
            {
                toasts.RemoveAll(t => t.Until < Frame.Now);
                foreach (var (text, _) in toasts)
                {
                    float w = TextWidth(text, scale) + 24 * scale;
                    root.Children.Add(new UiNode("gp.toast", UiNodeKind.Label)
                    {
                        Style = s.Panel, Text = text, Pickable = false,
                        Placement = new UiPlacement(w, 28 * scale, Left(w), top),
                    });
                    top += spot == PromptSpot.BottomCentre ? -32 * scale : 32 * scale;
                }
            }
            if (state.Keyboard is { } keys) root.Children.Add(KeyboardNode(keys, state.Kind, s, scale, view, state.KeyboardAvoid));
            if (state.DrawPointerAt is { } at)
            {
                // VirtualCursor with the game's hardware mouse on: the game draws only the OS cursor, so the pad's pointer is drawn here.
                float size = 30 * scale;
                var pointer = Picture("pointer", "+", s, size);
                root.Children.Add(new UiNode("gp.pointerbox") { Style = s.Clear, Pickable = false, Placement = new UiPlacement(size, size, at.X - size * 0.12f, at.Y - size * 0.08f), Children = { pointer } });
            }
            return root;
        }

        /// <summary>The keyboard's top: below the window with the text box if it fits, else above it, else at the bottom of the screen.</summary>
        static float KeyboardTop(float height, float scale, UiRect view, UiRect? avoid)
        {
            float margin = 10 * scale, bottom = view.Height - height - margin;
            if (avoid is not { } a) return bottom;
            if (a.Y + a.Height + margin + height <= view.Height - margin) return a.Y + a.Height + margin;
            if (a.Y - margin - height >= margin) return a.Y - margin - height;
            return bottom;
        }

        static float TextWidth(string text, float scale) => text.Length * 8.6f * scale;

        UiNode Picture(string glyph, string fallback, Styles s, float size) =>
            PromptArt.Available
                ? new UiNode(PromptArt.Id(glyph)) { Style = s.Clear, Pickable = false, Placement = new UiPlacement(size, size) }
                : new UiNode("gp.glyph", UiNodeKind.Label) { Style = s.Title, Text = fallback, Pickable = false, Placement = new UiPlacement(TextWidth(fallback, size / 26) + 4, size) };

        /// <summary>A strip moved to its place (top left, or centred): the box keeps its size, only its left edge changes.</summary>
        static UiNode Placed(UiNode strip, Func<float, float> left) =>
            new(strip.Id) { Style = strip.Style, Pickable = false, Placement = strip.Placement with { Left = left(strip.Placement.Width.Pixels) }, Children = { strip.Children[0] } };

        /// <summary>One line of prompts: an optional gold title (the thing under the pointer, "Stances"), then picture and word per control; lit ones on gold.</summary>
        UiNode Strip(string id, string? title, IReadOnlyList<Prompt> prompts, PadKind kind, Styles s, float scale, float width, float top)
        {
            float icon = 26 * scale, gap = 6 * scale, pad = 8 * scale;
            var strip = new UiNode(id) { Style = s.Panel, Flow = UiFlow.Row, Pickable = false, Padding = pad / 2, Gap = gap, Placement = UiPlacement.Fill };
            float total = pad;
            if (title is { Length: > 0 })
            {
                float w = TextWidth(title, scale * 1.1f) + 8 * scale;
                strip.Children.Add(new UiNode("gp.title", UiNodeKind.Label) { Style = s.Title, Text = title, Pickable = false, Placement = new UiPlacement(w, icon) });
                total += w + gap;
            }
            foreach (var prompt in prompts)
            {
                // A merged D-pad prompt (left/right, up/down) draws both pictures; the whole D-pad draws its own one.
                foreach (var control in PromptPairs.Pictures(prompt.Control))
                {
                    var pic = Picture(Controls.Glyph(control, kind), Controls.Short(control, kind), s, icon);
                    strip.Children.Add(pic);
                    total += pic.Placement.Width.Pixels + gap;
                }
                float labelWidth = TextWidth(prompt.Label, scale) + (prompt.Lit ? 12 : 4) * scale;
                strip.Children.Add(new UiNode(prompt.Lit ? "gp.lit" : "gp.label", UiNodeKind.Label)
                {
                    Style = prompt.Lit ? s.Lit : s.Text, Text = prompt.Label, Pickable = false, Placement = new UiPlacement(labelWidth, icon),
                });
                total += labelWidth + gap;
            }
            float boxWidth = Math.Min(total, width - 20 * scale);
            var placed = new UiNode(id + "box") { Style = s.Clear, Pickable = false, Placement = new UiPlacement(boxWidth, icon + pad, (width - boxWidth) / 2, top) };
            placed.Children.Add(strip);
            return placed;
        }

        UiNode KeyboardNode(KeyboardView keys, PadKind kind, Styles s, float scale, UiRect view, UiRect? avoid)
        {
            float key = 46 * scale, gap = 5 * scale, pad = 10 * scale;
            int widest = keys.Rows.Max(r => r.Count);
            float width = widest * (key + gap) + pad * 2;
            float specialW = (width - pad * 2 - gap * (keys.Rows[^1].Count - 1)) / keys.Rows[^1].Count;
            float height = keys.Rows.Count * (key + gap) + pad * 2 + 28 * scale;
            var panel = new UiNode("gp.keyboard")
            {
                Style = s.Panel, Pickable = true, Flow = UiFlow.Column, Padding = pad, Gap = gap,
                Placement = new UiPlacement(width, height, (view.Width - width) / 2, KeyboardTop(height, scale, view, avoid)),
            };
            string head = keys.Symbols ? "Symbols" : keys.Shift ? "Capitals" : "Keyboard";
            string help = kind == PadKind.PlayStation ? "Cross type  Circle delete  Square space  Triangle capitals  Options enter  Create done"
                : "A type  B delete  X space  Y capitals  Menu enter  View done";
            panel.Children.Add(new UiNode("gp.keyhead", UiNodeKind.Label) { Style = s.Dim, Pickable = false, Text = $"{head}:  {help}", Placement = new UiPlacement(UiLength.Fill, 22 * scale) });
            for (int r = 0; r < keys.Rows.Count; r++)
            {
                var row = new UiNode($"gp.keyrow{r}") { Style = s.Clear, Flow = UiFlow.Row, Gap = gap, Pickable = false, Placement = new UiPlacement(UiLength.Fill, key) };
                bool special = r == keys.Rows.Count - 1;
                for (int c = 0; c < keys.Rows[r].Count; c++)
                {
                    bool on = r == keys.Row && c == keys.Column;
                    row.Children.Add(new UiNode($"gp.key{r}_{c}", UiNodeKind.Button)
                    {
                        Style = on ? s.KeyOn : s.Key, Text = keys.Rows[r][c].Text, Action = keyAction, Argument = $"{r},{c}",
                        Placement = new UiPlacement(special ? specialW : key, key),
                    });
                }
                panel.Children.Add(row);
            }
            return panel;
        }
    }
}

/// <summary>One control on a strip: its picture, its word, and whether it is lit (a stance that is on).</summary>
sealed record Prompt(PadButton Control, string Label, bool Lit = false);

/// <summary>The strip's second line: the thing under the pointer and what the buttons do to it.</summary>
sealed record ContextLine(string Title, IReadOnlyList<Prompt> Items);

/// <summary>What the overlay draws this frame, made by the frame loop (the overlay runs later in the same frame, on the same thread).</summary>
sealed record FrameView(
    PadKind Kind,
    bool ShowPrompts,
    IReadOnlyList<Prompt> Prompts,
    string? StripTitle,
    ContextLine? Line2,
    KeyboardView? Keyboard,
    Vector2? DrawPointerAt,
    UiRect? KeyboardAvoid = null);
