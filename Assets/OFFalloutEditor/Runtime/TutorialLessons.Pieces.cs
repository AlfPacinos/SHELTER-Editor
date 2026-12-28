namespace OFFalloutEditor
{
    /// <summary>The lesson about more to build with: scattered plants, own scenery, and pieces and stamps of other games.</summary>
    public static partial class TutorialLessons
    {
        private static TutorialLesson[] Pieces()
        {
            return new[]
            {
                new TutorialLesson("pieces", "More to build with", "Scatter plants, make scenery of your own, and bring pieces from other games.", "spray", Folder(), Empty(), Ground(),
                    new TutorialStep("Scatter some plants", "A brush that puts down plants, stones or trash by chance, so the ground looks natural.", "tool:Spray", "edit:Spray", StepRule.Up).Do(
                        "Click *Show me*. It opens *More tools* in the *Build* tab and picks *Spray*.",
                        "Click the button with the name of the mix, for example *Desert plants*, to choose another one.",
                        "*Brush size (hexes)* makes the brush wider, and *Amount, %* puts down more or less.",
                        "Hold the left button and drag over the ground. Tick *Take away* to take it off again in the same way."),
                    new TutorialStep("Choose what lies in front", "When two things share a hex, one covers the other. You decide which.", "select").Do(
                        "Click *Show me*. It picks the tool *Select*.",
                        "Right click a thing that shares its hex with another one. A small menu opens.",
                        "Click *Draw in front* or *Draw behind*. The lines are there only when another thing stands on the same hex."),
                    new TutorialStep("Make scenery of your own", "From a PNG or JPG of yours, or from a thing of the game that you mirror or resize.", "newscenery", "sceneries", StepRule.Up).Do(
                        "First click a picture under *Scenery* below the map, for example a cactus. Then click *Show me*.",
                        "Click *Copy chosen object* at the top. For a picture of your own click *Open picture...* instead.",
                        "Type a name at *Name of the scenery*. Tick *Mirror*, or drag *Size, %*. The man beside it shows how large it is.",
                        "Under In the game, tick *Blocks the way* if nobody may walk through it.",
                        "Click *Add to the game and place...* and *OK*. This writes to your game folder. Only looking? Click Skip.",
                        "Click the map to put it down."),
                    new TutorialStep("Take pieces from another game", "Walls, scenery and tiles of a total conversion. You need its folder on this computer; without one, click Next.", "pieces").Do(
                        "Click *Show me*. You also find it in the *Editors...* menu under *Pieces from other games...*.",
                        "Click *Choose other game...* and choose the folder of the other game. It is only read.",
                        "Choose a kind on the left, such as *Scenery*. Type a part of a name at *Find a piece* to look for one.",
                        "Click the pictures you want, then *Add to my game...* and *OK*.",
                        "The first piece hangs on the mouse. Click the map to put it down. All of them are under *Recent* below the map."),
                    new TutorialStep("Use a stamp of another game", "A whole house of Sonora or Olympus in your own map. You need M.U.C.K. and that game; without them, click Next.", "stampfiles").Do(
                        "Click *Show me*. On the left, click a game that is not the one you have open.",
                        "The editor asks where that game is. Choose its folder.",
                        "Click a picture. The editor says how many new pieces and tiles your game gets.",
                        "Click *Add its tiles* and *OK*. *Use the closest tiles of my game* saves room for tiles.",
                        "Click the map to put the stamp down.")),
            };
        }
    }
}
