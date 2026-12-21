using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>One way into a location: a spot on the town map and the map, elevation, hex and facing it starts on.</summary>
    public sealed class WorldEntrance
    {
        public bool On = true;
        public int TownX = -1, TownY = -1;
        public string Map = "";
        public int Elevation = -1, Tile = -1, Rotation = 0;
        /// <summary>The N of entrance_N in city.txt; -1 for a new entrance (gets a free number on save).</summary>
        public int Slot = -1;
    }

    /// <summary>One location of the Fallout 2 world map ([Area NN] in data\city.txt).</summary>
    public sealed class WorldLocation
    {
        public string Name = "";
        public int X, Y;
        public bool StartOn = true;
        public string Size = "Small";
        /// <summary>"On", "Off" or empty (the line is left out).</summary>
        public string LockState = "";
        public int TownmapArt = -1, TownmapLabelArt = -1;
        public readonly List<WorldEntrance> Entrances = new List<WorldEntrance>();
        /// <summary>The NN of [Area NN]; -1 for a new location (gets the next free number on save).</summary>
        public int AreaNumber = -1;
        /// <summary>key=value lines the editor does not know; written back unchanged.</summary>
        public readonly List<string> OtherLines = new List<string>();

        public int Radius { get { return Size == "Large" ? 30 : Size == "Medium" ? 20 : 12; } }

        public WorldLocation Clone()
        {
            var c = new WorldLocation { Name = Name, X = X, Y = Y, StartOn = StartOn, Size = Size, LockState = LockState, TownmapArt = TownmapArt, TownmapLabelArt = TownmapLabelArt, AreaNumber = AreaNumber };
            foreach (WorldEntrance e in Entrances)
                c.Entrances.Add(new WorldEntrance { On = e.On, TownX = e.TownX, TownY = e.TownY, Map = e.Map, Elevation = e.Elevation, Tile = e.Tile, Rotation = e.Rotation, Slot = e.Slot });
            c.OtherLines.AddRange(OtherLines);
            return c;
        }

        /// <summary>Everything the editor can change, as one line: two equal lines mean nothing changed.</summary>
        public string Signature()
        {
            return string.Join("|", Name, X, Y, StartOn, Size, LockState, TownmapArt, TownmapLabelArt, AreaNumber) + "#"
                + string.Join(";", Entrances.Select(e => string.Join(",", e.On, e.TownX, e.TownY, e.Map, e.Elevation, e.Tile, e.Rotation, e.Slot)));
        }
    }

    /// <summary>A map of data\maps.txt: its number, the name entrances use and its file.</summary>
    public sealed class WorldMapEntry
    {
        public int Index;
        public string LookupName, File;
    }

    /// <summary>The world map's locations and the map list they point to.</summary>
    public sealed class WorldLocations
    {
        public const string CityPath = "data/city.txt", MapsPath = "data/maps.txt";
        public static readonly string[] Sizes = { "Small", "Medium", "Large" };

        public readonly List<WorldLocation> Locations = new List<WorldLocation>();
        public readonly List<WorldMapEntry> Maps = new List<WorldMapEntry>();
        /// <summary>How many locations the game data had; scripts refer to these by number.</summary>
        public int OriginalCount;

        public static WorldLocations Load(GameFileSystem vfs)
        {
            var w = new WorldLocations();
            w.ReadMaps(Text(vfs.ReadFile(MapsPath)));
            w.ReadCities(Text(vfs.ReadFile(CityPath)));
            w.OriginalCount = w.Locations.Count;
            return w;
        }

        private static string Text(byte[] data) { return data == null ? "" : Encoding.GetEncoding(28591).GetString(data); }

        /// <summary>key is lower case; line is the whole key=value line without its comment.</summary>
        private static IEnumerable<(string section, string key, string value, string line)> Ini(string text)
        {
            string section = null;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Split(';')[0].Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("[") && line.EndsWith("]")) { section = line.Substring(1, line.Length - 2).Trim(); continue; }
                int eq = line.IndexOf('=');
                if (section != null && eq > 0) yield return (section, line.Substring(0, eq).Trim().ToLowerInvariant(), line.Substring(eq + 1).Trim(), line);
            }
        }

        private void ReadMaps(string text)
        {
            var byIndex = new Dictionary<int, WorldMapEntry>();
            foreach (var (section, key, value, _) in Ini(text))
            {
                if (!section.StartsWith("Map ", StringComparison.OrdinalIgnoreCase) || !int.TryParse(section.Substring(4), out int index)) continue;
                if (!byIndex.TryGetValue(index, out var entry)) byIndex[index] = entry = new WorldMapEntry { Index = index };
                if (key == "lookup_name") entry.LookupName = value;
                else if (key == "map_name") entry.File = value.ToUpperInvariant() + ".MAP";
            }
            Maps.AddRange(byIndex.Values.Where(m => !string.IsNullOrEmpty(m.LookupName)).OrderBy(m => m.Index));
        }

        private void ReadCities(string text)
        {
            var byIndex = new SortedDictionary<int, WorldLocation>();
            foreach (var (section, key, value, line) in Ini(text))
            {
                if (!section.StartsWith("Area ", StringComparison.OrdinalIgnoreCase) || !int.TryParse(section.Substring(5), out int index)) continue;
                if (!byIndex.TryGetValue(index, out var loc)) byIndex[index] = loc = new WorldLocation { AreaNumber = index };
                string[] parts = value.Split(',').Select(p => p.Trim()).ToArray();
                switch (key)
                {
                    case "area_name": loc.Name = value; break;
                    case "world_pos": loc.X = Int(parts, 0); loc.Y = Int(parts, 1); break;
                    case "start_state": loc.StartOn = value.Equals("On", StringComparison.OrdinalIgnoreCase); break;
                    case "size": loc.Size = Sizes.FirstOrDefault(s => s.Equals(value, StringComparison.OrdinalIgnoreCase)) ?? "Small"; break;
                    case "lock_state": loc.LockState = value.Equals("On", StringComparison.OrdinalIgnoreCase) ? "On" : "Off"; break;
                    case "townmap_art_idx": loc.TownmapArt = Int(parts, 0); break;
                    case "townmap_label_art_idx": loc.TownmapLabelArt = Int(parts, 0); break;
                    default:
                        if (key.StartsWith("entrance_") && int.TryParse(key.Substring(9), out int n) && n >= 0 && n < 100 && parts.Length >= 7)
                        {
                            while (loc.Entrances.Count <= n) loc.Entrances.Add(null);
                            loc.Entrances[n] = new WorldEntrance
                            {
                                On = parts[0].Equals("On", StringComparison.OrdinalIgnoreCase),
                                TownX = Int(parts, 1), TownY = Int(parts, 2), Map = parts[3],
                                Elevation = Int(parts, 4), Tile = Int(parts, 5), Rotation = Int(parts, 6), Slot = n
                            };
                        }
                        else loc.OtherLines.Add(line);
                        break;
                }
            }
            foreach (var loc in byIndex.Values)
            {
                loc.Entrances.RemoveAll(e => e == null);
                Locations.Add(loc);
            }
        }

        private static int Int(string[] parts, int i)
        {
            return i < parts.Length && int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : -1;
        }

        public WorldMapEntry MapByName(string lookupName)
        {
            return Maps.FirstOrDefault(m => m.LookupName.Equals(lookupName ?? "", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Problems the game would not accept.</summary>
        public List<string> Validate()
        {
            var issues = new List<string>();
            for (int i = 0; i < Locations.Count; i++)
            {
                WorldLocation l = Locations[i];
                string who = (l.AreaNumber >= 0 ? "Location " + l.AreaNumber : "New location") + " (" + l.Name + ")";
                if (string.IsNullOrWhiteSpace(l.Name)) issues.Add(who + " has no name.");
                if (l.Entrances.Count == 0) issues.Add(who + " has no entrance.");
                if (l.Entrances.Count > 10) issues.Add(who + " has more than 10 entrances.");
                if (l.Entrances.Any(e => e.Slot > 9)) issues.Add(who + " has an entrance number above 9. The game reads only entrances 0 to 9.");
                foreach (WorldEntrance e in l.Entrances)
                    if (MapByName(e.Map) == null) issues.Add(who + ": entrance map \"" + e.Map + "\" is not in data\\maps.txt.");
                if (l.Name.Contains(";") || l.Entrances.Any(e => e.Map.Contains(",") || e.Map.Contains(";"))) issues.Add(who + ": names cannot contain ; or ,");
            }
            return issues;
        }

        /// <summary>Gives new locations the numbers after the highest one, and new entrances the lowest free slots.</summary>
        private void NumberNewItems()
        {
            int next = Locations.Count == 0 ? 0 : Math.Max(0, Locations.Max(l => l.AreaNumber) + 1);
            foreach (WorldLocation l in Locations)
            {
                if (l.AreaNumber < 0) l.AreaNumber = next++;
                var used = new HashSet<int>(l.Entrances.Where(e => e.Slot >= 0).Select(e => e.Slot));
                int slot = 0;
                foreach (WorldEntrance e in l.Entrances)
                {
                    if (e.Slot >= 0) continue;
                    while (used.Contains(slot)) slot++;
                    e.Slot = slot;
                    used.Add(slot);
                }
            }
        }

        public string Write()
        {
            NumberNewItems();
            var sb = new StringBuilder();
            sb.Append(";\r\n; City datafile for the world map, written by S.H.E.L.T.E.R..\r\n");
            sb.Append("; Scripts refer to areas by number: keep the numbers.\r\n;\r\n\r\n");
            for (int i = 0; i < Locations.Count; i++)
            {
                WorldLocation l = Locations[i];
                sb.Append("[Area ").Append(l.AreaNumber.ToString("00")).Append("]\r\n");
                sb.Append("area_name=").Append(l.Name.Trim()).Append("\r\n");
                sb.Append("world_pos=").Append(l.X).Append(',').Append(l.Y).Append("\r\n");
                sb.Append("start_state=").Append(l.StartOn ? "On" : "Off").Append("\r\n");
                if (l.LockState.Length > 0) sb.Append("lock_state=").Append(l.LockState).Append("\r\n");
                sb.Append("size=").Append(l.Size).Append("\r\n");
                sb.Append("townmap_art_idx=").Append(l.TownmapArt).Append("\r\n");
                sb.Append("townmap_label_art_idx=").Append(l.TownmapLabelArt).Append("\r\n");
                foreach (string other in l.OtherLines) sb.Append(other).Append("\r\n");
                foreach (WorldEntrance e in l.Entrances.OrderBy(x => x.Slot))
                {
                    sb.Append("entrance_").Append(e.Slot).Append('=').Append(e.On ? "On" : "Off").Append(',').Append(e.TownX).Append(',').Append(e.TownY)
                      .Append(',').Append(e.Map.Trim()).Append(',').Append(e.Elevation).Append(',').Append(e.Tile).Append(',').Append(e.Rotation).Append("\r\n");
                }
                sb.Append("\r\n");
            }
            return sb.ToString();
        }
    }
}
