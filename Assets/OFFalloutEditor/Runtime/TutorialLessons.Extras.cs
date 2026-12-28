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
                        "Click *Edit* at the top, then *History*."),
                    new TutorialStep("Go back in it", "Every line is one change. The newest is on top.", "map", "undone", StepRule.Up).Do(
                        "In the list, click the top line. It starts with Back 1. Not on the map? Click *Show me* first.",
                        "Click *Edit*, then *History* again to see the step under Undone. Click it there and it comes back."),
                    new TutorialStep("Keep a snapshot", "A copy of the map under a name. Unlike undo steps, you can open it weeks later.", "map", "snapshots", StepRule.Up).Do(
                        "Click *Show me* to see the map. Click *Edit* at the top, then *History*.",
                        "At the top of the list, click *Snapshots*. Type a name.",
                        "Click *Save snapshot*. Later, *Open* beside its name opens the copy in a new tab."),
                    new TutorialStep("Check a character's moves", "The editor compares your own critter with how the game makes its critters.", "characters", "movecheck", StepRule.On).Do(
                        "Click *Show me*. In the list on the left, click a character. You made one in the lesson about your own items and looks.",
                        "At the top, click *Check moves...*. No character yet? Skip this step."),
                    new TutorialStep("Read the findings", "! is wrong, ? is worth a look, - is not there. The game does not need many of these moves.", "characters").Do(
                        "Is the check closed? On the character screen click *Check moves...* at the top. From the map, click *Show me* first.",
                        "On the left, click a move. The six pictures show it from all sides.",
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
                    new TutorialStep("Go on where you stopped", "Your project comes back with its maps, its screen and its dialogue.", "startscreen").Do(
                        "Click *Show me*. The start screen opens.",
                        "Look at the top of the list for *Continue project*. The line below it says where you were. It shows only when you have a project.",
                        "Click it to go on there. *Continue map* opens only the last map, without the rest."),
                    new TutorialStep("Set up the editor", "Size of the text, the start screen, the game folder, and a list of all keys.", "options").Do(
                        "Click *Show me*. The same screen is in the *File* menu: *Options...*.",
                        "Under UI size, drag the slider or click *-* and *+* to make the text bigger or smaller. Under Keybindings you see every key.",
                        "Click *< Back*. Then click *Next*."),
                    new TutorialStep("See what is new", "Every published version with what it brought. It is loaded from the internet.", "startscreen").Do(
                        "Click *Show me*. The start screen opens.",
                        "Click *What's new...*. Scroll down to older versions.",
                        "Click *< Back*. Then click *Next*."),
                    new TutorialStep("Replace a thing on this map", "All objects of one kind become another kind, such as one chair for another.", "select").Do(
                        "Click *Show me*, then click a wall, an item or a piece of scenery on the map.",
                        "In the panel on the right, click *Replace this prototype in this map...*. Type a name or number at *Replace with (PID or name)*.",
                        "Click *Replace now*, then *OK*. *Undo* at the top takes it back."),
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
                        "Click *File* at the top, then *Main menu*.",
                        "Click *Go to the editor* to come back.")),
                new TutorialLesson("totalconversion", "Total conversion project", "Use more than one source folder for assets.", "totalconversion", Folder(),
                    new TutorialStep("Open the projects screen", "A project is a folder of its own for a big mod. Its quests and dialogues are its own.", "projects", "projects", StepRule.On).Do(
                        "Click *Show me*. On the start screen you find it at *Start a new project...*.",
                        "Here you make a new project. The ones you have are at *Open project...*, also on the start screen."),
                    new TutorialStep("Name it and choose a place", "The editor makes a new folder with that name there.", "projects").Do(
                        "Click *Show me* if you see another screen. At *Project name*, type a name.",
                        "Click *Choose where...*, go to the folder that shall hold the project and click *Use this folder*."),
                    new TutorialStep("Choose the source folders", "Art, maps and scripts are read from these games. They are never changed.", "projects").Do(
                        "Click *Show me* if needed, then *Add current game folder*, or *Add source folder...* for another game or a mod.",
                        "With two or more, click *Up* and *Down*, or drag a row. When two have the same file, the upper one wins, so a mod stands above its game.",
                        "The ticks under a folder say what it gives. Take away the tick at sounds, for example, and its music is not used."),
                    new TutorialStep("Make the project", "If you only practise, read this and click Next.", "projects").Do(
                        "Click *Show me* if needed, then *Create project*. The editor makes the folder and opens it.",
                        "From now on everything you save for the game goes into the project, and the next start opens it again."),
                    new TutorialStep("Bring in quests and dialogues", "A project starts without them, so take over the ones you want to keep.", "projectopen").Do(
                        "Click *Show me*. With a project open, its settings stand below the list of your projects.",
                        "Click *Import all dialogues and quests* beside a source, then *OK*. What the project has already stays. The empty lists of dialogues and quests have this button too.",
                        "For one file only, type for example data/quests.txt at *Relative path* and click *Import into project*.",
                        "*Show source conflicts* lists files that more than one folder has, and *Health check* finds missing folders."),
                    new TutorialStep("Look into a mod without its game", "A mod that has no master.dat opens too, with its game read below it.", "options").Do(
                        "Click *Show me*, then *Change folder...*, go to the folder of the mod and click *Use this folder*.",
                        "The editor asks which game the mod is for. The one marked (fits best) knows most of its files. Click it.",
                        "If your game is not in the list, click *Another folder...* there and choose it.",
                        "Nothing is installed. What you save goes into the folder of the mod, and the game stays as it is."),
                    new TutorialStep("Go back to your game", "Your project stays on the disk and waits for you.", "options").Do(
                        "Click *Show me*, then *Change folder...*, go to your game and click *Use this folder*.",
                        "To open the project again, click *Open project...* on the start screen and *Open* beside its name. Choose a mod there, and the editor offers to make a project of it.")),
            };
        }
    }
}
