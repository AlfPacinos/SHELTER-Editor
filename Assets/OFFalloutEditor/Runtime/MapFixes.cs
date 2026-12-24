using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The repairs the Check tab can do, in the order they are done. None: a person has to decide.</summary>
    public enum MapFix { None, Level, Start, StartTurn, Place, Id, Name, Turn, Stored, Pointer, Broken, Quantity, Script, MapScript, MapNumber, Edges, Blockers, BackFloor, ExitGrid, CritterHp }

    /// <summary>The place in the editor where a person can do something about an issue.</summary>
    public enum MapHelp { None, Music, Entrance, Exits, Floor, WorldMap }

    /// <summary>Simple repairs of what MapValidator and MapMissing report. Each one says what it changed, or returns null when it could not.</summary>
    public static class MapFixes
    {
            /// <summary>How many objects in this map would be fixed by this safe fix, without changing anything.</summary>
        public static int CountInMap(FalloutMap map, MapFix fix)
        {
            if (map == null) return 0;
            int count = 0;
            for (int e = 0; e < map.Objects.Length; e++)
            {
                if (map.Objects[e] == null) continue;
                for (int i = 0; i < map.Objects[e].Count; i++)
                {
                    MapObject o = map.Objects[e][i];
                    if (o == null || o.Data == null) continue;
                    if (fix == MapFix.ExitGrid && PidUtil.IsExitGrid(o.Pid) && o.Data.Length >= 3)
                    {
                        if (o.Data[2] != -1 && (o.Data[2] < 0 || o.Data[2] >= MapConstants.HexCount)) count++;
                        if (o.Data.Length >= 4 && (o.Data[3] < 0 || o.Data[3] > 2)) count++;
                        if (o.Data.Length >= 5 && (o.Data[4] < 0 || o.Data[4] > 5)) count++;
                    }
                    if (fix == MapFix.CritterHp && o.ObjectType == ObjectType.Critter && o.Data.Length >= 9 && o.Data[8] < 0) count++;
                }
            }
            return count;
        }

        /// <summary>Applies this safe fix to every object in the map. Returns how many values changed.</summary>
        public static int ApplyToMap(FalloutMap map, MapFix fix)
        {
            if (map == null) return 0;
            int changed = 0;
            for (int e = 0; e < map.Objects.Length; e++)
            {
                if (map.Objects[e] == null) continue;
                for (int i = 0; i < map.Objects[e].Count; i++)
                {
                    MapObject o = map.Objects[e][i];
                    if (o == null || o.Data == null) continue;
                    if (fix == MapFix.ExitGrid && PidUtil.IsExitGrid(o.Pid) && o.Data.Length >= 3)
                    {
                        if (o.Data[2] != -1 && (o.Data[2] < 0 || o.Data[2] >= MapConstants.HexCount)) { o.Data[2] = -1; changed++; }
                        if (o.Data.Length >= 4 && (o.Data[3] < 0 || o.Data[3] > 2)) { o.Data[3] = 0; changed++; }
                        if (o.Data.Length >= 5 && (o.Data[4] < 0 || o.Data[4] > 5)) { o.Data[4] = 0; changed++; }
                    }
                    if (fix == MapFix.CritterHp && o.ObjectType == ObjectType.Critter && o.Data.Length >= 9 && o.Data[8] < 0)
                    {
                        o.Data[8] = 0; changed++;
                    }
                }
            }
            return changed;
        }

        /// <summary>For every map in the game folder: how many values would change. Only maps with a change are returned.</summary>
        public static List<Tuple<string, int>> BatchCounts(GameFileSystem fs, ProtoDatabase protos, MapFix fix)
        {
            var result = new List<Tuple<string, int>>();
            if (fs == null) return result;
            if (fix != MapFix.ExitGrid && fix != MapFix.CritterHp) return result;
            foreach (string name in fs.ListMapNames())
            {
                byte[] data;
                FalloutMap m;
                try
                {
                    data = fs.ReadMapForEdit(name);
                    m = data == null ? null : FalloutMapIO.ReadBytes(data, protos != null ? protos.SubtypeOf : null);
                }
                catch (Exception)
                {
                    continue;
                }
                if (m == null) continue;
                int count = CountInMap(m, fix);
                if (count > 0) result.Add(Tuple.Create(name, count));
            }
            return result;
        }

        /// <summary>Applies the fix to every map in the game folder that has it. Returns the number of maps written.</summary>
        public static int BatchApply(GameFileSystem fs, ProtoDatabase protos, MapFix fix, out int totalObjects)
        {
            totalObjects = 0;
            int mapsWritten = 0;
            if (fs == null) return 0;
            if (fix != MapFix.ExitGrid && fix != MapFix.CritterHp) return 0;
            foreach (string name in fs.ListMapNames())
            {
                byte[] data;
                FalloutMap m;
                try
                {
                    data = fs.ReadMapForEdit(name);
                    m = data == null ? null : FalloutMapIO.ReadBytes(data, protos != null ? protos.SubtypeOf : null);
                }
                catch (Exception)
                {
                    continue;
                }
                if (m == null) continue;
                int count = ApplyToMap(m, fix);
                if (count == 0) continue;
                try
                {
                    byte[] bytes = FalloutMapIO.WriteBytes(m, protos != null ? protos.SubtypeOf : null);
                    string path = Path.Combine(fs.WriteFolder, "maps", name);
                    SafeFile.Write(path, bytes, true);
                    mapsWritten++;
                    totalObjects += count;
                }
                catch (Exception)
                {
                    continue;
                }
            }
            return mapsWritten;
        }
        /// <summary>Repairs all issues that ask for this fix. mapNumber is the map's place in maps.txt; with art, the player start is not put behind a wall.</summary>
        public static string Apply(FalloutMap map, MapFix fix, IList<ValidationIssue> issues, ProtoDatabase db, List<EdgeBlock> edges, int mapNumber = -1, GameArt art = null)
        {
            List<MapObject> objects = issues.Where(i => i.Fix == fix && i.Object != null).Select(i => i.Object).Distinct().ToList();
            string many = objects.Count + (objects.Count == 1 ? " object" : " objects");
            if (!issues.Any(i => i.Fix == fix)) return null;
            switch (fix)
            {
                case MapFix.Start: return MoveStart(map, db, art, mapNumber);
                case MapFix.StartTurn: map.EnteringRotation = 0; return "The player now faces " + MapConstants.RotationNames[0] + ".";
                case MapFix.Place: return BringBack(map, db, objects);
                case MapFix.Level: return AddLevels(map, edges);
                case MapFix.Id: return NewIds(map, objects);
                case MapFix.Name:
                    string old = map.Name;
                    map.Name = GoodName(old);
                    return "The map is now called " + map.Name + " (was " + old + ").";
                case MapFix.Turn: foreach (MapObject o in objects) o.Rotation = ((o.Rotation % 6) + 6) % 6; return "Gave " + many + " a direction from 0 to 5.";
                case MapFix.Stored: foreach (MapObject o in objects) o.Tile = -1; return "Took the place on the map away from " + many + " in inventories.";
                case MapFix.Pointer: foreach (MapObject o in objects) o.InventoryPointer = 0; return "Cleared the inventory pointer of " + many + ".";
                case MapFix.Broken: return "Removed " + objects.Sum(o => o.Inventory.RemoveAll(e => e.Item == null)) + " broken inventory entries.";
                case MapFix.Quantity:
                    var none = objects.SelectMany(o => o.Inventory).Where(e => e.Item != null && e.Quantity <= 0).ToList();
                    foreach (InventoryEntry e in none) e.Quantity = 1;
                    return "Set the quantity of " + none.Count + (none.Count == 1 ? " item" : " items") + " to 1.";
                case MapFix.Script: return LinkScripts(map, db, objects);
                case MapFix.MapScript: map.ScriptIndex = 0; return "The map has no map script now.";
                case MapFix.MapNumber:
                    if (mapNumber < 0) return null;
                    int was = map.MapIndex;
                    map.MapIndex = mapNumber;
                    return "The map index is now " + mapNumber + ", as in maps.txt (was " + was + ").";
                case MapFix.Edges:
                    if (edges == null) return null;
                    bool Good(int t) { return t >= 0 && t < MapConstants.HexCount; }
                    edges.RemoveAll(b => !Good(b.Left) || !Good(b.Top) || !Good(b.Right) || !Good(b.Bottom));
                    MapEdgeFile.EnsureBlocks(edges, map);
                    return "Reset the missing or wrong Hi-Res Patch edges to the full map.";
                case MapFix.ExitGrid:
                    {
                        // LAYOUT-DEPENDENT: exit grid data indices (2=dest tile, 3=dest elevation, 4=dest rotation).
                        // See ObjectLayouts; update here if the layout changes.
                        int fixedCount = 0;
                        foreach (MapObject o in objects)
                        {
                            if (o.Data == null || o.Data.Length < 3) continue;
                            if (o.Data[2] != -1 && (o.Data[2] < 0 || o.Data[2] >= MapConstants.HexCount)) { o.Data[2] = -1; fixedCount++; }
                            if (o.Data.Length >= 4 && (o.Data[3] < 0 || o.Data[3] > 2)) { o.Data[3] = 0; fixedCount++; }
                            if (o.Data.Length >= 5 && (o.Data[4] < 0 || o.Data[4] > 5)) { o.Data[4] = 0; fixedCount++; }
                        }
                        return fixedCount == 0 ? null : "Fixed " + fixedCount + " bad exit-grid value(s).";
                    }
                case MapFix.CritterHp:
                    {
                        // LAYOUT-DEPENDENT: critter hit points are data word 8. See ObjectLayouts.
                        int fixedCount = 0;
                        foreach (MapObject o in objects)
                        {
                            if (o.Data == null || o.Data.Length < 9) continue;
                            if (o.Data[8] < 0) { o.Data[8] = 0; fixedCount++; }
                        }
                        return fixedCount == 0 ? null : "Set " + fixedCount + " negative hit-point value(s) to 0.";
                    }
            }
            return null;
        }

        /// <summary>A name the game accepts, as close to the old one as it gets.</summary>
        public static string GoodName(string name)
        {
            string stem = (name ?? "").Trim().ToUpperInvariant();
            int dot = stem.LastIndexOf('.');
            if (dot >= 0) stem = stem.Substring(0, dot);
            stem = new string(stem.Replace(' ', '_').Where(c => (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || "_-$~".IndexOf(c) >= 0).Take(8).ToArray());
            return (stem.Length == 0 ? "NEWMAP" : stem) + ".MAP";
        }

        private static string NewIds(FalloutMap map, List<MapObject> objects)
        {
            if (SceneryFill.FreeIds(map) < objects.Count) return null;
            map.InvalidateObjectIds();
            foreach (MapObject o in objects)
            {
                int old = o.Id;
                o.Id = map.AllocateObjectId();
                MapScriptRecord script = o.Sid == -1 ? null : map.FindScriptBySid(o.Sid);
                if (script != null && script.OwnerId == old) script.OwnerId = o.Id;
            }
            return "Gave " + objects.Count + (objects.Count == 1 ? " object an id of its own." : " objects ids of their own.");
        }

        private static string AddLevels(FalloutMap map, List<EdgeBlock> edges)
        {
            var added = new List<int>();
            for (int e = 0; e < MapConstants.ElevationCount; e++)
                if (map.Tiles[e] == null && map.Objects[e].Count > 0) { map.EnsureElevation(e); added.Add(e); }
            if (added.Count == 0) return null;
            MapEdgeFile.EnsureBlocks(edges, map);
            return "Turned on elevation " + string.Join(" and ", added) + ", so the objects there are saved.";
        }

        /// <summary>A script id without a record gets a new record for the same script, or goes away when the script is not known.</summary>
        private static string LinkScripts(FalloutMap map, ProtoDatabase db, List<MapObject> objects)
        {
            int linked = 0, removed = 0;
            foreach (MapObject o in objects)
            {
                bool known = o.ScriptIndex >= 0 && (db == null || db.ScriptNames.Length == 0 || o.ScriptIndex < db.ScriptNames.Length);
                if (known) { map.AttachObjectScript(o, o.ScriptIndex); linked++; }
                else { map.DetachObjectScript(o); removed++; }
            }
            return "Linked " + linked + " scripts again" + (removed > 0 ? " and removed " + removed + " unknown ones" : "") + ".";
        }

        private static string BringBack(FalloutMap map, ProtoDatabase db, List<MapObject> objects)
        {
            int moved = 0, removed = 0;
            var taken = new HashSet<int>();
            foreach (MapObject o in objects)
            {
                // People and items are worth keeping. A wall or a blocker without a place is rubbish, and would be in the way.
                int level = Enumerable.Range(0, MapConstants.ElevationCount).FirstOrDefault(e => map.Objects[e].Contains(o));
                bool keep = o.ObjectType == ObjectType.Critter || o.ObjectType == ObjectType.Item;
                int hex = keep && map.HasElevation(level) ? FreeHex(map, level, db, map.EnteringTile, false, taken) : -1;
                if (keep && hex < 0) continue;
                if (keep) { o.Tile = hex; taken.Add(hex); moved++; }
                else { map.RemoveObject(o); removed++; }
            }
            if (moved + removed == 0) return null;
            return ((moved > 0 ? "Moved " + moved + " from outside the map to free hexes near the player start. " : "") + (removed > 0 ? "Removed " + removed + " walls or scenery outside the map." : "")).Trim();
        }

        private static string MoveStart(FalloutMap map, ProtoDatabase db, GameArt art, int mapNumber)
        {
            int level = map.HasElevation(map.EnteringElevation) ? map.EnteringElevation : map.PresentElevations().DefaultIfEmpty(-1).First();
            if (level < 0) return null;
            int hex = FreeHex(map, level, db, map.EnteringTile, true, null, art, mapNumber);
            if (hex < 0) return null;
            int old = map.EnteringTile;
            map.EnteringTile = hex;
            map.EnteringElevation = level;
            return "Moved the player start from hex " + old + " to free hex " + hex + ", elevation " + level + ".";
        }

        private static readonly string[] RockTops = { "cav4009", "cav4010" };

        /// <summary>The biggest areas that are looked at for a new player start.</summary>
        private const int TriedAreas = 12;

        /// <summary>
        /// The free hex nearest to a hex. For the player start it lies in the area with a way out and the most things, and not so
        /// near the edge that the view would jump. With art it is also one where the player can be seen. -1 when there is none.
        /// </summary>
        private static int FreeHex(FalloutMap map, int level, ProtoDatabase db, int near, bool start, HashSet<int> taken, GameArt art = null, int mapNumber = -1)
        {
            if (db == null) return -1;
            var blocked = CaveCheck.Blocked(map, level, db);
            var used = new HashSet<int>(taken ?? new HashSet<int>());
            foreach (MapObject o in map.Objects[level])
            {
                if (o.Tile < 0 || o.Tile >= MapConstants.HexCount) continue;
                if (BuildingTemplate.IsDoor(db, o.Pid)) { blocked.Remove(o.Tile); used.Add(o.Tile); }
                else if (o.ObjectType == ObjectType.Critter || o.ObjectType == ObjectType.Item || PidUtil.IsExitGrid(o.Pid)) used.Add(o.Tile);
            }
            if (!start) used.Add(map.EnteringTile);
            var areas = new HexAreas(blocked);
            List<int> free = Enumerable.Range(0, MapConstants.HexCount).Where(h => areas.At[h] >= 0 && !used.Contains(h)).ToList();
            void Prefer(Func<int, bool> test) { List<int> some = free.Where(test).ToList(); if (some.Count > 0) free = some; }
            HexCover cover = start && art != null ? new HexCover(map, level, art, db) : null;
            // The black tiles round many maps are ground nobody should start on, and often the biggest area.
            // So is the dark rock round a cave.
            var rock = new Dictionary<int, bool>();
            bool IsRock(int h)
            {
                int tile = (int)(map.Tiles[level][CaveBrush.SquareOf(h)] & 0x0FFF);
                if (!rock.TryGetValue(tile, out bool yes)) rock[tile] = yes = art != null && RockTops.Contains(System.IO.Path.GetFileNameWithoutExtension(art.ResolveTileArt(tile) ?? "").ToLowerInvariant());
                return yes;
            }
            bool Ground(int h) { return HasFloor(map, level, h) && (cover == null || !cover.IsBlack(h)) && !IsRock(h); }
            Prefer(Ground);
            if (near < 0 || near >= MapConstants.HexCount) near = 100 * MapConstants.HexWidth + 100;
            if (start)
            {
                Prefer(h => { int x = h % MapConstants.HexWidth, y = h / MapConstants.HexWidth; return x >= 44 && x <= 156 && y >= 45 && y <= 154; });
                var floor = new int[areas.Sizes.Count];
                for (int h = 0; h < MapConstants.HexCount; h++) if (areas.At[h] >= 0 && Ground(h)) floor[areas.At[h]]++;
                // Rock outside the walls can be the biggest area of all, but nobody and nothing is there.
                var things = new int[areas.Sizes.Count];
                foreach (int h in used) foreach (int a in areas.Touching(h)) things[a]++;
                int bestArea = free.GroupBy(h => areas.At[h]).OrderByDescending(g => floor[g.Key]).Take(TriedAreas)
                    .OrderByDescending(g => WaysOut(map, db, level, g.First(), mapNumber)).ThenByDescending(g => things[g.Key]).Select(g => g.Key).DefaultIfEmpty(-1).First();
                free.RemoveAll(h => areas.At[h] != bestArea);
                // Not on the outermost floor, where half the screen is black.
                Prefer(h => HexLattice.Disc(h, 4).All(Ground));
            }
            MapScenePainter.HexCenter(near, out float cx, out float cy);
            float Far(int h)
            {
                MapScenePainter.HexCenter(h, out float x, out float y);
                return (x - cx) * (x - cx) + (y - cy) * (y - cy) * 1.78f;
            }
            List<int> nearest = free.OrderBy(Far).ToList();
            if (nearest.Count == 0) return -1;
            if (cover == null) return nearest[0];
            foreach (int h in nearest) if (!cover.Hides(h)) return h;
            return nearest[0];
        }

        /// <summary>How well a start on this hex gets off the map: 2 when it reaches the exit grids, 1 for only another way, 0 for none.</summary>
        private static int WaysOut(FalloutMap map, ProtoDatabase db, int level, int hex, int mapNumber)
        {
            int tile = map.EnteringTile, was = map.EnteringElevation;
            map.EnteringTile = hex;
            map.EnteringElevation = level;
            MapReach.Result walk = MapReach.Check(map, db);
            int ways = MapWays.Find(map, db, 0, mapNumber).OutReached == 0 ? 0 : walk.Exits > 0 && walk.ExitsReached == 0 ? 1 : 2;
            map.EnteringTile = tile;
            map.EnteringElevation = was;
            return ways;
        }

        /// <summary>A floor the player sees: a tile, and not one with the hidden flag, as at the rim of many maps.</summary>
        public static bool HasFloor(FalloutMap map, int level, int hex)
        {
            return hex >= 0 && hex < MapConstants.HexCount && map.HasElevation(level) && (map.Tiles[level][CaveBrush.SquareOf(hex)] & 0x0FFF) > MapConstants.NoTile && (map.Tiles[level][CaveBrush.SquareOf(hex)] & 0x1000) == 0;
        }
    }
}
