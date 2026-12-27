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
                    new TutorialStep("Look at the cache", "The editor keeps what it learned from the game, so it starts faster. It is safe to clear.", "options", "cache", StepRule.On).Do(
                        "Click *Show me*. The Options screen opens.",
                        "Click *Open cache...*. *Clear cache* would delete the files; the next start makes them again."),
                    new TutorialStep("When something goes wrong", "A report says what was open and which errors came up.", "startscreen").Do(
                        "Click *Show me*. On the start screen, click *Report a problem...* and choose a folder.",
                        "Read the file before you share it. Then click *Next*."),
                    new TutorialStep("Open a copy after a crash", "Your unsaved maps come back by themselves. When one cannot be opened, its copy waits on the start screen.", "startscreen").Do(
                        "Click *Show me*. The start screen opens.",
                        "With a copy there, a button Recover unsaved work stands below the others. Click it, then *Open this snapshot*.",
                        "No such button? Then nothing was lost. Click *Next*.")),
                new TutorialLesson("care", "Settings and all maps at once", "Set the editor up, see what is new, and change something on every map in one go.", "options", Folder(),
                    new TutorialStep("Set up the editor", "Size of the text, the start screen, the game folder, and a list of all keys.", "options").Do(
                        "Click *Show me*. The same screen opens with *Options...* in the top bar.",
                        "Under UI size, drag the slider or click *-* and *+* to make the text bigger or smaller. Under Keybindings you see every key.",
                        "Click *< Back*. Then click *Next*."),
                    new TutorialStep("See what is new", "Every published version with what it brought. It is loaded from the internet.", "startscreen").Do(
                        "Click *Show me*. The start screen opens.",
                        "Click *What's new...*. Scroll down to older versions.",
                        "Click *< Back*. Then click *Next*."),
                    new TutorialStep("Replace a thing on this map", "All objects of one kind become another kind, such as one chair for another.", "select").Do(
                        "Click *Show me*, then click a wall, an item or a piece of scenery on the map.",
                        "In the panel on the left, click *Replace this prototype in this map...*. Type a name or number at *Replace with (PID or name)*.",
                        "Click *Replace now*, then *OK*. *Undo* in the top bar takes it back."),
                    new TutorialStep("Replace it on every map", "The same for all maps of the game folder. Look first: the preview writes nothing.", "select").Do(
                        "Click *Show me* and click an object on the map.",
                        "Click *Replace this prototype in all maps...* and type the new name or number.",
                        "Click *Preview all maps* to see the list. *Replace all maps* writes them after a question; Undo does not take that back."),
                    new TutorialStep("Repair every map", "Wrong exits, hit points, edges and start directions can stop a map from working.", "check").Do(
                        "Click *Show me*. The *Check* tab opens. Scroll down to All maps of the game.",
                        "Click *Fix exit grids in all maps...*, then *Preview all maps*. The maps of the game itself have none of these faults.",
                        "*Fix all maps* would write them after a question. Click *Cancel*, then *Next*."),
                    new TutorialStep("Find mods that clash", "When two mods change the same file, the game uses only one of them.", "mods").Do(
                        "Click *Show me*. The list of your mods opens.",
                        "With two mods or more, click *Report conflicts*. It names the files and the mods.",
                        "Click *< Back* at the top. Then click *Next*."),
                    new TutorialStep("Go to the main menu", "The start screen again. Your maps stay open.", "map").Do(
                        "Click *Show me* to see the map.",
                        "In the top bar, click *Quit to main menu*.",
                        "Click *Go to the editor* to come back.")),
                new TutorialLesson("totalconversion", "Total conversion project", "Use more than one source folder for assets.", "totalconversion", Folder(),
                    new TutorialStep("Read the help page", "Total conversions use more than one source folder.", "").Do(
                        "Press *Help (F1)* and open the page Total conversion project.",
                        "Read how source folders are ordered and how repeated sprites are kept once."),
                    new TutorialStep("Choose source folders", "Add source folders and put them in priority order.", "").Do(
                        "Click *Start a new project...* on the start screen.",
                        "Add source folders with *Add source folder...*.",
                        "Use *Up* and *Down* to set priority. The first source wins for repeated sprites."),
                    new TutorialStep("Open the project later", "The project keeps its own data and maps.", "").Do(
                        "Click *Open project...* on the start screen.",
                        "The editor reads assets from all sources in priority order.")),
            };
        }
    }
}
