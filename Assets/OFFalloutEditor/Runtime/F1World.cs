using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>
    /// Fallout 1 keeps its world map places inside the program, so they cannot be edited. This read-only list reads the map names
    /// that text/english/game/map.msg holds by number, so map makers can see the places and open a map to plan entrances.
    /// </summary>
    public static class F1World
    {
        public sealed class Place
        {
            public int Number;
            public string Map = "";
        }

        public static List<Place> Places(GameFileSystem fs)
        {
            var list = new List<Place>();
            if (fs == null) return list;
            byte[] data = fs.ReadFile("text/english/game/map.msg");
            if (data == null) return list;
            string text = Encoding.GetEncoding(28591).GetString(data);
            foreach (Match m in Regex.Matches(text, @"\{\s*(\d+)\s*\}\s*\{[^}]*\}\s*\{\s*([^}]+?)\s*\}"))
            {
                string name = m.Groups[2].Value.Trim();
                if (!name.EndsWith(".MAP", StringComparison.OrdinalIgnoreCase)) continue;
                if (!int.TryParse(m.Groups[1].Value, out int n)) continue;
                list.Add(new Place { Number = n, Map = name.ToUpperInvariant() });
            }
            return list.OrderBy(p => p.Number).ToList();
        }
    }
}
