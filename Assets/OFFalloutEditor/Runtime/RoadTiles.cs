using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// What lies at the four corners of the road, sidewalk and desert tiles. In the game's maps the four tiles round a corner
    /// agree about it, so a tile is right on a square when its corners match those around it.
    /// R road, C sidewalk, K the line between road and sidewalk, E dark earth, T wooden house floor, D rough ground, S sand,
    /// G rough ground or sand.
    /// Corners in order: (x, y), (x+1, y), (x, y+1), (x+1, y+1).
    /// </summary>
    public sealed class RoadTiles
    {
        public const char Unknown = 'X';

        /// <summary>Corners, and the tiles for them with how often they are used (1 when not said).</summary>
        private const string Table =
            "RRRR road02*80 road34 road35 road36 road37 road38 road39;CCCC curb16*30 curb17 curb18 curb19;" +
            "EEEE dearth01 dearth02 dearth03 dearth04 dearth05 dearth06 dearth07 dearth08;" +
            // Road and ground.
            "RRGR road10*2 road10b;RRRG road13*2 road13b;RGRR road16*2 road16b;GRRR road19*2 road19b;" +
            "RRGG road11*2 road12*2 road29*3 road30*3;GGRR road17*2 road18 road23*3 road24*4;" +
            "RGRG road14 road15 road32*4 road33*3;GRGR road20 road21 road26*3 road27*3;" +
            "GGRG road22;GGGR road25;GRGG road28;RGGG road31;" +
            // Sidewalk and ground.
            "CCGC curb20;CCCG curb21;CGCC curb22;GCCC curb23;GCGC curb24 curb25;CGCG curb26 curb27;GGCC curb28 curb29;CCGG curb30 curb31;" +
            "CGGG curb32;GGCG curb33;GCGG curb34;GGGC curb35;" +
            // Sidewalk along a road, its corners and its broken ends.
            "CKCK curb08*5 curb09 curb44*2;KCKC curb11*9 curb12;CCKK curb02*5 curb07;KKCC curb13*5 curb48;" +
            "CCCK curb52;CKCC curb53;KCCC curb54;CCKC curb55;" +
            "CKKR rndcrn05;KRCK rndcrn06;RKKC rndcrn07;KCRK rndcrn08;CKKG rndcrn09;KGCK rndcrn10;GKKC rndcrn11;KCGK rndcrn12;" +
            "CKKK curb01;KCKK curb10;KKKC curb14;KKCK curb15;" +
            "GCGK curb36;GGCK curb37;CGKG curb38;CKGG curb39;KCGG curb40;GGKC curb41;GKGC curb42;KGCG curb43;" +
            "CCGK curb36b;CGCK curb37b;CCKG curb38b;CKCG curb39b;KCGC curb40b;GCKC curb41b;GKCC curb42b;KGCC curb43b;" +
            // Road along a sidewalk, its corners and its broken ends.
            "KRKR road03*90 epagh054 epagh058 epagh062 epagh066 epagh070;RKRK road09*90 epagh055 epagh059 epagh063 epagh067 epagh071;" +
            "KKRR road01*90 epagh056 epagh060 epagh064 epagh068 epagh072;RRKK road05*90 epagh053 epagh057 epagh061 epagh065 epagh069;" +
            "KKRK epagh001;KKKR epagh002;RKKK epagh003;KRKK epagh004;" +
            "RRKR epagh077 epagh084;RRRK epagh078 epagh079;RKRR epagh080 epagh081;KRRR epagh082 epagh083;" +
            "RRGK epagh005;KRGR epagh006;RKGK epagh007;KKGR epagh008;RRKG epagh009;KRKG epagh010;RKRG epagh011;KKRG epagh012;" +
            "RGKK epagh013;KGKR epagh014;RGRK epagh015;KGRR epagh016;GRKK epagh017;GRKR epagh018;GKRK epagh019;GKRR epagh020;" +
            "GGKK epagh021 epagh024;GGKR epagh022 epagh025;GGRK epagh023 epagh026;GRGK epagh027 epagh030;GKGK epagh028 epagh031;GKGR epagh029 epagh032;" +
            "KRGG epagh033 epagh036;RKGG epagh034 epagh037;KKGG epagh035 epagh038;RGKG epagh039 epagh042;KGKG epagh040 epagh043;KGRG epagh041 epagh044;" +
            "GGKG epagh045 epagh046;GGGK epagh047 epagh048;GKGG epagh049 epagh050;KGGG epagh051 epagh052;" +
            // Dark earth and ground.
            "EGEE dearth35;EEEG dearth36;EEGE dearth37;GEEE dearth38;GEGG dearth39;GGGE dearth40;GGEG dearth41;EGGG dearth42;" +
            "GEGE dearth43 dearth44;EGEG dearth45 dearth46;EEGG dearth47 dearth48;GGEE dearth49 dearth50;" +
            // Broken floor of a house and ground.
            "TTTT tp153 tp154 tp155 tp156;TTGT carpt02;TTTG carpt06;TGTT carpt10;GTTT carpt14;TTGG carpt03 carpt04 carpt24*2 carpt25*2;TGTG carpt07 carpt08 carpt27*4 carpt28*2;" +
            "GGTT carpt11 carpt12 carpt18*3 carpt19*3;GTGT carpt15 carpt16 carpt21*3 carpt22*3;GGTG carpt17;GGGT carpt20;GTGG carpt23;TGGG carpt26;" +
            // Rough ground and sand.
            "DDDD edg2003*18 edg3000*14 edg4000*9 edg4001*8 edg4002*7 edg4003*3 edg4004 edg4005 edg4006 edg4007 edg4008*2;" +
            "DDSD edg1000;DDDS edgs002;SDDD edg7003;DSDD edg6002;SSSD edg6003;SSDS edg6000;SDSS edg6011;DSSS edg7002;" +
            "DDSS edg1001*2 edgs000 edgs001;SSDD edg2001*2 edg2002 edg3001;SDSD edg1002*2 edg1003 edg6005;DSDS edg2000*2 edgs003 edgs004 edg6004";

        /// <summary>Tiles that are read from a map but not laid by themselves: lane marks, red curbs, other desert.</summary>
        private const string ReadOnly =
            "RRRR road04 road06 road07 road08 fade001 fade002 fade003 fade004;CCKK curb03 curb04 curb05 curb06;CKCK curb45 curb46;KKCC curb47;KCKC curb49 curb50;" +
            "KKRR epagh073 epagh086 epagh090;KRKR epagh074 epagh085;RRKK epagh075 epagh087 epagh089;RKRK epagh076 epagh088 epagh091;" +
            "TTTT carpt29 carpt30 carpt31 carpt32;SSSS edg5000 edg5001 edg5002 edg5003 edg5004 edg5005 edg5006 edg5007 edg5008;EEEE dearth09 dearth10;" +
            "SSDD edg6001;SDSD edg6006 edg7001;DDDS edg6007 edg6010;DSSS edg6008 edg7000;DDSS edg6009";

        private readonly Dictionary<string, List<(int tile, int weight)>> forCorners = new Dictionary<string, List<(int, int)>>();
        private readonly Dictionary<int, string> cornersOf = new Dictionary<int, string>();
        private readonly Dictionary<string, int> numbers = new Dictionary<string, int>();
        /// <summary>Lane marks for a street along x and one along y; the second and third are worn.</summary>
        public readonly int[][] Lines;

        public RoadTiles(string[] tileNames)
        {
            for (int i = 2; i < Math.Min(tileNames.Length, MapConstants.ArtLimit); i++)
            {
                string n = System.IO.Path.GetFileNameWithoutExtension((tileNames[i] ?? "").Trim()).ToLowerInvariant();
                if (n.Length > 0 && !numbers.ContainsKey(n)) numbers[n] = i;
            }
            Add(Table, true);
            Add(ReadOnly, false);
            if (!forCorners.ContainsKey("KRRR")) UsePlainRoad();
            Lines = new[] { "road06 road06 fade002 fade004", "road07 road07 fade001 fade003" }.Select(l => l.Split(' ').Select(Number).Where(t => t > 0).ToArray()).ToArray();
        }

        /// <summary>
        /// Fallout 1 has road with a gutter only for the straight side of a street. Elsewhere its maps lay plain road against the
        /// sidewalk, and the corners of its sidewalks are sharp.
        /// </summary>
        private void UsePlainRoad()
        {
            plainRoad = true;
            foreach (string key in Enumerable.Range(0, 81).Select(i => new string(new[] { "RKG"[i % 3], "RKG"[i / 3 % 3], "RKG"[i / 9 % 3], "RKG"[i / 27] })).Where(k => k.Contains('K') && !forCorners.ContainsKey(k)))
                if (forCorners.TryGetValue(key.Replace('K', 'R'), out var road)) forCorners[key] = road;
            foreach (string key in new[] { "CKKR", "KCRK", "KRCK", "RKKC" })
                if (!forCorners.ContainsKey(key) && forCorners.TryGetValue(key.Replace('R', 'K'), out var sharp)) forCorners[key] = sharp;
        }

        private bool plainRoad;

        /// <summary>Road beside a round corner: the first tile stands next to the sidewalk along x, the second along y.</summary>
        private static readonly string[] BesideRound = { "KRRR epagh083 epagh082", "RRKR epagh084 epagh077", "RRRK epagh079 epagh078", "RKRR epagh080 epagh081" };

        /// <summary>The tile for road beside a round corner of a sidewalk, or -1 when these corners are not that.</summary>
        public int BesideCorner(string corners, bool sidewalkAlongX)
        {
            string[] row = BesideRound.Select(r => r.Split(' ')).FirstOrDefault(r => r[0] == corners);
            return row == null ? -1 : Number(row[sidewalkAlongX ? 1 : 2]);
        }

        private int Number(string name) { return numbers.TryGetValue(name, out int t) ? t : -1; }

        private void Add(string table, bool lay)
        {
            foreach (string[] row in table.Split(';').Select(r => r.Split(' ')))
                foreach (string entry in row.Skip(1))
                {
                    int star = entry.IndexOf('*'), tile = Number(star < 0 ? entry : entry.Substring(0, star));
                    if (tile < 0) continue;
                    // A whole house floor stays as it is: only its broken edge joins with the ground.
                    if (row[0] != "TTTT" || !lay) cornersOf[tile] = row[0].Replace('G', 'D');
                    if (!lay) continue;
                    if (!forCorners.TryGetValue(row[0], out var list)) forCorners[row[0]] = list = new List<(int, int)>();
                    list.Add((tile, star < 0 ? 1 : int.Parse(entry.Substring(star + 1))));
                }
        }

        public static bool IsGround(char corner) { return corner == 'D' || corner == 'S' || corner == Unknown; }
        /// <summary>True for corners with only ground on them.</summary>
        public static bool AllGround(string corners) { return corners.All(IsGround); }
        /// <summary>The corners as the table has them: next to a road, sand and rough ground are the same.</summary>
        public static string Key(string corners) { return AllGround(corners) ? corners : new string(corners.Select(c => IsGround(c) ? 'G' : c).ToArray()); }

        /// <summary>The corners of a tile, or null for a tile that is not a road, sidewalk or desert tile.</summary>
        public string CornersOf(int tile) { return cornersOf.TryGetValue(tile, out string c) ? c : null; }
        public bool Has(string corners) { return corners == "SSSS" || forCorners.ContainsKey(Key(corners)); }
        /// <summary>True when the game has the tiles for an area of this kind and its edges.</summary>
        public bool CanPaint(char kind) { return Has(new string(kind, 4)) && Has(new string(new[] { kind, kind, 'S', 'S' })) && Has(new string(new[] { kind, 'S', 'S', 'S' })); }

        /// <summary>A tile for these corners: -1 when the game has none, or the nearest one.</summary>
        public int Pick(string corners, Random random, bool nearest = false)
        {
            string key = Key(corners);
            if (nearest && !forCorners.ContainsKey(key)) key = forCorners.Keys.OrderByDescending(k => Enumerable.Range(0, 4).Sum(i => k[i] == key[i] ? 4 : k[i] == 'R' && key[i] == 'K' ? 2 : k[i] == 'K' && key[i] != 'G' || k[i] == 'C' && key[i] == 'K' ? 1 : 0)).ThenBy(k => k, StringComparer.Ordinal).First();
            if (!forCorners.TryGetValue(key, out var list)) return -1;
            int roll = random.Next(list.Sum(t => t.weight));
            foreach ((int tile, int weight) in list) { roll -= weight; if (roll < 0) return tile; }
            return list[0].tile;
        }

        /// <summary>The usual tile for these corners.</summary>
        public int Usual(string corners) { return forCorners.TryGetValue(Key(corners), out var list) ? list.OrderByDescending(t => t.weight).First().tile : -1; }

        /// <summary>
        /// Squares whose tiles do not agree about a corner they share: broken curbs, wrong corners, roads cut off without an edge.
        /// A sidewalk along a house floor is no break.
        /// </summary>
        public List<int> BrokenCorners(uint[] tiles)
        {
            var broken = new List<int>();
            for (int y = 1; y < 100; y++)
                for (int x = 1; x < 100; x++)
                {
                    string seen = "";
                    for (int k = 0; k < 4; k++)
                    {
                        string c = CornersOf((int)(tiles[(y - 1 + k / 2) * 100 + x - 1 + k % 2] & 0x0FFF));
                        if (c == null) continue;
                        char here = IsGround(c[3 - k]) ? 'G' : c[3 - k];
                        if (plainRoad && here == 'K') here = 'R';
                        if (seen.IndexOf(here) < 0) seen += here;
                    }
                    if (seen.Length > 1 && seen != "TC" && seen != "CT") broken.Add(y * 100 + x);
                }
            return broken;
        }
    }
}
