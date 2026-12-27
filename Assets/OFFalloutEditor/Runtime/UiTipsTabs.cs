using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of the map tabs, stamps and Find text; UiTips adds them to its list.</summary>
    internal static class UiTipsTabs
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Map tab"] = "The open maps. Click a tab to switch to that map. Drag a tab left or right to move it to another place. A * means it has unsaved changes. The middle or right mouse button closes a tab, after a warning.",
            ["Map bar"] = "Fold the map bar away for more room on a small screen, and show it again.",
            ["Map tab close"] = "Close this map. The editor always asks first, also when the map is saved.",
            ["Map tab left"] = "Show the tabs to the left.",
            ["Map tab right"] = "Show the tabs to the right.",
            ["Map tab list"] = "A list of every open tab. Click one to switch to it.",
            ["Map tab reopen"] = "Open the last closed tab again, with its undo steps (Ctrl+Shift+T).",
            ["Map tabs save all"] = "Save every open map that has unsaved changes. The editor asks once (Ctrl+Shift+S). A new map is saved first with Save As.",
            ["Map tabs close all"] = "Close every open map and start a new empty map. The editor asks first and names the maps with unsaved changes.",
            ["Stamp:Save"] = "Save what is selected as a stamp, so you can put it down again on any map, also after a new start.",
            ["Stamp:Place"] = "Put this stamp down: it follows the mouse, and a click puts it there. Esc or a right click stops.",
            ["Stamp:Delete"] = "Remove this stamp from the list. Maps that used it do not change.",
            ["Contents..."] = "Open a window with everything it holds. A double click on it on the map does the same.",
            ["Contents:Close"] = "Close this window. Esc does the same.",
            ["Contents:Open"] = "Look into this bag or box.",
            ["Contents:Back"] = "Back to what holds this bag or box.",
            ["Find text..."] = "Search every dialogue and script of the game and its mods for a word or a name.",
            ["Text to find"] = "The word or name to look for. Upper and lower case letters count the same.",
            ["Look in"] = "Search in dialogue texts, in compiled scripts, or in both.",
            ["Find now"] = "Start the search. It can take a few seconds.",
            ["< Back"] = "Go back to the map."
        };
    }
}
