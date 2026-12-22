using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of the random encounters; UiTips adds them to its list.</summary>
    internal static class UiTipsEncounters
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Encounters"] = "Show the random encounters: whom the player can meet on each square of the world map, and how often.",
            ["Pick:enc"] = "Click to choose from the list.",
            ["Paint this square onto others"] = "Give other squares the same table and the same how often, by dragging over the map.",
            ["Give this square its own table"] = "Copy the table, so that changes are only for this square. Paint it onto others afterwards.",
            ["Encounter line"] = "Open or close this encounter.",
            ["Delete encounter"] = "Take this encounter out of the table.",
            ["Add encounter"] = "One more encounter in this table.",
            ["No variable"] = "The encounter does not depend on a variable any more.",
            ["Edit group"] = "See and change who is in this group.",
            ["New group"] = "Make a group of your own: which critters, what they hold and carry.",
            ["< Back to the table"] = "Go back to the encounters of the square.",
            ["Group name"] = "Letters, numbers and _.",
            ["Delete critter of group"] = "Take this critter out of the group.",
            ["Add a critter"] = "One more kind of critter in this group.",
            ["Already dead"] = "It lies there dead when the player arrives.",
            ["Empty hands"] = "It holds nothing.",
            ["Delete carried item"] = "It does not carry this any more."
        };
    }
}
