using Meitou.Game.Host.Input;

namespace Gamepad;

/// <summary>
/// The game's key actions the pad presses (each by the key the player bound to it), as the RUNNING game numbers them: each is looked up by its
/// name. Meitou 0.22.0 put eight build-mode actions (BuildRotateLeft to BuildApply) into the middle of InputAction, so every action after them
/// moved up by eight, and a number compiled into a mod named another action until the mod was rebuilt (Medic toggled Block, Put down toggled
/// Ranged, Run speed paused the game). A later Meitou may insert actions again; by name, the pad keeps pressing the right ones. The number this
/// build was made with (0.23.1) is kept only if a game ever lacks the name.
/// </summary>
static class GameActions
{
    internal static readonly InputAction ChangeSquad = Of(nameof(InputAction.ChangeSquad), InputAction.ChangeSquad);
    internal static readonly InputAction Command = Of(nameof(InputAction.Command), InputAction.Command);
    internal static readonly InputAction CycleRunSpeed = Of(nameof(InputAction.CycleRunSpeed), InputAction.CycleRunSpeed);
    internal static readonly InputAction FloorDown = Of(nameof(InputAction.FloorDown), InputAction.FloorDown);
    internal static readonly InputAction FloorUp = Of(nameof(InputAction.FloorUp), InputAction.FloorUp);
    internal static readonly InputAction FocusCharacter = Of(nameof(InputAction.FocusCharacter), InputAction.FocusCharacter);
    internal static readonly InputAction Highlight = Of(nameof(InputAction.Highlight), InputAction.Highlight);
    internal static readonly InputAction Medic = Of(nameof(InputAction.Medic), InputAction.Medic);
    internal static readonly InputAction NextCharacter = Of(nameof(InputAction.NextCharacter), InputAction.NextCharacter);
    internal static readonly InputAction Pause = Of(nameof(InputAction.Pause), InputAction.Pause);
    internal static readonly InputAction PreviousCharacter = Of(nameof(InputAction.PreviousCharacter), InputAction.PreviousCharacter);
    internal static readonly InputAction Prospect = Of(nameof(InputAction.Prospect), InputAction.Prospect);
    internal static readonly InputAction PutDown = Of(nameof(InputAction.PutDown), InputAction.PutDown);
    internal static readonly InputAction QuickSave = Of(nameof(InputAction.QuickSave), InputAction.QuickSave);
    internal static readonly InputAction Rescue = Of(nameof(InputAction.Rescue), InputAction.Rescue);
    internal static readonly InputAction Rest = Of(nameof(InputAction.Rest), InputAction.Rest);
    internal static readonly InputAction Screenshot = Of(nameof(InputAction.Screenshot), InputAction.Screenshot);
    internal static readonly InputAction Select = Of(nameof(InputAction.Select), InputAction.Select);
    internal static readonly InputAction SelectAll = Of(nameof(InputAction.SelectAll), InputAction.SelectAll);
    internal static readonly InputAction Speed1 = Of(nameof(InputAction.Speed1), InputAction.Speed1);
    internal static readonly InputAction Speed2 = Of(nameof(InputAction.Speed2), InputAction.Speed2);
    internal static readonly InputAction Speed3 = Of(nameof(InputAction.Speed3), InputAction.Speed3);
    internal static readonly InputAction StopMovement = Of(nameof(InputAction.StopMovement), InputAction.StopMovement);
    internal static readonly InputAction ToggleBlock = Of(nameof(InputAction.ToggleBlock), InputAction.ToggleBlock);
    internal static readonly InputAction ToggleBuild = Of(nameof(InputAction.ToggleBuild), InputAction.ToggleBuild);
    internal static readonly InputAction ToggleCharacterStats = Of(nameof(InputAction.ToggleCharacterStats), InputAction.ToggleCharacterStats);
    internal static readonly InputAction ToggleCrafting = Of(nameof(InputAction.ToggleCrafting), InputAction.ToggleCrafting);
    internal static readonly InputAction ToggleFaction = Of(nameof(InputAction.ToggleFaction), InputAction.ToggleFaction);
    internal static readonly InputAction ToggleHelp = Of(nameof(InputAction.ToggleHelp), InputAction.ToggleHelp);
    internal static readonly InputAction ToggleHold = Of(nameof(InputAction.ToggleHold), InputAction.ToggleHold);
    internal static readonly InputAction ToggleInterface = Of(nameof(InputAction.ToggleInterface), InputAction.ToggleInterface);
    internal static readonly InputAction ToggleInventory = Of(nameof(InputAction.ToggleInventory), InputAction.ToggleInventory);
    internal static readonly InputAction ToggleJobs = Of(nameof(InputAction.ToggleJobs), InputAction.ToggleJobs);
    internal static readonly InputAction ToggleMap = Of(nameof(InputAction.ToggleMap), InputAction.ToggleMap);
    internal static readonly InputAction TogglePassive = Of(nameof(InputAction.TogglePassive), InputAction.TogglePassive);
    internal static readonly InputAction ToggleRanged = Of(nameof(InputAction.ToggleRanged), InputAction.ToggleRanged);
    internal static readonly InputAction ToggleResearch = Of(nameof(InputAction.ToggleResearch), InputAction.ToggleResearch);
    internal static readonly InputAction ToggleSneak = Of(nameof(InputAction.ToggleSneak), InputAction.ToggleSneak);
    internal static readonly InputAction ToggleTaunt = Of(nameof(InputAction.ToggleTaunt), InputAction.ToggleTaunt);

    /// <summary>The running game's action of that name; <paramref name="built"/> when it has none.</summary>
    static InputAction Of(string name, InputAction built) => Enum.TryParse<InputAction>(name, out var action) && Enum.IsDefined(action) ? action : built;
}
