using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Finds the map file for a map number, as exit grids store it.</summary>
    public sealed class MapIndexLookup
    {
        private readonly Dictionary<int, string> files = new Dictionary<int, string>();

        public int Count { get { return files.Count; } }

        public static MapIndexLookup Build(GameFileSystem vfs)
        {
            var lookup = new MapIndexLookup();
            var known = new HashSet<string>(vfs.ListMapNames(), StringComparer.OrdinalIgnoreCase);
            // Fallout 2 lists its maps in data\maps.txt: [Map 000] ... map_name=ARTEMPLE.
            byte[] list = vfs.ReadFile("data/maps.txt");
            if (list != null)
            {
                int current = -1;
                foreach (string raw in Encoding.GetEncoding(28591).GetString(list).Split('\n'))
                {
                    string line = raw.Split(';')[0].Trim();
                    if (line.StartsWith("[Map ", StringComparison.OrdinalIgnoreCase) && line.EndsWith("]"))
                        current = int.TryParse(line.Substring(5, line.Length - 6).Trim(), out int n) ? n : -1;
                    else if (current >= 0 && line.StartsWith("map_name", StringComparison.OrdinalIgnoreCase) && line.Contains("="))
                    {
                        string file = line.Substring(line.IndexOf('=') + 1).Trim().ToUpperInvariant() + ".MAP";
                        if (known.Contains(file)) lookup.files[current] = file;
                    }
                }
            }
            // Otherwise (Fallout 1, mods): every map header holds its own number.
            foreach (string name in known)
            {
                byte[] data;
                try { data = vfs.ReadMapForEdit(name); } catch (Exception) { continue; }
                if (data == null || data.Length < 0x34) continue;
                int index = (data[0x30] << 24) | (data[0x31] << 16) | (data[0x32] << 8) | data[0x33];
                if (index >= 0 && !lookup.files.ContainsKey(index)) lookup.files[index] = name.ToUpperInvariant();
            }
            return lookup;
        }

        public string FileFor(int index)
        {
            return files.TryGetValue(index, out string file) ? file : null;
        }
    }
}
