using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of Select area and More tools; UiTips adds them to its list.</summary>
    internal static class UiTipsGroups
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["More tools"] = "Roof, fill, erase, roads, streets, ruins, blockers, tilesets and Fill the ground. The editor remembers if this is open.",
            ["Tool:Select area"] = "Drag a box to select a part of the map, for example a house. Then move, copy, turn or delete it. (Work in progress: check the result.)",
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
