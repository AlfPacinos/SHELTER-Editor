using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of the 3D model screen; UiTips adds them to its list.</summary>
    internal static class UiTipsModels
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["From a 3D model..."] = "Make all moves of a new person from a 3D model (.glb). No Blender and no animations are needed.",
            ["From the example body"] = "Try it with a plain body that comes with the editor.",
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
            ["Brightness, %"] = "Make the model lighter or darker. Compare it with the person of the game on the right.",
            ["Contrast, %"] = "More makes light parts lighter and dark parts darker, so small shapes are easier to see.",
            ["Colour, %"] = "How strong the colours are. 0 is grey.",
            ["Shadow on the ground"] = "People of the game have a shadow in their picture.",
            ["Model moves:Like a man"] = "The moves of the men of FOnline 3D. They are very close to those of the game.",
            ["Model moves:Like a woman"] = "The moves of the women of FOnline 3D.",
            ["Model moves:Other"] = "Another set of moves, for somebody who should not move like everybody else.",
            ["Model weapon"] = "Make the whole set of moves for this weapon. Without them the game does not let the character take it out.",
            ["Model move"] = "Show this move below.",
            ["Model next weapon"] = "Show the character with the next weapon.",
            ["Model next move"] = "Show the next move with this weapon.",
        };
    }
}
