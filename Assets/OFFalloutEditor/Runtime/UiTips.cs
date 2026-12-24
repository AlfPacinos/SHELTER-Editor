using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Tooltips for the Play mode editor, by the label of the control (or a key such as "Hide:Walls").</summary>
    public static class UiTips
    {
        private static readonly Dictionary<string, GUIContent> cache = new Dictionary<string, GUIContent>();

        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            // Top bar
            ["New"] = "Start a new empty map for the game chosen on the line below.",
            ["Open Map..."] = "Open a .MAP or .SAV file from disk. Click a file once to see a picture of it.",
            ["Open from Game..."] = "Open one of the game's own maps (from the game data and mods).",
            ["Save"] = "Save the map to its file. Errors in the Check tab stop the save.",
            ["Save As..."] = "Save the map to a folder you choose (with its .edg file when Hi-Res Patch is on).",
            ["Undo"] = "Take back the last change (Ctrl+Z).",
            ["Redo"] = "Do the last undone change again (Ctrl+Y).",
            ["Game Folder..."] = "Choose the Fallout folder (the one with master.dat). The editor reads art and objects from it.",
            ["Test in Game"] = "Write the map into the game folder and start Fallout 2 on it (needs sfall), with the program chosen in the Check tab. Choose New Game there.",
            ["World Map"] = "Edit the places on the Fallout 2 world map (data\\city.txt).",
            ["Help (F1)"] = "How to use the editor: an index of pages. F1 opens the page about what you are doing.",
            ["Options..."] = "UI size, start screen, game folder and a list of all keys.",
            ["What's new..."] = "What each published version brought, loaded from GitHub.",
            ["Reload"] = "Load the history again.",
            ["Show the start screen at start"] = "Show the start screen when the editor opens.",
            ["Quit"] = "Close the program (Ctrl+Q). It asks first when something is not saved.",
            ["UI smaller"] = "Make all text, buttons and panels smaller. The map keeps its size.",
            ["UI bigger"] = "Make all text, buttons and panels bigger. The map keeps its size.",
            ["Sfall"] = "Turn on if your game uses sfall. The checks then accept sfall's extras.",
            ["Hi-Res Patch"] = "Turn on if your game uses the Hi-Res Patch. Saving then also writes the map's .edg edges file.",
            // Tabs
            ["Tab:Map"] = "Map name, game, start point, map script, elevations and view switches.",
            ["Tab:Build"] = "All drawing tools, the active elevation and the floor and roof brush.",
            ["Tab:Objects"] = "Find and place objects, edit the selected object and what it carries.",
            ["Tab:Variables"] = "The map's global and local variables and script lists.",
            ["Tab:Check"] = "Problems in the map. Errors must be fixed before saving.",
            ["Tab:Dialogue"] = "NPC dialogue designer, quest editor and game text files.",
            // Tools
            ["Tool:Select"] = "Click an object to select and edit it. Right click switches to Select and back.",
            ["Tool:Paint floor"] = "Click or drag to paint floor tiles with the brush.",
            ["Tool:Paint roof"] = "Click or drag to paint roof tiles with the brush.",
            ["Tool:Place object"] = "Click a hex to place the picked object. R turns it.",
            ["Tool:Delete object"] = "Click an object to delete it (with its script and inventory).",
            ["Tool:Set entrance"] = "Click a hex: the player starts the map there.",
            ["Tool:Draw building"] = "Drag a box: a whole house of the chosen style is drawn, with floor and roof.",
            ["Tool:Draw wall"] = "Drag a straight wall of the chosen style. Closing a box makes a house. Inside a house it parts two rooms.",
            ["Tool:Add door"] = "Click a straight part of a house wall to put a door of the same style there.",
            ["Tool:Add window"] = "Click a straight part of a house wall to put a window there. It never adds a door or covers one.",
            ["Tool:Fill"] = "Click a square: the area of the same tile around it gets the brush tile.",
            ["Tool:Fill selection"] = "Drag a rectangle: all of it gets the brush tile.",
            ["Tool:Erase"] = "Drag to clear floor or roof squares.",
            ["Tool:Road brush"] = "Drag to paint road, sidewalk, dark earth or rough ground. The edges get the game's broken edge tiles.",
            ["Tool:Wall blocker"] = "Click or drag to add invisible blocking hexes, to close gaps.",
            ["Tool:Exit grids"] = "Drag along a row or column to place exit grids to the map set below.",
            ["Tool:Draw street"] = "Drag along a row or column to draw a street with curbs, like New Reno. It joins the streets it meets.",
            ["Tool:Print ruin"] = "Click to place a ruined building piece from the city encounter maps.",
            ["Test character (changes apply on Restart)"] = "Show or hide the skills, stats, items and variables of the character you test the dialogue with.",
            ["Fit map to view"] = "Zoom and move the view so the whole map shows.",
            ["Cancel"] = "Close this without doing anything.",
            ["OK"] = "Close this message, or go ahead with what it asks.",
            ["Down"] = "Move this down in the list.",
            ["x"] = "Remove this line.",
            ["On"] = "Whether the player can use this entrance from the start.",
            ["Use line"] = "This dialogue already has a line in scripts.lst: use its number.",
            ["Elevation present"] = "Turn this level of the map on or off. Turning it off removes everything on it.",
            ["Add to inventory"] = "Put the object picked in the list into the selected container or critter.",
            ["[Folder]"] = "Open this folder.",
            ["Open picked map"] = "Open the map in the picture as a copy; the game's file does not change.",
            ["Entrance picture"] = "Pick this entrance, then click the grid to place it. Ladders and stairs go inside a room, and lead nowhere until you set it in the Objects tab.",
            ["Module picture"] = "Click to select this module, double click to edit it. * marks yours.",
            ["Pick:planstyle"] = "The game cave whose look the new cave gets. With Cave walls on Cave modules, its own modules are used first, and caves with the same art fill in the rest.",
            ["Pick:modulestyle"] = "The cave whose modules are shown here. It is the same choice as in the cave planner.",
            ["Pick:cavestyle"] = "The game cave the brush copies.",
            ["Pick:streetkind"] = "How wide the street is, with or without a yellow line, new or worn by sand.",
            ["Pick:roadfamily"] = "What the brush paints. Rough ground takes a road away again.",
            ["Pick:toolroof"] = "Whether the tool works on the floor or on the roof.",
            ["Pick:start"] = "The node the dialogue starts on when the conditions below are true.",
            ["Pick:wm"] = "The map this entrance opens.",
            ["Pick:iq"] = "The Intelligence the player needs to see this reply.",
            ["Pick:target"] = "Where the dialogue goes after this reply.",
            ["Pick:graphback"] = "The picture behind the talking head.",
            ["Pick:critterback"] = "The picture behind the talking head.",
            ["Pick:check"] = "Roll a skill or a stat when the player picks this reply.",
            ["Pick:checkref"] = "The skill or stat that is rolled.",
            ["Pick:fail"] = "Where the dialogue goes when the roll fails.",
            ["Pick:rolls"] = "Roll the dice, or make every roll pass or fail.",
            ["Pick:gender"] = "The gender of the test character.",
            ["Pick:simskill"] = "The skill of the test character to change.",
            ["Pick:qplace"] = "The place this quest is listed under in the Pip-Boy.",
            ["Cave modules..."] = "See the tunnels, bends, junctions and room pieces Generate cave builds from. Edit them, hide them or make your own.",
            ["Back to planner"] = "Go back to the cave plan.",
            ["New module"] = "Make a module from plain floor with rock around it.",
            ["Edit module"] = "Open this module as a small map. Your own map waits, unchanged, until you go back.",
            ["Edit a copy"] = "Make a new module that starts like this one; this one stays as it is.",
            ["Do not use"] = "Hide this module: Generate cave never picks it. You can use it again later.",
            ["Use again"] = "Let Generate cave pick this module again.",
            ["Restore original"] = "Delete your version and use the piece of the original cave again.",
            ["Delete module"] = "Delete this module you made.",
            ["Save module"] = "Keep the module. Generate cave uses it from now on; caves already made do not change.",
            ["Back to modules"] = "Close the module and get your own map back.",
            ["Modules:All"] = "Every module of this cave style. Yours come first.",
            ["Modules:Rooms"] = "Parts of rooms: their floor reaches a corner of the frame.",
            ["Modules:Tunnels"] = "Modules open on two sides: straight tunnels and bends.",
            ["Modules:Dead ends"] = "Modules open on one side.",
            ["Modules:Junctions"] = "Modules open on three or four sides.",
            ["Modules:Mine"] = "Modules you made or edited.",
            ["Modules:Hidden"] = "Modules that Generate cave does not use.",
            ["Cave planner..."] = "Open the cave planner: paint the cave floor and place entrances from above, then Generate cave builds it.",
            ["Cave:Floor"] = "Paint cave floor: where people can walk. The brush fills whole grid cells (5 x 5 floor squares).",
            ["Cave:Entrance"] = "Place the entrance picked in the list: a cave mouth from the game with exit grids to the world map, or a ladder or stairs. A cave needs at least one.",
            ["Cave:Erase"] = "Turn cells back into rock, or remove an entrance.",
            ["CaveSize:1"] = "Paint one small grid cell (5 x 5 floor squares): a narrow tunnel.",
            ["CaveSize:2"] = "Paint 2 x 2 cells: a wide tunnel.",
            ["CaveSize:3"] = "Paint 3 x 3 cells: a small room.",
            ["CaveSize:4"] = "Paint 4 x 4 cells: a room.",
            ["Cave walls"] = "Cliff line: one unbroken cliff round the floor (best for most caves). Cave modules: pieces of 10 x 10 squares cut from the original caves, which you can edit.",
            ["Clear plan"] = "Erase the whole cave plan. The map does not change.",
            ["Undo plan"] = "Take back the last change to the cave plan (Ctrl+Z).",
            ["Redo plan"] = "Do again what Undo plan took back (Ctrl+Y).",
            ["Generate cave"] = "Turn the active elevation into rock and build the planned cave: floor, cliffs, boulders, blockers and the entrances you placed. Undo takes it back.",
            ["Seed"] = "A different number gives a different cave from the same plan.",
            ["Tool:Draw cave"] = "Paint the cave floor; rock, cliffs and boulders form around it.",
            // Map bar
            ["Zoom -"] = "Zoom out (or turn the mouse wheel).",
            ["Zoom +"] = "Zoom in (or turn the mouse wheel).",
            ["Fit"] = "Show the whole map.",
            ["Hide:Walls"] = "Hide walls in the editor only, to see inside. The map keeps them.",
            ["Hide:Roofs"] = "Hide roofs in the editor only, to see inside buildings.",
            ["Hide:Objects"] = "Hide items, scenery and other objects in the editor only.",
            ["Hide:Critters"] = "Hide critters in the editor only.",
            ["Show:Hex grid"] = "Show the hexes critters walk on. Its own opacity slider is in the Map tab.",
            ["Show:Scroll blockers"] = "Show the invisible objects that stop the screen scrolling (red).",
            ["Show:Wall blockers"] = "Show what nobody can walk through: invisible blockers (orange) and the hexes walls block themselves (pale).",
            ["Show:Exit grids"] = "Show exit grids (green). Double click one to open the map it leads to.",
            ["Show:Lights"] = "Show lights as a yellow glow as wide as their radius.",
            // Sprite strip
            ["Strip:Walls"] = "Wall sprites.",
            ["Strip:Scenery"] = "Scenery sprites: doors, rocks, furniture, junk.",
            ["Strip:Items"] = "Item sprites.",
            ["Strip:Critters"] = "Critter sprites.",
            ["Strip:Floors"] = "Floor tiles: click one to paint it.",
            ["Strip:Roofs"] = "Roof tiles: click one to paint it.",
            ["Strip:Buildings"] = "Houses in 16 styles of the game, and tents: click one, then drag on the map. A tent needs only a click.",
            ["2 rows"] = "Show two rows of sprites.",
            ["1 row"] = "Show one row of sprites.",
            ["Wall blockers"] = "Add invisible blocking hexes under wide walls when you place them.",
            ["Rotate (R)"] = "Turn the object you are placing (or press R).",
            // Map tab
            ["Map name (8.3)"] = "File name of the map: 1 to 8 letters or digits plus .MAP.",
            ["Entering tile"] = "The hex where the player starts.",
            ["Map script index"] = "The map's own script, by its line in scripts.lst. 0 means none.",
            ["Map index (maps.txt)"] = "The map's number in data\\maps.txt. Exit grids and the world map use it.",
            ["Darkness"] = "How dark the map is.",
            ["Show hex dots at close zoom"] = "Mark hex centres when zoomed in.",
            ["Show tile grid"] = "Draw the floor squares' grid.",
            ["Tile grid opacity"] = "How strongly the lines of the tile grid show. The hex grid has its own slider.",
            ["Show roofs"] = "Draw roofs (off: see inside buildings).",
            ["Show walls"] = "Draw walls.",
            ["Show objects"] = "Draw items, scenery and other objects.",
            ["Show critters"] = "Draw critters.",
            ["Show hex grid"] = "Draw the hexes critters walk on.",
            ["Map music"] = "The music the game plays on this map. It is saved in the game's data\\maps.txt at once, with a backup the first time.",
            ["Hex grid opacity"] = "How strongly the lines of the hex grid show. The tile grid has its own slider.",
            ["Show scroll blockers"] = "Mark scroll blockers in red.",
            ["Show wall blockers"] = "Mark blocking hexes in orange.",
            ["Show exit grids"] = "Mark exit grids in green.",
            ["Show lights"] = "Show lights as a glow.",
            ["Reset edges to full map"] = "Set the Hi-Res Patch edges to the whole map.",
            ["West (left)"] = "Hi-Res Patch edge: how far left the screen can scroll.",
            ["East (right)"] = "Hi-Res Patch edge: how far right the screen can scroll.",
            ["North (top)"] = "Hi-Res Patch edge: how far up the screen can scroll.",
            ["South (bottom)"] = "Hi-Res Patch edge: how far down the screen can scroll.",
            // Build tab
            ["Tile art ID (0-4095)"] = "The tile the brush paints, by its number in tiles.lst.",
            ["Tile flags (0-15)"] = "Extra bits stored with the tile. Leave 0 unless you know you need them.",
            ["Line up desert sand"] = "Give each square the sand tile that belongs there, as in the game maps, so the desert shows no seams. Off: every square gets the same tile.",
            ["Keep existing flags"] = "Painting keeps the flags of the tiles already there.",
            ["ID - 1"] = "Use the previous tile.",
            ["ID + 1"] = "Use the next tile.",
            ["No tile (1)"] = "Brush that clears squares (tile 1 means no tile).",
            ["Fill floor"] = "Fill the whole elevation's floor with the brush (asks first).",
            ["Fill roof"] = "Fill the whole elevation's roof with the brush (asks first).",
            ["Clear tiles"] = "Remove all floor and roof tiles on this elevation.",
            ["Clear objects"] = "Delete every object on this elevation.",
            ["Find tile"] = "Type part of a tile name to find it in the palette.",
            ["Brush size (squares)"] = "How many squares wide the brush is.",
            ["Map (-2 = world map)"] = "Where the exit grids lead: a map number, or -2 for the world map.",
            ["Hex"] = "Hex where the player arrives (-1: the map's own start).",
            ["Elevation"] = "Elevation where the player arrives.",
            ["Rotation (0-5)"] = "Direction the player faces on arrival.",
            ["Random piece after each click"] = "Pick a different ruin piece after each one you place.",
            ["Start a new cave"] = "The next stroke starts a separate cave instead of widening this one.",
            ["Learn caves from the game maps (a few seconds)"] = "Read the game's caves once, so the brush can copy them.",
            ["Learn road edges from the game maps (a few seconds)"] = "Read every map once to learn which edge tiles go beside each tile.",
            ["Learn ruins from the city maps (a few seconds)"] = "Read the city encounter maps once to collect ruin pieces.",
            ["Learn streets from the game maps (a few seconds)"] = "Read the maps once to learn how streets are laid out.",
            ["Read house styles from the game maps"] = "Read the game's maps once to collect house styles.",
            // Objects tab
            ["Search"] = "Type part of a name or a PID.",
            ["Use Place object tool"] = "Switch to Place object with the picked prototype.",
            ["Pick for placing"] = "Pick this prototype, then click the map to place it.",
            ["Add storage container to map"] = "Put a container near the start point and select it.",
            ["Delete selected object"] = "Delete the selected object, its script and what it carries.",
            ["Tile"] = "Hex the object stands on.",
            ["Frame"] = "Animation frame shown.",
            ["Flags (hex)"] = "The object's flags as a hex number (flat, no block, transparency...).",
            ["Art FID (hex)"] = "The art the object shows, as a hex FID.",
            ["Light distance"] = "How far the object's light reaches (0: no light).",
            ["Light intensity"] = "How bright the object's light is (0 to 65536).",
            ["Apply script"] = "Give the object the script on the chosen scripts.lst line.",
            ["Remove script"] = "Take the object's script away.",
            ["scripts.lst line"] = "The script's line number in scripts.lst.",
            ["Sort inventory"] = "Order items by kind and name, and join equal stacks.",
            ["Collect loose items"] = "Move every loose item on this elevation into this container.",
            ["Move"] = "Move this stack to the storage target.",
            ["Move all to storage"] = "Move every stack to the storage target.",
            ["Remove"] = "Remove this stack.",
            ["Quantity"] = "How many to add.",
            // Variables tab
            ["Add global var"] = "Add a map global variable.",
            ["Add local var"] = "Add a local variable for map scripts.",
            ["Remove last"] = "Remove the last variable in the list.",
            // Check tab
            ["Validate now"] = "Check the map again.",
            ["Fit map"] = "Show the whole map.",
            ["User manual"] = "Open the full user manual file.",
            ["Restore game files (undo Test in Game)"] = "Put back the game files Test in Game changed.",
        };

        static UiTips()
        {
            foreach (KeyValuePair<string, string> tip in UiTipsEditors.Text) Text[tip.Key] = tip.Value;
            foreach (KeyValuePair<string, string> tip in UiTipsTilesets.Text) Text[tip.Key] = tip.Value;
            foreach (KeyValuePair<string, string> tip in UiTipsBlockers.Text) Text[tip.Key] = tip.Value;
            foreach (KeyValuePair<string, string> tip in UiTipsProtos.Text) Text[tip.Key] = tip.Value;
            foreach (KeyValuePair<string, string> tip in UiTipsIdle.Text) Text[tip.Key] = tip.Value;
            foreach (KeyValuePair<string, string> tip in UiTipsCharacters.Text) Text[tip.Key] = tip.Value;
            foreach (KeyValuePair<string, string> tip in UiTipsEncounterMap.Text) Text[tip.Key] = tip.Value;
            foreach (KeyValuePair<string, string> tip in UiTipsTabs.Text) Text[tip.Key] = tip.Value;
            foreach (KeyValuePair<string, string> tip in UiTipsGround.Text) Text[tip.Key] = tip.Value;
            foreach (KeyValuePair<string, string> tip in UiTipsLinks.Text) Text[tip.Key] = tip.Value;
            foreach (KeyValuePair<string, string> tip in UiTipsGroups.Text) Text[tip.Key] = tip.Value;
            foreach (KeyValuePair<string, string> tip in UiTipsMods.Text) Text[tip.Key] = tip.Value;
            foreach (KeyValuePair<string, string> tip in UiTipsTutorial.Text) Text[tip.Key] = tip.Value;
            foreach (KeyValuePair<string, string> tip in UiTipsUses.Text) Text[tip.Key] = tip.Value;
            foreach (KeyValuePair<string, string> tip in UiTipsEncounters.Text) Text[tip.Key] = tip.Value;
            foreach (KeyValuePair<string, string> tip in UiTipsFixboy.Text) Text[tip.Key] = tip.Value;
            foreach (KeyValuePair<string, string> tip in UiTipsCheck.Text) Text[tip.Key] = tip.Value;
            foreach (KeyValuePair<string, string> tip in UiTipsModExport.Text) Text[tip.Key] = tip.Value;
            foreach (KeyValuePair<string, string> tip in UiTipsNew.Text) Text[tip.Key] = tip.Value;
        }

        /// <summary>The control's label with its tooltip. Key is the label, or a key like "Hide:Walls".</summary>
        public static GUIContent Tip(string label, string key = null)
        {
            string k = (key ?? label ?? "").Trim();
            string cacheKey = k + "\u0001" + label;
            if (cache.TryGetValue(cacheKey, out GUIContent c)) return c;
            Text.TryGetValue(k, out string tip);
            c = new GUIContent(label, tip ?? "");
            if (cache.Count < 4000) cache[cacheKey] = c;
            return c;
        }

        public static GUIContent[] Tips(string[] labels, string prefix)
        {
            return labels.Select(l => Tip(l, prefix + l.Trim())).ToArray();
        }
    }
}
