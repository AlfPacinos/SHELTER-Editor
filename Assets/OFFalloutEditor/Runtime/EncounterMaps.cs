using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>The maps the game picks for random encounters, by terrain, from worldmap.txt and maps.txt.</summary>
    public static partial class EncounterMaps
    {
        private static readonly Encoding Latin = Encoding.GetEncoding(28591);

        private const string Start = "random maps:";

        /// <summary>Terrain and map name without its ending, in the order of the game.</summary>
        public static List<(string terrain, string map)> Find(GameFileSystem fs)
        {
            var list = new List<(string, string)>();
            byte[] world = fs.ReadFile("data/worldmap.txt"), maps = fs.ReadFile("data/maps.txt");
            if (world == null || maps == null) return list;
            var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string look = "", section = "";
            foreach ((string key, string value, string _) in Lines(Latin.GetString(maps)))
            {
                if (key == "lookup_name") look = value;
                else if (key == "map_name" && look.Length > 0) files[look] = value.ToUpperInvariant();
            }
            foreach ((string key, string value, string head) in Lines(Latin.GetString(world)))
            {
                if (head != null) { section = head; continue; }
                if (!section.StartsWith(Start, StringComparison.OrdinalIgnoreCase) || !key.StartsWith("map_")) continue;
                if (files.TryGetValue(value, out string file)) list.Add((section.Substring(Start.Length).Trim(), file));
            }
            return list.Distinct().ToList();
        }

        private static IEnumerable<(string key, string value, string section)> Lines(string text)
        {
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Split(';')[0].Trim();
                if (line.StartsWith("[")) { yield return ("", "", line.Trim('[', ']').Trim()); continue; }
                int at = line.IndexOf('=');
                if (at > 0) yield return (line.Substring(0, at).Trim().ToLowerInvariant(), line.Substring(at + 1).Trim(), null);
            }
        }
    }
}
