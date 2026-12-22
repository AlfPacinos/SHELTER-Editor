using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Adds invisible blocking hexes under wide wall sprites. In the original maps each wall object sits on one hex,
    /// and the other hexes a wide wall covers are blocked with "Blocking Hex" scenery objects.
    /// </summary>
    public static class WallBlockers
    {
        public const int NoBlockFlag = 0x10;
        private const int NoLightPid = 0x02000080;
        private const int ShootThruFlag = unchecked((int)0x80000000);
        private const int ColumnStep = 4;
        /// <summary>How far above the bottom of the sprite the wall base is sampled.</summary>
        public static float BaseLift = 4f;
        /// <summary>Columns this close to the sprite sides overlap the next wall and are skipped.</summary>
        public static int EdgeInset = 12;
        /// <summary>Sampled columns a hex needs before it counts as covered.</summary>
        public static int MinHits = 2;

        /// <summary>The blocking hex prototype to use: one that also stops shots when the game has it.</summary>
        public static ProtoInfo FindBlockerProto(ProtoDatabase db)
        {
            if (db == null) return null;
            // By number first, so a new name does not hide it. Fallout 1 has it without a name and does not use it.
            if (BuildingTemplate.IsBlocker(db, NoLightPid) && db.ByPid[NoLightPid].Name != System.IO.Path.GetFileNameWithoutExtension(db.ByPid[NoLightPid].FileName)) return db.ByPid[NoLightPid];
            ProtoInfo fallback = null;
            foreach (ProtoInfo p in db.Catalog)
            {
                if (PidUtil.TypeOf(p.Pid) != (int)ObjectType.Scenery) continue;
                string name = (p.Name ?? "").ToLowerInvariant();
                if (!name.Contains("block") || !name.Contains("hex")) continue;
                if ((p.Flags & ShootThruFlag) == 0) return p;
                if (fallback == null) fallback = p;
            }
            return fallback;
        }

        private static readonly string[] PassableWords = { "door", "arch", "entrance", "gate", "pipe" };

        /// <summary>False for wall pieces people walk through or under (doorways, archways, entrances, pipes).</summary>
        public static bool WantsBlockers(ProtoInfo wall)
        {
            if (wall == null || PidUtil.TypeOf(wall.Pid) != (int)ObjectType.Wall) return false;
            string name = (wall.Name ?? "").ToLowerInvariant();
            foreach (string word in PassableWords) if (name.Contains(word)) return false;
            return true;
        }

        /// <summary>Hexes under the base of a wall sprite placed on a tile, including the tile itself.</summary>
        public static List<int> CoveredHexes(FrmFrame frame, int tile, int shiftX = 0, int shiftY = 0)
        {
            var result = new List<int> { tile };
            if (frame == null || frame.Pixels == null || frame.Width <= 0 || frame.Height <= 0) return result;
            MapScenePainter.HexCenter(tile, out float cx, out float cy);
            float left = cx + frame.ArtOffsetX + frame.OffsetX + shiftX - frame.Width * 0.5f;
            float top = cy + frame.ArtOffsetY + frame.OffsetY + shiftY - frame.Height + 1f;
            var hits = new Dictionary<int, int>();
            for (int x = EdgeInset + ColumnStep / 2; x < frame.Width - EdgeInset; x += ColumnStep)
            {
                int lowest = -1;
                for (int y = frame.Height - 1; y >= 0; y--)
                {
                    if (frame.Pixels[y * frame.Width + x] != 0) { lowest = y; break; }
                }
                if (lowest < 0) continue;
                int hex = HexMath.WorldToHex(left + x + 0.5f, top + lowest + 0.5f - BaseLift, out float d);
                if (hex < 0 || d > 20f * 20f) continue;
                hits[hex] = hits.TryGetValue(hex, out int n) ? n + 1 : 1;
                if (hits[hex] == MinHits && !result.Contains(hex)) result.Add(hex);
            }
            return result;
        }

        /// <summary>
        /// The free hexes a wall placed here needs blocked: those its picture covers, and the one-hex gaps between it and the
        /// next wall that its picture reaches over. A gap with a door, an exit grid, a person, an item or the start in it stays open.
        /// </summary>
        public static List<int> Needed(FalloutMap map, int elevation, FrmFrame frame, int tile, int shiftX = 0, int shiftY = 0, ProtoDatabase db = null)
        {
            var need = CoveredHexes(frame, tile, shiftX, shiftY).Where(h => h != tile && !IsBlocked(map, elevation, h)).ToList();
            HashSet<int> walls = SolidNear(map, elevation, tile, db);
            if (walls.Count == 0) return need;
            HashSet<int> keepFree = null;
            foreach (int h in HexLattice.Ring1(tile).Where(h => h >= 0 && !need.Contains(h) && !IsBlocked(map, elevation, h)))
            {
                if (!IsGap(map, elevation, tile, h, walls, need) || !Reaches(frame, tile, shiftX, shiftY, h)) continue;
                if (keepFree == null) keepFree = db == null ? new HashSet<int>() : new BlockerGround(map, elevation, db).Targets;
                if (!keepFree.Contains(h)) need.Add(h);
            }
            return need;
        }

        /// <summary>The hexes of the walls near a hex, without those people walk through.</summary>
        internal static HashSet<int> SolidNear(FalloutMap map, int elevation, int tile, ProtoDatabase db)
        {
            return new HashSet<int>(map.Objects[elevation].Where(o => o != null && o.ObjectType == ObjectType.Wall && o.Tile >= 0 && o.Tile != tile && Near(o.Tile, tile)
                && (db == null || db.TryGet(o.Pid, out ProtoInfo p) && WantsBlockers(p) && !BuildingTemplate.IsHiddenWall(o.Pid))).Select(o => o.Tile));
        }

        /// <summary>True when a hex beside a wall is the opening to another wall, and the two do not touch another way.</summary>
        internal static bool IsGap(FalloutMap map, int elevation, int wall, int hex, HashSet<int> walls, List<int> need = null)
        {
            List<int> ring = HexLattice.Ring1(wall).ToList();
            return HexLattice.Ring1(hex).Any(n => walls.Contains(n) && !ring.Contains(n)
                && !HexLattice.Ring1(n).Any(m => m != hex && ring.Contains(m) && (need != null && need.Contains(m) || IsBlocked(map, elevation, m))));
        }

        private static bool Near(int a, int b) { return System.Math.Abs(a / 200 - b / 200) <= 3 && System.Math.Abs(a % 200 - b % 200) <= 3; }

        /// <summary>True when the foot of the picture gets as far as the edge of the hex.</summary>
        private static bool Reaches(FrmFrame frame, int tile, int shiftX, int shiftY, int hex)
        {
            if (frame == null || frame.Pixels == null) return false;
            MapScenePainter.HexCenter(tile, out float cx, out float cy);
            MapScenePainter.HexCenter(hex, out float hx, out _);
            float left = cx + frame.ArtOffsetX + frame.OffsetX + shiftX - frame.Width * 0.5f;
            return hx + 10f > left && hx - 10f < left + frame.Width;
        }

        /// <summary>True when a hex already holds a wall or another object that blocks movement.</summary>
        public static bool IsBlocked(FalloutMap map, int elevation, int tile)
        {
            foreach (MapObject obj in map.Objects[elevation])
            {
                if (obj == null || obj.Tile != tile) continue;
                if (obj.ObjectType == ObjectType.Wall) return true;
                if (obj.ObjectType == ObjectType.Scenery && (obj.Flags & NoBlockFlag) == 0) return true;
            }
            return false;
        }

        /// <summary>Adds blocking hexes on the free hexes a wall covers. Returns the objects that were added.</summary>
        public static List<MapObject> AddFor(FalloutMap map, MapObject wall, FrmFrame frame, ProtoInfo blocker, ProtoDatabase db = null)
        {
            var added = new List<MapObject>();
            if (map == null || wall == null || blocker == null) return added;
            foreach (int hex in Needed(map, wall.Elevation, frame, wall.Tile, wall.X, wall.Y, db))
            {
                MapObject block = MapObjectFactory.CreateFromProto(map, blocker, hex, wall.Elevation, 0, false);
                map.Objects[wall.Elevation].Add(block);
                added.Add(block);
            }
            return added;
        }
    }
}
