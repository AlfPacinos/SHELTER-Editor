namespace OFFalloutEditor
{
    /// <summary>The lesson about making a talking head.</summary>
    public static partial class TutorialLessons
    {
        private static TutorialLesson[] Faces()
        {
            return new[]
            {
                new TutorialLesson("talkinghead", "Make a talking head", "A face of your own for the dialogue window, with moods, moving lips and a voice.", "newheads", Folder(),
                    new TutorialStep("Open a face", "You begin with a person that comes with the editor, so you need no file. Fallout 2 only: with Fallout 1, click Skip.", "heads", "headopen", StepRule.On).Do(
                        "Click *Show me*. You also find this screen in the *Create* menu at the top: *Talking heads...*.",
                        "Click *From the example person*. It takes a few seconds.",
                        "For a model of your own, click *From a 3D model...* and choose a .glb, .fbx or .obj file. *From a ready person...* has nine people to practise with."),
                    new TutorialStep("See it as the game shows it", "At the top right is the picture of the dialogue window, beside a head of the game.", "").Do(
                        "Click *Speaking*. The nine mouths are those the game uses.",
                        "Click *Good*, then *Bad*. The face changes as it does in the game.",
                        "Click *Waiting*: it blinks and looks aside. *Next* shows another head of the game, while *Compare* is ticked."),
                    new TutorialStep("Look at the dots", "They say where the eyes, the nose and the mouth are. A dot in a wrong place gives a crooked face.", "").Do(
                        "The example has its dots in the right places. With a model of yours, look at the picture at the lower right.",
                        "Drag a dot that is wrong. *Both sides together* moves its twin on the other side too.",
                        "Move the slider *Look from the side* to see the face from there.",
                        "Are all dots wrong? Click *Show it where the face is*, then click both eyes and the chin."),
                    new TutorialStep("Set how it looks", "It should be as large and as dark as the heads of the game.", "").Do(
                        "Drag the slider at *Head size*, then the one at *Brightness, %*. The picture changes a moment later.",
                                                "Click *Look like the heads of the game* to go back to what fits best."),
                    new TutorialStep("Give it a personality", "A leader looks at the player in another way than a frightened farmer.", "").Do(
                        "Scroll down to *Personality*. Click *Commanding*, then *Nervous*. The face, the moods and the waiting change.",
                        "Click *Change this personality...*. Choose *Usual*, *When good* or *When bad* and drag the sliders. The head shows it at once.",
                        "At *While it waits* you choose two things it does now and then.",
                        "To keep yours for other heads, type a name at *Name of my own* and click *Save as my own*.",
                        "*Moods, %* and *Mouth, %* say how strongly the face moves."),
                    new TutorialStep("Give it a voice", "Without a voice the head only looks at the player, as many heads of mods do. No recording at hand? Then just read this.", "").Do(
                        "Click *Add a recording (.wav)...* and choose one spoken line. Any phone or sound program can make one.",
                        "Click *Choose its line...*, then a dialogue, then the line that is said. The words come along.",
                        "Click *Play*. The lips follow the words."),
                    new TutorialStep("Keep it", "Then you can go on with it any time.", "").Do(
                        "Type a name at *Head name*, and up to 5 letters at *Head file name*.",
                        "Click *Save talking head*. From now on it stands on the left.",
                        "Click *Add to the game...* if you want to use it. This writes to your game folder. Only looking? Click *< Back*."),
                    new TutorialStep("Give it to somebody", "Any dialogue can use the head, once it is in the game.", "").Do(
                        "In the story editor, click the tab *NPC*, then *Choose head...*, and click your head. It is the last one.",
                        "Click the tab *In the game*, then *Add to the game...*, or *Export to game* when the game knows the dialogue already.",
                        "For a person the game has, select it on the map. *Choose head...* is under Talking head in the Objects tab.")),
            };
        }
    }
}
