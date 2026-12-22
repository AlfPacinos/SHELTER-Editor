using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of the tutorial.</summary>
    public static class UiTipsTutorial
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Tutorial"] = "Learn the editor in short lessons: maps, caves, dialogues, quests, the world map and mods.",
            ["Start lesson"] = "Begin this lesson. A strip at the bottom says what to do.",
            ["Fold list"] = "Show or hide the list of steps. Drag its title to move it.",
            ["Show me"] = "Open the tool or screen for this step. You do the step yourself.",
            ["Step back"] = "Read the step before this one again.",
            ["Next step"] = "Go on to the next step, also when this one is not done.",
            ["Next lesson"] = "Begin the lesson that comes after this one.",
            ["More about it"] = "Open the help page about this lesson.",
            ["Lessons"] = "Back to the list of all lessons.",
            ["Stop lesson"] = "Close the lesson. What you made stays. The start screen opens the tutorial again."
        };
    }
}
