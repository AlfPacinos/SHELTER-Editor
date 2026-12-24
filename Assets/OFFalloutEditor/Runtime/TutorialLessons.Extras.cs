namespace OFFalloutEditor
{
    /// <summary>The lesson about the smaller tools: history, check moves, replace, cache and reports.</summary>
    public static partial class TutorialLessons
    {
        private static TutorialLesson[] Extras()
        {
            return new[]
            {
                new TutorialLesson("extras", "Handy tools", "See the history, check critter moves, replace words in texts, and find the cache and error report.", "handy", Folder(),
                    new TutorialStep("Change something", "The history needs a step to show.", "map", "objects", StepRule.Up).Do(
                        "Click *Show me* to see the map.",
                        "In the pictures below the map, click any object. Then click a free place on the map to put it there."),
                    new TutorialStep("See the history", "Undo takes back one step. The list goes back many steps at once.", "map", "history", StepRule.On).Do(
                        "Click *Show me* to see the map.",
                        "In the top bar, beside Undo and Redo, click *History*."),
                    new TutorialStep("Go back in it", "Every line is one change. The newest is on top.", "map", "undone", StepRule.Up).Do(
                        "In the list, click the top line. It starts with Back 1. Not on the map? Click *Show me* first.",
                        "Open *History* again to see the step under Undone. Click it there and it comes back."),
                    new TutorialStep("Keep a snapshot", "A copy of the map under a name. Unlike undo steps, you can open it weeks later.", "map", "snapshots", StepRule.Up).Do(
                        "Click *Show me* to see the map. In the top bar, click *History*.",
                        "At the top of the list, click *Snapshots*. Type a name.",
                        "Click *Save snapshot*. Later, *Open* beside its name opens the copy in a new tab."),
                    new TutorialStep("Check a character's moves", "The editor compares your own critter with how the game makes its critters.", "characters", "movecheck", StepRule.On).Do(
                        "Click *Show me*. In the list on the left, click a character. You made one in the lesson about your own items and looks.",
                        "At the top, click *Check moves...*. No character yet? Skip this step."),
                    new TutorialStep("Read the findings", "! is wrong, ? is worth a look, - is not there. The game does not need many of these moves.", "characters").Do(
                        "Closed it? *Show me* opens the character screen again. On the left, click a move. The six pictures show it from all sides.",
                        "Click *Frame +* and *Frame -* to step through it. What to fix stands below the pictures.",
                        "Click *< Back to character*, then *< Back*. Then click *Next*."),
                    new TutorialStep("Replace a word in all texts", "Rename a person or a place in every dialogue at once. Look first: the preview writes nothing.", "findtext", "replaceseen", StepRule.Up).Do(
                        "Click *Show me*. Type the old word at *Text to find*.",
                        "At *Replace with*, type the new word.",
                        "Click *Preview replace*. It lists the files. Only *Replace all* would write them, after a question."),
                    new TutorialStep("Look at the cache", "The editor keeps what it learned from the game, so it starts faster. It is safe to clear.", "startscreen", "cache", StepRule.On).Do(
                        "Click *Show me*. The start screen opens.",
                        "Click *Cache...*. *Clear cache* would delete the files; the next start makes them again."),
                    new TutorialStep("When something goes wrong", "A report says what was open and which errors came up.", "startscreen").Do(
                        "Click *Show me*. On the start screen, click *Report a problem...* and choose a folder.",
                        "Read the file before you share it. Then click *Next*."),
                    new TutorialStep("Fix many maps at once", "The Check tab can repair the same safe problem in every map of the game folder.", "check").Do(
                        "Click *Show me*. The *Check* tab opens.",
                        "Under *Problems*, click *Fix exit grids in all maps...*, *Fix critter HP in all maps...*, *Fix edges in all maps...* or *Fix start direction in all maps...*.",
                        "Click *Preview all maps* to see what would change. *Fix all maps* writes them after a question."),
                    new TutorialStep("Recover unsaved work", "The editor keeps copies of work that was open when it closed badly.", "startscreen").Do(
                        "Click *Show me*. The start screen opens.",
                        "Click Recover unsaved work to list the copies kept after a crash. Each line shows its date and path.",
                        "Click *Open this snapshot* to load that copy as the map. If the current map is not saved, it asks first."),
                    new TutorialStep("Read the keybindings", "Options lists the keys that work in the editor.", "options").Do(
                        "Click *Show me*. The *Options...* screen opens.",
                        "Look under *Keybindings*. It lists the keys, for example Ctrl+Z for Undo and Ctrl+Q for Quit.",
                        "Click *< Back* to return to the editor."),
                    new TutorialStep("Go back to the main menu", "Quit to main menu leaves the editor and opens the start screen again.", "map").Do(
                        "Click *Show me* to see the map.",
                        "In the top bar, click *Quit to main menu*. The start screen opens again.",
                        "Your open maps stay in the editor. Click *Back to* your map on the start screen, or *Continue*.")),
            };
        }
    }
}
