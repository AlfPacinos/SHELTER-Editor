using System;
using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>The panes in the windows of vaults and bases. In the game each frame piece has its own pane on the same hex.</summary>
    public static class BuildingGlass
    {
        /// <summary>The panes are see-through, let light pass and do not block by themselves, as in the game's maps.</summary>
        private const int PaneFlags = 0x20020010;
        public static readonly string[] Panes = BuildingKit.Names("vwin01-07");

        /// <summary>Which pane stands in which frame piece.</summary>
        private static readonly Dictionary<string, string> PaneOf = new Dictionary<string, string>();

        static BuildingGlass()
        {
            var frames = new[]
            {
                "vaw1001 mmb1010 dv1010 enclw001", "vaw1002 mmb1011 dv1011 enclw002", "vaw1003 mmb1012 dv1012 enclw003", "vaw1004 mmb1013 dv1013 enclw004",
                "vwindw2 vltwd002 enclw005", "vwindw3 vwindw4 vwindw7 vltwd003-005 enclw006-008", "vwindw5 vltwd006 enclw009",
            };
            for (int i = 0; i < frames.Length; i++) foreach (string f in BuildingKit.Names(frames[i])) PaneOf[f] = Panes[i];
        }

        public static bool IsPane(ProtoDatabase db, int pid)
        {
            return PidUtil.TypeOf(pid) == (int)ObjectType.Scenery && db.TryGet(pid, out ProtoInfo p) && (p.Name ?? "").IndexOf("bullet proof glass", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>The pieces of a window hex with the pane that belongs to them.</summary>
        internal static List<TemplatePiece> With(BuildingKit kit, List<TemplatePiece> pieces)
        {
            foreach (KeyValuePair<string, string> f in PaneOf)
            {
                if (!kit.Protos.TryGetValue(f.Key, out ProtoInfo frame) || !kit.Protos.TryGetValue(f.Value, out ProtoInfo pane) || !pieces.Exists(p => p.Pid == frame.Pid)) continue;
                return new List<TemplatePiece>(pieces) { new TemplatePiece { Pid = pane.Pid, Flags = PaneFlags } };
            }
            return pieces;
        }
    }
}
