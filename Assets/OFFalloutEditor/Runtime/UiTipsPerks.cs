using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of the perk editor; UiTips adds them to its list.</summary>
    internal static class UiTipsPerks
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Perks..."] = "Change the perks of the game, and make new ones with a picture, rules and effects of their own. Fallout 2 only.",
            ["New perk"] = "Make a perk of your own. It can raise three stats and three skills. Needs sfall.",
            ["Copy as new perk"] = "Make a new perk that begins with the texts, picture and rules of this one. What the program does for the old one is not copied.",
            ["Delete perk"] = "Take this new perk away. Undo brings it back.",
            ["Back to the original"] = "Throw away all changes to this perk of the game. Undo brings them back.",
            ["Save perks"] = "Write the perk file of the game. If the game does not read one yet, you are asked before that is switched on.",
            ["Find perk"] = "Show only perks whose name or number has this text.",
            ["Perk in the list"] = "Open this perk: its name and its number. A dot in front means that you or a mod changed it.",
            ["Perk name"] = "The name the player reads, up to 63 letters.",
            ["Perk description"] = "The text on the card of the perk, up to 255 letters.",
            ["Choose a perk picture..."] = "Take another picture for the card, from the game or a PNG of your own.",
            ["Perk picture"] = "Take this picture for the perk.",
            ["Cancel perk picture"] = "Back to the perk. Its picture stays as it was.",
            ["Add my own picture..."] = "Turn a PNG or JPG into a perk picture of 140 x 117 and add it to the game. You are asked before anything is written.",
            ["Perk level"] = "The lowest level at which the player can pick it.",
            ["Perk ranks"] = "How many times it can be picked. 0 takes it out of the game's list. -1 is for perks that only the game gives.",
            ["Perk SPECIAL"] = "At least: the player needs this much or more. Less than: the player must stay below it.",
            ["First rule"] = "A skill or a global variable of the game that must reach a value, or stay below it.",
            ["Second rule"] = "One more skill or variable. Below you say whether one of the two is enough.",
            ["What counts"] = "Whether the player needs the first rule only, one of the two, or both.",
            ["Changes this stat"] = "A stat that goes up or down with each rank.",
            ["And this stat"] = "A second stat that changes with each rank. Only new perks can do this.",
            ["And a third one"] = "A third stat that changes with each rank. Only new perks can do this.",
            ["Changes this skill"] = "A skill that goes up or down with each rank. Only new perks can do this.",
            ["And this skill"] = "One more skill that changes with each rank.",
            ["By how much"] = "How much is added for each rank. A number below 0 takes away.",
        };
    }
}
