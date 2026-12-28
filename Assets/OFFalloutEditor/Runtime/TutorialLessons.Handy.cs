namespace OFFalloutEditor
{
    /// <summary>The lessons about working faster: on the map, and on dialogues and quests.</summary>
    public static partial class TutorialLessons
    {
        private static TutorialLesson[] Handy()
        {
            return new[]
            {
                new TutorialLesson("fast", "Work faster on the map", "Keys, recent pictures, stars, the menu of an object, and many objects at once.", "fastmap",
                    Folder(), Practice(),
                    new TutorialStep("Pick something from the map", "You need another tree like that one? Do not look for it in the list.", "select", "objects", StepRule.Up).Do(
                        "Click *Show me* to see the map. Put the mouse on a wall, a tree or a barrel, and press Q.",
                        "It is on your mouse now, turned the same way. Click free ground on the map to put another one down."),
                    new TutorialStep("Use it again", "What you placed or painted last waits in one place, with the newest in front.", "recent").Do(
                        "Click *Show me*. Below the map, *Recent* is chosen. It holds the last 24 things you placed or painted.",
                        "Click a picture to place or paint with it again."),
                    new TutorialStep("Keep your favourites", "A star keeps a picture in front of the others, also tomorrow.", "scenery").Do(
                        "Click *Show me* and hold the mouse over a picture below the map. A small star shows in its corner.",
                        "Click the star. Then click *Recent*: the picture stands in front. Click its star again to take it away."),
                    new TutorialStep("One key for each tool", "You can change the tool without leaving the map.", "map").Do(
                        "Click *Show me*. Press W for Wall, F for Floor, D for Door and B for Building. S goes back to Select.",
                        "Hold the mouse over a tool in the column at the left. Its key stands at the end of the line.",
                        "All keys are in the list at the end of *Options...*."),
                    new TutorialStep("Use the menu of an object", "A right click on an object shows what you can do with it.", "select").Do(
                        "Click *Show me*. It picks the tool *Select*.",
                        "Click an object on the map with the right mouse button, without moving the mouse. A small menu opens.",
                        "Click *Turn*, *Duplicate* or *Place another*. *Edit* shows all its values on the right.",
                        "On empty ground a right click goes back to the tool you had before."),
                    new TutorialStep("Work on many objects", "Move, turn, copy or delete a whole group at once.", "select", "moved", StepRule.Up).Do(
                        "Click *Show me*. Hold the left button on empty ground and drag a box round some objects.",
                        "Hold Shift and click an object on the map to add it, or to take it out again.",
                        "Press an arrow key to move them all a step. Ctrl+D makes copies, R turns them, Delete deletes them."),
                    new TutorialStep("Find your way", "The mini map shows the whole level, and a frame round the part you see.", "map").Do(
                        "Click *Show me*. The mini map is at the bottom right of the map.",
                        "Click a place in it to go there. Press Home to see the whole map again.")),

                new TutorialLesson("storytools", "Handy tools for stories", "Templates, tidy boxes, find and replace, and quests with named stages.", "storytools",
                    Folder(),
                    new TutorialStep("Start from a template", "You do not have to begin with an empty page.", "designer", "owntalk", StepRule.On).Do(
                        "Click *Show me*. The story editor opens.",
                        "Click *File* at the top, then *Greeting*, *Shop*, *Quest giver* or *Follower*. A ready dialogue comes up. Change its words.",
                        "If it asks about a dialogue that is not saved, *OK* throws that one away. *Cancel* keeps it."),
                    new TutorialStep("Tidy up the boxes", "After some work the boxes lie everywhere.", "designer").Do(
                        "Click *Show me*, then *View* at the top and *Arrange*. The boxes go into columns, from the first one to the right.",
                        "Click *View* again, then *Fit*, to see them all."),
                    new TutorialStep("Find and replace words", "For a name that you want to change everywhere in this dialogue.", "designer").Do(
                        "Click *Show me*. Type a word in *Find node*, over the boxes at the right. When only one box has it, that box is selected.",
                        "Click *Edit* at the top, then *Replace...*. A small window opens. Type the new words at *Replace with*.",
                        "Click *Replace all*. *Undo* takes it back."),
                    new TutorialStep("Go through the problems", "Red boxes cannot be reached. From orange ones the player never gets out.", "designer").Do(
                        "Click *Show me*, then *Problems*. Every mistake stands in a list. Click a line to go to its box.",
                        "Click *Close* when you are done."),
                    new TutorialStep("Use a dialogue again", "A copy with a new name is a good start for the next person.", "designer").Do(
                        "Click *Show me*. Save your dialogue first with *Save*.",
                        "Click *File* at the top, then *Duplicate*. The copy has a new script name, and the first one stays as it is.",
                        "In a box, *Sort replies* on the right puts the replies for clever and slow players in order."),
                    new TutorialStep("Make a quest from a box", "The box where the player takes the job can make the quest for you.", "designer").Do(
                        "Click *Show me*, then click the box where the job is offered, and in it the reply that takes the job.",
                        "On the right, click *Make quest from this node* under *Quest from this node*. If the part is closed, click its title."),
                    new TutorialStep("Name the stages of a quest", "A quest is a number that goes up. Names say what each number means.", "quests").Do(
                        "Click *Show me*. Click a quest on the left, then click *Add stage* on the right.",
                        "Click the new stage in the middle. On the right, change its number and its name.",
                        "In a quest of the game, *Find stages* in the *View* menu names the numbers that the scripts use."),
                    new TutorialStep("Plan goals and failing", "These are notes for you. The game shows only the place and the text of a quest.", "quests").Do(
                        "Click *Show me*. Click a quest on the left, then scroll the right panel to *Objectives* and click *Add objective*.",
                        "At *Failed at stage (-1 = never)* type the stage that means the player has failed."),
                    new TutorialStep("Check both together", "Dialogue and quest must use the same numbers.", "designer").Do(
                        "Click *Show me*, then *View* at the top and *Check story*. A list says what does not fit. Click *OK*.",
                        "*Export all* in the *File* menu writes the dialogue and the quests into the game together. To practise, leave it out."))
            };
        }
    }
}
