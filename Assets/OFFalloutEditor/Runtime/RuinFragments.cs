using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Pieces of ruined buildings cut from the game's city encounter maps (CITY1 to CITY8): each group of wall pieces
    /// that stand together, with the blockers, weeds and junk and the floor (sidewalks, rubble) around it.
    /// Placing one copies it exactly, so it looks as in the game.
    /// </summary>
    public sealed class RuinFragments
    {
        public sealed class Fragment
        {
            public string Source = "";
            public int Hx0, Hy0, Hx1, Hy1, Walls;
            public readonly List<MapObject> Objects = new List<MapObject>();
            /// <summary>Square -> floor tile under and around the walls.</summary>
            public readonly Dictionary<int, int> Floor = new Dictionary<int, int>();
            public string Label { get { return Source + " (" + Walls + " walls)"; } }
        }

        public readonly List<Fragment> Fragments = new List<Fragment>();
        private readonly HashSet<string> keys = new HashSet<string>();
        private static readonly string[] CityMaps = { "CITY" };

        public static RuinFragments Learn(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            var ruins = new RuinFragments();
            foreach (string name in vfs.ListMapNames().Where(n => CityMaps.Any(p => n.ToUpperInvariant().StartsWith(p))))
            {
                FalloutMap map;
                try { map = FalloutMapIO.ReadBytes(vfs.ReadMapForEdit(name), db.SubtypeOf); } catch (Exception) { continue; }
                foreach (int e in map.PresentElevations()) ruins.Cut(map, e, Path.GetFileNameWithoutExtension(name).ToUpperInvariant(), db, art);
            }
            ruins.Fragments.Sort((a, b) => b.Walls.CompareTo(a.Walls));
            return ruins;
        }

        private void Cut(FalloutMap map, int e, string source, ProtoDatabase db, GameArt art)
        {
            var walls = map.Objects[e].Where(o => o.ObjectType == ObjectType.Wall && o.Tile >= 0 && !BuildingTemplate.IsBlocker(db, o.Pid)).ToList();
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
                if (group.Count < 3 || group.Count > 60) continue;
                // The city maps share pieces: keep one copy of each.
                int ax = group.Min(o => BuildingGeometry.Hx(o.Tile)) & ~1, ay = group.Min(o => BuildingGeometry.Hy(o.Tile)) & ~1;
                string key = string.Join(";", group.Select(o => (BuildingGeometry.Hx(o.Tile) - ax) + "," + (BuildingGeometry.Hy(o.Tile) - ay) + "," + o.Pid).OrderBy(s => s));
                if (!keys.Add(key)) continue;
                var f = new Fragment { Source = source, Walls = group.Count };
                f.Hx0 = group.Min(o => BuildingGeometry.Hx(o.Tile)) - 3; f.Hx1 = group.Max(o => BuildingGeometry.Hx(o.Tile)) + 3;
                f.Hy0 = group.Min(o => BuildingGeometry.Hy(o.Tile)) - 3; f.Hy1 = group.Max(o => BuildingGeometry.Hy(o.Tile)) + 3;
                f.Hx0 -= f.Hx0 & 1; f.Hy0 -= f.Hy0 & 1;
                // Walls near the map edge: keep the box on the map.
                f.Hx0 = Math.Max(0, f.Hx0); f.Hy0 = Math.Max(0, f.Hy0);
                f.Hx1 = Math.Min(MapConstants.HexWidth - 1, f.Hx1); f.Hy1 = Math.Min(MapConstants.HexHeight - 1, f.Hy1);
                Func<int, bool> inside = t => BuildingGeometry.Hx(t) >= f.Hx0 && BuildingGeometry.Hx(t) <= f.Hx1 && BuildingGeometry.Hy(t) >= f.Hy0 && BuildingGeometry.Hy(t) <= f.Hy1;
                var groupSet = new HashSet<MapObject>(group);
                foreach (MapObject o in map.Objects[e])
                {
                    if (o.Tile < 0 || !inside(o.Tile)) continue;
                    bool keep = groupSet.Contains(o) || BuildingTemplate.IsBlocker(db, o.Pid)
                        || (o.ObjectType == ObjectType.Scenery && o.Sid < 0 && !PidUtil.IsExitGrid(o.Pid) && o.Pid != 0x0500000C
                            && !Path.GetFileName(art.ResolveObjectArt(o.Fid) ?? "").StartsWith("black", StringComparison.OrdinalIgnoreCase));
                    if (keep) f.Objects.Add(o.Clone());
                }
                for (int hy = f.Hy0; hy <= f.Hy1; hy += 2)
                    for (int hx = f.Hx0; hx <= f.Hx1; hx += 2)
                    {
                        int s = CaveBrush.SquareOf(BuildingGeometry.Tile(hx, hy));
                        int floor = (int)(map.Tiles[e][s] & 0x0FFF);
                        if (floor > 1) f.Floor[s] = floor;
                    }
                Fragments.Add(f);
            }
        }

        /// <summary>Copies the fragment with its top corner near the hex. Hex steps are even, so floor squares line up.</summary>
        public BuildingEdit Place(FalloutMap map, int elevation, Fragment f, int hx, int hy)
        {
            map.EnsureElevation(elevation);
            int dx = hx - f.Hx0, dy = hy - f.Hy0;
            dx -= dx & 1; dy -= dy & 1;
            foreach (var kv in f.Floor)
            {
                int rx = kv.Key % 100 - dx / 2, sy = kv.Key / 100 + dy / 2;
                if (rx < 0 || sy < 0 || rx >= 100 || sy >= 100) continue;
                map.SetTileArtId(elevation, sy * 100 + rx, false, kv.Value, 0, true);
            }
            int placed = 0;
            foreach (MapObject o in f.Objects)
            {
                int nx = BuildingGeometry.Hx(o.Tile) + dx, ny = BuildingGeometry.Hy(o.Tile) + dy;
                if (nx < 0 || ny < 0 || nx >= MapConstants.HexWidth || ny >= MapConstants.HexWidth) continue;
                MapObject copy = o.Clone();
                copy.Tile = BuildingGeometry.Tile(nx, ny);
                copy.Elevation = elevation;
                copy.Id = map.AllocateObjectId();
                copy.Sid = -1;
                copy.ScriptIndex = -1;
                map.Objects[elevation].Add(copy);
                placed++;
            }
            return new BuildingEdit { Done = placed > 0, Objects = placed, Squares = f.Floor.Count, Message = "Placed a ruin from " + f.Source + ": " + f.Walls + " walls, " + placed + " objects, floor on " + f.Floor.Count + " squares." };
        }
    }
}
