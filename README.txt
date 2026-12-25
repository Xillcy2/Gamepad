Gamepad - Xbox and PlayStation controller support for Meitou
=============================================================

Play Kenshi in Meitou with an Xbox or PlayStation pad. The pad drives the game the way a mouse and keyboard
do, so every screen works: the world, the inventory, trade, the map, menus, the settings, building. The camera
moves with the other stick at the speed you push it, a strip at the top shows what each button does on the
screen you are on, and a second line under it tells you what you can do with the thing you point at.

Needs the newest Meitou: built and tested on Meitou 0.48.0, and it needs 0.48.0 or newer (a Meitou code mod: Kenshi.exe cannot
load it).

Install
-------
1. Put the Gamepad folder in Kenshi\mods (or subscribe on the Workshop).
2. In the Meitou launcher, tick Gamepad (it is a code mod: ticking it is all it needs).
3. Plug in or pair the pad, start the game. The log says "Gamepad: ready: GLFW, '<your pad>'".

Controls (Xbox / PlayStation)
-----------------------------
In the world
  Left stick            move the pointer (at the screen edge it pans the camera); it bends onto people near it
  Right stick           pan the camera (tilt sets the speed)
  LB / L1 held          right stick turns (left/right) and zooms (up/down); D-pad up/down tilts,
                        D-pad left/right shows the floor below / above (buildings with floors)
  A / Cross             select; hold and move for a selection box
  RT / R2               order: tap for the order on the pointer (the strip says which: Mine, Loot, Pick up,
                        Attack, Talk, Open ...), hold for the game's menu of every order (the pointer jumps to its
                        first row; D-pad to choose, let go to give it, B to close it)
  Y / Triangle          over something with options: its best extra option (the strip's second line names it:
                        Add to jobs, Pick up, Put in bed, First aid, Unlock, Open doors ...); else the inventory.
                        Hold: character stats
  X / Square            pause or resume; hold for the next speed (1x, 2x, 5x). X is never anything else.
  B / Circle            close the top window
  LT / L2 held          the stances: the strip shows them, lit when on. With LT held:
                          A Block, B Passive, X Hold position, Y Ranged,
                          D-pad up Sneak, down Jobs, left Medic, right Rescue
  RB / R1 held          Shift: add to the selection, queue orders
  D-pad left / right    previous / next character (the camera goes to them)
  D-pad up              select the whole squad (hold: next squad)
  D-pad down            stop
  Left stick press      highlight signs, outlines and item labels (the game's Alt)
  Right stick press     the camera follows the selected character (press again, or pan, to stop)
  View / Create         the map window (hold: build mode)
  Menu / Options        the game menu
Over the HUD (portraits, orders, the jobs list, a building's panel and its upgrades)
  the D-pad jumps between its buttons and the right stick scrolls the list under the pointer; every other
  button stays as in the world.
In a window (the pointer over a window, menus, the title, the settings)
  A click (press an item to lift it, press again to place it), RT right click (quick-move, buy/sell one),
  B close / put a lifted item back, X pause (hold: next speed), Y inventory, RB Shift (a whole stack),
  D-pad jumps the pointer to the next button, item or slot that way (it stays in the window while it can),
  right stick scrolls the list under the pointer, left stick press: keyboard.
  In a person's grid, a bag, a box or a trader's stock the D-pad steps one cell at a time (empty cells too, to
  place a lifted item) and scrolls a bag one row past its edge; on a list it steps row by row and scrolls the
  list. Over the map window LB / RB flip its tabs (Map, Faction, Research, Crafting, Squads, Dialogue, AI); RB
  held is still Shift (the Squads tab swaps people with it). Over the map itself the right stick pans the map,
  and with LT held zooms it (fully zoomed out the map cannot pan: zoom in first).
  Save and load windows: Y deletes the selected save (the game asks first).
  Settings: the D-pad goes row by row through the settings (the page scrolls when it reaches the bottom or
  the top of what shows), left / right move a slider one step, A changes a row (on a slider A grabs the knob:
  it does not move the slider), LB / RB scroll a page, B closes the settings.
In build mode
  A place (again for each copy; walls: A at the start, A at the end), RT clear the building or the wall being
  laid, X confirm: build what you placed (the build window's Confirm), B undo the last piece, hold B for a
  second: cancel all (with something placed it asks first: hold B again to throw it away, X builds it),
  D-pad left/right turn, up/down raise/lower, RB held: fine height steps, LB + D-pad left/right slope,
  Y jumps the pointer into the build window and back, right stick pans the camera, hold View: done (builds
  what you placed and leaves build mode). Over the build window B undoes too (never closes it: that would
  throw the plan away), X confirms, Y goes back to the world.
On-screen keyboard (when a text box is picked with the pad)
  D-pad or stick move, A type, B delete, X space, Y capitals, LT symbols, LB/RB move the cursor,
  Menu or RT enter, View done.

The strip's second line
  Point at something with people selected and a second line appears under the strip: its name, what RT does
  there, what Y does, and how many more orders the game's menu has (hold RT for them). Y only ever offers
  everyday things (picking up or looting the downed, first aid, putting in bed, opening, adding to jobs ...):
  attacking someone peaceful, kidnapping, stealing, lockpicking, breaking a prisoner out or dismantling stay in
  the game's menu, so one press of Y never starts a fight or a crime. Your own standing people get no options
  (pointing at them is for selecting them).
  Your buildings: RT names what a quick right click does there (Mine, Use, Haul, Train, Sit, Man turret, Open,
  Build, Repair) and Y adds it to jobs (the game's Shift + right click). With RB (Shift) held RT's word says
  "Add to jobs" where Shift makes it a job. A house, wall, gate, generator or light shows its name and its
  menu (hold RT), and Y opens, closes, locks or unlocks its doors or repairs it.
  Where the press itself opens the game's menu (a cage, another faction's locked door) RT says "Options".
  Picking a lock, stealing an item or taking from a shop's chest needs the highlight button (LS) held with RT:
  the strip says so ("Steal (hold LS)").
  A town building shows its name and owner and A selects it: Meitou gives town buildings no orders yet (no
  machine window or menu), so there is nothing else to offer. With nobody selected the line says so.

Settings
--------
Settings > Mod settings > Gamepad: the reader (GLFW or SDL3), prompts, pointer stick, speed and precision,
slowing over buttons, the pull toward people, dead zone, camera speeds, scroll speed, hold time, Y for what
you point at (on/off), the on-screen keyboard, rumble, light bar, touchpad, motion aiming, what each button
does in the world, and the eight stances on LT.

Every layer can be changed in Gamepad.layout.json: copy Gamepad.layout.example.json and edit it (F10 >
Gamepad: reload Gamepad.layout.json applies it at once).

Readers
-------
GLFW (default, built into the game): Xbox pads (XInput, up to 4), DualShock 4 (both versions, Sony's wireless
  adapter), DualSense and DualSense Edge. No rumble.
SDL3 (choose it on the settings page, then restart): the same pads over USB and Bluetooth, plus rumble when
  your people are hit, the touchpad as a mouse, motion aiming (gyro) and the light bar.
Only one reader reads the pad (SDL3 changes how a Bluetooth PlayStation pad reports, which confuses other
readers until the pad is turned off and on).

Good to know
------------
- If Steam Input, reWASD or JoyToKey also turns the pad into a mouse, every press counts twice: turn that off
  for Meitou (the mod says so when it notices).
- Version 2.2.2: made for Meitou 0.48.0. The D-pad's floor up and floor down use the game's own floor arrows again.
- Version 2.2.1: made for Meitou 0.28.2, which changed how the game holds the player's game session (for multiplayer):
  the pad could not drive the game there. Needs it or newer.
- Version 2.2.0: made for Meitou 0.23.1 and needs it or newer. The button pictures in the prompts show again: 0.23 shortened the game
  step the mod used to turn the prompts' marked boxes into pictures, so the game folded it into its caller and the pictures could be empty
  boxes; the mod now uses the larger step inside it. A Gamepad.layout.json from 1.x or 2.0 is no longer translated: an action this version
  no longer has (the wheels, "build.apply", now "build.confirm") is skipped and named in the log.
- Version 2.1.3: on Meitou 0.22 and later the order buttons press the right keys again. 0.22 added the build keys to the
  game's list of key actions, and Block, Hold, Passive, Jobs, Ranged, Sneak, Taunt, Run speed, Medic, Rescue, Prospect, Rest and
  Put down had pressed a build key or another order's key since (Medic toggled Block, Put down toggled Ranged, Run speed paused the game).
- Version 2.1.2: works on Meitou 0.21 and 0.22. A cage's options and Mine / Add to jobs on a rock were missing there (the game gave those two a new
  setting), and the stolen-goods hint on shop chests follows the game's new rule: only a shop's own counter asks for the highlight button.
- Version 2.1.1: on Meitou 0.17.3 and later the pad again knows a shop's stock chest: it says Steal and that the
  highlight button is needed (0.17.3 moved the game's shop test, and the pad had taken every shop chest for a plain one).
- Version 2.1 fixes building with the pad: X confirms the plan (it used to place one more copy), and no button
  throws a plan away by accident. Better buttons for buildings, the D-pad in inventories, the settings, the
  HUD and lists, and the map pans with the right stick.
- Version 2.0 has no wheels. Pick up and loot are RT (the quick order) or Y (the extra option) on the body, or
  rows of the game's menu (hold RT). A Gamepad.layout.json from 1.x still works: the log lists what moved.
- Hardware mouse on: the game draws no pointer of its own; with "Game's pointer only" the mod draws one.
- Wayland: a program cannot move the mouse cursor there; the mod moves the game's pointer instead (by itself).
- F10 > Gamepad: status shows the reader, the pad, live sticks and triggers, the mode and the last action.
  F10 > Gamepad: record the pad saves what the pad does to a file, for bug reports.

Actions for Gamepad.layout.json
-------------------------------
  none               Nothing  [typing, world/window/build]
  click              Click (left mouse button): select, press, lift  [world/window/build]
  command            Order (right mouse button): tap for the order, hold for the menu  [world/window/build]
  shift              Shift: add to the selection, queue the order  [world/window/build]
  highlight          Highlight signs, outlines and item labels  [world, build]
  camera.layer       Camera: right stick turns and zooms  [world, build]
  layer.stances      Stances: held, the strip shows the stances on the face buttons and the D-pad  [world]
  layer.mapzoom      Over the map: held, the right stick zooms it instead of panning  [window]
  camera.tiltup      Tilt the camera up  [world, build]
  camera.tiltdown    Tilt the camera down  [world, build]
  build.rotleft      Turn the building left  [build]
  build.rotright     Turn the building right  [build]
  build.raise        Raise the building  [build]
  build.lower        Lower the building  [build]
  build.tiltup       Tilt the building up (the game's slope keys)  [build]
  build.tiltdown     Tilt the building down (the game's slope keys)  [build]
  osk.back           Keyboard: delete the letter before  [typing]
  osk.caretleft      Keyboard: move the cursor left  [typing]
  osk.caretright     Keyboard: move the cursor right  [typing]
  close              Close the top window  [world/window/build]
  menu               Game menu (Esc)  [world/window/build]
  pause              Pause or resume  [world/window/build]
  speed.next         Next game speed (1x, 2x, 5x)  [world/window/build]
  speed.1            Game speed 1x  [world/window/build]
  speed.2            Game speed 2x  [world/window/build]
  speed.3            Game speed 5x  [world/window/build]
  inventory          Inventory  [world/window/build]
  stats              Character stats  [world/window/build]
  map                World map  [world/window/build]
  faction            Faction  [world/window/build]
  research           Research  [world/window/build]
  crafting           Crafting  [world/window/build]
  build              Build  [world/window/build]
  help               Tutorials  [world/window/build]
  squad.next         Next squad  [world]
  squad.all          Select the whole squad  [world]
  char.next          Next character  [world]
  char.prev          Previous character  [world]
  char.focus         Centre the camera on the selected character  [world, build]
  char.follow        The camera follows the selected character (again: stops)  [world, build]
  stop               Stop  [world]
  keyboard           On-screen keyboard  [window]
  build.undo         Undo the last piece (or the wall being laid)  [window, build]
  build.confirm      Confirm: build what you placed and leave build mode (the build window's Confirm)  [window, build]
  build.exit         Done: build what you placed (if anything) and leave build mode  [build]
  build.cancel       Cancel all: leave build mode and throw away what you placed (asks first when something is placed)  [window, build]
  build.jump         Jump the pointer to the build window's list, and back to the world  [window, build]
  floor.up           View the floor above (the game's floor up key)  [world]
  floor.down         View the floor below (the game's floor down key)  [world]
  save.delete        Delete the selected save (the save and load windows; the game asks first)  [window]
  page.up            Page up (the settings: scroll up a page)  [window]
  page.down          Page down (the settings: scroll down a page)  [window]
  context            The extra option for what is under the pointer (the strip's second line names it)  [world]
  tab.prev           The previous tab of the window under the pointer  [window]
  tab.next           The next tab of the window under the pointer  [window]
  quicksave          Quicksave  [world/window/build]
  screenshot         Screenshot  [world/window/build]
  hideui             Hide the interface  [world/window/build]
  order.block        Block  [world]
  order.hold         Hold position  [world]
  order.passive      Passive  [world]
  order.jobs         Jobs  [world]
  order.ranged       Ranged  [world]
  order.sneak        Sneak  [world]
  order.taunt        Taunt  [world]
  order.runspeed     Run speed  [world]
  order.medic        Medic  [world]
  order.rescue       Rescue  [world]
  order.rest         Rest  [world]
  order.putdown      Put down  [world]
  order.prospect     Prospect  [world]
  osk.press          Keyboard: type the key  [typing]
  osk.space          Keyboard: space  [typing]
  osk.shift          Keyboard: capitals  [typing]
  osk.enter          Keyboard: enter  [typing]
  osk.done           Keyboard: close it  [typing]
  osk.symbols        Keyboard: symbols  [typing]
  snap.up            Jump the pointer to the button above  [window]
  snap.down          Jump the pointer to the button below  [window]
  snap.left          Jump the pointer to the button to the left  [window]
  snap.right         Jump the pointer to the button to the right  [window]
  osk.up             Keyboard: up  [typing]
  osk.down           Keyboard: down  [typing]
  osk.left           Keyboard: left  [typing]
  osk.right          Keyboard: right  [typing]

Changelog
---------
2.1 (2026-11-09)
- Building: X confirms the plan (it used to place one more copy). B undoes; only a one-second hold of B cancels
  everything, and with something placed it asks first. Hold View builds what you placed and leaves build mode.
  B over the build window undoes instead of closing it. Y jumps the pointer to the build list and back. RB held:
  fine height steps. LB + D-pad left/right: the floor below or above.
- The second line: your own buildings say what RT does there (Mine, Use, Haul, Farm, Train, Sit, Man turret,
  Open, Build, Repair) and Y adds them to jobs; houses, walls and gates show their name and Y works their doors;
  town buildings show their owner; cages say "RT Options"; picking locks and stealing (also from a shop's chest)
  say "(hold LS)". Y no longer offers breaking a prisoner out, and never loots a chest.
- Windows: the D-pad reaches every inventory cell and slot (cell by cell; bags and trader stock scroll a row at
  a time), steps through lists and the HUD, and goes row by row through the settings (the page scrolls along,
  left / right move sliders, A no longer jumps a slider to the middle). The right stick pans the map (fully
  zoomed out it says to zoom in first). X pauses in windows; Y deletes a save in the save window.
2.0 (2026-11-09)
- No more wheels: the buttons follow what you point at; a second line names it and what RT and Y do there.
  Y only offers everyday things. Hold LT for the 8 stances. X is always pause. Hold RT for the order menu.
  LB / RB flip the map's tabs, hold View for build mode, D-pad left/right brings the camera to each character,
  right stick press follows; the pointer bends onto people it passes near. A 1.x layout file still works.
1.1 (2026-11-09)
- Works on the Meitou 0.17.2 nightlies as well as 0.16.1 to 0.17.1 (one download, both builds).
1.0 (2026-11-07)
- First release.

Credits
-------
SDL3 (zlib licence) through ppy/SDL3-CS (MIT licence). Prompt pictures drawn with Exo 2 (SIL Open Font Licence).
