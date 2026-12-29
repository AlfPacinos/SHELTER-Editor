using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of the 3D model screen; UiTips adds them to its list.</summary>
    internal static class UiTipsModels
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["From a 3D model..."] = "Make all moves of a new person from a 3D model (.glb, .fbx or .obj). No Blender and no animations are needed.",
            ["From a ready person..."] = "Choose one of nine realistic people that come with the editor. They have a skeleton already.",
            ["From the example body"] = "Try it with a plain body that comes with the editor.",
            ["Save these models as files..."] = "Write the nine people as .glb files into a folder, to practise opening a model or to change one in Blender.",
            ["Change the 3D model..."] = "Open the 3D model of this character again, to change its joints, look or weapons and make the moves anew.",
            ["Leave model"] = "Back to the character. What you set here stays.",
            ["Make the moves"] = "Draw every move from all six sides. This takes a moment. Your own PNG moves stay.",
            ["Other model..."] = "Take another 3D model for this character. The look and the weapons stay as they are.",
            ["Stop model"] = "Stop making the moves. The character stays as it was.",
            ["Turn model"] = "Turn the model by a quarter, until it looks at you in the left picture.",
            ["It does stand"] = "The editor is wrong: the model stands on its feet. Then you can make the moves.",
            ["Model lies"] = "Tick this only if the model lies on its back or its belly. A model that stands already would lie down with it.",
            ["Model over"] = "Tick this only if the model is upside down.",
            ["Move left and right together"] = "Dragging the left elbow also moves the right one. Turn it off for a body with two different sides.",
            ["Find the joints again"] = "Forget what you dragged. The editor looks for the joints again.",
            ["Attach the body anew"] = "Do not use the skeleton of the model. Try this if its arms or legs bend in a wrong way.",
            ["Height, pixels"] = "How tall it stands in the game. People of the game are about 61 pixels tall.",
            ["Brightness, %"] = "Lighter or darker. Compare it with what the game has.",
            ["Contrast, %"] = "More makes light parts lighter and dark parts darker, so small shapes are easier to see.",
            ["Colour, %"] = "How strong the colours are. 0 is grey.",
            ["Shadow on the ground"] = "People of the game have a shadow in their picture.",
            ["Model moves:Like a man"] = "The moves of the men of FOnline 3D. They are very close to those of the game.",
            ["Model moves:Like a woman"] = "The moves of the women of FOnline 3D.",
            ["Model moves:Other"] = "Another set of moves, for somebody who should not move like everybody else.",
            ["Model weapon"] = "Make the whole set of moves for this weapon. Without them the game does not let the character take it out.",
            ["Model move"] = "Show this move below.",
            ["As the model is"] = "Take away every change of its build.",
            ["Strong"] = "Broad shoulders, thick arms and a small waist, like the fighters of the game.",
            ["Heavy"] = "A large belly and a broad body.",
            ["Thin"] = "Thin arms, thin legs and narrow shoulders.",
            ["Change each part..."] = "Sliders for the head, shoulders, chest, waist, belly, arms and legs. 100 is as the model is.",
            ["Head"] = "The size of the head. Small people are easier to tell apart with a larger one.",
            ["Shoulders"] = "How broad the shoulders are. The arms move along.",
            ["Chest"] = "How thick the chest is.",
            ["Waist"] = "How thick the waist is.",
            ["Belly"] = "How far the belly comes forward.",
            ["Arms"] = "How thick the arms are.",
            ["Legs"] = "How thick the legs are.",
            ["Whole width"] = "The whole body, broader or narrower. The height stays.",
            ["Match the game's colours"] = "Set brightness, contrast and colour so that the model looks as if it came with the game. You can change them after that.",
            ["Lighter, darker"] = "The same person a little lighter or darker, without changing what fits the game.",
            ["All six sides"] = "Show the move from all six sides at once, beside a person of the game.",
            ["Back to the front"] = "Turn the body so that it looks at you again.",
            ["Model next weapon"] = "Show the character with the next weapon.",
            ["Model next move"] = "Show the next move with this weapon.",
        };
    }
}
