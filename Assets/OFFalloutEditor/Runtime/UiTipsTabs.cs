using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of the map tabs, stamps and Find text; UiTips adds them to its list.</summary>
    internal static class UiTipsTabs
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Map tab"] = "The open maps. Click a tab to switch. Drag a tab to move it. A * means unsaved changes. Middle or right mouse button closes a tab, after a warning.",
            ["Map bar"] = "Fold the map bar away for more room on a small screen, and show it again.",
            ["Map tab close"] = "Close this map. The editor always asks first, also when the map is saved.",
            ["Map tab left"] = "Show the tabs to the left.",
            ["Map tab right"] = "Show the tabs to the right.",
            ["Map tab list"] = "A list of every open tab. Click one to switch to it.",
            ["Map tab reopen"] = "Open the last closed tab again, with its undo steps (Ctrl+Shift+T).",
            ["Map tabs save all"] = "Save every open map that has unsaved changes. The editor asks once (Ctrl+Shift+S). A new map is saved first with Save As.",
            ["Map tabs close all"] = "Close every open map and start a new empty map. The editor asks first and names the maps with unsaved changes.",
            ["Main menu art..."] = "Put a picture of your own behind the main menu of the game or mod.",
            ["Choose picture..."] = "Pick a PNG or JPG for the main menu. Nothing is written yet.",
            ["Put it in the game..."] = "Write the picture into the game or mod, for the game itself and for the Hi-Res Patch. It asks first.",
            ["Take it out again..."] = "Bring back the main menu that was there before. Your own picture file is not touched.",
            ["MenuArt:Normal"] = "The menu as the game shows it without the Hi-Res Patch.",
            ["MenuArt:Hi-Res Patch"] = "The menu as the Hi-Res Patch shows it, with the larger picture.",
            ["Zoom %"] = "Make the picture larger. 100 shows as much of it as fits.",
            ["Left to right"] = "Which part stays when the picture is wider than the screen: 0 is the left side, 100 the right side.",
            ["Top to bottom"] = "Which part stays when the picture is higher than the screen: 0 is the top, 100 the bottom.",
            ["Plates behind the buttons"] = "Paint the metal plates of the game's menu into the normal picture. Without them the words of the buttons lie on your picture.",
            ["Mix the colours"] = "Mix dots of two colours where the game has none that fits, so a sky has no stripes. Turn it off for drawings with flat colours.",
            ["Wide picture for the Hi-Res Patch"] = "Make the large picture 1280 x 720 for wide screens. Off, it is 1280 x 960.",
            ["Stamp files..."] = "Ready-made houses, ruins, junkyards and graveyards from the stamp files of M.U.C.K. or Gecko, as pictures.",
            ["Choose stamps folder..."] = "Pick the folder of M.U.C.K., its folder stamps, or a folder with stamps made in Gecko. The files are only read.",
            ["StampFiles:Set"] = "Show the stamps of this folder. They fit the open game.",
            ["StampFiles:Other"] = "These stamps were cut from another game. Open that game to use them.",
            ["StampFiles:Shelf"] = "Show only the stamps of this kind.",
            ["StampFiles:Place"] = "Click to take this stamp on the mouse, then click the map to put it down.",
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

        };
    }
}
