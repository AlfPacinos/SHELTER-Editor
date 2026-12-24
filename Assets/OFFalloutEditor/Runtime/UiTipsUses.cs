using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of "Use an item on it..."; UiTips adds them to its list.</summary>
    internal static class UiTipsUses
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Use an item on it..."] = "Choose what happens when the player uses an item on this object, such as a rope on a well.",
            ["Add a use"] = "Add another item, or bare hands, that does something with this object.",
            ["Delete use"] = "Take the open one out of the list. Undo brings it back.",
            ["Put use in the game"] = "Compile the script, add it to the game and give it to this object. Asks first when it is new.",
            ["Keep old script"] = "Keep what the object did before, and add your uses to it.",
            ["Shop"] = "Choose what this NPC sells, how much money it has, and after how many days it has new goods.",
            ["Add goods"] = "One more kind of item the NPC sells.",
            ["Delete good"] = "The NPC does not sell this any more.",
            ["Add a reply to trade"] = "Add the reply \"Show me what you have.\", which opens the trade screen.",
            ["Let this kind of critter trade..."] = "Change the critter's prototype so that the game opens the trade screen. Asks first.",
            ["Delivery"] = "Make a whole quest at once: the player brings an item and is paid.",
            ["Make the quest"] = "Add the quest and the dialogue for it.",
            ["Save quests"] = "Write the quests into the game, as in the quest editor.",
            ["Its day..."] = "Choose where this critter is at which hour, the rounds it walks, and what it guards.",
            ["Put day in the game"] = "Compile the script, add it to the game and give it to this critter. Asks first when it is new.",
            ["Day row"] = "Open this part of the day.",
            ["Delete day row"] = "Take this part out of the day.",
            ["Add a part of the day"] = "From another hour on, it does something else.",
            ["Pick:daykind"] = "What it does from this hour on.",
            ["Pick:dayface"] = "Which way it looks while it stands there.",
            ["Pick day hex"] = "Click hexes on the map. A round takes every hex you click, in order.",
            ["Remove the last hex"] = "Make the round one hex shorter.",
            ["It guards a place"] = "It warns the player who comes too near, and attacks after the last warning.",
            ["Pick guard hex"] = "Click the middle of the place it guards.",
            ["Guard itself"] = "It guards wherever it is, also on its round.",
            ["Drop old day"] = "Use this when its old script also makes it walk about. It leaves out all that the old script did all the time, such as attacking on sight.",
            ["Use row"] = "Click to edit what happens here.",
            ["Use up"] = "Check this one earlier. The first one that fits is the one that happens.",
            ["Use used up"] = "The player loses the item when it works.",
            ["Use once"] = "After it worked, it does nothing more. The object remembers that in saved games.",
            ["Use picture"] = "The object shows this picture from then on.",
        };
    }
}
