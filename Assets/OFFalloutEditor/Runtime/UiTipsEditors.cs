using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of the full-screen editors and dialogs; UiTips adds them to its list.</summary>
    internal static class UiTipsEditors
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            // Dialogue tab and designer
            ["Open dialogue designer"] = "Design an NPC conversation as a graph, test it and export it.",
            ["Open quest editor"] = "Edit the Pip-Boy quest list.",
            ["New dialogue"] = "Start a new message file.",
            ["Find dialogue"] = "Type part of a file name.",
            ["File name (8.3 .MSG)"] = "Name of the message file: 1 to 8 letters plus .MSG.",
            ["Message ID"] = "The number scripts use to show this line.",
            ["Sound"] = "Speech file played with the line (optional).",
            ["Add line"] = "Add a line with the next free number.",
            ["Remove line"] = "Delete this line.",
            ["Save to game folder"] = "Write the file into the game's data folder, where the game reads it first.",
            ["Reload"] = "Read it again from the game data. Asks first if you have unsaved changes.",
            ["Add node"] = "Add a new box: something the NPC says.",
            ["Delete node"] = "Delete the selected box.",
            ["Add reply"] = "Add a player reply to this box.",
            ["Delete reply"] = "Delete this reply.",
            ["Add condition"] = "Add a rule that must pass for this to show.",
            ["Add result"] = "Add something that happens when this is chosen.",
            ["Add start rule"] = "Add a rule that picks which box opens the talk.",
            ["Open the dialogue here (add start rule)"] = "Make this box open the talk (under the rules you set).",
            ["Test / Simulate"] = "Play the dialogue as the game would, with a test character.",
            ["Export to game"] = "Write the script (.ssl) and text (.MSG), and compile with sslc if set. Asks before it replaces files it did not write.",
            ["Restart"] = "Start the test talk again with the character's new values.",
            ["Show hidden replies and why"] = "Also list replies the test character cannot see, with the reason.",
            ["Find sslc.exe..."] = "Point to sfall's script compiler to compile exported scripts.",
            ["Script name (8 letters)"] = "Name of the NPC's script file.",
            ["NPC name"] = "Name shown for the NPC.",
            ["Modifier"] = "Added to the roll (negative makes it harder).",
            ["Karma"] = "The player's karma.",
            ["Level"] = "The player's level.",
            // Quests
            ["New quest"] = "Add a quest with a new global variable.",
            ["Delete quest"] = "Remove the quest from the list.",
            ["Shown from stage"] = "The Pip-Boy lists the quest once its variable reaches this value.",
            ["Done from stage"] = "The Pip-Boy marks the quest done at this value.",
            ["Note (comment)"] = "A note for yourself; the game ignores it.",
            // World map
            ["New location"] = "Add a place in the middle of the view.",
            ["Undo world map"] = "Take back the last change to the locations (Ctrl+Z). Undo works until you save or reload.",
            ["Redo world map"] = "Do again what Undo took back (Ctrl+Y).",
            ["Name"] = "Name of the place.",
            ["World X"] = "Position on the world map, in pixels from the left.",
            ["World Y"] = "Position on the world map, in pixels from the top.",
            ["Known at the start of the game"] = "Shown on the world map from the start (off: a script or the player finds it).",
            ["Town map art"] = "Number of the town map picture (-1: no town map).",
            ["Town map label art"] = "Number of the town map's name picture.",
            ["Open map"] = "Open this entrance's map in the editor.",
            ["Add entrance"] = "Add another way into this place (up to 10).",
            ["Remove this location"] = "Remove this place (only places you added).",
            ["Town map X"] = "Where this entrance is on the town map.",
            ["Town map Y"] = "Where this entrance is on the town map.",
            ["Elevation (-1 = map start)"] = "Elevation the entrance starts on (-1: the map's own start).",
            ["Hex (-1 = map start)"] = "Hex the entrance starts on (-1: the map's own start).",
            ["Facing (0-5)"] = "Direction the player faces.",
            ["Size:Small"] = "Small circle on the world map.",
            ["Size:Medium"] = "Medium circle on the world map.",
            ["Size:Large"] = "Large circle on the world map.",
            // Help and pickers
            ["Index"] = "Back to the list of all help pages.",
            ["< Previous"] = "Previous help page.",
            ["Next >"] = "Next help page.",
            ["< Back"] = "Back to the map editor.",
            ["< Back to map"] = "Back to the map editor.",
            ["< Back to the map"] = "Back to the map editor.",
            ["Up"] = "Go to the folder above.",
            ["Go"] = "Go to the typed path.",
            ["Use this folder"] = "Use the folder you are in.",
            ["Open..."] = "Open a saved dialogue file.",
            ["Close"] = "Close this panel.",
            // Start screen
            ["Start screen"] = "Open the start screen again: continue, new map, open, game folder.",
            ["Continue"] = "Open the map file you worked on last.",
            ["Back to my map"] = "Close this screen. Your map is as you left it.",
            ["Show this screen at start"] = "Turn off to go straight to the editor. Help (F1) > Start screen opens it again.",
            ["Go to the editor"] = "Close this screen (Esc).",
        };
    }
}
