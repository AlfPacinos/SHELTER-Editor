using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    public static partial class EncounterMaps
    {
        /// <summary>The game has room for this many maps of one terrain.</summary>
        public const int MostMaps = 20;
        private const int MostStarts = 6, StartsApart = 12;
        public const string World = "data/worldmap.txt";

        /// <summary>Good hexes for the player: open ground they can leave from, with room for the party, apart from each other.</summary>
        public static List<int> GoodStarts(FalloutMap map, ProtoDatabase db, IEnumerable<int> wished)
        {
            HashSet<int> blocked = CaveCheck.Blocked(map, map.EnteringElevation, db), walk = CaveCheck.Walk(map.EnteringTile, blocked);
            var exits = new HashSet<int>(map.Objects[map.EnteringElevation].Where(o => PidUtil.IsExitGrid(o.Pid)).Select(o => o.Tile));
            var good = new List<int> { map.EnteringTile };
            foreach (int h in wished)
            {
                if (good.Count == MostStarts) break;
                if (!walk.Contains(h) || HexLattice.Disc(h, 2).Any(n => blocked.Contains(n) || exits.Contains(n))) continue;
                if (good.All(g => Math.Abs(BuildingGeometry.Hx(g) - BuildingGeometry.Hx(h)) + Math.Abs(BuildingGeometry.Hy(g) - BuildingGeometry.Hy(h)) >= StartsApart)) good.Add(h);
            }
            return good;
        }

        /// <summary>
        /// Gives a map the settings of an encounter in maps.txt: not saved, no resting, music and sounds of the terrain, and the
        /// hexes where the player can appear. A map that is not there yet comes at the end. Returns its number and its name there.
        /// </summary>
        public static (int number, string look) Prepare(GameFileSystem fs, FalloutMap map, ProtoDatabase db, string terrain)
        {
            MapMusic list = MapMusic.Load(fs);
            if (list == null) throw new InvalidOperationException("This game has no maps.txt.");
            List<string> same = Find(fs).Where(m => m.terrain.Equals(terrain, StringComparison.OrdinalIgnoreCase)).Select(m => m.map).ToList();
            int number = list.IndexOf(map.Name);
            if (number < 0) number = list.Add(map.Name);
            string like = same.FirstOrDefault() ?? "";
            if (list.Of(map.Name).Length == 0) list.Set(map.Name, list.Of(like));
            string sounds = list.Get(like, "ambient_sfx");
            if (sounds.Length > 0 && list.Get(map.Name, "ambient_sfx").Length == 0) list.Put(map.Name, "ambient_sfx", sounds);
            list.Put(map.Name, "saved", "No");
            list.Put(map.Name, "dead_bodies_age", "No");
            list.Put(map.Name, "can_rest_here", "No,No,No");
            list.PutStarts(map.Name, map.EnteringElevation, GoodStarts(map, db, same.SelectMany(m => list.Starts(m)).Select(s => s.tile).Distinct()));
            // maps.txt first: a name in worldmap.txt that maps.txt does not know stops the game at its start.
            GameList.Write(fs, MapMusic.ListPath, Latin.GetBytes(list.Text), true, false);
            return (number, list.LookupOf(map.Name));
        }

        /// <summary>Puts a map in the list of random encounters of a terrain. Returns the number of the map.</summary>
        public static int Join(GameFileSystem fs, FalloutMap map, ProtoDatabase db, string terrain)
        {
            byte[] data = fs.ReadFile(World);
            if (data == null) throw new InvalidOperationException("This game has no worldmap.txt.");
            List<string> same = Find(fs).Where(m => m.terrain.Equals(terrain, StringComparison.OrdinalIgnoreCase)).Select(m => m.map).ToList();
            if (same.Contains(Path.GetFileNameWithoutExtension(map.Name).ToUpperInvariant())) throw new InvalidOperationException(map.Name + " is in this list already.");
            if (same.Count >= MostMaps) throw new InvalidOperationException("The game has room for " + MostMaps + " maps of one terrain, and all are taken.");
            (int number, string look) = Prepare(fs, map, db, terrain);
            GameList.Write(fs, World, Latin.GetBytes(Added(Latin.GetString(data), terrain, look)), true, false);
            return number;
        }

        /// <summary>Takes a map out of the random encounters again. It stays in maps.txt, so numbers of other maps do not move.</summary>
        public static void Leave(GameFileSystem fs, string map)
        {
            MapMusic list = MapMusic.Load(fs);
            byte[] data = fs.ReadFile(World);
            if (list == null || data == null) return;
            GameList.Write(fs, World, Latin.GetBytes(Removed(Latin.GetString(data), list.LookupOf(map))), true, false);
        }

        private static string End(string text) { return text.Contains("\r\n") ? "\r\n" : "\n"; }

        /// <summary>The first and the last line of each list of random maps, with its terrain.</summary>
        private static IEnumerable<(string terrain, int first, int end)> Sections(List<string> lines)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                string head = lines[i].Split(';')[0].Trim();
                if (!head.StartsWith("[" + Start, StringComparison.OrdinalIgnoreCase)) continue;
                int end = i + 1;
                while (end < lines.Count && !lines[end].TrimStart().StartsWith("[")) end++;
                yield return (head.Trim('[', ']').Substring(Start.Length).Trim(), i + 1, end);
            }
        }

        private static bool IsMap(string line, out string look)
        {
            string bare = line.Split(';')[0].Trim();
            int at = bare.IndexOf('=');
            look = at > 0 ? bare.Substring(at + 1).Trim() : "";
            return at > 0 && bare.StartsWith("map_", StringComparison.OrdinalIgnoreCase);
        }

        public static string Added(string text, string terrain, string look)
        {
            List<string> lines = text.Replace("\r\n", "\n").Split('\n').ToList();
            foreach (var s in Sections(lines).ToList())
            {
                if (!s.terrain.Equals(terrain, StringComparison.OrdinalIgnoreCase)) continue;
                List<int> maps = Enumerable.Range(s.first, s.end - s.first).Where(i => IsMap(lines[i], out _)).ToList();
                lines.Insert(maps.Count == 0 ? s.first : maps[maps.Count - 1] + 1, "map_" + maps.Count.ToString("00") + "=" + look);
                return string.Join(End(text), lines);
            }
            throw new InvalidOperationException("worldmap.txt has no list of random maps for " + terrain + ".");
        }

        /// <summary>The game counts the maps from 0 and stops at a gap, so the rest gets new numbers.</summary>
        public static string Removed(string text, string look)
        {
            List<string> lines = text.Replace("\r\n", "\n").Split('\n').ToList();
            foreach (var s in Sections(lines).Reverse().ToList())
            {
                int n = 0;
                var gone = new List<int>();
                for (int i = s.first; i < s.end; i++)
                {
                    if (!IsMap(lines[i], out string at)) continue;
                    if (at.Equals(look, StringComparison.OrdinalIgnoreCase)) gone.Add(i);
                    else if (gone.Count > 0) lines[i] = "map_" + n.ToString("00") + lines[i].Substring(lines[i].IndexOf('='));
                    if (gone.Count == 0 || gone[gone.Count - 1] != i) n++;
                }
                for (int k = gone.Count - 1; k >= 0; k--) lines.RemoveAt(gone[k]);
            }
            return string.Join(End(text), lines);
        }
    }
}
