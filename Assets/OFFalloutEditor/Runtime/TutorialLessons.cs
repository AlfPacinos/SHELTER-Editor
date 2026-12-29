using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The lessons about maps. A step first says what it is for. Do lists every click, in order, with the names of buttons, tabs and
    /// fields between stars. The last line is the one that ends the step: what comes after it belongs in the next step.
    /// </summary>
    public static partial class TutorialLessons
    {
        public static readonly TutorialLesson[] All = Maps().Concat(Pieces()).Concat(Lands()).Concat(Models()).Concat(Faces()).Concat(Perks()).Concat(Talks())
            .Concat(Stories()).Concat(Handy()).Concat(Extras()).ToArray();

        private static TutorialStep Folder()
        {
            return new TutorialStep("Choose your Fallout folder", "The editor draws with the art of your own game, so it has to know where the game is.", "folder", "folder", StepRule.On).Do(
                "Click *Show me*. The *Options...* screen opens.",
                "Click *Change folder...* (or *Choose the folder...*). A list of folders opens.",
                "Click a folder to go into it. *Up* goes one folder back. Or type the path at the top and click *Go*.",
                "Go on until you are in the folder that holds master.dat. With Steam it is often steamapps, common, Fallout 2.",
                "Click *Use this folder*. Loading takes a few seconds.",
                "A mod without a master.dat works too. Choose its folder, and the editor asks which game it is for.");
        }

        private static TutorialStep Practice()
        {
            return new TutorialStep("Open a map to practise on", "You need a map with some things on it. Nothing in the game changes until you save.", "opengame", "objects", StepRule.AtLeast, 20).Do(
                "Click *Show me*. The list *Maps in game data* opens on the right.",
                "Type a part of a name in *Search*, for example ARTEMPLE, or scroll through the list.",
                "Click a map to see a picture of it. Click it again to open it.",
                "To use your own map instead, click *File* at the top, then *Open Map...*, and choose its file.");
        }

        private static TutorialStep Empty()
        {
            return new TutorialStep("Take an empty map", "You start with nothing on the map. To go on with the map on screen, click Skip.", "new", "made", StepRule.Up).Do(
                "Click *Show me*. You also find it in the *File* menu at the top: *New*.",
                "If you are asked about unsaved changes: *OK* throws them away, *Cancel* keeps your map.");
        }

        private static TutorialStep Ground()
        {
            return new TutorialStep("Fill the ground", "An empty map is black. This gives it desert ground to stand on.", "ground", "floor", StepRule.AtLeast, 1000).Do(
                "Click *Show me*. The panel *Fill the ground* opens on the right. The tool *Ground* at the left opens it, too.",
                "Under *Ground template* you can choose another ground. Desert is fine for now.",
                "Click *Fill* at the bottom of that panel.");
        }

        private static TutorialLesson[] Maps()
        {
            return new[]
            {
                new TutorialLesson("map", "Your first map", "From an empty map to a walk through it in the game.", "newmap",
                    Folder(), Empty(), Ground(),
                    new TutorialStep("Draw a house", "You drag a box, and the editor builds walls, a floor and a roof.", "tool:Building", "walls", StepRule.Up, 8).Do(
                        "Click *Show me*. It picks the tool *Building* in the column at the left and shows pictures of houses below the map.",
                        "Click a house picture, not a tent. The first time, wait a few seconds until the pictures are there.",
                        "Put the mouse on the map, hold the left button, and drag a box about as wide as a third of the screen.",
                        "Let go. The house stands there. If you do not like it, press Ctrl+Z and draw again."),
                    new TutorialStep("Add a door", "Without a door nobody gets into the house.", "tool:Door", "doors", StepRule.Up).Do(
                        "Click *Show me*. It picks the tool *Door* in the column at the left.",
                        "Point at the bottom of a front wall, where the wall meets the ground. Stay away from the corners.",
                        "Click. If no door comes, read the line at the bottom of the map: it says why. Then try another wall."),
                    new TutorialStep("Put a person on the map", "People are called critters in Fallout.", "people", "people", StepRule.Up).Do(
                        "Click *Show me*. Below the map you now see pictures of people. The *<* and *>* beside them show more.",
                        "Click the picture of the person you want.",
                        "Move the mouse to open ground on the map and click. The person stands there."),
                    new TutorialStep("Say where the player starts", "This is the place where the player appears.", "tool:Entrance", "start", StepRule.Change).Do(
                        "Click *Show me*. It picks the tool *Entrance* in the column at the left.",
                        "Click open ground on the map, not a wall. A green mark shows the place."),
                    new TutorialStep("Look for problems", "The editor looks for mistakes that could break the map in the game.", "check").Do(
                        "Click *Show me*. The *Check* tab opens on the right.",
                        "Read the list under *Problems*. *Show* beside a problem takes you to the place on the map.",
                        "Click *Fix* where there is one, and the editor repairs it. What stands under *What is missing* is only a hint."),
                    new TutorialStep("Save the map", "The map is a file in the game's maps folder.", "save", "saved", StepRule.On).Do(
                        "Click *Show me*, or *Save* at the top. A window opens. Leave the folder as it is.",
                        "At *File name* type a name of up to 8 letters, for example mytown.map.",
                        "Click *Save* at the bottom right of that window.",
                        "A box lists what will be written. Click *OK*."),
                    new TutorialStep("Start it in the game", "The game starts, and the player begins on your map. This needs Fallout 2 with sfall.", "test", "tested", StepRule.Up).Do(
                        "Click *Show me*, or *Test in Game* at the top.",
                        "The first time you are asked which program starts your game. Click the one you always play with."),
                    new TutorialStep("Play, then put the game back", "Until you put the game back, it starts every new game on your map.", "check").Do(
                        "In the main menu of the game choose New Game and pick any character. You stand on your map.",
                        "Walk around, then close the game and come back here. Click *OK* if a message is open.",
                        "Click *Show me*. In the *Check* tab click *Restore game files*.")),

                new TutorialLesson("change", "Change what is on the map", "Select, move, copy and undo, fill a locker, and keep a house as a stamp.", "select",
                    Folder(), Practice(),
                    new TutorialStep("Move around", "Learn to look at every part of the map.", "map").Do(
                        "Click *Show me* to see the map.",
                        "Turn the mouse wheel over the map to go nearer or farther away.",
                        "Hold the right or the middle mouse button and drag to move the view.",
                        "Click *View* at the top, then *Fit*, to see all of it again."),
                    new TutorialStep("Know the menus", "Everything has its place: tools at the left, their settings at the right, and the rest in the menus.", "map").Do(
                        "Click *Show me* to see the map.",
                        "Click *Create* at the top. All that you can make beside the map is there: people, places and things. Press Escape to close it.",
                        "Click *View* at the top. It has the zoom, the *Ruler* and the size of the text.",
                        "Click the tool *Building* at the left. Its settings are in the *Tool* tab at the right. *More settings* and *How it works* open more of it.",
                        "Press Ctrl+Shift+R for the Ruler, and Ctrl+Shift+P for Copy properties."),
                    new TutorialStep("Look under the roofs", "Roofs hide what is inside a house.", "map", "roofs", StepRule.Change).Do(
                        "Click *Show me* to see the map. You see the button *Show* in its upper left corner.",
                        "Click *Show* on the map, then *Roofs*. The tick is gone, and so are the roofs. Click it again later to get them back."),
                    new TutorialStep("Select something", "You select a thing before you change it.", "select", "selected", StepRule.On).Do(
                        "Click *Show me*. It picks the tool *Select*.",
                        "Click a person or an object on the map. The *Objects* tab on the right shows everything about it.",
                        "Shift + click more objects, or drag a box on empty ground, to select several. Drag a selected object to move them all."),
                    new TutorialStep("Find an object in the list", "The Objects tab lists what is on this elevation.", "objects", "objectlisted", StepRule.Up).Do(
                        "Click *Show me*. The *Objects* tab opens on the right and lists the objects on this elevation.",
                        "Type a name in *Find object* or pick a kind at *Object type*. Click a row to select the object and move the map to it."),
                    new TutorialStep("Move it or turn it", "A place on the map is called a hex, and every hex has a number.", "objects", "moved", StepRule.Up).Do(
                        "Click *Show me*. The thing must still be selected: its name stands at the top of the *Objects* tab.",
                        "To turn it, click the button beside *Rotation* and choose another direction.",
                        "To move it, point at free ground. Above the map, at the right, you read tile # and a number.",
                        "Type that number in the field *Tile* on the right and press Enter."),
                    new TutorialStep("Take it back", "The map remembers your last 200 steps.", "map", "undone", StepRule.Up).Do(
                        "Click *Show me* to see the map.",
                        "Click *Undo* at the top, or press Ctrl+Z. *Redo* brings the change back."),
                    new TutorialStep("Place something", "Everything you can place has a picture below the map.", "scenery", "objects", StepRule.Up).Do(
                        "Click *Show me*. Below the map *Scenery* is chosen. *Walls*, *Items* and *Critters* stand beside it.",
                        "Click a picture. To look for something, type a part of its name at *Find*, for example barrel.",
                        "Press R if you want to turn it. Then click the map where it goes.",
                        "With mods loaded, a small name on a picture says which mod added it. *From: all* shows one mod, or only the game."),
                    new TutorialStep("Look inside a locker", "Containers and people can carry items.", "select", "contents", StepRule.Up).Do(
                        "Click *Show me*. It picks the tool *Select*.",
                        "Double-click a locker, a chest or a person on the map. A window with its contents opens."),
                    new TutorialStep("Put something in", "What is inside is what the player finds there.", "select", "carried", StepRule.Up).Do(
                        "Is the window closed? Click *Show me*, then double-click the locker or the person again.",
                        "In the window, at *Add item* type a part of a name, for example stimpak. The small number beside it is how many.",
                        "Click the item in the list that comes up below."),
                    new TutorialStep("Copy a whole house", "You can copy everything in a box at once.", "tool:Area", "copied", StepRule.Up).Do(
                        "Click *Show me*. It picks the tool *Select area* in the column at the left.",
                        "Put the mouse beside a house, hold the left button and drag a box round it. Let go.",
                        "Press Ctrl+C."),
                    new TutorialStep("Put the copy down", "The copy hangs on the mouse until you click.", "tool:Area", "objects", StepRule.Up).Do(
                        "Press Ctrl+V. If nothing happens, click *Show me* and press it again.",
                        "Move the mouse to free ground. Red hexes show that something is in the way.",
                        "Click to put it down."),
                    new TutorialStep("Keep it as a stamp", "A stamp is a copy that you can use on every map, also tomorrow.", "tool:Area", "stamped", StepRule.Up).Do(
                        "Click *Show me*, then drag a box round a house again.",
                        "In the *Tool* tab on the right, scroll down to *Stamps*. Type a name at *Stamp name*, for example my house.",
                        "Click *Save as stamp*."),
                    new TutorialStep("Use the stamp", "It also works on another map.", "tool:Area", "objects", StepRule.Up).Do(
                        "Click *Show me*, then drag a box round anything. The list of stamps is in the *Tool* tab, under *Stamps*.",
                        "Click the button that begins with *Place* and has the name of your stamp.",
                        "Click free ground on the map to put it down."),
                    new TutorialStep("Ready-made stamps of other editors", "M.U.C.K. and Gecko come with hundreds of houses and ruins. No such program? Read this and click Next.", "stampfiles").Do(
                        "Click *Show me*. You also find it at *Stamp files...* under *Stamps* and in the *Create* menu.",
                        "The first time, click *Choose stamps folder...*, go to the folder of M.U.C.K. and click *Use this folder*.",
                        "On the left is a button for each game. The lesson More to build with shows how to use those of other games.",
                        "Click a picture to take the stamp on the mouse.",
                        "Click free ground on the map to put it down. One Undo takes it away."),
                    new TutorialStep("Two maps at once", "Every open map has a tab, and nothing is lost when you change.", "opengame", "tabbed", StepRule.Up).Do(
                        "Click *Show me*. Choose another map in the list on the right and click it twice.",
                        "Above the map, in the line that begins with *Maps:*, there are two tabs now.",
                        "To change their order, hold the left mouse button on a tab and pull it left or right, past the other one.",
                        "Click the tab of your first map to go back to it. The *×* on a tab closes that map, and always asks first."),
                    new TutorialStep("Closed the wrong map?", "The last ten closed maps can come back, with their undo steps.", "map", "reopened", StepRule.Up).Do(
                        "The *File* menu has *Save all* (Ctrl+Shift+S), which saves every changed map after one question, and *Close all*.",
                        "Click *Show me* to see the map. When the tabs do not fit, *<* and *>* move them, and *All* lists every open map.",
                        "Click the *×* on a tab, then *OK*. The map is closed.",
                        "Click *File* at the top, then *Reopen* (Ctrl+Shift+T). The map is back.")),

                new TutorialLesson("town", "Streets, walls and ruins", "Ground, roads, city streets, rooms and broken buildings.", "street",
                    Folder(), Empty(), Ground(),
                    new TutorialStep("Draw a street", "A city street with curbs on both sides.", "tool:Street", "edit:Street", StepRule.Up).Do(
                        "Click *Show me*. It picks the tool *Street* in the column at the left.",
                        "If the panel shows a button that begins with Learn streets, click it and wait a few seconds.",
                        "Hold the left button on the map and drag along a row or a column, not across. Let go.",
                        "Draw another one through it, and the two streets join."),
                    new TutorialStep("Paint a road", "A dirt or tar road that you paint freely, like with a brush.", "tool:Road", "edit:Road", StepRule.Up).Do(
                        "Click *Show me*. It picks the tool *Road* in the column at the left.",
                        "If the panel shows a button that begins with Learn road edges, click it and wait a few seconds.",
                        "Click the button with the name of the road to choose another kind. *Brush size (squares)* makes it wider.",
                        "Hold the left button and drag over the map in any direction."),
                    new TutorialStep("Draw a house by the street", "This one gets rooms and a window in the next steps, so make it big.", "tool:Building", "walls", StepRule.Up, 8).Do(
                        "Click *Show me*. Pictures of houses stand below the map.",
                        "Click one. The panel on the right says how many doors and windows it has. Take one with windows, not a tent.",
                        "Hold the left button beside the street and drag a big box. Let go."),
                    new TutorialStep("Part it into rooms", "A wall inside the house makes two rooms.", "tool:WallLine", "edit:WallLine", StepRule.Up).Do(
                        "Click *Show me*. It picks the tool *Wall* in the column at the left.",
                        "If a roof is in the way, click *Show* on the map, then *Roofs*.",
                        "Hold the left button at the foot of one wall and drag straight to the wall across. Let go."),
                    new TutorialStep("Add a window", "Windows and doors go into straight pieces of wall.", "tool:Window", "edit:Window", StepRule.Up).Do(
                        "Click *Show me*. It picks the tool *Window* in the column at the left. For a door click *Door* over it.",
                        "Click the foot of a straight wall, away from the corners.",
                        "If nothing comes, the line at the bottom of the map says why. Try another wall."),
                    new TutorialStep("Put down a ruin", "Broken buildings, copied from the cities of the game.", "tool:Ruin", "edit:Ruin", StepRule.Up).Do(
                        "Click *Show me*. It picks the tool *Ruin* in the column at the left.",
                        "If the panel shows a button that begins with Learn ruins, click it and wait a few seconds.",
                        "Click a picture in the panel on the right.",
                        "Click the map beside the street."),
                    new TutorialStep("See what the player cannot walk through", "Houses and wide things get invisible blockers by themselves.", "map").Do(
                        "Click *Show me* to see the map. You see the button *Show* in its upper left corner.",
                        "Click *Show* on the map, then *Wall blockers*. Every blocked hex is marked now.",
                        "To change them by hand, use the tool *Blocker* at the left."),
                    new TutorialStep("Give the house a basement", "One click makes the room below, with stairs or a ladder both ways.", "tool:Basement", "edit:Basement", StepRule.Up).Do(
                        "Click *Show me*. It picks the tool *Basement* in the column at the left.",
                        "Hold the mouse over your house: a yellow line shows how large the basement gets.",
                        "Click free floor in one room of the house. The stairs or the ladder come into that room.",
                        "The editor shows you the basement. If nothing comes, the line at the bottom says why."),
                    new TutorialStep("Give it an upper floor", "It works the same way, but first you go back to the ground floor.", "tool:Upstairs", "edit:Upstairs", StepRule.Up).Do(
                        "Click *Show me*. It picks the tool *Upper floor* in the column at the left.",
                        "Over the map, at *Elevation*, click 0. You see your house again.",
                        "Click free floor in a room of the house. The editor shows you the new floor.",
                        "To walk the ways yourself, pick *Select* and double click the stairs or the ladder.")),

                new TutorialLesson("cave", "Make a cave", "Plan it from above, let the editor build it, then paint one by hand.", "caveplanner",
                    Folder(), Empty(),
                    new TutorialStep("Open the cave planner", "Here you see the map from above, as a grid.", "planner", "planner", StepRule.On).Do(
                        "Click *Show me*. You also find it in the *Create* menu: *Cave planner...*.",
                        "If you are asked about an old plan, *OK* gives you an empty one."),
                    new TutorialStep("Paint rooms and tunnels", "What you paint is the floor. All the rest becomes rock.", "planner", "planfloor", StepRule.AtLeast, 150).Do(
                        "Click *Show me*. At the top, at *Brush*, click *Floor*.",
                        "At *Size* click 2 or 3. The brush gets wider.",
                        "Hold the left button and drag over the grid. The brown part is the floor. The right button erases."),
                    new TutorialStep("Add a way in", "A cave needs at least one entrance.", "planner", "planways", StepRule.On).Do(
                        "Click *Show me*. In the panel on the right click a picture under *Entrance*.",
                        "Move over the grid. A cave mouth goes to the edge of the cave by itself; the bright green part is its opening. Ladders and stairs stay where you point.",
                        "Click to put it there. A right click on an entrance takes it away."),
                    new TutorialStep("Build the cave", "The whole level becomes rock, with your cave in it.", "planner", "caves", StepRule.Up).Do(
                        "Click *Show me*. On the right, under *Cave style*, choose how the rock looks.",
                        "Look at *Check* at the bottom right. If something is wrong with the plan, it stands there.",
                        "Click *Generate cave* at the top.",
                        "Click *OK*. It takes a few seconds."),
                    new TutorialStep("Look at it", "The planner is closed, and the cave stands on the map.", "map").Do(
                        "Click *Show me* if you see another screen. Zoom in with the mouse wheel. Rock, cliffs, blockers, the player start and exits are there.",
                        "You do not like it? Click *Undo* at the top, click *Create*, then *Cave planner...*, type another number at *Seed* and generate once more."),
                    new TutorialStep("Paint a cave by hand", "The same rock, but you paint straight on the map.", "tool:Cave", "edit:Cave", StepRule.Up).Do(
                        "Click *Show me*. It picks the tool *Cave* in the column at the left.",
                        "If the panel shows a button that begins with Learn caves, click it and wait a few seconds.",
                        "Over the map, at *Elevation*, click another number. That level is empty.",
                        "Hold the left button and drag over the map. When you let go, cliffs form round the floor.")),

                new TutorialLesson("encounter", "A map for random encounters", "Plan a camp, a farm or a ruined city, and let the player run into it.", "encounterplanner",
                    Folder(),
                    new TutorialStep("Open the encounter planner", "It builds with pieces of the game's own encounter maps. This lesson needs Fallout 2.", "encplanner", "encplanner", StepRule.On).Do(
                        "Click *Show me*. You also find it in the *Create* menu: *Encounter planner...*.",
                        "Wait a few seconds: the editor reads the encounter maps of the game, once."),
                    new TutorialStep("Try some plans", "The picture is the real map, as the player will see it.", "encplanner", "encseed", StepRule.Change).Do(
                        "Click *Show me*. On the right, click the button at *Terrain* and choose a land.",
                        "Drag the sliders *Lots* and *Forest, %*. The picture changes at once.",
                        "Click *New plan* at the top until you like what you see."),
                    new TutorialStep("Change it by hand", "Lots are whole groups: a tent with its things, a house, a corral.", "encplanner", "enchand", StepRule.Change).Do(
                        "Turn the mouse wheel to look closer. *Fit* at the top shows the whole map again.",
                        "Click *Show me*, then *Move* at the top. Drag a tent or a house to another place. Green means it fits, red means it does not.",
                        "On the right, click the button at *Kind of lot* and choose a kind. Click a picture below it.",
                        "Click the map where it should stand. *Deselect*, a right click or Esc lets go of it.",
                        "A right click with *Move* takes a lot away. *Undo plan* brings it back."),
                    new TutorialStep("Paint a forest", "Trees and grass come from the forests of the game.", "encplanner", "encwoods", StepRule.Change).Do(
                        "Click *Show me*, then *Forest* at the top. At *Size* click 2.",
                        "Hold the left button and drag over the picture. The right button takes trees away."),
                    new TutorialStep("Bring enemies", "The game puts this group near the player, each time a little different.", "encenemies", "encmeet", StepRule.On).Do(
                        "Click *Show me*. On the right, *Enemies* is chosen.",
                        "Click *Add a group*. If the fields are there already, go on.",
                        "Click the button beside *Who* and choose a group, for example DEN_Slavers.",
                        "Type how many at *At least* and *At most*. *Chance, %* says how often it is them and not somebody else.",
                        "At *Player reads*, type what the game says, for example: Some slavers."),
                    new TutorialStep("Choose where", "The world map is made of squares. Your encounter happens only in those you pick.", "encenemies", "encareas", StepRule.Up).Do(
                        "Click *Show me*, then *Pick areas on the world map...* on the right.",
                        "Click a square, or hold the left button and drag over some. They turn white.",
                        "Click *Done* on the right."),
                    new TutorialStep("Put somebody on the map", "This one is always there: a guard at the tent, or the boss.", "encenemies", "encpeople", StepRule.Up).Do(
                        "Click *Show me*. On the right, go down to *Put them on the map yourself*.",
                        "Click the button below *From the group* and choose a group. Click a picture below it.",
                        "Click on the map beside a tent or a house. Green means there is room.",
                        "With *Move* you can drag them, and a right click takes them away."),
                    new TutorialStep("Make the map", "Now it becomes a normal map, and every tool works on it.", "encplanner", "encmade", StepRule.Up).Do(
                        "Click *Show me*. On the right, go down to *New map name* and type a name: up to 8 letters, then .MAP.",
                        "Click *Make this map* at the top. Your old map stays open in its own tab."),
                    new TutorialStep("Let the player meet it", "Only now does the game know your encounter.", "maptab").Do(
                        "Click *Save* at the top, then *OK*. The map must be in the game folder, or in your mod.",
                        "Click *Show me*. In the *Map* tab, go down to *Random encounters*. Your group and your areas are there.",
                        "Click *Add this encounter to the game*, then *OK*.",
                        "Start a new game and travel through your areas. *Take out* removes the encounter again.")),

                new TutorialLesson("ways", "Exits, ladders and levels", "Lead the player out, down, and to other maps, with music.", "connect",
                    Folder(), Practice(),
                    new TutorialStep("Draw a way out", "The player leaves the map over exit grids.", "tool:ExitGrid", "exits", StepRule.Up).Do(
                        "Click *Show me*. It picks the tool *Exit grid* in the column at the left.",
                        "Hold the left button at the edge of your map and drag a line. Let go.",
                        "They lead to the world map. *Pick on the map...* in the panel on the right changes that for the next ones."),
                    new TutorialStep("Add a level below", "A map can have three levels, for example a cellar and an upper floor.", "maptab", "levels", StepRule.Up).Do(
                        "Click *Show me*. The *Map* tab opens. Scroll down to *Elevations*.",
                        "Tick an elevation that has no tick yet. If all three have one, click Skip."),
                    new TutorialStep("Put down a ladder", "Ladders and stairs lead to another level or another map.", "ladder", "ladders", StepRule.Up).Do(
                        "Click *Show me*. Below the map you see only ladders.",
                        "Click one of the pictures.",
                        "Click free ground on the map."),
                    new TutorialStep("Say where it leads", "A new ladder leads nowhere yet.", "select", "linked", StepRule.Up).Do(
                        "Click *Show me*, then click your ladder on the map.",
                        "In the *Objects* tab on the right click *Pick on the map...*. A new screen opens.",
                        "On the right, under Arrival, click the elevation. Then click the hex where the player arrives.",
                        "Tick *Make the way back* if you want a second ladder there. Then click *Done* at the top."),
                    new TutorialStep("Go through it", "You can follow a way to see if it is right.", "select").Do(
                        "Click *Show me*, then double click the ladder on the map. The editor shows where it leads.",
                        "To come back, double click the ladder there. Or click the other level at *Elevation* over the map.",
                        "An exit to another map opens that map. One to the world map does nothing here."),
                    new TutorialStep("Choose the music", "This is saved in the game at once, without Save. To leave the game as it is, read this step and do not click.", "maptab").Do(
                        "Click *Show me*. Scroll down in the *Map* tab to *Music*.",
                        "Click the button at *Map music* and choose a name. *Preview* plays it, and *Stop* ends that.",
                        "To bring in music of your own, click *Add music file...* and choose an .acm file.",
                        "A new map is not in the game's list of maps yet. The editor asks if it may add it: click *OK*.")),
            };
        }
    }
}
