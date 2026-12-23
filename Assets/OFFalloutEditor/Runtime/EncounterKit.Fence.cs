using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public sealed partial class EncounterKit
    {
        private const int LongestSide = 14;

        /// <summary>
        /// On the game's own map a cliff can be one side of a corral. Away from the cliff that side is open, so it gets the fence that the other
        /// corrals have there: a corner, then fen7001 and fen7000 in turn up to the wall. Returns what stood in the way and stays behind.
        /// </summary>
        private HashSet<MapObject> CloseFence(FalloutMap map, Backdrop back, List<MapObject> core, HashSet<int> squares)
        {
            var away = new HashSet<MapObject>();
            if (AllNew(back.Terrain)) return away;
            ProtoInfo corner = WallNamed("fen6000"), odd = WallNamed("fen7001"), even = WallNamed("fen7000");
            if (corner == null || odd == null || even == null) return away;
            var at = core.Where(o => o.ObjectType == ObjectType.Wall && NameOf(o) != "block").GroupBy(o => (BuildingGeometry.Hx(o.Tile), BuildingGeometry.Hy(o.Tile))).ToDictionary(g => g.Key, g => g.First());
            bool Fence(int x, int y) { return at.TryGetValue((x, y), out MapObject o) && StartsWith(NameOf(o), "fen"); }
            foreach (var side in at.Where(p => NameOf(p.Value) == "fen2001" || NameOf(p.Value) == "fen2000").GroupBy(p => p.Key.Item1).Where(g => g.Count() >= 4).ToList())
            {
                int x0 = side.Key, y0 = side.Min(p => p.Key.Item2) - 2;
                // The last post of an open side: nothing goes on from it to the right.
                if (!Fence(x0, y0) || NameOf(at[(x0, y0)]) == "fen6000" || Enumerable.Range(-1, 3).Any(d => Fence(x0 + 1, y0 + d) || Fence(x0 + 2, y0 + d))) continue;
                int Row(int x) { return (x0 & 1) == 0 && (x & 1) == 1 ? y0 - 1 : y0; }
                int end = Enumerable.Range(x0 + 1, LongestSide).FirstOrDefault(x => Enumerable.Range(-1, 3).Any(d => at.TryGetValue((x, Row(x) + d), out MapObject o) && !StartsWith(NameOf(o), "fen")));
                if (end <= x0 + 1) continue;
                MapObject post = at[(x0, y0)];
                post.Pid = corner.Pid; post.Fid = corner.Fid;
                // The last piece stands behind the corner of the house, so that no gap is seen.
                for (int x = x0 + 1; x <= end; x++)
                {
                    int hex = BuildingGeometry.Tile(x, Row(x));
                    if (x < end) away.UnionWith(map.Objects[back.Level].Where(o => o.Tile == hex));
                    MapObject piece = MapObjectFactory.CreateFromProto(map, ((x - x0) & 1) == 1 ? odd : even, hex, back.Level, 0, false);
                    // At the end of the list: the numbers of the things that stay with the land do not change.
                    map.Objects[back.Level].Add(piece);
                    squares.Add(HexShift.SquareOf(hex));
                }
            }
            return away;
        }

        private ProtoInfo WallNamed(string picture)
        {
            return Db.Catalog.FirstOrDefault(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Wall && System.IO.Path.GetFileNameWithoutExtension(Art.ResolveObjectArt(p.Fid) ?? "").ToLowerInvariant() == picture);
        }
    }
}
