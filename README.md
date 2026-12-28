# S.H.E.L.T.E.R.

**Version 0.8.5**

## About

**S.H.E.L.T.E.R.** stands for **S**cripted **H**ex **E**ditor for **L**aying out **T**errain, **E**ncounters and **R**ooms. It is a map, cave, dialogue, quest and world map editor for the classic **Fallout 1** and **Fallout 2**, built as a Unity 6 plugin. It reads the game's own data, shows maps with the real game art, and saves `.MAP` files that the original engine (and sfall / Fallout 2 CE) loads.

Every button, tool, tab and switch has a **tooltip**: hold the mouse over it to see what it does. Press **F1** at any time to open the **How to use** help window, with an index of every task and the page about the tool you are using.

> Fan-made tool. It does not include any game files: you need your own copy of Fallout 1 or Fallout 2. Fully compatible with most mods: it loads them the way the game does and saves standard `.MAP` files. Fallout is a trademark of Bethesda Softworks; this project is not affiliated with or endorsed by Bethesda or Interplay.

## Download

Windows: get **SHELTER-0.8.5-windows.zip** from the [releases page](https://github.com/AlfPacinos/SHELTER-Editor/releases), unzip it anywhere and run `SHELTER.exe`. Unity is not needed. The program is not signed, so Windows may show a warning the first time. To work on the source, see **Start** below.

## What's new in 0.8.5

### New features

- **Characters from a 3D model**: give the editor a 3D model of a person (`.glb`), and it makes the whole critter for you: 103 moves from all six sides, with walking, running, fighting, falling, getting up and a set for each of ten kinds of weapons. No Blender and no animations are needed. A model without a skeleton works too: the editor finds the joints, and you drag the dots that are wrong. It moves like the men or women of the game, with the moves of **FOnline 3D** (used with permission, from the critter kit of M.U.C.K. by HogLord). You see each move beside a person of the game before you make it.
- **Talking heads from a 3D model**: give the editor a 3D model of a head or a whole person (`.glb`), and it makes a talking head for the dialogue window: three moods and the changes between them, blinking, looking aside, and the nine mouths of the game. The editor finds the face by itself, and you drag the dots that are wrong or show it the eyes and the chin with three clicks. A model without face moves borrows them, together with teeth and a tongue, and one that ends at the neck gets shoulders. You see it in the window of the game beside one of the game's own heads. No Blender is needed.
- **Paint the world map**: change the land of the world map square by square: seas, mountains, snow, rivers and roads. Every square joins the ones beside it by itself, so coasts go round, mountains grow into chains and rivers run into lakes, without a hard edge anywhere. New land is made of large pieces of the map your game or mod already has, so it looks the same. Copy land from this map or from another game, make grounds of your own such as a swamp or a glass desert, or let the editor make a whole new land. The game then knows where one can walk, and the old map comes back with one click.
- **Personalities for talking heads**: choose how somebody acts: plain, commanding, friendly, nervous, tired, rough, sly or cold. Each has its own face, moods and gestures. Change any of them with sliders and keep your own for other heads.
- **Voices with moving lips**: add a recording (`.wav`) to a line of a dialogue. The editor writes the sound and the lip file of the game, and the lips follow the words.
- **Pieces from other games**: take walls, scenery, containers and floor tiles of another Fallout game or total conversion into your own. Click **Pieces from other games...** in the **Create** menu, choose the folder of the other game and click the pictures you want. The editor copies each picture with its values, gives it new numbers at the end of your lists, and marks what your game has already. The other game is only read.
- **Stamps of every game**: the ready-made stamps of M.U.C.K. that were cut from another game, such as Sonora, Nevada or Olympus, now work in yours. Choose where that game is, click a stamp, and the editor brings along the pieces your game lacks. When there is little room for new tiles, it can use the closest ones you have.
- **Spray brush**: hold the mouse and drag to scatter desert plants, stones, rocks, weeds, dirt, trash, bones or toxic goo by chance, as thick as you like. You can also make a mix of your own from any scenery, keep it off floors under a roof, and take it away with the same brush.
- **New scenery**: make a piece of scenery from your own PNG or JPG, or from an object of the game that you mirror or make larger or smaller. You see it beside a person, choose where it stands and if it blocks the way, and place it on the map.
- **Town labels**: type a name for a place on the world map and click **Make label**. The editor draws the strip for the list of towns in the style of the game.
- **In front or behind**: when several objects stand on one hex, right click one and choose **Draw in front** or **Draw behind**.
- **Sounds for new characters**: a creature takes over the sounds of the critter it copies, or of any other one you choose, for its attacks, wounds and falls. People can get other sounds too.
- **Picture for aimed shots**: a new character gets its own green picture in the window for aimed shots, drawn from its standing pose.

### Improvements

- **A new main screen**: five menus at the top (**File**, **Edit**, **View**, **Create**, **Help**), every tool with a picture and its key in a narrow column at the left, only the settings of the tool you use at the right, and one status line at the bottom. The map gets much more room. **Create** lists everything you can make, and **Show** in the corner of the map hides roofs and walls or shows grids and blockers.
- **Characters in one place**: the screen for characters begins with the ones you made before, so you can go on with them, and offers the ways to make a new one below.
- **Better models for talking heads**: nine realistic people come with the editor, and it reads `.fbx` and `.obj` files besides `.glb`. The skin keeps its wrinkles and pores.
- **3D characters that fit in better**: make a model stronger, heavier or thinner, or change each part of its body. One click matches its colours to the people of the game. See all six sides at once, and turn the body by dragging. `.fbx` and `.obj` models and the ready people work here too.
- **Eyes found by the editor**: when a model has eyeballs, the dots sit on the corners and the lids of its eyes from the start.
- **Sprite sheets are read by the editor**: choose a PNG, and it finds the rows, the frames, the background colour, the size and the foot point by itself. One single picture is enough, for example a screenshot. Sheets with the directions side by side work too, and with **Mark a part** you drag a box over one move in a picture that holds many.
- **Models that lie down**: a 3D model that lies or stands on its head is put on its feet by the editor, and you can correct it with one click.
- **Voices stay in a dialogue**: when you export a dialogue again, the lines you did not change keep their recorded voice.
- **Tutorial**: the new lesson **Make a talking head** goes from the model to somebody who talks.
- **Tutorial**: the new lesson **A person from pictures** shows how to make a character from a sprite sheet or a single picture.
- **Tutorial**: the lesson **A person from a 3D model** goes through it click by click.
- **Tutorial**: the new lesson **Paint the world map** goes from the first lake to a whole new land.
- **Tutorial**: a new lesson, **More to build with**, shows the spray brush, the order on a hex, new scenery, and pieces and stamps of other games. The lesson about the world map has a step for labels.
- **Stamp files**: the sets of other games are no longer locked. Click one, and the editor asks for its folder.

### Fixes

- **From sprite sheets...** with a picture of one figure cut it into strips, and then the screen stayed empty. The picture is taken whole now, and no picture can empty the screen any more.

Everything the editor does is in the full list under **Features** below.

## Features

A number at the end of a line, such as (5.2), is the update that added the feature: 5.2 is version 0.5.2, 6.0 is version 0.6, 6.1 is version 0.6.1, 6.2 is version 0.6.2, 6.3 is version 0.6.3, 6.4 is version 0.6.4, 6.6 is version 0.6.6, 6.7 is version 0.6.7, 7.0 is version 0.7, 7.5 is version 0.7.5, 7.5.6 is version 0.7.5.6, and 8.5 is version 0.8.5. What was fixed or improved in each update is in the notes of its [release](https://github.com/AlfPacinos/SHELTER-Editor/releases).

### What it does

- **Opens every map** of Fallout 1, Fallout 2 and their mods, drawn with the real art of the game.
- **Paints the ground**: floors, roofs, roads and whole deserts, with edges that blend like in the game.
- **Builds houses** in the styles of the game: drag a box, and walls, floor, roof, doors and windows are there.
- **Adds basements and upper floors** to a house, with the stairs or ladder that lead there and back.
- **Draws streets with curbs and prints ruins** taken from the city maps of the game.
- **Makes caves**: paint the floor, and rock, cliffs and boulders form around it. A planner makes a whole cave for you.
- **Plans random encounters**: a finished encounter map with ground, buildings, forest and enemies.
- **Places people, items and scenery** from pictures under the map, and fills chests, lockers and pockets.
- **Makes new characters, items and scenery**, with their own looks, values and texts.
- **Gives people a daily plan**, a fight style, a shop, or a place at the side of the player as a companion.
- **Writes dialogues** as boxes and lines, with moods, memory, skill checks and trade, and lets you play them before they go into the game.
- **Plans quests** and connects them with the dialogues, so the Pip-Boy shows them.
- **Edits the world map**: paints land, rivers and roads, and sets towns, entrances, and who you meet on the way.
- **Links maps** with exits, doors, stairs and ladders: click where a way leads to.
- **Takes your own art**: new walls, doors, tiles, tilesets, and the picture of the main menu.
- **Checks your map** for mistakes that would break it in the game, and repairs many of them.
- **Tests the map in the game** with one click.
- **Works with mods**: read them in the right order, start a new one, and export yours ready to share.
- **Starts total conversions**: a project of its own, built on one or more games and mods.
- **Teaches you**: a tutorial that lights up where to click, a tooltip on everything, and help under **F1**.

### Game data and mods
- **Reads the game directly**: open your Fallout 1 or Fallout 2 folder and the editor reads the game's own archives. Nothing needs to be unpacked. Maps are drawn with the original art and colours. After the first read the prototypes and what the editor learns from the maps (streets, road edges, ruins, caves, house styles, ground and encounter pieces) are kept in a cache file, so the next start has them ready. (6.7)
- **Loads your mods as the game does**: mods from `mods_order.txt`, patch files, sfall files and loose files in the data folder are loaded in the game's own order, so you see the same walls, items, texts and maps as in your modded game.
- **Opens mods without a `master.dat`**: a mod that is started from its own folder finds its game by itself. For any other mod you say once which game it is for, and the editor reads it over that game without installing anything. The game that fits its files best is marked. (7.5.6)
- **Fix-Boy recipes...**: for games with the EcCo mod, whose Fix-Boy lets the player craft things. See all its recipes by category, with the picture of what each one makes. Choose the item, how many, the components and tools (also "this one or that one"), the skills, the time it takes and what unlocks it. Make new recipes or copy one, and let an NPC teach a recipe in a dialogue. The button shows only when your game has the Fix-Boy. (6.4)
- **Several installs**: the editor finds the game folder by itself, and switches to the right install when you open a map that belongs to another one.
- **Total conversion projects**: make a folder of its own for a big mod that takes files from more than one game folder. A source is a game, a mod that is started from its own folder, such as Mutants Rising (7.5.6), or the loose files of a mod (7.5.6). Put the folders in order, and the first one that has a file wins. Tick for each what it gives: maps, art, scripts, sounds or the rest. Quests and dialogues are the project's own, and single files can be taken over from a source. Everything you save goes into the project, never into the source folders. Reports show where each map comes from, which files several folders have, and what is missing. (7.5)

### Open, save and share
- **Open any map**: search the list of all maps in the game, or open a `.MAP` or `.SAV` file from disk. A picture shows you each map before you open it.
- **New maps for both games**: start an empty map in the Fallout 1 or the Fallout 2 format, or change a map from one format to the other.
- **Clean saving**: the editor gives objects their own numbers, tidies the script data and checks the map before it writes the file. The map edges of the Hi-Res Patch are saved next to it.
- **See what Save writes**: before a map is written, the editor lists the files and what changed since it was loaded or saved last: the header, floor and roof squares, objects added, removed or changed, and the map edges. (6.7)
- **Unsaved work is kept**: if the editor closes before you saved, every open map that has unsaved changes comes back the next time.
- **Autosave**: every three minutes a copy of your unsaved maps, dialogue, character, tileset, quests and other open work is kept, so a crash or a power cut costs you little. Maps come back by themselves at the next start; for the rest the editor tells you where the files are. (7.0)
- **Start a new mod** (in **Mods...**): keep your work apart from the game. Give your mod a name, an author and a few words, and the editor makes a folder for it in the game's `mods` folder and adds it to the game's list of mods. From then on maps, dialogues, quests, items, characters and pictures are saved in that folder, and the game plays them at once. You can have several mods, open the one you want to work on, and switch each of them on or off in the game with one click. If an old file in the game's data folder would hide a file of your mod, the editor tells you and can set it aside. Needs sfall or Fallout 2 CE. (6.3)
- **Report conflicts**: see which files more than one of your mods changes. (7.0)
- **Move old work into a mod**: put maps, dialogues and lists that you saved in the game's data folder into one of your mods. The editor lists what is new or changed, you tick what is yours, and each file is copied, compared and only then set aside. Nothing is deleted, and you can put it all back. (6.6)
- **Export as a mod...**: turns your work into a mod you can share. The editor compares your files with the game, lists every map, dialogue, script, quest, item, picture and music file you added or changed, and says why each one is there. Tick what belongs to the mod, and it writes a folder, a `.zip` or both, for sfall's `mods` folder or as loose files, with a readme that tells players how to install and remove it. Then it reads the mod back to check it. (6.2)

### Map view
- **Move around the map**: zoom with the mouse wheel, drag to pan, **Fit** to see all of it, and switch between the three elevations.
- **Hex grid and tile grid**: see the hexes that people walk on and the squares that hold the floor, each with its own opacity.
- **Map tabs**: several maps open at once, as tabs over the map. Click a tab to switch; drag a tab left or right to move it. With many tabs, use < and >, or All for the full list. Each tab keeps its view, elevation and undo steps. The x on the tab or the middle mouse button closes it. The editor always asks first, also when the map is saved. Reopen opens the last closed tab again (Ctrl+Shift+T); Save all saves every changed map after one question (Ctrl+Shift+S); Close all closes every map after one question. (6.7)
- **Hide and show**: hide walls, roofs, objects or critters to work on what is under them. Show the things the game never draws: scroll blockers, wall blockers, exit grids and lights.
- **Living critters**: people and animals on the map play their idle animation every few seconds, as in the game. (6.0)
- **Follow the exits**: double click an exit grid, a ladder or stairs to open the map it leads to, at the place where the player arrives.
- **Object list**: search the objects of the elevation or of the whole map by name, number or kind, and click one to go to it. (7.5)
- **A key for each tool**: change tools without leaving the map. The tooltips and **Options...** list the keys. (7.5)
- **Mini map**: the whole elevation as a small picture in the corner, with a frame around the part you see. Click it to go there. (7.5)
- **Ruler**: click two hexes to see how many steps lie between them. (7.5)

### Paint the ground
- **Paint floor and roof**: pick a tile from a palette with names and pictures, and paint it square by square, or use a ready-made pattern.
- **Fill and erase**: fill a whole elevation, fill a box you drag, or erase floor and roof.
- **Seamless desert**: the game's sand is one big picture cut into tiles. The editor puts every tile in its right place, so the desert shows no seams. (5.1)
- **Road brush**: paint asphalt, sidewalk, dark earth or rough ground in any direction. The edges blend into the ground around them with the game's own edge tiles.
- **Fill the ground**: lay the floor of a whole map in one go, from a template such as desert with rough patches, grass, a farm field or a vault floor. Click **New seed** until you like the result. You can also copy the ground of any map in the game, or save your own as a template. (6.0)
- **Spray brush**: drag over the ground to scatter plants, stones, rocks, weeds, dirt, trash, bones or toxic goo by chance. Set the size and the amount, mix your own from any scenery, and take it away with the same brush. (8.5)

### Buildings
- **Draw building**: drag a box and get a complete house at that size, with walls, corners, floor, roof and the blockers that stop the player. There are 16 styles, among them brick, plaster, metal, shack, adobe, warehouse, vault, Navarro, military base, Enclave, rusty ship and stone temple.
- **Tents**: put up the hide tents of Arroyo or the rag tents of the Vault 15 town and the camps, each with its door on the side you choose. (5.2)
- **Draw wall**: draw single walls in the same styles. They join at the corners. Inside a house, a wall parts it into two rooms.
- **Add door and Add window**: click a wall to put in a door that opens, with its frame, or a whole window. Both always match the style of the wall.
- **Join buildings**: draw a box over part of a house and the two become one, with one floor and roof. Draw it inside a house to make a room, or beside one to share the wall between them. (6.0)
- **Add basement and Add upper floor**: click a room of a house and it gets another floor of the same size, on another level of the map, with stairs or a ladder that lead both ways. Basements lie in dark rock and upper floors in the black, as in the game. A house can have both, or two floors above each other, and several houses share a level. (7.5.6)

### Streets and ruins
- **Draw street**: drag a line and get a city street with curbs, 3, 5 or 7 squares wide, with or without a yellow line, new or half covered by sand. Streets join where they meet, also with the streets of the game's own maps, and the curbs turn round the corner.
- **Print ruin**: click the map to put down a piece of a bombed-out building, like the ones in the game's random encounters in ruined cities. Each piece is copied whole from those maps: broken walls, rubble, weeds, and the sidewalk and floor around it. Pick one from a list of pictures, see it under the mouse before you click, or get a random one each time. Put several along a street to make a ruined town.

### Caves
- **Cave planner**: paint the plan of your cave on a grid seen from above, add its entrances, choose a style and click **Generate cave**. The editor turns the elevation into rock with your cave cut into it: cliffs all round, boulders, floor, blockers, the player start and exit grids. Every part you painted can be reached, and nobody can walk into the rock.
- **Cave brush**: drag on the map to paint a cave floor of any shape. Rock, cliffs, boulders and blockers form round it in the style you choose, strokes that touch become one cave, and the rest of your map stays. (6.6)
- **Cave styles**: the look of the game's own caves, such as the cave encounters, the Vault 13 entrance, the Broken Hills mine, the Umbra cave, the Abbey and the temple under Arroyo.
- **Cave entrances**: 20 to pick from, with pictures: 17 ways out from the original caves, towards every side, and a ladder up, a ladder down and stairs. Desert sand runs from the exit into the cave, as in the game.
- **Cave modules**: see every tunnel, bend, junction, dead end and room that caves can be built from. Edit them with all the editor's tools, copy or hide them, or make your own.

### Random encounter maps
- **Encounter planner**: make a new map for random encounters without drawing it. Choose the land (desert, mountain, coast or city) and how many lots, how much forest and rough ground it has. The editor puts it together from whole pieces of the game's own encounter maps: the border with its exits, sand with grass, forest, a tent with everything round it, a farm house, a corral, a garden, or old streets with ruins. The picture is the real map: drag lots to another place, add others from a list with pictures, paint or clear forest, and move the player's start. **Make this map** opens it in the editor, where every tool works on it. (6.7)
- **Enemies of an encounter**: a group that the game puts near the player, each time a little different, and people or animals that you place yourself, with the weapons and the behaviour of the game's own groups. Say how many come, what they do, how likely it is, from which level of the player, and what the player reads. Pick the squares of the world map where it can happen by dragging over them: the other encounters there stay. It works with every map, also one you drew yourself. (6.7)
- **Your map as a random encounter**: put any map in the game's list of random encounters for a land, also one you drew yourself. The editor sets it up like the game's own encounter maps: music, sounds, and good places where the player can appear. Take it out again with one click. (6.7)

### Your own art
- **Tilesets**: make your own building styles, floor and roof patterns, roads and caves from any pictures in the game, and see the result while you choose. A tileset is a file you can share. (6.0)
- **New pictures**: add walls and tiles of your own, from PNG or FRM files, to the game and use them in tilesets. (6.0)
- **New scenery**: make scenery from your own PNG or JPG, or a mirrored, larger or smaller copy of an object of the game. You see it beside a person before it goes into the game, and choose if it blocks the way, lets shots pass or lies flat. (8.5)
- **Pieces from other games**: copy walls, scenery, containers and floor tiles of another Fallout game or total conversion into yours, with their pictures, names and values. They get new numbers at the end of your lists, and pictures you have already are not added twice. (8.5)
- **Characters from a 3D model**: choose a `.glb`, `.fbx` or `.obj` model of a person, and the editor draws all its moves in the style of the game, from six sides and with ten kinds of weapons, moving like a man or a woman (moves by FOnline 3D). The weapons look like those of the game. It uses the skeleton of the model or finds the joints itself. Set the height, brightness, contrast and colour beside a person of the game, make the body stronger, heavier or thinner, match its colours to the people of the game with one click, and try every move from all six sides before you make them. An example body and nine ready people come along. (8.5)
- **Characters**: add your own critters from sprite sheets or FRM files, and change them later. The editor finds the rows and frames of a sheet by itself. One picture of the standing pose is enough: the editor makes the other moves the game needs, or borrows them from a critter you choose. Watch it walk beside a critter of the game before you use it, and save it as a file for other people. (6.0)
- **Sounds and aimed shots of a new character**: it can take over the sounds of any critter of the game, and gets a green picture of its own for the window of aimed shots. (8.5)
- **Check moves...**: every move of your character from all six sides, frame by frame, with a list of what to fix: missing moves, uneven frames, colours that flicker, figures cut off by their cell, moves that do not start like the standing pose, get-ups and bleeding that do not fit the fall. (7.0)

### Objects, items and people
- **Place objects**: search all walls, scenery, items and critters of the game by name, with their real pictures. A see-through picture shows where the object will stand, and **R** turns it.
- **Edit any object**: click it and change its place, direction, picture, light, script and all the data of its type.
- **Pick from the map**: press **Q** over an object or a tile to place or paint another one like it, turned the same way. (7.5)
- **See where a picture comes from**: split the strip of sprites under the map by the game itself and by each of your mods, and read on each picture which mod added it. A map made only with pieces of the game works without mods. (7.5.6)
- **Recent and favourites**: the last 24 things you placed or painted, and those you marked with a star, in a tab of their own below the map. Each game folder has its own. (7.5)
- **Menu of an object**: right click an object to edit it, open its contents, place another, copy its properties, duplicate, turn or delete it. (7.5)
- **In front or behind**: choose which object covers the others when several stand on one hex. (8.5)
- **Several objects at once**: Shift + click objects or draw a box around them, then move, turn, duplicate or delete them together. (7.5)
- **Copy properties**: give one object the flags, light and script of another with two clicks. (7.5)
- **Select area**: drag a box over a house or any other part of a map. Then move, copy, paste, duplicate or delete it, also to another elevation or another map. People, scenery and items in it can be turned. (6.2)
- **Stamps**: save the selection as a stamp, with its floor, roof, objects, items and scripts, and put it down on any map, also after a new start. Each stamp is a small `.map` file; remove one from the list with its ×. (6.7)
- **Stamp files of M.U.C.K. and Gecko**: browse the ready-made buildings, ruins, junkyards and graveyards of these two editors as pictures, and put them on your map with their floor, roof and furniture. They are sorted by game and kind, and the editor shows which sets fit the open game. (7.5.6)
- **Stamps of other games**: put a stamp that was cut from another game, such as Sonora or Olympus, on your map. The editor brings along the pieces and tiles your game lacks. (8.5)
- **Main menu art**: put your own PNG or JPG behind the main menu of Fallout 1, Fallout 2 or your mod. Zoom and move it in a preview with the buttons, choose a normal or a wide picture for the Hi-Res Patch, and take it out again whenever you like. (7.5.6)
- **Contents window**: double-click a container or a critter on the map, and a window shows what it holds: a picture of each item, how many, the weight and the value. You can add, change and remove items there, and open a bag or box that lies inside. (6.7)
- **Containers and inventories**: open any container or critter and add items by name, change how many there are, take them out or sort them. The editor shows the weight, the value and the space that is left. **Collect loose items** gathers what lies on the map into a container.
- **Items and scenery...**: change every value of any item or piece of scenery, such as its name, description, pictures, price, damage, armor and light, all with plain names. **Duplicate...** makes a new one from an existing one, with its own name and description. **Restore the original** brings the old values back. (6.0)
- **Blockers for walls and scenery**: walls, tables, beds, cars and other wide things get the invisible blockers that keep the player from walking through them. Coloured hexes show what will be blocked before you click, and the blockers move and go with their object.
- **A critter's day**: select a critter and say what it does at which hour: stand somewhere, walk a round, wander about or be away. Click the hexes of its way on the map. It can also guard a place: it warns the player who comes too near and attacks after the last warning, unless your conditions let the player pass. The editor writes the script, and the critter keeps the dialogue it had. (6.6)

### Make a map playable
- **Player start and exits**: choose where the player arrives, and draw exit grids that lead to another map or to the world map.
- **Use items on scenery**: select an object on the map and click **Use an item on it...**. Pick the item, or bare hands, and say what happens: the player reads a message, the item is used up, the object shows another picture, opens, is unlocked or is gone, the player climbs to another place or map, and any reward or quest step you like. Add conditions or a skill roll, let it work only once, or only after something else was done, such as climbing down a well once a rope is tied to it. The editor writes the script, compiles it and gives it to the object, and you can open it again to change it. (6.6)
- **Skills on scenery**: the player can also use a skill on an object, such as Repair on a generator or Lockpick on a gate, with the same choice of what happens. An object that has a script already can keep it, with your uses added in front. (6.6)
- **Connect by clicking**: select a ladder, stairs or an exit grid and click **Pick on the map...**. Choose the map, click the hex where the player arrives and turn the arrow. On the same map the editor can also make the way back: it puts the matching ladder, stairs or exit grids at the other end and links them. (6.2)
- **Map music**: choose the music of the map from a list. The editor also adds a new map to the game's list of maps, which it needs for this (Fallout 2). (6.1)
- **Listen and add music**: play a track inside the editor before you choose it, and add `.acm` files of your own to the game. (7.5)
- **Map settings**: the map's script, its variables, how dark it is, and where the view stops with the Hi-Res Patch.
- **Check tab**: looks for everything that could break the map: broken data, missing scripts, a blocked start, exits nobody can reach. **Show** takes you to the place and **Fix** repairs simple problems. **What is missing** gives friendly hints, such as no music or a ladder that leads nowhere.
- **Fix in all maps**: repair wrong exit grids, hit points below 0, map edges and start directions on every map of the game folder. A preview lists the maps before anything is written. (7.0)
- **Replace a prototype**: put one wall, item, critter or piece of scenery in the place of another, on this map or on all maps of the game folder. Each gets the look and the values of the new one, and keeps its place, script and inventory. (7.0)
- **Check my mod...**: checks everything you changed together, not only the open map. It finds maps that use scripts, art or items nobody has, exits to maps that do not exist, dialogue lines without a text and quests that cannot start or end, and takes you to each place with one click. (6.6)
- **Test in Game**: one click puts the map into your Fallout 2 folder and starts the game on it. You choose which program it starts, such as `fallout2.exe`, `fallout2HR.exe`, Fallout 2 CE or the one of your mod, and the editor remembers it for each game folder. **Restore game files** puts everything back afterwards.
- **Test in Game for Fallout 1**: the map is written under its own name and in place of the first map, `V13ENT.MAP`, and your game starts. Choose New Game to stand on it. **Restore game files** puts the old map back. (7.0)
- **Test from here**: point at a hex and press **T** to start the game right there. Give the player what the test needs: items, skills, SPECIAL, experience, and quests at the stage you want to try. Your own map does not change. (6.6)

### Dialogue designer
- **Conversations as a picture**: what the NPC says and what the player can answer are boxes joined by arrows. Drag the boxes, change the order of the replies, zoom out to see all of it.
- **Templates**: start with a greeting, a shop, a quest giver or a follower, ready to change. (7.5)
- **Arrange, find and replace**: put the boxes in tidy columns, find a box by its words, and change a word in all lines and replies at once. (7.5)
- **Problems**: a list of everything that is wrong in the dialogue. Click a line to go to its box. Boxes that nobody can reach, and places where the player can only go round in circles, have a coloured border. (7.5)
- **Duplicate**: use a dialogue of yours as the start of the next one. (7.5)
- **Conditions**: show a line or a reply only when something is true: skills, SPECIAL stats, perks, karma, items, money, quest stages, party members, time of day, health and many more. Join them with "and" or "or".
- **Results**: a reply can give or take items, make the NPC hand over something it carries, give experience, change karma or a quest, open barter, start a fight, heal, pass time, open a place on the world map and more. Each result can have conditions of its own.
- **Skill and stat rolls**: let the player try something, with one branch for success and one for failure.
- **Smart and dumb replies**: give different answers to clever and to slow characters, as the original games do.
- **Several wordings**: write a reply in more than one way, and the game picks one by chance. (6.0)
- **Go back**: a reply can return to what the NPC said before. (6.0)
- **Followers**: turn any NPC into a companion from its dialogue, in your own conversations and in those of the game. **Make this NPC a follower** adds a reply that asks it to come along and a small talk to say "wait here", "stay close", "give me some space" and "we should go separate ways"; you can change every word. The NPC walks after the player, runs when it is far behind, waits where you leave it and gets its old team back when it goes. It only joins when the party has room, which depends on Charisma as with the game's own companions. You can also put it in the game's list of companions, so the player can tell it how to fight. (6.6)
- **Levels and combat for followers**: let a companion gain hit points, skills and armor as the player gains levels. Choose how it fights: its mood, its weapons, how far it goes, whom it attacks, when it flees and which drugs it takes. Write the lines it says when it is hit, attacks or runs away. (6.6)
- **Shops**: turn an NPC into a trader. Choose the goods with their numbers and chances, how much money it has, and after how many days it gets new stock. One click adds the reply that opens the trade screen. (6.6)
- **Delivery quest in one step**: choose the item, the reward and the place in the Pip-Boy. The editor adds the quest and the whole dialogue for it: taking the job, handing over the item and getting paid. Then change the words. (6.6)
- **NPCs that stop talking to you**: after a reply, an attack, a theft or anything else you choose, an NPC never talks to the player again and only shows a line over its head. (6.0)
- **Empathy colours**: replies are blue when they please the NPC, green when they change nothing and red when they make it angry, like the Empathy perk in the game. (6.0)
- **Talking heads**: give any critter that talks one of the game's animated heads, chosen from pictures, with a background. (6.0)
- **New talking heads from a 3D model**: choose a `.glb` model of a head or a whole person, and the editor draws all 117 pictures of a talking head in the colours, size and light of the game: neutral, good and bad mood, the changes between them, blinking, looking aside, and nine mouths. It finds the eyes, the nose and the mouth by itself; you correct them by dragging dots, or show the face with three clicks. It uses the face moves of the model, or gives it some, with teeth, a tongue, eyelids and shoulders in a shirt. A preview shows it in the dialogue window beside a head of the game. (8.5)
- **Voices for dialogues**: add your own recordings (`.wav`) to the lines of a dialogue. The editor cuts the silence, sets the loudness, writes the `.acm` sound and the `.lip` file, and puts the name of the sound into the dialogue. The lips follow the words of the line in English, or the sound alone for any other language. (8.5)
- **Your own script lines**: run your own code when a reply is chosen or a line is spoken, typed in or loaded from a file. (6.0)
- **Test / Simulate**: talk through the conversation inside the editor, with a test character whose skills, stats, items and perks you set. It tells you why a reply is hidden, and you can start at any box.
- **Open the game's own dialogues**: load the dialogue of any character in the game, change it and write it back. What the editor cannot show stays as the game has it. (6.0)
- **Change single nodes**: fix or add to a dialogue of the game or of another mod without replacing the whole script. Only the nodes you edit or add go into the NPC's script; every other part keeps its code. A reply of yours can lead to any node of the old dialogue. The editor keeps your changes, puts them into a newer version of that script when the mod is updated, tells you when the mod changed the same node, and can take them out again. (6.4)
- **Export and Add to the game...**: writes the script and the text the game needs. With sfall's script compiler it also makes the finished script. For a new conversation, one click adds it to the game's list and gives it to the NPC you selected.

### Quest editor
- **Pip-Boy quests**: add and edit the quests in the player's Pip-Boy: the place, the text, and the stages that show the quest and mark it as done. New quests get their own variable in the game's files.
- **Stages as a picture**: every stage is a box in a row. Give the stages names, and see which boxes of the open dialogue check or set them. **Find stages** names those that the game's scripts use. (7.5)
- **Quest plan**: write down goals, rewards, a failed stage, notes for each stage and the quests that come first. The plan is kept with your quests and does not change the game by itself. (7.5)
- **Quest templates**: use the stages, goals and rewards of one quest for the next. (7.5)
- **Make dialogue for this quest**: one click makes a conversation that offers the quest, takes it back and pays the rewards. **Quest from this node** goes the other way and makes the quest entry from the replies of a box. (7.5)
- **Check story**: compares the open dialogue with the quests and tells what does not fit together. (7.5)
- **Find who uses it**: see which scripts of the game start a quest, move it on and finish it, and get a warning when a stage can never be reached. (6.6)

### World map editor
- **Maps of Fallout 1**: the first game keeps the places of its world map inside the program, so they cannot be changed. The editor lists all its maps by number, and opens the one you click. (7.0)
- **Places on the world map**: see all Fallout 2 locations on the real world map, drag them to a new place, change their name, size and entrances, decide which ones the player knows from the start, and add new ones.
- **Open the map of a place**: double click it on the world map. (7.5)
- **Paint the land**: put down squares of sea, plain, mountains, snowy mountains, river and road on the world map. Each square adapts to its neighbours and to the old map: coasts go round, mountains join, rivers and roads connect. New land is cut from the game's own map, so it fits the art of Fallout 2 and of each mod. A free brush adds small things. (8.5)
- **Copied land**: take any part of this world map, or of the map of another game, turn or mirror it, and put it down elsewhere. It goes over into the land around it. Keep pieces for later. (8.5)
- **Own grounds**: make a swamp, a forest, ash or a toxic sea from a part of a map or a picture of yours, with its own colours, edge and height. Say if one can walk there and which random encounters it has. (8.5)
- **A whole new land**: the editor makes a world map by chance, with as much sea, mountains and rivers as you like. You can also lay your own picture over the map, or save the map as a picture. (8.5)
- **Into the game and back**: the painted map goes into your game or mod with its pictures, the places where nobody can walk, and the ground of each square. One click brings the old map back, and the painting is kept. (8.5)
- **Town labels**: type a name and the editor draws the label for the list of towns, in the style of the game. (8.5)
- **Random encounters**: see on the world map whom the player can meet on each square and how often. Change the encounters: which groups, how many, how far away, whether they fight each other, and from which level or quest stage on. Build groups of your own from any critters, with what they hold and carry, and paint a table onto other squares by dragging. (6.6)

### Text files
- **Find text...**: search every dialogue `.MSG` and script `.INT` of the open game folder and its mods, and the maps, for a word or a name. Dialogue matches show the line number and text; click the file name to open its text. Script matches show the words around them. Map matches find the map script and the names of the objects on the map; click one to open the map at that object. (6.7)
- **Replace words in all texts**: type the old and the new word, look at the list of files and places, and write them all after one question. It works in dialogues and the texts of the game, never in scripts or maps, and keeps the old files as `.bak`, `.bak.2` and so on (up to 5 copies). (7.0)
- **Message editor**: edit the game's `.MSG` text files line by line, for any text in the game. Lines you do not change stay exactly as they were.

### Help and safety
- **Help (F1)**: a manual inside the program, with an index of 10 chapters, over 60 how-to pages and a search. **F1** opens the page about the tool you are using.
- **Tooltips**: hold the mouse over any button, tool, tab, switch or field to read what it does.
- **Undo and redo**: take back your last 200 steps on the map. Each open map tab keeps its own steps. For every unsaved map tab the last 50 steps are kept with its recovery copy and come back after a restart. The cave planner, the world map editor and the dialogue designer have their own undo.
- **History**: all steps of the open map in a list, by name and newest first. Click one to go back before it, however many steps that is, and forward again. (7.0)
- **Snapshots**: copies of a map under a name of your own, kept until you delete them. Each opens in a new tab, beside the map as it is now. (7.0)
- **Backups**: when the editor replaces a file of the game, it keeps the old one. The very first stays as `.bak` for ever, and the four newest after it as `.bak.2` to `.bak.5`. (7.0)

### Not ready yet
- A map generator for towns and villages. For random encounters there is the **Encounter planner**.

### The program
- **Windows program or Unity project**: run `SHELTER.exe`, or open the project in Unity 6 and press **Play** in any scene. Both give the same full-screen editor.
- **Start screen**: go on with a recent map, each with a small picture, make or open a map, start or open a project, choose the game folder, or take the tutorial. You can turn it off. (5.2)
- **Tutorial**: learn the editor in short lessons: your first map, changing what is on it, streets and ruins, caves, exits and ladders, three lessons about dialogue (writing one, moods and memory, and putting it in the game), quests and trade, daily plans and companions, the world map, your own items and looks, your own mod, total conversion projects, working faster on the map, tools for stories, and handy tools such as undo history, move checks and text replace. You work with the real editor. A strip at the bottom of every screen says what a step is for and lists every click of it in order, with the names of the buttons in colour. **Show me** opens the right tool or screen, and the next step comes by itself when the last one is done. A checklist at the top right shows all steps of the lesson and ticks them off; click a step to go to it. Finished lessons are remembered. (6.7)
- **Light in the tutorial**: every step lights up the next thing to click, type in or drag on, with a sign beside it, and tells you when to scroll. (7.5)
- **UI size**: slider and -/+ buttons make all text, buttons and panels from 100% to 160% bigger. The map itself stays sharp. (5.1)
- **Flexible layout**: drag the edge of the side panel to make it wider or narrower, and show one or two rows of sprites under the map.
- **Menus**: File, Edit, View, Create and Help. Create lists all the big tools: characters, talking heads, dialogues and quests, world map, encounter planner, cave planner, items and scenery, new scenery, tilesets, stamps, pieces from other games, main menu art and Fix-Boy recipes. (8.5)
- **Tool column**: every tool with a picture, its name and its key at the left of the map, and only its own settings at the right. (8.5)
- **Personalities for talking heads**: eight ready ones, from commanding to nervous, each with its own face, three moods and gestures while it waits. All of it can be changed with sliders and saved as your own. (8.5)
- **Foldable panels**: click the title of a part of the side panel to fold it away. The editor remembers it. (7.5)
- **Status line**: the tool, the elevation, the zoom and if the map is saved, at the bottom of the window. (7.5)
- **Go on where you stopped**: the saved maps that were open come back as tabs after a new start, each with its zoom, place and elevation, and the start screen lists your last map files. (7.0)
- **Options...**: the size of the text, the start screen, the game folder and a list of all keys, on one screen. (7.0)
- **What's new...**: read inside the editor what each published version brought. It is loaded from GitHub only when you open it. (7.0)
- **Recover unsaved work**: a copy that could not be opened after a crash waits on the start screen, and opens beside your other maps. (7.0)
- **Report a problem...**: save a small text file with the version, the open maps, the mods, the screen and the last errors, for when something goes wrong. The folders of your computer are left out. (7.0)
- **Open cache...** (under Options): see the files the editor keeps to start faster, how large they are, and clear them. Maps and mods do not change. (7.0)

See **[USER_MANUAL.md](USER_MANUAL.md)** for the full user manual. Open it from the editor with the **User manual** button in the Check tab, or read the in-tool **Help (F1)**. The manual must be updated with every new feature: see section 17 of the manual and `AGENTS.md`.

## Start

1. Open this Unity project in Unity 6.
2. Open a scene (for example `SampleScene`) and press **Play**. The editor opens in the **Game** view by itself.
3. If the game folder is not found, click **Choose the Fallout folder...** on the start screen and select the folder that contains `master.dat` and `critter.dat`, or the folder of a mod.
   For example: `D:\Games\Fallout 2` or `C:\Program Files (x86)\Steam\steamapps\common\Fallout`.

When game data is loaded, the editor reads prototypes, names, tile names, scripts, dialogue files and maps directly from the archives and loose files. It reads Fallout 1 DAT1 archives (`master.dat`, `critter.dat`) and Fallout 2 DAT2 archives. For Fallout 2, mods are read in the same priority order as the game: `master_patches`, `critter_patches`, `mods\mods_order.txt` (folders and `.dat` files in one order), `[ExtraPatches]` `PatchFileXX` in `ddraw.ini`, `patchXXX.dat`, `sfall.dat`, `critter.dat`, `f2_res_patches`, `f2_res_dat` and `master.dat`. You do not need to unpack the archives. With the supplied Fallout 2 folder, 14 mods load (RPU, EcCo and more). With the Fallout 1 folder, 2684 prototypes, 960 scripts and 1621 tile names load.

## Editor choices

- **New map game:** Fallout 1 (MAP version 19) or Fallout 2 (MAP version 20).
- **Sfall:** adds Sfall checks in the Check tab. Sfall uses the standard MAP format, so no extra file is written.
- **Hi-Res Patch:** the editor edits and writes the `.edg` map edge file next to the `.MAP` file on save. The game needs this file for correct map edges with the high resolution patch.

## Make a map

1. Select the game format, Sfall and Hi-Res Patch choices.
2. Click **New**, or open a map from the game data with **Open from Game**.
3. Paint tiles with the tools at the left, or place prototypes in the **Objects** tab.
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

1. Open the **Story** tab at the right and click **Open story editor**.
2. Click a dialogue name from the game data to edit it, or click **New dialogue**.
3. Each line has a message ID, a sound ID (usually empty) and text. Scripts show a line by its message ID.
4. Click **Save to game folder** to write `data\text\english\dialog\<NAME>.MSG`. The game reads this loose file before `master.dat`. **Save As...** writes the file to any folder.

The file uses the original `{id}{sound}{text}` format with CRLF line ends. Comments, empty lines and the original line wrapping are kept: an unchanged file saves byte for byte. A changed message is written on one line.

## Test a map in the game

1. Load the game folder and a valid map (the Check tab must show no errors).
2. Click **Test in Game**. The editor writes the map to `<game>\data\maps\<NAME>.MAP` (and `.edg` with Hi-Res Patch), sets `StartingMap` in `[Misc]` of `<game>\ddraw.ini` (and the start map in `data\config\game#patch.cfg` when the engine has that file), and starts the program you chose in the **Check** tab.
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
- The Play mode editor has a dialogue designer (node graph, conditions, actions, a test character simulator, export to .SSL and .MSG), a quest editor (quests.txt, quests.msg, global variables), a world map editor (Fallout 2 locations and entrances in city.txt, drawn on the world map), a container editor with item weights, map tools (fill, fill selection, erase, road brush with edge tiles learned from the game maps, wall blockers, exit grids), a Show menu on the map, map pictures when browsing maps, Draw street (cross-sections learned from the game maps, such as New Reno) and Print ruin (pieces copied from the city encounter maps). Double clicking an exit grid opens the map it leads to. The Cave planner paints rooms, tunnels and exits on a top-view grid and generates the cave from cells of the original caves (CAVE6, CAVE7, the Abbey, Vault 13 and others); the self test generates a planned cave in four styles. The self test learns road edges, streets, cave pieces and ruins from the game maps and renders streets, a cave and ruins to PNG files; the GUI test clicks a map bar switch with a real mouse event in Play mode.
- The self test checks that the canvas keeps its size and click mapping through IMGUI Layout passes (these used to send clicks in the Play mode editor to the wrong hex and redraw the map twice per frame), and that the hover outline sits on the hex under the mouse. The GUI test checks the same in Play mode.
- Every real map the self test reads is compared field by field with the original file after one rewrite: all data is kept. The bytes can differ because the editor writes clean maps (objects sorted by tile, padded script blocks, cleared program pointers and unused name bytes).
- The self test passes in Unity batch mode with the supplied Fallout 2 game folder. It covers Fallout 1/2 new-map round trips, scripts, inventory, `.edg` files, validation, the prototype database, six clean Fallout 2 maps and 12 more sample maps from the game archives.
- The self test covers the dialogue format and one real Fallout 2 dialogue file (802 names listed), and the `StartingMap` change and restore on a test copy of `ddraw.ini`. The self test does not start the game engine.
- The self test loads the mods from `D:\Games\Fallout 2\mods\mods_order.txt` (14 mod entries) and checks mod priority (later mods override earlier mods), mod dialogue files, prototypes from the modded lists with 0 missing files, a map from the RPU archive (`ABBASEM.MAP`), and real maps now read from the modded archives. A separate test with a temporary game folder checks the full load order with loose folders and small test archives: `master_patches`, `mods_order.txt` with mixed folder and `.dat` entries, `PatchFileXX`, `patchXXX.dat`, `sfall.dat`, `critter.dat`, `f2_res_patches`, `f2_res_dat` and `master.dat`. It also finds the Fallout 2 engine (`fallout2.exe`) for **Test in Game**.
- The self test covers the map canvas math with a test texture: fit centering, texture row orientation, marker positions for objects and the entrance, elevation filtering, screen-to-hex and screen-to-square clicks, zoom anchor and pan delta.
- The self test covers the inventory sorter and storage containers with test prototypes: sorting and stack merge, partial stack move with a new object ID, move all, equip flag clear, collecting loose items, validation, and map write/read round trip. Collecting items was not tried in the game engine.
- The self test also passes with the Fallout 1 game folder. Fallout 1 DAT1 archives load 2684 prototypes, 960 scripts, 1621 tile names, 621 dialogue names, 77 storage container prototypes and 72 map names with 0 missing prototypes. It reads a real Fallout 1 dialogue file (`ABEL.MSG`), and all 72 Fallout 1 maps (version 19) parse, rewrite with all their data, are byte-stable after the first rewrite, and validate with no errors. It finds `falloutw.exe` and confirms that it is not used for **Test in Game**.
- **Test in Game** for Fallout 1 was tested for the files it writes and puts back, not in the Fallout 1 engine.
- A GUI test (`FalloutMapGuiTest`, see the manual, section 16) passes in the Unity 6000.6.12f1 editor with the Fallout 2 folder: in Play mode the editor starts, loads the game data, opens the map, paints and undoes, and keeps a copy of the unsaved map when Play mode stops.
- The GUI test sends events to the window; it does not press real keys. The Delete key, the Story tab and Test in Game were not tried in the GUI test. A map made with 0.6.2 (street, house, doors, ladder, cave, dialogue) was loaded and walked through by a script in Fallout 2 CE, also from an exported mod. It was not played by hand, and not tried in the original engine.
