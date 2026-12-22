using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Pieces of ruined buildings cut from the game's city encounter maps (CITY1 to CITY8): each group of wall pieces
    /// that stand together, with its blockers, weeds and junk and the floor around it. The walls are exact copies; the floor
    /// gets broken edges where it meets the ground of the map. Walls that the map edge cut off are left out.
    /// </summary>
    public sealed partial class RuinFragments
    {
        public sealed class Fragment
        {
            public string Source = "";
            public int Hx0, Hy0, Hx1, Hy1, Walls;
            public readonly List<MapObject> Objects = new List<MapObject>();
            /// <summary>Square -> floor tile under and around the walls.</summary>
            public readonly Dictionary<int, int> Floor = new Dictionary<int, int>();
            /// <summary>The hexes of its walls, counted from the corner of the piece, with their pictures.</summary>
            public HashSet<(int x, int y, int fid)> Shape = new HashSet<(int, int, int)>();
            public string Label { get { return Source + " (" + Walls + " walls)"; } }
        }

        public readonly List<Fragment> Fragments = new List<Fragment>();
        /// <summary>Pieces left out because a wall is cut off, and because there is one just like it.</summary>
        public int CutOff, Doubles;
        private const string CityMaps = "CITY";
        private RoadTiles roads;
        private SandBlock sand;
        private readonly WallEnds ends = new WallEnds();
        /// <summary>True when a wall of this group was cut through, by the edge of its map.</summary>
        public bool IsCutOff(List<MapObject> walls) { return ends.CutOff(walls); }

        public static RuinFragments Learn(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            var ruins = new RuinFragments { roads = new RoadTiles(db.TileNames), sand = new SandBlock(db.TileNames) };
            var levels = new List<(FalloutMap map, int level, string name)>();
            foreach (string name in vfs.ListMapNames())
            {
                FalloutMap map;
                try { map = FalloutMapIO.ReadBytes(vfs.ReadMapForEdit(name), db.SubtypeOf); } catch (Exception) { continue; }
                foreach (int e in map.PresentElevations())
                {
                    ruins.sand.Add(map.Tiles[e]);
                    ruins.ends.Add(map.Objects[e].Where(o => IsWall(o, art)).ToList());
                    if (name.ToUpperInvariant().StartsWith(CityMaps)) levels.Add((map, e, Path.GetFileNameWithoutExtension(name).ToUpperInvariant()));
                }
            }
            var found = new List<Fragment>();
            foreach (var l in levels) ruins.Cut(l.map, l.level, l.name, db, art, found);
            // The city maps share pieces, a few weeds or a tile apart: the one with the most on it stays.
            foreach (Fragment f in found.OrderByDescending(f => f.Walls).ThenByDescending(f => f.Objects.Count).ThenBy(f => f.Source, StringComparer.Ordinal))
            {
                if (ruins.Fragments.Any(o => LooksLike(o, f))) ruins.Doubles++;
                else ruins.Fragments.Add(f);
            }
            return ruins;
        }

        private static bool LooksLike(Fragment a, Fragment b)
        {
            int both = a.Shape.Count(b.Shape.Contains);
            return both * 5 >= (a.Shape.Count + b.Shape.Count - both) * 4;
        }

        private static string ArtOf(MapObject o, GameArt art) { return Path.GetFileNameWithoutExtension(art.ResolveObjectArt(o.Fid) ?? "").ToLowerInvariant(); }
        /// <summary>A wall you can see. The game also has a wall without a picture that only blocks.</summary>
        private static bool IsWall(MapObject o, GameArt art) { return o.ObjectType == ObjectType.Wall && o.Tile >= 0 && !ArtOf(o, art).StartsWith("block"); }
        private static bool IsBlocker(MapObject o, ProtoDatabase db, GameArt art) { return o.ObjectType == ObjectType.Wall ? !IsWall(o, art) : BuildingTemplate.IsBlocker(db, o.Pid); }

        private void Cut(FalloutMap map, int e, string source, ProtoDatabase db, GameArt art, List<Fragment> found)
        {
            var walls = map.Objects[e].Where(o => IsWall(o, art)).ToList();
            var at = new Dictionary<int, MapObject>();
            foreach (MapObject w in walls) at[w.Tile] = w;
            var seen = new HashSet<int>();
            foreach (MapObject start in walls)
            {
                if (!seen.Add(start.Tile)) continue;
                // Walls two hexes apart or closer belong to the same piece of building.
                var group = new List<MapObject> { start };
                var queue = new Queue<int>();
                queue.Enqueue(start.Tile);
                while (queue.Count > 0)
                    foreach (int n in HexLattice.Disc(queue.Dequeue(), 2))
                        if (at.TryGetValue(n, out MapObject w) && seen.Add(n)) { group.Add(w); queue.Enqueue(n); }
                if (group.Count < 5 || group.Count > 60) continue;
                if (ends.CutOff(group)) { CutOff++; continue; }
                var f = new Fragment { Source = source, Walls = group.Count };
                f.Hx0 = Math.Max(0, group.Min(o => BuildingGeometry.Hx(o.Tile)) - 3) & ~1; f.Hx1 = Math.Min(MapConstants.HexWidth - 1, group.Max(o => BuildingGeometry.Hx(o.Tile)) + 3);
                f.Hy0 = Math.Max(0, group.Min(o => BuildingGeometry.Hy(o.Tile)) - 3) & ~1; f.Hy1 = Math.Min(MapConstants.HexHeight - 1, group.Max(o => BuildingGeometry.Hy(o.Tile)) + 3);
                foreach (MapObject o in group) f.Shape.Add((BuildingGeometry.Hx(o.Tile) - f.Hx0, BuildingGeometry.Hy(o.Tile) - f.Hy0, o.Fid));
                TakeObjects(map.Objects[e], f, new HashSet<MapObject>(group), db, art);
                for (int hy = f.Hy0; hy <= f.Hy1; hy += 2)
                    for (int hx = f.Hx0; hx <= f.Hx1; hx += 2)
                    {
                        int s = CaveBrush.SquareOf(BuildingGeometry.Tile(hx, hy)), floor = (int)(map.Tiles[e][s] & 0x0FFF);
                        if (floor > 1) f.Floor[s] = floor;
                    }
                found.Add(f);
            }
        }

        /// <summary>The walls, the scenery round them, and the blockers that stand at one of these.</summary>
        private static void TakeObjects(List<MapObject> all, Fragment f, HashSet<MapObject> group, ProtoDatabase db, GameArt art)
        {
            var left = new HashSet<int>();
            var blockers = new List<MapObject>();
            var here = new HashSet<int>();
            foreach (MapObject o in all)
            {
                if (o.Tile < 0) continue;
                int hx = BuildingGeometry.Hx(o.Tile), hy = BuildingGeometry.Hy(o.Tile);
                bool inside = hx >= f.Hx0 && hx <= f.Hx1 && hy >= f.Hy0 && hy <= f.Hy1;
                if (IsBlocker(o, db, art)) { if (inside) blockers.Add(o); continue; }
                bool keep = group.Contains(o) || inside && o.ObjectType == ObjectType.Scenery && o.Sid < 0 && !PidUtil.IsExitGrid(o.Pid) && o.Pid != 0x0500000C && !ArtOf(o, art).StartsWith("black");
                if (keep) { f.Objects.Add(o.Clone()); here.Add(o.Tile); }
                else if (o.ObjectType == ObjectType.Wall || o.ObjectType == ObjectType.Scenery) left.Add(o.Tile);
            }
            // A blocker belongs to the nearest thing. One of something that stays behind would be a hidden stop in the open.
            foreach (MapObject b in blockers)
                for (int r = 0; r <= 4; r++)
                {
                    HashSet<int> disc = HexLattice.Disc(b.Tile, r);
                    if (disc.Overlaps(here)) { f.Objects.Add(b.Clone()); break; }
                    if (disc.Overlaps(left)) break;
                }
        }
    }
}
