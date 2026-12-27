using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of the new tools: history, critter check, replace, cache, error report and session.</summary>
    internal static class UiTipsNew
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["History"] = "List the undo and redo steps of this map by name. Click one to go back or forward several steps.",
            ["Steps"] = "The changes you made on this map since you opened it.",
            ["Snapshots"] = "Copies of a map that you keep under a name. They stay after a new start.",
            ["Snapshot name"] = "A name that tells you later what this copy is, such as: before the fire.",
            ["Save snapshot"] = "Keep a copy of the map as it is now. Your map file does not change.",
            ["Open snapshot"] = "Open this copy in a new tab. The map as it is now stays open too.",
            ["Delete snapshot"] = "Delete this copy, after a question. The map itself does not change.",
            ["History close"] = "Close the history list. Esc does the same.",
            ["History step"] = "Go back to the map as it was before this step. All newer steps go to Undo as well.",
            ["History redo"] = "Do this undone step again, and every step before it in the list.",
            ["Check moves..."] = "Check the character against how the game's own critters are made: all moves, six facings, palette colours, edges, poses and dead pictures.",
            ["Check moves back"] = "Return to the character screen. Nothing is lost.",
            ["Check moves again"] = "Run the checks again after a change.",
            ["Check move row"] = "Show this move with all six facings and its findings.",
            ["Check frame back"] = "Show the frame before this one in all six facings.",
            ["Check frame forward"] = "Show the next frame in all six facings.",
            ["Preview replace"] = "Look for the text in dialogue and text .MSG files and show what Replace all will change. Nothing is written yet.",
            ["Replace all"] = "Write the replacement after one question. The old files are kept as .bak, .bak.2 and so on (up to 5 copies).",
            ["Cache..."] = "See the prototype and learned-data cache files, their size, and clear them.",
            ["Refresh cache list"] = "Read the cache folder again.",
            ["Clear cache"] = "Delete the cache files. The next start reads prototypes and learns map data again. Maps and mods do not change.",
            ["Report a problem..."] = "Save a small text file with the version, open maps, mods and the last errors, to a folder you choose.",
            ["Recent:Open"] = "Open this recent map file again in a new tab.",
            ["Cache"] = "Prototype and learned map data cache files kept by the editor.",
            ["Find object"] = "Type part of a name, id or hex to filter the object list on this elevation.",
            ["All elevations"] = "List objects on every elevation, not just the active one.",
            ["Object type"] = "Show only one kind of object in the list on this elevation.",
            ["Add current game folder"] = "Add the open game folder to this project's source list. It must be a game folder.",
            ["Save sources and reload"] = "Save the source list in the project folder and load the project again.",
            ["Show source conflicts"] = "List the files that more than one source provides. The first source wins.",
            ["Show map sources"] = "List every map and the source it is read from.",
            ["Health check"] = "Check the project's sources for missing folders, disabled sources and conflicts.",
            ["Export reports"] = "Write the conflict and map source reports to the project folder.",
            ["Import into project"] = "Copy this quest or dialogue file from a source into the project folder.",
            ["Save source list as template"] = "Save the source list under the template name for new projects.",
            ["Enable all"] = "Turn every source on.",
            ["Disable all"] = "Turn every source off.",
            ["Remove disabled"] = "Take every source that is off out of the list.",
            ["Undo remove"] = "Put the last removed source back in the list.",
            ["Top"] = "Move this source to the top of the list.",
            ["Bottom"] = "Move this source to the bottom of the list.",
        };
    }
}
