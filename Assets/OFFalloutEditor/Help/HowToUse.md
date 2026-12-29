# Getting started

## What this tool does {intro}
**S.H.E.L.T.E.R.** (Scripted Hex Editor for Laying out Terrain, Encounters and Rooms) makes and changes maps for **Fallout 1** and **Fallout 2**. It reads the game's own files, shows the map with the real game art, and saves maps the game can load.

You can:
- paint the ground and roofs, and place walls, scenery, items and critters,
- draw whole houses and streets, print ruins, and plan caves built from pieces of the game's own caves,
- edit those cave pieces, or make your own,
- make a map playable: start point, exit grids, blockers,
- write NPC dialogues and Pip-Boy quests, and edit the world map,
- fill shops, plan random encounters, and give people a daily routine,
- test your map in the game with one click.

Run **SHELTER.exe**, or open any scene of the project in Unity and press **Play**: the editor fills the window by itself. Hold the mouse over any button to see a tooltip, and press **F1** at any time for the help page about what you are doing.

This is version **0.8.5.7**, **The Creator Update**.

New here? Click **Tutorial** on the start screen. Or read **Load the game folder**, then **The screen at a glance**.

## The start screen {start}
The editor opens with a start screen. It shows the version and the usual first steps:
- **Back to** your map: shows when the editor brought back a map you had not saved.
- **Continue project**: open your last project where its last session ended: the same maps with their zoom and place, the same screen and the same dialogue. The line below it says where you were.
- **Continue map**: open the map you worked on last, from a file or from the game.
- **New map**, **Open Map...** and **Open from Game...**: start an empty map, open a file, or open one of the game's maps.
- **Tutorial**: learn the editor in short lessons.
- **Start a new project...**: a form for a new project. **Open project...**: the list of your projects, with the settings of the open one below. A project has its own folder and can read assets from more than one source game folder.
- **World map**: change the places on the world map.
- **Choose the Fallout folder...**: shows while there is no game folder yet.
- **Options...** and **What's new...**: settings, and what each version brought.
- **Recover unsaved work**: shows when a copy could not be opened after a crash. Click it to see the copies, each with a small preview, then **Open this snapshot**. Its maps open in tabs of their own, and your other maps stay open.
- **Go to the editor**, or the **Esc** key: close the screen and start on an empty map.
- **Quit**: close the program.

Turn off **Show this screen at start** to go straight to the editor. To see it again, press **F1** and click **Start screen**.

## Tutorial {tutorial}
Learn the editor in short lessons. You work with the real editor, so what you make is yours to keep.
1. Click **Tutorial** on the start screen, or press **F1** and click **Tutorial**.
2. Click **Start** beside a lesson. The next one for you is lit up.
3. A strip at the bottom says what the step is for and lists every click in order. The names of buttons, tabs and fields are in colour. **Show me** opens the tool or screen for it; you do the step yourself.
4. When a step is done, the next one comes by itself. Steps that only explain something have **Next**.
5. A **yellow light** shows where to click next: a button, a field, a picture or the map. It goes on as you click, and the line it belongs to is lit too. **Scroll down** tells you that the place is further down.
6. The **checklist** at the top right shows all steps of the lesson and ticks them off. Click a step to go to it. Drag its title to move the list, and click **▼** to fold it or **▶** to open it again.

**The lessons:** your first map; change what is on the map; streets, walls and ruins; caves; exits, ladders and levels; three about dialogue (write one, moods and memory, put it in the game); quests and trade; bring the map to life; the world map; paint the world map; a map for random encounters; more to build with; a person from pictures or a 3D model; a talking head; your own items and looks; your own mod; total conversion project; working faster on the map; tools for stories; handy tools, such as history, move checks, replace, cache and error reports.

- A house, door, person, exit or ladder that you make before its step comes counts too.
- On screens that are full of lists the checklist is hidden; the strip stays.
- **Skip** goes on without doing the step. **Step back** shows the one before.
- **More about it** opens the help page of the lesson. **Lessons** goes back to the list.
- **Stop** closes the strip. What you made stays, and **Undo** still works.
- The list remembers which lessons you finished.
- The game only changes when a step saves something, and you click that yourself. To practise without that, skip the step.

## Load the game folder {gamefolder}
The editor needs the game's files to show the art and to know the objects.

1. Click **File** at the top, then **Options...**, and click **Choose the folder...** (or **Change folder...**).
2. Go to the folder that holds `master.dat` (for example `D:\Games\Fallout 2`). Click a folder to go into it, **Up** to go back, click a drive in the **Drives** row to switch drives, click a folder in the **Recent** row to open it again, use the arrow keys to move, Enter to open and Backspace to go up, or type the path and click **Go**.
3. Click **Use this folder**.

The editor remembers the folder. On the first start it also tries the usual places by itself. The first time, reading the prototypes takes a moment; after that the editor keeps them in a cache file and opens the same game folder faster. What it learns from the game maps (streets, road edges, ruins, caves, house styles, ground and encounter pieces) is kept there too. A change in the game folder or in a mod makes a new cache.
- Mods in `mods\mods_order.txt` are loaded too, in the game's order.
- Total conversions such as Fallout Nevada, Sonora or 1.5: Resurrection and the Megamod work too: choose the folder with their `master.dat`. It can also be a folder with that name, with the unpacked files in it. A mod that is started from its own folder and uses the `master.dat` of the game, such as Mutants Rising, works too: choose the folder of the mod.
- **Every other mod without a `master.dat`** opens too, for example Nevada Mod Extended or a download that holds only a `.dat` or a `mods` folder. Choose its folder, and the editor asks **Which game is this mod for?** The game that knows most of the mod's maps, scripts and dialogues is marked **(fits best)**. Click it, or **Another folder...** to look for a different one.
- The mod is then read over that game. Nothing is installed, the game is not changed, and what you save goes into the folder of the mod. The editor remembers the game. To pick another one, choose the mod's folder again.
- **Test in Game** cannot start such a mod, because it lies outside its game. Install it first, then open the folder of the game.
- You can also choose a folder inside a game, such as `mods` or `data`, or one above it: the editor finds the game. If there are several, it tells you their names.
- When you open a map that sits inside another game install (a mod folder, for example), the editor switches to that install by itself.

## The screen at a glance {screen}
- **Menus** (top): **File** opens, saves and closes maps, and has **Options...**. **Edit** has Undo, Redo, **History** and **Copy properties**. **View** has the zoom, the **Ruler** and the size of the text. **Create** lists everything you can make beside the map. **Help** has this window, the **Tutorial** and **What's new...**. Beside them stand **Save**, **Undo**, **Redo** and **Test in Game**.
- **Tools** (left): every tool with a picture, its name and its key.
- **Game data** (top right): the open game and its mods. Click it for the full list.
- **Settings** (right): the tabs **Tool**, **Objects**, **Map**, **Variables**, **Story** and **Check**. **Tool** shows only the settings of the tool you use. Drag the edge of the panel to make it wider. A section title with a **▼** can be clicked to fold that part; click it again (**▶**) to open it.
- **Map** (middle): the map itself. The row over it has a tab for each open map and the buttons for the **Elevation**. **Show** in its corner hides roofs and walls and shows grids and blockers.
- **Sprite strip** (bottom): the game's sprites, to pick what to place.
- **Status line** (bottom): what the last action did, or what the tool does. At its right stand the place of the mouse, the zoom and if the map is saved.

## The tools and their settings {tools}
The column at the left has every tool. Click one, or press the key beside its name. Its settings show in the **Tool** tab at the right.
- **Select**, **Select area**, **Place object**, **Delete**.
- **Floor**, **Roof**, **Ground** (a whole floor at once), **Fill**, **Fill selection**, **Erase**, **Road**, **Spray**.
- **Building**, **Wall**, **Door**, **Window**, **Basement**, **Upper floor**.
- **Cave**, **Street**, **Ruin**.
- **Entrance** (where the player starts), **Exit grid** (the way out), **Blocker**.

**More settings** at the end of the **Tool** tab holds what you seldom need. **How it works** explains the tool in full.

Characters, talking heads, the world map, encounters, caves, items, scenery and tilesets have screens of their own: see the **Create** menu.

## Move around the map {navigate}
- **Mouse wheel**: zoom in and out. The point under the mouse stays where it is.
- **Right drag**, **middle drag** or **Alt + left drag**: move the view.
- **Zoom +**, **Zoom -** and **Fit** in the **View** menu. **Fit** shows the whole map.
- **Copy properties** in the **Edit** menu (or **Ctrl+Shift+P**): click the source object, then the target object. It copies flags, light distance, light intensity and script only. The source stays selected until you choose the target.
- **Mini map** in the lower right corner of the map: the frame is the part you see. Click it to go there.
- **Ruler** in the **View** menu (or **Ctrl+Shift+R**): click two hexes to measure the distance.
- **Elevation**: maps have up to three levels (0, 1, 2). Pick the one you work on in the row over the map (**Elevation**).
- The yellow hexagon under the mouse is the hex your next click acts on.

## Undo, save and unsaved changes {undo}
- **Undo** (Ctrl+Z) and **Redo** (Ctrl+Y or Ctrl+Shift+Z) take back the last 200 steps. Undo also covers the Hi-Res map edges. One drag, one house or one typed value is one step. Each open map tab has its own steps. When the editor keeps an unsaved map tab for the next start, it also keeps its last 50 undo steps, and Undo works again when the map comes back.
- The **cave planner** and the **world map editor** have their own undo, with the same keys. A cave module you are editing has its own steps too; your map's steps come back when you close it.
- The status line says **Unsaved** when the map has changes.
- If Unity stops or closes with unsaved changes, the editor keeps a copy and opens it again next time. If that copy cannot be opened, for example because the game folder moved, it stays on disk and the editor says where. Choose the game folder again and the editor retries.
- **New**, **Open** and **Reload** ask first when a dialogue, the text lines, the quests or the world map have unsaved changes. Save those before you close: only the maps are kept for the next start, and the editor keeps each open tab that has unsaved changes.

## Map tabs {maptabs}
Several maps can be open at once. They show as tabs in the row over the map.
- **Open another map**: **New**, **Open Map...**, **Open from Game...** and a double click on an exit open the map in a new tab. The map on screen stays in its tab. An empty new map that was never changed makes room instead.
- **Switch**: click a tab. Each tab keeps its own map, file, view, elevation, selection, undo steps and unsaved state. A `*` after the name means unsaved changes.
- **Move a tab**: drag it left or right. It changes places with the tab you pass. The open map stays open.
- **Many tabs**: the bar shows as many tabs as fit. When there are more, click **<** and **>** to scroll, or **All** for a list of every open tab. When you switch to a map, its tab comes on screen.
- **Reopen**: click **Reopen** in the **File** menu (or press **Ctrl+Shift+T**) to open the last closed tab again, with its undo steps. The editor remembers the last ten closed tabs.
- **Save all**: click **Save all** in the **File** menu (or press **Ctrl+Shift+S**). The editor asks once, lists the unsaved maps and their files, and saves them. A map with errors is shown and nothing is saved.
- **Close all**: click **Close all** in the **File** menu. The editor asks once, names the maps with unsaved changes and starts a new empty map.
- **Close**: click the small **×** on the tab, or press the middle or right mouse button on it. The editor **always asks first**, also when the map is saved. The last tab starts a new empty map when it closes.
- **Go back to the map first**: a cave module is closed by **< Back**, not by the tabs. Close a module before you switch or close its tab.
- **Unsaved maps at the end**: when the editor closes, the question lists the tabs with unsaved changes, keeps every one and opens them again next time.

## Options {options}
Change how the editor looks and starts.

- **UI size**: drag the slider or click **-** / **+** to make all text, buttons and panels bigger or smaller, from 100% to 160%. The map stays sharp.
- **Show the start screen at start**: turn it off to go straight to the editor. Open the start screen again with the **Start screen** button.
- **Game folder**: shows the folder in use and has **Choose the folder...** or **Change folder...**. The game's maps and the world map need it.
- **Keybindings**: lists the keyboard shortcuts of the editor.

Open it from the **File** menu (**Options...**) or from the start screen.

## Keybindings {keybindings}
These keys work in the editor:
- **Ctrl+Z**: undo. **Ctrl+Y** or **Ctrl+Shift+Z**: redo.
- **Ctrl+C**: copy the area selection (Area tool). **Ctrl+V**: paste (when a copy exists; also the Area tool). **Ctrl+D**: duplicate the area selection (Area tool).
- **Delete**: delete the area selection (Area tool) or the selected object (Select tool). **Arrow keys**: move what is selected (Select and Area tool). **R**: turn the area selection (Area tool) or selected objects (Select tool); also rotates the object to place.
- **Ctrl+D** in Select: duplicate the selected object or selection. **Shift + click** in Select: add or remove an object; drag empty ground for a lasso.
- **Ctrl+Shift+T**: reopen the last closed tab. **Ctrl+Shift+S**: save all.
- **T**: test the map from the mouse hex. **F1**: help. **Ctrl+Q**: quit.

## What's new {whatsnew}
Every published version of the editor with what it brought. It is loaded from GitHub when you open it, so it needs the internet.

Click **What's new...** on the start screen. From the editor, click **Main menu** or press **F1** and click **Start screen**. **Reload** asks again.

# Open and save maps

## Make a new map {newmap}
1. In the **File** menu, under **New maps are for**, pick the game (**Fallout 1** or **Fallout 2**).
2. Click **New**. You get an empty map with elevation 0.
3. Give it a name in the **Map** tab (**Map name**, up to 8 letters and `.MAP`).
4. The panel **Fill the ground** opens at the right. Pick a ground and click **Fill**, or start drawing.

## Open a map from the game {opengame}
1. Click **Open from Game...**.
2. Type in the search box to find a map (for example `ARTEMPLE`).
3. Click a name once to see a picture of the whole map. Click it again, or click **Open**, to open it.

Game maps open as a copy: **Save As...** writes your edited copy, the game's files stay as they are.

## Open a map file {openfile}
1. Click **Open Map...**.
2. Go to the folder and click a `.MAP` or `.SAV` file once to see its picture. A `.SAV` belongs to a saved game: **Save** asks for a new `.MAP` file and leaves the `.SAV` alone.
3. Click it again, or click **Open**.

## Save your map {save}
- **Save** writes the map back to its file. **Save As...** writes it to a folder you choose. If the file is already there, the editor asks first and keeps the old one as `.bak`, `.bak.2` and so on (up to 5 copies).
- Before it writes, the editor shows what the save does: the files it writes (the map, the `.edg` edges with Hi-Res Patch, your mod), and what changed since the map was loaded or saved last: the header, the floor and roof squares of each elevation, objects added, removed or changed, and the map edges. Click **OK** to write, **Cancel** to stop. When nothing changed, it says so.
- With **Hi-Res Patch** on, a `.edg` file is written next to the map. Keep the two together.
- Errors (see **Check your map**) stop the save, so the game never gets a broken map.

To use the map in the game, save it into the game's `data\maps` folder. To reach it from the world map it also needs a line in `data\maps.txt` and a location (see **World map editor**).

## Check your map {check}
Open the **Check** tab. **Problems** lists what is wrong, as **Error**, **Warning** or **Note**. Problems of the same kind are one entry with a count.
- **Errors** stop saving. Fix them first: the message says what and where.
- **Warnings** are unusual things the game may still accept. **Notes** are normal on many maps.
- **Show** goes to the place, selects the object and marks its hex in red. With more than one place, **Show next** goes to one after the other, and **List** shows them all.
- **Fix** repairs a simple problem. The line at the bottom of the map says what changed, and one **Undo** takes it back.
- **Fix all simple problems** does all these repairs at once, also as one Undo step.
- **All maps of the game**, further down, repairs every map of the game folder: **Fix exit grids in all maps...**, **Fix critter HP in all maps...**, **Fix edges in all maps...** and **Fix start direction in all maps...**. **Preview all maps** lists the maps and writes nothing. **Fix all maps** asks first and keeps the old files. Maps with unsaved changes are left out: save them first.
- The list follows your changes. **Validate now** checks again.

**What is missing** gives hints, not errors: no music, no way off the map, ladders that lead nowhere, no floor under the player start, people without a script, empty containers and more. A button opens the tab or takes the tool that helps.

**Fix** on the hint about wide objects adds blockers on all elevations. **Fix all simple problems** leaves this out, because most maps of the game have some open scenery.

**Fix** on the hint about a strip of bare ground lays the floor of a house on under its back wall. Houses drawn with version 0.6.7.2 or older need it. Some houses of the game have such a strip on purpose, so this is left out of **Fix all simple problems** too.

It also walks the map from the player start, through doors, and warns when the start is blocked or no exit can be reached. Critters nobody can walk to are listed as a note: on many maps that is on purpose. Art past line 4096 of its list is a warning too, because maps cannot name it.

## Find text in dialogues, scripts and maps {findtext}
1. In the **Check** tab, click **Find text...**.
2. Type a word or a name under **Text to find** and pick **Look in**: **Dialogues**, **Scripts**, **Maps**, or a combined choice.
3. Click **Find now**. The list shows each line that has it: the file name, and for a dialogue the line number and the text.
4. Click the file name of a dialogue to open its text in the **Story** tab. Scripts are compiled, so a script match shows the words around the match. With **Maps**, click the map name to open the map and go to the object.

The search goes through every dialogue `.MSG` and script `.INT` of the open game folder and its mods, and through every map: its name, its map script and the names of the objects placed on it. It shows at most 200 lines. Type at least 2 characters.

**Replace words.** Type the new word at **Replace with**. Click **Preview replace** to see the files and count. If it is right, click **Replace all** and confirm. It changes only dialogue and text `.MSG` files. Old files stay as `.bak`, `.bak.2` and so on (up to 5 copies).

## Test your map in the game {testgame}
**Test in Game** writes your map into the game folder and starts Fallout 2 on it. It needs Fallout 2 with sfall. With Fallout 1 it writes the map as `V13ENT.MAP` and starts the program you chose. Click New Game to stand on it, and **Restore game files** to put the old map back. Test items and the start hex are not available for Fallout 1.

1. Fix all errors in the **Check** tab.
2. Click **Test in Game**.
3. The first time, the editor asks which program starts your game. Click it, such as `fallout2HR.exe`, and the test goes on. The editor remembers it for this game folder. You can change it in the **Check** tab, under **Test in Game**.
4. In the game's main menu click **New Game**. Your map loads instead of the first map.

**Start where you want.** Point at a hex on the map and press **T**: the game starts there. **Start where the map starts** in the **Check** tab forgets that hex.

**Start with what you need.** In the **Check** tab, under **Test in Game**, tick **Give the player things for the test**. Add items, skills, SPECIAL, experience, and quest stages or other global variables. This needs sfall's script compiler `sslc.exe`. The player gets them when the new game has begun; what the map did while it opened, such as placing people by quest stage, was before that.

When you are done testing, click **Restore game files (undo Test in Game)** in the **Check** tab. Until then the game starts on your map, also in a normal game. Maps you saved yourself after the test stay as you saved them.

# Paint the ground

## Paint floor and roof tiles {paint}
1. In the sprite strip click **Floors** (or **Roofs**) and click a tile. The editor switches to **Paint floor** (or **Paint roof**).
2. Click or drag on the map to paint.

- You can also type a tile number in the **Tool** tab, or search the **Tile palette** there.
- **No tile (1)** clears a square.
- Roofs hide what is under them, as in the game. Use the **Show** menu on the map (**Roofs**) to see inside.

## Fill the ground {groundfill}
Lays the floor of a whole elevation at once, so you do not start on an empty map. After **New** it is open already.
1. Click **Ground** in the tool column and pick a **Ground template**.
2. Click **Fill**.
3. Not what you want? Click **New seed**, move **Rough patches, %** or pick another template. The map changes at once. All of it is one **Undo** step. Any other change to the map ends this.

The templates:
- **Desert with rough patches**: lined-up sand with patches of stony ground, copied whole from the game's maps. The first time, the editor reads the game's maps (a few seconds). The same seed always gives the same ground.
- **Rough ground**, **Grass**, **Farm field**, **Asphalt**, **Sidewalk**, **Cave floor**, **Dark rock**, **Vault floor**, **Metal plates**, **Brown tiles**, **Black tiles**: one kind of floor everywhere.
- **Copy the ground of a game map...**: click a map in the list. You get its floor, each square in its own place, and nothing else.
- Your own have a star before their name. Type a **Template name** and click **Save this ground as a template** to keep the floor of the open map. **Rename template** and **Delete template** show when you pick it.

**Only where there is no floor** keeps the floor you have. Switch it off to replace all floor; the editor asks first. Roofs, walls, objects and people always stay.

- Desert and rough ground get broken edges where they meet a road or a sidewalk that was there. Other floors end in a straight line.
- The ready-made floors are also in the **Pattern** list of **Paint floor**, **Fill** and **Fill selection**, for a room or a yard.
- For a vault or a cave, fill with **Dark rock** first. Then lay the floor in the rooms.

## Fill, Fill selection and Erase {fill}
These are in the tool column at the left. Choose **Floor** or **Roof** under the tool.
- **Fill**: click a square; the area of the same tile around it gets the brush tile.
- **Fill selection**: drag a rectangle; all of it gets the brush tile.
- **Erase**: drag to clear squares. **Brush size** sets how wide the brush is.
- **Pattern**: lay a whole kind of floor, such as **Grass** or **Vault floor**, or a pattern of your own from **Tilesets...**. It always lines up.

Desert sand (tiles `edg5000` to `edg5007`) is one picture of 10 x 10 squares that repeats. With **Line up desert sand** on, painting and filling give each square the sand tile that belongs there, so no seams show. On a map whose picture is moved, the editor goes on with that place.

## Road brush {road}
Paints roads and yards in any direction. Every square gets the tile whose corners fit, so the edges are the broken edges of the game.
1. In the tool column at the left pick **Road** (Road brush).
2. The first time, click **Learn road edges from the game maps** (a few seconds).
3. Pick what to paint and the **Brush size**: **Asphalt road**, **Sidewalk**, **Dark earth** or **Rough ground**.
4. Drag on the map.

- Asphalt next to a sidewalk gets a curb between them.
- **Rough ground** over a road takes it away.
- The broken edges are for desert and rough ground. Other floors beside your stroke, such as grass, a cave or a house, stay as they are, so the edge there is hard.

## Draw street {street}
Draws a whole street like New Reno's: curbs on both sides, road with lane marks in the middle.
1. In the tool column at the left pick **Street** (Draw street). The first time, click **Learn streets from the game maps**.
2. Pick the kind of street: 3, 5 or 7 squares wide, with or without a yellow line, new or **worn by sand**.
3. Drag along a row or a column.

- Streets of any kind join where they cross or meet, also with the streets of the game's own maps. The curbs turn round the corner and the yellow line stops there.
- For a bend, start the second street on the end of the first one.
- An end in the desert gets a broken edge. On grass and other floors the edge is hard.
- A street covers what lies under it, also the floor of a house. Walls and objects stay.

# Place things

## The sprite strip {strip}
The strip under the map shows the game's real sprites.
- Click a category: **Walls**, **Scenery**, **Items**, **Critters**, **Floors**, **Roofs** or **Buildings**.
- Type in **Find** to filter by name or number.
- **<** and **>**, or the mouse wheel over the strip, show more. **2 rows** shows a bigger strip.
- Hover a sprite to see its name, and where it comes from.
- **From: all** splits the strip by where the pictures come from: the game itself, or one of your mods, with their number. Click it and choose one. It is there when the open game has mods or changed files.
- A small name in the corner of a picture says which mod added it. A map that uses such a piece needs that mod, so choose the game itself when your map shall work without mods.
- A piece of the game that a mod only gave another picture still counts as one of the game. Its hover text says who changed it.

## Place an object {place}
1. Click a sprite in the strip (or a prototype in the **Objects** tab). The editor switches to **Place object** and a see-through copy follows the mouse.
2. Press **R** (or **Rotate (R)**) to turn it.
3. Click a hex to place it. Keep clicking to place more.

Walls, wide scenery and containers get invisible blockers on the hexes they cover (see **Wall blockers**). Orange hexes under the mouse show where.

## Select and change an object {select}
- **Right click** (without dragging) switches to **Select**. With **Select**, a right click on an object opens its menu: **Edit**, **Contents**, **Place another**, **Copy its properties**, **Draw in front** and **Draw behind** (when another object stands on the same hex), **Duplicate**, **Turn** and **Delete**. A right click on empty ground goes back to your tool.
- **Arrow keys** move what is selected one hex, with its blockers. With a wall in it, it moves one square (two hexes), so that walls stay on their floor. **R** turns it.
- Click an object to select it. The **Objects** tab shows it: hex, direction, frame, light, script, the data of its type, and what it carries.
- The **Objects on this elevation** section lists the objects on the active elevation. Use **Find object**, **Object type** and **All elevations** to filter it. The selected object stays at the top. Click a row to select the object and move the map to it.
- Change any value there; the map changes at once. Only **Tile** waits: type the hex and press **Enter**, or click somewhere else.
- Moving an object takes its blockers along.
- **Shift + click** adds an object to the selection or removes it. Drag on empty ground for a lasso box; **Shift + drag** adds and **Ctrl + drag** removes. Drag a selected object to move the whole selection. Blockers go with the objects, and one Undo puts them back. **Ctrl+D** duplicates it, **Delete** deletes it, and **R** turns it.

## Work faster on the map {fastmap}
- **Q** picks what is under the mouse: the same object, turned the same way, or the floor tile where nothing stands. With the floor or roof tool it always picks the tile.
- **Recent**, the last tab of the pictures below the map, holds the last 24 things you placed or painted. Each game folder has its own.
- Hold the mouse over a picture and click the **star** in its corner. Pictures with a star stay in front under **Recent**. Click the star again to take it away. Houses have no star.
- **Right click** an object with the **Select** tool for its menu.
- Every tool has a key: **S** Select, **A** Select area, **P** Place object, **X** Delete, **F** Floor, **B** Building, **W** Wall, **D** Door, **N** Window, **V** Basement, **Y** Upper floor, **C** Cave, **E** Entrance, **G** Exit grids, **O** Roof, **L** Fill, **K** Fill selection, **Z** Erase, **H** Road, **J** Street, **U** Ruin, **I** Spray, **M** Blocker. The tooltip of a tool says its key too.
- **T** tests the map from the mouse, **R** turns, **Home** shows the whole map.

Keys work while you do not type in a field. Click the map first if a key does nothing.

## Select, move and copy an area {selectarea}
Move or copy a whole house, or any part of a map.
1. In the tool column at the left pick **Select area** and drag a box on the map. A yellow edge shows the box, blue hexes show what is in it.
2. **Shift + drag** adds another box. **Ctrl + drag** takes one away. A click beside the box, or **Esc**, lets go of it.
3. Choose what goes along: **Objects**, **Floor**, **Roof**. Blockers always go with their objects.

What you can do with it:
- **Move**: drag inside the box, or press the **arrow keys**. Quick key presses join into one Undo step.
- **Copy** (Ctrl+C) and **Paste** (Ctrl+V): a see-through copy follows the mouse. Click to put it down. It also works on another elevation, and in another map you open after it.
- **Duplicate** (Ctrl+D): a second one, without changing what you copied.
- **Turn** (R): people, scenery and items turn by 60 degrees around the middle. Walls, floors and roofs have one fixed picture in this game, so a house cannot turn.
- **Delete** (Delete key).

**Stamps** (same panel): a stamp is a saved part of a map, such as a house or a camp.
- Type a **Stamp name**, then click **Save as stamp**. The selection is saved with its floor, roof, objects, the items in them and their scripts.
- Click **Place** beside a stamp in the list: it follows the mouse, and a click puts it down, also after a new start and on any map of the same game format. **Esc** or a right click stops.
- The **×** beside a stamp removes it from the list. Maps that use it do not change. A stamp is a small `.map` file in `Stamps` in the editor's data folder.
- A stamp cannot be put down on a map of the other game format, or when the open game folder does not have its objects.
- **Stamp files...** opens the ready-made stamps of M.U.C.K. and Gecko: see **Ready-made stamps of M.U.C.K. and Gecko**.

**Good to know**
- With walls, floor or roof in it, a selection moves by whole squares. Loose objects move by one hex: switch off **Floor** to move furniture that way.
- The hole gets the ground around it when that is one tile or desert sand. Else it stays empty. **Leave floor behind** keeps the old floor.
- Plain ground at the edge of a building stays where it is, so no seams show at the new place. **Take the ground around it too** changes that.
- Red hexes show other objects under it. Nothing there is deleted. The ground comes back when you move on.
- A copy gets its own numbers and scripts, and the same items inside. Exit grids and doors keep their settings.
- The player start is never copied. It moves only with **Move the player start too**.
- After a move the editor says when exits, ladders or stairs of this map still lead to the old place.

## Moving critters {idle}
A critter on the map plays its standing animation every 2 to 5 seconds. A critter you just placed moves at once.
- Turn it off or on with **Idle** in the **Show** menu on the map, or **Show idle animation** in the **Map** tab. The editor remembers your choice.
- It is only for the eye: the map, **Undo** and the saved file do not change.
- These stand still: dead critters, critters fully hidden by a roof or a wall, and the few whose art has one picture.
- All critters stand still while you move the map, zoom or draw, and when the zoom is under 30%.
- The game moves one critter at a time, so there a critter waits longer.
- Scenery (fire, water, flags) and the small pictures in lists stay still.

## Delete objects {delete}
- Select an object and press **Delete** (with the mouse over the map), or click **Delete selected object** in the **Objects** tab.
- Or pick the **Delete object** tool and click objects.
- Deleting an object also deletes its script record, the items it carries and its invisible blockers.

## Containers and what is inside {containers}
Lockers, chests, desks and other containers hold items. Critters carry items too. In Fallout 2 this is all the loot there is: there are no separate loot tables.
1. With **Select**, **double-click** the container or critter on the map. The **Contents** window opens. It shows a picture of each item, how many there are, the weight and the value.
2. Type a new number to change a count. **Remove** takes an item out. **Add item**: type part of a name, set how many, click the item.
3. A bag or box inside has a button **Open**, to look into that one too.
4. Drag the window by its title. While it is open, a click on another container or critter shows that one. **×** or **Esc** closes it.

The **Objects** tab shows the same list for the selected object, and more: **Contents...** opens the window, **Sort inventory** puts the items in order and joins equal stacks, and **Move** puts items into another container.

To add a new container: **Objects** tab, **Storage container asset**, pick one and click **Add storage container to map**.

## Items and scenery of your own {protos}
Change anything about an item or a piece of scenery: name, description, pictures, price, damage, armor, light and more. Or make a new one from it.

To open the screen, use one of these in the **Objects** tab:
- Click a prototype in the list, then **Edit...** or **Duplicate...**.
- Select an object on the map, then **Edit its prototype...**.
- **Replace this prototype in this map...** changes every object on the open map that uses the selected prototype to another one you type. It asks first and can be undone.
- **Replace this prototype in all maps...** does the same on every map of the game folder. **Preview all maps** lists them and writes nothing. **Replace all maps** asks first; undo does not take it back, but old files are kept.
- Both must be of the same type, such as two walls. Place, script and inventory stay; look and values come from the new one.
- **Items and scenery...** opens the screen with its own list.

**Make a new one**
1. Click the thing that is most like it, then **Duplicate...**. To get a drug, duplicate a drug: the kind cannot change.
2. Give it a name and a description. Click **Make the copy...**.
3. The copy opens. Change its values, then click **Save to game...**.
4. Click **Place on map**. Or select a container on the map first and use **Put in the selected container**.

**Change one that exists**
- This changes it in the whole game. Click **Save to game...** when you are done. It asks first and names the files.
- Hold the mouse over a value to read what it does. **Choose...** opens a list on the right, for example with pictures.
- **Undo** and **Redo** work inside the screen. **Back to saved** drops your changes. **Restore the original** brings back the values of the game or the mod; save to write them.
- Objects on maps keep their own picture, light and flags. **Update the objects on this map** gives them the new ones. Pictures and light you set by hand stay. One **Undo** on the map takes it back.

**Good to know**
- Close the game before you save.
- The files go to your `data` folder, and old files there are kept as `.bak`, `.bak.2` and so on (up to 5 copies). The game uses them before the ones of a mod, also when a later version of that mod has newer ones.
- Players of your map need these files too. Put them inside a `.dat` in the `mods` folder: the game deletes loose item files that are not read-only.
- The game knows some things by their number, for example the Stimpak or the car's trunk. A copy does not get what only that number does.
- **Raw values** holds the numbers without a name. They stay as they are unless you change them.
- Fallout 1: you can look at everything, but not save.

## Use an item on scenery {useitem}
Make something happen when the player uses an item on an object: a rope on a well, a crowbar on a crate.
1. Select the object on the map. In the **Objects** tab click **Use an item on it...**.
2. Type part of the item's name and click it. Tick **The item is used up** if the player loses it.
3. Under **What happens** write what the player reads. Choose what the object does, where the player goes, and add more results under **Also**.
4. Click **Put it in the game**, then go back and save the map. The first time, choose sfall's **sslc.exe** on the left.

**A well to climb down**
1. First use: the rope. "You tie the rope to the well." The object **Shows another picture**, if it has one with a rope.
2. **Add a use**, choose **It with bare hands**, take the tick off **Works only once**, and pick **Only after: 1. Rope**.
3. The player **Goes to another map**, or to a hex on this map.

- Instead of an item you can choose a **skill**, such as Repair on a generator or Lockpick on a gate.
- An object that has a script already can keep it: tick **Keep what it did before**. It gets a copy of that script with your uses in front.
- **Only when** adds conditions, such as a quest stage. **Roll** adds a skill or SPECIAL roll; when it fails the item is kept.
- The first use in the list that fits is the one that happens.
- On another map the player arrives at its start.
- Bare hands need an object that **Can be used**. The screen tells you when it cannot, and what to do.
- To change it later, select the object and click **Use an item on it...** again.

## Fix-Boy recipes {fixboy}
Change what the player can craft. This is only for a game with the EcCo mod: the Fix-Boy is its crafting window (Ctrl+C in the game). Without it you do not see the button.

Click **Create** at the top, then **Fix-Boy recipes...**.

**Change a recipe**
1. Click it in the list on the left. **Find recipe** looks for an item or a name.
2. **Choose item...** picks what it makes, and **How many it makes** says how many.
3. Under **Components** and **Tools**, add items by name. Items joined by "or" replace each other: one of them is enough. Components are used up, tools are kept.
4. Under **Skills**, add a rule if the player must be good at something. The skills of one rule are added up.
5. Click **Save recipes**. They go into your open mod, or into the `data` folder.

**Make a new one**: click **New recipe**, or open one that is like it and click **Duplicate recipe**.

**Let an NPC teach a recipe**
1. In the recipe, type a name of exactly 8 letters in **Unlocked by variable**, for example `MY_SOUP1`.
2. In the dialogue designer, add the result **Set a shared value (sfall)** to a reply, with the same name and the value 1.

**Good to know**
- **Undo** and **Redo** work inside the screen. **Reload** drops your changes.
- What you do not change stays as it is in the file, also the notes.
- Start the game again, or load a saved game, to see the new recipes.
- **Export as a mod...** takes the recipes along. Players need the EcCo mod too.

## Perks {perks}
Change the perks of the game, and make new ones. Fallout 2 only.

Click **Create** at the top, then **Perks...**. The list on the left has your new perks, the perks the player can pick at a new level, and those only the game gives, such as addictions. A dot means that you or a mod changed it.

**Change a perk of the game**
1. Click it in the list. **Find perk** looks for a name or a number.
2. Change its texts, picture, level, ranks and what it needs. **At least 5** asks for 5 or more; **less than 5** asks for 4 or less.
3. What the perk does is part of the game's program and stays. You can add a change of one stat.
4. **Back to the original** throws your changes to this perk away.

To take a perk out of the game, set **Perk ranks** to 0.

**Make a new perk**
1. Click **New perk**, or open one that is like it and click **Copy as new perk**.
2. Give it a name, a text and a picture. **Add my own picture...** turns a PNG or JPG into one.
3. Under **Skills and variables it needs**, choose a skill or a **Global variable** of your story.
4. Under **What it does**, choose up to three stats and three skills, and how much each rank adds.
5. Click **Save perks**.

**Good to know**
- New perks need **sfall**, and only the player can have them. Fallout 2 CE shows only the changes to the perks of the game.
- The game does not read a perk file until `PerksFile` in `ddraw.ini` names one. The editor asks before it sets that, and keeps the old files as `.bak`.
- A new perk can do more with a script or a dialogue: a condition can ask whether the player has it, and a result can give it.
- In a project the file is saved in the project. Copy it into the game to play it.
- When a perk file changes a perk already, those changes are kept.
- **Export as a mod** does not take the perk file along. Give it to your players beside the mod.

## Give a critter its day {critterday}
Say where a critter is at which hour, let it walk rounds, and let it guard a place. You write no script.
1. Select the critter on the map. In the **Objects** tab click **Its day...**.
2. Click a part of the day and choose what it does from that hour on: stand in a place, walk a round, wander about, or be away.
3. Click **Choose on the map**, then click the hexes. A round takes every hex you click, in order; numbers show the way.
4. **Add a part of the day** for the next hour, such as sleeping at home from 22:00.
5. Tick **It guards a place** to let it warn the player who comes too near and attack after the last warning. Under it you can add conditions that let the player pass.
6. Click **Put it in the game**, then save the map. The first time, choose sfall's **sslc.exe**.

- A critter that has a script already keeps it: it gets a copy of that script with the day in front, so its dialogue stays.
- If the old script also makes it walk about, tick **Leave out how it moved before**. That also leaves out all the script did all the time, such as attacking on sight.
- To change it later, select the critter and click **Its day...** again.

# Buildings, ruins and caves

## Draw a building {building}
There are 16 styles, from shacks and adobe houses to vaults, Navarro, military bases and the Enclave. Each uses only the game's own pieces for that style.
1. In the sprite strip click **Buildings** (the first time it reads the game's maps for a few seconds).
2. Click a house style. The editor switches to **Draw building**.
3. Press on one corner of the map, drag to the opposite corner and let go.

The house gets the size of your box, in steps of two hexes, with floor and roof. It starts without doors and windows: add them with **Add door** and **Add window**.

**Join two buildings:** with **Merge overlapping buildings** on, draw a box over part of another building. The walls between them go, and floor and roof run on. This works with every style, also two different ones. A tent keeps its size and is opened where it meets the other building. In a yard closed by house walls, turn it off to draw a whole house instead of a room.
**Rooms:** a box drawn wholly inside a building is a room of it, with indoor walls.

**Houses side by side:** draw a box against the wall of a house and both share that wall. Its doors stay, and now lead from one to the other. Adobe houses have rounded walls and always stand alone.

**Roofs:** the old vault, Enclave, ship, steel and temple styles have no roof, because they have none in the game.

**Tents:** the last pictures in **Buildings** are tents from the game: **Hide tent** (Arroyo) and **Rag tent** (the Vault 15 town and the camps). 1 and 2 have the door on another side. Click a tent, then click the map. A tent has one size, keeps your ground, and has no doors or windows to add.

## Draw walls {walls}
**Draw wall** draws one straight wall at a time in the chosen house style. When your walls close a box, it becomes a whole house with corners, floor and roof.

1. Pick a house style in the sprite strip (**Buildings**), then pick **Wall** in the tool column at the left.
2. Drag along a row or a column of hexes. A yellow line shows the wall while you drag.
3. Draw the next wall from the end of the last one. Walls of any length work; walls that do not close a box stay as plain walls.

**Walls between rooms:** drag inside a house. The wall gets the indoor look of the style and joins the walls it meets. Then use **Add door** on it. A wall cannot end on a door or window: the status line tells you to move it.

## Add doors and windows {doors}
- **Add door**: click a straight part of a house wall. A door with its frame is copied from a building of the same style in the game, never from another style.
- **Add window**: click a straight part of a wall. A whole window is copied. It never adds a door, and it never covers a door; click further from a door if the editor says it is too close.
- The game has no picture of some doors and windows. The ship and steel styles and the temple have no windows, and the temple has doors only on the left and right. The status line tells you, and which sides do have them.

## Add a basement or an upper floor {floors}
Give a house another floor with one click. The new room has the size of the house and lies on another elevation at the same place.
1. In the tool column at the left pick **Basement** or **Upper floor**.
2. Hold the mouse over a house. A yellow line shows how large the new floor gets.
3. Click free floor in one of its rooms. The stairs or the ladder come into that room.

The editor shows you the new floor. To go back, double click the stairs or the ladder with **Select**, or choose the level at **Elevation** over the map. One Undo takes the whole floor away.

- **Basements** lie in dark rock, as in the game. Under town houses they have brick walls. Vaults, bases, ships and your own tilesets keep their walls.
- **Upper floors** lie in the black, with the floor of the house.
- Large rooms get stairs and small or full rooms a ladder. The editor picks a place where the player can walk up to it and where nothing is shut off.
- The new floor is one empty room with lights. Part it with **Wall**, add doors with **Door**, and furnish it.
- Several houses can have their basements on the same level. A map has three levels, so a house can have a basement and an upper floor, or two floors above each other.
- Two houses that were joined into another shape than a box get the largest box that fits.
- If the room is too full, clear some floor or click another room. Tents and ruins cannot get another floor. A gap in the walls has to be closed first, with a wall or a door.

## Ready-made stamps of M.U.C.K. and Gecko {stampfiles}
M.U.C.K. and Gecko are two other map editors. They come with ready-made buildings, ruins, junkyards and graveyards, cut from the maps of Fallout 1, Fallout 2 and total conversions. SHELTER reads these files, and stamps that you made there yourself.
1. Click **Stamp files...** in the **Create** menu, or under **Stamps** when you use **Select area**.
2. The first time, click **Choose stamps folder...** and pick the folder of M.U.C.K. or the folder `stamps` in it. The editor remembers it.
3. On the left, click a game and then a kind, such as **Buildings/Tents**. **Find a stamp** looks for a part of the name.
4. Click a picture. The stamp hangs on the mouse, and a click on the map puts it down. **Esc** or a right click stops.

- The pictures show the rooms without their roof. The roof comes along when you put the stamp down.
- **Stamps of other games**: a stamp holds only the numbers of its pieces, and each game has other pieces under the same numbers. The editor compares the stamps with the maps they were cut from. Click a set that was made for another game, and it asks where that game is. Click a stamp then, and it says what your game needs for it: **Add its tiles** brings along all new pieces and tiles, **Use the closest tiles of my game** only the pieces. Close the game first.
- Containers are empty, and there are no people. Stairs and ladders lead nowhere until you link them.
- Junkyards, graveyards and ruins have no floor of their own, so your ground stays.
- To keep one with your changes, select it with **Select area** and click **Save as stamp**.
- The files are only read. They name the people who made the maps: keep that credit when you share a map with them.

## Pieces from other games {pieces}
Copy walls, scenery, containers and floor tiles of another Fallout game or total conversion into your own.
1. Close the game. Click **Create** at the top, then **Pieces from other games...**.
2. Click **Choose other game...** and choose the folder of the other game. It is only read.
3. Choose a kind on the left. **Find a piece** looks for a part of the name.
4. Click the pictures you want, of as many kinds as you like. **Choose none** starts again.
5. Click **Add to my game...**, then **OK**. The first piece hangs on the mouse; all of them are in front under **Recent** below the map.

- **Only what my game does not have** hides the pictures that your game has already. The editor compares the pictures themselves, not their names.
- The pieces go to the end of the lists of your game or open mod, so none of your numbers changes.
- A script stays behind, because its number means another one in your game. Critters, weapons and other items cannot come along.
- A game has room for 4,096 floor and roof tiles. The editor says how many more fit.
- The pictures belong to the people who made the other game. Ask them, or at least name them, when you share your mod.

## New scenery {newscenery}
Make a piece of scenery from a picture of your own, or from an object of the game.
1. For a copy, first click the object in the strip below the map. Then click **Create** and **New scenery...**.
2. Click **Open picture...** for a PNG or JPG, or **Copy chosen object**.
3. Type its name and description. Set **Size, %**, and tick **Mirror** to turn it round. The person beside it shows how large it is.
4. **Take away the background** makes one colour see-through, the one at the corner. **How near the colour** takes more or less of it.
5. **Move right** and **Move down** set where it stands: the yellow hex is its place.
6. Choose if it **Blocks the way**, if **Shots pass over it**, and if it **Lies flat on the ground**, like a carpet.
7. Click **Add to the game and place...**, then **OK**, and click the map.

- The picture gets the 256 colours of the game. It has one side and does not move.
- To change its values later, use **Items and scenery...**.

## The main menu of your mod {menuart}
Puts your own picture behind the main menu of the game or mod.
1. Click **Create** at the top, then **Main menu art...**. You see the menu the game has now.
2. Click **Choose picture...** and pick a PNG or JPG. 1280 x 960 or more looks best.
3. Drag **Zoom %**, **Left to right** and **Top to bottom** until the right part shows. Nothing important should lie under the buttons.
4. Look at both views: **Normal** is the game itself, **Hi-Res Patch** is the larger picture that the patch uses.
5. Click **Put it in the game...**, then **OK**.

- **Two pictures**: with the Hi-Res Patch the game shows `hr_mainmenu.frm`, without it `mainmenu.frm`. The editor writes both into `art\intrface` of your game or mod folder.
- **Plates behind the buttons**: the normal picture needs the metal plates painted in. The editor takes them from your own game. The patch adds its own, so the large picture has none.
- **Mix the colours**: the game has only 228 steady colours. Mixing dots of two colours keeps a sky smooth. Turn it off for drawings with flat colours.
- **Wide picture for the Hi-Res Patch** makes the large one 1280 x 720 instead of 1280 x 960.
- **Take it out again...** brings the old menu back. It only touches pictures that this editor wrote.
- If a mod with its own menu stands above your folder, the editor tells you that your picture is hidden.
- In `f2_res.ini` the patch can be told to stretch the picture (`MAIN_MENU_SIZE`) or to use the normal one (`USE_HIRES_IMAGES=0`).

## Your own tilesets {tilesets}
A tileset is your own choice of sprites for a drawing tool. Click **Create** at the top, then **Tilesets...**, then make a new one:
- **Building**: walls, corners, doors, windows, floor and roof. Start with **Copy this style** and change what you want.
- **Floor**: a block of floor or roof tiles that repeats.
- **Road**: a road with its curbs. Start with **Copy this street**.
- **Cave**: a cave of the game with other sprites, or the cave on your open map.

1. Click a slot, then click a sprite in the list on the right. The picture shows the result at once.
2. Click **Draw with it**. It saves the tileset and picks it in its tool. Your tilesets have a star before their name.
3. **Save a copy...** makes a `.tileset` file for other people. They use **Load a file...**.

**New pictures:** **New pictures...** adds PNG or FRM pictures that the game does not have. Give each a name and pick a sprite it works like, then click **Add them to the game...**. It writes into your game folder and keeps the old lists as `.bak`, `.bak.2` and so on (up to 5 copies). Players of your map need these files too.

## Characters {characters}
Fallout 2 only. Adds your own critters to the game, with your own pictures, and changes the ones you made before. Click **Characters...** in the **Create** menu. You also find it in the **Objects** tab, in the **Create** menu, and in the sprite strip under **Critters**.

On the left, **Your characters** lists all you saved: click one to go on with it. Under **Make a new one** choose how to start:
- **From a 3D model...**: the editor makes every move by itself. See **Characters from a 3D model**.
- **From sprite sheets...**: a PNG with the standing pose. This is the only move you must have, and one single picture is enough.
- **From FRM files...**: a folder with ready files. Choose the one that ends with **AA.FRM**; the others beside it come along, with weapons too.

**1. Cut the sheet.** The editor looks at your picture and finds the rows, the frames, the background, the size and the foot point by itself. The boxes show what it found. If the picture holds several moves, click **Mark a part** and drag a box over the ones of this move. Is something wrong? Choose which row or column shows which direction, set the number of **Frames** and click **Fit cells to the picture**. **Find rows and frames** looks again. Then drag the red cross to the ground between the feet: that point stands on the middle of the hex. People of the game are about 65 pixels high; change the **Scale** if yours is not.

**2. Add more moves.** Click **PNG...** beside a move. The list says what each move is:
- **yours**: your pictures.
- **made**: the editor made it from your standing pose, because the game needs it. For example, a fall is the figure tipping over.
- **borrowed**: pictures of a critter of the game. Choose it with **Borrow from**, then tick **borrow**.
- **MISSING**: you must add it.

**3. Look at it.** The preview shows the move as in the game, beside a critter of the game. For walking, turn on **Walk on hexes** and change **Step length** until the feet stop sliding.

**4. Say who it is.** Give it a name and choose the critter it **fights and behaves like**. It gets the same strength, skills and team. It has no script, unless you tick **Keep its script too**. **Man** and **Woman** get the fighting sounds of the game, and a **Creature** those of the critter it copies. Under **Sounds** you can choose any other critter. The picture for aimed shots is drawn from the standing pose, unless you give one of 170 x 225 pixels.

**5. Put it in the game.** Close the game, then click **Add to the game...**. It says what it writes and asks first. Then the character is picked: click the map to place it.

**Good to know:**
- Without weapon pictures a character fights with bare hands. The game does not let it take out a weapon.
- Change it later and click **Update in the game...**. Maps that use it stay right.
- It cannot be taken out of the game here. Its old lists are kept as `.bak`, `.bak.2` and so on (up to 5 copies).
- Players of your map need its files too. The message at the end lists them.
- **Save a copy...** makes a `.character` file with the pictures, for other people.

## Characters from a 3D model {models3d}
Fallout 2 only. Give the editor a 3D model of a person, and it draws all moves of a Fallout critter from it: standing, walking, running, fighting, falling, getting up, and a whole set for each weapon. You need no Blender and no animations.

It works for people and for anything with a head, two arms and two legs. Animals and other creatures cannot be made this way yet.

1. Click **Characters...** in the **Create** menu. On the left click **From a 3D model...** and choose a **.glb**, **.fbx** or **.obj** file. No model yet? Click one of the nine people under **3D models to practise with**, **From a ready person...**, or **From the example body**. **Save these models as files...** writes the nine people as `.glb` files, so you can also change them in another program.
2. **How it stands.** In the left picture the model has to look at you, with its feet down. The editor puts most models right by itself. If it did not, click **Turn it**, or tick **It lies down**, until it does. Upside down? Tick **It stands on its head**. If the editor says that a model does not stand though it does, click **It does stand**.
3. **Its joints.** When the model has a skeleton the editor knows, there is nothing to do. If not, the editor looks for the joints. Drag each dot that is wrong to the middle of its joint, in both pictures. **Find the joints again** forgets what you dragged.
4. **Its build.** Click **Strong**, **Heavy** or **Thin**, or **Change each part...** for sliders from head to legs. **As the model is** goes back.
5. **How it looks.** Click **Match the game's colours**: the editor sets the light and the colours as in the game. Then compare it with the person of the game at the right. Change **Height, pixels**, **Brightness, %**, **Contrast, %** and **Colour, %**.
6. **How it moves.** Choose **Like a man**, **Like a woman** or **Other**.
7. **Weapons it can use.** Tick the weapons. Each one needs a set of moves of its own.
8. Look at some moves at the right: click **Walk**, **Punch** or **Next move**, and turn it with **< Turn** and **Turn >**. **All six sides** shows all of them at once.
9. Click **Make the moves**. This takes a few seconds, or longer for a large model. Then you are back on the character: say who it is and click **Add to the game...**.

**Good to know:**
- **.glb** is the usual file of 3D programs and of sites with free models. Look at the license of a model before you share your mod.
- Drag beside the dots to turn the body in the left picture. **Back to the front** turns it back.
- The best models stand with their arms held away from the body.
- Arms or legs bend in a wrong way? Tick **Attach the body anew**, then look at the joints.
- Click **Change the 3D model...** later to change something and make the moves again. Moves you added yourself as PNG stay.
- The weapons look like those of the game. They are the same for all characters.
- The bloody deaths are not made. The game shows a plain fall instead.
- The moves of the man and the woman come from FOnline 3D, used with permission, through M.U.C.K. by HogLord. The weapons come from FOnline 3D, Classic Fallout Weapons Remastered and HogLord. The others come from Mesh2Motion (CC0).

## Wall blockers {blockers}
Every wall blocks its own hex, so a row of walls side by side needs no blockers. Pale orange hexes show this while you use the blocker tool or **Wall blockers** in the **Show** menu. Wide walls also cover other hexes: the editor adds blockers there, and in a gap of one hex to the next wall.

In the game, a wall, a table or a car blocks only one hex, however wide its picture is. A container (locker, desk, bookcase) blocks none. The other hexes need invisible blockers, or people walk through.
- With **Wall blockers** on (in the sprite strip), the editor adds them when you place a wall, wide scenery or a container. Orange hexes show them before you click.
- The places come from the original maps. For pictures those maps hardly use, the editor looks at the shape of the picture. Things the game leaves open, like trees, street lights and columns, get none.
- Blockers never go on the start hex, doors, stairs, exit grids, people or items, and never close the last way to them.
- Moving or deleting an object takes its blockers along. The line under the map says how many. A blocker that another object needs stays.
- Sometimes it says that it **left** some blockers. They were there before the object and may close a gap. Remove them by hand if you do not need them.
- **Wall blockers** in the **Show** menu on the map shows all of them in orange.

**By hand:** in the tool column pick **Blocker** (Wall blocker). **Add** blocks hexes, **Remove** frees them. Click, or drag to do every hex on the way. The status line says how many changed, or that they were blocked already. The hex of a wall cannot be freed: delete the wall.

**A whole map:** with the **Wall blocker** tool, click **Block all scenery here**. It adds the missing blockers on the open elevation and asks first. Objects whose blockers would cut off a part of the map stay open; the question says how many. The game leaves some furniture open on purpose, so walk through the map after this.

## Spray brush {spray}
Scatters plants, stones or trash by chance, so that the ground looks natural.
1. In the tool column at the left pick **Spray**. Key: **I**.
2. Click the button with the name of the mix to choose one: desert plants, small stones, rocks, weeds, dirt, trash, bones or toxic goo.
3. Set **Brush size (hexes)** and **Amount, %**.
4. Hold the left mouse button and drag over the map.

- **My own mix**: click pictures of scenery in the strip below the map to put them into it. Click one in the panel to take it out.
- **Not under roofs** keeps it out of houses.
- **Take away** removes the scenery of the mix under the brush, and nothing else.
- One stroke is one **Undo** step. A hex with something on it stays as it is.

## Print ruin {ruin}
Places a piece of a ruined building copied from the city encounter maps: broken walls, rubble, weeds and sidewalk. Its floor gets broken edges where it meets your ground.
1. In the tool column at the left pick **Ruin** (Print ruin). The first time, click **Learn ruins from the city maps**.
2. Click a picture in the list under the tool, then click the map. A yellow outline shows where it goes.
3. Turn on **Random piece after each click** for a different ruin every time.

Place ruins along a street: the sidewalks join. The ruin's own floor covers what is under it, also road. On grass and other floors it ends in a straight line. A ruin keeps its blockers. It never puts a wall on a wall, and near the edge of the map it moves inside.

## Cave brush {cavebrush}
Paint a cave straight onto the map. For a whole planned cave with entrances, use the **Cave planner**.
1. In the tool column at the left pick **Cave**. The first time, click **Learn caves from the game maps (a few seconds)**.
2. Choose the cave style and the **Brush size**. The narrowest passage is 5 squares wide: less has no room for the cliffs.
3. Drag on the map. When you let go, rock, cliffs, boulders and blockers form round the floor.
4. Paint again to widen the cave. Strokes that touch become one cave.

- The rest of the map stays as it is. Keep about 4 squares free round the cave for its rock.
- **Start a new cave** makes the next stroke a cave of its own.
- The brush makes no way out: add a ladder or an exit grid, and set the player start with **Entrance**.
- Each stroke is one **Undo** step.

## Cave planner {caveplanner}
Plan a cave from above, then let the editor build it in the style of a cave from the game (the caves under Arroyo, the cave encounters, the Abbey, the Vault 13 entrance and more).
1. Click **Create** at the top, then **Cave planner...**. A top view of the map opens. Each small grid cell is 5 x 5 floor squares; the stronger lines mark blocks of 2 x 2 cells.
2. With the **Floor** brush, paint the rooms and tunnels where people walk. **Size** (1 to 4 cells) sets the brush: 1 makes a narrow tunnel, 2 a wide one. A light square shows what the brush will fill. Right click erases.
3. In the **Entrance** list on the right, pick one of 20: 17 cave mouths, each with a picture of how it looks in the game and the way the cave goes from it, and a **Ladder down**, a **Ladder up** and **Stairs**, which fit in any room. Then click the grid: a green preview follows the mouse and shows where it opens. Click to place it. A cave mouth goes to the outer edge of the cave by itself, on the side it opens to, because it leads out of the map. When you paint floor behind it later, it moves further out. A cave needs at least one entrance; right click on one removes it. The player starts near an entrance.
4. Pick the **Cave style** on the right. **Seed** gives a different cave from the same plan.
5. Click **Generate cave** and confirm. The whole active elevation becomes rock, and the painted floor opens up.

**Cave walls** on the right says how:
- **Cliff line** (the usual choice): one unbroken cliff goes round the floor. The editor learned from the original caves which cliff piece follows which, so there are no seams. Corners get round and the sides a little uneven. Boulders stand where the originals have them, and never close a way.
- **Cave modules**: every block of 10 x 10 squares gets the shape, the floor and the things of a piece cut from an original cave (see **Edit cave modules**). The cliffs round it are one line, as with **Cliff line**. Use it for more varied rooms, or for modules of your own.

With **Cliff line**, every painted cell can be reached on foot. **Cave modules** follows the shape of its pieces, so the edge of a room can be a little inside or outside of what you painted. The player cannot walk into the rock. An entrance that does not touch the floor gets a passage to it. With **Cliff line**, the cliffs of an entrance are drawn with the rest of the cave, so it can look different from its picture; its exit grids stay in place. Caves have no sky.

Behind a cave mouth the map ends in a straight black edge, as in the game's own caves (some mods, such as Mutants Rising, do not have the black pieces; there the map just ends): the passage leads off the map there, and the exit grids lie across its whole width. When there is floor behind a mouth and no room to move it, **Check** says so. Erase that floor, or pick an entrance that opens to another side.

Entrances with **desert sand** bring their own passage: the green part of the preview. They stand beside your floor, so nothing you painted is lost. The sand ends inside the passage, at a clean edge of tiles from the game.

Exit grids lead to the world map until you change them. A ladder or stairs lead nowhere yet: after Generate, select it with **Select**, open the **Objects** tab and click **Pick on the map...** (see **Connect ladders, stairs and exits**). Or type the numbers under **Type data**: **Leads to hex**, **Leads to level** and **Arrives facing** say where the player arrives. **Destination map** 0 means this map; another number is a map of the game's list. **Make the way back** puts a second ladder at the other end.

**Undo plan** and **Redo plan** (or **Ctrl+Z** and **Ctrl+Y**) take back brush strokes, entrances and Clear plan. Critters and items on the elevation stay. After Generate, the map's **Undo** takes the whole cave back. The **Check** list on the right says what is missing, and warns about floor that cannot reach an entrance.

## Encounter planner {encounterplanner}
Make a new map for random encounters. It is put together from whole pieces of the encounter maps of your game: the border with its exits, sand with grass, forest, and lots, such as a tent with everything round it. Only for Fallout 2.
1. Click **Create** at the top, then **Encounter planner...**. The first time, the editor reads the encounter maps for a few seconds.
2. On the right, choose the **Terrain**: desert, mountain, ocean (the coast) or city. **Frame of** is the map that gives the border and, on coast and mountain, the shore or the cliff. **Any** takes one of them.
3. Set how many **Lots** and **Small things** there are, how much **Forest** and how much **Rough ground**. A city also has **Streets** and **Ruins**. The picture is the real map and changes at once. **New plan** gives another one with the same settings.
4. Change it by hand:
- **Move**: drag a lot or a small thing. Green fits, red does not, and the line at the bottom says why. Drag the green mark to move the player's start. Right click takes a lot away.
- **Place**: pick a picture under **Kind of lot**, then click the map, as often as you like. **Deselect**, a right click, **Esc** or a second click on the picture lets go of it. People are let go in the same way.
- **Forest** and **Clear forest**: paint with the mouse. **Size** sets the brush.
- **Undo plan** and **Redo plan** (or **Ctrl+Z** and **Ctrl+Y**) take changes back.
- **Look closer**: the mouse wheel zooms at the mouse, or use **Zoom -** and **Zoom +**. Drag with the middle button to move the view; with **Move** you can also drag empty ground. **Fit** shows the whole map again.
5. Type a **New map name** and click **Make this map**. The map opens in the editor, and all tools work on it.

After a change by hand, the settings wait until you click **Plan again with these settings**, so your work is not lost.

**Enemies**
Click **Enemies** at the top of the right side. There are two ways, and you can use both.
- **The game brings a group**: click **Add a group** and choose who, how many, what they do, the chance and the level of the player. Each time the game puts them near the player, a little different. **Player reads** is what the game says after "You encounter:". **Edit...** shows who is in the group, and **New group...** makes one of your own; each critter gets the script it usually has in the game, so it knows how to fight.
- **Pick areas on the world map...**: click or drag over the squares where it can happen, then **Done**. The other encounters there stay. The panel says how likely yours is.
- **Put them on the map yourself**: choose a group, click a picture, then the map. They always stand there, with the weapons and the behaviour of their group. Drag them with **Move**; a right click takes them away.

**Put it in the game**
1. Click **Make this map**, then **Save**. The map must be in the game folder or in your open mod.
2. In the **Map** tab, under **Random encounters**, click **Add this encounter to the game**. The map is saved once more by itself, because it has a number of its own now.
3. Start a new game and travel through your areas.

**Change...** and **Take out** change the encounter later. **New encounter on this map...** adds one more, also on a map you drew yourself.

Without enemies of its own, a map can still be used by the game: choose the **Terrain** and click **Add to random encounters**. Then the player can meet any group of that land there. The game has room for 20 maps of each land. **Take out of random encounters** ends it.

The editor also writes down up to six good places where the player can appear: open ground with a way to the exits. As with all encounters, the game does not keep the map after the player leaves.

## Edit cave modules {cavemodules}
With **Cave walls** set to **Cave modules**, the pieces Generate cave builds from can be changed, hidden or added to.
1. In the cave planner, click **Cave modules...**. Every module of the cave style is shown with a picture. **Show** picks a kind: rooms, tunnels, dead ends, junctions, your own (**Mine**) or hidden ones.
2. Click a module, then **Edit module** (or double click it). It opens as a small map, and all the tools of the editor work on it. **Edit a copy** starts a new module from it, and **New module** starts from plain floor.
3. The yellow frame is the 10 x 10 squares that fill one block of the grid (2 x 2 cells). The floor inside must reach the edge of the frame on at least one side: that is where the module opens. Each side can have one opening, at least 3 squares wide. Openings in the middle of a side join tunnels; floor that reaches a corner makes a part of a room. The 2 squares of rock around the frame are used where the cave ends.
4. The line under the top bar says what the module is right now ("Reads as Tunnel: top, bottom"), or what is missing. If it reads the wrong side of a wall as the floor, use **Set entrance** on the real floor.
5. Click **Save module**, then **Back to modules**. Your own map comes back exactly as you left it.

Walls, scenery and floor tiles are copied with a module; people, items and exit grids are not. **Do not use** hides a module, **Restore original** goes back to the piece of the original cave, and **Delete module** removes one you made. Modules are kept on this computer, for each game folder on its own. The game files and caves already made do not change.

# Make the map playable

## The player start {entrance}
Every map needs a place where the player appears.
- Pick **Entrance** in the tool column at the left and click a hex, or type **Entering tile**, **elevation** and **rotation** in the **Map** tab.
- The green marker shows it.

## Exit grids {exits}
Exit grids take the player to another map, or to the world map.
1. Pick **Exit grid** in the tool column at the left.
2. Set where they lead: click **Pick on the map...** and click the place, or type **Map** (-2 is the world map), **Hex**, **Elevation** and **Rotation**.
3. Drag along a row or a column of hexes.

- **Exit grids** in the **Show** menu shows them in green.
- **Double click** an exit grid to open the map it leads to.
- To change exit grids that lie there already, see **Connect ladders, stairs and exits**.

## Connect ladders, stairs and exits {connect}
Choose by clicking where a ladder, stairs or exit grid lead. No numbers to type.
1. Pick **Select** and click the ladder, stairs or exit grid. Open the **Objects** tab. Under **Type data** a line says where it leads now, for example "Leads to KLATOXCV.MAP, hex 20100, elevation 0."
2. Click **Pick on the map...**. A full screen opens.
3. On the right, pick the map: **This map**, or another map of the game (**Search** finds it by name). An exit grid can also lead to the **World map**.
4. Pick the elevation, then click the hex where the player arrives. The arrows (or **R**) turn the player. A warning shows when the hex is blocked or lies under an exit grid.
5. Click **Done**. One **Undo** takes it all back. **< Back** changes nothing.

- **All ... exit grids that touch**: the whole group gets the same target. Turn it off to change only one.
- **Make the way back** (same map only): puts a matching ladder, stairs or a line of exit grids beside the arrival, leading back here. A ladder that stands there and leads nowhere is used first. If there is a way back already, nothing is added.
- **Another map** is never changed from here. Save your map, then click **Open that map there** in the **Objects** tab and set the way back in that map.
- A map without a number in the game's list cannot be a target. Open it and pick its **Map music** in the **Map** tab: that adds it to the list. Map 0 cannot be a target either: the game reads 0 as "no map".
- A ladder of a Fallout 1 map always stays on its own map.
- **Double click** a ladder, stairs or an exit grid on the map to go where it leads.

## Scroll blockers and edges {scroll}
- **Scroll blockers** stop the screen from scrolling past the map. **Scroll blockers** in the **Show** menu shows them in red.
- With **Hi-Res Patch** on, the **Map** tab has the map's edges for each elevation; **Reset edges to full map** sets them to the whole map.

## Elevations {elevations}
A map can have three levels, for example a house's ground floor and upstairs, or a cave below.
- Turn levels on and off in the **Map** tab (**Elevation 0/1/2 present**).
- Pick the level you work on in the row over the map (**Elevation**).
- A house gets a basement or an upper floor with one click: see **Add a basement or an upper floor**.
- Stairs and ladders between levels are objects. **Connect ladders, stairs and exits** shows how to set where they lead.

## The music of a map {music}
Fallout 2 only. In the first Fallout the music is fixed inside the program.
1. Load the game folder and open your map.
2. In the **Map** tab, under **Music**, click the name beside **Map music** and pick another. **(no music)** makes the map silent.

The game keeps this in its own list of maps, the file `data\maps.txt`, and not in the map. The editor changes that one line at once, and keeps copies of the first file (`maps.txt.bak`, `maps.txt.bak.2` and so on, up to 5 copies). A map with a new name is not in the list yet: the editor offers to add it, and gives the map its number. Save the map after that.

For music of your own, put an `.acm` file in the game's `sound\music` folder, with a name of 8 letters or less. **(no file)** beside a name means the game cannot find that music.

## Scripts and variables {scripts}
- **Map script index** (Map tab) is the map's own script, by its line in `scripts.lst`. 0 means none.
- Select an object to give it a script (**Objects** tab, **Script**).
- The **Variables** tab lists the map's global and local variables.

# Story tools

## Dialogue designer {dialogue}
Write a conversation with an NPC as a graph.
1. **Story** tab, **Open story editor**. The top bar has two views: **Dialogues** and **Quests**.
2. Each box is something the NPC says, with the player's replies under it. Drag from a reply's dot to a box to say where it goes. Double click empty space to add a box.
3. Click a reply to set **Shown only when** (skills, stats, items, perks, variables, quests...), **When chosen** (give items, set variables, give XP, barter, combat...) and a **Roll**.
4. **Save** keeps it as a file you can open again.

- **Delete a box**: click the **x** on its title, or click it and press **Delete**.
- **Change the order of replies**: drag a reply up or down in its box, or use **Up** and **Down** in the side panel.
- **Undo** and **Redo** (**Ctrl+Z**, **Ctrl+Y**) take back and redo changes.
- **The panel on the right** has four tabs. **Node**: the box you clicked. **Dialogue**: its name, which box opens it, and when the NPC stops talking. **NPC**: talking head, shop, delivery quest and follower. **In the game**: adding it to the game, the compiler and the problems.
- **Start from a template**: in the **File** menu, **Greeting**, **Shop**, **Quest giver** and **Follower** make a ready talk. **Follower** adds "Come with me." and the boxes to wait, keep a distance and leave.
- **Arrange** (**View** menu): puts the boxes in columns, from the box the talk opens at to the right. A box grows to fit its NPC line and its replies, and the boxes are spaced so they do not overlap. **Fit** then shows the whole talk. A dialogue opened from the game is arranged this way.
- **Find and replace**: type words in **Find node**, over the boxes at the right. Click **Replace...** in the **Edit** menu, type the new words and click **Replace all**. It changes every match in the NPC lines and the player replies, in all boxes, in one step. **Undo** takes the whole change back.
- **Problems**: click **Problems** at the top to list every check error and warning. Click a row to select the box it is about.
- **Changed box**: a small dot on a box means it differs from the dialogue as it was last exported. **Export to game** clears the dots; they stay when compilation fails.
- **Node colours**: a box's title bar shows its type (green for the start box, brown for a box kept whole from the game, blue for a box that says nothing). A red border means the box cannot be reached from any start rule or reply; an orange border means the player can only go round in circles there.
- **Happier or angrier**: click a reply and choose how the NPC takes it. Blue replies make the NPC happier, green ones change nothing, red ones make the NPC angrier, as the Empathy perk shows them in the game.
- **Run script**: click a reply, then **Add result** under **When chosen**, and pick **Run script**. Type your own script lines or load them from a file. Red text says what is wrong in them.
- **Go back**: set **Goes to** to **[Go back]**, or click **Add go back reply**. The reply returns to what the NPC said before.
- **Give the player an item**: click a reply, then **Add result** under **When chosen**. **Give item** makes a new item. **NPC hands over an item** takes it from what the NPC carries, so put the item in the NPC's inventory first. **Take item** takes one from the player.

The dialogue window of the game holds nine lines of replies, or eight short replies. The editor measures them with the game's own font and warns when one does not fit: the player could never pick it. It also warns about a node with no reply for Intelligence 3 or less, because the dialogue ends there for that player. A node whose replies never end the dialogue is reported too: from there the player can only go round in circles. Add a reply that ends the dialogue.

**More that a dialogue can do**
- **Or**: the button between two conditions is **and** or **or**. Click it to change it.
- **Only when...** under a result gives that result its own conditions.
- **Add another wording** gives a reply several wordings. The game picks one by chance.
- **Remember an answer** and **Number by chance** keep a value in a variable, for conditions further on in the dialogue.
- The mouse wheel zooms the graph. **Fit** shows all of it. **Test from here** starts the test at the box you clicked.
- **Quest from a node:** click a node in the graph, open **Quest from this node** and click **Make quest from this node**. The editor reads the quest variable, the stages and the rewards from the replies of that node. If a quest entry already uses the variable, the node is attached to it; if not, a new quest entry is made. With no quest variable in the replies, a new variable is made and set on the selected reply. Change the quest in **Quests**.

## A quest to bring an item {delivery}
Someone asks for an item, and the player hands it over in the dialogue.

**In one step**
1. In the dialogue designer, click the tab **NPC** on the right. Under **Delivery quest** click **Make a quest to bring an item...**.
2. Choose the item and how many, the reward, and the place in the Pip-Boy.
3. Click **Make the quest**. The editor adds the quest, three boxes of dialogue, and the replies to take the job and to hand the item over. Change the words to fit your NPC.
4. Click **Save quests**, then put the dialogue in the game as always.

**By hand**
1. In the dialogue designer, add a reply such as "Here is your water chip."
2. Click the reply. Under **Shown only when** click **Add condition**, pick **Item carried** and choose the item. The number is how many the player needs. Without the item the reply does not show.
3. Under **When chosen** click **Add result**, pick **Take item**, and choose the same item and number.
4. Add more results for the reward: **Give XP**, **Give item**, **Karma**, or **Set quest stage** to finish the quest in the Pip-Boy.
5. Drag from the reply's dot to a box with the NPC's thanks.
6. Click **Test / Simulate** and give the test player the item to see both ways.

The item is gone after that: the NPC does not carry it. To let the NPC have it, add **Run script** with your own lines.

## Change a dialogue of the game {gamedialogue}
You can open the dialogue of any character in the game and change it.
1. In the dialogue designer open the **File** menu and click **From game...**, type part of a name and click the script. Or select a critter on the map, open the **Objects** tab and click **Open its dialogue**.
2. Change it like your own dialogues.
3. **Save** keeps your version as a file. **Export to game** puts it in the game; you need sfall's **sslc.exe** for that, and old copies are kept as `.bak`, `.bak.2` and so on (up to 5 copies).

**Change one node and leave the rest alone**

This is how it works when **Change only the nodes I edited** is ticked. It is in the tab **In the game**.
- Only your changed and new nodes go into the NPC's script. Every other part keeps the code it has. Your replies can lead back to any node of the old dialogue.
- The box lists what you changed.
- **A mod you patched has a new version?** Install it, open the dialogue with **From game...** and your changes are put into the new script. If the mod changed the same node too, the editor tells you. Click **Export to game** to use it.
- **Take my changes out...** gives the game the old dialogue back.
- The mod you share still holds this NPC's whole script file. Two mods that change the same NPC cannot both work: the later one wins.

- **Green boxes** can open the dialogue. The game's script decides which one does.
- **Blue boxes** say nothing: they decide where the dialogue goes on.
- **Brown boxes** do something the designer has no words for. They stay as the game has them. You can change what is said, not how it goes.
- Text with **~** before it comes from the script or from another text file, and cannot be changed there.
- Characters that only float text over their head have no dialogue window. Change those with **Text lines (.MSG files)**.

The game keeps the words in `text\english\dialog` and the flow in compiled scripts in `scripts`, inside `master.dat`. Your version goes beside them as loose files, which the game reads first.

## Make an NPC your follower {follower}
The player can ask an NPC to come along, and tell it to wait, stay close or leave.
1. In the dialogue designer, click the tab **NPC** on the right.
2. Under **Follower**, click **Make this NPC a follower**. It adds the reply "Come with me." and the boxes for the follower's talk.
3. Change the words to fit the NPC. To make the player earn it, click "Come with me." and add conditions, such as a quest stage or a Speech skill of 60.
4. Click **Test / Simulate** to try it: after the NPC joins, click **Talk again** to see its new dialogue.
5. Put the dialogue in the game as always.

- There is room for one follower for each two points of Charisma, five at most. The game takes only one of each kind of critter. For a guard or another common NPC, that means one of them.
- **Let the player give it fight orders...** lets the player say how it fights. Select the NPC on the map first. Older saved games stop loading after this, so do it before you play.
- **Levels and combat...** lets the follower gain strength as the player gains levels, and sets how it fights: its mood, whom it attacks, how far it goes, when it flees, its weapon and its drugs. You can also write the lines it says when it is hurt or attacks. Select the NPC on the map first.
- Without that, the follower keeps its strength and fights as its kind does.
- To do it by hand, add the results **Becomes your follower**, **Follower waits here**, **Follower keeps a distance** and **Follower leaves you** to replies, and pick the boxes that open its dialogue in the settings.

## Let an NPC sell things {shop}
Turn an NPC into a trader.
1. In the dialogue designer, click the tab **NPC** on the right. Under **Shop** click **Let this NPC sell things...**.
2. **Add goods** for each kind of item: how many at least and at most, and the chance that it is there.
3. Choose how much money the NPC has, and after how many days it is filled up again.
4. Click **Add a reply to trade**. It adds the reply "Show me what you have.", which opens the trade screen.
5. Select the NPC on the map. If its kind may not trade, the editor says so: click **Let this kind of critter trade...**.

- The goods are in the NPC's pockets: the player can steal them, and finds them when the NPC dies.
- For cheaper or dearer goods, add the result **Change barter prices** to a reply.

## Make an NPC stop talking {quiet}
An NPC can refuse to talk to the player for good, and float a line instead.
1. In the dialogue designer, click the tab **Dialogue** on the right.
2. Under **When the NPC stops talking for good**, tick **The player attacks them** or **The player is caught stealing from them**, or add conditions.
3. To do it from a reply, click the reply and tick **The NPC never talks to the player again**. The box shows **[never again]** before that reply.
4. Write the line it floats. It shows at once, and each time the player tries to talk again.

The script needs one local variable for this. The settings show its number, and a warning says what the script's line in `scripts.lst` needs.

## Make a talking head {newheads}
Fallout 2 only. A talking head is the large moving face in the dialogue window. The editor makes one from a 3D model: it draws the three moods, the changes between them, blinking and looking aside, and nine mouths for speaking. With a recording of a voice the lips follow the words. You need no Blender and no animations.

1. Click **Create** at the top, then **Talking heads...**. Click **From a 3D model...** and choose a **.glb**, **.fbx** or **.obj** file: a head alone, or a whole person. No model yet? Click **From a ready person...** and choose one of nine people, or **From the example person**. **Save these models as files...** gives you their `.glb` files.
2. **The face.** At the lower right you see the model with dots on the eyes, the nose, the mouth and the chin. The editor puts them there by itself, and reads the corners and lids of the eyes from the model when it has eyeballs. Drag each dot that is wrong. If the editor did not find the face, click **Show it where the face is**, then click both eyes and the chin. The mouse wheel comes nearer.
3. **How it looks.** Compare it with the head of the game at the top right (**Compare**, **Next**). Change **Head size**, **Brightness, %** and the others. **Look like the heads of the game** sets them back.
4. **How it acts.** Choose a **Personality**: **Plain**, **Commanding**, **Friendly**, **Nervous**, **Tired**, **Rough**, **Sly** or **Cold**. It changes the face, the three moods, and what the head does while it waits. **Change this personality...** opens its numbers: choose **Usual**, **When good** or **When bad** and drag the sliders. Type a **Name of my own** and click **Save as my own** to keep it for other heads. **Moods, %**, **Mouth, %** and **Head moves, %** say how strongly it moves.
5. **What it says.** This part is only for heads with a voice. Click **Add a recording (.wav)...** and choose one spoken line. Click **Choose its line...**, then the dialogue and the line. Click **Play**.
6. Type a **Head name** and a **Head file name** of up to 5 letters. Click **Save talking head** to keep it, and **Add to the game...** to use it.
7. Give it to somebody: see **Give an NPC a talking head**.

**Good to know:**
- The model may have moves for its face, as many heads for games and videos do. Then the editor uses them. Turn off **Use the model's own face moves** if they look wrong.
- A model that ends at the neck gets shoulders in a shirt.
- Glasses, beards and hair that cover the mouth or the eyes can look odd when the face moves. Lower **Mouth, %** then.
- One recording is one line of the dialogue. The editor cuts the silence at both ends and sets the loudness.
- **Words that are said** help the lips. They work for English. For another language, empty the box after you chose the line: then the lips follow the sound alone.
- Put the dialogue in the game first, then choose its lines. When you change a dialogue later, the lines whose words you did not change keep their voice.
- Change the head later and click **Update in the game...**. It keeps its number, so every dialogue that uses it stays right.
- It cannot be taken out of the game here. The old list is kept as `heads.lst.bak`.
- Players of your mod need its files too: `art\heads`, `sound\speech` and the dialogue.
- Look at the license of a model before you share your mod, and ask whoever lent you the voice.
- The example person, the moves of the face and the inside of the mouth are made from MakeHuman (CC0).

## Give an NPC a talking head {heads}
**An NPC on the map:** select the critter, open the **Objects** tab and find **Talking head**. Click **Choose head...**, click a picture, pick a **Background**, then **Save head to the script**. The head belongs to the script, so every NPC that uses it gets the same head. It works for NPCs that open the dialogue window, not for those that only float text.

**A dialogue you make:** in the dialogue designer, use **Talking head** in the tab **NPC**. The head is written when you export.

A head moves, but it is silent, unless the lines of its dialogue have a recorded voice. See **Make a talking head**.

## Test a dialogue {simulate}
In the designer, **Test / Simulate** plays the dialogue like the game.
- Set up the test character on the right: stats, skills, items, variables, perks.
- Click replies to talk. Rolls can be real dice, always pass or always fail.
- **Show hidden replies and why** lists the replies the character cannot see, and the reason.
- **Attack the NPC** and **Get caught stealing** test an NPC that stops talking. **Talk again** talks to it once more.

## Put a dialogue in the game {export}
**A new dialogue: once**
1. Set **sslc.exe**, sfall's script compiler, in the dialogue designer, in the tab **In the game**. You do this once for all dialogues.
2. Give the dialogue its own **Script name**.
3. Select the NPC on the map, go back to the designer and click **Add to the game...** in the settings, under **In the game**.
4. Save the map, so the NPC keeps the script. Save the dialogue too.

**After every change:** only **Export to game**. You do not add it again.

**A dialogue the game already has:** only **Export to game**, also the first time.

**The same dialogue for another NPC:** select the NPC on the map, click **Give it to** in the settings, and save the map.

**Why once?** The game finds a script by its line in a list, `scripts.lst`. A new script needs a line there, and the editor adds it at the end. If the NPC later has to remember more, **Export to game** changes the number on that line by itself.

- Close the game before you add a new dialogue: it reads the list when it starts.
- An NPC you add to a map does not show in an old save that has already visited that map.
- An NPC has one script. A new one takes the place of the old one, with all the old one did, such as fighting or trading.
- If files with that name are already there and the editor did not write them, it asks first and keeps each old file as `.bak`, `.bak.2` and so on (up to 5 copies).

- The script goes to `scripts_src`, the text to `data\text\english\dialog`, and the compiled script (with sslc) to `data\scripts`.
- Without sslc a new dialogue cannot be added, because the game needs the compiled script. For a script the game already knows, you can compile the `.ssl` yourself.
- To share your work, use **Export as a mod...** in the **Story** tab.
- Test it with **Test in Game**.

## Quest editor {quests}
Edit the Pip-Boy quest list.
1. **Story** tab, **Open story editor**, then **Quests** at the top. **Dialogues** at the top goes back to the dialogue designer.
2. The list on the left shows every quest; type in **Find quest** to filter it. Click one to open its stage graph: each stage is a node, connected in order. The mouse wheel zooms, right drag moves the view and **Fit view** puts the graph back at 100%. Each stage node also says how many nodes of the open dialogue check or set that stage. The panel on the right edits the quest: its text, place, variable and named stages. Named stages are listed by value. Click a stage node to select it and change its value and name; click **Shown** or **Done** to change the stages where the quest shows and where it is done. The selected stage also lists the nodes of the open dialogue that use it. The **Pip-Boy preview** below shows the place, the quest text, and your notes for every stage. The game itself shows only the place and the quest text, and crosses the text out when the quest is done.
3. **New quest** adds a quest under the place of the selected quest. **Delete quest** asks first. **< Back to map** keeps your changes in the editor until you save. Then click **Save to game folder**. Start a new game to see new quests.

With no quest selected, the panel lists problems: two named stages with the same value, a named stage outside the shown and done stages, or a reward item that is not an item of the game data. These problems stop the save. **Check story** also looks at the open dialogue: stages it uses that the quest does not have, and prerequisites that make a loop.

Under **Rewards**, the line under **Add reward** sums the XP, caps and items of the quest before export. Under **Dependencies** you see the prerequisite chain of the quest and the quests that need it. This is your plan: the game does not check it by itself, so give the reply that offers the quest a **Quest stage** condition.

Failed stage, goals, rewards, prerequisites and journal notes are kept in `data/quests.stages` when you save. The game does not read that file.

**Quest templates** on this computer save and copy a quest's stages, objectives and rewards for another quest. **Make dialogue for this quest** starts a new dialogue that offers the quest, takes it and finishes it with the quest's rewards. It is added to the game like any other dialogue. The other way round: in the dialogue designer, **Quest from this node** makes or attaches a quest entry from a selected node and its replies.

In dialogues, use **Quest stage** (condition) and **Set quest stage** (result) to move a quest on.

The quest panel reads every script of the game once, by itself. It lists every dialogue that checks or sets the quest's variable, with what it does (for example: sets stage 2; checks stage 2). Click a dialogue to open it in the story editor's Dialogues view. Other scripts that use the variable are named below the list. It warns when nothing starts the quest or nothing can finish it. Changes that are not exported yet are not in this list.

## Text lines (.MSG files) {msg}
The **Story** tab also edits message files line by line: each line has a number, an optional sound and the text. **Save to game folder** writes it where the game looks first.

1. Click a file name from the game data, or **New dialogue**.
2. Change the text of a line, or **Add line** (the next free number) and **Remove line**.
3. **Save to game folder**, or **Save As...** to write it anywhere.

## World map editor {worldmap}
Edit the places on the Fallout 2 world map.
1. Click **Create** at the top, then **World Map**.
2. Click a circle to pick a place, double click to open its map, drag it to move it. The list on the right also finds places.
3. Change its name, size, whether it is known at the start, and its **Entrances** (which map, hex and elevation each one starts on). **Open map** opens an entrance's map.
4. **New location** adds one. **Save to game folder**, then start a new game.
5. **Undo world map** and **Redo world map** (or **Ctrl+Z** and **Ctrl+Y**) take back and redo changes, until you save or reload.

- **Text on the label**: type the name of the place and click **Make label**. The editor draws the strip for the list of towns beside the world map. Click **Save to game folder** after it.

The game's own places cannot be removed (scripts find them by number); untick **Known at the start of the game** to hide one.

## Paint the world map {paintworld}
Fallout 2 only. Change the land of the world map: seas, mountains, rivers, roads, or a whole new world.
1. Click **Create** at the top, then **World Map**, then **Paint the map**.
2. Choose **Squares** and a ground, such as **Sea** or **Mountains**. Click squares on the map, or drag over them.
3. Click **Put the map in the game...**, then start a new game.

The map is made of squares of 50 x 50 points. You can put any square nearly anywhere: it looks at the squares beside it and joins them. Water squares grow into lakes with round coasts, mountains grow into chains and join those of the old map, and rivers and roads find the way from square to square. There is no hard edge, and you need no special corner or coast pieces.

- **River** runs to the river squares and the water beside it. **Road** goes over rivers. **No river or road** takes both away.
- **The old map** gives you a square back as it was. **Undo** and **Redo** (or **Ctrl+Z** and **Ctrl+Y**) work for everything.
- New land is made of large, unchanged pieces of your own game's map, so it looks like the art of that game or mod.
- **Free brush** paints without squares, for small things. It goes over the squares.

**Copied land**
1. Click **Copied land**, then **Copy from this map**, and drag a box over the land. **Copy from another game...** shows the world map of another game instead; it is only read.
2. **Turn** or **Mirror** the piece, then click the map to put it down. It goes over into the land around it.
3. **Keep this piece** puts it in your list for later. **Open a piece file...** takes a `.land` file from somebody else.

**A ground of your own**
1. Choose a ground that is like yours and click **New ground...**.
2. Give it a name and choose what it is: water, flat land, high land, a river or a road.
3. **Cut it from this map** or **From a picture file...** gives it another look. The sliders change its colours, and **Ragged edge** says how it meets its neighbours.
4. **One can walk there** and **Encounters like** say what it is for the game. Click **Keep this ground**.

**A whole new land:** set **Sea, %**, **Mountains, %** and **Rivers**, then click **Make a land**. Is one of your own grounds chosen? Then it is used for its kind of land.

**Good to know:**
- Putting the map in the game changes the pictures, where one can walk, and the ground of the painted squares. They get the random encounters of the nearest square with the same ground.
- The places do not move. The editor tells you which ones lie under water, so drag them away in the **World Map** screen.
- **Bring the old map back...** gives the game its old map. Your painting is kept in any case, also when you close the editor.
- **Use a picture...** lays a PNG or JPG over the whole map. **Save as a picture...** saves the map.
- The size of the world stays as it is.
- Some mods show one picture at several places of their map. If you paint on one of them, it gets a picture of its own.
- Does another mod have its own world map? Then the game would not show yours, and the editor says so. Start a mod of your own under **Mods...** first.

## Random encounters {encounters}
Choose whom the player can meet on the way, where, and how often.
1. In the **World Map** screen turn on **Encounters**. The map shows its squares.
2. Click a square. On the right you see how often something happens there, and its table: the list of encounters.
3. Click an encounter to change it: which groups, how many, how far away, what they do to each other, the chance, and when it can happen, such as the player's level or a quest stage. **Add encounter** adds one.
4. Click **Edit...** beside a group to change who is in it, what they hold and what they carry. **New group...** makes one of your own.
5. **Save to game folder**, then start a new game.

- Many squares share one table: the screen says how many. **Give this square its own table** makes a copy to change.
- **Paint this square onto others** gives its table to other squares: drag over the map.
- An encounter that says more than the fields can show stays as text, in the words of the game's file.

## Handy tools for stories {storytools}
1. In the story editor, open the **File** menu and click **Greeting**, **Shop**, **Quest giver** or **Follower** for a ready dialogue.
2. In the **View** menu, **Arrange** puts the boxes in columns, and **Fit** shows them all.
3. Type in **Find node** to find a box. **Replace...** in the **Edit** menu changes the words in the whole dialogue.
4. **Problems** lists every mistake. Click a line to go to its box.
5. **Duplicate** in the **File** menu makes a copy with a new script name.
6. **Make quest from this node** makes the quest from a box and its replies.
7. In **Quests**, **Add stage** and **Find stages** (**View** menu) name what each number of a quest means.
8. **Check story** compares the dialogue with the quests. **Export all** (**File** menu) writes both into the game.

# Your mods
## Start a mod {mods}
A mod keeps your work apart from the game. It has a folder of its own, and you can switch it on and off.
1. Click **Mods...** in the **Map** tab.
2. Give it a name. The author and the few words about it can stay empty.
3. Click **Start the mod**. The editor makes `mods\your_mod` and adds its name as the last line of `mods\mods_order.txt`.
4. Save your map. From now on maps, dialogues, quests, items, new pictures and lists go into the folder of the mod.
5. Click **Test in Game** to try it. The game loads the mod at once.

The line at the top of the editor shows which mod you are saving into.

**Several mods.** Click **Mods...** to see them all. **Open mod** saves your work into another one from then on. **Close mod** saves in the data folder again. **On in the game** adds or takes away the line in `mods_order.txt`; the files stay. A mod that you switch on goes last, so it wins over the others. **Report conflicts** lists the files that more than one mod changes.

**A file in the way.** The game reads its data folder before any mod. If that folder already has the file you want to save, the editor tells you, and puts a copy into your mod. Open **Mods...**, click **Set aside...**, and save again. The old file stays there with `.aside` after its name. **Put back** gives it its name again.

**Good to know**
- It needs sfall 4.4 or newer, or Fallout 2 CE. Fallout 1 has no mods folder.
- What you saved before you started the mod stays in the data folder, until you move it (see **Move old work into a mod**).
- Music stays in `sound\music`, and script sources in `scripts_src`. **Export as a mod...** adds them.

## Move old work into a mod {modmove}
Put maps, dialogues and lists that you made before you started the mod into a mod.
1. Open **Mods...**. Open the mod that gets the work.
2. Click **Move old work into ...**. The editor looks through the data folder and lists what is new or changed, with the reason.
3. Tick your own work. Move the lists (`scripts.lst`, `maps.txt` and others) together with what they list.
4. Click **Move the ticked files...** and confirm. The mod is open afterwards.

- Nothing is deleted. Each file is copied and compared first. Then the old one stays in the data folder with `.aside` after its name, and **Put back** returns it.
- A file that the mod already has in another version is not moved, and the editor tells you.
- Music and script sources stay where they are: they do not work in a mod's folder.

## Undo history, autosave and recent files {handy}
- **History** in the **Edit** menu lists the changes of the open map by name, the newest on top. Click a line to go back before it. Under **Undone** are the steps you took back; click one to do it again.
- **Snapshots**, in the same window, are copies you keep under a name. Type a name and click **Save snapshot** before a big change. **Open** opens the copy in a new tab, also weeks later. If you then click **Save**, the copy takes the place of the map file.
- **Autosave** keeps a copy of unsaved maps and other open work every 3 minutes. After a crash the maps come back by themselves. Other work, such as a dialogue, is kept as a file, and a message tells you where.
- **Open maps come back.** Saved maps that were open are opened again at the next start, with their zoom and place.
- The start screen lists **recent** map files. Click one to open it. A map that is open already comes to the front.

## Check a character's moves {crittermoves}
On the character screen, choose a character and click **Check moves...**.
- Click a move on the left to see it from all six sides. **Frame -** and **Frame +** step through it.
- **!** is wrong, **?** is worth a look, **-** is not there. The game needs only a few moves; it does without the others.
- Below the pictures stands what to fix: a missing move, facings with different numbers of frames, colours above 228 (the game moves them, so they flicker), a figure that touches the edge of its cell, a move that does not start like the standing pose, a get-up or bleeding that does not fit the fall.
- Many good moves of the game start a little away from the standing pose, so **?** is a hint, not a fault.

## Cache and error report {cache}
**Open cache...** under **Options...** lists the prototype and learned-data cache files and their size. **Clear cache** deletes them. The next start reads prototypes and learns map data again. Maps and mods do not change.

**Report a problem...** on the start screen saves a text file with the version, open maps, mods, screen and last errors. Folders of your computer are left out. Read it before you share it.

## Fallout 1 world map {fallout1world}
With a Fallout 1 folder, **World Map** lists the maps of the game by number. Fallout 1 keeps the places of its world map inside the program, so they cannot be changed.
**Open** opens a map in a new tab. The game's own file does not change.

## Total conversion project {totalconversion}
A total conversion uses more than one source folder. The editor reads assets from each source in priority order. The first source has the highest priority. Repeated sprites are kept once. Quests and dialogues are read from the project folder only.

1. Click **Start a new project...** on the start screen.
2. Enter a project name and choose where to create it.
3. Add one or more source folders. A source can be a game with its `master.dat`, a mod that is started from its own folder and uses the `master.dat` of the game (such as Mutants Rising), or a folder with the loose files of a mod. A mod without a `master.dat` needs the folder of its game below it in the list. When no game is in the list yet, the editor asks which one it is and adds it.
4. Put the sources in priority order. Use **Up** and **Down**. The first source wins when two sources have the same file, so a mod has to stand above its game. The editor puts it there when you add it, and offers to repair a project that has them the other way round.
5. Click **Create project**. The editor makes the project folder and opens it.
6. Later, click **Open project...** on the start screen to open one of your projects. When you choose a game or a mod there, such as Mutants Rising, the editor offers to start a new project with it, or to open it without a project. Below the list you change the sources of the open project, read its reports and take over quests and dialogues.

A new project has no quests and dialogues. **Import all dialogues and quests** beside a source copies all of them into the project. The same button is in the empty lists of **From game...** and of the quest editor. Files the project has already are never replaced. **Import into project** takes over one file.

Quests, dialogues and the files you write go into the project folder. Source folders are never changed.

## Check a whole mod {modcheck}
**Check my mod...** in the **Map** tab checks everything you changed together, not only the map on screen.
1. Click it and wait a moment. The list shows errors first, then what may be wrong, by kind.
2. **Show** opens the map at the place. **Open map** opens the map.
3. Repair, save, and click **Check again**.

It looks for maps that use scripts, art or items nobody has, scripts without their text, exits to maps that do not exist, dialogue lines that are missing, and quests that cannot start or end. Under **Mods and load order** it says which other mod your files need, and when a file in the data folder hides one of yours. **The whole game, not only my files** checks every map and script of the game too; the original game has some findings of its own.

It does not play the game: try your work with **Test in Game** as well.

# Share your work
## Export as a mod {modexport}
Puts everything you changed into one folder, one `.zip`, or both, ready to share. Your game does not change.
1. Open your mod with **Mods...**, or save your map in the game's `data\maps` folder. Save dialogues, quests and the world map to the game.
2. Click **Export as a mod...** in the **Map** tab, the **Story** tab or the story editor.
3. Give the mod a name. The author can stay empty. Write a few words about it if you like.
4. Look through the ticks on the right. Under each file you see why it is there.
5. Read **Good to know** on the left.
6. Click **Write the mod...** and choose a folder outside the game.

**What it finds:** with a mod open, the files in its folder. Without one, every file in the game's data folder that is new, or not the same as the one in the game. Files that did not change stay out. Saved games, backups (`.bak`), settings and `.dat` files never go in.

**What has no tick at first**
- Files of installed mods. Other people made them: ask before you share them, or tell players which mod they need.
- Scripts without a source, and files of a kind that this editor does not write. Tick them if they are yours.
- Maps left by **Test in Game**, and sources that the game does not need.

Pictures, English texts and lists that you copied in from another mod **do** have a tick. The editor cannot know who made them: take the tick away.

**Two layouts**
- **sfall mods folder**: the files get a folder of their own in `mods`. The player copies it there and adds its name at the end of `mods\mods_order.txt`. It replaces nothing and is easy to remove. It needs sfall 4.4 or newer.
- **Loose files (data folder)**: the files go into the player's data folder and replace files with the same names. Use it when the player has no such list, and for Fallout 1.

**Watch out for lists.** `scripts.lst`, `maps.txt`, `quests.txt`, `city.txt` and other lists replace the whole list of the game. Two mods with the same list do not fit together: only one of them counts.

The editor adds a readme that tells how to install and remove the mod. It reads everything back, compares it and opens every map again. It cannot play the game: try the mod in a clean copy of the game before you share it.

# Reference

## Keys and mouse {keys}
- **Left click**: use the tool. **Double click** an exit grid, a ladder or stairs: go where it leads.
- **Right click**: switch to **Select** and back.
- **Right drag**, **middle drag**, **Alt + left drag**: move the view. **Wheel**: zoom.
- **R**: turn the object you are placing.
- **Delete**: delete the selected object, or the selected box or reply in the dialogue designer.
- **Ctrl+Z**: undo. **Ctrl+Y** or **Ctrl+Shift+Z**: redo. They work on the map, the cave plan, a cave module, the world map or the dialogue: whatever is open.
- **Double click** a cave module: edit it.
- **Ctrl+Shift+R**: turn the Ruler on or off. **Ctrl+Shift+P**: turn Copy properties on or off.
- **Ctrl+Q**: close the program, like **Quit** in the **File** menu. It asks first when something is not saved.
- **F1**: open this help at the page for what you are doing.

## The menus {mapbar}
- **File**: **New**, **Open Map...**, **Open from Game...**, **Reopen**, **Save**, **Save As...**, **Save all**, **Close all**, the game for new maps with **Sfall** and **Hi-Res Patch**, **Options...**, **Main menu**, **Quit**.
- **Edit**: **Undo**, **Redo**, **History**, **Copy properties** (Ctrl+Shift+P).
- **View**: **Zoom +**, **Zoom -**, **Fit**, **Ruler** (Ctrl+Shift+R), **Bigger** and **Smaller** for text and buttons, **Game data**.
- **Create**: **Characters...**, **Talking heads...**, **Dialogues and quests**, **World Map**, **Encounter planner...**, **Cave planner...**, **Items and scenery...**, **New scenery...**, **Tilesets...**, **Stamp files...**, **Pieces from other games...**, **Main menu art...**, and **Fix-Boy recipes...** when the game has them.
- **Help**: **Help (F1)**, **Tutorial**, **What's new...**.

**Show** in the corner of the map says what you see. A tick means it is shown. The menu stays open for several clicks; press Escape or click beside it to close it.
- **Walls**, **Roofs**, **Objects**, **Critters**: take the tick away to hide them in the editor only. The map keeps them.
- **Hex grid**, **Scroll blockers**, **Wall blockers**, **Exit grids**, **Lights**: things the game does not draw. The status line says how many there are.
- **Idle** in the **Show** menu: critters on the map move now and then while they stand (see **Moving critters**).
- The same switches are in the **Map** tab. The two grids each have a slider there: **Tile grid opacity** and **Hex grid opacity**.

## The tabs {tabs}
- **Map**: name, game, start point, map script, music, elevations, view switches, Hi-Res edges.
- **Tool**: the settings of the tool you use, with **More settings** for the rare ones.
- **Objects**: find and place objects, the selected object, containers and inventories.
- **Variables**: the map's variables and script lists.
- **Check**: problems in the map, and undoing **Test in Game**.
- **Story**: one story editor with two views, **Dialogues** and **Quests**, and the text lines.

## Words used here {glossary}
- **Hex**: one cell of the map grid where objects stand and critters walk. A map is 200 x 200 hexes.
- **Square**: one floor or roof tile. It covers 2 x 2 hexes; a map is 100 x 100 squares.
- **Elevation**: a level of the map (0, 1 or 2).
- **Prototype (PID)**: the game's description of an object (its name, art, weight...). Objects on the map are copies of prototypes.
- **Exit grid**: an invisible object that moves the player to another map.
- **Blocking Hex**: an invisible object that stops walking (and shots).
- **Scroll blocker**: an invisible object that stops the screen from scrolling.
- **Cave module**: a piece of cave, 10 x 10 squares, that fills one block (2 x 2 cells) of the cave planner.
- **.MSG**: a game text file. **.SSL / .INT**: script source and compiled script.
- **sfall**, **Hi-Res Patch**: popular add-ons for the game engine. Turn them on when your game uses them.

## Problems and fixes {problems}
- **The map shows coloured boxes, not art**: load the game folder (**Options...** > **Choose the folder...**).
- **A map from a mod will not open**: open it with **Open Map...** from inside the mod's game folder; the editor switches to that install.
- **Save does nothing**: the **Check** tab has an error to fix.
- **My change is not in the game**: saved games keep the world map, quests and variables. Start a new game.
- **The game starts on my test map**: click **Restore game files** in the **Check** tab.
- **I cannot see inside a house**: the **Show** menu on the map (**Roofs**).
- **A click picks the wrong thing**: right click to switch to **Select**, or check which tool is lit in the column at the left.
- **My tileset is not in the list**: open **Tilesets...** and look under **Not ready yet**: it says which sprites are missing.
- **Generate cave will not start**: the **Check** list in the cave planner says what is missing (floor, or an entrance).
- **A piece of my cave looks wrong**: try another **Seed**. With **Cave walls** set to **Cave modules**, you can also click **Cave modules...** and edit that piece or click **Do not use**, then generate again.
- **I see "Not usable yet" while editing a cave module**: the line says why. Its floor must be one piece and reach the yellow frame with one opening, 3 squares or wider, on a side.
- **New, Open and Save As are gone**: a cave module is open. Click **Back to modules** to get your own map back.
- **The text is too small or too big**: click **View** at the top, then **Bigger** or **Smaller**. **Options...** has a slider for it.
