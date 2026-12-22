using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of the Check tab; UiTips adds them to its list.</summary>
    internal static class UiTipsCheck
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Pick:gameexe"] = "The .exe in your game folder that Test in Game starts. The editor remembers it for each game folder.",
            ["Check:show"] = "Go to the place on the map and select the object there.",
            ["Check:next"] = "Go to the next of these places. After the last one it starts again.",
            ["Check:list"] = "Open or close the list of all these places.",
            ["Check:fixall"] = "Do all simple repairs at once. One Undo takes them all back.",
            ["Check:fixLevel"] = "Turn on the elevation the objects lie on, so they are saved.",
            ["Check:fixStart"] = "Move the player start to the nearest free hex of the part of the map where a way out can be reached and most people and things are.",
            ["Check:fixStartTurn"] = "Let the player face north-east at the start.",
            ["Check:fixPlace"] = "Move people and items from outside the map to the player start. Remove walls and scenery outside the map.",
            ["Check:fixId"] = "Give each of these objects an id of its own. The first object with an id keeps it.",
            ["Check:fixName"] = "Make a name the game accepts: at most 8 letters or numbers, then .MAP.",
            ["Check:fixTurn"] = "Give these objects a direction from 0 to 5.",
            ["Check:fixStored"] = "Take the place on the map away from items that lie in an inventory.",
            ["Check:fixPointer"] = "Set the number back to 0. The game fills it in by itself.",
            ["Check:fixBroken"] = "Remove the broken entries from the inventories.",
            ["Check:fixQuantity"] = "Set the quantity of these items to 1.",
            ["Check:fixScript"] = "Link the scripts of these objects again. A script the game does not have is removed.",
            ["Check:fixMapScript"] = "Set the map script to 0: no map script.",
            ["Check:fixMapNumber"] = "Give the map the number it has in the game's maps.txt.",
            ["Check:fixEdges"] = "Set the missing or wrong edges to the full map.",
            ["Check:fixBlockers"] = "Add blockers under wide scenery and containers on all elevations. Nothing gets cut off from the rest of the map.",
            ["Check:music"] = "Open the Map tab, where the music of the map is chosen.",
            ["Check:entrance"] = "Take the Set entrance tool. Then click the hex where the player starts.",
            ["Check:exits"] = "Take the Exit grids tool to draw a way off the map.",
            ["Check:floor"] = "Take the Paint floor tool.",
            ["Check:world"] = "Open the world map to add this map as an entrance of a place.",
        };
    }
}
