using System.Numerics;
using Meitou.Data.Ui;

namespace Gamepad;

/// <summary>
/// The prompts' pictures. The mod overlay (AddUi) draws only panels, labels and buttons, and the game's fonts have no PlayStation symbols, so the
/// overlay marks a picture as a panel whose id starts with <see cref="Prefix"/>, and a postfix on <c>UiHost.ArrangeContributions</c> (which fills the
/// list the public <c>Arrange</c> returns) turns exactly those controls into ImageBoxes of the mod's atlas (the painter's own picture type, as the
/// HUD's). Nothing else in the frame is touched.
/// The atlas is a file in the mod folder: the game's asset index finds it by its unique name. The painter throws on a picture it cannot find, so
/// without the file the overlay draws text instead (<see cref="Available"/>).
/// </summary>
static class PromptArt
{
    public const string Prefix = "GamepadImg|";

    public static bool Available { get; private set; }

    public static void Check(string folder)
    {
        Available = File.Exists(Path.Combine(folder, PromptAtlas.Texture));
        if (!Available) Health.Off("prompt pictures", $"{PromptAtlas.Texture} is not in the mod folder: prompts are text");
    }

    /// <summary>The node id for a picture: the prefix, the glyph, and a tint (r,g,b,a 0..1) when not white.</summary>
    public static string Id(string glyph, Vector4? tint = null) =>
        tint is { } t ? FormattableString.Invariant($"{Prefix}{glyph}|{t.X:0.##},{t.Y:0.##},{t.Z:0.##},{t.W:0.##}") : Prefix + glyph;

    /// <summary>The postfix on <c>UiHost.ArrangeContributions</c>: the marked panels in its list become pictures.</summary>
    public static void AfterArrange(List<UiControl> list)
    {
        if (!Available) return;
        try
        {
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                if (!c.Name.StartsWith(Prefix, StringComparison.Ordinal)) continue;
                var parts = c.Name[Prefix.Length..].Split('|');
                if (!PromptAtlas.Rects.TryGetValue(parts[0], out var rect)) continue;
                var props = new Dictionary<string, string> { ["ImageTexture"] = PromptAtlas.Texture, ["ImageRect"] = rect };
                if (parts.Length > 1) props["Colour"] = parts[1].Replace(',', ' ');
                list[i] = c with { Type = "ImageBox", Properties = props, Background = Vector4.Zero, Pickable = false, Caption = "" };
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException) { Health.Error("prompt pictures", e); }
    }
}
