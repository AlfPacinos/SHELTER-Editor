namespace OFFalloutEditor
{
    /// <summary>The lessons about dialogue.</summary>
    public static partial class TutorialLessons
    {
        private const string TalkClosed = "Click *Show me* to get to the story editor, if it is not open.";

        private static TutorialLesson[] Talks()
        {
            return new[]
            {
                new TutorialLesson("talk", "Somebody who talks", "Write a dialogue with choices and try it out right away.", "dialogue",
                    Folder(),
                    new TutorialStep("Open the story editor", "Each box is something the NPC says. The player's replies stand in the box.", "designer", "owntalk", StepRule.On).Do(
                        "Click *Show me*. On the map, click the *Story* tab and *Open story editor*. The editor opens on the *Dialogues* view.",
                        "Is a dialogue of the game open? Click *New* at the top for an empty one."),
                    new TutorialStep("Write what the NPC says", "The dialogue begins with the box called Greeting.", "designer", "words", StepRule.Change).Do(
                        TalkClosed,
                        "Click the box called Greeting. The panel on the right now shows what is in it.",
                        "On the right, click into the field under *NPC says*, delete the old words and type your own."),
                    new TutorialStep("Give the player a reply", "A reply is what the player can answer.", "designer", "replies", StepRule.Up).Do(
                        "Click *Show me* if needed, then click the box Greeting.",
                        "On the right, under *Player replies*, click *Add reply*."),
                    new TutorialStep("Write the reply", "The new reply says only three dots.", "designer").Do(
                        TalkClosed,
                        "On the right, under the list of replies, a part with the title Reply and a number is open. If not, click the reply in the list.",
                        "Click into its first field and type what the player says, for example: Who are you?"),
                    new TutorialStep("Let the dialogue go on", "A line from the reply to a box says what comes next.", "designer", "links", StepRule.Up).Do(
                        TalkClosed,
                        "In the middle, double click an empty place. A new box appears.",
                        "Find your reply in the box Greeting. At its right end is a small orange square.",
                        "Hold the left button on that square, drag to the new box and let go. A line joins them."),
                    new TutorialStep("Lead back to the first question", "The player can go back and ask something else.", "designer", "gobacks", StepRule.Up).Do(
                        TalkClosed,
                        "Click the new box. On the right, type an answer under *NPC says*.",
                        "Under *Player replies* click *Add go back reply*."),
                    new TutorialStep("Show a reply only sometimes", "A condition hides a reply until it is true.", "designer", "conditions", StepRule.Up).Do(
                        "Click *Show me* if needed, then click a reply in one of the boxes.",
                        "On the right, scroll down to *Shown only when*.",
                        "Click *Add condition* below it."),
                    new TutorialStep("Choose the condition", "A new condition asks for Speech of at least 50.", "designer").Do(
                        TalkClosed,
                        "Click the button *Skill* in the new row. A list opens: *Item carried*, *Karma*, *Quest stage* and many more. Choose one, or leave it.",
                        "Below it, choose which skill or item. The button *at least* and the number beside it say how much."),
                    new TutorialStep("Let a reply do something", "A result happens when the player picks the reply.", "designer", "results", StepRule.Up).Do(
                        "Click *Show me* if needed, then click a reply in one of the boxes.",
                        "On the right, scroll down to *When chosen*.",
                        "Click *Add result* below it."),
                    new TutorialStep("Choose the result", "A new result gives 100 experience.", "designer").Do(
                        TalkClosed,
                        "Click the button *Give XP* in the new row. Choose *Give item*, *Open barter*, *Start combat* or another one, or leave it.",
                        "Fill in what it asks for. For an item, type a part of its name at *Find* and click it in the list."),
                    new TutorialStep("Try the dialogue", "You can play the dialogue here, without the game.", "designer", "simulated", StepRule.On).Do(
                        TalkClosed,
                        "Click *Test / Simulate* at the top. The dialogue starts on the right."),
                    new TutorialStep("Find a hidden reply", "The test also says which replies are hidden, and why.", "").Do(
                        "On the right, click the replies as the player would.",
                        "Tick *Show hidden replies and why*. Hidden replies are listed with the reason.",
                        "Tick *Test character (changes apply on Restart)*. Drag a skill to another number and click *Restart*.",
                        "When you have seen enough, click *Stop test* at the top."),
                    new TutorialStep("Keep your dialogue", "The file is for you, to change the dialogue later. The game does not read it: a later lesson puts it in the game.", "designer", "talksaved", StepRule.On).Do(
                        TalkClosed,
                        "Click *Save* at the top. A window opens.",
                        "At *File name* type a name and click *Save* at the bottom right.")),

                new TutorialLesson("talkmore", "Moods and memory", "Skill rolls, angry people, a second greeting, and faces.", "dialogue",
                    Folder(),
                    new TutorialStep("Open your dialogue", "Go on with the dialogue of the last lesson.", "designer", "owntalk", StepRule.On).Do(
                        "Click *Show me*. If your dialogue is on screen, this step is done.",
                        "If not, click *Open...* at the top, click your file and click *Open*. Or click *New* for an empty dialogue."),
                    new TutorialStep("Let luck decide", "With a roll, a reply works for one player and fails for another.", "designer", "rolls", StepRule.Up).Do(
                        "Click *Show me* if needed, then click a reply. On the right, click the button under *Goes to* and choose a box.",
                        "Scroll down to *Roll*. Click *No roll* and choose *Skill roll*.",
                        "Click the button below it and choose a skill, for example Speech.",
                        "Click the button under *If the roll fails, go to* and choose another box, or *[Go back]*."),
                    new TutorialStep("Start the test", "See both ends of the roll.", "designer", "simulated", StepRule.On).Do(
                        TalkClosed,
                        "Click *Test / Simulate* at the top."),
                    new TutorialStep("Pass and fail", "You decide how the roll ends.", "").Do(
                        "At the top of the test, on the right, click *Roll dice* and choose *Rolls always pass*.",
                        "Click the reply with the roll and see where it goes. Then click *Restart*.",
                        "Now choose *Rolls always fail* there and click the same reply again.",
                        "Click *Stop test* at the top."),
                    new TutorialStep("Make the NPC pleased or angry", "The mood also gives the reply a colour in the boxes.", "designer", "moods", StepRule.Change).Do(
                        "Click *Show me* if needed, then click a reply.",
                        "On the right, under *NPC mood after this reply*, click *Happier* or *Angrier*."),
                    new TutorialStep("Remember that they met", "The NPC writes down a number, called a local variable: 0 means never met, 1 means met.", "designer", "memories", StepRule.Up).Do(
                        "Click *Show me* if needed, then click the box Greeting, not one of its replies.",
                        "On the right, under *When the NPC says it*, click *Add result*.",
                        "Click *Give XP* in the new row and choose *Set local*. Leave *Local variable* at 0 and *Value* at 1, or change them as you like."),
                    new TutorialStep("Greet a friend in another way", "The second greeting is a box of its own.", "designer", "starts", StepRule.Up).Do(
                        TalkClosed,
                        "Double click an empty place for a new box, and click that box.",
                        "On the right, type the second greeting under *NPC says*, and click *Add reply*, so that the player can answer.",
                        "Scroll up a little and click *Open the dialogue here (add start rule)*."),
                    new TutorialStep("When they have not met yet", "Rules say which box opens the dialogue. The first one is for the first meeting.", "designer").Do(
                        "Click *Show me* if needed, then click an empty place between the boxes. The panel on the right shows the whole dialogue.",
                        "Find *When the NPC talks*. In the frame of rule 1 click *Add condition*.",
                        "Click *Skill* in the new row and choose *Local variable*.",
                        "Leave the first number at 0. Click *at least* and choose *is*. Set the number beside it to 0."),
                    new TutorialStep("When they have met", "The second rule asks for the 1 that the NPC wrote down.", "designer", "startrules", StepRule.Up).Do(
                        "Stay in the same panel. If it is gone, click *Show me* and an empty place.",
                        "In the frame of the last rule click *Add condition*, then *Skill*, and choose *Local variable*.",
                        "Leave the first number at 0, and change *at least* to *is*.",
                        "Set the number beside it to 1."),
                    new TutorialStep("An NPC who has had enough", "After such a reply the NPC never talks to the player again.", "designer", "quiet", StepRule.Up).Do(
                        "Click *Show me* if needed, click a box, and click *Add reply* for a rude answer. Type it.",
                        "Below it, tick *The NPC never talks to the player again*."),
                    new TutorialStep("What the NPC says from then on", "It floats over the head of the NPC on every new try.", "designer").Do(
                        "Click *Show me* if needed. The rude reply must still be open on the right.",
                        "Type the words in the field under *Line it floats then, and on every new try*."),
                    new TutorialStep("Give the NPC a face", "Some people in the game have a big talking head. Most have none, so you can leave this out.", "designer").Do(
                        "Click *Show me* if needed, then click an empty place between the boxes.",
                        "On the right, click *Choose head...* and click one of the pictures.",
                        "*No head* takes it away again."),
                    new TutorialStep("Read the warnings", "The editor finds replies that do not fit the window of the game, dead ends and more.", "designer").Do(
                        "Click *Show me* if needed, then click an empty place between the boxes.",
                        "Scroll down to the end of the panel on the right. The problems stand under *Export*.",
                        "Click the box that is named there and change it.")),

                new TutorialLesson("talkgame", "Put a dialogue in the game", "Give your dialogue to a person, or change one the game has.", "export",
                    Folder(), Practice(),
                    new TutorialStep("Pick who says it", "This person gets your dialogue in place of the script it has.", "select", "npc", StepRule.On).Do(
                        "Click *Show me*. It picks the tool *Select*.",
                        "Click a person on the map."),
                    new TutorialStep("Choose the script compiler", "The game only runs compiled scripts. The compiler, sslc.exe, is in the modders pack of sfall. You do this only once.", "designer", "compiler", StepRule.On).Do(
                        "Download the modders pack from the page of sfall and unpack it, if you do not have it yet.",
                        "Click *Show me*, then click an empty place between the boxes.",
                        "On the right, scroll down to *Export* and click *Find sslc.exe...*.",
                        "Go to the folder where you unpacked it and click sslc.exe."),
                    new TutorialStep("Name the script", "The game finds your dialogue by this name.", "designer", "scriptname", StepRule.Change).Do(
                        "Click *Show me*. If your own dialogue is not on screen, click *Open...* at the top and choose it.",
                        "Click an empty place between the boxes.",
                        "On the right, at *Script name (8 letters)*, type a name that the game does not have yet."),
                    new TutorialStep("Add it to the game", "The editor adds a line to the game's list of scripts and writes the files.", "designer", "inlist", StepRule.On).Do(
                        "Close the game if it is running. Click *Show me* if needed, then an empty place between the boxes.",
                        "On the right, under *In the game*, click *Add to the game...*.",
                        "If a list with Fix these first comes up, repair that. Most often a box has no reply yet.",
                        "Read what will be written and click *OK*. The person on the map gets the script in the same click."),
                    new TutorialStep("Save the map", "The map remembers that this person has your script.", "save", "saved", StepRule.On).Do(
                        "Click *Show me*. If the map has no file yet, a window opens.",
                        "Type a name at *File name* and click *Save* at the bottom right."),
                    new TutorialStep("Later changes", "You add a dialogue only once. After that, one button is enough.", "designer").Do(
                        "Click *Show me*, then *Save* at the top. Your file now remembers its place in the game.",
                        "When you change the dialogue again, click *Export to game* at the top and *OK*."),
                    new TutorialStep("Open a dialogue of the game", "You can also change what the people of the game say.", "designer", "gametalk", StepRule.On).Do(
                        "Click *Show me*, then *From game...* at the top. A list opens.",
                        "Type a part of a name at *Find dialogue*, or scroll through it.",
                        "Click a line. The dialogue opens as boxes.",
                        "For a person on the map: select them, and click *Open its dialogue* in the *Objects* tab."),
                    new TutorialStep("Change one box of it", "Only what you change will differ from the game.", "designer", "words", StepRule.Change).Do(
                        "Click *Show me* if needed, then click a box.",
                        "On the right, change the words under *NPC says*."),
                    new TutorialStep("Put only that box in the game", "The rest of the script stays as the game has it. If you only practise, just read this.", "designer").Do(
                        "Click *Show me* if needed, then click an empty place between the boxes.",
                        "On the right, see that *Change only the nodes I edited* is ticked.",
                        "Click *Export to game* at the top and *OK*.",
                        "To undo it later, click *Take my changes out...* in the same panel.")),
            };
        }
    }
}
