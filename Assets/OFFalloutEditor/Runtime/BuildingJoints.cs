using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The pieces where walls meet. The player looks at the side that faces the lower left of the screen, so each piece comes in two
    /// kinds: with a room on that side, and with open ground there. Sorted by hand and checked against the neighbours of each
    /// piece in the original maps.
    /// </summary>
    public sealed class BuildingJoints
    {
        /// <summary>Which neighbours are walls: right, left, down and up on the hex rows.</summary>
        public const int East = 1, West = 2, South = 4, North = 8;
        private static readonly int[] Order = { East | South, West | South, East | North, West | North, East | West | South, East | West | North, East | South | North, West | South | North, 15 };

        /// <summary>The neighbours of the four corners, in the order of <see cref="BuildingKit.Corners"/>.</summary>
        public static readonly int[] Corners = { East | South, West | South, East | North, West | North };

        /// <summary>Art by neighbours. Two names joined by "+" stand on one hex, as the game does it.</summary>
        private readonly Dictionary<int, string> room = new Dictionary<int, string>(), open = new Dictionary<int, string>();

        /// <summary>Nine names each: the corners right down, left down, right up, left up; then the walls that end on another one: from below, from above, from the right, from the left; then the crossing. "-" is no such piece.</summary>
        private BuildingJoints(string inRoom, string inOpen) { Fill(room, inRoom); Fill(open, inOpen); }

        private static void Fill(Dictionary<int, string> into, string text)
        {
            string[] names = text.Split(' ');
            for (int i = 0; i < names.Length; i++) if (names[i] != "-") into[Order[i]] = names[i];
        }

        /// <summary>The piece for a hex where walls meet, or null when the game has none.</summary>
        public string At(int arms, bool facesRoom) { return (facesRoom ? room : open).TryGetValue(arms, out string n) ? n : null; }

        public IEnumerable<string> Names { get { return room.Values.Concat(open.Values).SelectMany(n => n.Split('+')).Distinct(); } }

        private const string PlasterRoom = "nec120 nec101 nec123 nec118 nec117 nec122 nec119 nec121 nec124";
        private const string WornRoom = "nec120 nec081 nec123 nec118 nec075+nec081 nec122 nec119 nec082+nec081 nec124";

        /// <summary>The joints of a style of the game, or null.</summary>
        public static BuildingJoints Of(string key)
        {
            switch (key)
            {
                case "brick": return new BuildingJoints(PlasterRoom, "nec068 nec152 nec050 nec067 nec153 nec156 nec155 nec154 nec157");
                case "brickworn": return new BuildingJoints(WornRoom, "nec068 nec152 nec050 nec067 nec153 nec156 nec155 nec154 nec157");
                case "plaster": return new BuildingJoints(PlasterRoom, PlasterRoom);
                case "panel": return new BuildingJoints(PlasterRoom, "nec044 cath18 nec001 nec012 cath20 cath24 cath25 cath22 cath23");
                case "dark": return new BuildingJoints(PlasterRoom, "nec044 nec110 nec040 nec043 nec112 nec116 nec115 nec113 nec114");
                case "shack": case "patched": return new BuildingJoints("cni2015 cni1000 cni2000+cni2014 cni2016 cni2023 cni2024 cni2004 cni2001 cni2018", "cni2008 corn002 corn001 cnx2000 cni2005 cni2022 cni2020 cni2003 cni2019");
                case "vault": return Same("vcn4000 vcn6000 vtx000 vcn3000 vt2000 vt4000 vt1000 vt3000 vx1000");
                case "oldvault": return Same("dv1032 dv1033 dv1053 dv1031 dv1050 dv1052 dv1049 dv1051 dv1054");
                case "base": return Same("mmb1033 mmb1034 mmb1050 mmb1032 mmb1047 mmb1049 mmb1046 mmb1048 mmb1051");
                case "enclave": return Same("enclav13 enclav16 enclav14 enclav15 enclav20 enclav19 enclav17 enclav18 enclav21");
                case "ship": return Same("ship13 ship16 ship14 ship15 ship20 ship19 ship17 ship18 ship21");
                case "steel": return Same("st15000 st16000 st01000 st08000 st29000 st33000 st30000 st32000 st31000");
                // These two have no joints of their own: a corner on top of the wall that goes on, as in the worn houses of the game.
                case "ware": return Same("ware004 ware001 ware002 ware003 ware010+ware001 ware010+ware003 ware005+ware004 ware005+ware001 ware010+ware005+ware001");
                case "temple": return Same("temple21 temple19 temple20 temple18 temple01+temple19 temple01+temple18 temple09+temple21 temple09+temple19 temple01+temple09+temple19");
                case "adoberoom": return Same("adb2023 adb2017 adb2021 adb2022 adb2017 adb2016 adb2019 adb2018 adb2020");
                default: return null;
            }
        }

        private static BuildingJoints Same(string names) { return new BuildingJoints(names, names); }
    }
}
