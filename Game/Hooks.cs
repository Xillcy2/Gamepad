using System.Reflection;
using HarmonyLib;
using Meitou.Data.Ui;
using Meitou.Modding;
using Silk.NET.Input;

namespace Gamepad;

/// <summary>
/// Where the mod joins the game, each patched on its own so one that fails switches off only its part. All are large enough not to be inlined, or
/// reached through an interface (the game calls the window, input platform and keyboard through Silk's interfaces), so a patch cannot silently do
/// nothing (docs/modding.md "Harmony": tiered compilation is off, an inlined method cannot be patched).
/// <list type="bullet">
/// <item><c>GlfwWindow.DoEvents</c> postfix: the frame loop, right after the window's events.</item>
/// <item><c>GlfwInputPlatform.CreateInput</c> postfix: the game's keyboard and mouse (Silk refuses a second input context on the window, so the mod
/// uses the game's; created after the mods are initialised).</item>
/// <item><c>GlfwKeyboard.IsKeyPressed</c> postfix: keys the pad holds read as held (the game asks the keyboard for Ctrl and Alt on a click).</item>
/// <item><c>PlayerInterface.Steer</c> postfix: the interface itself, and what is under the pointer, once a frame.</item>
/// <item><c>UiHost.ArrangeContributions</c> postfix (not the public <c>Arrange</c>, which the JIT inlines: see <see cref="Link.ArrangeContributions"/>):
/// the prompt pictures (PromptArt).</item>
/// <item><c>PlayerInterface.AddFrameControls</c> postfix: the overlay drawn above windows.</item>
/// <item><c>GlfwMouse.Position</c> getter postfix: the pad's pointer, when the real cursor cannot or must not move (VirtualCursor).</item>
/// <item><c>SettingsMenu.Draw</c> postfix: the settings panel (not in the interface's frame), whose rows the D-pad jumps between.</item>
/// </list>
/// </summary>
static class Hooks
{
    /// <summary>Applies every patch it can; false when the frame loop could not be joined (then the mod does nothing).</summary>
    public static bool Apply(ModContext c) => Apply(c.Harmony);

    public static bool Apply(Harmony harmony)
    {
        bool Patch(string part, MethodInfo? target, string postfix, bool required = false)
        {
            if (target is null)
            {
                Health.Off(part, "the game has no such method (a newer Meitou?)");
                return false;
            }
            try
            {
                harmony.Patch(target, postfix: new HarmonyMethod(typeof(Hooks), postfix));
                return true;
            }
            catch (Exception e)
            {
                Health.Off(part, $"{target.DeclaringType?.Name}.{target.Name} could not be patched: {e.Message}");
                return false;
            }
        }

        bool frame = Patch("the pad (frame loop)", Link.DoEvents, nameof(AfterDoEvents), true);
        Patch("finding the game's keyboard and mouse at start", Link.CreateInput, nameof(AfterCreateInput));
        Patch("Ctrl and Alt for the pad", Link.IsKeyPressed, nameof(AfterIsKeyPressed));
        Patch("reading the screen", Link.Steer, nameof(AfterSteer));
        Patch("the game's pointer without the real cursor", Link.PositionGetter, nameof(AfterPosition));
        if (PromptArt.Available) Patch("prompt pictures", Link.ArrangeContributions, nameof(AfterContributions));
        Patch("the overlay above windows", Link.FrameControls, nameof(AfterFrameControls));
        Patch("the D-pad in the settings", Link.SettingsDraw, nameof(AfterSettingsDraw));
        return frame;
    }

    static void AfterDoEvents(object __instance) => Frame.Run(__instance);

    static void AfterCreateInput(object __result)
    {
        try { if (__result is IInputContext context) Replay.Capture(context); }
        catch (Exception e) when (e is not OutOfMemoryException) { Health.Error("capturing the input", e); }
    }

    static void AfterIsKeyPressed(Key key, ref bool __result)
    {
        if (!__result && Replay.IsVirtuallyHeld(key)) __result = true;
    }

    static void AfterPosition(ref System.Numerics.Vector2 __result) => VirtualCursor.AfterPosition(ref __result);

    static void AfterSettingsDraw(object __instance) => Screen.SettingsDrawn(__instance);

    static void AfterSteer(object __instance, bool final)
    {
        if (!final) Screen.Sample(__instance);
    }

    /// <summary>After <c>UiHost.ArrangeContributions</c> filled the frame's overlay list (the list <c>Arrange</c> returns).</summary>
    static void AfterContributions(List<UiControl> result) => PromptArt.AfterArrange(result);

    /// <summary>
    /// After the interface's last frame step (<c>AddFrameControls</c>: speech, context menu, feedback button): the mod's controls move to the end, so
    /// the keyboard, wheels and prompts draw above windows and a modal window's dark backdrop. Its root takes no clicks, so nothing below is blocked.
    /// </summary>
    static void AfterFrameControls(List<UiControl> controls)
    {
        try
        {
            int first = controls.FindIndex(c => Overlay.Owns(c.Name));
            if (first < 0) return;
            var ours = new List<UiControl>();
            for (int i = first; i < controls.Count; i++)
                if (Overlay.Owns(controls[i].Name)) ours.Add(controls[i]);
            if (ours.Count == controls.Count - first) return;   // already last
            controls.RemoveAll(c => Overlay.Owns(c.Name));
            controls.AddRange(ours);
        }
        catch (Exception e) when (e is not OutOfMemoryException) { Health.Error("the overlay above windows", e); }
    }
}
