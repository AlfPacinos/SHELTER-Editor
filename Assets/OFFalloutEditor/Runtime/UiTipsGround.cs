using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of Fill the ground; UiTips adds them to its list.</summary>
    internal static class UiTipsGround
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Fill the ground..."] = "Lay a whole floor at once: desert, grass, vault floor, the ground of a game map or your own.",
            ["Ground template"] = "What the ground is made of. Yours have a star before their name.",
            ["Pick:groundtemplate"] = "What the ground is made of. Yours have a star before their name.",
            ["Ground seed"] = "The same number gives the same ground. Another number puts the patches in other places.",
            ["New seed"] = "Another ground of the same kind. Right after a fill, the map changes at once.",
            ["Tool:Spray scenery"] = "Scatter plants, stones, trash or a mix of your own over the ground, by chance. One stroke is one Undo step.",
            ["Brush size (hexes)"] = "How far the brush reaches from the mouse.",
            ["Amount, %"] = "How many of the hexes under the brush get something. The deserts of the game have about 2 to 10.",
            ["Not under roofs"] = "Leave out squares with a roof, so nothing grows inside the houses.",
            ["Take away"] = "Remove the scenery of this mix under the brush instead. Everything else stays.",
            ["Pick:spraymix"] = "What the brush scatters. For a mix of your own, click scenery in the strip under the map.",
            ["Spray:In"] = "This picture is part of the mix.",
            ["Spray:Out"] = "Click to take this picture out of your mix.",
            ["Rough patches, %"] = "How much of the desert is stony ground.",
            ["Only where there is no floor"] = "On: floor you have already stays, and the rest is filled. Off: all floor is replaced. It asks first.",
            ["Fill"] = "Fill the active elevation. Undo takes it back.",
            ["Find map"] = "Type part of a map's file name.",
            ["Elevation to copy"] = "Which elevation of that map to copy the floor from.",
            ["Save this ground as a template"] = "Keep the floor of this elevation, to use in any map. Roofs and objects are not kept.",
            ["Rename template"] = "Give this template the name in the box.",
            ["Pick:floorpattern"] = "Lay one tile, a floor of the game that repeats, or a pattern of your own from Tilesets."
        };
    }
}
