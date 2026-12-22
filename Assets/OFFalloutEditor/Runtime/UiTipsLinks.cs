using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips for connecting exit grids, ladders and stairs; UiTips adds them to its list.</summary>
    internal static class UiTipsLinks
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Pick on the map..."] = "Choose the map and click the hex where the player arrives. It fills in the numbers for you.",
            ["Go there"] = "Show the place on this map where it leads.",
            ["Open that map there"] = "Open the other map at the place where this leads. It asks first if you have unsaved changes.",
            ["Link:Back"] = "Go back without changing anything.",
            ["Link:Done"] = "Use this place. One Undo takes it all back.",
            ["Link:This map"] = "The player stays on this map.",
            ["Link:World map"] = "The player leaves to the world map. Only exit grids can do this.",
            ["Link:Elevation"] = "The level where the player arrives.",
            ["Link:Group"] = "Exit grids lie in groups. On: every exit grid that touches this one gets the same target. Off: only this one.",
            ["Make the way back"] = "Put a matching ladder, stairs or a line of exit grids beside the arrival, leading back here. Nothing is added when there is a way back already.",
            ["Hide roofs"] = "Look inside buildings. The map does not change.",
            ["Show blocked hexes"] = "Mark walls and blockers, where nobody can stand.",
            ["Link:Turn0"] = "The player arrives facing up and right.",
            ["Link:Turn1"] = "The player arrives facing right.",
            ["Link:Turn2"] = "The player arrives facing down and right.",
            ["Link:Turn3"] = "The player arrives facing down and left, as in most of the game's own maps.",
            ["Link:Turn4"] = "The player arrives facing left.",
            ["Link:Turn5"] = "The player arrives facing up and left.",
        };
    }
}
