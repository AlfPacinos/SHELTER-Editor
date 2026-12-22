using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Puts a piece of ruin on a map, and tells walls that end from walls that were cut off.</summary>
    public sealed partial class RuinFragments
    {
        /// <summary>How far the piece moves so that its middle comes to the hex. Whole squares, and never over the edge of the map.</summary>
        public static (int dx, int dy) MoveTo(Fragment f, int tile)
        {
            int Even(int hex, int from, int to, int size)
            {
                int d = hex - (to - from) / 2 - from;
                d -= d & 1;
                while (from + d < 0) d += 2;
                while (to + d >= size) d -= 2;
                return d;
            }
            return (Even(BuildingGeometry.Hx(tile), f.Hx0, f.Hx1, MapConstants.HexWidth), Even(BuildingGeometry.Hy(tile), f.Hy0, f.Hy1, MapConstants.HexHeight));
        }

        /// <summary>
        /// Copies the piece, moved by whole squares. Its floor joins the floor of the map with broken edges. Nothing is put on a
        /// hex that has a wall already.
        /// </summary>
        public BuildingEdit Place(FalloutMap map, int elevation, Fragment f, (int dx, int dy) move)
        {
            map.EnsureElevation(elevation);
            uint[] tiles = map.Tiles[elevation];
            int dx = move.dx & ~1, dy = move.dy & ~1;
            var painter = new RoadPainter(roads, sand, tiles, new Random(f.Hx0 * 200 + f.Hy0 + dx * 7 + dy));
            foreach (var kv in f.Floor)
            {
                int x = kv.Key % 100 - dx / 2, y = kv.Key / 100 + dy / 2;   // Squares count the other way along x.
                if (x < 0 || y < 0 || x >= 100 || y >= 100) continue;
                // Sand of the piece: the map keeps its own ground there.
                if (roads.CornersOf(kv.Value) == "SSSS") continue;
                painter.Keep(y * 100 + x, kv.Value);
            }
            painter.Lay();
            int squares = painter.Finish().Count, placed = 0, skipped = 0, wallsPlaced = 0;
            var walls = new HashSet<int>(map.Objects[elevation].Where(o => o.ObjectType == ObjectType.Wall).Select(o => o.Tile));
            foreach (MapObject o in f.Objects)
            {
                int nx = BuildingGeometry.Hx(o.Tile) + dx, ny = BuildingGeometry.Hy(o.Tile) + dy;
                if (nx < 0 || ny < 0 || nx >= MapConstants.HexWidth || ny >= MapConstants.HexHeight) continue;
                MapObject copy = o.Clone();
                copy.Tile = BuildingGeometry.Tile(nx, ny);
                if (walls.Contains(copy.Tile)) { skipped++; continue; }
                copy.Elevation = elevation;
                copy.Id = map.AllocateObjectId();
                copy.Sid = -1;
                copy.ScriptIndex = -1;
                map.Objects[elevation].Add(copy);
                placed++;
                if (f.Shape.Contains((nx - dx - f.Hx0, ny - dy - f.Hy0, o.Fid))) wallsPlaced++;
            }
            return new BuildingEdit
            {
                Done = placed > 0, Objects = placed, Squares = squares,
                Message = "Placed a ruin from " + f.Source + ": " + wallsPlaced + " walls, " + placed + " objects, floor changed on " + squares + " squares."
                    + (skipped > 0 ? " Left out " + skipped + " that would stand on a wall." : "")
            };
        }

        /// <summary>
        /// Learns which wall pictures nearly always go on in a direction. A piece where such a wall stops there was cut off, by the
        /// edge of its map. A wall in ruins ends with a broken picture instead.
        /// </summary>
        internal sealed class WallEnds
        {
            private const int Near = 2, Least = 6, Share = 90;
            private static readonly (int x, int y)[] Ways = { (1, 0), (-1, 0), (0, 1), (0, -1) };
            private readonly Dictionary<(int fid, int way), (int on, int all)> seen = new Dictionary<(int, int), (int, int)>();

            /// <summary>True when a wall stands within two hexes that way.</summary>
            private static bool GoesOn(HashSet<int> walls, int tile, int way, int wide = 1)
            {
                int x = BuildingGeometry.Hx(tile), y = BuildingGeometry.Hy(tile);
                for (int a = 1; a <= Near; a++)
                    for (int side = -wide; side <= wide; side++)
                    {
                        int nx = x + Ways[way].x * a + (Ways[way].x == 0 ? side : 0), ny = y + Ways[way].y * a + (Ways[way].y == 0 ? side : 0);
                        if (nx >= 0 && ny >= 0 && nx < MapConstants.HexWidth && ny < MapConstants.HexHeight && walls.Contains(BuildingGeometry.Tile(nx, ny))) return true;
                    }
                return false;
            }

            public void Add(List<MapObject> walls)
            {
                var at = new HashSet<int>(walls.Select(o => o.Tile));
                foreach (MapObject o in walls)
                    for (int way = 0; way < 4; way++)
                    {
                        seen.TryGetValue((o.Fid, way), out var n);
                        seen[(o.Fid, way)] = (n.on + (GoesOn(at, o.Tile, way) ? 1 : 0), n.all + 1);
                    }
            }

            /// <summary>True when a wall of the group stops where its picture goes on elsewhere, or a corner between two walls is missing.</summary>
            public bool CutOff(List<MapObject> group)
            {
                var at = new HashSet<int>(group.Select(o => o.Tile));
                bool Stops(MapObject o, int way, int wide) { return seen.TryGetValue((o.Fid, way), out var n) && n.all >= Least && n.on * 100 >= n.all * Share && !GoesOn(at, o.Tile, way, wide); }
                if (group.Any(o => Enumerable.Range(0, 4).Any(way => Stops(o, way, 1)))) return true;
                List<int> loose = group.Where(o => Enumerable.Range(0, 4).Any(way => Stops(o, way, 0))).Select(o => o.Tile).ToList();
                return loose.Any(t => loose.Any(u => u != t && HexLattice.Disc(t, 3).Contains(u)));
            }
        }
    }
}
