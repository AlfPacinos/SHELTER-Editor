# Getting started

## What this tool does {intro}
**S.H.E.L.T.E.R.** (Scripted Hex Editor for Laying out Terrain, Encounters and Rooms) makes and changes maps for **Fallout 1** and **Fallout 2**. It reads the game's own files, shows the map with the real game art, and saves maps the game can load.

You can:
- paint the ground and roofs, and place walls, scenery, items and critters,
- draw whole houses and streets, print ruins, and plan caves, all copied from the game's own maps,
- make a map playable: start point, exit grids, blockers,
- write NPC dialogues and Pip-Boy quests, and edit the world map,
- test your map in the game with one click.

The editor runs only in Play mode: open any scene in Unity and press **Play**. It fills the Game view by itself. Hold the mouse over any button to see a tooltip, and press **F1** at any time for the help page about what you are doing.

Start with **Load the game folder**, then **The screen at a glance**.

## Load the game folder {gamefolder}
The editor needs the game's files to show the art and to know the objects.

1. Click **Game Folder...** in the top bar.
2. Go to the folder that holds `master.dat` (for example `D:\Games\Fallout 2`). Click a folder to go into it, **Up** to go back, or type the path and click **Go**.
3. Click **Use this folder**.

The editor remembers the folder. On the first start it also tries the usual places by itself.
- Mods in `mods\mods_order.txt` are loaded too, in the game's order.
- When you open a map that sits inside another game install (a mod folder, for example), the editor switches to that install by itself.

## The screen at a glance {screen}
- **Top bar**: New, Open Map..., Open from Game..., Save, Save As..., Undo, Redo, Game Folder..., Test in Game, World Map and **Help**. The map name and "unsaved" show on the right.
- **Line under it**: the game for new maps, the **Sfall** and **Hi-Res Patch** switches, and a summary of the loaded game data (click it for the full list).
- **Side panel** (left): the tabs **Map**, **Build**, **Objects**, **Variables**, **Check** and **Dialogue**. Drag the edge of the panel to make it wider.
- **Map** (middle): the map itself, with the map bar on top (zoom, Hide and Show switches).
- **Sprite strip** (bottom): the game's sprites, to pick what to place.
- **Status line** (bottom left of the map): what the last action did. The **top left** of the map shows a hint for the active tool.

## Move around the map {navigate}
- **Mouse wheel**: zoom in and out. The point under the mouse stays where it is.
- **Right drag**, **middle drag** or **Alt + left drag**: move the view.
- **Zoom -**, **Zoom +** and **Fit** on the map bar. **Fit** shows the whole map.
- **Elevation**: maps have up to three levels (0, 1, 2). Pick the one you work on in the **Build** tab (**Active elevation**).
- The yellow hexagon under the mouse is the hex your next click acts on.

## Undo, save and unsaved changes {undo}
- **Undo** (Ctrl+Z) and **Redo** (Ctrl+Y or Ctrl+Shift+Z) take back the last 40 steps. Undo also covers the Hi-Res map edges. One drag, one house or one typed value is one step.
- The top bar says **unsaved** when the map has changes.
- If Unity stops or closes with unsaved changes, the editor keeps a copy and opens it again next time.

# Open and save maps

## Make a new map {newmap}
1. On the line under the top bar, pick the game for new maps (**Fallout 1** or **Fallout 2**).
2. Click **New**. You get an empty map with elevation 0.
3. Give it a name in the **Map** tab (**Map name**, up to 8 letters and `.MAP`).

## Open a map from the game {opengame}
1. Click **Open from Game...**.
2. Type in the search box to find a map (for example `ARTEMPLE`).
3. Click a name once to see a picture of the whole map. Click it again, or click **Open**, to open it.

Game maps open as a copy: **Save As...** writes your edited copy, the game's files stay as they are.

## Open a map file {openfile}
1. Click **Open Map...**.
2. Go to the folder and click a `.MAP` or `.SAV` file once to see its picture.
3. Click it again, or click **Open**.

## Save your map {save}
- **Save** writes the map back to its file. **Save As...** writes it to a folder you choose. If the file is already there, the editor asks first and keeps the old one once as `.bak`.
- With **Hi-Res Patch** on, a `.edg` file is written next to the map. Keep the two together.
- Errors (see **Check your map**) stop the save, so the game never gets a broken map.

To use the map in the game, save it into the game's `data\maps` folder. To reach it from the world map it also needs a line in `data\maps.txt` and a location (see **World map editor**).

## Check your map {check}
Open the **Check** tab. It lists every problem as **Error**, **Warning** or **Info**.
- **Errors** stop saving. Fix them first: the message says what and where.
- **Warnings** are unusual things the game may still accept.
- **Validate now** checks again.

## Test your map in the game {testgame}
**Test in Game** writes your map into the game folder and starts Fallout 2 on it. It needs Fallout 2 with sfall.

1. Fix all errors in the **Check** tab.
2. Click **Test in Game**.
3. In the game's main menu click **New Game**. Your map loads instead of the first map.

When you are done testing, click **Restore game files (undo Test in Game)** in the **Check** tab. Until then the game starts on your map, also in a normal game.

# Paint the ground

## Paint floor and roof tiles {paint}
1. In the sprite strip click **Floors** (or **Roofs**) and click a tile. The editor switches to **Paint floor** (or **Paint roof**).
2. Click or drag on the map to paint.

- You can also type a tile number in the **Build** tab, or search the **Tile palette** there.
- **No tile (1)** clears a square.
- Roofs hide what is under them, as in the game. Use **Hide: Roofs** on the map bar to see inside.

## Fill, Fill selection and Erase {fill}
These are in the **Build** tab. Choose **Floor** or **Roof** under the tool list.
- **Fill**: click a square; the area of the same tile around it gets the brush tile.
- **Fill selection**: drag a rectangle; all of it gets the brush tile.
- **Erase**: drag to clear squares. **Brush size** sets how wide the brush is.

## Road brush {road}
Paints a road or path whose edges blend into the ground, the way the game's maps do it.
1. Pick **Road brush** in the **Build** tab.
2. The first time, click **Learn road edges from the game maps** (a few seconds).
3. Pick the kind of tile (for example **road**) and the **Brush size**.
4. Drag on the map.

## Draw street {street}
Draws a whole street like New Reno's: curbs on both sides, road with lane marks in the middle.
1. Pick **Draw street** in the **Build** tab. The first time, click **Learn streets from the game maps**.
2. Pick the kind of street.
3. Drag along a row or a column. Where two streets cross, they join into a crossing.

# Place things

## The sprite strip {strip}
The strip under the map shows the game's real sprites.
- Click a category: **Walls**, **Scenery**, **Items**, **Critters**, **Floors**, **Roofs** or **Buildings**.
- Type in **Find** to filter by name or number.
- **<** and **>**, or the mouse wheel over the strip, show more. **2 rows** shows a bigger strip.
- Hover a sprite to see its name.

## Place an object {place}
1. Click a sprite in the strip (or a prototype in the **Objects** tab). The editor switches to **Place object** and a see-through copy follows the mouse.
2. Press **R** (or **Rotate (R)**) to turn it.
3. Click a hex to place it. Keep clicking to place more.

Walls get invisible blockers on the other hexes they cover by themselves (see **Wall blockers**).

## Select and change an object {select}
- **Right click** (without dragging) switches to **Select**. Right click again to go back to your tool.
- Click an object to select it. The **Objects** tab shows it: hex, direction, frame, light, script, the data of its type, and what it carries.
- Change any value there; the map changes at once.

## Delete objects {delete}
- Select an object and press **Delete** (with the mouse over the map), or click **Delete selected object** in the **Objects** tab.
- Or pick the **Delete object** tool and click objects.
- Deleting an object also deletes its script record and the items it carries.

## Containers and what is inside {containers}
Lockers, chests, desks and other containers hold items. Critters carry items too. In Fallout 2 this is all the loot there is: there are no separate loot tables.
1. Select the container or critter.
2. In the **Objects** tab, **Inventory** lists what it holds, with the weight of each stack and the total weight, value and space used.
3. Type a new number to change a count. **Add item**: type part of a name, set how many, click the item.
4. **Sort inventory** puts the items in order and joins equal stacks.

To add a new container: **Objects** tab, **Storage container asset**, pick one and click **Add storage container to map**.

# Buildings, ruins and caves

## Draw a building {building}
The editor copies houses from the game's own maps, so corners, windows, floor and roof look right.
1. In the sprite strip click **Buildings** (the first time it reads the game's maps for a few seconds).
2. Click a house style. The editor switches to **Draw building**.
3. Press on one corner of the map, drag to the opposite corner and let go.

The house stretches to your box. It grows in steps of two hexes and cannot be smaller than its original corners.

## Draw walls {walls}
**Draw wall** draws one straight wall at a time in the chosen house style. When your walls close a box, it becomes a whole house with corners, floor and roof.

1. Pick a house style in the sprite strip (**Buildings**), then pick **Draw wall** in the **Build** tab.
2. Drag along a row or a column of hexes. A yellow line shows the wall while you drag.
3. Draw the next wall from the end of the last one. Walls of any length work; walls that do not close a box stay as plain walls.

## Add doors and windows {doors}
- **Add door**: click a straight part of a house wall. A door with its frame is copied from a real house of the same style.
- **Add window**: click a straight part of a wall. A whole window is copied. It never adds a door, and it never covers a door; click further from a door if the editor says it is too close.
- The status line tells you when a style has no door or window for that side.

## Wall blockers {blockers}
In the game, a wall stands on one hex. Wide wall sprites cover more hexes, and those need invisible **Blocking Hex** objects, or critters walk through the wall.
- With **Wall blockers** on (in the sprite strip), the editor adds them when you place a wall.
- The **Wall blocker** tool adds them by hand, for example to close a gap.
- **Show: Wall blockers** on the map bar shows them in orange.

## Print ruin {ruin}
Places a piece of a ruined building copied from the city encounter maps: broken walls, rubble, weeds and sidewalk.
1. Pick **Print ruin**. The first time, click **Learn ruins from the city maps**.
2. Click a picture in the list, then click the map. A yellow outline shows where it goes.
3. Turn on **Random piece after each click** for a different ruin every time.

## Cave planner {caveplanner}
Plan a cave from above, then let the editor build it in the style of a cave from the game (the caves under Arroyo, the cave encounters, the Abbey, the Vault 13 entrance and more).
1. In the **Build** tab, click **Cave planner...** (under Streets, ruins and caves). A top view of the map opens. Each grid cell is 4 x 4 floor squares, and the brush always fills whole cells.
2. With the **Floor** brush, paint the rooms and tunnels where people walk. **Size** (1 to 3 cells) sets the brush. A light square shows what the brush will fill. Right click erases.
3. In the **Entrance** list on the right, pick a cave mouth: each has a picture of how it looks in the game (Vault 13 entrance, Broken Hills mine, Umbra cave) and says which way the cave goes from it. Then click the grid: a green preview follows the mouse and shows where it opens. Click to place it, and paint a tunnel from the green opening into the cave. A cave needs at least one entrance; right click on one removes it. The player starts near an entrance.
4. Pick the **Cave style** on the right. **Seed** gives a different cave from the same plan.
5. Click **Generate cave** and confirm. The whole active elevation becomes rock; the painted floor opens up with cave walls, boulders and blockers copied from the original cave, square by square. Caves have no sky, except at the mouths.

Critters and items on the elevation stay. **Undo** takes the whole cave back. The **Check** list on the right says what is missing, and warns about floor that cannot reach an entrance.

# Make the map playable

## The player start {entrance}
Every map needs a place where the player appears.
- Pick **Set entrance** in the **Build** tab and click a hex, or type **Entering tile**, **elevation** and **rotation** in the **Map** tab.
- The green marker shows it.

## Exit grids {exits}
Exit grids take the player to another map, or to the world map.
1. Pick **Exit grids** in the **Build** tab.
2. Set where they lead: **Map** (-2 is the world map), **Hex**, **Elevation**, **Rotation**.
3. Drag along a row or a column of hexes.

- **Show: Exit grids** shows them in green.
- **Double click** an exit grid to open the map it leads to.

## Scroll blockers and edges {scroll}
- **Scroll blockers** stop the screen from scrolling past the map. **Show: Scroll blockers** shows them in red.
- With **Hi-Res Patch** on, the **Map** tab has the map's edges for each elevation; **Reset edges to full map** sets them to the whole map.

## Elevations {elevations}
A map can have three levels, for example a house's ground floor and upstairs, or a cave below.
- Turn levels on and off in the **Map** tab (**Elevation 0/1/2 present**).
- Pick the level you work on in the **Build** tab (**Active elevation**).
- Stairs and ladders between levels are objects: their data says where they lead.

## Scripts and variables {scripts}
- **Map script index** (Map tab) is the map's own script, by its line in `scripts.lst`. 0 means none.
- Select an object to give it a script (**Objects** tab, **Script**).
- The **Variables** tab lists the map's global and local variables.

# Story tools

## Dialogue designer {dialogue}
Write a conversation with an NPC as a graph.
1. **Dialogue** tab, **Open dialogue designer**.
2. Each box is something the NPC says, with the player's replies under it. Drag from a reply's dot to a box to say where it goes. Double click empty space to add a box.
3. Click a reply to set **Shown only when** (skills, stats, items, perks, variables, quests...), **When chosen** (give items, set variables, give XP, barter, combat...) and a **Roll**.
4. **Save** keeps it as a file you can open again.

## Test a dialogue {simulate}
In the designer, **Test / Simulate** plays the dialogue like the game.
- Set up the test character on the right: stats, skills, items, variables, perks.
- Click replies to talk. Rolls can be real dice, always pass or always fail.
- **Show hidden replies and why** lists the replies the character cannot see, and the reason.

## Put a dialogue in the game {export}
**Export to game** writes the script source (`.ssl`) and the text (`.MSG`). With sfall's **sslc.exe** set in the dialogue settings it also compiles the script. The NPC's script line in `scripts.lst` must match the one in the dialogue settings.

- The script goes to `scripts_src`, the text to `data\text\english\dialog`, and the compiled script (with sslc) to `data\scripts`.
- Without sslc, compile the `.ssl` yourself with sfall's compiler.
- Give the NPC on the map that script (**Objects** tab, **Script**), then test with **Test in Game**.

## Quest editor {quests}
Edit the Pip-Boy quest list.
1. **Dialogue** tab, **Open quest editor**.
2. Click a quest to edit its text, place, variable, and the stages where it shows and where it is done. **New quest** adds one.
3. **Save to game folder**. Start a new game to see new quests.

In dialogues, use **Quest stage** (condition) and **Set quest stage** (result) to move a quest on.

## Text lines (.MSG files) {msg}
The **Dialogue** tab also edits message files line by line: each line has a number, an optional sound and the text. **Save to game folder** writes it where the game looks first.

1. Click a file name from the game data, or **New dialogue**.
2. Change the text of a line, or **Add line** (the next free number) and **Remove line**.
3. **Save to game folder**, or **Save As...** to write it anywhere.

## World map editor {worldmap}
Edit the places on the Fallout 2 world map.
1. Click **World Map** in the top bar.
2. Click a circle to pick a place, drag it to move it. The list on the right also finds places.
3. Change its name, size, whether it is known at the start, and its **Entrances** (which map, hex and elevation each one starts on). **Open map** opens an entrance's map.
4. **New location** adds one. **Save to game folder**, then start a new game.

The game's own places cannot be removed (scripts find them by number); untick **Known at the start of the game** to hide one.

# Reference

## Keys and mouse {keys}
- **Left click**: use the tool. **Double click** an exit grid: open its map.
- **Right click**: switch to **Select** and back.
- **Right drag**, **middle drag**, **Alt + left drag**: move the view. **Wheel**: zoom.
- **R**: turn the object you are placing.
- **Delete**: delete the selected object.
- **Ctrl+Z**: undo. **Ctrl+Y** or **Ctrl+Shift+Z**: redo.
- **F1**: open this help at the page for what you are doing.

## The map bar {mapbar}
- **Zoom -**, **Zoom +**, **Fit**.
- **Hide:** **Walls**, **Roofs**, **Objects**, **Critters** hide a layer in the editor only (the map keeps it). A lit switch means hidden.
- **Show:** **Hex grid**, **Scroll blockers**, **Wall blockers**, **Exit grids**, **Lights** show things the game does not draw. The status line says how many there are.
- The same switches are in the **Map** tab, with **Grid opacity**.

## The tabs {tabs}
- **Map**: name, game, start point, map script, elevations, view switches, Hi-Res edges.
- **Build**: the active elevation, then the tools in five groups (Basics, Ground, Buildings, Streets ruins and caves, Make it playable), then a panel for the active tool and its settings.
- **Objects**: find and place objects, the selected object, containers and inventories.
- **Variables**: the map's variables and script lists.
- **Check**: problems in the map, and undoing **Test in Game**.
- **Dialogue**: dialogue designer, quest editor, text lines.

## Words used here {glossary}
- **Hex**: one cell of the map grid where objects stand and critters walk. A map is 200 x 200 hexes.
- **Square**: one floor or roof tile. It covers 2 x 2 hexes; a map is 100 x 100 squares.
- **Elevation**: a level of the map (0, 1 or 2).
- **Prototype (PID)**: the game's description of an object (its name, art, weight...). Objects on the map are copies of prototypes.
- **Exit grid**: an invisible object that moves the player to another map.
- **Blocking Hex**: an invisible object that stops walking (and shots).
- **Scroll blocker**: an invisible object that stops the screen from scrolling.
- **.MSG**: a game text file. **.SSL / .INT**: script source and compiled script.
- **sfall**, **Hi-Res Patch**: popular add-ons for the game engine. Turn them on when your game uses them.

## Problems and fixes {problems}
- **The map shows coloured boxes, not art**: load the game folder (**Game Folder...**).
- **A map from a mod will not open**: open it with **Open Map...** from inside the mod's game folder; the editor switches to that install.
- **Save does nothing**: the **Check** tab has an error to fix.
- **My change is not in the game**: saved games keep the world map, quests and variables. Start a new game.
- **The game starts on my test map**: click **Restore game files** in the **Check** tab.
- **I cannot see inside a house**: **Hide: Roofs** on the map bar.
- **A click picks the wrong thing**: right click to switch to **Select**, or check the tool in the top left hint.
