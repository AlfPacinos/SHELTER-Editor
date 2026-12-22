using System;
using System.Collections.Generic;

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
        public static List<MapObject> AddFor(FalloutMap map, MapObject wall, FrmFrame frame, ProtoInfo blocker)
        {
            var added = new List<MapObject>();
            if (map == null || wall == null || blocker == null) return added;
            foreach (int hex in CoveredHexes(frame, wall.Tile, wall.X, wall.Y))
            {
                if (hex == wall.Tile || IsBlocked(map, wall.Elevation, hex)) continue;
                MapObject block = MapObjectFactory.CreateFromProto(map, blocker, hex, wall.Elevation, 0, false);
                map.Objects[wall.Elevation].Add(block);
                added.Add(block);
            }
            return added;
        }
    }
}
