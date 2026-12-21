# S.H.E.L.T.E.R. — User Manual

This manual is for **S.H.E.L.T.E.R.**, a Unity plugin that runs in Play mode. It makes and edits original Fallout 1 and Fallout 2 `.MAP` files, makes dialogues and quests, edits the world map and starts the game on a test map.

This is the manual of version **0.5.2**. All drawing features (**Road brush**, **Draw building**, **Draw wall**, **Add door**, **Add window**, **Draw street**, **Print ruin**, **Cave planner** and **Cave modules**) are still work in progress: they are usable, but check what they draw.

The Windows program (`SHELTER.exe`, from the releases page on GitHub) is the same editor without Unity: where this manual says to press **Play**, just run it. To build it from the source, run `OFFalloutEditor.BuildScript.BuildWindowsStandalone` in Unity batch mode; it goes to `Build\SHELTER`.

The manual changes with the editor. Section 17 tells how the manual stays up to date.

## 1. Open the editor

1. Open this Unity project in Unity 6.
2. Open any scene (for example `SampleScene`) and press **Play**. The editor only runs in Play mode; there is no Unity Editor window or menu.
3. The editor fills the Game view and a new map opens. If a Fallout 2 folder is found in a common place (for example `D:\Games\Fallout 2`), the editor loads the game data at the same time.

### Start screen

The editor opens with the **Start screen**: the program's name and version, the game folder in use, and buttons for the usual first steps.

- **Back to <map> (not saved)** — go on with a map that was not saved when the editor last closed. It shows only when there is one.
- **Continue <map>** — open the map file you last opened or saved. It shows only when that file still exists.
- **New map**, **Open a map file...**, **Open one of the game's maps...**, **World map** and **How to use the editor** — the same as the toolbar buttons. The game's maps and the world map need a game folder.
- **Choose the folder...** or **Change folder...** — the same as **Game Folder...**.
- **Go to the editor**, or **Esc** — close the screen.
- **Show this screen at start** — turn it off to go straight to the editor. **Help (F1)** > **Start screen** opens it again.

The editor has a toolbar at the top, a side panel on the left and the map canvas on the right. Section 18 has more about how it runs in Play mode.

## 2. Load the game folder

The editor reads prototypes, tile names, script names, dialogue files and maps from the game folder. You do not need to unpack the archives.

1. Click **Game Folder...** in the toolbar.
2. Select the folder that holds `master.dat` and `critter.dat` (for example `D:\Games\Fallout 2`).
3. The status line shows how many prototypes, scripts and tile names were loaded.

The editor reads loose files in `data\...` and the game archives: Fallout 1 DAT1 archives and Fallout 2 DAT2 archives. You do not need to unpack them. The status line shows the archives that were opened.

For a Fallout 1 folder (for example `C:\Program Files (x86)\Steam\steamapps\common\Fallout`), the editor reads `master.dat` and `critter.dat` (DAT1) and the loose files in `data`. Fallout 1 has no `mods_order.txt`, `ddraw.ini` or `fallout2.cfg`, so no mods are loaded.

For a Fallout 2 folder, the editor also reads mods: mod archives and folders from `mods\mods_order.txt`, `PatchFileXX` entries in the `[ExtraPatches]` section of `ddraw.ini`, `patchXXX.dat` files, `sfall.dat`, `critter.dat`, the `f2_res_dat` file from `fallout2.cfg`, and `master.dat`. The status line and the "Game data loaded" message show the loaded mods.

Without a game folder you can still open and edit loose `.MAP` files, paint tiles and make dialogue files. You cannot place real prototypes, use container prototypes or run the game.

### Mods and load order

The editor uses the same file order as the game (from `ddraw.ini`):

1. `master_patches` and `critter_patches` folders from `fallout2.cfg` (usually `data`)
2. mods and folders in `mods\mods_order.txt`, from bottom to top: a later line overrides an earlier line
3. `PatchFileXX` in `ddraw.ini` `[ExtraPatches]`: a larger number overrides a smaller number
4. `patchXXX.dat`: a larger number overrides a smaller number
5. `sfall.dat`
6. `critter.dat`
7. `f2_res_patches` from `f2_res.ini`
8. `f2_res_dat` from `fallout2.cfg` (for example `mods\f2_res.dat`)
9. `master.dat`

A file in a higher step wins over the same file in a lower step. Lines in `mods_order.txt` that start with `;` or `#` are skipped. Names that do not exist are skipped. Mod `.dat` files are DAT archives. Mod folders are read as loose files. Folders and `.dat` files in `mods_order.txt` share one order: a later mod wins even when one mod is a folder and the other is a `.dat` file.

With the supplied Fallout 2 folder, the editor loads 14 mods (RPU, EcCo and the other mods in `mods\mods_order.txt`). Prototypes, tile names, scripts, dialogue files, maps and prototype lists come from the modded game data.

When you open a map from the game data, the editor uses the first match in this order: a clean `.MAP` from the load order above (folders and archives together, so a loose `.MAP` in `data\maps` wins over archive maps), then a loose `.SAV` in `data\maps` (a saved copy).

## 3. Editor choices

Below the main toolbar are three choices:

- **New map game:** Fallout 1 (MAP version 19) or Fallout 2 (MAP version 20). This sets the format of new maps and procedural maps.
- **Sfall:** adds Sfall checks to the validation. Sfall uses the standard MAP format. No extra map file is made.
- **Hi-Res Patch:** the editor edits and writes a `.edg` file next to the `.MAP` file. The high resolution patch needs this file for correct map edges. Four hex values are stored for each elevation.

The choices change the validation and the files the editor writes.

## 4. Screen layout and controls

Toolbar buttons:

- **New** — make a new empty map in the selected game format.
- **Open Map...** — open a `.MAP` or `.SAV` file from disk. A map opened from a `.SAV` has no file yet: **Save** asks for a new `.MAP`, so a saved game is never written over. Gzip `.SAV` files are unpacked when read. When the file is inside another game install (for example a mod folder such as `FOC Demo\mods\foc\maps`), the editor first loads that install as the game folder, because the map needs that game's own prototypes.
- **Open from Game...** — show a list of maps from the game data, mods and loose files. Click a name to see a picture of the whole map with its elevations and object count; click it again, or press **Open**, to open it. **Open Map...** in Play mode shows the same picture when you click a .MAP file. A loose `.MAP` in `data\maps` wins, then clean `.MAP` files from the archives and mods, then loose `.SAV` files with the same name.
- **Undo** and **Redo** — take back the last map edit, or do it again. Keys: **Ctrl+Z** (undo), **Ctrl+Y** or **Ctrl+Shift+Z** (redo). Edits made close together (typing one value, one paint drag) are one step. The editor keeps the last 40 steps. **New**, **Open** and **Open from Game** start a new history. Undo works for map data; dialogue text and Hi-Res edge values are not part of it. Undo also takes back changes to the Hi-Res map edges.
- **Save** — write the current map. Errors block saving.
- **Save As...** — write the map and the `.edg` file (when Hi-Res Patch is on) to a folder you choose. If a file with that name is already there, the editor asks first and keeps the old file once as `<name>.bak`. Saves go to a temporary file first, so a failed save never leaves a half-written map.
- **Game Folder...** — choose the Fallout game folder.
- **Test in Game** — write the map to the game folder and start the engine on it. See section 12.
- On the right, the toolbar shows the file name, or "Unsaved changes".

### Unsaved changes

- The editor keeps a copy of an unsaved map when Play mode stops or the program closes, and opens it again on the next start. When that copy cannot be opened, it stays in the folder the message names, and the editor tries again after you choose a game folder with **Game Folder...**.
- **New**, **Open** and **Reload** in the dialogue designer, the text lines, the quest editor and the world map editor ask before unsaved changes are lost. Only the map is kept for the next start; save the others before you close.
- Changes to object **Flags (hex)** and **Art FID (hex)** also count as unsaved changes.

Side tabs: **Map**, **Build**, **Objects**, **Variables**, **Check**, and on a second row **Dialogue**.

Canvas controls:

- Left click — use the active tool. A left click on the canvas also takes keyboard focus away from text fields, so the Delete key works after you edit a field.
- Right or middle drag, or Alt + left drag — move the view.
- Right click (without dragging) — switch to the **Select** tool, to pick an object already on the map. Right click again to go back to the tool you had before (for example **Place object** or **Draw building**).
- Mouse wheel — zoom in when you scroll up and zoom out when you scroll down. The point under the mouse pointer stays under the pointer.
- **Zoom -**, **Zoom +**, **Fit** on the map bar — change the zoom. **Fit** shows the whole map, centered in the canvas.
- **Hide:** **Walls**, **Roofs**, **Objects**, **Critters** on the map bar — hide that layer on the canvas, for example to see inside buildings. A lit switch means the layer is hidden. **Objects** covers items, scenery and other objects. Hidden layers are only hidden in the editor; the map file keeps them.
- Paint floor or roof: click or drag. A fast drag paints all squares between the last and the new mouse position, so the line has no gaps.
- Delete key — delete the selected object when the mouse is over the map.
- The green entrance marker and the object markers show only on their own elevation.
- The hex under the mouse pointer is marked with the game's own hex cursor (the yellow hexagon from `art\intrface\msef000.frm`) when the game folder is loaded, and with a white outline otherwise. It is drawn on top of the map, so it follows the mouse without drawing the map again. A click acts on the marked hex.
- The bottom-left text shows the last action. The top-left text shows a hint for the active tool.

**Line up desert sand** (Paint floor, Fill and Fill selection, when the brush is a sand tile `edg5000` to `edg5007`): each square gets the sand tile that belongs there. The game's desert is one picture of 10 x 10 squares; the editor learns it from the game maps and finds where it lies on your map.

**Check tab, walking:** the map is walked from the player start, through doors. A blocked start and exits nobody can reach are warnings; critters nobody can reach are a note. Objects with art past line 4096 of the .lst file are a warning.

**Dialogue designer, reply size:** a warning tells when replies do not fit the game's dialogue window (nine lines, or eight short replies) and when a node has no reply for Intelligence 3 or less.

**UI size** (**-** and **+**, right end of the line under the top bar) sets the size of all text, buttons and panels, from 100% to 160% (120% at first). The editor remembers it. A small window uses a smaller size so the bars fit. The map is drawn at the full resolution of the screen.

Tools (Build tab), in groups: **Basics** (**Select**, **Place object**, **Delete object**, **Set entrance**), **Ground** (**Paint floor**, **Paint roof**, **Fill**, **Fill selection**, **Erase**, **Road brush**), **Buildings** (**Draw building**, **Draw wall**, **Add door**, **Add window**), **Streets, ruins and caves** (**Draw street**, **Print ruin**, and the **Cave planner...** button) and **Make it playable** (**Exit grids**, **Wall blocker**).

## 5. Map tab

- **Map name (8.3)** — map file name. Use 1 to 8 characters (A-Z, 0-9, `_`, `-`, `$`, `~`) plus `.MAP`.
- **Game format** — Fallout 1 (version 19) or Fallout 2 (version 20). Changing it converts ladder data words; check the map afterwards.
- **Entering tile**, **Entering elevation**, **Entering rotation** — the player start point. The green marker on the canvas shows it.
- **Map script index** — 1-based `scripts.lst` line of the map script. 0 means no map script.
- **Map index (maps.txt)** — map index in the game map list.
- **Darkness** — map darkness value.
- **Elevations** — **Elevation 0/1/2 present** toggles. Each present elevation holds 10000 floor/roof squares and up to 40000 object hexes. Removing an elevation with objects asks first and deletes those objects.
- **View** — **Show hex dots at close zoom** and **Show tile grid**. With the grid on, the **Grid opacity** slider sets how strongly the grid lines show (5% to 100%, 10% at start).
- **Hi-Res Patch map edges (.edg)** — the four edge hex values (West, North, East, South) for each elevation, and **Reset edges to full map**. This section is shown when Hi-Res Patch is on.

The saved-game flag of a loaded file is cleared when the map is saved.

## 6. Build tab

- **Active elevation** — the elevation that all paint tools, object placement and object lists use.
- The tools are in five groups (see section 4). Under them, one panel shows the active tool: what it does and its settings.
- **Floor** and **Roof** brushes: **Tile art ID (0-4095)**, **Tile flags (0-15)**, **Keep existing flags**, quick buttons **ID - 1**, **ID + 1** and **No tile (1)**. Tile art ID 1 means no tile.
- Click or drag on the canvas to paint the floor or roof.
- **Fill floor**, **Fill roof** — fill the whole active elevation with the brush. The editor asks first. Use **Undo** to take a fill back.
- **Clear tiles** — reset floor and roof squares on the active elevation. It does nothing on an elevation that is not present.
- **Clear objects** — delete all objects on the active elevation.
- **Tile palette** — shown with the tools that use a tile (Paint floor, Paint roof, Fill, Fill selection). Search tile names from `art\tiles\tiles.lst` and click a name to use it as the floor brush.

Tile names come from the game data. When the game folder is loaded, the canvas draws the original tile and object art (FRM files) in the editor. Without game data it draws generated isometric shapes.

## 7. Objects tab

### Place an object

1. Use **Search** and **Type** (**All objects**, **Items**, **Critters**, **Scenery**, **Walls**, **Misc**, **Storage containers**) to find a prototype.
2. Click a prototype. The editor switches to the **Place object** tool.
3. Click a hex on the canvas. The object is placed on the active elevation.

New objects get unique object IDs below 18000. If the prototype has a script, the editor adds a script record for the object. Misc prototypes (for example exit grids) have no script, so they never get a script record.

Fallout 1 stairs store the destination map first and the destination tile second; Fallout 2 stairs use the other order. New stairs get both values from the prototype in the right order.

### Selected object inspector

When you select an object on the canvas with **Select** (or a storage container from the list), the top of the Objects tab shows:

- **Selected: name**, **Object ID / PID**
- **Tile**, **Rotation**, **Frame**
- **Flags (hex)**, **Art FID (hex)**
- **Light distance**, **Light intensity**
- **Type data** — the data words for the object type (for example door open flags, stairs destination, critter HP and AI packet, ammo count)
- **Script** — **scripts.lst line**, **Apply script**, **Remove script**, and the script SID
- **Inventory** — see below
- **Delete selected object**

### Storage containers

A storage container is a Fallout container prototype (an Item prototype with subtype Container). It holds items in its inventory. The game opens it as a normal lootable container.

1. In the **Storage container asset** section, pick a prototype in **Storage prototype**. Fallout 2 has 115 container prototypes; **Footlocker** is the default.
2. Click **Add storage container to map**. The container goes on the active elevation near the entering point and becomes selected. A new storage container gets an inventory capacity of at least 10.
3. To place it by hand instead, click **Pick for placing** and click the canvas.
4. **Storage containers on elevation N** lists the containers on the active elevation. Click one to select it.

Select a container (or a critter) to see what is inside it:

- Each stack shows its count, its name and its weight (per item and for the stack). Type a new count in the box to change how many there are.
- The line under the title shows the total weight and value, and for containers the volume used against how much the container holds (for example **volume 40 of 500**). Over the limit, the game may not show every item.
- **Add item**: type part of an item name, set how many in the box beside it, and click an item in the list (each shows its weight, value and kind). You can also pick an item prototype in the palette below.

In Fallout 2, loot is exactly this: what each container and critter carries. The game data has no separate loot tables.

### Inventory sorter

The inventory list works for critters and storage containers:

- **Sort inventory** — order the items by kind (weapons, ammo, armor, drugs, misc items, keys, containers), then by name. Equal ammo and misc item stacks (same PID, flags and data, not equipped) merge into one stack.
- **Collect loose items** (storage containers only) — move all loose item objects on the same elevation into the container, then sort the inventory. Other containers stay where they are. Collected items keep their scripts.
- **Storage target** — choose another storage container as the move target.
- **Move** on a stack — move that stack to the target. A partial stack move makes a new item object with a new object ID. If the item has a script, the new item gets its own copy of the script record.
- **Move all to storage** — move every stack to the target.
- Items moved into a storage container lose their equipped flags.
- **Remove** deletes a stack from the object, together with the scripts of the removed items.

Deleting an object, **Clear objects** and removing an elevation also delete the script records of the objects and of the items in their inventories, so no script is left without an owner.

## 8. Variables tab

- **Global map variables** — the map variables in the MAP header. **Add global var** and **Remove last** change the list.
- **Local map variables** — local variables for map scripts. **Add local var** and **Remove last** change the list.
- **Reserved header words (44)** — reserved header values from the file.
- **Script lists** — counts for System, Spatial, Timed, Item and Critter script records. The editor keeps loaded script records and adds new object scripts when needed.

## 9. Check tab

- **Validate now** — run the checks again.
- **Fit map** — fit the map on the canvas.
- **User manual** — open this manual.
- **Restore game files (undo Test in Game)** — shown after **Test in Game** changed the game folder. See section 12.
- **Output files** — the files the editor will write: `.MAP`, `.edg` (Hi-Res Patch only), and a note for Sfall.
- The list shows each issue as Error, Warning or Info. Errors block saving. Warnings report unusual data, for example duplicate object IDs, missing Hi-Res edges, a saved-game flag, or a No Save object.

The checks cover the header, map name, entering point, tile blocks, objects, prototype data, inventory, scripts, Sfall choices and Hi-Res Patch edges.

## 10. Dialogue tab

The Dialogue tab is about conversations with NPCs. In the Play mode editor it starts with two buttons: **Open dialogue designer** and **Open quest editor**. Below them, **Text lines (.MSG files)** edits the raw numbered text lines of a message file.

### Dialogue designer (Play mode)

A dialogue is what an NPC says, the replies the player can pick, what each reply needs and what it does. The designer shows it as a graph on its own screen.

- **Nodes** are boxes: the title, what the NPC says, and the player replies under it. The node that opens the talk is green and marked **START**.
- **Arrows** go from a reply to the node it leads to. A reply with a roll also has a red dot: its red arrow is where a failed roll goes. A reply with no arrow ends the dialogue (**[end]**).
- In the reply rows, **?** means the reply has conditions, **%** a roll and **!** results.
- Drag a node by its title. Drag from a reply's dot to a node to link the reply to it; drop on empty space to make a new node there. Right or middle drag moves the view. Double-click empty space to add a node.
- **Add node** and **Delete node** in the bar. **Save** and **Save As...** keep the dialogue as a `.json` file (in `<game>\scripts_src` by default); **Open...** reads one back.

Click empty space to edit the **Dialogue** settings: the script name (up to 8 letters), the NPC name, the **scripts.lst line** of the NPC's script (the game finds the text by it; the editor offers the line when the script name is already listed), and the line the NPC floats when it will not talk. **When the NPC talks** lists the start rules: the first rule whose conditions all pass picks the opening node.

Click a node to edit its title, what the NPC says, the results **When the NPC says it**, and its replies. Click a reply to edit:

- its text, and which Intelligence sees it: **Any**, **Normal (4+)**, **Smart (7+)** or **Dumb only (3 or less)**,
- the NPC's reaction (good, neutral, bad) and where it **Goes to**,
- **Shown only when** — conditions. Each is one of: a **Skill**, a **SPECIAL stat**, **Level**, **Gender**, an **Item carried** (and how many), a **Global variable**, a **Local variable**, **Karma**, a **Perk**, a **Trait**, or a **Quest stage**, compared with **at least**, **at most**, **is**, **is not**, **more than** or **less than** a number. Items, variables and quests have a **Find** box: type part of the name and click the match.
- **When chosen** — results: **Give item**, **Take item**, **Set global**, **Add to global**, **Set local**, **Add to local**, **Karma**, **Give XP**, **Set quest stage**, **Open barter**, **Start combat**.
- **Roll** — a **Skill roll** or **SPECIAL roll** with a modifier, and where to go **If the roll fails**.

**Test / Simulate** plays the dialogue as the game would. Set up the test character on the right: SPECIAL, level, karma, gender, any skill, and every item, variable, perk and trait the dialogue checks. Click **Restart** to start again with the new values. Click a reply to pick it. Rolls can be real dice, **always pass** or **always fail**. With **Show hidden replies and why** on, replies the character cannot see are listed with the reason (for example "needs: Carries at least 1 x Bottle Caps (has 0)"). Results show in the conversation as they happen, and **Character now** shows the items and variables after them. The current node is selected in the graph.

**Export to game** checks the dialogue, then asks if it would replace files it did not write itself (each old file is kept once as `.bak`), and writes:

- `<game>\scripts_src\<name>.ssl` — the script source. It uses only built-in script commands, so it needs no header files.
- `<game>\data\text\english\dialog\<NAME>.MSG` — the text: the refusal line is 100, each node's NPC line is 200, 220, 240 and so on, and its replies follow it (201, 202, ...).
- With **sslc.exe** set (sfall's script compiler, under **Export** in the dialogue settings), it also compiles `<game>\data\scripts\<name>.int`. Without it, compile the `.ssl` yourself.
- The settings panel lists problems that block export, and warnings. One warning: a dialogue that uses local variables needs `# local_vars=N` (or more) on its line in `scripts.lst`; export checks the game's `scripts.lst` and says when the number is too low.
- **Test**: like in the game, ranks of the Smooth Talker perk count as extra Intelligence when the simulator decides which replies show.

The NPC's script must be the line set in **scripts.lst line**, and that line needs enough local variables for the local variables the dialogue uses.

### Quest editor (Play mode)

Each Pip-Boy quest is a global variable that holds its stage. The Pip-Boy lists the quest under its place once the variable reaches the **shown** stage, and marks it done at the **done** stage. The quest editor reads the game's `data\quests.txt`, the quest texts in `quests.msg` and the place names in `map.msg`.

- The left list shows the quests by place. **Find** filters it. Click a quest to edit its Pip-Boy text, the place it is **Listed under**, its variable (with a **Find** box), **Shown from stage**, **Done from stage** and a note.
- **New quest** adds a quest with a new global variable, under the place of the selected quest. **Delete quest** removes it from the list.
- **Save to game folder** writes `data\data\quests.txt` and `data\text\english\game\quests.msg` as loose files. New quests also add their variables to `data\data\vault13.gam`; saved games made before that will not have the new variables, so start a new game to test. Files that were already there are kept once as `.bak`.
- In the dialogue designer, use the condition **Quest stage** and the result **Set quest stage** to move a quest on.

### World map editor (Play mode, Fallout 2)

Click **World Map** in the top bar to edit the locations of the Fallout 2 world map (`data\city.txt`). Load the game folder first. Fallout 1 keeps its locations inside the game program, so it cannot be edited here.

- The world map picture shows every location as a circle: green if it is **Known at the start of the game**, grey if it is hidden until a script or the player finds it, orange for the picked one.
- Click a circle to pick it and drag it to move it. Right drag pans the map, the wheel zooms. The list on the right (with **Find**) picks a location and moves the map to it.
- Each location has a **Name**, **World X** and **World Y** (pixels on the world map), **Circle size** (Small, Medium, Large), **Locked** (Not set, Off, On), and the **Town map art** and **Town map label art** numbers (-1: no town map; travel goes straight to entrance 0).
- **Entrances** are the ways in: each has **On**, the map (from `data\maps.txt`), its spot on the town map (**Town map X/Y**), and the **Elevation**, **Hex** and **Facing** to start on (-1: the map's own start). **Open map** opens that map in the editor. **Add entrance** adds one (up to 10); **x** removes one.
- **New location** adds a location in the middle of the view, with an entrance to the map you have open if it is in `maps.txt`. New locations can be removed again; the game's own locations cannot, because scripts find locations by number. Untick **Known at the start of the game** to hide one instead.
- **Save to game folder** writes `data\data\city.txt` as a loose file (an existing one is kept as `city.txt.bak` the first time). **Reload** reads it again from the game data. Saved games keep world map state, so start a new game to see the changes.
- A new map needs its own line in `data\maps.txt` before an entrance can use it.
- **Undo world map** and **Redo world map** (or **Ctrl+Z** and **Ctrl+Y** when no text field has focus) take back and redo changes to the locations: moves, fields, entrances, new and removed locations. A change counts once it is finished (a drag ends or you leave a text field). The undo list is emptied when you reload.

### Text lines (.MSG files)

1. Click a dialogue name from the game data to open it, or click **New dialogue**. **Find dialogue** filters the list. **Reload** reads the file again from the game data.
2. **File name (8.3 .MSG)** — 1 to 8 characters (A-Z, 0-9, `_`, `-`) plus `.MSG`.
3. Each line has **Message ID**, **Sound** and text. Scripts show a line by its message ID. A warning appears for duplicate IDs, empty text or a bad file name.
4. **Add line** adds a line with the next free ID (steps of 100). **Remove line** deletes a line.
5. **Save to game folder** writes `<game>\data\text\english\dialog\<NAME>.MSG`. The game reads this loose file before `master.dat`.
6. **Save As...** writes the file to any folder.

The file uses the `{id}{sound}{text}` format with CRLF line ends. The editor keeps comment lines that start with `#`, empty lines and the original line wrapping: a file you open and save without changes stays the same byte for byte. A message you change is written on one line. Comments above a line you remove are removed with it.

## 11. Map generator

The map generator is not ready yet, so it is not in this version. Work on it continues on the `feature/map-generator` branch.

## 12. Test in Game

**Test in Game** runs the current map in the game engine.

1. Load the game folder and open or make a map. The Check tab must show no errors.
2. Click **Test in Game**. The editor:
   - writes the map to `<game>\data\maps\<NAME>.MAP`,
   - writes `<NAME>.edg` there too when Hi-Res Patch is on,
   - sets `StartingMap=<NAME>.MAP` in the `[Misc]` section of `<game>\ddraw.ini`,
   - starts the engine. `fallout2.exe` is preferred, then `fallout2-ce.exe`, `fallout2HR.exe`.
3. In the game main menu, choose **New Game**. Sfall loads the test map instead of the first map.

**Test in Game** starts the same engine as the "Launch Fallout 2" shortcut in the supplied folder (`fallout2.exe`). This engine uses sfall from `ddraw.dll`, and sfall loads the mods in `mods\mods_order.txt` and the settings in `ddraw.ini`. Loose files in `data\maps` have higher priority than mod files, so the test map loads together with the mods. The dialog shows the mods that the editor loaded. The editor needs the game folder to be loaded for this mod list; it does not change `mods_order.txt` or `ddraw.ini` mod settings.

Backups:

- The first test keeps the original `ddraw.ini` as `ddraw.ini.ofeditor.bak`.
- When the test replaces a map or `.edg` file that is already in `data\maps` (for example `ARTEMPLE.MAP`), the editor first keeps the original as `<NAME>.MAP.ofeditor.bak`. Later tests keep that same first backup.
- The list of files the tests changed is in `<game>\ofeditor_test_files.txt`.
- With Hi-Res Patch off, an old `.edg` file from an earlier test is removed, so it does not change the new map.

To undo the test, click **Restore game files (undo Test in Game)** in the Check tab. Map files you saved yourself after the test are left alone. The editor:

- puts the original `StartingMap` line back in `ddraw.ini`. Other changes you made to `ddraw.ini` after the test stay.
- puts back the map and `.edg` files that the test replaced, and deletes the ones that only the test added. A file you changed after the test (for example saved over it) is left alone, with its backup, and the message names it.
- deletes the backup files.

The editor reads and writes `ddraw.ini` byte for byte, so comments in other languages stay as they are.

Notes:

- **Test in Game** works with Fallout 2 and sfall only. It needs sfall (a `ddraw.ini` with a `[Misc]` section).
- With a Fallout 1 folder, the editor finds `falloutw.exe` but does not start it. It shows a message that Fallout 1 has no sfall `StartingMap` setting. Fallout 1 game data, map editing, saving and validation work in the other tabs.
- A Fallout 2 engine needs a Fallout 2 map (version 20).
- Until you click **Restore game files**, the game uses the test map instead of the original map with the same name, also in a normal game.
- Close the game before you run **Test in Game** again on a changed map.

## 13. Save and put the map in the game

1. Open the **Check** tab and fix all errors.
2. Click **Save As...** and write the map into the game's `data\maps` folder, or into a copy.
3. With Hi-Res Patch on, keep the `.edg` file next to the `.MAP` file.
4. To reach the map from the world map, add its index to `data\maps.txt` (Fallout 2) or `map.msg` (Fallout 1). The editor does not change those files.
5. Prototypes, art and scripts used by the map must exist in the game data.

The editor writes clean maps: it clears the saved-game flag, pads script extents as the original engine expects, sorts objects by tile, clears unused name bytes and script program pointers, and drops extra bytes after the object section. The map data stays the same; the self test checks this for every real map it reads.

## 14. Menu commands

There are no Unity menu commands. Everything is in the editor in Play mode: **Restore game files** and **User manual** are in the Check tab, and **Help (F1)** in the top bar.

## 15. Limits and notes

- Tested game data: Fallout 2 (GOG with RPU, EcCo and the other mods) and Fallout 1 (Steam, with the High Resolution Patch). The game data loader reads Fallout 1 DAT1 archives (big-endian directory at the start, LZSS blocks) and Fallout 2 DAT2 archives, plus loose files. With the Fallout 1 folder, 2684 prototypes, 960 scripts and 1621 tile names load with 0 missing prototype files. All 72 Fallout 1 maps open, write back with all their data, and validate with no errors. The written file can differ from the original bytes because the editor writes clean maps (see section 13).
- **Test in Game** is not available for Fallout 1. Fallout 1 maps use MAP version 19. The self test does not start the Fallout 1 or Fallout 2 engine.
- The editor does not change `maps.txt`, `map.msg`, world map data or prototype files.
- With the game folder loaded, the canvas draws original FRM art; without it, generated isometric shapes. At **Fit** the whole 100 x 100 tile map and all 200 x 200 hexes are centered in the canvas; clicks, hovers and markers use the same screen positions as the drawing.
- **Test in Game** changes the game's `StartingMap` setting and writes a map into the game folder. Use **Restore Game Config** to undo both.
- Mods that use sfall folder or DAT entries in `mods\mods_order.txt`, `[ExtraPatches]` `PatchFileXX`, `patchXXX.dat`, `f2_res_dat` and loose `data` files are read by the editor and loaded by the engine. Mods that need a different engine executable are not handled: **Test in Game** always picks `fallout2.exe` first. Modded maps in the supplied folder (for example `ABBASEM.MAP`, `DENBUS1.MAP`, `NCR1.MAP`) open, validate and write back with the modded game data. Some modded maps have objects with object id 0 and a negative map index; the editor reports these as warnings, not errors, because the game accepts them.

## 16. Self test (for developers)

The batch-mode self test checks map format round trips (and that rewritten real maps keep all data of the original file), undo and redo, script cleanup, inventory, storage containers, dialogue files (also comments), procedural maps, `.edg` files (version 1 and 2), Test in Game backups and restore, validation, the game data loader with mods from `mods\mods_order.txt` (Fallout 2), the Fallout 1 DAT1 loader with real Fallout 1 maps and data, the `StartingMap` config change and this manual.

```
Unity.exe -batchmode -nographics -projectPath "<project folder>" ^
  -executeMethod OFFalloutEditor.FalloutMapSelfTest.Run ^
  -logFile "%TEMP%\of_unity_test.log" -quit
```

The test writes `%TEMP%\official_fallout_selftest.txt`. For Fallout 2 it uses `D:\Games\Fallout 2` by default, or the folder in the `OF_FALLOUT_GAME` environment variable. For Fallout 1 it uses `C:\Program Files (x86)\Steam\steamapps\common\Fallout` by default, or the folder in the `OF_FALLOUT1_GAME` environment variable. If a folder is not found, the test skips it. The test does not start the game engine.

### GUI test

The GUI test runs in the normal Unity editor (not batch mode), with the Fallout 2 game folder. Close the project in Unity first.

```
Unity.exe -projectPath "<project folder>" -executeMethod OFFalloutEditor.FalloutMapGuiTest.Run -logFile "%TEMP%\of_unity_gui.log"
```

It enters Play mode, opens `ARTEMPLE.MAP` from the game in the Play mode editor, paints and undoes, draws a building with a door, clicks map bar switches with real mouse events, and leaves Play mode. Unity closes by itself at the end. The report and screenshots are in `%TEMP%\of_gui_test\`. Screenshots show only the Unity window, not other apps. The test does not save maps and does not start the game.
## 17. User manual update rule

Every new feature or changed editor behavior must update this manual in the same change:

1. Add or change the section for the feature in this file (`USER_MANUAL.md`). Use the same names as the buttons, fields and tabs in the editor.
2. If the feature adds a new screen, tab or main action, add its name to the `required` list in `FalloutMapSelfTest.TestUserManual` (file `Assets\OFFalloutEditor\Editor\FalloutMapSelfTest.cs`). The self test then fails when the manual does not mention it.
3. Update `README.md` when the change affects the summary, the self test coverage or the test status.
4. Run the batch self test. It must end with `SELF TEST RESULT: ALL PASSED`.
5. Update the in-tool help (`Assets\OFFalloutEditor\Help\HowToUse.md`) and the tooltips (`Assets\OFFalloutEditor\Runtime\UiTips.cs`) for any button, tool or screen you add or change.

The project file `AGENTS.md` repeats this rule for anyone who changes the project.

## 18. Play mode editor

You can use the map editor in Play mode, without the **Tools** menu:

1. Open the project in Unity 6.
2. Open any scene (for example `SampleScene`) and press **Play**.
3. The **S.H.E.L.T.E.R. (Play Mode)** panel opens in the **Game** view. You do not need to add a script to a scene object.

The Play mode editor starts by itself after the scene loads. It keeps running when you change scenes. To close it, stop Play mode (press **Play** again).

The Play mode editor has a dark theme. Its side tabs are **Map**, **Build**, **Objects**, **Variables**, **Check** and **Dialogue**, shown in two rows; the selected tab is amber. The line under the toolbar shows the game for new maps, the **Sfall** and **Hi-Res Patch** switches and a short game data summary; click the summary to see the full list of archives and mods. The map canvas works with left click, right or middle drag, Alt + left drag, the mouse wheel, and the Delete key. Drag the edge between the side panel and the map to make the panel wider or narrower; the width is remembered. Fields in the side panel fit the panel width.

The Play mode editor uses its own file picker instead of the Unity file dialog:

- **Open Map...**, **Save As...**, **Save to game folder** and **Game Folder...** open a file picker panel. Click a folder to enter it, click **Up** to go back, type a path and click **Go**, then click **Open**, **Save** or **Use this folder**.
- Messages and questions open in a centered panel with **OK** and **Cancel**.
- The last game folder, game format and Sfall / Hi-Res Patch choices are saved with `PlayerPrefs`.
- On start, the Play mode editor tries common game folders (for example `D:\Games\Fallout 2`). If no folder is found, click **Game Folder...**.
- **Test in Game** needs Fallout 2 with sfall (see section 12).

### Help and tooltips

- Click **Help (F1)** in the top bar to open the in-tool manual. It opens on an **Index** of 8 chapters (Getting started, Open and save maps, Paint the ground, Place things, Buildings ruins and caves, Make the map playable, Story tools, Reference). The index stays on the left; click a page to read it.
- **Search** finds pages by words. **< Previous** and **Next >** go through the pages in order. **< Back to the map** closes the help.
- Press **F1** anywhere in the Play mode editor to open the page about what you are doing (the active tool, the tab, the dialogue designer, the quest editor or the world map). Press F1 again to close it.
- Hover a button, switch, tab, tool or field label to see a tooltip that says what it does.
- The help text is in `Assets\OFFalloutEditor\Help\HowToUse.md`; tooltips are in `Assets\OFFalloutEditor\Runtime\UiTips.cs`.

### Sprite strip

The Play mode editor has a **sprite strip** under the map. It shows the real game sprites, so you can pick what to place by how it looks.

- Click a category: **Walls**, **Scenery**, **Items**, **Critters**, **Floors** or **Roofs**. Type in **Find** to filter by name or PID.
- Click **<** and **>**, or turn the mouse wheel over the strip, to see more sprites. The label on the right shows the page and how many sprites match. Hover a sprite to see its name.
- Click a wall, scenery, item or critter sprite: the editor switches to **Place object**. A see-through copy of the sprite follows the mouse on the map. Click a hex to place it.
- Click a floor or roof sprite: it becomes the paint brush, and the editor switches to **Paint floor** or **Paint roof**.
- Press **R**, or click **Rotate (R)**, to turn the object before you place it (directions 0 to 5). R does nothing while you type in a text field.
- Click **2 rows** to show two rows of sprites (the button then says **1 row**). The choice is remembered.

**Wall blockers.** In the original maps each wall object stands on one hex. When a wall sprite is wider than one hex, the other hexes under it are blocked with invisible **Blocking Hex** scenery objects. With **Wall blockers** on (the default), the editor does this for you: when you place a wall, it adds a Blocking Hex on each other hex under the bottom of the sprite that is not blocked yet. Orange hex outlines show these hexes before you click.

- The blocker prototype is the game's **Blocking Hex** that also stops shots (Fallout 2: **Blocking Hex (NoLight)**). In Fallout 1 it is **Secret Blocking Hex**.
- Doorways, door frames, archways, entrances, gates and pipes get no blockers, so you can still walk through or under them.
- Narrow wall pieces (most walls) cover only their own hex, so they add no blockers.
- Blockers are normal map objects. Delete them with **Delete object**, or press **Undo**: one Undo removes the wall and its blockers. Deleting a wall does not delete its blockers.
- Turn **Wall blockers** off to place walls the way they are, with no extra objects.

### Buildings

The Play mode editor draws houses copied from the game's own maps. The first time you open **Buildings** in the sprite strip, the editor looks through the game's maps for houses that stand on their own (a closed box of walls) and keeps the best one of each wall style as a template. This takes a few seconds. Each strip entry shows a small picture of that house with its roof, for example **adb (redment)** (adobe, from REDMENT.MAP) or **nec (sfchina)** (brick).

1. Click **Buildings** in the sprite strip and click a house. The editor switches to **Draw building**.
2. **Draw building**: press the mouse on one corner, drag to the opposite corner and release. A yellow outline shows the walls while you drag. The house is stretched to that size: its corners stay exactly as in the original, and each wall is lengthened with plain wall pieces that stand side by side in the original map. Walls, invisible blocking hexes, windows, floor and roof all come from the original house.
3. **Draw wall**: drag to draw one straight wall at a time, in the chosen style. When your walls close a box, the box is redrawn as a whole house with corners, floor and roof.
4. **Add door**: click a straight part of a wall. The editor copies a door together with its doorframe and the wall pieces around it from an original house of the same style. Doors are collected from every building of that style in the game's maps, so every wall (back, front, left and right) can get one. When no building of the style has a door on that side, the editor uses the door of the opposite side, and as a last resort a door and frame from another style.
5. **Add window**: click a straight part of a wall. The editor copies a whole window from an original house of the same style. This includes windows made of wall pieces, such as the adobe arches and portholes. The status line says when a style has no windows on that wall. A window never brings a door with it and never covers a door that is already there; too close to a door, the editor says so.

**Tents (test).** The last pictures in **Buildings** are tents: **Hide tent 1** and **2** (Arroyo and other tribes) and **Rag tent 1** and **2** (the Vault 15 town, the camps). The number tells on which side the door is. Click a tent, then click the map: the click is its corner. Tents are always 8 x 10 hexes in the game, so they are copied whole and never stretched. The copy holds what most tents of that kind share in the game's maps: walls, poles, blocking hexes and roof. Furniture and ground are yours. **Draw wall**, **Add door** and **Add window** do not work on tents.

Rules the editor follows:

- A house cannot be smaller than its original corners, and its size grows in steps of two hexes, so the drawn box may be a little bigger than your drag.
- Windows, doors and decorations are never cut in half: a stretched wall repeats only plain wall, and doors and windows are copied whole.
- One **Undo** removes one drawing step (a house, a wall, a door or a window).
- Roofs are drawn over walls and objects, as in the game. Turn off **Show roofs** in the **Map** tab to see and edit the inside of buildings.

### Map tools

The **Build** tab has these tools besides painting and placing. Each drag is one **Undo** step.

- **Fill**: click a square. The area of the same tile around it (squares that touch side by side) gets the brush tile. Choose **Floor** or **Roof** under the tool list.
- **Fill selection**: drag a rectangle of squares. It all gets the brush tile, on the floor or the roof.
- **Erase**: drag over squares to clear their floor or roof. **Brush size** sets how many squares wide the brush is.
- **Road brush**: drag to paint a road or path. The first time, click **Learn road edges from the game maps**: the editor reads every map and learns, for each kind of tile, which edge tiles the game puts beside it. Pick the kind of tile in the list (for example **road** or **edg**). The squares around your stroke get the edge tile the original maps use for that pattern and for the ground there, so the road's edges blend into the ground instead of ending in a hard line.
- **Wall blocker**: click or drag over hexes to add invisible **Blocking Hex** objects, for example to close a gap that a critter could walk through.
- **Exit grids**: drag along a row or a column of hexes to place exit grids. Set where they lead before you drag: **Map** (-2 is the world map), **Hex**, **Elevation** and **Rotation**. Change one exit grid later in the **Objects** tab.
- **Draw street**: drag along a row or a column of squares. The editor draws a street centred on your drag, as the game's maps lay them out: road tiles with lane marks and cracks, and curb (sidewalk) tiles on both sides, for example New Reno's 2 curb + 5 road + 2 curb. The first time, click **Learn streets from the game maps**. Pick the kind of street in the list (the road and side tiles, and how wide). Where a street crosses another of the same kind, the road goes on and the curbs stop, so they join into a crossing. A yellow outline shows the street while you drag.
- **Print ruin**: places a piece of a ruined building copied from the city encounter maps (CITY1 to CITY8): its broken walls, blockers, weeds and junk, and the sidewalks and rubble floor around it. The first time, click **Learn ruins from the city maps**. Click a picture in the list, then click the map: the ruin is centred on that hex. A yellow outline under the mouse shows where its walls go. Turn on **Random piece after each click** to get a different ruin each time.
- **Cave planner...** (button under the Streets, ruins and caves tools): a full-screen top view of the map in grid cells of 10 x 10 floor squares (10 x 10 cells). The **Floor** brush fills whole cells (**Size** 1 to 3 cells, with a light preview square); right click erases. The **Entrance list** shows every real cave mouth found in the game maps (Vault 13 entrance, Broken Hills mine, Umbra cave) with a picture and the way the cave goes from it; pick one, and a green preview follows the mouse on the grid; click to place it, and paint a tunnel from its opening. Right click on an entrance removes it. A cave needs floor and at least one entrance. Pick the **Cave style** (the original cave to copy: CAVE6, CAVE7, V13ENT, the Broken Hills mine (BROKEN2 e2), the Umbra cave (TRIBE02 e1), DESRT13 and more; caves on every elevation of the game maps are read) and a **Seed**, then click **Generate cave** and confirm. The whole active elevation becomes rock and the painted floor opens: each grid cell gets one **cave module**, a piece of 10 x 10 squares cut from an original cave (tunnel, bend, junction, dead end or part of a room) that opens towards the painted cells around it, picked so its walls line up with its neighbours. 2 x 2 painted cells or more become one open room. The picked cave's own modules come first; caves with the same art fill in the shapes it does not have. A style whose art has too few shapes (V13ENT) is built from blocks of 4 x 4 squares instead. A cliff cut at a seam is finished with the rest of the original cliff; lone cliff pieces and rock islands of up to 8 squares inside the floor are removed; a painted cell that ends up closed off gets a short path opened to the rest of the cave, and walkable hexes that lead out into the rock are blocked. Each entrance is copied exactly where it was placed, with its exit grids to the world map. Rock hexes beside the floor always block, and the player starts near an entrance. Critters and items stay; walls, rocks, blockers and exit grids on the elevation are replaced; **Undo** takes it back. **Clear plan** erases the plan and its entrances, not the map. **Undo plan** and **Redo plan** (or **Ctrl+Z** and **Ctrl+Y**) take back and redo brush strokes, placed or removed entrances and Clear plan. The panel warns about floor that cannot reach an entrance.
- **Cave modules...** (button in the cave planner): every module of the cave style with a picture, by kind (**All**, **Rooms**, **Tunnels**, **Dead ends**, **Junctions**, **Mine**, **Hidden**). **Edit module** (or a double click) opens it as a small map in the normal editor, with a yellow frame around its 10 x 10 squares; **Edit a copy** and **New module** make new ones. A line under the top bar says what the module is right now, or why it cannot be used: the floor must be one piece, reach the frame on at least one side, and have one opening at least 3 squares wide per side. **Save module** keeps it and **Back to modules** gives your own map back, with its undo steps. **Do not use** hides a module, **Restore original** or **Delete module** removes your version. Walls, scenery and floor are copied with a module; people, items and exit grids are not. Modules are kept per game folder in `CaveModules` in the editor's data folder; game files never change.

**Exit grids lead somewhere:** double click a green exit grid on the map to open the map it leads to, at its destination hex and elevation (it asks first if you have unsaved changes). An exit grid to the world map only says so in the status line.

**Show:** switches on the map bar (also in the **Map** tab of the Play mode editor, as **Show walls**, **Show hex grid** and so on) show things the game does not draw (the status line says how many there are on the elevation): **Hex grid** (the hexes critters walk on, in the grid colour and **Grid opacity**), **Scroll blockers** (red), **Wall blockers** (orange), **Exit grids** (green) and **Lights** (a yellow glow as wide as each light's radius).

The editor code is in `Assets/OFFalloutEditor/Runtime/` (assembly `OFFalloutEditor.Runtime`); it runs only in Play mode and does not use `UnityEditor`. The batch self test and the GUI test are in `Assets/OFFalloutEditor/Editor/` (assembly `OFFalloutEditor.Editor`), which references the runtime assembly.
