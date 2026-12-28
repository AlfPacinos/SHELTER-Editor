using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Scatters small scenery over the ground, by chance and never two on one hex. The mixes and how often each picture comes were
    /// counted on all 178 maps of Fallout 2.
    /// </summary>
    public static class SprayBrush
    {
        public const string Own = "My own mix";
        private const uint PassFlag = 0x10;

        private static readonly (string Name, string Art)[] Ready =
        {
            ("Desert plants", "weed01:37 weed04:5 weed02:4 weed03:1"), ("Small stones", "eggs7:38 eggs5:4 eggs6:3"),
            ("Rocks", "roks2:5 roks3:3 roks:2"), ("Weeds", "weed07:16 weed26:9 weed24:3 weed25:3 weed14:2"),
            ("Dirt", "weed11:4 weed13:2 weed12:2 weed10:2 weed23:1"), ("Trash", "trash3:3 trash4:2 trash1:1 trash2:1 weed16:1 weed17:1"),
            ("Bones", "bone03:5 bone04:1 bone01:1 bone02:1"), ("Toxic goo", "goop03:2 goop01:2 goop04:1 goop02:1"),
        };

        /// <summary>The mixes this game has pictures for: each prototype as often in the list as it comes.</summary>
        public static Dictionary<string, int[]> Mixes(ProtoDatabase db, GameArt art)
        {
            var wanted = new HashSet<string>(Ready.SelectMany(r => r.Art.Split(' ')).Select(a => a.Split(':')[0]));
            var byName = new Dictionary<string, ProtoInfo>();
            foreach (ProtoInfo p in db.Catalog.Where(IsScenery))
            {
                string name = Path.GetFileNameWithoutExtension(art.ResolveObjectArt(p.Fid) ?? "").ToLowerInvariant();
                if (wanted.Contains(name) && !byName.ContainsKey(name)) byName[name] = p;
            }
            var mixes = new Dictionary<string, int[]>();
            foreach (var r in Ready)
            {
                int[] all = r.Art.Split(' ').Select(a => a.Split(':')).Where(a => byName.ContainsKey(a[0]))
                    .SelectMany(a => Enumerable.Repeat(byName[a[0]].Pid, int.Parse(a[1]))).ToArray();
                if (all.Length > 0) mixes[r.Name] = all;
            }
            return mixes;
        }

        /// <summary>Doors, stairs and ladders have a use of their own and are not scattered.</summary>
        public static bool IsScenery(ProtoInfo p) { return PidUtil.TypeOf(p.Pid) == (int)ObjectType.Scenery && p.Subtype == 5; }

        /// <summary>Hexes with something on them already, and those around the start.</summary>
        public static HashSet<int> Taken(FalloutMap map, int elevation)
        {
            var taken = new HashSet<int>(map.Objects[elevation].Where(o => o.Tile >= 0).Select(o => o.Tile));
            if (map.EnteringElevation == elevation) taken.UnionWith(HexLattice.Disc(map.EnteringTile, 1));
            return taken;
        }

        /// <summary>What comes to these hexes. "taken" grows with it.</summary>
        public static List<KeyValuePair<int, int>> Scatter(FalloutMap map, int elevation, ProtoDatabase db, IEnumerable<int> hexes, int[] mix,
            int percent, bool outside,
            HashSet<int> taken, Random random)
        {
            var made = new List<KeyValuePair<int, int>>();
            if (mix.Length == 0 || !map.HasElevation(elevation)) return made;
            foreach (int hex in hexes)
            {
                if (random.Next(100) >= percent || taken.Contains(hex)) continue;
                uint tile = map.Tiles[elevation][CaveBrush.SquareOf(hex)];
                if ((tile & 0xFFF) <= MapConstants.NoTile || outside && (tile >> 16 & 0xFFF) > MapConstants.NoTile) continue;
                int pid = mix[random.Next(mix.Length)];
                bool blocks = db.TryGet(pid, out ProtoInfo p) && ((uint)p.Flags & PassFlag) == 0;
                // Things that block keep a free hex around them, so nobody gets shut in.
                if (blocks && HexLattice.Ring1(hex).Any(taken.Contains)) continue;
                taken.Add(hex);
                if (blocks) taken.UnionWith(HexLattice.Ring1(hex));
                made.Add(new KeyValuePair<int, int>(hex, pid));
            }
            return made;
        }
    }
}
