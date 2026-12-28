namespace OFFalloutEditor
{
    /// <summary>The lesson about making a person from a 3D model.</summary>
    public static partial class TutorialLessons
    {
        private static TutorialLesson[] Models()
        {
            return new[]
            {
                new TutorialLesson("models3d", "A person from a 3D model", "Give the editor a 3D model, and it makes all moves of a critter.", "characters", Folder(),
                    new TutorialStep("Open a model", "You start with the example body, so you need no file of your own.", "characters", "modelopen", StepRule.On).Do(
                        "Click *Show me*. You also find this screen in the *Objects* tab under *New character...*.",
                        "On the left click *From the example body*.",
                        "For a model of your own, click *From a 3D model...* and choose a .glb file. It must be a person."),
                    new TutorialStep("Look at the joints", "The moves bend the body at the dots. A dot in a wrong place gives a crooked arm or leg.", "").Do(
                        "Look at the picture *From the front*. The model has to look at you. If it does not, click *Turn it*.",
                        "The example has a skeleton, so its dots are right. Models without one may need your help.",
                        "Hold a dot with the left button and drag it. The dot on the other side moves too.",
                        "Drag dots in *From the side* as well. Then click *Undo* at the top to take your change back."),
                    new TutorialStep("Try some moves", "On the right you see the model as the game shows it, below a person of the game.", "").Do(
                        "Click *Walk*, then *Punch*.",
                        "Click *< Turn* to see it from another side.",
                        "Click *Weapon* to choose the next one, then click *Next move* to go through its moves."),
                    new TutorialStep("Set how it looks", "It should be as tall and as bright as the people of the game.", "").Do(
                        "Drag the slider at *Height, pixels*, then the one at *Brightness, %*. The small figure on the right changes with them.",
                        "Under How it moves, click *Like a man* or *Like a woman*.",
                        "Under Weapons it can use, take the tick away from weapons it will never hold. That makes the files smaller."),
                    new TutorialStep("Make all moves", "Now the editor draws every move from six sides.", "", "models", StepRule.Up).Do(
                        "Click *Make the moves* at the top. It takes some seconds.",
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
