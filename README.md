# S.H.E.L.T.E.R.

**Version 0.6.2**

## About

**Scripted Hex Editor for Laying out Terrain, Encounters and Rooms**: a map, cave, dialogue, quest and world map editor for the classic **Fallout 1** and **Fallout 2**, built as a Unity 6 plugin. It reads the game's own data, shows maps with the real game art, and saves `.MAP` files that the original engine (and sfall / Fallout 2 CE) loads.

Every button, tool, tab and switch has a **tooltip**: hold the mouse over it to see what it does. Press **F1** at any time to open the **How to use** help window, with an index of every task and the page about the tool you are using.

> **Work in progress:** **Select area**, **Tilesets**, **New pictures**, **New character**, **Cave modules** and the blockers of scenery are still being worked on. They are usable, but check what they make. Undo takes back changes to the map.

> Fan-made tool. It does not include any game files: you need your own copy of Fallout 1 or Fallout 2. Fully compatible with most mods: it loads them the way the game does and saves standard `.MAP` files. Fallout is a trademark of Bethesda Softworks; this project is not affiliated with or endorsed by Bethesda or Interplay.

## Download

Windows: get **SHELTER-0.6.2-windows.zip** from the [releases page](https://github.com/AlfPacinos/SHELTER-Editor/releases), unzip it anywhere and run `SHELTER.exe`. Unity is not needed. The program is not signed, so Windows may show a warning the first time. To work on the source, see **Start** below.

## What's new in 0.6.2

**New**
- **Connect by clicking**: select a ladder, stairs or an exit grid and click **Pick on the map...**. Choose the map by name, click the hex where the player arrives and turn the arrow. It warns when the hex is blocked or lies under an exit grid.
- **Make the way back**: on the same map, the editor puts the matching ladder, stairs or exit grids at the other end and links them back, in the same Undo step. One pick can set a whole group of exit grids.
- **Where does it lead?** The **Objects** tab says it in words, with a button to go there. Double click also follows ladders and stairs.
- **Check tab, Show and Fix**: a problem that belongs to a place has a **Show** button that goes there. Simple problems have **Fix**, and **Fix all simple problems** repairs them together in one Undo step. Problems of the same kind are one entry with a count.
- **What is missing**: friendly hints in the **Check** tab, such as no music, no way off the map, ladders that lead nowhere or people without a script. Buttons open the right tab or tool.
- **Select area** (work in progress): drag a box over a house or any part of a map, then move, copy, paste, duplicate or delete it, also to another elevation or map. Copies get their own numbers and scripts. Each action is one Undo step.
- **Turn a group**: people, scenery and items turn by 60 degrees around the middle. Houses cannot turn: walls, floors and roofs have fixed pictures in this game.
- **Simpler Build tab**: the tools for a first map are in front, with short names. The rest is under **More tools**.
- Both grids, tiles and hexes, are on when you start, at 25% opacity.
- **Rooms inside houses**: **Draw wall** inside a house parts two rooms, and **Draw building** inside a house makes a room. **Add door** opens them.
- **Houses side by side** share the wall between them, and its doors lead from one house to the other. (Adobe houses always stand alone.)
- **Better cave entrances**: desert sand runs from the exit to a clean edge made of the game's own edge tiles, as in the original caves.
- **Draw street** has six kinds: 3, 5 or 7 squares wide, with or without a yellow line, new or worn by sand. Streets join wherever they meet, also with the streets of the game's maps, and the curbs turn round the corner.
- **Road brush** paints **Asphalt road**, **Sidewalk**, **Dark earth** and **Rough ground** in any direction, with the broken edges of the game on desert and rough ground.
- **Print ruin** and **Fill the ground** join desert, rough ground and your streets with broken edges.
- Buildings, walls, doors, windows, tents, roads, streets, ruins, ground templates and caves (with **Cliff line**) are **no longer work in progress**: every kind was compared with the original maps.
- **Export as a mod...** (**Map** tab, **Dialogue** tab and quest editor): puts what you changed into a folder, a `.zip` or both, ready to share. It finds your maps, dialogues, scripts, quests, items, pictures and music by comparing them with the game, and shows why each file is there.
- The mod is packed for sfall's `mods` folder or as loose files, with a readme on how to install and remove it. Files of installed mods have no tick at first. The editor cannot know who made a loose file in the data folder, so look through the ticks. After writing, the editor reads the mod back and opens every map again.

**Fixed**
- Roofs of drawn houses no longer repeat the skylights and notches of one original house, and adobe houses no longer get a porch roof floating over the door.
- The dark panel house now has a roof, and the old vault no longer gets an invisible one.
- A wall drawn inside or against a house no longer rebuilds that house and removes its doors.
- Inner corners of merged buildings show the right side of the wall, and merging no longer cuts holes in the roof over other rooms.
- Windows of vaults, military bases and the Enclave have their glass.
- Messages about missing doors and windows name the right wall and say which sides have them.
- The sand of a cave entrance no longer ends in a hard block of pink squares or sticks out of the cliff.
- Dark slits at the corners of cave entrances, black bars at stepped walls and tall single rock pieces are gone in the usual cave styles.
- Exit grids of a cave entrance are no longer cut off from the cave or drawn on the rock.
- The Cave 4 style no longer scatters pink edge tiles over the floor, and the second level of the Toxic cave gets a proper cliff line.
- Crossing streets no longer have a curb across the road, and streets no longer end in a hard cut on the desert.
- The yellow line of a street is a real line, not loose pieces.
- Diagonal roads and bends of the **Road brush** no longer get pieces of curb at their sides.
- The street list no longer shows floors that are not streets, and the ruin list no longer shows cut or double pieces.
- Ruins no longer bring hidden blockers of other buildings along, and put no wall on a wall.
- Double click on an exit grid finds the right hex when a map holds another number inside than the game's list gives it. Map number 0 is shown as the world map.
- **Test in Game** starts the right map in newer versions of Fallout 2 CE too. They keep the start map in a file of their own (`data\config\game#patch.cfg`) and ignored the one in `ddraw.ini`. **Restore game files** puts it back.
- **Undo** and **Redo** keep the right object selected in maps where many objects share an id.
- **Draw cave** no longer draws a cave of another map, or one that was drawn and changed, again.
- Changing the **Game format** also converts where stairs lead.
- The **Check** tab no longer shows hundreds of warnings on normal game maps, and checks again only when something changes.

Everything the editor does is in the full list under **Features** below.

## Features

A number at the end of a line, such as (5.2), is the update that added the feature: 5.2 is version 0.5.2, 6.0 is version 0.6, 6.1 is version 0.6.1, and 6.2 is version 0.6.2. What was fixed or improved in each update is in the notes of its [release](https://github.com/AlfPacinos/SHELTER-Editor/releases).

### The program
- **Windows program or Unity project**: run `SHELTER.exe`, or open the project in Unity 6 and press **Play** in any scene. Both give the same full-screen editor.
- **Start screen**: continue your last map, make a new one, open a file or one of the game's maps, or choose the game folder. You can turn it off. (5.2)
- **UI size**: make all text, buttons and panels up to 160% bigger. The map itself stays sharp. (5.1)
- **Flexible layout**: drag the edge of the side panel to make it wider or narrower, and show one or two rows of sprites under the map.

### Game data and mods
- **Reads the game directly**: open your Fallout 1 or Fallout 2 folder and the editor reads the game's own archives. Nothing needs to be unpacked. Maps are drawn with the original art and colours.
- **Loads your mods as the game does**: mods from `mods_order.txt`, patch files, sfall files and loose files in the data folder are loaded in the game's own order, so you see the same walls, items, texts and maps as in your modded game.
- **Several installs**: the editor finds the game folder by itself, and switches to the right install when you open a map that belongs to another one.

### Open, save and share
- **Open any map**: search the list of all maps in the game, or open a `.MAP` or `.SAV` file from disk. A picture shows you each map before you open it.
- **New maps for both games**: start an empty map in the Fallout 1 or the Fallout 2 format, or change a map from one format to the other.
- **Clean saving**: the editor gives objects their own numbers, tidies the script data and checks the map before it writes the file. The map edges of the Hi-Res Patch are saved next to it.
- **Unsaved work is kept**: if the editor closes before you saved, your map comes back the next time.
- **Export as a mod...**: turns your work into a mod you can share. The editor compares your files with the game, lists every map, dialogue, script, quest, item, picture and music file you added or changed, and says why each one is there. Tick what belongs to the mod, and it writes a folder, a `.zip` or both, for sfall's `mods` folder or as loose files, with a readme that tells players how to install and remove it. Then it reads the mod back to check it. (6.2)

### Map view
- **Move around the map**: zoom with the mouse wheel, drag to pan, **Fit** to see all of it, and switch between the three elevations.
- **Hex grid and tile grid**: see the hexes that people walk on and the squares that hold the floor, each with its own opacity.
- **Hide and show**: hide walls, roofs, objects or critters to work on what is under them. Show the things the game never draws: scroll blockers, wall blockers, exit grids and lights.
- **Living critters**: people and animals on the map play their idle animation every few seconds, as in the game. (6.0)
- **Follow the exits**: double click an exit grid, a ladder or stairs to open the map it leads to, at the place where the player arrives.

### Paint the ground
- **Paint floor and roof**: pick a tile from a palette with names and pictures, and paint it square by square, or use a ready-made pattern.
- **Fill and erase**: fill a whole elevation, fill a box you drag, or erase floor and roof.
- **Seamless desert**: the game's sand is one big picture cut into tiles. The editor puts every tile in its right place, so the desert shows no seams. (5.1)
- **Road brush**: paint asphalt, sidewalk, dark earth or rough ground in any direction. The edges blend into the ground around them with the game's own edge tiles.
- **Fill the ground**: lay the floor of a whole map in one go, from a template such as desert with rough patches, grass, a farm field or a vault floor. Click **New seed** until you like the result. You can also copy the ground of any map in the game, or save your own as a template. (6.0)

### Buildings
- **Draw building**: drag a box and get a complete house at that size, with walls, corners, floor, roof and the blockers that stop the player. There are 16 styles, among them brick, plaster, metal, shack, adobe, warehouse, vault, Navarro, military base, Enclave, rusty ship and stone temple.
- **Tents**: put up the hide tents of Arroyo or the rag tents of the Vault 15 town and the camps, each with its door on the side you choose. (5.2)
- **Draw wall**: draw single walls in the same styles. They join at the corners. Inside a house, a wall parts it into two rooms.
- **Add door and Add window**: click a wall to put in a door that opens, with its frame, or a whole window. Both always match the style of the wall.
- **Join buildings**: draw a box over part of a house and the two become one, with one floor and roof. Draw it inside a house to make a room, or beside one to share the wall between them. (6.0)

### Streets and ruins
- **Draw street**: drag a line and get a city street with curbs, 3, 5 or 7 squares wide, with or without a yellow line, new or half covered by sand. Streets join where they meet, also with the streets of the game's own maps, and the curbs turn round the corner.
- **Print ruin**: click the map to put down a piece of a bombed-out building, like the ones in the game's random encounters in ruined cities. Each piece is copied whole from those maps: broken walls, rubble, weeds, and the sidewalk and floor around it. Pick one from a list of pictures, see it under the mouse before you click, or get a random one each time. Put several along a street to make a ruined town.

### Caves
- **Cave planner**: paint the plan of your cave on a grid seen from above, add its entrances, choose a style and click **Generate cave**. The editor turns the elevation into rock with your cave cut into it: cliffs all round, boulders, floor, blockers, the player start and exit grids. Every part you painted can be reached, and nobody can walk into the rock.
- **Cave styles**: the look of the game's own caves, such as the cave encounters, the Vault 13 entrance, the Broken Hills mine, the Umbra cave, the Abbey and the temple under Arroyo.
- **Cave entrances**: 20 to pick from, with pictures: 17 ways out from the original caves, towards every side, and a ladder up, a ladder down and stairs. Desert sand runs from the exit into the cave, as in the game.
- **Cave modules** (work in progress): see every tunnel, bend, junction, dead end and room that caves can be built from. Edit them with all the editor's tools, copy or hide them, or make your own.

### Your own art
- **Tilesets** (work in progress): make your own building styles, floor and roof patterns, roads and caves from any pictures in the game, and see the result while you choose. A tileset is a file you can share. (6.0)
- **New pictures** (work in progress): add walls and tiles of your own, from PNG or FRM files, to the game and use them in tilesets. (6.0)
- **New character** (work in progress): add your own critter from sprite sheets or FRM files. One sheet with the standing pose is enough: the editor makes the other moves the game needs, or borrows them from a critter you choose. Watch it walk beside a critter of the game before you use it, and save it as a file for other people. (6.0)

### Objects, items and people
- **Place objects**: search all walls, scenery, items and critters of the game by name, with their real pictures. A see-through picture shows where the object will stand, and **R** turns it.
- **Edit any object**: click it and change its place, direction, picture, light, script and all the data of its type.
- **Select area** (work in progress): drag a box over a house or any other part of a map. Then move, copy, paste, duplicate or delete it, also to another elevation or another map. People, scenery and items in it can be turned. (6.2)
- **Containers and inventories**: open any container or critter and add items by name, change how many there are, take them out or sort them. The editor shows the weight, the value and the space that is left. **Collect loose items** gathers what lies on the map into a container.
- **Items and scenery...**: change every value of any item or piece of scenery, such as its name, description, pictures, price, damage, armor and light, all with plain names. **Duplicate...** makes a new one from an existing one, with its own name and description. **Restore the original** brings the old values back. (6.0)
- **Blockers for walls and scenery** (scenery is work in progress): walls, tables, beds, cars and other wide things get the invisible blockers that keep the player from walking through them. Coloured hexes show what will be blocked before you click, and the blockers move and go with their object.

### Make a map playable
- **Player start and exits**: choose where the player arrives, and draw exit grids that lead to another map or to the world map.
- **Connect by clicking**: select a ladder, stairs or an exit grid and click **Pick on the map...**. Choose the map, click the hex where the player arrives and turn the arrow. On the same map the editor can also make the way back: it puts the matching ladder, stairs or exit grids at the other end and links them. (6.2)
- **Map music**: choose the music of the map from a list. The editor also adds a new map to the game's list of maps, which it needs for this (Fallout 2). (6.1)
- **Map settings**: the map's script, its variables, how dark it is, and where the view stops with the Hi-Res Patch.
- **Check tab**: looks for everything that could break the map: broken data, missing scripts, a blocked start, exits nobody can reach. **Show** takes you to the place and **Fix** repairs simple problems. **What is missing** gives friendly hints, such as no music or a ladder that leads nowhere.
- **Test in Game**: one click puts the map into your Fallout 2 folder and starts the game on it. **Restore game files** puts everything back afterwards.

### Dialogue designer
- **Conversations as a picture**: what the NPC says and what the player can answer are boxes joined by arrows. Drag the boxes, change the order of the replies, zoom out to see all of it.
- **Conditions**: show a line or a reply only when something is true: skills, SPECIAL stats, perks, karma, items, money, quest stages, party members, time of day, health and many more. Join them with "and" or "or".
- **Results**: a reply can give or take items, make the NPC hand over something it carries, give experience, change karma or a quest, open barter, start a fight, heal, pass time, open a place on the world map and more. Each result can have conditions of its own.
- **Skill and stat rolls**: let the player try something, with one branch for success and one for failure.
- **Smart and dumb replies**: give different answers to clever and to slow characters, as the original games do.
- **Several wordings**: write a reply in more than one way, and the game picks one by chance. (6.0)
- **Go back**: a reply can return to what the NPC said before. (6.0)
- **NPCs that stop talking to you**: after a reply, an attack, a theft or anything else you choose, an NPC never talks to the player again and only shows a line over its head. (6.0)
- **Empathy colours**: replies are blue when they please the NPC, green when they change nothing and red when they make it angry, like the Empathy perk in the game. (6.0)
- **Talking heads**: give any critter that talks one of the game's animated heads, chosen from pictures, with a background. (6.0)
- **Your own script lines**: run your own code when a reply is chosen or a line is spoken, typed in or loaded from a file. (6.0)
- **Test / Simulate**: talk through the conversation inside the editor, with a test character whose skills, stats, items and perks you set. It tells you why a reply is hidden, and you can start at any box.
- **Open the game's own dialogues**: load the talk of any character in the game, change it and write it back. What the editor cannot show stays as the game has it. (6.0)
- **Export and Add to the game...**: writes the script and the text the game needs. With sfall's script compiler it also makes the finished script. For a new conversation, one click adds it to the game's list and gives it to the NPC you selected.

### Quest editor
- **Pip-Boy quests**: add and edit the quests in the player's Pip-Boy: the place, the text, and the stages that show the quest and mark it as done. New quests get their own variable in the game's files.

### World map editor
- **Places on the world map**: see all Fallout 2 locations on the real world map, drag them to a new place, change their name, size and entrances, decide which ones the player knows from the start, and add new ones.

### Text files
- **Message editor**: edit the game's `.MSG` text files line by line, for any text in the game. Lines you do not change stay exactly as they were.

### Help and safety
- **Help (F1)**: a manual inside the program, with an index of 9 chapters, over 40 how-to pages and a search. **F1** opens the page about the tool you are using.
- **Tooltips**: hold the mouse over any button, tool, tab, switch or field to read what it does.
- **Undo and redo**: take back your last 40 steps on the map. The cave planner, the world map editor and the dialogue designer have their own undo.
- **Backups**: the first time the editor replaces a file of the game, it keeps the old one as `.bak`.

### Not ready yet
- **Select area**, tilesets, new pictures, new characters, cave modules, the free cave brush and the blockers of scenery are work in progress.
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

To reach the map from the world map in Fallout 2, pick a **Map music** in the **Map** tab: this adds the map to `data\maps.txt`. Then add it as an entrance in the world map editor. For Fallout 1, add it to `map.msg` yourself: the editor does not change that file.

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
2. Click **Test in Game**. The editor writes the map to `<game>\data\maps\<NAME>.MAP` (and `.edg` with Hi-Res Patch), sets `StartingMap` in `[Misc]` of `<game>\ddraw.ini` (and the start map in `data\config\game#patch.cfg` when the engine has that file), and starts the engine (`fallout2.exe` is preferred).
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
- The Play mode editor draws houses in 16 styles, at any size. Each style has only its own walls, corners, doors, windows, floor and roof. Add door copies a door with its doorframe, and Add window copies whole windows. The Play mode editor has a dark theme, all six tabs as tabs, a short game data line, and house pictures in the strip. The self test checks that every building style is found in the game, draws houses of each style in several sizes and looks for faults in them.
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
- The GUI test sends events to the window; it does not press real keys. The Delete key, the Dialogue tab and Test in Game were not tried in the GUI test. A map made with 0.6.2 (street, house, doors, ladder, cave, dialogue) was loaded and walked through by a script in Fallout 2 CE, also from an exported mod. It was not played by hand, and not tried in the original engine.
