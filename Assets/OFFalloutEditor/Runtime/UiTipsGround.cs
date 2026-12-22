using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of Fill the ground; UiTips adds them to its list.</summary>
    internal static class UiTipsGround
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Fill the ground..."] = "Lay a whole floor at once: desert, grass, vault floor, the ground of a game map or your own. (Work in progress: check the result.)",
            ["Ground template"] = "What the ground is made of. Yours have a star before their name.",
            ["Pick:groundtemplate"] = "What the ground is made of. Yours have a star before their name.",
            ["Ground seed"] = "The same number gives the same ground. Another number puts the patches in other places.",
            ["New seed"] = "Another ground of the same kind. Right after a fill, the map changes at once.",
            ["Rough patches, %"] = "How much of the desert is stony ground.",
            ["Only where there is no floor"] = "On: floor you have already stays, and the rest is filled. Off: all floor is replaced. It asks first.",
            ["Fill"] = "Fill the active elevation. Undo takes it back.",
            ["Find map"] = "Type part of a map's file name.",
            ["Elevation to copy"] = "Which elevation of that map to copy the floor from.",
            ["Template name"] = "The name you will see in the template list.",
            ["Save this ground as a template"] = "Keep the floor of this elevation, to use in any map. Roofs and objects are not kept.",
            ["Rename template"] = "Give this template the name in the box.",
            ["Delete template"] = "Delete this template. Maps filled with it stay as they are.",
            ["Pick:floorpattern"] = "Lay one tile, a floor of the game that repeats, or a pattern of your own from Tilesets."
        };
    }
}
