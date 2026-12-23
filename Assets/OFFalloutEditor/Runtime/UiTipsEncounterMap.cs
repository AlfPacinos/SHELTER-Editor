using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of the encounter planner; UiTips adds them to its list.</summary>
    internal static class UiTipsEncounterMap
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Encounter planner..."] = "Make a map for random encounters: camps, farms, forest, coast, mountain or ruined city, from pieces of the game's own maps.",
            ["Enc:Move"] = "Drag a lot or a small thing to another place, or the green mark where the player starts. Right click takes a lot away.",
            ["Enc:Place"] = "Put the lot you picked on the right on the map. Click where it should stand.",
            ["Enc:Forest"] = "Paint forest with the mouse. The right button takes it away.",
            ["Enc:Clear forest"] = "Take forest away with the mouse.",
            ["Enc:Enemy"] = "Put a person or an animal at one place. Pick who under Enemies on the right.",
            ["EncSide:Land"] = "The ground, the lots and the forest.",
            ["EncSide:Enemies"] = "Whom the player meets here, and where on the world map.",
            ["Enc:Deselect"] = "Let go of the lot on the mouse. A right click on the map or Esc does the same.",
            ["Enc:foe"] = "Pick this one, then click on the map where it should stand. Click it again to let go.",
            ["Add a group"] = "Choose who comes, how many, and in which areas of the world map.",
            ["Take the group away"] = "The game brings nobody of its own to this map.",
            ["Pick areas on the world map..."] = "Choose the squares of the world map where the player can run into this.",
            ["Clear areas"] = "Take all picked squares out.",
            ["Areas done"] = "Back to the encounter, with these areas.",
            ["New encounter on this map..."] = "Choose whom the player meets on this map, and in which areas of the world map.",
            ["Add this encounter to the game"] = "Write it to the game folder, or to your open mod. The map must be saved.",
            ["Save the changed encounter"] = "Write the changes to the game folder, or to your open mod.",
            ["Change encounter"] = "Change who comes, how many, and where.",
            ["Take out encounter"] = "The player does not meet this one any more.",
            ["Close encounter"] = "Close it without writing. What is in the game stays.",
            ["< Back to the encounter"] = "Go back to who, how many and where.",
            ["Player reads"] = "What the game says after: You encounter. For example: A band of slavers.",
            ["EncSize:1"] = "Small brush.",
            ["EncSize:2"] = "Medium brush.",
            ["EncSize:3"] = "Large brush.",
            ["Enc:Undo"] = "Take back the last change of the plan (Ctrl+Z).",
            ["Enc:Redo"] = "Do the change of the plan again (Ctrl+Y).",
            ["Enc:Zoom -"] = "See more of the map. The mouse wheel does it too.",
            ["Enc:Zoom +"] = "See the map closer. The mouse wheel zooms at the mouse.",
            ["Enc:Fit"] = "Show the whole map again.",
            ["New plan"] = "Another map with the same settings. Undo plan brings this one back.",
            ["Make this map"] = "Open this map in the editor, to work on it with all tools and save it.",
            ["Terrain"] = "The land of the encounter, as on the world map: desert, mountain, ocean (coast) or city.",
            ["Frame of"] = "The map of the game that gives the border, the exits and, on coast and mountain, the shore or the cliff.",
            ["Plan seed"] = "The same number with the same settings gives the same plan.",
            ["Lots"] = "How many camps, houses, corrals and gardens.",
            ["Small things"] = "Bones, cacti, wild plants, a wreck or a grave here and there.",
            ["Forest, %"] = "How much of the land is forest. Ways to the exits stay open.",
            ["Rough ground, %"] = "How much of the sand is stony ground. The grass grows there.",
            ["Streets"] = "Old streets, worn by sand, that cross the map.",
            ["Ruins"] = "Pieces of ruined houses, most of them along the streets.",
            ["Plan again with these settings"] = "Make a new plan. Undo plan brings back the one you changed.",
            ["Kind of lot"] = "Which lots to show below.",
            ["Enc:lot"] = "Pick this lot, then click on the map where it should stand. Click it again to let go.",
            ["New map name"] = "The file name of the new map: up to 8 letters and numbers, then .MAP.",
            ["Add to random encounters"] = "Put this map in the game's list, so the player can meet it while travelling.",
            ["Take out of random encounters"] = "The game will not pick this map for random encounters any more."
        };
    }
}
