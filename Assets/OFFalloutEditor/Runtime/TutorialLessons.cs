using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The lessons about maps. A step first says what it is for. Do lists every click, in order, with the names of buttons, tabs and
    /// fields between stars. The last line is the one that ends the step: what comes after it belongs in the next step.
    /// </summary>
    public static partial class TutorialLessons
    {
        public static readonly TutorialLesson[] All = Maps().Concat(Talks()).Concat(Stories()).ToArray();

        private static TutorialStep Folder()
        {
            return new TutorialStep("Choose your Fallout folder", "The editor draws with the art of your own game, so it has to know where the game is.", "folder", "folder", StepRule.On).Do(
                "Click *Show me*. A list of folders opens.",
                "Click a folder to go into it. *Up* goes one folder back. Or type the path at the top and click *Go*.",
                "Go on until you are in the folder that holds master.dat. With Steam it is often steamapps, common, Fallout 2.",
                "Click *Use this folder*. Loading takes a few seconds.");
        }

        private static TutorialStep Practice()
        {
            return new TutorialStep("Open a map to practise on", "You need a map with some things on it. Nothing in the game changes until you save.", "opengame", "objects", StepRule.AtLeast, 20).Do(
                "Click *Show me*. The list *Maps in game data* opens on the left.",
                "Type a part of a name in *Search*, for example ARTEMPLE, or scroll through the list.",
                "Click a map to see a picture of it. Click it again to open it.",
                "To use your own map instead, click *Open Map...* at the top and choose its file.");
        }

        private static TutorialStep Empty()
        {
            return new TutorialStep("Take an empty map", "You start with nothing on the map. To go on with the map on screen, click Skip.", "new", "made", StepRule.Up).Do(
                "Click *Show me*, or *New* at the top left.",
                "If you are asked about unsaved changes: *OK* throws them away, *Cancel* keeps your map.");
        }

        private static TutorialStep Ground()
        {
            return new TutorialStep("Fill the ground", "An empty map is black. This gives it desert ground to stand on.", "ground", "floor", StepRule.AtLeast, 1000).Do(
                "Click *Show me*. The panel *Fill the ground* opens on the left, in the *Build* tab.",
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
                        "Click *Show me*. It picks the tool *Building* in the *Build* tab and shows pictures of houses below the map.",
                        "Click a house picture, not a tent. The first time, wait a few seconds until the pictures are there.",
                        "Put the mouse on the map, hold the left button, and drag a box about as wide as a third of the screen.",
                        "Let go. The house stands there. If you do not like it, press Ctrl+Z and draw again."),
                    new TutorialStep("Add a door", "Without a door nobody gets into the house.", "tool:Door", "doors", StepRule.Up).Do(
                        "Click *Show me*. It picks the tool *Door* in the *Build* tab.",
                        "Point at the bottom of a front wall, where the wall meets the ground. Stay away from the corners.",
                        "Click. If no door comes, read the line at the bottom of the map: it says why. Then try another wall."),
                    new TutorialStep("Put a person on the map", "People are called critters in Fallout.", "people", "people", StepRule.Up).Do(
                        "Click *Show me*. Below the map you now see pictures of people. The *<* and *>* beside them show more.",
                        "Click the picture of the person you want.",
                        "Move the mouse to open ground on the map and click. The person stands there."),
                    new TutorialStep("Say where the player starts", "This is the place where the player appears.", "tool:Entrance", "start", StepRule.Change).Do(
                        "Click *Show me*. It picks the tool *Entrance* in the *Build* tab.",
                        "Click open ground on the map, not a wall. A green mark shows the place."),
                    new TutorialStep("Look for problems", "The editor looks for mistakes that could break the map in the game.", "check").Do(
                        "Click *Show me*. The *Check* tab opens on the left.",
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
                        "Click *Fit* above the map to see all of it again."),
                    new TutorialStep("Look under the roofs", "Roofs hide what is inside a house.", "map", "roofs", StepRule.Change).Do(
                        "Click *Show me* to see the map. Look at the line just above it: it begins with *Hide:*.",
                        "Click *Roofs* in that line. Click it again later to get the roofs back."),
                    new TutorialStep("Select something", "You select a thing before you change it.", "select", "selected", StepRule.On).Do(
                        "Click *Show me*. It picks the tool *Select*.",
                        "Click a person or an object on the map. The *Objects* tab on the left shows everything about it."),
                    new TutorialStep("Move it or turn it", "A place on the map is called a hex, and every hex has a number.", "objects", "moved", StepRule.Up).Do(
                        "Click *Show me*. The thing must still be selected: its name stands at the top of the *Objects* tab.",
                        "To turn it, click the button beside *Rotation* and choose another direction.",
                        "To move it, point at free ground. Above the map, at the right, you read tile # and a number.",
                        "Type that number in the field *Tile* on the left and press Enter."),
                    new TutorialStep("Take it back", "The map remembers your last 200 steps.", "map", "undone", StepRule.Up).Do(
                        "Click *Show me* to see the map.",
                        "Click *Undo* at the top, or press Ctrl+Z. *Redo* brings the change back."),
                    new TutorialStep("Place something", "Everything you can place has a picture below the map.", "scenery", "objects", StepRule.Up).Do(
                        "Click *Show me*. Below the map *Scenery* is chosen. *Walls*, *Items* and *Critters* stand beside it.",
                        "Click a picture. To look for something, type a part of its name at *Find*, for example barrel.",
                        "Press R if you want to turn it. Then click the map where it goes."),
                    new TutorialStep("Fill a locker", "Containers and people can carry items.", "select", "carried", StepRule.Up).Do(
                        "Click *Show me*, then click a locker, a chest or a person on the map.",
                        "In the *Objects* tab on the left, scroll down to the part about the inventory.",
                        "At *Add item* type a part of a name, for example stimpak. The small number beside it is how many.",
                        "Click the item in the list that comes up below."),
                    new TutorialStep("Copy a whole house", "You can copy everything in a box at once.", "tool:Area", "copied", StepRule.Up).Do(
                        "Click *Show me*. It picks the tool *Select area* in the *Build* tab.",
                        "Put the mouse beside a house, hold the left button and drag a box round it. Let go.",
                        "Press Ctrl+C."),
                    new TutorialStep("Put the copy down", "The copy hangs on the mouse until you click.", "tool:Area", "objects", StepRule.Up).Do(
                        "Press Ctrl+V. If nothing happens, click *Show me* and press it again.",
                        "Move the mouse to free ground. Red hexes show that something is in the way.",
                        "Click to put it down."),
                    new TutorialStep("Keep it as a stamp", "A stamp is a copy that you can use on every map, also tomorrow.", "tool:Area", "stamped", StepRule.Up).Do(
                        "Click *Show me*, then drag a box round a house again.",
                        "In the *Build* tab on the left, scroll down to *Stamps*. Type a name at *Stamp name*, for example my house.",
                        "Click *Save as stamp*."),
                    new TutorialStep("Use the stamp", "It also works on another map.", "tool:Area", "objects", StepRule.Up).Do(
                        "Click *Show me*, then drag a box round anything. The list of stamps is in the *Build* tab, under *Stamps*.",
                        "Click the button that begins with *Place* and has the name of your stamp.",
                        "Click free ground on the map to put it down."),
                    new TutorialStep("Two maps at once", "Every open map has a tab, and nothing is lost when you change.", "opengame", "tabbed", StepRule.Up).Do(
                        "Click *Show me*. Choose another map in the list on the left and click it twice.",
                        "Above the map, in the line that begins with *Maps:*, there are two tabs now.",
                        "Click the tab of your first map to go back to it. The *×* on a tab closes that map, and always asks first.")),

                new TutorialLesson("town", "Streets, walls and ruins", "Ground, roads, city streets, rooms and broken buildings.", "street",
                    Folder(), Empty(), Ground(),
                    new TutorialStep("Draw a street", "A city street with curbs on both sides.", "tool:Street", "edit:Street", StepRule.Up).Do(
                        "Click *Show me*. It opens *More tools* in the *Build* tab and picks *Street*.",
                        "If the panel shows a button that begins with Learn streets, click it and wait a few seconds.",
                        "Hold the left button on the map and drag along a row or a column, not across. Let go.",
                        "Draw another one through it, and the two streets join."),
                    new TutorialStep("Paint a road", "A dirt or tar road that you paint freely, like with a brush.", "tool:Road", "edit:Road", StepRule.Up).Do(
                        "Click *Show me*. It picks *Road* under *More tools*.",
                        "If the panel shows a button that begins with Learn road edges, click it and wait a few seconds.",
                        "Click the button with the name of the road to choose another kind. *Brush size (squares)* makes it wider.",
                        "Hold the left button and drag over the map in any direction."),
                    new TutorialStep("Draw a house by the street", "This one gets rooms and a window in the next steps, so make it big.", "tool:Building", "walls", StepRule.Up, 8).Do(
                        "Click *Show me*. Pictures of houses stand below the map.",
                        "Click one. The panel on the left says how many doors and windows it has. Take one with windows, not a tent.",
                        "Hold the left button beside the street and drag a big box. Let go."),
                    new TutorialStep("Part it into rooms", "A wall inside the house makes two rooms.", "tool:WallLine", "edit:WallLine", StepRule.Up).Do(
                        "Click *Show me*. It picks the tool *Wall* in the *Build* tab.",
                        "If a roof is in the way, click *Roofs* in the line *Hide:* above the map.",
                        "Hold the left button at the foot of one wall and drag straight to the wall across. Let go."),
                    new TutorialStep("Add a window", "Windows and doors go into straight pieces of wall.", "tool:Window", "edit:Window", StepRule.Up).Do(
                        "Click *Show me*. It picks the tool *Window* in the *Build* tab. For a door click *Door* beside it.",
                        "Click the foot of a straight wall, away from the corners.",
                        "If nothing comes, the line at the bottom of the map says why. Try another wall."),
                    new TutorialStep("Put down a ruin", "Broken buildings, copied from the cities of the game.", "tool:Ruin", "edit:Ruin", StepRule.Up).Do(
                        "Click *Show me*. It picks *Ruin* under *More tools*.",
                        "If the panel shows a button that begins with Learn ruins, click it and wait a few seconds.",
                        "Click a picture in the panel on the left.",
                        "Click the map beside the street."),
                    new TutorialStep("See what the player cannot walk through", "Houses and wide things get invisible blockers by themselves.", "map").Do(
                        "Click *Show me* to see the map. Look at the line above it.",
                        "Click *Wall blockers* after *Show:* in that line. Every blocked hex is marked now.",
                        "To change them by hand, open *More tools* in the *Build* tab and click *Blocker*.")),

                new TutorialLesson("cave", "Make a cave", "Plan it from above, let the editor build it, then paint one by hand.", "caveplanner",
                    Folder(), Empty(),
                    new TutorialStep("Open the cave planner", "Here you see the map from above, as a grid.", "planner", "planner", StepRule.On).Do(
                        "Click *Show me*, or *Cave planner...* in the *Build* tab.",
                        "If you are asked about an old plan, *OK* gives you an empty one."),
                    new TutorialStep("Paint rooms and tunnels", "What you paint is the floor. All the rest becomes rock.", "planner", "planfloor", StepRule.AtLeast, 150).Do(
                        "Click *Show me*. At the top, at *Brush*, click *Floor*.",
                        "At *Size* click 2 or 3. The brush gets wider.",
                        "Hold the left button and drag over the grid. The brown part is the floor. The right button erases."),
                    new TutorialStep("Add a way in", "A cave needs at least one entrance.", "planner", "planways", StepRule.On).Do(
                        "Click *Show me*. In the panel on the right click a picture under *Entrance*.",
                        "Move over the grid. The bright green part is the opening: it must touch your brown floor.",
                        "Click to put it there. A right click on an entrance takes it away."),
                    new TutorialStep("Build the cave", "The whole level becomes rock, with your cave in it.", "planner", "caves", StepRule.Up).Do(
                        "Click *Show me*. On the right, under *Cave style*, choose how the rock looks.",
                        "Look at *Check* at the bottom right. If something is wrong with the plan, it stands there.",
                        "Click *Generate cave* at the top.",
                        "Click *OK*. It takes a few seconds."),
                    new TutorialStep("Look at it", "The planner is closed, and the cave stands on the map.", "map").Do(
                        "Click *Show me* if you see another screen. Zoom in with the mouse wheel. Rock, cliffs, blockers, the player start and exits are there.",
                        "You do not like it? Click *Undo* at the top, open *Cave planner...* in the *Build* tab again, type another number at *Seed* and generate once more."),
                    new TutorialStep("Paint a cave by hand", "The same rock, but you paint straight on the map.", "tool:Cave", "edit:Cave", StepRule.Up).Do(
                        "Click *Show me*. It picks the tool *Cave* in the *Build* tab.",
                        "If the panel shows a button that begins with Learn caves, click it and wait a few seconds.",
                        "At the top of the tab, click the button at *Active elevation* and choose another one. It is empty.",
                        "Hold the left button and drag over the map. When you let go, cliffs form round the floor.")),

                new TutorialLesson("ways", "Exits, ladders and levels", "Lead the player out, down, and to other maps, with music.", "connect",
                    Folder(), Practice(),
                    new TutorialStep("Draw a way out", "The player leaves the map over exit grids.", "tool:ExitGrid", "exits", StepRule.Up).Do(
                        "Click *Show me*. It picks the tool *Exit grid* in the *Build* tab.",
                        "Hold the left button at the edge of your map and drag a line. Let go.",
                        "They lead to the world map. *Pick on the map...* in the panel on the left changes that for the next ones."),
                    new TutorialStep("Add a level below", "A map can have three levels, for example a cellar and an upper floor.", "maptab", "levels", StepRule.Up).Do(
                        "Click *Show me*. The *Map* tab opens. Scroll down to *Elevations*.",
                        "Tick an elevation that has no tick yet. If all three have one, click Skip."),
                    new TutorialStep("Put down a ladder", "Ladders and stairs lead to another level or another map.", "ladder", "ladders", StepRule.Up).Do(
                        "Click *Show me*. Below the map you see only ladders.",
                        "Click one of the pictures.",
                        "Click free ground on the map."),
                    new TutorialStep("Say where it leads", "A new ladder leads nowhere yet.", "select", "linked", StepRule.Up).Do(
                        "Click *Show me*, then click your ladder on the map.",
                        "In the *Objects* tab on the left click *Pick on the map...*. A new screen opens.",
                        "On the right, under Arrival, click the elevation. Then click the hex where the player arrives.",
                        "Tick *Make the way back* if you want a second ladder there. Then click *Done* at the top."),
                    new TutorialStep("Go through it", "You can follow a way to see if it is right.", "select").Do(
                        "Click *Show me*, then double click the ladder on the map. The editor shows where it leads.",
                        "To come back, double click the ladder there. Or choose the other level at *Active elevation* in the *Build* tab.",
                        "An exit to another map opens that map. One to the world map does nothing here."),
                    new TutorialStep("Choose the music", "This is saved in the game at once, without Save. To leave the game as it is, only read this.", "maptab").Do(
                        "Click *Show me*. Scroll down in the *Map* tab to *Music*.",
                        "Click the button at *Map music* and choose a name.",
                        "A new map is not in the game's list of maps yet. The editor asks if it may add it: click *OK*.")),
            };
        }
    }
}
