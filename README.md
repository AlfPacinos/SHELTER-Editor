# S.H.E.L.T.E.R.

**Scripted Hex Editor for Laying out Terrain, Encounters and Rooms** — a map editor for the classic **Fallout 1** and **Fallout 2**, built as a Unity 6 plugin. It reads the game's own data, shows maps with the real game art, builds new maps from pieces of the original ones, and saves `.MAP` files the original engine (and sfall / Fallout 2 CE) loads.

> Fan-made tool. It does not include any game files: you need your own copy of Fallout 1 or Fallout 2. Fallout is a trademark of Bethesda Softworks; this project is not affiliated with or endorsed by Bethesda or Interplay.

## Features

**Game data**
- Reads Fallout 1 and Fallout 2 DAT archives, loose files, sfall mods (`mods_order.txt`) and patch files, in the game's own load order.
- Opens any map from the game data or from disk (`.MAP` and `.SAV`), with a picture preview before opening.
- Switches to the right game install by itself when a map sits inside another install or mod.
- Draws the original tile, object, critter and interface art (FRM files and palettes).

**Map editing**
- Paint floor and roof tiles; Fill, Fill selection and Erase; a tile palette with names.
- Sprite strip with the real sprites of walls, scenery, items, critters, floors, roofs and buildings; place and rotate objects.
- Select and edit any object: hex, direction, frame, flags, light, art, type data, script.
- Containers and critter inventories: add, count, sort, move and collect items, with weight, value and space.
- Three elevations, map script, global and local variables, entrance point, darkness, map index.
- Undo and redo (40 steps), unsaved-change recovery, and Hide / Show switches for walls, roofs, objects, critters, hex grid, scroll blockers, wall blockers, exit grids and lights.

**Learned from the game's own maps**
- **Draw building / Draw wall**: whole houses in the game's styles, stretched to any size, with corners, floor, roof and blocking hexes.
- **Add door / Add window**: doors with frames and whole windows copied from real houses of the same style.
- **Road brush**: paths whose edges blend into the ground with the game's own edge tiles.
- **Draw street**: streets with curbs and lane marks, like New Reno; crossings join by themselves.
- **Draw ruin**: ruined building pieces from the city encounter maps.
- **Draw cave**: a cave brush that copies the original caves (CAVE6, CAVE7, Vault 13 entrance, the Abbey and more), with cliffs, boulders and blockers.
- **Wall blockers**: invisible blocking hexes added under wide walls automatically.

**Playable maps**
- Set the player start, place exit grids (to maps or the world map), blockers and scroll blockers.
- Double click an exit grid to open the map it leads to.
- Hi-Res Patch edge files (`.edg`) and sfall options.
- **Check** tab: validation of every part of the map; errors block saving, so the game never gets a broken map.
- **Test in Game**: writes the map into the game and starts Fallout 2 on it with sfall; one click undoes it.

**Generate map**
- Builds a ready-to-play **Desert encounter**, **Town** (streets with houses whose doors face the street) or **Ruined city** from pieces of the game's maps, with start point, exit grids and scroll blockers.

**Story tools**
- **Dialogue designer**: NPC conversations as a node graph, with conditions (skills, SPECIAL, items, perks, traits, karma, variables, quests), results, skill rolls and Intelligence-based replies.
- **Test / Simulate**: play a dialogue with a test character and see why hidden replies are hidden.
- **Export to game**: writes the script source (`.ssl`) and text (`.MSG`), and compiles with sfall's `sslc` when set.
- **Quest editor**: the Pip-Boy quest list (`quests.txt`, `quests.msg`, global variables).
- **World map editor**: Fallout 2 locations and entrances (`city.txt`) drawn on the world map; drag to move them.
- **Text lines**: edit `.MSG` message files line by line.

**Help**
- In-tool **Help (F1)** manual with an index, search and a page for every tool; F1 opens the page about what you are doing.
- Tooltips on every button, tool, tab, switch and field.
- Full [user manual](USER_MANUAL.md).

**Tests**
- A batch self test (about 290 checks) reads, writes and re-reads every map of the game, learns buildings, streets, ruins and caves, and renders them to images; a GUI test clicks the Play mode editor with real mouse events.

See **[USER_MANUAL.md](USER_MANUAL.md)** for the full user manual. Open it from the editor with **Tools > S.H.E.L.T.E.R. > User Manual** or the **User manual** button in the Check tab. The manual must be updated with every new feature: see section 17 of the manual and `AGENTS.md`.

## Start

1. Open this Unity project in Unity 6.
2. Open the editor in one of two ways:
   - In the menu, click **Tools > S.H.E.L.T.E.R.**, or
   - open a scene (for example `SampleScene`) and press **Play**. The **S.H.E.L.T.E.R. (Play Mode)** panel opens in the **Game** view by itself.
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

## Make a procedural map

1. Open the **Generate map** tab.
2. Set the map name (8.3 name such as `HILLTWN.MAP`), game format, seed, style, area size, elevation count, tile art IDs and object counts.
3. Click **Generate map**. The new map replaces the current map in the editor. Use **Save As...** to keep it.

Styles: **Town** (roads and roof rectangles), **Wasteland** (ground patches), **Cave** (noise blob with edge tiles). The same seed and parameters always make the same map. The entering point is in the middle of elevation 0. Without game data, the map has tiles only.

## Test a map in the game

1. Load the game folder and a valid map (the Check tab must show no errors).
2. Click **Test in Game**. The editor writes the map to `<game>\data\maps\<NAME>.MAP` (and `.edg` with Hi-Res Patch), sets `StartingMap` in `[Misc]` of `<game>\ddraw.ini`, and starts the engine (`fallout2.exe` is preferred).
3. In the game main menu, choose **New Game**. sfall loads the test map instead of the first map.

The first test keeps the original `ddraw.ini` as `ddraw.ini.ofeditor.bak`, and keeps a backup of any game map or `.edg` file it replaces. To undo the test, click **Restore game files (undo Test in Game)** in the Check tab, or use **Tools > S.H.E.L.T.E.R. > Restore Game Config**. This puts back the original `StartingMap` line (later `ddraw.ini` changes stay), puts back replaced map files and deletes added ones. This test needs sfall (a `ddraw.ini` file with `[Misc]`) and a Fallout 2 map (version 20). It does not work with the Fallout 1 engine; the editor shows a message instead of starting the game.

## Validation and tests

The **Check** tab validates the map before saving. It checks the header, map name, entering point, tile blocks, objects, prototype data, inventory, scripts, Sfall choices and Hi-Res Patch edges.

Batch-mode self test:

```
Unity.exe -batchmode -nographics -projectPath "<project folder>" ^
  -executeMethod OFFalloutEditor.FalloutMapSelfTest.Run ^
  -logFile "%TEMP%\of_unity_test.log" -quit
```

The test writes `%TEMP%\official_fallout_selftest.txt`. For Fallout 2 it uses `D:\Games\Fallout 2` by default, or the folder in the `OF_FALLOUT_GAME` environment variable. For Fallout 1 it uses `C:\Program Files (x86)\Steam\steamapps\common\Fallout` by default, or the folder in the `OF_FALLOUT1_GAME` environment variable.

The runtime code is in `Assets/OFFalloutEditor/Runtime/` (assembly `OFFalloutEditor.Runtime`), and the Unity Editor window and self test are in `Assets/OFFalloutEditor/Editor/` (assembly `OFFalloutEditor.Editor`). The self test checks that the Play mode editor is a `MonoBehaviour` that starts automatically on **Play** and that its runtime assembly does not use `UnityEditor` APIs.

## Current test status

- Editor C# code compiles against the installed Unity 6000.6.12f1 editor libraries.
- Undo and redo (toolbar buttons, Ctrl+Z, Ctrl+Y) work in the editor window and the Play mode editor. The editor window keeps an unsaved map across script reloads, and asks to save when you close it with unsaved changes.
- The self test checks undo and redo, script cleanup when objects, inventory items or elevations are removed, split stacks with their own script record, scripts kept by collected items, Fallout 1 stairs data order, misc prototypes without scripts (exit grids), `.edg` version 2 files, dialogue comments, zero-filled script padding, and Test in Game backups and restore on a temporary game folder (replaced maps come back, added maps are deleted, later `ddraw.ini` changes and non-English text stay).
- The Play mode editor has a sprite strip under the map with real game sprites (walls, scenery, items, critters, floor and roof tiles), a see-through placement preview, rotation with R, and automatic Blocking Hex objects under wide wall sprites (not under doorways, archways, entrances or pipes). The self test checks the hex lookup, the blocker rules and the thumbnails; the GUI test picks and places a wall and a doorway from the strip in Play mode.
- The Play mode editor draws houses copied from the game's own maps: each style is a real standalone house that is stretched to the dragged size (corners as in the original, walls lengthened with plain wall that stands side by side in the original), with its floor and roof. Add door copies a door with its doorframe, and Add window copies whole windows. The Play mode editor has a dark theme, all seven tabs as tabs, a short game data line, and house pictures in the strip. The self test finds the house styles (7 in Fallout 2, under 3 seconds), checks that a house drawn at its own size gives back the original walls, stretches each one, adds doors and windows, and renders the results to PNG files.
- The Play mode editor has a dialogue designer (node graph, conditions, actions, a test character simulator, export to .SSL and .MSG), a quest editor (quests.txt, quests.msg, global variables), a world map editor (Fallout 2 locations and entrances in city.txt, drawn on the world map), a container editor with item weights, map tools (fill, fill selection, erase, road brush with edge tiles learned from the game maps, wall blockers, exit grids), Hide and Show switches on the map bar, map pictures when browsing maps, Draw street (cross-sections learned from the game maps, such as New Reno) and Draw ruin (pieces copied from the city encounter maps). Generate map (Play mode) builds desert encounters, towns and ruined cities from pieces of the game maps, ready to play. Double clicking an exit grid opens the map it leads to. Draw cave is a brush that copies squares of the original caves (CAVE6, CAVE7, the Abbey, Vault 13 and others). The self test learns road edges, streets, cave pieces and ruins from the game maps and renders streets, a cave and ruins to PNG files; the GUI test clicks a map bar switch with a real mouse event in Play mode.
- The self test checks that the canvas keeps its size and click mapping through IMGUI Layout passes (these used to send clicks in the Play mode editor to the wrong hex and redraw the map twice per frame), and that the hover outline sits on the hex under the mouse. The GUI test checks the same in Play mode.
- Every real map the self test reads is compared field by field with the original file after one rewrite: all data is kept. The bytes can differ because the editor writes clean maps (objects sorted by tile, padded script blocks, cleared program pointers and unused name bytes).
- The self test passes in Unity batch mode with the supplied Fallout 2 game folder. It covers Fallout 1/2 new-map round trips, scripts, inventory, `.edg` files, validation, the prototype database, six clean Fallout 2 maps and 12 more sample maps from the game archives.
- The self test covers the dialogue format and one real Fallout 2 dialogue file (802 names listed), the Town/Wasteland/Cave generator (validation, save round trip, same seed gives same map), and the `StartingMap` change and restore on a test copy of `ddraw.ini`. The self test does not start the game engine.
- The self test loads the mods from `D:\Games\Fallout 2\mods\mods_order.txt` (14 mod entries) and checks mod priority (later mods override earlier mods), mod dialogue files, prototypes from the modded lists with 0 missing files, a map from the RPU archive (`ABBASEM.MAP`), and real maps now read from the modded archives. A separate test with a temporary game folder checks the full load order with loose folders and small test archives: `master_patches`, `mods_order.txt` with mixed folder and `.dat` entries, `PatchFileXX`, `patchXXX.dat`, `sfall.dat`, `critter.dat`, `f2_res_patches`, `f2_res_dat` and `master.dat`. It also finds the Fallout 2 engine (`fallout2.exe`) for **Test in Game**.
- The self test covers the map canvas math with a test texture: fit centering, texture row orientation, marker positions for objects and the entrance, elevation filtering, screen-to-hex and screen-to-square clicks, zoom anchor and pan delta.
- The self test covers the inventory sorter and storage containers with test prototypes: sorting and stack merge, partial stack move with a new object ID, move all, equip flag clear, collecting loose items, validation, and map write/read round trip. The storage section in the editor window was not viewed, and collecting items was not tried in the game engine.
- The self test also passes with the Fallout 1 game folder. Fallout 1 DAT1 archives load 2684 prototypes, 960 scripts, 1621 tile names, 621 dialogue names, 77 storage container prototypes and 72 map names with 0 missing prototypes. It reads a real Fallout 1 dialogue file (`ABEL.MSG`), and all 72 Fallout 1 maps (version 19) parse, rewrite with all their data, are byte-stable after the first rewrite, and validate with no errors. Generated Fallout 1 Town/Wasteland/Cave maps validate with no errors. It finds `falloutw.exe` and confirms that it is not used for **Test in Game**.
- **Test in Game** works with Fallout 2 only. Fallout 1 was tested for game data loading, map reading, writing and validation, not in the Fallout 1 engine.
- A GUI test (`FalloutMapGuiTest`, see the manual, section 16) passes in the Unity 6000.6.12f1 editor with the Fallout 2 folder: the editor window loads the game data and draws game art, opens `ARTEMPLE.MAP`, paints with a mouse click, undoes and redoes with Ctrl+Z and Ctrl+Y, deletes an object and its script with the Delete object tool and undoes it, and brings back the unsaved map after a script reload. In Play mode the Play mode editor starts, loads the game data, opens the map, paints and undoes, and keeps a copy of the unsaved map when Play mode stops.
- The GUI test sends events to the window; it does not press real keys. The Delete key, the Dialogue and Generate map tabs and Test in Game were not tried in the GUI test. The game engine was not started to load a test map.
