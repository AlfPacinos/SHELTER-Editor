using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of the Check tab; UiTips adds them to its list.</summary>
    internal static class UiTipsCheck
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Start where the map starts"] = "Forget the hex you chose with T.",
            ["Test equip"] = "Start the test with items, skills, quest stages and experience of your choice.",
            ["Add item to the test"] = "One more item the player carries when the test starts.",
            ["Add variable to the test"] = "Set a quest or another global variable for the test, such as a quest stage.",
            ["Add skill to the test"] = "Set a skill for the test. A skill cannot go below what the character starts with.",
            ["Add SPECIAL to the test"] = "Set Strength, Perception and so on for the test.",
            ["Delete test row"] = "Take this out of the test.",
            ["Check my mod..."] = "Check everything you changed together: maps, scripts, texts and quests, and that nothing they use is missing.",
            ["Check again"] = "Read all files again and check them.",
            ["Check whole game"] = "Check every map, script and quest of the game and its mods, also those that are not yours.",
            ["Open checked map"] = "Open this map. Asks first when the map on screen is not saved.",
            ["Show finding"] = "Open the map at this place.",
            ["All findings"] = "Show or hide the rest of the list.",
            ["Find who uses it"] = "Read every script again to list the dialogues that check or set this quest's variable.",
            ["Quest script"] = "Open this dialogue in the story editor to see where it checks or sets the quest.",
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
            ["Check:fixExitGrid"] = "Repair where the exit leads. With a wrong hex, the player arrives at the start of the other map.",
            ["Check:fixCritterHp"] = "Give living critters all their hit points back.",
            ["Fix exit grids in all maps..."] = "Fix bad exit-grid values in every map of the game folder.",
            ["Fix critter HP in all maps..."] = "Give living critters with less than 0 hit points all of them back, in every map of the game folder.",
            ["Fix edges in all maps..."] = "Fix missing or wrong Hi-Res Patch edges in every map of the game folder. Loads and writes each map's .edg file.",
            ["Fix start direction in all maps..."] = "Let the player face north-east at the start in every map with a wrong start direction.",
            ["Preview all maps"] = "Show which maps and how many values would change. Nothing is written.",
            ["Fix all maps"] = "Write the fix to every map in the game folder. Old files are kept as .bak, .bak.2 and so on (up to 5 copies).",
            ["Check:fixBlockers"] = "Add blockers under wide scenery and containers on all elevations. Nothing gets cut off from the rest of the map.",
            ["Check:fixBackFloor"] = "Lay the floor of each house on under its back wall, on all elevations. One Undo takes it back.",
            ["Check:music"] = "Open the Map tab, where the music of the map is chosen.",
            ["Check:entrance"] = "Take the Set entrance tool. Then click the hex where the player starts.",
            ["Check:exits"] = "Take the Exit grids tool to draw a way off the map.",
            ["Check:floor"] = "Take the Paint floor tool.",
            ["Check:world"] = "Open the world map to add this map as an entrance of a place.",
        };
    }
}
