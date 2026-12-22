using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of the Fix-Boy recipes; UiTips adds them to its list.</summary>
    internal static class UiTipsFixboy
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Fix-Boy recipes..."] = "Change what the player can craft in the Fix-Boy of the EcCo mod. This button is here because your game has the Fix-Boy.",
            ["New recipe"] = "Make an empty recipe in the same category as the one that is open.",
            ["Duplicate recipe"] = "Copy the open recipe under a new name.",
            ["Delete recipe"] = "Take the open recipe out of the Fix-Boy. Undo brings it back.",
            ["Save recipes"] = "Write config\\pbs_craft.ini into your open mod, or into the data folder when no mod is open.",
            ["Find recipe"] = "Show only recipes whose item or name has this text.",
            ["Recipe in the list"] = "Open this recipe. First the item it makes, then the name of the recipe.",
            ["Choose item..."] = "Pick the item this recipe makes.",
            ["How many it makes"] = "How many of the item the player gets each time.",
            ["Recipe name"] = "The name inside the file. The player does not see it. Each recipe needs its own.",
            ["Fix-Boy category"] = "The page of the Fix-Boy the recipe is on.",
            ["Minutes it takes"] = "Game time that passes while the player makes it.",
            ["Unlocked by variable"] = "The recipe is hidden until this variable is not 0. Use a name of exactly 8 letters (sfall), or the number of a global variable of the game. Empty: always known.",
            ["Needs a schematic"] = "The player must first use a schematic of this item.",
            ["Can be taken apart again"] = "The player can turn the item back into its components.",
            ["Take item out of recipe"] = "Take this item out of the recipe.",
            ["Or another item..."] = "Add an item that can be used instead of this one.",
            ["Add component..."] = "Add an item that is used up.",
            ["Add tool..."] = "Add an item the player must carry. It is not used up.",
            ["Take skill out of recipe"] = "Take this skill out of the rule.",
            ["Plus another skill"] = "Add another skill to the sum of this rule.",
            ["Add skill rule"] = "Ask for a skill, or a sum of skills.",
        };
    }
}
