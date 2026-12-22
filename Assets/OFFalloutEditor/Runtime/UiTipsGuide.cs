using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of the guided first map.</summary>
    public static class UiTipsGuide
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Guided first map"] = "Make a small map step by step: ground, a house, a person, and a walk through it in the game.",
            ["Show me"] = "Open the tool or window for this step. You do the step yourself.",
            ["Skip step"] = "Go to the next step without doing this one.",
            ["Stop guide"] = "Close the guide. Your map stays. Start it again from the start screen."
        };
    }
}
