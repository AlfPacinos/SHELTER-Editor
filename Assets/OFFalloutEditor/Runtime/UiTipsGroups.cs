using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of the main screen and Select area; UiTips adds them to its list.</summary>
    internal static class UiTipsGroups
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Menu head:File"] = "New maps, open, save and close, the game for new maps, options, and quit.",
            ["Menu head:Edit"] = "Undo, redo, the list of changes, and copy properties.",
            ["Menu head:View"] = "Zoom, the ruler, and the size of all text and buttons.",
            ["Menu head:Create"] = "All you can make beside the map: characters, talking heads, dialogues, the world map, encounters, caves, items and more.",
            ["Menu head:Help"] = "The help book, the tutorial and what is new.",
            ["Menu head:Show"] = "What you see on the map: roofs, walls, objects, grids and blockers. This changes only the view, never the map.",
            ["Story head:File"] = "New dialogues, also from a template, open, save, copy, and put them in the game.",
            ["Story head:Edit"] = "Undo, redo, add or delete a box, and replace words in the whole dialogue.",
            ["Story head:View"] = "Tidy up the boxes, show all of them, and look for mistakes.",
            ["Quest head:File"] = "Save the quests, write dialogue and quests into the game together, or read the quests again.",
            ["Quest head:Edit"] = "Make a new quest or delete the picked one.",
            ["Quest head:View"] = "Name the stages that the scripts of the game use, and compare quests and dialogue.",
            ["Story tab:Node"] = "The box you picked: what the NPC says, what happens then, and the replies.",
            ["Story tab:Dialogue"] = "The whole dialogue: its name, which box opens it, and when the NPC stops talking.",
            ["Story tab:NPC"] = "What the NPC is and does: talking head, shop, a quest to bring an item, and follower.",
            ["Story tab:In the game"] = "Put the dialogue in the game: its place in the list of scripts, the compiler, and the problems found.",
            ["New for 1"] = "New maps are made for Fallout 1.",
            ["New for 2"] = "New maps are made for Fallout 2.",
            ["Dialogues and quests"] = "Open the Story tab at the right: dialogues, quests and the game's text files.",
            ["Elevation button"] = "Work on this level of the map. All tools and lists use it.",
            ["Elevation empty"] = "This level is empty. Draw on it, and it becomes part of the map.",
            ["More settings"] = "Settings of this tool that you seldom need.",
            ["How it works"] = "What this tool does, step by step.",
            ["Tool:Select area"] = "Drag a box to select a part of the map, for example a house. Then move, copy, turn or delete it.",
            ["Area:Objects"] = "Take the walls, scenery, items, critters and exit grids along. Their blockers always go with them.",
            ["Area:Floor"] = "Take the floor along. Empty squares leave the ground at the new place as it is.",
            ["Area:Roof"] = "Take the roof along.",
            ["Leave floor behind"] = "Keep the floor at the old place too. Off: the hole gets the ground around it when that is one tile or desert sand, else it stays empty.",
            ["Take the ground around it too"] = "Off: plain ground at the edge of a building stays, so no seams show at the new place. On: every square of the box goes along.",
            ["Move the player start too"] = "The player start is in the box. On: it moves along. It is never copied or deleted.",
            ["Area:Copy"] = "Copy the selection (Ctrl+C). You can paste it on another elevation or in another map.",
            ["Area:Paste"] = "Paste the last copy (Ctrl+V): it follows the mouse, and a click puts it down.",
            ["Area:Duplicate"] = "Make a second one (Ctrl+D): it follows the mouse, and a click puts it down.",
            ["Area:Turn"] = "Turn critters, scenery and items by 60 degrees around the middle (R). Walls, floors and roofs have fixed pictures and cannot turn.",
            ["Area:Delete"] = "Delete what is selected (Delete key). The player start stays.",
            ["Area:Deselect"] = "Let go of the selection, or stop a paste (Esc). The map does not change.",
        };
    }
}
