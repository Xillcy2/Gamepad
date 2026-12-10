using Meitou.Modding;

namespace Gamepad;

/// <summary>
/// Gamepad: play Meitou with an Xbox or PlayStation pad. The pad drives the game the way a mouse and keyboard do (the pointer on a stick, clicks,
/// keys by the player's own bindings), the camera moves with the other stick at the speed it is pushed, and a prompt strip shows what the buttons do
/// on each screen. Design and the control scheme: docs/design.md.
/// </summary>
public sealed class GamepadMod : IMod
{
    public void Initialize(ModContext c)
    {
        Health.Init(c);
        var missing = Link.Find();
        foreach (string m in missing) Health.Warn($"not found in this game: {m}");
        RegisterSettings(c);
        PromptArt.Check(c.Folder);
        Frame.Init(c);
        if (!Hooks.Apply(c))
        {
            Health.Warn("the frame loop could not be joined: the pad does nothing on this game");
            return;
        }
        c.AddUi(new Overlay());
        c.AddCombatHitFeed(Feedback.OnHits);
        c.AddDebugCommand("Gamepad: status", _ => Frame.Status());
        c.AddDebugCommand("Gamepad: record the pad (again to stop)", _ => Frame.ToggleRecording());
        c.AddDebugCommand("Gamepad: reload Gamepad.layout.json", _ => { Frame.Reconfigure(); return "layout re-read (see the log for problems)"; });
        c.Log($"loaded: {Options.Current.Describe()}{(Health.OffParts.Count > 0 ? $"; off: {string.Join(", ", Health.OffParts)}" : "")}");
    }

    /// <summary>The mod's group on Settings &gt; Mod settings; every change there rebuilds <see cref="Options.Current"/>.</summary>
    static void RegisterSettings(ModContext c)
    {
        var page = new SettingsPage();
        var group = c.AddSettings(page);
        Options.Current = page.ToOptions();
        group.Changed += _ => Options.Current = page.ToOptions();
    }
}
