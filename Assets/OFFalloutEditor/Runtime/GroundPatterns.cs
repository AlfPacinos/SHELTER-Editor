using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Ready-made floors, by tile name. Each is laid as the game's maps lay it: a block that repeats, or a mix of tiles that
    /// all fit beside each other. A game folder without one of the tiles does not get that floor.
    /// </summary>
    public static class GroundPatterns
    {
        private const int MixSize = 25;
        public const string RoughGround = "Rough ground";

        /// <summary>Name, block width (0: a mix), what it is for, and the tiles.</summary>
        private static readonly (string name, int width, string about, string tiles)[] All =
        {
            (RoughGround, 10, "Stony desert ground, as around Klamath. It lines up with desert sand.",
                "edg2003 edg3000 edg4001 edg2003 edg4000 edg3000 edg2003 edg4000 edg3000 edg2003 " +
                "edg4000 edg2003 edg4002 edg3000 edg2003 edg4003 edg4001 edg2003 edg4001 edg4000 " +
                "edg2003 edg3000 edg2003 edg4001 edg4000 edg2003 edg3000 edg4000 edg2003 edg3000 " +
                "edg3000 edg2003 edg4000 edg3000 edg2003 edg4002 edg3000 edg2003 edg4003 edg3000 " +
                "edg2003 edg4000 edg4004 edg2003 edg4001 edg4000 edg2003 edg4001 edg4000 edg2003 " +
                "edg4001 edg3000 edg3000 edg4003 edg2003 edg3000 edg4002 edg2003 edg3000 edg4002 " +
                "edg2003 edg4000 edg2003 edg3000 edg4000 edg2003 edg3000 edg4000 edg2003 edg3000 " +
                "edg4002 edg2003 edg4002 edg4001 edg2003 edg3000 edg4003 edg2003 edg4002 edg4000 " +
                "edg2003 edg4001 edg3000 edg2003 edg4000 edg4002 edg2003 edg4001 edg3000 edg2003 " +
                "edg4000 edg2003 edg4002 edg3000 edg2003 edg4001 edg3000 edg4000 edg2003 edg3000"),
            ("Grass", 2, "Green grass.", "grass02 grass01 grass01 grass02"),
            ("Farm field", 0, "Ploughed rows.", "gar2001 gar2002 gar2003"),
            ("Asphalt", 1, "Dark road surface, without lines or curbs.", "road02"),
            ("Sidewalk", 1, "Grey paving.", "curb16"),
            ("Cave floor", 4, "Brown cave ground. For a cave with walls use the Cave planner.", "cav1000 cav1002 cav1000 cav1001 cav1001 cav1000 cav1003 cav1000"),
            ("Dark rock", 2, "The rock around caves and vaults.", "cav4009 cav4010 cav4009 cav4009"),
            ("Vault floor", 0, "Green-grey vault tiles. Lay it in the rooms, with dark rock around them.", "rst1000 rst1001 rst1002 rst1003"),
            ("Metal plates", 2, "Grey steel plates.", "plt2000 plt1000 plt1000 plt2000"),
            ("Brown tiles", 2, "Worn brown and grey tiles, as in old plants.", "brn1001 brn1000 brn1000 brn1001"),
            ("Black tiles", 2, "Black floor with grey joints, as on the oil rig.", "encl01 encl02 encl02 encl01")
        };

        public static string About(string name) { return All.FirstOrDefault(p => p.name == name).about ?? ""; }
        /// <summary>True when the seed changes the floor.</summary>
        public static bool IsMix(string name) { return All.Any(p => p.name == name && p.width == 0); }

        /// <summary>The floors this game folder has the tiles for.</summary>
        public static List<FloorPattern> For(ArtNames names, int seed = 1)
        {
            var list = new List<FloorPattern>();
            foreach (var p in All)
            {
                int[] tiles = p.tiles.Split(' ').Select(names.Tile).ToArray();
                if (tiles.Any(t => t <= MapConstants.NoTile)) continue;
                var pattern = new FloorPattern { Name = p.name, Game = true, OnDesert = p.name == RoughGround, W = p.width, H = p.width == 0 ? 0 : tiles.Length / p.width, Tiles = tiles };
                if (p.width == 0)
                {
                    var random = new Random(seed);
                    pattern.W = pattern.H = MixSize;
                    pattern.Tiles = Enumerable.Range(0, MixSize * MixSize).Select(i => tiles[random.Next(tiles.Length)]).ToArray();
                }
                list.Add(pattern);
            }
            return list;
        }
    }
}
