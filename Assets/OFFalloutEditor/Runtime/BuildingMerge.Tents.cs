using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Merging with tents. Their canvas has one size and an open door, so a tent is recognised by its pieces and opened where it
    /// meets the other building.
    /// </summary>
    public sealed partial class BuildingMerge
    {
        private const int EnoughPieces = 8;

        private sealed class Tent
        {
            public int X0, Y0;
            public BuildingTemplate Kind;
            public List<MapObject> Pieces;
            public readonly HashSet<(int, int)> Inside = new HashSet<(int, int)>(), Edge = new HashSet<(int, int)>();
        }

        private readonly List<Tent> tents = new List<Tent>();
        private readonly HashSet<MapObject> tentPieces = new HashSet<MapObject>();
        private List<Tent> hitTents = new List<Tent>();
        private readonly HashSet<(int, int)> tentInside = new HashSet<(int, int)>();

        private void FindTents()
        {
            var at = map.Objects[elevation].Where(o => o != null && o.Tile >= 0).ToLookup(o => (BuildingGeometry.Hx(o.Tile), BuildingGeometry.Hy(o.Tile)));
            var found = new List<Tent>();
            foreach (BuildingTemplate kind in Styles.Where(s => s.IsTent))
            {
                var cells = kind.Cells.SelectMany(c => c.Value.Where(p => !BuildingTemplate.IsHiddenWall(p.Pid) && !BuildingTemplate.IsBlocker(db, p.Pid)).Select(p => (c.Key, p.Pid))).ToList();
                var places = cells.GroupBy(c => c.Pid).ToDictionary(g => g.Key, g => g.Select(c => c.Key).ToList());
                var votes = map.Objects[elevation].Where(o => o != null && o.Tile >= 0 && places.ContainsKey(o.Pid))
                    .SelectMany(o => places[o.Pid].Select(c => (BuildingGeometry.Hx(o.Tile) - c.Item1, BuildingGeometry.Hy(o.Tile) - c.Item2))).GroupBy(c => c).Where(g => g.Count() >= Math.Min(EnoughPieces, cells.Count));
                foreach (var v in votes)
                    found.Add(new Tent { X0 = v.Key.Item1, Y0 = v.Key.Item2, Kind = kind, Pieces = kind.Cells.SelectMany(c => at[(v.Key.Item1 + c.Key.Item1, v.Key.Item2 + c.Key.Item2)].Where(o => c.Value.Any(p => p.Pid == o.Pid))).ToList() });
            }
            // The kinds share pieces; the one that fits best counts.
            foreach (Tent t in found.OrderByDescending(t => t.Pieces.Count))
            {
                if (tents.Any(o => o.X0 == t.X0 && o.Y0 == t.Y0)) continue;
                for (int y = 0; y < t.Kind.H; y++) for (int x = 0; x < t.Kind.W; x++) (InTent(t.Kind, x, y) ? t.Inside : t.Edge).Add((t.X0 + x, t.Y0 + y));
                tents.Add(t);
                tentPieces.UnionWith(t.Pieces);
            }
        }

        /// <summary>The front of a tent is two rows deep.</summary>
        private static bool InTent(BuildingTemplate kind, int x, int y) { return x > 0 && y > 0 && x < kind.W - 1 && y < kind.H - 2; }

        /// <summary>Takes the canvas and the tent roof out of an area.</summary>
        private void OpenTents(Func<(int, int), bool> area)
        {
            foreach (Tent t in hitTents)
            {
                foreach (MapObject o in t.Pieces) if (area((BuildingGeometry.Hx(o.Tile), BuildingGeometry.Hy(o.Tile)))) map.RemoveObject(o);
                foreach (var r in t.Kind.TentRoof)
                {
                    int x = t.X0 + r.Key.Item1, y = t.Y0 + r.Key.Item2;
                    if (style.IsTent || !area((x, y)) || !BuildingGeometry.Inside(x, y)) continue;
                    int sq = BuildingGeometry.SquareOf(x, y);
                    uint now = map.Tiles[elevation][sq];
                    if (now >> 16 == r.Value) map.Tiles[elevation][sq] = (now & 0xFFFFu) | ((uint)MapConstants.NoTile << 16);
                }
            }
        }

        /// <summary>The hexes of the new tent that get canvas: not inside the other building, and not where its wall goes on.</summary>
        private IEnumerable<KeyValuePair<(int, int), List<TemplatePiece>>> Canvas()
        {
            // A wide piece covers the hidden wall beside it, so it stays when only that hex is outside.
            bool In((int, int) c) { return oldInside.Contains(c) || tentInside.Contains(c); }
            bool Wide((int x, int y) c) { int x = c.x - X0 + 1, y = c.y - Y0; return (y == 0 || y == H - 1) && x < W - 1 && !In((c.x + 1, c.y)) && (!style.Cells.TryGetValue((x, y), out List<TemplatePiece> next) || next.All(p => BuildingTemplate.IsHiddenWall(p.Pid))); }
            return style.Cells.Select(c => new KeyValuePair<(int, int), List<TemplatePiece>>((X0 + c.Key.Item1, Y0 + c.Key.Item2), c.Value))
                .Where(c => BuildingGeometry.Inside(c.Key.Item1, c.Key.Item2) && (!In(c.Key) || Wide(c.Key)) && !(line.Contains(c.Key) && !newInside.Contains(c.Key))
                    && !hitTents.Any(t => t.Edge.Contains(c.Key) && t.Pieces.Any(o => o.Tile == BuildingGeometry.Tile(c.Key.Item1, c.Key.Item2))));
        }

        /// <summary>Puts up a tent against the building it overlaps.</summary>
        private BuildingEdit DrawTent()
        {
            var result = new BuildingEdit { X0 = X0, Y0 = Y0, W = W, H = H };
            var cells = Canvas().ToList();
            var gone = line.Where(newInside.Contains).ToList();
            var cut = new List<(int, int)>(gone);
            ClearLine(gone);
            OpenTents(newInside.Contains);
            var ends = gone.SelectMany(c => new[] { (c.Item1 + 1, c.Item2), (c.Item1 - 1, c.Item2), (c.Item1, c.Item2 + 1), (c.Item1, c.Item2 - 1) }).Where(c => line.Contains(c) && After(c.Item1, c.Item2)).Distinct().ToList();
            DrawStepped(result, cut, ends);
            foreach (var c in cut) CloseHalfOpenings(c);
            foreach (var c in cells) result.Objects += BuildingTemplate.Place(map, elevation, db, c.Value, BuildingGeometry.Tile(c.Key.Item1, c.Key.Item2));
            foreach (var r in style.TentRoof)
            {
                int x = X0 + r.Key.Item1, y = Y0 + r.Key.Item2;
                if (!BuildingGeometry.Inside(x, y)) continue;
                int sq = BuildingGeometry.SquareOf(x, y);
                uint now = map.Tiles[elevation][sq];
                if (((now >> 16) & 0x0FFF) > MapConstants.NoTile) continue;
                map.Tiles[elevation][sq] = (now & 0xFFFFu) | (r.Value << 16);
                result.Squares++;
            }
            result.Done = true;
            result.Message = "Put up " + style.Label + " against the building it overlaps, open to each other.";
            return result;
        }
    }
}
