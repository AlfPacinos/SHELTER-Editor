namespace OFFalloutEditor
{
    /// <summary>The lesson about painting the world map.</summary>
    public static partial class TutorialLessons
    {
        private static TutorialLesson[] Lands()
        {
            return new[]
            {
                new TutorialLesson("paintworld", "Paint the world map", "Lakes, mountains, rivers and roads, square by square, or a whole new land.", "paintworld", Folder(),
                    new TutorialStep("Open the painter", "Here you change the land itself. This lesson needs Fallout 2: with Fallout 1, click Lessons and choose another one.", "paintworld", "paintworld", StepRule.On).Do(
                        "Click *Show me*. You also find it in the *Create* menu under *World Map*: click *Paint the map* at the top.",
                        "Drag with the right button to move the view. The mouse wheel zooms.",
                        "Take the tick away at *Show the places* if the names of the towns are in your way."),
                    new TutorialStep("Make a lake", "The map is made of squares. Each square looks at the ones beside it, so there is never a hard edge.", "", "landsteps", StepRule.Up).Do(
                        "On the right, click *Squares*, then *Sea*.",
                        "Hold the left button and drag over 3 or 4 squares of the map. They grow into one lake with a round coast."),
                    new TutorialStep("Add mountains", "Mountains join each other and the old ones.", "", "landsteps", StepRule.Up).Do(
                        "Click *Mountains*.",
                        "Hold the left button and drag over some squares on the map."),
                    new TutorialStep("Add a river", "A river looks for the water beside it, and for its next square.", "", "landsteps", StepRule.Up).Do(
                        "Click *River*. Hold the left button, start at your lake and drag away from it over the map. Turn a corner if you like.",
                        "*Road* works in the same way. *No river or road* takes both off again."),
                    new TutorialStep("Paint a small thing", "For an island or a pond that is smaller than a square.", "", "landsteps", StepRule.Up).Do(
                        "Click *Free brush*, then *Sea*.",
                        "Drag *Brush size* to about 30. It says how many points wide the brush is.",
                        "Hold the left button and draw a small pond on dry land.",
                        "Click *Squares* to go back to the squares."),
                    new TutorialStep("Take something back", "Nothing is lost: the old map lies under your painting.", "").Do(
                        "Click *Undo* at the top, then *Redo*.",
                        "Click *Squares*, *The old map* and then a painted square on the map. The land from before comes back."),
                    new TutorialStep("Copy some land", "A valley you like can stand in a second place, or come from the map of another game.", "").Do(
                        "Click *Copied land*, then *Copy from this map*.",
                        "Hold the left button and drag a box over the map, 3 or 4 squares wide.",
                        "Click *Turn* or *Mirror* if you like. Then click a place on the map to put the piece down.",
                        "To use it again later, type a name at *Name of the piece* and click *Keep this piece*.",
                        "*Copy from another game...* asks for the folder of that game first. *Open a piece file...* takes a .land file that somebody gave you."),
                    new TutorialStep("Make a ground of your own", "A swamp, a forest or a glass desert joins its neighbours like all the others.", "").Do(
                        "Click *Squares*, then *Plain*, then *New ground...*.",
                        "Type Swamp at *Name of the ground*. Drag *Green, %* to about 140.",
                        "Under What it is, choose *Flat land*. Take the tick away at *One can walk there* if the player must go around it.",
                        "For another look, click *Cut it from this map* and drag a box over the map, or take a PNG with *From a picture file...*.",
                        "*Encounters like* says whom the player meets there: the same people as on that ground of the game.",
                        "Click *Keep this ground*. It is a button now. Click some squares on the map to use it. *Change it...* opens it again."),
                    new TutorialStep("Try a whole new land", "By chance, with a coast, mountain chains and rivers. Good as a start for a mod of your own.", "").Do(
                        "Click *Squares*, then *Plain*. If a ground of your own is chosen, the new land is made of it.",
                        "Drag *Sea, %*, *Mountains, %* and *Rivers*.",
                        "Click *Make a land*. Click it again for another one.",
                        "Click *Undo* until your own map is back."),
                    new TutorialStep("Work in a paint program", "You can also finish the map in another program and bring it back.", "").Do(
                        "Click *Save as a picture...* and choose a folder. You get the whole map as a PNG.",
                        "Change it there and keep its size. Then click *Use a picture...* and choose the file.",
                        "A picture changes only the look. Where the player can walk stays as it was."),
                    new TutorialStep("Put it in the game, or leave it", "The painting is kept by the editor, also when you never put it in the game.", "").Do(
                        "To keep it, click *Put the map in the game...* and *OK*. This writes to your game folder or open mod. Start a new game to see it.",
                        "*Bring the old map back...* undoes that at any time.",
                        "Only looking? Click *Clear the painting*, then *< Back to the places*.")),
            };
        }
    }
}
