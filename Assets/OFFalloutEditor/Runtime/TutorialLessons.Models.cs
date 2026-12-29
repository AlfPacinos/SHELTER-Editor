namespace OFFalloutEditor
{
    /// <summary>The lesson about making a person from a 3D model.</summary>
    public static partial class TutorialLessons
    {
        private static TutorialLesson[] Models()
        {
            return new[]
            {
                new TutorialLesson("sheets", "A person from pictures", "One picture is enough to begin. The editor finds the figures in it and makes the missing moves.", "characters", Folder(),
                    new TutorialStep("Choose a picture", "You need a PNG with a person on it: a sprite sheet, or one single picture. Fallout 2 only: with Fallout 1, click Skip.", "characters").Do(
                        "Click *Show me*. You also find this screen in the *Create* menu at the top: *Characters...*.",
                        "On the left click *From sprite sheets...*, go to your PNG and open it.",
                        "It should show the person standing. No picture at hand? Then just read this lesson."),
                    new TutorialStep("Look at the boxes", "Each box is one frame. The editor finds the rows, the frames, the background and the size by itself.", "").Do(
                        "Look at the picture at the top right. Every figure should sit in a box of its own.",
                        "Does the picture hold several moves? Click *Mark a part*, then drag a box over the ones where the person stands.",
                        "Still wrong? Type the number of pictures in a row at *Frames* and click *Fit cells to the picture*.",
                        "*Find rows and frames* lets the editor look again."),
                    new TutorialStep("Feet, size and background", "The red cross is the middle of the hex. When it is off, the person floats or slides.", "").Do(
                        "Below the sheet you see one frame, large. Drag the red cross to the ground between the feet.",
                        "Change *Scale, percent* until the person is as tall as the others. People of the game are about 65 pixels high.",
                        "Is there still colour round the figure? Click *Pick it in the picture*, then click the background."),
                    new TutorialStep("Add a walk", "Every move can have a sheet of its own. Moves without one are made from the standing pose.", "").Do(
                        "In the list of moves, click *PNG...* beside Walk and choose its sheet. Without one, leave it as it is.",
                        "Tick *Walk on hexes* below. Drag *Step length* until the feet stop sliding.",
                        "Better a real walk? Under Moves, click *Choose...* and a person of the game, then tick *borrow* beside Walk."),
                    new TutorialStep("Say who it is", "Name, strength and voice, then it can live in your game.", "").Do(
                        "Type a name at *Character name*. Under Fights and behaves like, click *Choose...* and take a person of the game.",
                        "Under *Sounds*, choose whose voice it has. Its picture for aimed shots is drawn by itself.",
                        "Click *Save character*. From now on it stands under *Your characters* on the left, so you can change it any time.",
                        "Click *Add to the game...* if you want to keep it. This writes to your game folder. Only looking? Click *< Back*.")),
                new TutorialLesson("models3d", "A person from a 3D model", "Give the editor a 3D model, and it makes all moves of a critter.", "characters", Folder(),
                    new TutorialStep("Open a model", "You start with the example body, so you need no file of your own. Fallout 2 only: with Fallout 1, click Skip.", "characters", "modelopen", StepRule.On).Do(
                        "Click *Show me*. You also find this screen in the *Create* menu at the top: *Characters...*.",
                        "On the left click *From the example body*.",
                        "For a model of your own, click *From a 3D model...* and choose a .glb, .fbx or .obj file. It must be a person."),
                    new TutorialStep("More models to practise with", "Nine people come with the editor, so you can try everything without a model of your own.", "").Do(
                        "Click *From a ready person...* on the left and click a face. It takes the place of the example.",
                        "Do you want the files, for example to change them in Blender? Click *Save these models as files...* below the faces and choose a folder."),
                    new TutorialStep("Look at the joints", "The moves bend the body at the dots. A dot in a wrong place gives a crooked arm or leg.", "").Do(
                        "Look at the picture *From the front*. The model has to look at you. If it does not, click *Turn it*.",
                        "Does a model of yours lie, or stand on its head? Tick or untick *It lies down* and *It stands on its head*.",
                        "The example has a skeleton, so its dots are right. Models without one may need your help.",
                        "Hold a dot with the left button and drag it. The dot on the other side moves too.",
                        "Drag dots in *From the side* as well. Then click *Undo* at the top, or *Find the joints again*, to take your change back."),
                    new TutorialStep("Try some moves", "On the right you see the model as the game shows it, below a person of the game.", "").Do(
                        "Click *Walk*, then *Punch*.",
                        "Click *< Turn* to see it from another side, or tick *All six sides*.",
                        "Click *Weapon* to choose the next one, then click *Next move* to go through its moves."),
                    new TutorialStep("Set how it looks", "It should be as tall and as bright as the people of the game.", "").Do(
                        "Under Its build, click *Strong*, *Heavy* or *Thin*. *Change each part...* has a slider for each part, and *As the model is* goes back.",
                        "Click *Match the game's colours*. The editor sets light and colours as in the game.",
                        "Drag the slider at *Height, pixels*, then the one at *Brightness, %*. The small figure on the right changes with them.",
                        "*Contrast, %* and *Colour, %* work the same way. *Lighter, darker* changes the person, and *Shadow on the ground* its shadow.",
                        "Under How it moves, click *Like a man* or *Like a woman*.",
                        "Under Weapons it can use, take the tick away from weapons it will never hold. That makes the files smaller."),
                    new TutorialStep("Make all moves", "Now the editor draws every move from six sides.", "", "models", StepRule.Up).Do(
                        "Click *Make the moves* at the top. It takes some seconds. *Stop* breaks it off and changes nothing.",
                        "Then you are back on the character. Click a move in the list to see it."),
                    new TutorialStep("Say who it is", "Name, voice and strength, then it can live in your game.", "").Do(
                        "Type a name at *Character name*. Click *Man* or *Woman*.",
                        "Under Fights and behaves like, click *Choose...* and take a person of the game with the right strength.",
                        "Click *Save character*. To change the body later, click *Change the 3D model...*.",
                        "Click *Add to the game...* if you want to keep it. This writes to your game folder. Only looking? Click *< Back*.")),
            };
        }
    }
}
