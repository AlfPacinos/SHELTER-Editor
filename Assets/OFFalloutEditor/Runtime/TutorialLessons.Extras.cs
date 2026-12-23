namespace OFFalloutEditor
{
    /// <summary>The lesson about the smaller tools: history, check moves, replace, cache and reports.</summary>
    public static partial class TutorialLessons
    {
        private static TutorialLesson[] Extras()
        {
            return new[]
            {
                new TutorialLesson("extras", "Handy tools", "See the history, check critter moves, replace words in texts, and find the cache and error report.", "handy",
                    new TutorialStep("See the history", "Undo keeps more than one step. The list shows each step by its name.", "map").Do(
                        "Click *Show me*. At the top bar click *History*.",
                        "Click a step in the list to go back before it. Steps you took back are below and can be clicked again."),
                    new TutorialStep("Check a character's moves", "The character checker looks at all moves, facings, colours, edges and poses.", "characters").Do(
                        "Click *Show me*. On the character screen click *Check moves...*.",
                        "Click a move on the left. Step through its frames with the arrows in the middle. Findings are on the right."),
                    new TutorialStep("Replace words in texts", "You can change a word in dialogue and text files. Look first, then write.", "findtext").Do(
                        "Click *Show me*. Type the old word at *Text to find* and the new word at *Replace with*.",
                        "Click *Preview replace*. If the list is right, click *Replace all* and then *OK*. Old files stay as .bak."),
                    new TutorialStep("Clean the cache or save a report", "Cache files are safe to remove. A report helps when something goes wrong.", "map").Do(
                        "Click *Show me*. On the start screen, click *Cache...* to see the cache files and *Clear cache*.",
                        "If something goes wrong, click *Report a problem...* on the start screen. Read the file before you share it.")),
            };
        }
    }
}
