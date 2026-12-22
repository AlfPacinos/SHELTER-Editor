using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public sealed partial class CaveLine
    {
        /// <summary>The boulders and stalagmites at the foot of the cliffs in the originals, by the cliff piece nearest to them.</summary>
        private readonly Dictionary<(int, int), List<MapObject>> rocks = new Dictionary<(int, int), List<MapObject>>();
        private readonly Dictionary<(int, int), int> kindAt = new Dictionary<(int, int), int>();

        private void LearnRocks(CaveGenerator.Kit kit, Dictionary<(int, int), int> walls, ProtoDatabase db)
        {
            foreach (var w in walls) kindAt[w.Key] = w.Value;
            foreach (CaveBrush.SquareSample s in kit.Style.Samples)
                foreach (MapObject o in s.Objects)
                {
                    if (o.ObjectType != ObjectType.Scenery || BuildingTemplate.IsBlocker(db, o.Pid) || kit.Style.DarkPids.Contains(o.Pid)) continue;
                    int near = HexLattice.Ring1(o.Tile).Concat(HexLattice.Ring1(o.Tile).SelectMany(HexLattice.Ring1)).Concat(HexLattice.Ring1(o.Tile).SelectMany(HexLattice.Ring1).SelectMany(HexLattice.Ring1))
                        .Where(n => walls.ContainsKey((s.Source, n))).DefaultIfEmpty(-1).First();
                    if (near < 0) continue;
                    if (!rocks.TryGetValue((s.Source, near), out var list)) rocks[(s.Source, near)] = list = new List<MapObject>();
                    list.Add(o);
                }
        }

        /// <summary>
        /// The rocks for a drawn line: it follows an original cliff for as long as both have the same pieces, and takes the
        /// rocks that lie there, so groups of boulders stay together.
        /// </summary>
        internal List<(MapObject rock, int tile)> RocksAlong(List<Step> row, HashSet<int> ownSources, Random random)
        {
            var found = new List<(MapObject, int)>();
            int source = 0, at = -1;
            for (int i = 0; i < row.Count; i++)
            {
                Step p = row[i];
                if (at >= 0)
                {
                    Step last = row[i - 1];
                    int hx = BuildingGeometry.Hx(at) + BuildingGeometry.Hx(p.Tile) - BuildingGeometry.Hx(last.Tile), hy = BuildingGeometry.Hy(at) + BuildingGeometry.Hy(p.Tile) - BuildingGeometry.Hy(last.Tile);
                    at = BuildingGeometry.Inside(hx, hy) ? BuildingGeometry.Tile(hx, hy) : -1;
                    if (at >= 0 && !(kindAt.TryGetValue((source, at), out int k) && k == p.Kind)) at = -1;
                }
                if (at < 0)
                {
                    if (!Spots.TryGetValue(p.Kind * 2 + (BuildingGeometry.Hx(p.Tile) & 1), out var spots)) continue;
                    var mine = spots.Where(s => ownSources.Contains(s.Source)).ToList();
                    Spot pick = mine.Count > 0 ? mine[random.Next(mine.Count)] : spots[random.Next(spots.Count)];
                    source = pick.Source;
                    at = pick.Tile;
                }
                if (!rocks.TryGetValue((source, at), out var list)) continue;
                foreach (MapObject o in list)
                {
                    int x = BuildingGeometry.Hx(p.Tile) + BuildingGeometry.Hx(o.Tile) - BuildingGeometry.Hx(at), y = BuildingGeometry.Hy(p.Tile) + BuildingGeometry.Hy(o.Tile) - BuildingGeometry.Hy(at);
                    if (BuildingGeometry.Inside(x, y)) found.Add((o, BuildingGeometry.Tile(x, y)));
                }
            }
            return found;
        }
    }
}
