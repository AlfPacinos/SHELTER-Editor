using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The other settings of a map in data\maps.txt.</summary>
    public sealed partial class MapMusic
    {
        /// <summary>The name encounters and entrances use for the map; empty when it is not in the list.</summary>
        public string LookupOf(string map) { return Get(map, "lookup_name"); }

        public string Get(string map, string key)
        {
            if (!Find(map, out var e)) return "";
            int at = Last(e.first, e.end, key);
            return at >= 0 && Setting(lines[at], key, out string value) ? value : "";
        }

        /// <summary>Sets one setting of a map; null takes it away.</summary>
        public void Put(string map, string key, string value)
        {
            if (!Find(map, out var e)) return;
            int at = Last(e.first, e.end, key), where = at;
            for (; at >= 0; at = Last(e.first, --e.end, key)) { lines.RemoveAt(at); where = at; }
            if (value == null) return;
            if (where < 0) for (where = e.end; where > e.first && Bare(lines[where - 1]).Length == 0;) where--;
            lines.Insert(where, key + "=" + value);
        }

        /// <summary>The hexes where the game may put the player in an encounter on this map.</summary>
        public List<(int level, int tile)> Starts(string map)
        {
            var list = new List<(int, int)>();
            for (int i = 0; ; i++)
            {
                string[] parts = Get(map, "random_start_point_" + i).Split(',');
                if (parts.Length != 2 || !int.TryParse(parts[0].Split(':').Last(), out int level) || !int.TryParse(parts[1].Split(':').Last(), out int tile)) return list;
                list.Add((level, tile));
            }
        }

        public void PutStarts(string map, int level, IList<int> tiles)
        {
            for (int i = Starts(map).Count; i > tiles.Count; i--) Put(map, "random_start_point_" + (i - 1), null);
            for (int i = 0; i < tiles.Count; i++) Put(map, "random_start_point_" + i, "elev:" + level + ", tile_num:" + tiles[i]);
        }
    }
}
