namespace OFFalloutEditor
{
    /// <summary>The lesson about perks.</summary>
    public static partial class TutorialLessons
    {
        private static TutorialLesson[] Perks()
        {
            return new[]
            {
                new TutorialLesson("perks", "Change and make perks", "Change a perk of the game, then make one of your own.", "perks", Folder(),
                    new TutorialStep("Open the perks", "Here are all perks of the game, with their pictures and rules. Fallout 2 only: with Fallout 1, click Skip.", "perks", "perks", StepRule.On).Do(
                        "Click *Show me*. You also find this screen in the *Create* menu at the top: *Perks...*.",
                        "Click a perk in the list on the left. Type a part of a name at *Find perk* to look for one.",
                        "The card shows it as the player sees it, and says what it needs."),
                    new TutorialStep("Change a perk of the game", "Make it easier or harder to get, or give it another text. What it does is part of the game's program.", "").Do(
                        "Type another number at *Perk level*. This is the lowest level at which it can be picked.",
                        "Beside *Perception*, click the button and choose *at least* or *less than*. Then type the number beside it.",
                        "A dot now stands before its name in the list. Click *Back to the original* to throw your changes away."),
                    new TutorialStep("Make a new perk", "A perk of your own can raise stats and skills. New perks need sfall; Fallout 2 CE does not know them.", "", "newperks", StepRule.Up).Do(
                        "Click *New perk* at the top. It opens, and stands at the top of the list.",
                        "Or open a perk that is like it and click *Copy as new perk*."),
                    new TutorialStep("Name and picture", "This is what the player sees when a new level is gained.", "").Do(
                        "Type a name at *Perk name*, and what it does in the box below *Perk description*.",
                        "Click *Choose a perk picture...*, then click one of the pictures.",
                        "For a picture of your own, click *Add my own picture...* there and choose a PNG or JPG."),
                    new TutorialStep("Say who can pick it", "Rules make a perk special: a level, SPECIAL, skills, or something that happened in the story.", "").Do(
                        "Type the *Perk level*, and at *Perk ranks* how many times it can be picked.",
                        "Click the button beside *First rule* and choose a skill. Type how high it must be.",
                        "For a rule from your story, choose *Global variable* at the end of that list and type its number.",
                        "With a *Second rule*, *What counts* says whether one of the two is enough."),
                    new TutorialStep("Say what it does", "Each rank adds these numbers once more.", "").Do(
                        "Scroll down to What it does. Click the button beside *Changes this stat*, choose one, and type a number at *By how much*.",
                        "Do the same at *Changes this skill*.",
                        "For more than that, look for the perk in a dialogue: a condition can ask whether the player has it."),
                    new TutorialStep("Save it", "The perks go into the perk file of the game, Perks.ini. The old file is kept as .bak.", "").Do(
                        "Click *Save perks* if you want to keep it. The first time, the editor asks before it switches the file on in ddraw.ini.",
                        "Only looking? Click *Delete perk*, then *< Back*.")),
            };
        }
    }
}
