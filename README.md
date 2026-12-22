x2
new x2
fix x2
# S.H.E.L.T.E.R.

**Version 0.6**

## What's new in 0.6

**New**
- **Items and scenery...**: change every value of any item or piece of scenery: name, description, pictures, price, damage, armor, light, script and more, with plain names and a tooltip for each. **Restore the original** brings back the values of the game or the mod. (6.0)
- **Duplicate...** makes a new item or piece of scenery from one that exists, with its own name and description. Put it on the map or in the selected container with one click. (6.0)
- **Update the objects on this map** gives placed objects the new picture, light and flags of their changed item or scenery. (6.0)
- **New character...** (work in progress): add your own critter from sprite sheets (PNG) or from a set of FRM files. One sheet with the standing pose is enough: the editor makes the other moves the game needs, or borrows them from a critter you choose. (6.0)
- See a new character walk on hexes beside a critter of the game, update it later without breaking maps that use it, and save it as a `.character` file for other people. (6.0)
- **Scenery blocks the player** (work in progress): tables, beds, cars, containers and other wide scenery get invisible blockers when you place them, as walls do. Orange hexes show what will be blocked before you click, and the blockers move, turn and go with the object. (6.0)
- **Block all scenery here** (work in progress) adds the missing blockers on a whole elevation and never cuts off a part of the map. The **Wall blocker** tool adds and removes single ones. (6.0)
- **Critters move while they stand**: each one plays its idle animation every few seconds, and at once when you place it. **Idle** on the map bar turns it off. The map file never changes. (6.0)
- **Fill the ground** (work in progress): lay the floor of a whole map at once, from a template: desert with rough patches, grass, farm field, vault floor and more. **New seed** gives another desert, and all tries are one Undo step. After **New**, the editor offers it first. (6.0)
- Copy the ground of any game map, or save the ground of your own map as a template and use it in other maps. (6.0)
- Ready-made floors in the **Pattern** list of **Paint floor**, **Fill** and **Fill selection**. (6.0)
- **From game...** opens the dialogues of the game itself in the dialogue designer: pick a character, change the talk, export it. What the editor has no words for stays exactly as the game has it. A critter on the map has the button **Open its dialogue**. (6.0)
- **Add to the game...** in the dialogue designer sets up a new dialogue in one click: it adds the script to the game's list and gives it to the NPC you selected. This is needed once for each new dialogue; after that, **Export to game** is enough. The designer now says which of the two you need. (6.0)
- **Everything the game's own dialogues do** has a name in the designer: over 60 new conditions and results, such as caps, party members, time of day, health, clothes and weapons, places on the world map, flags, money, healing, fighting and messages. (6.0)
- Conditions can be joined with **or**, and each result can happen **Only when...** its own conditions pass. (6.0)
- **Add another wording**: a reply can have several wordings, and the game picks one by chance. (6.0)
- The dialogue graph zooms with the mouse wheel, **Fit** shows all of it, and **Test from here** starts the test at any box. (6.0)
- **Tilesets** (work in progress): make your own building styles, floor and roof patterns, roads and caves from any sprites of the game, with a live picture of the result. They are files you can share. (6.0)
- **New pictures** (work in progress): add your own PNG or FRM walls and tiles to the game folder, and use them in tilesets. The game's lists keep a `.bak`. (6.0)
- **Merge overlapping buildings** (work in progress): draw a box over part of another building and the two become one, with one floor and roof. (6.0)
- **Building styles rebuilt**: 16 styles, each with only its own walls, corners, doors, windows, floor and roof. New ones include Vault and Navarro, Old vault, Military base, Enclave, Rusty ship, Ribbed steel, Stone temple and Warehouse. (6.0)
- **Talking heads**: give any critter that talks one of the game's talking heads, with pictures to choose from and a background; or choose the head of a dialogue in the dialogue designer. (6.0)
- **Go back** in dialogues: a reply can return to what the NPC said before. (6.0)
- **An NPC can stop talking to the player for good**: tick **The NPC never talks to the player again** on a reply, or have it happen when attacked, when the player is caught stealing, or when conditions pass. It then floats a line of your choice. (6.0)
- Dialogue boxes are deleted with the **x** on their title or the **Delete** key. (6.0)
- Player replies change order by dragging them in the graph, or with **Up** and **Down** in the list. (6.0)
- **Undo** and **Redo** in the dialogue designer. (6.0)
- **Replies have the colours of the Empathy perk**: blue makes the NPC happier, green changes nothing, red makes the NPC angrier. In the graph, the reply list and **Test / Simulate**. (6.0)
- **Run script** in dialogues: a reply, or what the NPC says, can run your own script lines, typed in or loaded from a file. The editor finds the common mistakes before the export. (6.0)

**Fixed**
- New houses are plain walls: no style brings a door, window or lamp of its own any more. You add doors and windows by hand. (6.0)
- Doors and windows side by side no longer cut each other in half, and a door no longer brings part of a window along. (6.0)
- Signs, graffiti, shelves and other things that hang on a wall are drawn in the game's own order, so walls no longer cover them. (6.0)
- Doors and windows no longer leave a hole in the wall beside them. (6.0)
- **New pictures**: a new door can be added to the original game; it was always refused. (6.0)
- Items and scenery of some mods were not recognised on maps, because their files carry the wrong number. (6.0)
- Spaces at the end of a text line in `.MSG` files are kept. (6.0)
- Exporting a dialogue raises the `local_vars` number in `scripts.lst` by itself; before, it only warned. (6.0)
- An export that does not compile leaves the dialogue in the game as it was; before, the new text went in without its script. (6.0)
- A long file path in a text field no longer pushes the side panel past its edge. (6.0)
- **Select** and **Delete** pick the object, not an invisible blocker on the same hex. (6.0)
- Deleting a wall also removes the blockers that were placed with it. (6.0)
- Typing a new **Tile**, **Flags** or **Art FID** changes the object once, on Enter or when you leave the field, not at every key. (6.0)
- Blockers added by hand no longer stop light and shots. (6.0)
- **Fill** with a pattern covers a whole mixed floor, not only one kind of tile. (6.0)
- Painting desert on a map with only a little moved sand lines up with it. (6.0)
- The map is drawn faster, because things outside the view are skipped. (6.0)
- Saving no longer fails when a virus scanner holds a file for a moment: the editor tries again. (6.0)
- **Open...** in the dialogue designer shows dialogue files again after a map was opened. (6.0)
- Arrows in the dialogue graph no longer run over the top bar. (6.0)
- **Add door** no longer puts a door from another style in a wall; it says when a style has no door for that side. (6.0)
- **Add window** works on the front walls of Navarro and the vaults, and on the side walls of vaults and military bases. (6.0)
- Houses no longer mix pieces or floors of different styles. (6.0)
- Starting a second copy of the editor no longer shows an empty window. (6.0)
- Text boxes for dialogues and quests grow with long texts instead of cutting them off. (6.0)
- Long replies wrap in **Test / Simulate**, and long names no longer push the side panel past its edge. (6.0)

Everything the editor does is in the full list under **Features** below.

## About

**Scripted Hex Editor for Laying out Terrain, Encounters and Rooms**: a map, cave, dialogue, quest and world map editor for the classic **Fallout 1** and **Fallout 2**, built as a Unity 6 plugin. It reads the game's own data, shows maps with the real game art, and saves `.MAP` files that the original engine (and sfall / Fallout 2 CE) loads.

Every button, tool, tab and switch has a **tooltip**: hold the mouse over it to see what it does. Press **F1** at any time to open the **How to use** help window, with an index of every task and the page about the tool you are using.

> **Work in progress:** all drawing features (road brush, buildings, walls, doors, windows, streets, ruins and caves, and tilesets) are still being worked on. They are usable, but can leave odd seams or misplaced pieces: check what they draw. Undo takes any of it back.

> Fan-made tool. It does not include any game files: you need your own copy of Fallout 1 or Fallout 2. Fully compatible with most mods: it loads them the way the game does and saves standard `.MAP` files. Fallout is a trademark of Bethesda Softworks; this project is not affiliated with or endorsed by Bethesda or Interplay.

## Download

Windows: get **SHELTER-0.6-windows.zip** from the [releases page](https://github.com/AlfPacinos/SHELTER-Editor/releases), unzip it anywhere and run `SHELTER.exe`. Unity is not needed. The program is not signed, so Windows may show a warning the first time. To work on the source, see **Start** below.

## Features

A number at the end of a line, such as (5.2), is the update that added or fixed it: 5.2 is version 0.5.2, and 6.0 is version 0.6.

### Runs on its own or in Unity
- Run the Windows program, or open the project in Unity.
- In Unity, press **Play** in any scene and the full editor fills the Game view, with a dark theme made for map work. There is no Unity Editor window or menu: everything happens in Play mode.
- **Start screen**: continue your last map, make a new one, open a file or one of the game's maps, or pick the game folder. It can be turned off. (5.2)
- The program has its own icon. (5.2)

### Game data
- Reads Fallout 1 (DAT1) and Fallout 2 (DAT2) archives directly; nothing needs to be unpacked.
- Loads mods the way the game does: `master_patches`, `critter_patches`, `mods\mods_order.txt` (folders and `.dat` files), `PatchFileXX` in `ddraw.ini`, `patchXXX.dat`, `sfall.dat`, `critter.dat`, `f2_res_patches`, `f2_res_dat` and `master.dat`, in the game's priority order.
- Reads prototypes, item, critter, scenery and wall names, tile names, scripts, dialogue files, quests, map lists and world map data.
- Finds the game folder by itself, and switches to the right install when you open a map that belongs to another install or mod.
- Draws the original FRM art (tiles, walls, scenery, items, critters, interface) with the game's palettes.

### Open and save maps
- Open any map from the game data (with a searchable list) or from disk (`.MAP` and `.SAV` files).
- See a picture of each map before you open it, in the game map list and in the file picker.
- New Fallout 1 (version 19) or Fallout 2 (version 20) maps.
- Save writes clean maps: unique object IDs, padded script blocks, cleared saved-game data.
- **Save As** asks before replacing a file and keeps the old one once as `.bak`; saves go through a temporary file, so a failed save never leaves a broken map.
- Hi-Res Patch edge files (`.edg`) are read, edited and written next to the map.
- Unsaved maps are kept when Play mode stops or scripts reload, and come back the next time.

### Map view
- Zoom, pan and **Fit**; three elevations.
- Hover cursor shaped like the game's hex cursor.
- Hex grid with an opacity slider (10% by default).
- **Hide** switches for walls, roofs, objects and critters.
- **Show** switches for the hex grid, scroll blockers, wall blockers, exit grids and lights.
- Right click switches to **Select** and back to the last tool.
- Double click an exit grid to open the map it leads to, centered on its entrance.
- **UI size** from 100% to 160% for all text, buttons and panels; the map stays sharp. (5.1)
- Bigger text everywhere, on top of **UI size**. (5.2)
- Resizable side panel, and a sprite strip with one or two rows.
- **Critters move while they stand**: each one plays its idle animation every few seconds, and at once when you place it. **Idle** on the map bar turns it off. The map file never changes. (6.0)

### Paint the ground
- Paint floor and roof tiles from a named tile palette.
- **Fill** a whole elevation, **Fill selection** for a dragged box, **Erase** floor or roof.
- **Lined-up desert sand**: painting and filling lay the game's 10 x 10 sand picture tile by tile, so the desert shows no seams. (5.1)
- **Road brush** (work in progress): paths whose edges blend into the ground with the game's own edge tiles.
- **Fill the ground** (work in progress): lay the floor of a whole map at once, from a template: desert with rough patches, grass, farm field, vault floor and more. **New seed** gives another desert, and all tries are one Undo step. After **New**, the editor offers it first. (6.0)
- Copy the ground of any game map, or save the ground of your own map as a template and use it in other maps. (6.0)
- Ready-made floors in the **Pattern** list of **Paint floor**, **Fill** and **Fill selection**. (6.0)

### Build tools
- The Build tab groups its tools by job: **Basics**, **Ground**, **Buildings**, **Streets, ruins and caves** and **Make it playable**. One panel below shows the active tool, what it does and its settings.

### Place things
- Sprite strip under the map with the real sprites of walls, scenery, items, critters, floors, roofs and houses, with a search box.
- See-through placement preview; rotate with **R**.
- Invisible blocking hexes are added under wide walls by themselves (not under doorways and arches).
- Select any object and edit its hex, direction, frame, flags, light, art, type data and script.
- Delete objects together with their scripts.
- **Scenery blocks the player** (work in progress): tables, beds, cars, containers and other wide scenery get invisible blockers when you place them, as walls do. Orange hexes show what will be blocked before you click, and the blockers move, turn and go with the object. (6.0)
- **Block all scenery here** (work in progress) adds the missing blockers on a whole elevation and never cuts off a part of the map. The **Wall blocker** tool adds and removes single ones. (6.0)

### Buildings, streets, ruins and caves (work in progress)
- **Draw building**: drag a box and get a whole house in one of the game's styles (brick, plaster, metal, shack, adobe, warehouse and others), drawn at any size, with matching corners, floor, roof and blocking hexes.
- **Building styles rebuilt**: 16 styles, each with only its own walls, corners, doors, windows, floor and roof. New ones include Vault and Navarro, Old vault, Military base, Enclave, Rusty ship, Ribbed steel, Stone temple and Warehouse. (6.0)
- **Tents** (test): **Draw building** also puts up the game's tents, the hide tents of Arroyo and the rag tents of the Vault 15 town and the camps, each with its door on one of two sides. (5.2)
- **Draw wall**: free walls in the same styles; walls join at corners.
- **Add door** and **Add window**: real doors with their doorframes and whole windows, matching the wall's style. A window never adds a door and never covers one.
- **Draw street**: city streets with curbs and lane marks, like New Reno; crossings join by themselves.
- **Print ruin**: broken buildings from the city encounter maps.
- **Cave planner**: paint rooms and tunnels on a top-view grid (cells of 10 x 10 floor squares), place real cave mouths picked from a list with pictures, pick a cave style (cave encounters, the Vault 13 entrance, the Broken Hills mine, the Umbra cave, the Abbey and more) and click **Generate cave**: the whole elevation becomes rock with your cave cut into it, with cliffs, boulders, blockers, the player start and your entrances. A line of cells becomes a tunnel; 2 x 2 cells or more become an open room. The pieces come from the game's caves, with walls that line up. Every painted cell can be reached and the rock cannot be walked into. No sky.
- **Cave modules**: see every tunnel, bend, junction, dead end and room piece the cave planner builds from, with pictures; edit any of them with all the editor's tools, copy, hide or restore them, or make your own.
- **Tilesets** (work in progress): make your own building styles, floor and roof patterns, roads and caves from any sprites of the game, with a live picture of the result. They are files you can share. (6.0)
- **New pictures** (work in progress): add your own PNG or FRM walls and tiles to the game folder, and use them in tilesets. The game's lists keep a `.bak`. (6.0)
- **Merge overlapping buildings** (work in progress): draw a box over part of another building and the two become one, with one floor and roof. (6.0)
- Each house, wall, door, street or cave stroke is one undo step.

### Objects, containers and critters
- Container and critter inventory editor: add items by name, change counts, remove items, see weight, value and space left.
- **Sort inventory** by kind and name, merging equal stacks.
- Storage containers: add one to the map, **Collect loose items** into it, move stacks or everything into it.
- **Items and scenery...**: change every value of any item or piece of scenery: name, description, pictures, price, damage, armor, light, script and more, with plain names and a tooltip for each. **Restore the original** brings back the values of the game or the mod. (6.0)
- **Duplicate...** makes a new item or piece of scenery from one that exists, with its own name and description. Put it on the map or in the selected container with one click. (6.0)
- **Update the objects on this map** gives placed objects the new picture, light and flags of their changed item or scenery. (6.0)
- **New character...** (work in progress): add your own critter from sprite sheets (PNG) or from a set of FRM files. One sheet with the standing pose is enough: the editor makes the other moves the game needs, or borrows them from a critter you choose. (6.0)
- See a new character walk on hexes beside a critter of the game, update it later without breaking maps that use it, and save it as a `.character` file for other people. (6.0)

### Make a map playable
- Player start hex, direction and elevation.
- Exit grids to other maps or to the world map; scroll blockers and blockers.
- Map script, global and local map variables, darkness, map index.
- Map edges for the Hi-Res Patch, with a reset to the full map.
- **Check** tab: validates the header, name, start point, tiles, objects, prototypes, inventories, scripts, sfall options and edges. Errors block saving, so the game never gets a broken map.
- The **Check** tab also walks the map from the player start, through doors: it warns about a blocked start, exits nobody can reach and art the map format cannot name. (5.1)

### Test in the game
- **Test in Game** writes the map into the game folder and starts Fallout 2 on it (sfall `StartingMap`).
- One click (**Restore game files**) puts everything back. Files you changed after the test are left alone.

### Dialogue designer
- NPC conversations as a node graph: NPC lines and player replies joined by arrows.
- Conditions on replies and lines: skills, SPECIAL stats, level, gender, items (and how many), perks and traits (with ranks), karma, global and local variables, quest stages.
- Results: give or take items, set or add to global and local variables, change karma, give XP, set a quest stage, open barter, start combat.
- Skill rolls and stat rolls, with success and failure branches.
- Intelligence-based replies (dumb and normal versions), with the Smooth Talker perk counted as in the game.
- **Test / Simulate**: talk through the dialogue with a test character whose skills, stats, items, perks and variables you set; hidden replies show why they are hidden, and skill rolls can be forced to pass or fail.
- **Export**: writes the script source (`.ssl`) and the text (`.MSG`), and compiles to `.int` with sfall's `sslc` when you point the editor at it.
- Problems that block export are listed, plus warnings: nodes where every reply can be hidden.
- Warns about replies that do not fit the game's dialogue window, measured with the game's own font, and about nodes with no reply for low Intelligence. (5.1)
- **Talking heads**: give any critter that talks one of the game's talking heads, with pictures to choose from and a background; or choose the head of a dialogue in the dialogue designer. (6.0)
- **Go back** in dialogues: a reply can return to what the NPC said before. (6.0)
- **An NPC can stop talking to the player for good**: tick **The NPC never talks to the player again** on a reply, or have it happen when attacked, when the player is caught stealing, or when conditions pass. It then floats a line of your choice. (6.0)
- Dialogue boxes are deleted with the **x** on their title or the **Delete** key. (6.0)
- Player replies change order by dragging them in the graph, or with **Up** and **Down** in the list. (6.0)
- **Undo** and **Redo** in the dialogue designer. (6.0)
- **Replies have the colours of the Empathy perk**: blue makes the NPC happier, green changes nothing, red makes the NPC angrier. In the graph, the reply list and **Test / Simulate**. (6.0)
- **Run script** in dialogues: a reply, or what the NPC says, can run your own script lines, typed in or loaded from a file. The editor finds the common mistakes before the export. (6.0)
- **From game...** opens the dialogues of the game itself in the dialogue designer: pick a character, change the talk, export it. What the editor has no words for stays exactly as the game has it. A critter on the map has the button **Open its dialogue**. (6.0)
- **Add to the game...** in the dialogue designer sets up a new dialogue in one click: it adds the script to the game's list and gives it to the NPC you selected. This is needed once for each new dialogue; after that, **Export to game** is enough. The designer now says which of the two you need. (6.0)
- **Everything the game's own dialogues do** has a name in the designer: over 60 new conditions and results, such as caps, party members, time of day, health, clothes and weapons, places on the world map, flags, money, healing, fighting and messages. (6.0)
- Conditions can be joined with **or**, and each result can happen **Only when...** its own conditions pass. (6.0)
- **Add another wording**: a reply can have several wordings, and the game picks one by chance. (6.0)
- The dialogue graph zooms with the mouse wheel, **Fit** shows all of it, and **Test from here** starts the test at any box. (6.0)

### Quest editor
- Edit the Pip-Boy quest list: place, text, global variable, the stage that shows the quest and the stage that marks it done.
- Reads and writes `quests.txt` and `quests.msg`; new quests add their variables to `vault13.gam`.

### World map editor
- Fallout 2 locations and their entrances (`city.txt`) drawn on the real world map.
- Drag locations to move them; edit name, size, start state, lock state, town map art and entrances (map, hex, elevation, direction).
- Add new locations; area and entrance numbers and unknown lines are kept as they were.

### Text files
- Edit `.MSG` message files line by line; unchanged files save byte for byte.

### Help
- In-tool **Help (F1)**: an index of 8 chapters and over 40 how-to pages, with search and Previous / Next. F1 opens the page about the tool or screen you are using.
- Tooltips on every button, tool, tab, switch and field.
- Full [user manual](USER_MANUAL.md).

### Safety
- Undo and redo, 40 steps (Ctrl+Z, Ctrl+Y), including map edges.
- The cave planner, the cave module editor, the world map editor and the dialogue designer each have their own undo and redo.
- Backups (`.bak`) the first time a game file is replaced: maps, `city.txt`, `quests.txt`, `quests.msg`, dialogues, `vault13.gam`, `ddraw.ini`.
- Corrupt files give an error message instead of crashing Unity.

### Tests
- A batch self test (over 690 checks) reads, writes and re-reads every map of both games, checks every part of the file formats, learns the house, street, ruin and cave styles, walks generated caves the way a player would, and renders them to images.
- A GUI test drives the editor in Play mode with real mouse events.

### Fixes
- New houses are plain walls: no style brings a door, window or lamp of its own any more. You add doors and windows by hand. (6.0)
- Doors and windows side by side no longer cut each other in half, and a door no longer brings part of a window along. (6.0)
- Signs, graffiti, shelves and other things that hang on a wall are drawn in the game's own order, so walls no longer cover them. (6.0)
- Doors and windows no longer leave a hole in the wall beside them. (6.0)
- **New pictures**: a new door can be added to the original game; it was always refused. (6.0)
- Items and scenery of some mods were not recognised on maps, because their files carry the wrong number. (6.0)
- Spaces at the end of a text line in `.MSG` files are kept. (6.0)
- Exporting a dialogue raises the `local_vars` number in `scripts.lst` by itself; before, it only warned. (6.0)
- An export that does not compile leaves the dialogue in the game as it was; before, the new text went in without its script. (6.0)
- A long file path in a text field no longer pushes the side panel past its edge. (6.0)
- **Select** and **Delete** pick the object, not an invisible blocker on the same hex. (6.0)
- Deleting a wall also removes the blockers that were placed with it. (6.0)
- Typing a new **Tile**, **Flags** or **Art FID** changes the object once, on Enter or when you leave the field, not at every key. (6.0)
- Blockers added by hand no longer stop light and shots. (6.0)
- **Fill** with a pattern covers a whole mixed floor, not only one kind of tile. (6.0)
- Painting desert on a map with only a little moved sand lines up with it. (6.0)
- The map is drawn faster, because things outside the view are skipped. (6.0)
- Saving no longer fails when a virus scanner holds a file for a moment: the editor tries again. (6.0)
- **Open...** in the dialogue designer shows dialogue files again after a map was opened. (6.0)
- Arrows in the dialogue graph no longer run over the top bar. (6.0)
- **Add door** no longer puts a door from another style in a wall; it says when a style has no door for that side. (6.0)
- **Add window** works on the front walls of Navarro and the vaults, and on the side walls of vaults and military bases. (6.0)
- Houses no longer mix pieces or floors of different styles. (6.0)
- Starting a second copy of the editor no longer shows an empty window. (6.0)
- Text boxes for dialogues and quests grow with long texts instead of cutting them off. (6.0)
- Long replies wrap in **Test / Simulate**, and long names no longer push the side panel past its edge. (6.0)
- Text shows in its real, lighter colour; Unity drew all of it too dark. (5.2)
- Text fields, switches and labels use the same text size. (5.2)
- Hints and messages over the map are no longer cut off, and long map names stay on one line in small windows. (5.2)
- Opening a second cave module while one is open no longer loses your own map. (5.2)
- **Restore game files** no longer puts an older map back over one you saved after the test. (5.2)
- An unsaved map that cannot be opened at the next start stays on disk, and the editor says where; it used to be deleted. (5.2)
- An unsaved map with a name the game cannot read is kept too when the editor closes. (5.2)
- **Save As** over another map really keeps that map as `.bak`, and a failed save no longer changes the map's name. (5.2)
- **Save** no longer writes over the `.SAV` file of a saved game: it asks for a new `.MAP` file. (5.2)
- **Export to game** asks before it replaces a script or text it did not write, and keeps the old one as `.bak`. (5.2)
- Saving a dialogue over another `.json` file keeps the old one as `.bak`. (5.2)
- **New**, **Open** and **Reload** ask before they throw away unsaved dialogues, text lines, quests or world map changes. (5.2)
- A script compiler that gets stuck no longer freezes the editor: it is stopped after 30 seconds. (5.2)
- Cave rock follows the regular 2 x 2 pattern of the game's caves; it was laid at random. (5.1)
- Grey text is lighter and easier to read. (5.1)
- The name of the selected cave module can be read; it was lost on the orange background. (5.1)
- Long arrows in the dialogue graph reach their node; they were cut off partway. (5.1)
- The hint shown while you edit a cave module is no longer cut off. (5.1)
- The tile lists no longer offer tiles past number 4095, which a map cannot store. (5.1)

### Not ready yet
- All drawing features (road brush, buildings, walls, doors, windows, streets, ruins and caves) are work in progress.
- A map generator (desert encounters, towns and ruined cities) is in progress on the `feature/map-generator` branch.

See **[USER_MANUAL.md](USER_MANUAL.md)** for the full user manual. Open it from the editor with the **User manual** button in the Check tab, or read the in-tool **Help (F1)**. The manual must be updated with every new feature: see section 17 of the manual and `AGENTS.md`.

## Start

1. Open this Unity project in Unity 6.
2. Open a scene (for example `SampleScene`) and press **Play**. The editor opens in the **Game** view by itself.
3. If the game folder is not found, click **Game Folder...** and select the folder that contains `master.dat` and `critter.dat`.
   For example: `D:\Games\Fallout 2` or `C:\Program Files (x86)\Steam\steamapps\common\Fallout`.

When game data is loaded, the editor reads prototypes, names, tile names, scripts, dialogue files and maps directly from the archives and loose files. It reads Fallout 1 DAT1 archives (`master.dat`, `critter.dat`) and Fallout 2 DAT2 archives. For Fallout 2, mods are read in the same priority order as the game: `master_patches`, `critter_patches`, `mods\mods_order.txt` (folders and `.dat` files in one order), `[ExtraPatches]` `PatchFileXX` in `ddraw.ini`, `patchXXX.dat`, `sfall.dat`, `critter.dat`, `f2_res_patches`, `f2_res_dat` and `master.dat`. You do not need to unpack the archives. With the supplied Fallout 2 folder, 14 mods load (RPU, EcCo and more). With the Fallout 1 folder, 2684 prototypes, 960 scripts and 1621 tile names load.

## Editor choices

- **New map game:** Fallout 1 (MAP version 19) or Fallout 2 (MAP version 20).
- **Sfall:** adds Sfall checks in the Check tab. Sfall uses the standard MAP format, so no extra file is written.
- **Hi-Res Patch:** the editor edits and writes the `.edg` map edge file next to the `.MAP` file on save. The game needs this file for correct map edges with the high resolution patch.

## Make a map

1. Select the game format, Sfall and Hi-Res Patch choices.
2. Click **New**, or open a map from the game data with **Open from Game**.
3. Paint tiles in the **Build** tab, or place prototypes in the **Objects** tab.
4. Set the entering point, variables, scripts, inventory and edge values as needed.
5. Open the **Check** tab. Errors block saving.
6. Click **Save As...** and write the map into the game's `data\maps` folder (or a copy of it).
7. With Hi-Res Patch enabled, copy the `.edg` file together with the `.MAP` file.

New objects get unique object IDs and a script record when their prototype has a script. The editor writes clean maps: it clears the saved-game flag and pads script extents as the original engine expects.

To make the map reachable from the world map, add its index to `data\maps.txt` (Fallout 2) or `map.msg` (Fallout 1). The editor does not change those files.

## Storage containers and item sorting

- Open the **Objects** tab. The **Storage container asset** section lists the container prototypes from the game data (Item prototypes with subtype Container).
- Click **Add storage container to map** to place the chosen container on the active elevation, near the entering point. Click **Pick for placing** to place it by hand with the Place object tool. The Type filter also has **Storage containers**.
- Select a container on the map to see its storage inventory in the Objects tab. Pick an item in the palette to add it to the container.
- **Sort inventory** orders items by kind (weapons, ammo, armor, drugs, misc items, keys, containers) and by name. It merges equal ammo and misc item stacks of the same type and data.
- **Collect loose items** (storage containers only) moves all loose item objects on the same elevation into the container, then sorts it. Other containers stay where they are.
- For any selected critter or container with items, use **Storage target** to pick a storage container, then **Move** on a stack or **Move all to storage**. A partial stack move makes a new item object with a new object ID. Items moved into a storage container lose their equipped flags.

A storage container is a normal Fallout container prototype with its own script and art. The game opens it as a normal lootable container.

## Make a dialogue

1. Open the **Dialogue** tab in the side panel.
2. Click a dialogue name from the game data to edit it, or click **New dialogue**.
3. Each line has a message ID, a sound ID (usually empty) and text. Scripts show a line by its message ID.
4. Click **Save to game folder** to write `data\text\english\dialog\<NAME>.MSG`. The game reads this loose file before `master.dat`. **Save As...** writes the file to any folder.

The file uses the original `{id}{sound}{text}` format with CRLF line ends. Comments, empty lines and the original line wrapping are kept: an unchanged file saves byte for byte. A changed message is written on one line.

## Test a map in the game

1. Load the game folder and a valid map (the Check tab must show no errors).
2. Click **Test in Game**. The editor writes the map to `<game>\data\maps\<NAME>.MAP` (and `.edg` with Hi-Res Patch), sets `StartingMap` in `[Misc]` of `<game>\ddraw.ini`, and starts the engine (`fallout2.exe` is preferred).
3. In the game main menu, choose **New Game**. sfall loads the test map instead of the first map.

The first test keeps the original `ddraw.ini` as `ddraw.ini.ofeditor.bak`, and keeps a backup of any game map or `.edg` file it replaces. To undo the test, click **Restore game files (undo Test in Game)** in the Check tab. This puts back the original `StartingMap` line (later `ddraw.ini` changes stay), puts back replaced map files and deletes added ones. This test needs sfall (a `ddraw.ini` file with `[Misc]`) and a Fallout 2 map (version 20). It does not work with the Fallout 1 engine; the editor shows a message instead of starting the game.

## Validation and tests

The **Check** tab validates the map before saving. It checks the header, map name, entering point, tile blocks, objects, prototype data, inventory, scripts, Sfall choices and Hi-Res Patch edges.

Batch-mode self test:

```
Unity.exe -batchmode -nographics -projectPath "<project folder>" ^
  -executeMethod OFFalloutEditor.FalloutMapSelfTest.Run ^
  -logFile "%TEMP%\of_unity_test.log" -quit
```

The test writes `%TEMP%\official_fallout_selftest.txt`. For Fallout 2 it uses `D:\Games\Fallout 2` by default, or the folder in the `OF_FALLOUT_GAME` environment variable. For Fallout 1 it uses `C:\Program Files (x86)\Steam\steamapps\common\Fallout` by default, or the folder in the `OF_FALLOUT1_GAME` environment variable.

The runtime code is in `Assets/OFFalloutEditor/Runtime/` (assembly `OFFalloutEditor.Runtime`), and the self test and GUI test are in `Assets/OFFalloutEditor/Editor/` (assembly `OFFalloutEditor.Editor`). The self test checks that the Play mode editor is a `MonoBehaviour` that starts automatically on **Play** and that its runtime assembly does not use `UnityEditor` APIs.

## Current test status

- Editor C# code compiles against the installed Unity 6000.6.12f1 editor libraries.
- Undo and redo (toolbar buttons, Ctrl+Z, Ctrl+Y) work in the editor. It keeps a copy of an unsaved map when Play mode stops and opens it again next time.
- The self test checks undo and redo, script cleanup when objects, inventory items or elevations are removed, split stacks with their own script record, scripts kept by collected items, Fallout 1 stairs data order, misc prototypes without scripts (exit grids), `.edg` version 2 files, dialogue comments, zero-filled script padding, and Test in Game backups and restore on a temporary game folder (replaced maps come back, added maps are deleted, later `ddraw.ini` changes and non-English text stay).
- The Play mode editor has a sprite strip under the map with real game sprites (walls, scenery, items, critters, floor and roof tiles), a see-through placement preview, rotation with R, and automatic Blocking Hex objects under wide wall sprites (not under doorways, archways, entrances or pipes). The self test checks the hex lookup, the blocker rules and the thumbnails; the GUI test picks and places a wall and a doorway from the strip in Play mode.
- The Play mode editor draws houses copied from the game's own maps: each style is a real standalone house that is stretched to the dragged size (corners as in the original, walls lengthened with plain wall that stands side by side in the original), with its floor and roof. Add door copies a door with its doorframe, and Add window copies whole windows. The Play mode editor has a dark theme, all six tabs as tabs, a short game data line, and house pictures in the strip. The self test finds the house styles (7 in Fallout 2, under 3 seconds), checks that a house drawn at its own size gives back the original walls, stretches each one, adds doors and windows, and renders the results to PNG files.
- The Play mode editor has a dialogue designer (node graph, conditions, actions, a test character simulator, export to .SSL and .MSG), a quest editor (quests.txt, quests.msg, global variables), a world map editor (Fallout 2 locations and entrances in city.txt, drawn on the world map), a container editor with item weights, map tools (fill, fill selection, erase, road brush with edge tiles learned from the game maps, wall blockers, exit grids), Hide and Show switches on the map bar, map pictures when browsing maps, Draw street (cross-sections learned from the game maps, such as New Reno) and Print ruin (pieces copied from the city encounter maps). Double clicking an exit grid opens the map it leads to. The Cave planner paints rooms, tunnels and exits on a top-view grid and generates the cave from cells of the original caves (CAVE6, CAVE7, the Abbey, Vault 13 and others); the self test generates a planned cave in four styles. The self test learns road edges, streets, cave pieces and ruins from the game maps and renders streets, a cave and ruins to PNG files; the GUI test clicks a map bar switch with a real mouse event in Play mode.
- The self test checks that the canvas keeps its size and click mapping through IMGUI Layout passes (these used to send clicks in the Play mode editor to the wrong hex and redraw the map twice per frame), and that the hover outline sits on the hex under the mouse. The GUI test checks the same in Play mode.
- Every real map the self test reads is compared field by field with the original file after one rewrite: all data is kept. The bytes can differ because the editor writes clean maps (objects sorted by tile, padded script blocks, cleared program pointers and unused name bytes).
- The self test passes in Unity batch mode with the supplied Fallout 2 game folder. It covers Fallout 1/2 new-map round trips, scripts, inventory, `.edg` files, validation, the prototype database, six clean Fallout 2 maps and 12 more sample maps from the game archives.
- The self test covers the dialogue format and one real Fallout 2 dialogue file (802 names listed), and the `StartingMap` change and restore on a test copy of `ddraw.ini`. The self test does not start the game engine.
- The self test loads the mods from `D:\Games\Fallout 2\mods\mods_order.txt` (14 mod entries) and checks mod priority (later mods override earlier mods), mod dialogue files, prototypes from the modded lists with 0 missing files, a map from the RPU archive (`ABBASEM.MAP`), and real maps now read from the modded archives. A separate test with a temporary game folder checks the full load order with loose folders and small test archives: `master_patches`, `mods_order.txt` with mixed folder and `.dat` entries, `PatchFileXX`, `patchXXX.dat`, `sfall.dat`, `critter.dat`, `f2_res_patches`, `f2_res_dat` and `master.dat`. It also finds the Fallout 2 engine (`fallout2.exe`) for **Test in Game**.
- The self test covers the map canvas math with a test texture: fit centering, texture row orientation, marker positions for objects and the entrance, elevation filtering, screen-to-hex and screen-to-square clicks, zoom anchor and pan delta.
- The self test covers the inventory sorter and storage containers with test prototypes: sorting and stack merge, partial stack move with a new object ID, move all, equip flag clear, collecting loose items, validation, and map write/read round trip. Collecting items was not tried in the game engine.
- The self test also passes with the Fallout 1 game folder. Fallout 1 DAT1 archives load 2684 prototypes, 960 scripts, 1621 tile names, 621 dialogue names, 77 storage container prototypes and 72 map names with 0 missing prototypes. It reads a real Fallout 1 dialogue file (`ABEL.MSG`), and all 72 Fallout 1 maps (version 19) parse, rewrite with all their data, are byte-stable after the first rewrite, and validate with no errors. It finds `falloutw.exe` and confirms that it is not used for **Test in Game**.
- **Test in Game** works with Fallout 2 only. Fallout 1 was tested for game data loading, map reading, writing and validation, not in the Fallout 1 engine.
- A GUI test (`FalloutMapGuiTest`, see the manual, section 16) passes in the Unity 6000.6.12f1 editor with the Fallout 2 folder: in Play mode the editor starts, loads the game data, opens the map, paints and undoes, and keeps a copy of the unsaved map when Play mode stops.
- The GUI test sends events to the window; it does not press real keys. The Delete key, the Dialogue tab and Test in Game were not tried in the GUI test. The game engine was not started to load a test map.
