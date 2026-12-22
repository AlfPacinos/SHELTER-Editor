using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The ways out of a map. It walks from the player start through doors, and on over the ladders and stairs that lead to other
    /// places of the same map. A script can also move the player: that is not seen here.
    /// </summary>
    public sealed class MapWays
    {
        /// <summary>Things that lead off this map, and those of them the player can walk to.</summary>
        public int Out, OutReached;
        /// <summary>Exit grids, ladders and stairs with no place to go to, or with one that does not exist.</summary>
        public readonly List<MapObject> Nowhere = new List<MapObject>();

        private sealed class Way { public MapObject From; public bool Leaves; public int Tile = -1, Level; }

        /// <summary>maps is how many maps the game's list has, 0 when that is not known; own is this map's number there, or -1.</summary>
        public static MapWays Find(FalloutMap map, ProtoDatabase db, int maps, int own)
        {
            var found = new MapWays();
            if (db == null) return found;
            var ways = new List<Way>();
            for (int e = 0; e < MapConstants.ElevationCount; e++)
                foreach (MapObject o in map.Objects[e])
                {
                    if (o.Tile < 0 || o.Tile >= MapConstants.HexCount) continue;
                    Way w = Read(map, db, maps, own, o, out bool nowhere);
                    if (nowhere) found.Nowhere.Add(o);
                    if (w != null) ways.Add(w);
                }
            found.Out = ways.Count(w => w.Leaves);
            var areas = new HexAreas[MapConstants.ElevationCount];
            for (int e = 0; e < areas.Length; e++)
            {
                if (!map.HasElevation(e)) continue;
                HashSet<int> blocked = CaveCheck.Blocked(map, e, db);
                foreach (MapObject o in map.Objects[e]) if (BuildingTemplate.IsDoor(db, o.Pid)) blocked.Remove(o.Tile);
                areas[e] = new HexAreas(blocked);
            }
            var reached = new HashSet<(int, int)>();
            void Enter(int level, int tile)
            {
                if (level < 0 || level >= areas.Length || areas[level] == null || tile < 0 || tile >= MapConstants.HexCount) return;
                foreach (int a in areas[level].Touching(tile)) reached.Add((level, a));
            }
            Enter(map.EnteringElevation, map.EnteringTile);
            int before;
            do
            {
                before = reached.Count;
                found.OutReached = 0;
                foreach (Way w in ways)
                {
                    int level = w.From.Elevation;
                    if (level < 0 || level >= areas.Length || areas[level] == null || !areas[level].Touching(w.From.Tile).Any(a => reached.Contains((level, a)))) continue;
                    if (w.Leaves) found.OutReached++; else Enter(w.Level, w.Tile);
                }
            } while (reached.Count > before);
            return found;
        }

        private static Way Read(FalloutMap map, ProtoDatabase db, int maps, int own, MapObject o, out bool nowhere)
        {
            nowhere = false;
            // The game takes the number of a map from its name in the list, not from the map file.
            bool Here(int number) { return number >= 0 && number == (own >= 0 ? own : map.MapIndex); }
            bool Known(int number) { return maps == 0 || number < maps || Here(number); }
            if (PidUtil.IsExitGrid(o.Pid))
            {
                if (o.Data == null || o.Data.Length < 5) return null;
                int to = o.Data[1], tile = o.Data[2], level = o.Data[3];
                // The game reads 0 as the world map too; below 0 is the world map or the town map.
                if (to <= 0) return new Way { From = o, Leaves = true };
                if (Here(to) && tile >= 0) { nowhere = tile >= MapConstants.HexCount || !map.HasElevation(level); return nowhere ? null : new Way { From = o, Tile = tile, Level = level }; }
                nowhere = !Known(to);
                return nowhere ? null : new Way { From = o, Leaves = true };
            }
            if (o.ObjectType != ObjectType.Scenery || !db.TryGet(o.Pid, out ProtoInfo p) || !p.Subtype.HasValue || p.Subtype.Value < 1 || p.Subtype.Value > 4) return null;
            if (p.Subtype.Value == 2) return new Way { From = o, Leaves = true }; // an elevator: the game keeps where it goes
            string[] labels = ObjectLayouts.Labels(o.Pid, p.Subtype, map.Version);
            int placeAt = System.Array.IndexOf(labels, "Destination built tile"), mapAt = System.Array.IndexOf(labels, "Destination map");
            if (o.Data == null || o.Data.Length <= placeAt || o.Data.Length <= mapAt) return null;
            int place = o.Data[placeAt], number = mapAt < 0 ? 0 : o.Data[mapAt];
            if (place == -1) { nowhere = true; return null; }
            int hex = place & 0x03FFFFFF, at = (place >> 29) & 7;
            // For a ladder a number below 0 is the world map; for stairs it is this map.
            if ((number > 0 || (number < 0 && p.Subtype.Value > 2)) && !Here(number)) { nowhere = !Known(number); return nowhere ? null : new Way { From = o, Leaves = true }; }
            nowhere = hex >= MapConstants.HexCount || !map.HasElevation(at);
            return nowhere ? null : new Way { From = o, Tile = hex, Level = at };
        }
    }
}
