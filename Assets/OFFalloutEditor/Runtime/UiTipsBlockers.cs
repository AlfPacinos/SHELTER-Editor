using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of the invisible blockers; UiTips adds them to its list.</summary>
    internal static class UiTipsBlockers
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Wall blockers"] = "Add invisible blockers under wide walls, wide scenery (tables, beds, cars) and containers when you place them, so nobody walks through. Moving or deleting the object takes them along.",
            ["Tool:Wall blocker"] = "Add or remove invisible blockers by hand. Nobody can walk on them; light, sight and shots pass.",
            ["Pick:blockermode"] = "Add: click or drag to block hexes; a drag blocks every hex on its way. Remove: click or drag to free them.",
            ["Block all scenery here"] = "Add the missing blockers under all wide scenery and containers on this elevation. It asks first, and leaves open what would cut off a part of the map.",
            ["Object tile"] = "The hex the object stands on. Type a number and press Enter to move it. Its blockers go along.",
        };
    }
}
