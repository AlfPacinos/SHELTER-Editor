using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Tooltips of the Idle switch; UiTips adds them to its list.</summary>
    internal static class UiTipsIdle
    {
        public static readonly Dictionary<string, string> Text = new Dictionary<string, string>
        {
            ["Show:Idle"] = "Critters move now and then while they stand. Only in the editor: the map does not change.",
            ["Show idle animation"] = "Critters move now and then while they stand. The map does not change.",
        };
    }
}
