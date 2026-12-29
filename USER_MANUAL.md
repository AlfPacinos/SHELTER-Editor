# S.H.E.L.T.E.R. — User Manual

This manual is for **S.H.E.L.T.E.R.**, a Unity plugin that runs in Play mode. It makes and edits original Fallout 1 and Fallout 2 `.MAP` files, makes dialogues and quests, edits the world map and starts the game on a test map.

This is the manual of version **0.8.5.7**, **The Creator Update**.

The Windows program (`SHELTER.exe`, from the releases page on GitHub) is the same editor without Unity: where this manual says to press **Play**, just run it. To build it from the source, run `OFFalloutEditor.BuildScript.BuildWindowsStandalone` in Unity batch mode; it goes to `Build\SHELTER`.

The manual changes with the editor. Section 17 tells how the manual stays up to date.

## 1. Open the editor

1. Open this Unity project in Unity 6.
2. Open any scene (for example `SampleScene`) and press **Play**. The editor only runs in Play mode; there is no Unity Editor window or menu.
3. The editor fills the Game view and a new map opens. If a Fallout 2 folder is found in a common place (for example `D:\Games\Fallout 2`), the editor loads the game data at the same time.

### Start screen

The editor opens with the **Start screen**: the program's name and version, and buttons for the usual first steps.

- **Back to <map> (not saved)** — go on with a map that was not saved when the editor last closed. It shows only when there is one.
- **Continue project: <name>** — open your last project where its last session ended: its saved maps with their zoom, place and elevation, the map in front, the screen (dialogues, quests, world map, characters, talking heads or tilesets) and the dialogue. Every project keeps its own place, also when you change to another project or after a crash. The line below the button says where you were.
- **Continue map: <map>** — open the map you looked at last. A map of the game opens with its own game folder or project. It shows only when the map or its folder still exists.
- **Tutorial** — lessons about maps, caves, exits, dialogues, quests, critters, the world map, own art, mods, total conversion projects, working faster on the map, tools for stories and handy tools. A yellow light shows where to click next and goes on as you click. A strip at the bottom of every screen says what the step is for and lists every click in order. **Show me** opens the tool or screen, **Step back** and **Skip** (or **Next**) go through the steps, **More about it** opens the help page, **Lessons** the list, **Stop** closes it. A checklist at the top right ticks off the steps; click a step to go to it, drag the title to move the list, and click **▼** to fold it or **▶** to open it again. The tutorial looks at the editor itself, so a step counts however you did it. Finished lessons are remembered on this computer. **Help (F1)** has a **Tutorial** button too.
- **New map**, **Open Map...** and **Open from Game...** — the same as in the **File** menu.
- **Start a new project...** — a form for a new project. **Open project...** — the list of your projects, with the settings of the open one below. There, **Import all dialogues and quests** copies those of a source into the project; the empty lists of **From game...** and of the quest editor have the same button. When you choose a game or a mod instead of a project, the editor offers to start a new project with it, or to open it without one. A mod has to stand above its game in the list of sources; the editor puts it there and offers to repair older projects. A project has its own folder and can read assets from more than one source game folder. The game's maps need a game folder. World map and the other editors open from the **Create** menu.
- **Recent files** — the last map files you opened, also after a restart. Click one to open it.
- **Report a problem...** saves a small text file with the version and last errors. **Options...** changes the UI size, whether the start screen shows at start, the game folder (**Choose the folder...** / **Change folder...**), and opens the cache (**Open cache...**). It also lists the **Keybindings**. **What's new...** shows the update history from GitHub.
- **Go to the editor**, or **Esc** — close the screen.
- **Show this screen at start** — turn it off to go straight to the editor. **Help (F1)** > **Start screen** opens it again.

The editor has menus at the top, the tools in a column at the left, the map in the middle, the settings at the right, the sprite strip under them and a status line at the bottom. Section 18 has more about how it runs in Play mode.

**Backups.** When the editor replaces a file of the game, the very first old file stays as `<name>.bak` for ever. The four newest after it are `<name>.bak.2` (the newest) to `<name>.bak.5`. To go back, close the game and give a copy its old name.

**What's new...** loads the notes of the published versions from GitHub, only when you open it. **Recover unsaved work** shows on the start screen when a copy could not be opened after a crash; each copy shows a small preview, and its maps open in tabs of their own.

## 2. Load the game folder

The editor reads prototypes, tile names, script names, dialogue files and maps from the game folder. You do not need to unpack the archives. The first read of a game folder is kept in a cache file (`Cache` in the editor's data folder), so the next start reads the prototypes in one go. What the editor learns from the game maps (streets, road edges, ruins, caves, house styles, ground and encounter pieces) is kept there too, so those tools are ready after the first read. A change in the game folder or in a mod makes a new cache file.

1. Open **Options...** and click **Choose the folder...** (or **Change folder...**).
2. Select the folder that holds `master.dat` and `critter.dat` (for example `D:\Games\Fallout 2`). A mod that is started from its own folder and uses the `master.dat` of the game, such as Mutants Rising, is opened by choosing its folder. A folder inside a game, such as `mods`, leads to that game. For any other mod without a `master.dat` the editor asks **Which game is this mod for?**, with the best match marked **(fits best)**. The mod is read over that game: nothing is installed, saves go into the folder of the mod, and the answer is remembered. Choose the folder of the mod again to change it. **Test in Game** needs the mod installed in its game.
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
- **Undo** and **Redo** — take back the last map edit, or do it again. Keys: **Ctrl+Z** (undo), **Ctrl+Y** or **Ctrl+Shift+Z** (redo). Edits made close together (typing one value, one paint drag) are one step. The editor keeps the last 200 steps. Each open map tab has its own history. For every unsaved map tab the last 50 steps are kept with its recovery copy, so Undo works again after a restart. Undo works for map data and the Hi-Res map edges. Dialogue text is not part of it; the dialogue designer has its own Undo.
- **Save** — write the current map. Errors block saving. Before it writes, the editor lists the files and what changed since the map was loaded or saved last (header, floor and roof squares, objects added, removed or changed, map edges). Click **OK** to write.
- **Save As...** — write the map and the `.edg` file (when Hi-Res Patch is on) to a folder you choose, after the same list. If a file with that name is already there, the editor asks first and keeps the old file as `<name>.bak`, `<name>.bak.2` and so on (up to 5 copies). Saves go to a temporary file first, so a failed save never leaves a half-written map.
- **Options...** — UI size, start screen, keybindings, and the game folder (**Choose the folder...** / **Change folder...**).
- **Test in Game** — write the map to the game folder and start the engine on it. See section 12.
- On the right, the toolbar shows the file name, or "Unsaved changes".

### Map tabs

Several maps can be open at once. Each map shows as a tab in the row over the map.

- **New**, **Open Map...**, **Open from Game...** and a double click on an exit open the map in a new tab. An empty new map that was never changed makes room instead.
- Click a tab to switch to that map. Each tab keeps its own file, view, elevation, selection, undo steps and unsaved state. A `*` after the name means unsaved changes.
- Drag a tab left or right to move it. It changes places with the tab you pass. The open map stays open.
- The tab bar shows as many tabs as fit. When there are more, **<** and **>** appear and scroll through them. **All** opens a list of every open tab; click one to switch to it. When you switch to a map, its tab comes on screen.
- **Reopen** in the **File** menu (or **Ctrl+Shift+T**) opens the last closed tab again, at its old place, with its undo steps. The editor remembers the last ten closed tabs.
- **Save all** in the **File** menu (or **Ctrl+Shift+S**) asks once and lists the unsaved maps and their files. If an open map has errors, that map is shown and nothing is saved. A new map with no file yet is saved first with Save As.
- **Close all** in the **File** menu closes every open map after one question, names the maps with unsaved changes, and starts a new empty map.
- Drag a tab left or right to move it. It changes places with the tab you pass. The open map stays open.
- Close a tab with its small **×**, or with the **middle or right mouse button** on the tab. The editor always asks first, also when the map is saved. Closing the last tab starts a new empty map.
- A cave module is closed with **< Back** first; the tabs wait while a module is open.

### Unsaved changes

- When you quit with open maps that have unsaved changes, the question lists their names. The editor keeps them and opens every tab again on the next start.
- The editor keeps a copy of every open map that has unsaved changes (one copy for each tab) when Play mode stops or the program closes, and opens them again on the next start. When that copy cannot be opened, it stays in the folder the message names, and the editor tries again after you choose a game folder in **Options...**.
- **New**, **Open** and **Reload** in the dialogue designer, the text lines, the quest editor and the world map editor ask before unsaved changes are lost. Only the map is kept for the next start; save the others before you close.
- Changes to object **Flags (hex)** and **Art FID (hex)** also count as unsaved changes.

Tabs at the right: **Tool**, **Objects**, **Map**, **Variables**, **Story**, **Check**. The sections of the side tabs have a fold button: click the title with **▼** to fold a section, and click **▶** to open it again.

Canvas controls:

- Left click — use the active tool. A left click on the canvas also takes keyboard focus away from text fields, so the Delete key works after you edit a field.
- Right or middle drag, or Alt + left drag — move the view.
- Right click (without dragging) — switch to the **Select** tool, to pick an object already on the map. Right click again to go back to the tool you had before (for example **Place object** or **Draw building**).
- Mouse wheel — zoom in when you scroll up and zoom out when you scroll down. The point under the mouse pointer stays under the pointer.
- The menus are **File**, **Edit**, **View**, **Create** and **Help**. Only **Save**, **Undo**, **Redo** and **Test in Game** are buttons beside them. **Create** lists everything the editor can make: characters, talking heads, dialogues and quests, the world map, encounters, caves, items and scenery, new scenery, tilesets, stamps, pieces from other games and main menu art. Escape or a click beside a menu closes it.
- **Zoom +**, **Zoom -**, **Fit** in the **View** menu — change the zoom. **Fit** shows the whole map, centered in the canvas.
- **Pick from the map** (**Q**) — pick what is under the mouse, to place or paint another one. **Recent** (last tab of the pictures below the map) holds the last 24 things you placed or painted; the star in the corner of a picture keeps it in front.
- **Right click** an object with the **Select** tool — a menu with **Edit**, **Contents**, **Place another**, **Copy its properties**, **Duplicate**, **Turn** and **Delete**. On empty ground, or with another tool, a right click changes between **Select** and your last tool. Arrow keys move what is selected one hex.
- Each tool has a key: S Select, A Select area, P Place object, X Delete, F Floor, B Building, W Wall, D Door, N Window, V Basement, Y Upper floor, C Cave, E Entrance, G Exit grids, O Roof, L Fill, K Fill selection, Z Erase, H Road, J Street, U Ruin, M Blocker. **Options...** lists all keys.
- The **mini map** in the lower right corner of the map shows the whole elevation. The frame is the part you see. Click it to go there.
- **Ruler** in the **View** menu (or **Ctrl+Shift+R**) — click two hexes to measure their distance.
- **Copy properties** in the **Edit** menu (or **Ctrl+Shift+P**) — click the source object, then the target object. The target gets the source's flags, light distance, light intensity and script. Art and other fields do not change. The source stays selected until you choose the target.
- **Show** in the corner of the map: a tick means that part is seen. Take the tick from **Walls**, **Roofs**, **Objects** or **Critters** to hide that layer, for example to see inside buildings. **Objects** covers items, scenery and other objects. Hidden layers are only hidden in the editor; the map file keeps them.
- **Elevation** buttons **0**, **1**, **2** over the map: the level that all tools and lists use.
- Paint floor or roof: click or drag. A fast drag paints all squares between the last and the new mouse position, so the line has no gaps.
- **Select** tool: click an object to select it. **Shift + click** adds or removes objects from the selection. Drag on empty ground for a lasso box: it selects the objects inside (Shift adds, Ctrl removes). Drag a selected object to move the whole selection. Blockers under walls, wide scenery and containers go with it, and one Undo puts it all back. **Ctrl+D** duplicates the selection, **Delete** deletes it, and **R** turns it. A click on empty ground clears the selection.
- Delete key — delete the selected object when the mouse is over the map.
- The green entrance marker and the object markers show only on their own elevation.
- The hex under the mouse pointer is marked with the game's own hex cursor (the yellow hexagon from `art\intrface\msef000.frm`) when the game folder is loaded, and with a white outline otherwise. It is drawn on top of the map, so it follows the mouse without drawing the map again. A click acts on the marked hex.
- The line at the bottom shows the last action, or a hint for the active tool, and the place of the mouse.

**Line up desert sand** (Paint floor, Fill and Fill selection, when the brush is a sand tile `edg5000` to `edg5007`): each square gets the sand tile that belongs there. The game's desert is one picture of 10 x 10 squares; the editor learns it from the game maps and finds where it lies on your map.

**Check tab, walking:** the map is walked from the player start, through doors. A blocked start and exits nobody can reach are warnings; critters nobody can reach are a note. Objects with art past line 4096 of the .lst file are a warning.

**Dialogue designer, reply size:** a warning tells when replies do not fit the game's dialogue window (nine lines, or eight short replies) and when a node has no reply for Intelligence 3 or less.

**UI size** (**Bigger** and **Smaller** in the **View** menu, and a slider in **Options...**) sets the size of all text, buttons and panels, from 100% to 160% (120% at first). Drag the slider or click **-** / **+** to change it by 5%. The editor remembers it. A small window uses a smaller size so the bars fit. The map is drawn at the full resolution of the screen.

Tools (the column at the left), each with its key: **Select**, **Select area**, **Place object**, **Delete**; **Floor**, **Roof**, **Ground**, **Fill**, **Fill selection**, **Erase**, **Road**, **Spray**; **Building**, **Wall**, **Door**, **Window**, **Basement**, **Upper floor**; **Cave**, **Street**, **Ruin**; **Entrance**, **Exit grid**, **Blocker**. The settings of the chosen tool are in the **Tool** tab at the right.

## 5. Map tab

- **Map name (8.3)** — map file name. Use 1 to 8 characters (A-Z, 0-9, `_`, `-`, `$`, `~`) plus `.MAP`.
- **Game format** — Fallout 1 (version 19) or Fallout 2 (version 20). Changing it converts ladder data words; check the map afterwards.
- **Entering tile**, **Entering elevation**, **Entering rotation** — the player start point. The green marker on the canvas shows it.
- **Map script index** — 1-based `scripts.lst` line of the map script. 0 means no map script.
- **Map index (maps.txt)** — map index in the game map list.
- **Map music** (Fallout 2) — the music the game plays on this map. It is the `music=` line of the map's entry in the game's `data\maps.txt`, found by the map's file name. The editor changes only that line, in `data\data\maps.txt` in the game folder, and keeps `maps.txt.bak`, `maps.txt.bak.2` and so on (up to 5 copies). The list shows the `.acm` files in the two music folders of `fallout2.cfg` and the names the game's list uses; **(no file)** marks a name without a file. A map that is not in the list can be added at the end, with **Map index** set to its number.
- **Darkness** — map darkness value.
- **Elevations** — **Elevation 0/1/2 present** toggles. Each present elevation holds 10000 floor/roof squares and up to 40000 object hexes. Removing an elevation with objects asks first and deletes those objects.
- **View** — **Show hex dots at close zoom** and **Show tile grid**. With the grid on, the **Tile grid opacity** slider sets how strongly its lines show (5% to 100%, 10% at start). **Show hex grid** has its own slider, **Hex grid opacity**. Both grids are on at start. **Show idle animation** lets critters move while they stand (see section 18).
- **Hi-Res Patch map edges (.edg)** — the four edge hex values (West, North, East, South) for each elevation, and **Reset edges to full map**. This section is shown when Hi-Res Patch is on.

The saved-game flag of a loaded file is cleared when the map is saved.

## 6. Tool tab

- The tab shows only the settings of the tool you chose at the left. **More settings** opens the rare ones, and **How it works** explains the building tools.
- **Floor** and **Roof** brushes: **Tile art ID (0-4095)**, **Tile flags (0-15)**, **Keep existing flags**, quick buttons **ID - 1**, **ID + 1** and **No tile (1)**. Tile art ID 1 means no tile.
- Click or drag on the canvas to paint the floor or roof.
- **Fill the ground** (the tool **Ground**) — lay a whole floor from a template: desert, grass, vault floor, the ground of a game map or your own. See section 18.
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

### Objects on this elevation

The **Objects on this elevation** section lists the objects on the active elevation. Use **Find object** to search by name, id, prototype number or hex, **Object type** to show one kind, including **Storage containers** and **Blockers**, and **All elevations** to list objects on every elevation. The selected object stays at the top of the list as **Selected: ...**. Click a row to select that object and move the map to it; the editor switches to **Select**.

### Selected object inspector

When you select an object on the canvas with **Select** (or a storage container from the list), the top of the Objects tab shows:

- **Selected: name**, **Object ID / PID**
- **Tile**, **Rotation**, **Frame**. The object moves to a new **Tile** when you press Enter or click somewhere else. Its blockers go along.
- **Flags (hex)**, **Art FID (hex)**
- **Light distance**, **Light intensity**
- **Type data** — the data words for the object type (for example door open flags, stairs destination, critter HP and AI packet, ammo count). For exit grids, ladders and stairs it starts with a line in plain words, such as "Leads to KLATOXCV.MAP, hex 20100, elevation 0.", and the buttons **Pick on the map...** and **Go there** or **Open that map there** (see **Connect ladders, stairs and exits**)
- **Talking head** (critters with a script that opens the dialogue window) — the head and background the NPC talks with. **Choose head...** shows the heads with pictures. **Save head to the script** writes a changed copy of the compiled script to `<game>\data\scripts`, after asking. The head belongs to the script, so every NPC with that script gets it. If you later export or compile that script again, its own head counts. Scripts that only float text have no dialogue window, so they cannot have a head.
- **Script** — **scripts.lst line**, **Apply script**, **Remove script**, and the script SID
- **Inventory** — see below
- **Delete selected object**

### Items and scenery

**Items and scenery...** in the **Create** menu opens a screen with all values of every item and every piece of scenery. **Edit...** and **Duplicate...** open it for the prototype you picked, and **Edit its prototype...** for the selected object. **Replace this prototype in this map...** changes every object on the open map that uses the selected prototype to another prototype you type. It asks first and can be undone. **Replace this prototype in all maps...** does it on every map of the game folder: **Preview all maps** lists them, **Replace all maps** asks and writes them, and undo does not take that back. Both must be of the same type, and scenery of the same kind. Place, direction, script and inventory stay; look, light and values come from the new prototype. When several prototypes fit the name, you pick one. Maps open with unsaved changes are left out, and the question names them.

- The list on the left has **Items** and **Scenery**, a search and a filter by kind. "changed" marks files that are in your `data` folder. "same as no. 11" marks numbers that share one file.
- The middle shows the values in groups. Values with a star (*) only count for new objects. **Raw values** holds the ones without a name.
- **Choose...** opens a list on the right: pictures, scripts, ammo or shots.
- **Save to game...** writes the prototype to `data\proto` and its name and description to `data\text\english\game`. It asks first and names the files. Close the game before you save. A file that was already in `data` is kept as `.bak`, `.bak.2` and so on (up to 5 copies).
- **Duplicate...** makes a new prototype of the same kind. Its number goes at the end of the game's list, so no old number moves. The kind cannot change: to get a drug, duplicate a drug.
- **Undo**, **Redo**, **Back to saved** and **Restore the original** work on the values in the screen. Restoring only counts after you save.
- **Place on map** picks the prototype for **Place object**. **Put in the selected container** adds it to the container or critter you selected.
- **Update the objects on this map** gives the objects of this map the new picture, light and flags. A picture or light you set by hand stays. Ammo, locks and where stairs lead are never changed. It is one **Undo** step.
- New names: if several prototypes share a name, a new name only changes the one you edit. Names have up to 60 letters, descriptions up to 850.
- Items that travel with saved games (the car's trunk) can only be duplicated.
- Item files are written read-only, because the game deletes the others when it starts. To share them, put them inside a `.dat` in the `mods` folder.
- Fallout 1: you can look at everything, but not save.

### Use an item on scenery

Select a piece of scenery and click **Use an item on it...** in the Objects tab (Fallout 2). The left side lists what the player can do with the object; the first use that fits is the one that happens, and **Up** moves one forward. **Add a use** adds another. For the open one:

- **The player uses**: **An item on it** (type part of the name and click the item) or **It with bare hands**. **The item is used up** takes it from the player when it works.
- **Works only once**, and **Only after:** another use worked first. The object remembers both in saved games.
- **Only when**: the conditions of the dialogue designer that make sense without an NPC.
- **Roll**: a skill or SPECIAL roll. When it fails, the item is kept and the player can try again.
- **What happens**: a message, the object (**Shows another picture**, **Opens**, **Is unlocked**, **Is unlocked and opens**, **Closes and is locked**, **Is gone**), the player (**Goes to a hex on this map** or **Goes to another map**), and under **Also** more results, such as experience, items, quest stages or your own script lines.

**When the player looks at it** gives the object its own description.

**Put it in the game** compiles the script (this needs sfall's `sslc.exe`, as dialogues do), adds it to `scripts.lst` once, and gives it to the object. Then save the map. An object that had another script loses what that one did; the editor asks first. The description of the uses is kept in `scripts_src`, so selecting the object later opens it again.

Limits: on another map the player arrives at its start, because a script cannot choose the hex there. Bare hands only work on objects whose prototype has **Can be used** ticked; the screen tells you. When an object is gone, blockers you placed around it stay.

**An object with a script of its own** can keep it: tick **Keep what its script does**. The object gets a copy of that script with your uses in front; what they do not handle goes on to the old code. A **skill** can be used as well as an item, such as Repair on a generator.

### A critter's day

Select a critter and click **Its day...** in the Objects tab (Fallout 2). The panel takes the place of the side tabs, and the hexes are clicked on the map.

- Each part of the day starts at an hour and lasts until the next one: **Stands at a hex**, **Walks a round**, **Wanders about** or **Goes there and is gone**. With one part it is the same all day.
- **It guards a place**: how near the player may come, the warnings, and the attack after the last one. Conditions say who may pass.
- **Put it in the game** compiles the script and gives it to the critter. A critter with a script gets a copy of it with the day in front, so its dialogue stays. When you change the old script later, put the day in the game again.
- **Leave out how it moved before** drops all that the old script did all the time, also attacking on sight.

### Storage containers

A storage container is a Fallout container prototype (an Item prototype with subtype Container). It holds items in its inventory. The game opens it as a normal lootable container.

1. In the **Storage container asset** section, pick a prototype in **Storage prototype**. Fallout 2 has 115 container prototypes; **Footlocker** is the default.
2. Click **Add storage container to map**. The container goes on the active elevation near the entering point (at least 3 hexes away) and becomes selected. It gets its invisible blockers when **Wall blockers** is on. A new storage container gets an inventory capacity of at least 10.
3. To place it by hand instead, click **Pick for placing** and click the canvas.
4. **Storage containers on elevation N** lists the containers on the active elevation. Click one to select it.

**Double-click** a container or a critter on the map with the **Select** tool to open the **Contents** window: a picture, the count, the weight and the value of each item. Change a count, **Remove** an item, or type a name at **Add item**. **Open** looks into a bag or box inside. The window follows the object you select; **×** or **Esc** closes it. **Contents...** in the Objects tab opens it too.

Or select it to see what is inside in the Objects tab:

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

- **Validate now** — run the checks again. The lists also follow every change to the map.
- **Fit map** — fit the map on the canvas.
- **User manual** — open this manual.
- **Find text...** — search every dialogue `.MSG`, script `.INT` and map of the open game folder and its mods for a word or a name. Pick **Look in** (Dialogues, Scripts, **Maps**, or the combined choices), type at least 2 characters and click **Find now**. The list shows the file and, for a dialogue, the line number and text; click the file name to open that dialogue's text in the **Dialogue** tab. Scripts are compiled, so a script match shows the words around it. With **Maps**, the editor looks in the map name, the map script and the names of the objects placed on the map; click the map name to open that map and go to the object. At most 200 lines are shown. **Replace with** plus **Preview replace** show what **Replace all** will change in dialogue and text `.MSG` files. The old files are kept as `.bak`, `.bak.2` and so on (up to 5 copies).
- **Program that starts your game** — the `.exe` in the game folder that **Test in Game** starts. The list shows every program in that folder. The editor remembers your choice for each game folder.
- **Restore game files (undo Test in Game)** — shown after **Test in Game** changed the game folder. See section 12.
- **Problems** — each entry is an Error, a Warning or a Note. Errors block saving. Warnings report unusual data, for example missing Hi-Res edges, a saved-game flag, or a No Save object. Notes are normal on many game maps, for example duplicate object IDs. Issues of the same kind are one entry with a count.
- **Show** — go to the place, select the object and mark its hex in red. With more than one place it is **Show next**, and **List** opens all of them (the first 40).
- **Fix** — repair a simple problem, as one Undo step. The status line says what changed.
- **Fix all simple problems** — all these repairs at once, as one Undo step. The number says how many issues they solve.
- **All maps of the game** — **Fix exit grids**, **critter HP**, **edges** or **start direction in all maps...** repairs every map of the game folder. **Preview all maps** writes nothing. **Fix all maps** asks first and keeps the old files. Maps open with unsaved changes are left out; other open maps are read again.
- **What is missing** — hints, not errors. See below.
- **Output files** — the files the editor will write: `.MAP`, `.edg` (Hi-Res Patch only), and a note for Sfall.

The checks cover the header, map name, entering point, tile blocks, objects, prototype data, inventory, scripts, Sfall choices and Hi-Res Patch edges.

| Fix | What it does |
| --- | --- |
| Player start is blocked, or on no elevation | Moves it to the nearest free hex of the area where a way out can be reached and most people and things are. |
| Objects outside the map | Moves people and items next to the player start. Removes walls and scenery. |
| Objects on an absent elevation | Turns the elevation on. |
| Duplicate or wrong object IDs | Gives new IDs. The first object keeps its ID, and scripts stay linked. |
| Wrong map name | Makes a name of up to 8 allowed characters. |
| Wrong direction, quantity, inventory entry or pointer | Sets a correct value or removes the broken entry. |
| Script ID with no record | Links the script again, or removes it when the game does not have it. |
| Negative map script index | Sets it to 0: no map script. |
| Map index differs from `maps.txt` | Takes the number from `maps.txt`. |
| Missing or wrong Hi-Res edges | Resets them to the full map. |

**What is missing** looks for: a map that is not in `maps.txt`, no music, a wrong map index, no floor under the player start, ladders, stairs and exit grids that lead nowhere, nothing that leads off the map, no way out the player can walk to (ladders and stairs count), no place on the world map (`city.txt`), people without a script, empty containers, wide objects that need more blockers, and houses with a strip of bare ground at the back wall (drawn with version 0.6.7.2 or older; **Fix** lays their floor on under the wall). **Fix** on the wide objects adds blockers on all elevations; **Fix all simple problems** leaves it out. The other buttons open the right tab or take the right tool. A cave module gets no such hints. **Fix** for the player start and for objects outside the map needs the game folder. Fallout 1 has no `maps.txt`, so those hints are only for Fallout 2.

## 10. Story tab

The Story tab is about conversations with NPCs and Pip-Boy quests. In the Play mode editor it starts with **Open story editor**. That opens one screen with two views at the top, **Dialogues** and **Quests**: each has a list on the left, a graph in the middle and a panel on the right. Below the button, **Text lines (.MSG files)** edits the raw numbered text lines of a message file.

### Dialogue designer (Play mode)

A dialogue is what an NPC says, the replies the player can pick, what each reply needs and what it does. The designer shows it as a graph on its own screen.

The row at the top has three menus. **File**: **New**, the templates **Greeting**, **Shop**, **Quest giver** and **Follower**, **Open...**, **From game...**, **Save**, **Save As...**, **Duplicate**, **Export to game** and **Export all**. **Edit**: **Undo**, **Redo**, **Add node**, **Delete node** and **Replace...**. **View**: **Arrange**, **Fit**, **Problems** and **Check story**. Beside them are buttons for what you use all the time. **Find node** is over the boxes, at the right.

- **Nodes** are boxes: the title, what the NPC says, and the player replies under it. The node that opens the dialogue is green and marked **START**.
- **Arrows** go from a reply to the node it leads to. A reply with a roll also has a red dot: its red arrow is where a failed roll goes. A reply with no arrow ends the dialogue (**[end]**) or goes back (**[back]**).
- In the reply rows, **?** means the reply has conditions, **%** a roll and **!** results.
- Drag a node by its title. Drag from a reply's dot to a node to link the reply to it; drop on empty space to make a new node there. Right or middle drag moves the view. Double-click empty space to add a node.
- To delete a node, click the **x** on its title, press **Delete**, or use **Delete node** in the **Edit** menu or the side panel. Replies that led to it now end the dialogue. If a reply is marked, **Delete** removes only that reply.
- To change the order of the replies, drag a reply up or down inside its box, or use **Up** and **Down** beside it in the side panel.
- **Undo** and **Redo** (or **Ctrl+Z** and **Ctrl+Y**) take back and redo changes to the dialogue, up to 60 steps.
- **Add node** in the **Edit** menu. **Save** and **Save As...** keep the dialogue as a `.json` file (in `<game>\scripts_src` by default); **Open...** reads one back.

The panel on the right has four tabs. **Node** shows the box you clicked. **In the game** tells whether the game knows this script (see **A new dialogue** below), and has the compiler and the problems. **NPC** has the talking head, the shop, the delivery quest and the follower. **Dialogue** has the script name (up to 8 letters), the NPC name, and the line the NPC floats when it will not talk. **When the NPC talks** lists the start rules: the first rule whose conditions all pass picks the opening node.

**Talking head** in the tab **NPC** gives the NPC one of the game's talking heads: **Choose head...** shows them with pictures, **Background** picks what is behind the head, **No head** takes it away. Heads without pictures in your game folder are not listed. The head moves, but it is silent, unless its lines have a recorded voice: see **Talking heads**. **Make one...** opens the screen for a head of your own.

**Follower** in the tab **NPC** lets the NPC join the player. **Make this NPC a follower** adds the reply "Come with me." and five nodes: it joins, the party is full, its dialogue while it follows, its dialogue while it waits, and goodbye. All of it can be changed. **While it follows you** and **While it waits for you** pick the node that opens the dialogue then; **[The usual dialogue]** opens it as always. The results are **Becomes your follower** and **Follower keeps a distance** (3, 6 or 9 hexes), **Follower waits here** and **Follower leaves you**. The condition **Room for a follower** passes when the party has a free place: one for each two points of Charisma, one more with Magnetic Personality, five at most. The game also takes only one follower of each kind of critter; another one of the same kind does not join. The script uses two local variables. While a game NPC follows, what its own script does all the time (walking about, going home, attacking) rests; it goes on after the NPC leaves. The older result **NPC joins, but does not follow** is what the game's own scripts use: those move the companion themselves.

**Let the player give it fight orders...** (with the NPC selected on the map) adds its kind of critter to the game's list of companions, `data\party.txt`, so the combat control screen works for it. **Games saved before that do not load any more**, because a saved game counts the companions of that list. An NPC follows without this too.

**Levels and combat...** (with the NPC selected) writes stronger versions of the critter that the follower turns into as the player gains levels: how many times, every how many levels, and the hit points, skills, armor class and melee damage each time. It also sets how the follower fights (mood, weapon, distance, whom it attacks, when it flees, drugs) and up to ten lines for each moment of a fight, such as when it is hit or flees. It uses the same list of companions, so older saved games do not load after it either.

**When the NPC stops talking for good** sets what ends all talk with this NPC: **The player attacks them**, **The player is caught stealing from them**, or a list of conditions that is checked when the player tries to talk (for example karma or a quest stage). A reply can do it too: tick **The NPC never talks to the player again** on it, and the graph shows **[never again]** before its text. For what the NPC says, add the result **Stop talking for good**. The NPC then floats the line written there, at once and each time the player tries to talk again. An empty line floats nothing. The script remembers it in a local variable that the editor picks; the panel shows its number.

Click a node to edit its title, what the NPC says, the results **When the NPC says it**, and its replies. Click a reply to edit:

- its text, and which Intelligence sees it: **Any**, **Normal (4+)**, **Smart (7+)** or **Dumb only (3 or less)**,
- **NPC mood after this reply**: **Happier**, **No change** or **Angrier**. Replies show in the colours of the Empathy perk: blue, green and red, in the graph, the list and the test. In the game the player sees them only with that perk. On its own the mood only moves the talking head; to make it matter, add a result (for example a local variable) and use it in a condition,
- where it **Goes to**: a node, **[End dialogue]** or **[Go back]**,
- **Shown only when** — conditions. Each is one of: a **Skill**, a **SPECIAL stat**, **Level**, **Gender**, an **Item carried** (and how many), a **Global variable**, a **Local variable**, **Karma**, a **Perk**, a **Trait**, or a **Quest stage**, compared with **at least**, **at most**, **is**, **is not**, **more than** or **less than** a number. Items, variables and quests have a **Find** box: type part of the name and click the match.
- **When chosen** — results: **Give item** (makes a new item), **NPC hands over an item** (moves one the NPC carries to the player), **Take item**, **Set global**, **Add to global**, **Set local**, **Add to local**, **Karma**, **Give XP**, **Set quest stage**, **Open barter**, **Start combat**, **Stop talking for good**, **Run script**.
- **Roll** — a **Skill roll** or **SPECIAL roll** with a modifier, and where to go **If the roll fails**.

**Run script** runs your own lines of Fallout script (SSL) when the reply is chosen, before the dialogue goes on. Type them in the box, or click **Load from file...** to copy them from an `.ssl` file. Write only the lines to run, without `procedure`; `self_obj` is the NPC and `dude_obj` the player. The lines may have variables of their own. Use built-in commands and numbers: names from header files do not work. A mistake the editor can see (an open quote or bracket, a `begin` with no `end`, a missing `;`) is shown in red and stops the export; the compiler finds the rest. **Test / Simulate** says where the script runs but cannot play it.

**Go back** returns to the node the player came from, up to 8 steps. The results under **When the NPC says it** do not happen again on the way back. With nothing to go back to, the dialogue ends. **Add go back reply** adds such a reply.

**Test / Simulate** plays the dialogue as the game would. Set up the test character on the right: SPECIAL, level, karma, gender, any skill, and every item, variable, perk and trait the dialogue checks. Click **Restart** to start again with the new values. Click a reply to pick it. Rolls can be real dice, **always pass** or **always fail**. With **Show hidden replies and why** on, replies the character cannot see are listed with the reason (for example "needs: Carries at least 1 x Bottle Caps (has 0)"). Results show in the conversation as they happen, and **Character now** shows the items and variables after them. The current node is selected in the graph. **Attack the NPC** and **Get caught stealing** test what ends all talk, when it is set; **Talk again** talks to the NPC once more with everything that has happened.

**Export to game** checks the dialogue, then asks if it would replace files it did not write itself (each old file is kept as `.bak`, `.bak.2` and so on (up to 5 copies)), and writes:

- `<game>\scripts_src\<name>.ssl` — the script source. It uses only built-in script commands, so it needs no header files.
- `<game>\data\text\english\dialog\<NAME>.MSG` — the text: the refusal line is 100, the line for when the NPC stopped talking is 101, each node's NPC line is 200, 220, 240 and so on, and its replies follow it (201, 202, ...).
- With **sslc.exe** set (sfall's script compiler, under **Export** in the dialogue settings), it also compiles `<game>\data\scripts\<name>.int`. Without it, compile the `.ssl` yourself.
- The settings panel lists problems that block export, and warnings. One warning: a dialogue that uses local variables needs `# local_vars=N` (or more) on its line in `scripts.lst`; the export raises the number for you.
- **Test**: like in the game, ranks of the Smooth Talker perk count as extra Intelligence when the simulator decides which replies show.

**A new dialogue** needs one more step, once: the game finds a script by its line in `scripts.lst`, so a new script needs a line there. **In the game**, in the dialogue settings, says whether the game knows the script:

- **Add to the game...** (for a new script) exports the dialogue, adds its line at the end of `data\scripts\scripts.lst` and gives the script to the critter selected on the map. It needs **sslc.exe**, says first what it will change, and adds nothing when the script does not compile. The old list is kept as `.bak`, `.bak.2` and so on (up to 5 copies). Save the map after it.
- After that, **Export to game** is all you need after each change. When the NPC has to remember more, it also raises `# local_vars=` on the script's line.
- **Give it to** gives the script to another critter selected on the map. The script it had is taken off, with all it did.
- **Use line** links the dialogue to a script of the same name that the game already has. **scripts.lst line** sets the line by hand.
- A dialogue opened with **From game...** is already known to the game: just export it.
- Close the game before adding a script. An NPC added to a map does not show in saves that already visited it.
- When you share the mod, include `scripts.lst`.

**From game...** opens a dialogue of the game: a list of every script that talks in the dialogue window, with a **Find dialogue** box. For a critter on the map, the **Objects** tab has **Open its dialogue**.

- The script's own start rules stay, and so does all the script does outside the dialogue. Green boxes can open the dialogue. Blue boxes say nothing and decide where the dialogue goes on. Brown boxes do something the designer has no words for: they are kept as the game has them, and only their texts can be changed. A text with **~** before it comes from the script or another text file.
- **Export to game** needs sfall's **sslc.exe** to compile the script again. The compiled script and the text are written as loose files; files that were there are kept once as `.bak`.
- Characters that only float text over their head have no dialogue window and are not opened.

**Change only the nodes I edited** (on at first, under **In the game**) patches the script and does not write it again:

- The dialogue is compiled as a whole, but only the changed and new nodes are taken from the result and joined into the original `.int`. All other procedures keep their code; only addresses move. The joined file is read back and compared before anything is written. In the `.msg` file only changed and new lines are written.
- What the dialogue needs around the nodes comes along only when you use it: a fight after the dialogue, **Go back**, an NPC that stops talking, another head.
- Your changes are kept in `scripts_src\<name>.patch.json` (with an open mod in `scripts_src\<mod>\`), together with the original files. When the script under your patch is a newer one, **From game...** puts your nodes into it. Nodes are matched by their name in the script. The editor lists nodes that both sides changed, and nodes that are gone.
- **Take my changes out...** puts the original files back and renames the patch to `.patch.json.old`.
- A script with a part the editor cannot read cannot be patched.

**More conditions and results.** The lists have everything the game's own dialogues use often: caps, items worn or held, party members and party size, time, day and month, health and poison, map, town and known places, flags and parts of variables, map variables, and what the NPC has, is, sees and does; and results that heal, hurt, move or kill, pass time, mark places on the world map, change the party, float or log a message, change barter prices and more. Hold the mouse over one, or read the grey text beside it, to see what it does.

- **and / or**: the button between two conditions joins them. Conditions joined with **or** make a group; one of the group must pass.
- **Only when...** gives a result its own conditions.
- **Remember an answer**, **Remember a roll** and **Number by chance** keep a value in a variable of the script. The condition **Variable of the script** reads it.
- **Add another wording** gives a reply more wordings; the game picks one by chance.
- **Test from here** starts the test at the node you clicked. The mouse wheel zooms, **Fit** shows the whole graph.

### Shops and delivery quests

Both are in the tab **NPC** of the dialogue designer.

**Shop**: **Let this NPC sell things...** writes a stock into the NPC's script: kinds of goods with a least and a most number and a chance, the money, and after how many days it is filled up again. The goods are in the NPC's inventory, so they can be stolen or looted. **Add a reply to trade** opens the trade screen. The game only trades with critters whose prototype allows it: **Let this kind of critter trade...** changes that prototype, for all critters of the kind.

**Delivery quest**: **Make a quest to bring an item...** adds a Pip-Boy quest with its variable, three nodes, and the replies to take the job and to hand the item over. The item is taken and the reward given in the same reply. **Save quests** writes the quest files.

### Quest editor (Play mode)

Each Pip-Boy quest is a global variable that holds its stage. The Pip-Boy lists the quest under its place once the variable reaches the **shown** stage, and marks it done at the **done** stage. The quest editor reads the game's `data\quests.txt`, the quest texts in `quests.msg` and the place names in `map.msg`.

- The list on the left shows every quest; type in **Find quest** to filter it by text, variable name or note. Click one to open its stage graph, where each stage is a node connected in order. **Fit view** puts the zoom back to 100%. The panel on the right edits its Pip-Boy text, the place it is **Listed under**, its variable (with a **Find** box), its named stages and a note. Named stages are listed by value. Click a stage node to change its value and name; click **Shown** or **Done** to change the stages where the quest shows and where it is done. A **Pip-Boy preview** below shows the place, the quest text, and the quest in the shown and done states.
- **New quest** adds a quest with a new global variable, under the place of the selected quest. **Delete quest** asks first and removes it from the list. **< Back to map** keeps your changes in the editor until you save.
- With no quest selected, the panel lists the problems it finds. A named stage outside the shown and done stages, or two named stages with the same value, stop the save.
- **Save to game folder** writes `data\data\quests.txt` and `data\text\english\game\quests.msg` as loose files. New quests also add their variables to `data\data\vault13.gam`; saved games made before that will not have the new variables, so start a new game to test. Files that were already there are kept as `.bak`, `.bak.2` and so on (up to 5 copies).
- In the dialogue designer, use the condition **Quest stage** and the result **Set quest stage** to move a quest on.
- The quest panel reads every compiled script once, by itself. It lists every dialogue that checks or sets the quest's variable, with what it does (for example: sets stage 2; checks stage 2). Click a dialogue to open it in the story editor's Dialogues view. Other scripts that use the variable are named below the list. It warns when nothing starts the quest or nothing can finish it. Changes that are not exported yet are not in this list.

### World map editor (Play mode, Fallout 2)

Click **Create** at the top, then **World Map** to edit the locations of the Fallout 2 world map (`data\city.txt`). Load the game folder first. Fallout 1 keeps its locations inside the game program, so it cannot be edited here.

- The world map picture shows every location as a circle: green if it is **Known at the start of the game**, grey if it is hidden until a script or the player finds it, orange for the picked one.
- Click a circle to pick it and drag it to move it. Double click a circle, or a name in the list on the right, to open the map of its first entrance. Right drag pans the map, the wheel zooms. The list on the right (with **Find**) picks a location and moves the map to it.
- Each location has a **Name**, **World X** and **World Y** (pixels on the world map), **Circle size** (Small, Medium, Large), **Locked** (Not set, Off, On), and the **Town map art** and **Town map label art** numbers (-1: no town map; travel goes straight to entrance 0).
- **Text on the label** and **Make label** draw the 82 x 18 label for the list of towns into `data\art\intrface`, add it at the end of `intrface.lst` and set **Town map label art**. Save the world map after it.
- **Entrances** are the ways in: each has **On**, the map (from `data\maps.txt`), its spot on the town map (**Town map X/Y**), and the **Elevation**, **Hex** and **Facing** to start on (-1: the map's own start). **Open map** opens that map in the editor. **Add entrance** adds one (up to 10); **x** removes one.
- **New location** adds a location in the middle of the view, with an entrance to the map you have open if it is in `maps.txt`. New locations can be removed again; the game's own locations cannot, because scripts find locations by number. Untick **Known at the start of the game** to hide one instead.
- **Save to game folder** writes `data\data\city.txt` as a loose file (an existing one is kept as `city.txt.bak`, `city.txt.bak.2` and so on (up to 5 copies)). **Reload** reads it again from the game data. Saved games keep world map state, so start a new game to see the changes.
- A new map needs its own line in `data\maps.txt` before an entrance can use it.
- **Undo world map** and **Redo world map** (or **Ctrl+Z** and **Ctrl+Y** when no text field has focus) take back and redo changes to the locations: moves, fields, entrances, new and removed locations. A change counts once it is finished (a drag ends or you leave a text field). The undo list is emptied when you reload.

### Paint the world map

**Paint the map** in the World Map screen changes the land itself (Fallout 2 and games built on it). The map is made of squares of 50 x 50 pixels, the same that the game uses. Every square looks at its neighbours and joins them without a seam. New land is laid out of large, unchanged pieces of the game's own plains, mountains and sea, and its coasts are measured from the game's coasts.

- **Squares** — click or drag to put down **Sea**, **Plain**, **Mountains**, **Snowy mountains**, **River**, **Road**, **The old map** or **No river or road**. **Squares at once** makes a click wider. The same squares give the same land, in whatever order you put them down.
- **Free brush** — paints without squares, over them. **Brush size** is in pixels.
- **Copied land** — **Copy from this map** or **Copy from another game...**, then drag a box. **Turn**, **Mirror**, click the map. **Keep this piece** saves it as a `.land` file in `WorldPieces` in the editor's data folder, and **Open a piece file...** opens one from somebody else.
- **New ground...** and **Change it...** — a ground of your own: water, flat land, high land, river or road; its picture (the plains or mountains of your map, **Cut it from this map**, **Cut it from another game...**, **From a picture file...**); its colours; **Ragged edge**, **Height, %** or **Line width**; **One can walk there** and **Encounters like**. It is a `.ground` file in `WorldGrounds`, which you can give to others; **Open...** beside **Change it...** opens one.
- **Make a land** — a whole new land by chance from **Sea, %**, **Mountains, %** and **Rivers**.
- **Use a picture...** and **Save as a picture...** — the whole map from or to a picture file.
- **Put the map in the game...** writes the changed tiles (`art/intrface/wrldmp*.frm`), the masks of where nobody can walk (`data/*.msk`) and the ground of the squares in `data/worldmap.txt`: all files or none. Painted squares take over how often something happens and the encounter table from the nearest square with the same ground. Old files are kept as `.bak`. Where several tiles share one picture or mask, a painted tile gets its own (`wmtile*.frm`, added at the end of `intrface.lst`).
- **Bring the old map back...** puts back the files from before the first time. Changes you made to encounters since then stay, except in painted squares.
- The painting is kept in `WorldPaintings` in the editor's data folder, one for each game or mod. If another program changed the map of the game, a new painting starts, and the old one is put aside as `.old`.
- Limits: the number of map tiles stays the same, and Fallout 1 keeps its map in another way.

### Random encounters

**Encounters** in the World Map screen shows and changes `data\worldmap.txt` (Fallout 2). The world map is cut into squares of 50 pixels. Each has a terrain, how often something happens in the morning, afternoon and at night, and a table.

- A table holds up to 41 encounters. Each has a chance, conditions (player level, a variable, time), the groups with their numbers, and what the groups do to each other.
- A group holds up to 10 kinds of critters, with what they hold and carry, whether they are dead, and a script.
- Many squares share a table. **Give this square its own table** copies it; **Paint this square onto others** gives it to the squares you drag over.
- Lines you do not change stay letter for letter. A line that says more than the fields can show is kept as text.
- **Save to game folder** writes the file, keeping the old one as `.bak`, `.bak.2` and so on (up to 5 copies). Start a new game to see the change.

### Text lines (.MSG files)

1. Click a dialogue name from the game data to open it, or click **New dialogue**. **Find dialogue** filters the list. **Reload** reads the file again from the game data.
2. **File name (8.3 .MSG)** — 1 to 8 characters (A-Z, 0-9, `_`, `-`) plus `.MSG`.
3. Each line has **Message ID**, **Sound** and text. Scripts show a line by its message ID. A warning appears for duplicate IDs, empty text or a bad file name.
4. **Add line** adds a line with the next free ID (steps of 100). **Remove line** deletes a line.
5. **Save to game folder** writes `<game>\data\text\english\dialog\<NAME>.MSG`. The game reads this loose file before `master.dat`.
6. **Save As...** writes the file to any folder.

The file uses the `{id}{sound}{text}` format with CRLF line ends. The editor keeps comment lines that start with `#`, empty lines and the original line wrapping: a file you open and save without changes stays the same byte for byte. A message you change is written on one line. Comments above a line you remove are removed with it.

## 11. Encounter planner

**Encounter planner...** (**Create** menu) makes a new map for random encounters from whole pieces of the encounter maps of the open game. It is for Fallout 2 only.

- **Terrain** (Desert, Mountain, Ocean, City, as in `data\worldmap.txt`) and **Frame of** (the map that gives the exits, black covers, scroll blockers, cliff or shore; **Any** takes one of them).
- **Plan seed**, **Lots**, **Small things**, **Forest, %** and **Rough ground, %**; for a city also **Streets** and **Ruins**. The picture is the real map and changes at once. The same settings and seed give the same plan. **New plan** takes another seed.
- **Move** (drag lots, small things and the player's start; right click removes), **Place** (pick a picture under **Kind of lot**, then click the map), **Forest** and **Clear forest** with a **Size**. **Undo plan** and **Redo plan** go back and forth. After a change by hand, the settings wait for **Plan again with these settings**.
- The mouse wheel zooms at the mouse, as do **Zoom -** and **Zoom +**. The middle button moves the view; with **Move**, dragging empty ground does too. **Fit** shows the whole map.
- **Enemies** (beside **Land**): **Add a group** sets who comes, how many, what they do, the chance, the level and what the player reads. **Pick areas on the world map...** chooses the squares. **Put them on the map yourself** places single people or animals of a group with the tool **Enemy**: they get the weapon, the things, the script and the team that the group has in `data\worldmap.txt`.
- **New map name** and **Make this map**: the map opens in the editor. It has one elevation, the map script of the terrain, and a sealed border: the player can only leave over the exit grids.

**Random encounters** (Map tab), **With its own enemies**: **Add this encounter to the game** writes the encounter for the open, saved map. It goes as a line with `Map:` in the encounter tables of the picked squares in `data\worldmap.txt`. A table that other squares use too is copied first, so nothing changes for them. The text after "You encounter:" goes in `text\english\game\worldmap.msg`. **Change...** and **Take out** work on it later.

**Add to random encounters** (Map tab) puts the open map in the game's list, also a map you drew yourself. Save it first. The editor adds the map to `data\maps.txt` when it is not there, sets it up as an encounter (not saved, no resting, music and sounds of that terrain, up to six `random_start_point` hexes on open ground with a way to the exits) and adds it to the list of the terrain in `data\worldmap.txt`. Copies of both files are kept. The game has room for 20 maps of one terrain. **Take out of random encounters** removes it from `worldmap.txt`; its entry in `maps.txt` stays, so the numbers of other maps do not change.

## 12. Test in Game

**Test in Game** runs the current map in the game engine.

1. Load the game folder and open or make a map. The Check tab must show no errors. The first time, **Test in Game** shows the programs in your game folder: click the one that starts your game, and the test goes on. Change it later under **Program that starts your game** in the Check tab.
2. Click **Test in Game**. The editor:
   - writes the map to `<game>\data\maps\<NAME>.MAP`,
   - writes `<NAME>.edg` there too when Hi-Res Patch is on,
   - sets `StartingMap=<NAME>.MAP` in the `[Misc]` section of `<game>\ddraw.ini`,
   - starts the program you chose.
3. In the game main menu, choose **New Game**. Sfall loads the test map instead of the first map.

Choose the program you normally play with, such as `fallout2HR.exe`, `fallout2.exe` or `fallout2-ce.exe`. The first two use sfall from `ddraw.dll`, and sfall loads the mods in `mods\mods_order.txt` and the settings in `ddraw.ini`. Loose files in `data\maps` have higher priority than mod files, so the test map loads together with the mods. The dialog shows the mods that the editor loaded. The editor needs the game folder to be loaded for this mod list; it does not change `mods_order.txt` or `ddraw.ini` mod settings.

Backups:

- The first test keeps the original `ddraw.ini` as `ddraw.ini.ofeditor.bak`.
- When the test replaces a map or `.edg` file that is already in `data\maps` (for example `ARTEMPLE.MAP`), the editor first keeps the original as `<NAME>.MAP.ofeditor.bak`. Later tests keep that same first backup.
- The list of files the tests changed is in `<game>\ofeditor_test_files.txt`.
- With Hi-Res Patch off, an old `.edg` file from an earlier test is removed, so it does not change the new map.

**Start at a hex:** point at a hex and press **T**. The test map gets that hex as its start; your own map does not change. **Start where the map starts** forgets it.

**Give the player things for the test** (Check tab): items, skills, SPECIAL, experience, and quests or other global variables. The editor compiles a small sfall script (`gl_shtst.int`; it needs `sslc.exe`) that gives them once, when the new game has begun. **Restore game files** takes the script out again.

To undo the test, click **Restore game files (undo Test in Game)** in the Check tab. Map files you saved yourself after the test are left alone. The editor:

- puts the original `StartingMap` line back in `ddraw.ini`. Other changes you made to `ddraw.ini` after the test stay.
- puts back the map and `.edg` files that the test replaced, and deletes the ones that only the test added. A file you changed after the test (for example saved over it) is left alone, with its backup, and the message names it.
- deletes the backup files.

The editor reads and writes `ddraw.ini` byte for byte, so comments in other languages stay as they are.

Notes:

- **Test in Game** works with Fallout 2 and sfall, and with Fallout 1. Fallout 2 needs sfall (a `ddraw.ini` with a `[Misc]` section).
- With Fallout 1, **Test in Game** writes the map as `V13ENT.MAP` and starts the program you chose. Click **New Game** to stand on it. Test equipment and start hex are not available for Fallout 1. **Restore game files** puts the old map back.
- A Fallout 2 engine needs a Fallout 2 map (version 20).
- Until you click **Restore game files**, the game uses the test map instead of the original map with the same name, also in a normal game.
- Close the game before you run **Test in Game** again on a changed map.

## 13. Save and put the map in the game

**What Save writes:** before any map file is written, a box lists the files (the map, the `.edg` edges with Hi-Res Patch, the open mod) and what changed since the map was loaded or saved last: the header, floor and roof squares on each elevation, objects added, removed or changed, and the map edges. Click **OK** to write, **Cancel** to stop. If nothing changed, the box says so.

1. Open the **Check** tab and fix all errors.
2. Click **Save As...** and write the map into the game's `data\maps` folder, or into a copy.
3. With Hi-Res Patch on, keep the `.edg` file next to the `.MAP` file.
4. To reach the map from the world map in Fallout 2, pick a **Map music** in the **Map** tab: this adds the map to `data\maps.txt`. Then add it as an entrance in the world map editor. For Fallout 1, add it to `map.msg` yourself: the editor does not change that file.
5. Prototypes, art and scripts used by the map must exist in the game data.

The editor writes clean maps: it clears the saved-game flag, pads script extents as the original engine expects, sorts objects by tile, clears unused name bytes and script program pointers, and drops extra bytes after the object section. The map data stays the same; the self test checks this for every real map it reads.

### Start a mod

**Mods...** is in the **Map** tab; type a name there and click **Start the mod**. While a mod is open, everything the editor writes for the game goes into `mods\<name>\` and not into the `data` folder: maps, dialogue, compiled scripts, quests, the world map, items, characters, pictures and lists. With two mods or more, **Report conflicts** in the list lists the files that more than one of them changes.

- **Start the mod** — makes the folder with a small text file (`shelter_mod.txt`: author and a few words), adds the name as the last line of `mods\mods_order.txt` (the old file is kept as `.bak`, `.bak.2` and so on (up to 5 copies)), and opens the mod. A name that is already in the `mods` folder is refused.
- **Open mod** and **Close mod** — choose where your work is saved. The editor remembers the open mod for each game folder. The game files are read again, so save quests and the world map first; the editor asks when they have unsaved changes. The map on screen stays, and **Save** asks for its new place.
- **On in the game** — adds the line to `mods_order.txt`, at the end, or takes it out. All other lines stay as they are. Switching off the open mod also closes it.
- **Set aside...** — the game reads the `data` folder before any mod. When that folder has its own copy of a file you save, nothing is written over: the editor tells you and copies that file into the mod. **Set aside...** renames the old copies to `<name>.aside`, and **Put back** undoes it. While they are set aside, your game without the mod does not have them.
- **Test in Game** writes the test map into the open mod. **Restore game files** takes it out again, unless you saved the map.
- Music (`sound\music`) and script sources (`scripts_src`) stay where they are, because the game does not read them from a mod's folder. **Export as a mod...** adds them.

- **Move old work into <mod>...** — lists the new and changed files of the `data` folder, as **Export as a mod** does. Each ticked file is copied into the mod and compared; then the old one is renamed to `<name>.aside`. All copies are made before the first file is renamed. A file that the mod has in another version is not moved. **Put back** returns the old files. Music and script sources stay.

It needs sfall 4.4 (or 3.8.40) or newer, or Fallout 2 CE. Fallout 1 has no `mods` folder.

### Check my mod

**Check my mod...** in the **Map** tab reads all files you added or changed: maps, scripts, texts and quests. It reports what they use and nobody has, exits to maps that are not there, dialogue lines without a text, and quests that nothing starts or finishes. Findings under **Mods and load order** say which other mod your files need, or when a file in the data folder hides one of yours. **The whole game, not only my files** does it for everything; the original game has findings too. It does not play the game.

### Fix-Boy recipes

**Fix-Boy recipes...** is in the **Create** menu when the game data has `config\pbs_craft.ini`, which comes with the EcCo mod. The screen lists the recipes by category.

- **Choose item...**, **How many it makes** — the `output` of the recipe. The picture sizes `pic_w` and `pic_h` are set from the item's inventory picture.
- **Unlocked by variable** — the `gvar` line: the name of an sfall global (exactly 8 letters) or the number of a global variable. A dialogue sets the first kind with the result **Set a shared value (sfall)**.
- **Components** (`input1`, `input2`...), **Tools** (`tool1`...) and **Skills** (`skill1`...) — each line is needed. Items of one line replace each other; skills of one line are added up.
- **Needs a schematic** and **Can be taken apart again** — the `schema` and `undo` lines.
- **Save recipes** writes the file into the open mod, or into the `data` folder. Lines that you did not change keep every byte, also their notes. New problems must be fixed before saving; problems the mod already had do not stop it.

### Perks

**Perks...** in the **Create** menu changes the perks of Fallout 2 and makes new ones. The rules of the 119 perks of the game are in its program; the editor reads them there and never writes to it. Your changes go into the perk file of sfall, the one that `PerksFile` in `ddraw.ini` names.

- **New perk**, **Copy as new perk** - a perk with a number from 119 to 255. New perks need sfall; Fallout 2 CE reads only the changes to the perks of the game.
- **Back to the original** - takes your changes to a perk of the game away. **Delete perk** takes a new perk away.
- **Choose a perk picture...** - the pictures of `skilldex.lst`. **Add my own picture...** adds a PNG or JPG at the end of that list, 140 x 117, in the colours of the game.
- **Perk level**, **Perk ranks** and SPECIAL - who can pick it. With 0 ranks nobody can.
- **First rule**, **Second rule**, **What counts** - a skill or a global variable, and whether one of the two is enough.
- **What it does** - a stat that changes with each rank. A new perk has three stats and three skills. The effect of a perk of the game is in its program and stays.
- **Save perks** - writes the file and keeps the old one as `.bak`. Lines you did not change keep every byte, also comments and traits. If `ddraw.ini` names no perk file, the editor asks first and then adds the line.

### Export as a mod

**Export as a mod...** is in the **Map** tab, the **Story** tab and the story editor. It gathers what you changed into a folder, a `.zip` or both. It only reads the game folder.

- **What is listed** — every file in the folder of the open mod, or in the game's `data` folder when no mod is open, is compared byte by byte with the one in the game's `.dat` files and the installed mods. New and different files are listed by kind, with a tick, their size and the reason. The map on screen is listed too when it was saved outside the `data` folder. Music that a map in `maps.txt` plays is added. So are the files of installed mods that your maps use: pictures, prototypes, scripts, dialogue and talking heads.
- **What is never listed** — saved games, backups, `.ini` and `.cfg` files (except the Fix-Boy recipes, `config\pbs_craft.ini`), `.dat` files and programs.
- **No tick at first** — files of installed mods, scripts without a source, files of a kind this editor does not write, maps that come out different when they are saved again, maps saved without a change, files left by **Test in Game**, and sources (`.ssl`, `.character`, `.tileset`). Tick what is yours. The ticks you set stay when you click **Look again**. Pictures, English texts and lists that you copied into the data folder from another mod do start with a tick: the editor cannot know who made them. Take the tick away.
- **Mod name**, **Mod author**, **About your mod** — for the folder, the `.zip` and the readme. The author is empty unless you fill it in.
- **sfall mods folder** — files go to `mods\<name>\`. The player adds `<name>` as the last line of `mods\mods_order.txt`. This needs sfall 4.4 (or 3.8.40) or newer. Files in the player's `data` folder still win over it.
- **Loose files (data folder)** — files go to `data\`. New items and critters are made read-only, because the game deletes them at its start if they are not. After unpacking a `.zip`, check that they still are.
- Music always goes to `sound\music`, and sources to `scripts_src`.
- **Good to know** — warns about unsaved work, lists that replace the whole list, mods the player needs, files that are missing on this computer, a needed list without a tick, and maps without a number in `maps.txt`.
- **Write the mod...** — choose a folder outside every game folder. A folder that has the name of the mod and holds a game is refused. If the mod's folder already has files, the editor asks, renames it to `<name>_old` and writes a new one. An old `.zip` is kept once as `.zip.bak`.
- Afterwards the editor reads the folder and the `.zip` back, compares every file and opens every map. This does not replace a test in the game.

Music with the name of an original one is not found, because the game keeps its music outside the `.dat` files and there is nothing to compare it with.

## 13b. Autosave, restore and undo history

- **Autosave** keeps a copy of unsaved maps and other open work (dialogue, character, talking head, tileset, item uses, world map, quests, Fix-Boy recipes) in the editor's own folder every 3 minutes. After a crash the maps come back by themselves. Other work goes into a folder with the date, and a message says where; a dialogue, a character and a tileset can be loaded again on their own screens. A copy goes away when its work is saved.
- **Session** — saved maps that were open are opened again at the next start, with their zoom, place and elevation. Unsaved maps come back first.
- **Recent files** on the start screen list the last map files you opened. A map that is open already comes to the front.
- **History** in the **Edit** menu lists the changes of the open map by name, the newest on top. Click a line to go back before it. Steps you took back are under **Undone**; click one to do it again.
- **Snapshots** (in the History window) — keep a copy of the map under a name with **Save snapshot**. **Open** opens the copy in a new tab with the file name of the map, so **Save** puts it in place of the file. **Delete** asks first.

## 13c. Cache

**Open cache...** under **Options...** lists the prototype and learned-data cache files with their size. **Clear cache** deletes them. The next start reads prototypes and learns map data again. Maps and mods do not change.

## 13d. Report a problem

**Report a problem...** on the start screen saves a small text file to the folder you choose. It has the editor version, the open maps, the mods, the current screen and the last 40 errors. Of every path only the file name is kept. Read it before you share it.

## 13e. Fallout 1 world map

With a Fallout 1 game folder, **World Map** lists the maps of the game by number (from `text/english/game/map.msg`). Fallout 1 keeps the places of its world map inside the program, so they cannot be edited. **Open** opens a map in a new tab.

## 14. Menu commands

There are no Unity menu commands. Everything is in the editor in Play mode: **Restore game files** and **User manual** are in the Check tab, and **Help (F1)** in the **Help** menu.

## 15. Limits and notes

- Tested game data: Fallout 2 (GOG with RPU, EcCo and the other mods) and Fallout 1 (Steam, with the High Resolution Patch). The game data loader reads Fallout 1 DAT1 archives (big-endian directory at the start, LZSS blocks) and Fallout 2 DAT2 archives, plus loose files. With the Fallout 1 folder, 2684 prototypes, 960 scripts and 1621 tile names load with 0 missing prototype files. All 72 Fallout 1 maps open, write back with all their data, and validate with no errors. The written file can differ from the original bytes because the editor writes clean maps (see section 13).
- **Test in Game** is not available for Fallout 1. Fallout 1 maps use MAP version 19. The self test does not start the Fallout 1 or Fallout 2 engine.
- The editor does not change `map.msg` (Fallout 1). It changes `maps.txt`, `city.txt` and prototype files only when you pick a **Map music**, save the world map or save in **Items and scenery**, and it writes them in the game's loose `data` folder.
- With the game folder loaded, the canvas draws original FRM art; without it, generated isometric shapes. At **Fit** the whole 100 x 100 tile map and all 200 x 200 hexes are centered in the canvas; clicks, hovers and markers use the same screen positions as the drawing.
- **Test in Game** changes the game's `StartingMap` setting and writes a map into the game folder. Newer Fallout 2 CE versions keep that setting in `data\config\game#patch.cfg`; the editor changes it there too. Use **Restore game files (undo Test in Game)** in the **Check** tab to undo all of it.
- Mods that use sfall folder or DAT entries in `mods\mods_order.txt`, `[ExtraPatches]` `PatchFileXX`, `patchXXX.dat`, `f2_res_dat` and loose `data` files are read by the editor and loaded by the engine. For mods that need their own program, choose that one in the **Check** tab. Modded maps in the supplied folder (for example `ABBASEM.MAP`, `DENBUS1.MAP`, `NCR1.MAP`) open, validate and write back with the modded game data. Some modded maps have objects with object id 0 and a negative map index; the editor reports these as warnings, not errors, because the game accepts them.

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

It enters Play mode, opens `ARTEMPLE.MAP` from the game in the Play mode editor, paints and undoes, draws a building with a door, clicks the Show menu with real mouse events, and leaves Play mode. Unity closes by itself at the end. The report and screenshots are in `%TEMP%\of_gui_test\`. Screenshots show only the Unity window, not other apps. The test does not save maps and does not start the game.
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

The Play mode editor has a dark theme. The tabs at the right are **Tool**, **Objects**, **Map**, **Variables**, **Story** and **Check**; the selected tab is amber. The **File** menu has the game for new maps and the **Sfall** and **Hi-Res Patch** switches (both on from the start). The top right corner names the open game and its mods; click it to see the full list of archives. The map canvas works with left click, right or middle drag, Alt + left drag, the mouse wheel, and the Delete key. Drag the edge between the side panel and the map to make the panel wider or narrower; the width is remembered. Fields in the side panel fit the panel width. A status line at the bottom shows the current tool, elevation, zoom and saved or unsaved state. **Quit** in the **File** menu and on the start screen, or **Ctrl+Q**, closes the program; it asks first when something is not saved.

The Play mode editor uses its own file picker instead of the Unity file dialog:

- **Open Map...**, **Save As...**, **Save to game folder** and **Change folder...** (in **Options...**) open a file picker panel. Click a folder to enter it, click **Up** to go back, click a drive in the **Drives** row to switch drives, click a folder in the **Recent** row to open it again, use the arrow keys to move, Enter to open and Backspace to go up, type a path and click **Go**, then click **Open**, **Save** or **Use this folder**.
- Messages and questions open in a centered panel with **OK** and **Cancel**.
- The last game folder, game format and Sfall / Hi-Res Patch choices are saved with `PlayerPrefs`.
- On start, the Play mode editor tries common game folders (for example `D:\Games\Fallout 2`). If no folder is found, open **Options...** and choose the folder.
- **Test in Game** needs Fallout 2 with sfall (see section 12).

### Help and tooltips

- Click **Help (F1)** in the **Help** menu to open the in-tool manual. It opens on an **Index** of 10 chapters (Getting started, Open and save maps, Paint the ground, Place things, Buildings ruins and caves, Make the map playable, Story tools, Share your work, Reference). The index stays on the left; click a page to read it.
- **Search** finds pages by words. **< Previous** and **Next >** go through the pages in order. **< Back to map** closes the help.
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
- **From: all** splits the strip by where the pictures come from: the game itself, or one of the loaded mods, each with its number. A small name in the corner of a picture says which mod added it, and the hover text also says which mod changed a picture of the game. A map that uses a piece of a mod needs that mod. The button is there when more than one place has pictures.
- Click **2 rows** to show two rows of sprites (the button then says **1 row**). The choice is remembered.

**Wall blockers**. In the original maps each wall object stands on one hex. When a wall sprite is wider than one hex, the other hexes under it are blocked with invisible **Blocking Hex** scenery objects. With **Wall blockers** on (the default), the editor does this for you: when you place a wall, it adds a Blocking Hex on each other hex under the bottom of the sprite that is not blocked yet. Orange hex outlines show these hexes before you click.

- The blocker prototype is the game's **Blocking Hex** that also stops shots (Fallout 2: **Blocking Hex (NoLight)**). In Fallout 1 it is **Secret Blocking Hex**.
- Doorways, door frames, archways, entrances, gates and pipes get no blockers, so you can still walk through or under them.
- Narrow wall pieces (most walls) cover only their own hex, so they add no blockers.
- Blockers are normal map objects. Delete them with **Delete object**, or press **Undo**: one Undo removes the object and its blockers.
- Turn **Wall blockers** off to place, move and delete objects the way they are, with no change to blockers.

**Blockers of scenery and containers.** The game blocks only the one hex that a table, a bed or a car stands on. It never blocks a container (locker, desk, bookcase, fridge). The original maps lay invisible blockers under the rest, and with **Wall blockers** on the editor does the same.

- The kind used is **Secret Blocking Hex**. Nobody can walk on it, but light, sight and shots pass. Walls keep the kind described above.
- Where they go comes from the 155 original maps: a table of 298 pictures of scenery and containers. Other pictures are judged by their shape. That is right less often, so look at the orange hexes before you click.
- Trees, street lights, columns, signs, arches, force fields and the like get none.
- Blockers never go on the player start, doors, stairs, ladders, elevators, exit grids, critters, items or the hex of a script. They never take the last free hex on one side of those.
- **Delete** removes the blockers that only this object needs. **Tile** and **Rotation** in the **Objects** tab move them along, as one Undo step. The line under the map says how many.
- For a picture judged by its shape, and for a wall, only the blockers placed together with the object go. Others may close a gap, so they stay, and the line under the map says so.
- A click with **Select** or **Delete object** finds the object, not the invisible blocker on the same hex.

### Buildings

The Play mode editor draws houses in 16 styles. Each style is a set of the game's own wall, corner, door and window sprites that belong together. The first time you open **Buildings** in the sprite strip, the editor reads the game's maps for a few seconds to learn which doors, windows, floors and roofs each style has there. Each strip entry shows a small picture of a house with its roof. The styles are: Brick house, Worn brick house, Plaster house, Dark panel house, Dark metal house, Shack, Patched shack, Adobe house, Warehouse, Vault and Navarro, Old vault (Gecko, Vault 15), Military base, Enclave, Rusty ship, Ribbed steel and Stone temple.

1. Click **Buildings** in the sprite strip and click a house. The editor switches to **Draw building**.
2. **Draw building**: press the mouse on one corner, drag to the opposite corner and release. A yellow outline shows the walls while you drag. The house gets that size, with the corners, walls, floor and roof of the style and invisible blocking hexes where wide walls need them. It starts without doors and windows.
3. **Draw wall**: drag to draw one straight wall at a time, in the chosen style. When your walls close a box, the box is redrawn as a whole house with corners, floor and roof. Inside a house the wall parts two rooms: it gets the indoor look of the style, joins the walls it meets, and reaches for a wall up to two hexes away. A wall that would end on a door or window is refused.
4. **Add door**: click a straight part of a wall. The editor copies a whole door with its doorframe from a building of the same style in the game's maps, and picks the kind that fits the wall pieces beside it. A door from another style is never used: when the game has no door of this style for that side, the status line says so.
5. **Add window**: click a straight part of a wall. The editor copies a whole window from a building of the same style in the game's maps. This includes windows made of wall pieces, such as the adobe arches and portholes. The status line says when a style has no windows on that wall. A window never brings a door with it and never covers a door that is already there; too close to a door, the editor says so.

**Merge overlapping buildings** (on the **Draw building** panel): a box drawn over part of another building joins it. The walls between them go, the outline gets the right corners, and floor and roof run on. Doors and windows that stay whole are kept. A box wholly inside a building becomes a room of it, with indoor walls. A box drawn against the wall of another building shares that wall, and the doors in it stay. Turn it off to draw buildings over each other as before, or to draw a whole house in a yard closed by house walls. It works with every style, also between two styles. A tent keeps its one size and is opened where it meets the other building.

**Basements and upper floors.** Pick **Basement** (**Add basement**) or **Upper floor** (**Add upper floor**), hold the mouse over a house to see the yellow outline, and click free floor in one of its rooms. The house gets a room of the same size on another elevation, with stairs in large rooms and a ladder in small ones, both ways. The editor then shows the new floor. One Undo takes it away. Basements of several houses share a level. A map has three levels, so when both others are in use for something else, there is no room for another floor.

**Tents.** The last pictures in **Buildings** are tents: **Hide tent 1** and **2** (Arroyo and other tribes) and **Rag tent 1** and **2** (the Vault 15 town, the camps). The number tells on which side the door is. Click a tent, then click the map: the click is its corner. Tents are always 8 x 10 hexes in the game, so they are copied whole and never stretched. The copy holds what most tents of that kind share in the game's maps: walls, poles, blocking hexes and roof. Furniture and ground are yours. **Draw wall**, **Add door** and **Add window** do not work on tents.

Rules the editor follows:

- The size of a house grows in steps of two hexes, so the drawn box may be a little bigger than your drag.
- What the game has no picture for is not drawn, and the status line says so. The rusty ship, ribbed steel and stone temple have no windows; the temple has doors only on the left and right, and needs 8 plain hexes for one; shacks and the old vault have no windows on the left and right; adobe has outer doors only on the front and left; the worn brick house has no back door.
- Old vault, Enclave, rusty ship, ribbed steel and stone temple have no roof, as in the game.
- Doors and windows are never cut in half, and the wall beside them must be plain.
- One **Undo** removes one drawing step (a house, a wall, a door or a window).
- Roofs are drawn over walls and objects, as in the game. Turn off **Show roofs** in the **Map** tab to see and edit the inside of buildings.

### Tilesets

**Tilesets...** in the **Create** menu opens a screen for your own choice of sprites. There are four kinds: **Building**, **Floor**, **Road** and **Cave**.

- Click a slot, then a sprite in the list. The picture follows every change. **Not ready yet** lists what is missing.
- **Copy this style** and **Copy this street** fill the slots from the game, to change from there.
- A cave tileset swaps sprites of one of the game's caves, or learns the cave on the open map (**Use the cave on the open map**).
- **Save tileset** puts it in the drawing tools, with a star before its name. **Draw with it** also picks it. Tilesets are kept for all your maps.
- **Save a copy...** and **Load a file...** share tilesets as `.tileset` files.
- **New pictures...** adds PNG or FRM walls and tiles to the game folder: the art goes to `data\art`, the prototypes to `data\proto`, and the new names go at the end of the game's lists. The old lists are kept as `.bak`, `.bak.2` and so on (up to 5 copies). It asks before it writes. Players of your map need the same files. Doors must be FRM.

### Characters

**Characters...** (in the **Create** menu, the **Objects** tab, and the sprite strip under **Critters**) opens a screen that adds your own critters to Fallout 2. **Your characters** on the left lists the ones you saved: click one to change it. **Make a new one** starts another.

- **From sprite sheets...** starts with a PNG of the standing pose. The editor finds the rows, frames, background, size and foot point in the picture by itself; **Find rows and frames** looks again, and **Mark a part** takes only the piece of the picture you drag a box over. A background you picked yourself is kept. **From FRM files...** starts with a set of ready files (`<name>AA.FRM`, `AB` and so on, also `.FR0` to `.FR5`), which are copied unchanged, weapon moves included.
- **Sheet settings:** which row is which direction (6, 3, 1, 4 or 8 rows, 6 or 8 columns, or each row by hand and **mirrored**), frames, cell size, margins, gaps, scale, background colour, frames a second and the foot point (drag the cross). **Fit cells to the picture** works out the cell size.
- **Moves:** each one is **yours**, **made** (the editor makes what the game needs from the standing pose), **borrowed** (from a critter you choose) or **MISSING**. The game needs: stand, walk, dodge, get hit, punch, fall back, get up from the back, their dead bodies, and using and picking up things. A run, a kick, a fall forward, bloody deaths and weapon moves are up to you.
- **Preview:** plays the move beside a critter of the game. **Walk on hexes** moves it as the game does; change **Step length** until the feet stop sliding.
- **Who it is:** name, description, the critter it **fights and behaves like** (its prototype is copied, without its script unless you tick **Keep its script too**), and the file name: exactly 6 letters or digits. **Man** (`nm`) and **Woman** (`nf`) use the shared fighting sounds of the game; **Creature** (`ma`) gets copies of the sounds of the critter it copies. **Sounds** chooses another critter, or none; the copies go to `data\sound\sfx` and into `sndlist.lst`. The picture for aimed shots (`na`) is drawn from the standing pose, unless you give one of 170 x 225 pixels. Its line in `critters.lst` names itself for the ten moves the game takes from another critter, and those you did not give are copied.
- Without weapon pictures a character fights with bare hands: the game refuses to put a weapon in its hand.
- **Limits:** a frame is at most 250 x 250 pixels, a move at most 30 frames and 3 MB, a sheet at most 4096 x 4096 pixels.
- **Add to the game...** asks first. It writes the pictures to `data\art\critters`, a read-only prototype to `data\proto\critters` (the game deletes others when it starts), the name to `pro_crit.msg`, and one line at the end of both `critters.lst` files. Old copies are kept as `.bak`, `.bak.2` and so on (up to 5 copies). Close the game first. If it stops half way, try again: it goes on with what is there. Then the character is picked, ready to place.
- **Update in the game...** writes later changes over the same character. Its numbers stay, so maps that use it stay right. A prototype you changed is kept, unless you choose another critter to copy.
- **Check moves...** compares the character with how the game's own critters are made: the moves the game needs, six facings with equal frames, no colours above 228, no figure that touches the edge of its cell, a start like the standing pose, get-ups and bleeding that fit the fall, and dead pictures. Click a move to see all six facings; step through the frames with **Frame -** and **Frame +**. **!** is wrong, **?** is worth a look, **-** is not there.
- A character cannot be taken out of the game here. The critter lists in `data` hide those of a mod you add later.
- **Save character** keeps it, with its pictures, in `Characters` in the editor's data folder. **Save a copy...** makes a `.character` file for other people. Borrowed pictures are art of the game: think of that before you share files made with them.

#### From a 3D model

**From a 3D model...** makes all moves of a new person from a `.glb`, `.fbx` or `.obj` file: 103 moves with every weapon ticked, each from six sides. **From the example body** starts with a plain body that comes with the editor. Nine people stand under **3D models to practise with**, and **Save these models as files...** writes them as `.glb` files into a folder you choose.

- **How it stands** — **Turn it**, **It lies down** and **It stands on its head** until the model looks at you in the left picture. A model with a known skeleton is put right by itself, and the editor says so when the model does not stand.
- **Its joints** — the skeleton of the model is used when the editor knows its bones (Mixamo, Unreal, Blender and VRM names among others). Otherwise the joints are found from the outline. Drag a dot to correct it; **Move left and right together** moves its twin too. **Attach the body anew** leaves the skeleton of the model aside.
- **Its build** — **As the model is**, **Strong**, **Heavy**, **Thin**, or **Change each part...** with sliders for the head, shoulders, chest, waist, belly, arms, legs and the whole width. The height stays, and the moves fit the new body.
- **How it looks** — **Match the game's colours** measures the people of the game and sets the model to the same light and colours. By hand: **Height, pixels**, **Brightness, %**, **Contrast, %**, **Colour, %**, **Lighter, darker** and **Shadow on the ground**.
- **How it moves** — **Like a man** or **Like a woman** (the moves of FOnline 3D, close to those of the game), or **Other**.
- **Weapons it can use** — a whole set of moves for each ticked weapon. The game does not let a critter take out a weapon it has no pictures for.
- Drag beside the dots to turn the body; **Back to the front** turns it back. **All six sides** shows the move from every side beside a person of the game.
- **Make the moves** draws everything in the background; **Stop** leaves the character as it was. Moves you added as PNG or FRM stay.
- **Change the 3D model...** on the character screen opens it again. The model and all settings are kept in the character file.
- Limits: people and bodies like theirs only; files up to 64 MB and 400,000 triangles; no bloody deaths (the game falls back to a plain fall). The moves of the man and the woman are those of FOnline 3D, used with permission, taken from the critter kit of M.U.C.K. by HogLord, and so are the weapons (from FOnline 3D, Classic Fallout Weapons Remastered and HogLord); the others are those of Mesh2Motion (CC0).

#### Talking heads

**Talking heads...** in the **Create** menu makes a new head for the dialogue window (Fallout 2 only): 16 files with 117 pictures, in the size, colours and timing of the game's own heads. **Make one...** beside **Choose head...** opens the same screen.

- **From a 3D model...** — a `.glb`, `.fbx` or `.obj` with a head alone or a whole person, up to 64 MB. **From a ready person...** offers nine realistic people (Microsoft Rocketbox, MIT). **From the example person** starts with a face that comes with the editor.
- **The face** — the editor finds the eyes, the nose, the mouth and the chin. When the model has eyeballs, it reads the corners and the lids of the eyes from it. Drag a dot to correct it; **Both sides together** moves its twin too. **Show it where the face is** asks for three clicks instead: both eyes and the chin. **Turn it** and **Tip it over** help while you click. **Find the face again** forgets what you changed.
- **Use the model's own face moves** — for models that bring them (ARKit, VRM, Oculus, Reallusion, MetaHuman and MakeHuman names among others). Otherwise the editor lays a free face over the model and borrows its moves, cuts the lips open and puts teeth and a tongue behind them.
- **Add shoulders when there are none**, with a **Shirt** in six colours.
- **How it looks** — **Head size**, its place, **Brightness, %**, **Contrast, %**, **Colour, %**, **Lamp aside** and **Dark side, %**. **Look like the heads of the game** sets the values measured on the game's own heads.
- **How it acts** — **Personality** (Plain, Commanding, Friendly, Nervous, Tired, Rough, Sly, Cold) sets the usual face, the three moods and what the head does while it waits. **Change this personality...** shows its numbers for **Usual**, **When good** and **When bad**: brows, eyes, smile, lips, nose, chin, turn and tilt, two gestures **While it waits**, and **Moves with the words**. **Save as my own** keeps yours in `Personalities` in the editor's data folder. **Moods, %**, **Mouth, %** and **Head moves, %** make it all stronger or weaker.
- **What it says** — **Add a recording (.wav)...** takes one spoken line, and **Choose its line...** says which line of which dialogue it is. The editor turns each into the `.acm` sound and the `.lip` file of the game, without other programs. The lips follow the words, which works for English. For another language empty **Words that are said** after you chose the line: then they follow the sound alone.
- **Preview** — the window of the dialogue with all moods, changes and mouths, beside a head of the game (**Compare**, **Next**), before any **Background** of the game.
- **Add to the game...** writes the pictures to `art\heads`, one line at the end of `heads.lst`, the sounds to `sound\speech\<file name>`, and the names of the sounds into the dialogue. Backups are kept. **Update in the game...** keeps the number of the head.
- **Save talking head** keeps it, with its model and recordings, in `TalkingHeads` in the editor's data folder. **Save a copy...** makes a `.talkinghead` file for other people.
- Limits: faces with two eyes, a nose and a mouth. Very simple faces work best with **Show it where the face is**. The example person and the moves of the face come from MakeHuman (CC0); the names of face moves follow VOCK (MIT).

### Fill the ground

**Ground** in the tool column (**Fill the ground**) lays the floor of the whole active elevation. After **New** the panel is open already; nothing is filled until you click **Fill**.

- **Ground template**: what to lay.
  - **Desert with rough patches**: desert sand that follows the game's 10 x 10 picture, with patches of rough ground. Each patch is copied whole from an original map and moves only by steps of 10 squares, so all its edges and corners fit. **Ground seed** and **New seed** put the patches in other places; the same seed gives the same ground. **Rough patches, %** (0 to 35) sets how much. If the map has a desert already, the new sand goes on with it, also when that desert is moved.
  - **Rough ground**, **Grass**, **Farm field**, **Asphalt**, **Sidewalk**, **Cave floor**, **Dark rock**, **Vault floor**, **Metal plates**, **Brown tiles**, **Black tiles**: one floor that repeats as in the game. They are also in the **Pattern** list of Paint floor, Fill and Fill selection. A floor whose tiles are missing in your game folder is not listed.
  - **Copy the ground of a game map...**: the floor of one elevation of any map, each square in its own place.
  - Your own templates, with a star before their name.
- **Only where there is no floor**: on, your floor stays. Off, all floor is replaced; the editor asks first. No rough patch touches a floor that was there. Desert and rough ground get the game's broken edges where they meet a road or sidewalk that was there; that floor itself does not change.
- **Fill**: the map itself is the preview. Right after a fill, a new seed, amount or template takes the place of that fill. All of it is one **Undo** step. Any other edit ends that.
- **Save this ground as a template**: keeps the floor of the active elevation under the **Template name**, for any map. Tiles are kept by name. The files (`.ground`) are in the `Grounds` folder of the editor's data folder. **Rename template** and **Delete template** show when one of yours is picked.

Roofs, walls, objects and critters are never changed. All 10,000 squares get a floor; the game's own maps leave some empty at the outer corners. The patches are learned from the maps in the game's archives (`.dat`), the first time you fill with desert or rough ground. Maps in `data\maps` are not used, because they can be your own.

### Select area

**Select area** in the **Tool** tab moves and copies a part of a map, for example a house. Every action is one **Undo** step, and Undo brings the selection back too.

**Stamps** (same panel) save the selection as a stamp: a small `.map` file with its floor, roof, objects, the items in them and their scripts. Type a **Stamp name**, click **Save as stamp**, then click **Place** beside a stamp to put it down on any map, also after a new start. **Esc** or a right click stops a stamp that follows the mouse. The **×** beside a stamp removes it from the list. A stamp cannot go on a map of the other game format, or where the open game folder lacks its objects.

**Stamp files...** (under **Stamps** and in the **Create** menu) shows the ready-made stamps of the editors M.U.C.K. and Gecko as pictures. Click **Choose stamps folder...** once and pick the folder of M.U.C.K., or its folder `stamps`. Choose a game and a kind on the left, click a picture, and click the map to put it down. A stamp holds the numbers of its pieces and no pictures, so the editor compares each set with the maps it was cut from: for sets of another game it asks where that game is, and brings the pieces your game lacks into it, with new numbers at the end of the lists. **Add its tiles** takes the floor and roof tiles too; **Use the closest tiles of my game** saves room, because a game can use only 4,096 tiles. Containers are empty, there are no people, and stairs have to be linked. The files are only read.

**Pieces from other games...** (in the **Create** menu) copies walls, scenery, containers, and floor and roof tiles of another game into the open one. Click **Choose other game...**, click pictures, then **Add to my game...**. Pictures are compared by their content, so nothing is added twice. Scripts stay behind; critters, weapons and other items cannot come along.

**New scenery...** (in the **Create** menu) makes scenery from a PNG or JPG (**Open picture...**) or from the object chosen in the strip (**Copy chosen object**), with **Size, %**, **Mirror**, **Take away the background**, and the values **Blocks the way**, **Shots pass over it** and **Lies flat on the ground**. **Add to the game and place...** writes the picture and a prototype at the end of the lists.

**Spray** (key **I**) scatters a mix of scenery under the brush. Eight mixes are ready, with the weights measured in the maps of the game; **My own mix** takes any scenery without doors, stairs and ladders.

**Draw in front** and **Draw behind** (right click an object with **Select**) change the order of objects on one hex, which is their order in the map file. Objects that lie flat are always behind the others.

**Main menu art...** (in the **Create** menu) puts your own picture behind the main menu of the game or mod. Click **Choose picture...** and pick a PNG or JPG; 1280 x 960 or more looks best. **Zoom %**, **Left to right** and **Top to bottom** choose the part that shows. **Normal** shows the menu of the game itself (640 x 480, with the metal plates painted in), **Hi-Res Patch** the larger picture of the patch. **Put it in the game...** writes `art\intrface\mainmenu.frm` and `hr_mainmenu.frm` into the folder of your game or mod and keeps an old picture there as `.bak`. **Take it out again...** brings the old menu back; it only touches pictures that the editor wrote. If a mod above your folder has its own menu, the editor tells you.

- **Select**: drag a box. It covers whole floor squares. **Shift + drag** adds, **Ctrl + drag** takes away. Yellow marks the edge, blue what is in it. A click beside it, **Esc** or **Deselect** lets go.
- **Objects**, **Floor**, **Roof** choose what goes along. Blockers always go with their objects, also when they lie just outside the box. A blocker that only an object outside needs stays there. Script areas, which the map does not show, go along with **Objects**.
- **Move**: drag inside the box, or use the arrow keys (key presses less than a second apart are one step). A selection with walls, floor or roof moves by whole squares (2 x 2 hexes). Else it moves by one hex. It stops at the edge of the map.
- **Copy** (Ctrl+C), **Paste** (Ctrl+V), **Duplicate** (Ctrl+D): a see-through copy follows the mouse; click to put it down. Paste works on another elevation and in another map of the same game folder, until you close the editor. It is refused between Fallout 1 and Fallout 2 maps, because their numbers differ.
- A copy gets new object ids and its own script records. Inventories, exit grids and doors keep their data. The player start is never copied; **Move the player start too** lets it move along.
- **Turn** (R): critters, scenery and items turn by 60 degrees around the middle. Much scenery has one picture for all directions: then only its place changes. Walls, floors, roofs, exit grids and scroll blockers have fixed pictures, so a selection with them does not turn.
- **Delete** (Delete key) removes the selection with its scripts.
- **The hole**: it gets the ground around it when at least 90% of that is one tile, or desert sand (lined up). Else it stays empty. **Leave floor behind** keeps the old floor there.
- **Plain ground** at the edge of a building stays, so no seams show at the new place. **Take the ground around it too** takes every square.
- **Other objects** under the selection are marked red. They are never deleted. The floor it covers comes back when you move it on, as long as you change nothing else on the map in between.
- Exits, ladders and stairs of this map that lead to the old place are counted in the status line, not changed.

### Map tools

The tool column has these tools besides painting and placing. Each drag is one **Undo** step.

- **Fill**: click a square. The area of the same tile around it (squares that touch side by side) gets the brush tile. Choose **Floor** or **Roof** under the tool list.
- **Fill selection**: drag a rectangle of squares. It all gets the brush tile, on the floor or the roof.
- **Erase**: drag over squares to clear their floor or roof. **Brush size** sets how many squares wide the brush is.
- **Road brush**: drag to paint in any direction. The first time, click **Learn road edges from the game maps**. Pick what to paint: **Asphalt road**, **Sidewalk**, **Dark earth** or **Rough ground**. The editor knows what lies at the four corners of each road, sidewalk and desert tile. Every square gets a tile whose corners fit those around it, so the edges are the broken edges of the game, also on diagonals and bends. Between asphalt and sidewalk you get a curb. **Rough ground** over a road takes it away. The edges are for desert and rough ground: other floors beside the stroke, such as grass or a house floor, stay as they are, and the edge there is hard. A game folder without the tiles for a kind does not list it (Fallout 1 has no dark earth).
- **Wall blocker**: **Add** and **Remove** choose what a click or drag over hexes does. A drag does every hex between the two ends, however fast the mouse moves. Hexes of walls show in a paler orange: a wall always blocks its own hex. **Add** puts an invisible **Secret Blocking Hex** there, for example to close a gap that a critter could walk through. Light, sight and shots pass it. (Before version 0.6 this tool used the kind that also stops light.) **Remove** takes away every blocker on the hex. The tool shows all blockers in orange.
  - **Block all scenery here** adds the missing blockers under all wide scenery and containers of the open elevation. It counts first and asks. It leaves an object open when its blockers would cut a room, a door, stairs, an exit grid, a critter or an item off from the rest, and says how many. It works on every elevation, also one without the player start. It does not know scripts, locked doors or critters that are wider than one hex. One Undo takes it all back.
- **Exit grids**: drag along a row or a column of hexes to place exit grids. Set where they lead before you drag: click **Pick on the map...**, or type **Map** (-2 is the world map), **Hex**, **Elevation** and **Rotation**. Change one exit grid later in the **Objects** tab.
- **Draw street**: drag along a row or a column of squares. The editor draws a street centred on your drag: road with a sidewalk of 2 squares on both sides, as in New Reno. The first time, click **Learn streets from the game maps**. Pick the kind of street in the list: 3, 5 or 7 squares wide, with or without a yellow line, new or worn by sand. Streets of any kind join where they cross or meet, also with streets of the game's maps: the curbs turn round the corner and the yellow line stops. For a bend, start the second street on the end of the first. An end in the desert gets a broken edge; on grass and other floors the edge is hard. A street covers the floor under it, also in a house; walls and objects stay. Your own roads from **Tilesets...** are laid tile by tile, without these edges, and join only with their own kind. A yellow outline shows the street while you drag.
- **Print ruin**: places a piece of a ruined building copied from the city encounter maps (CITY1 to CITY8): its broken walls, blockers, weeds and junk, and the sidewalks and rubble floor around it. The floor gets broken edges where it meets desert or rough ground, and joins your streets. It covers the floor under it, also road; on grass and other floors it ends in a straight line. Pieces with a wall that the edge of their map cut off, and doubles, are not in the list. No wall or object is put on a hex that has a wall, and near the edge of the map the ruin moves inside. The first time, click **Learn ruins from the city maps**. Click a picture in the list, then click the map: the ruin is centred on that hex. A yellow outline under the mouse shows where its walls go. Turn on **Random piece after each click** to get a different ruin each time.
- **Cave planner...** (**Create** menu): a full-screen top view of the map in grid cells of 5 x 5 floor squares (20 x 20 cells). The **Floor** brush fills whole cells (**Size** 1 to 4 cells, with a light preview square); right click erases. The **Entrance list** shows the 17 cave mouths found in the original caves (Broken Hills mine, Umbra cave, Vault 13 entrance, the cave encounters, Redding, Ghost Farm and more), each with a picture and the way the cave goes from it, and a **Ladder down**, a **Ladder up** and **Stairs**, which fit in any room; a cave mouth always goes to the outer edge of the cave, on the side it opens to, and moves further out when you paint floor behind it. The map ends there in a straight black edge, as in the game's own caves. Pick one, and a green preview follows the mouse on the grid; click to place it, and paint a tunnel from its opening. Right click on an entrance removes it. A cave needs floor and at least one entrance. Pick the **Cave style** (the original cave to copy; caves on every elevation of the game maps are read) and a **Seed**, then click **Generate cave** and confirm. The whole active elevation becomes rock and the painted floor opens. **Cave walls** has two ways. **Cliff line**: the editor learned from the original caves which wall piece follows which, and draws one closed line of pieces round the floor, with round corners, uneven sides and boulders. A style with too few cliffs of its own (V13ENT) uses the line of a cave with the same sprites. Entrances keep their exit grids, and their cliffs are drawn with the rest. Eleven of the 17 cave mouths lead out over desert sand: these keep the passage of the original too, so they need more room on the grid. Their sand runs from the way out to a straight edge made of the game's own edge tiles, and the cave floor starts behind it. The rock round such a passage stays rock: floor you painted there goes when you place the entrance. All exit grids lead to the world map until you change them. A ladder or stairs lead nowhere until you select them on the map and fill in **Leads to hex**, **Leads to level**, **Arrives facing** and **Destination map** in the Objects tab. **Cave modules**: every block of 10 x 10 squares gets the shape, the floor and the things of a **cave module**, a piece cut from an original cave that opens towards the painted blocks around it. One cliff line goes round the whole, as in the other way. With **Cliff line** every painted cell can be reached; with **Cave modules** the edge of a room follows its pieces. In both ways walkable hexes that lead into the rock are blocked, and the player starts near an entrance. Critters and items stay; walls, rocks, blockers and exit grids on the elevation are replaced; **Undo** takes it back. **Clear plan** erases the plan and its entrances, not the map. **Undo plan** and **Redo plan** (or **Ctrl+Z** and **Ctrl+Y**) take back and redo brush strokes, placed or removed entrances and Clear plan. The panel warns about floor that cannot reach an entrance.
- **Cave** (Draw cave): the free cave brush. Pick the cave style and the **Brush size** (at least 5 squares wide) and drag. The editor makes the same cliff line as the cave planner round all strokes that belong together, and changes only the squares within 4 of the floor. **Start a new cave** begins another one. It makes no entrance and does not move the player start.
- **Cave modules...** (button in the cave planner): every module of the cave style with a picture, by kind (**All**, **Rooms**, **Tunnels**, **Dead ends**, **Junctions**, **Mine**, **Hidden**). **Edit module** (or a double click) opens it as a small map in the normal editor, with a yellow frame around its 10 x 10 squares; **Edit a copy** and **New module** make new ones. A line at the top says what the module is right now, or why it cannot be used: the floor must be one piece, reach the frame on at least one side, and have one opening at least 3 squares wide per side. **Save module** keeps it and **Back to modules** gives your own map back, with its undo steps. **Do not use** hides a module, **Restore original** or **Delete module** removes your version. Walls, scenery and floor are copied with a module; people, items and exit grids are not. Modules are kept per game folder in `CaveModules` in the editor's data folder; game files never change.

**Connect ladders, stairs and exits:** select one and click **Pick on the map...** in the **Objects** tab (also in the settings of the **Exit grids** tool). A full-screen view opens:

- **Map**: **This map**, any map of the game by name (with **Search**), or **World map** (exit grids only). A map without a number in `data\maps.txt` cannot be a target, and neither can map 0; the view says why. A Fallout 1 ladder always stays on its own map.
- **Elevation**, a click on the arrival hex, and six arrows (or **R**) for the direction. A blue marker with an arrow shows the arrival. The view warns when the hex is blocked or lies under an exit grid. **Hide roofs** and **Show blocked hexes** help you see.
- **All ... exit grids that touch** (on at first) gives the whole group the same target.
- **Make the way back** (on at first, same map only) puts a matching ladder, stairs or a line of up to five exit grids near the arrival, leading back beside the start. A matching ladder or stairs that lead nowhere yet are used first. Nothing is added when a way back is there, or when there is no room.
- **Done** writes everything as one **Undo** step. **< Back** changes nothing.
- Another map is never changed from here. Save, then click **Open that map there** and set the way back in that map.

**Follow a connection:** double click an exit grid, a ladder or stairs to go to its destination hex and elevation. Another map opens after a question about unsaved changes. A connection to the world map, or to nowhere, only says so in the status line.

The marks in the **Show** menu on the map (also in the **Map** tab of the Play mode editor, as **Show walls**, **Show hex grid** and so on) show things the game does not draw (the status line says how many there are on the elevation): **Hex grid** (the hexes critters walk on, with their own **Hex grid opacity** slider in the **Map** tab), **Scroll blockers** (red), **Wall blockers** (orange), **Exit grids** (green) and **Lights** (a yellow glow as wide as each light's radius).

**Idle** (**Show** menu, and **Show idle animation** in the **Map** tab): critters on the map play their standing animation. Each one starts again 2 to 5 seconds after its last start, and a critter you just placed moves at once. Walls, roofs, the grid and the yellow outline stay in front. Dead critters, critters fully hidden by a roof or a wall, and art with one picture stand still. Everything stands still while you move the map, zoom or draw, and under 30% zoom. The switch is on at first and the editor remembers it. It never changes the map, **Undo** or the saved file. The game moves one critter at a time, so there a critter waits longer. Scenery and the pictures in lists do not move.

The editor code is in `Assets/OFFalloutEditor/Runtime/` (assembly `OFFalloutEditor.Runtime`); it runs only in Play mode and does not use `UnityEditor`. The batch self test and the GUI test are in `Assets/OFFalloutEditor/Editor/` (assembly `OFFalloutEditor.Editor`), which references the runtime assembly.
