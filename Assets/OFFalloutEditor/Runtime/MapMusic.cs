using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// The music of a map. Fallout 2 does not keep it in the map file: the game looks for the map's name in data\maps.txt and
    /// plays the "music=" of that entry. Only the lines that change are touched, so comments and other settings stay.
    /// </summary>
    public sealed partial class MapMusic
    {
        public const string ListPath = "data/maps.txt";
        private readonly List<string> lines;
        private readonly string newLine;

        public MapMusic(string text)
        {
            newLine = text.Contains("\r\n") || !text.Contains("\n") ? "\r\n" : "\n";
            lines = text.Replace("\r\n", "\n").Split('\n').ToList();
        }

        public static MapMusic Load(GameFileSystem fs)
        {
            byte[] data = fs == null ? null : fs.ReadFile(ListPath);
            return data == null ? null : new MapMusic(Encoding.GetEncoding(28591).GetString(data));
        }

        public string Text { get { return string.Join(newLine, lines); } }

        private static string Bare(string line) { return line.Split(';')[0].Trim(); }
        private static string NameOnly(string map) { return Path.GetFileNameWithoutExtension((map ?? "").Trim()); }

        private static bool Setting(string line, string key, out string value)
        {
            value = "";
            string bare = Bare(line);
            int eq = bare.IndexOf('=');
            if (eq <= 0 || !bare.Substring(0, eq).Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) return false;
            value = bare.Substring(eq + 1).Trim();
            return true;
        }

        /// <summary>The entries the game reads: numbered without a gap from 0, each with a lookup name. first and end are lines.</summary>
        private List<(int index, int first, int end)> Entries()
        {
            var at = new Dictionary<int, (int, int)>();
            for (int i = 0; i < lines.Count; i++)
            {
                string bare = Bare(lines[i]);
                if (!bare.StartsWith("[Map ", StringComparison.OrdinalIgnoreCase) || !bare.EndsWith("]") || !int.TryParse(bare.Substring(5, bare.Length - 6), out int n)) continue;
                int end = i + 1;
                while (end < lines.Count && !Bare(lines[end]).StartsWith("[")) end++;
                if (!at.ContainsKey(n)) at[n] = (i + 1, end);
            }
            var list = new List<(int, int, int)>();
            for (int n = 0; at.TryGetValue(n, out var e) && Last(e.Item1, e.Item2, "lookup_name") >= 0; n++) list.Add((n, e.Item1, e.Item2));
            return list;
        }

        /// <summary>The line of a setting. The game keeps the last one when there are more.</summary>
        private int Last(int first, int end, string key)
        {
            for (int i = end - 1; i >= first; i--) if (Setting(lines[i], key, out _)) return i;
            return -1;
        }

        private bool Find(string map, out (int index, int first, int end) found)
        {
            foreach (var e in Entries())
            {
                int at = Last(e.first, e.end, "map_name");
                if (at < 0 || !Setting(lines[at], "map_name", out string name) || !name.Equals(NameOnly(map), StringComparison.OrdinalIgnoreCase)) continue;
                found = e;
                return true;
            }
            found = (-1, -1, -1);
            return false;
        }

        /// <summary>Number and name (without ending) of every map in the list.</summary>
        public IEnumerable<(int index, string name)> Maps()
        {
            foreach (var e in Entries())
            {
                int at = Last(e.first, e.end, "map_name");
                if (at >= 0 && Setting(lines[at], "map_name", out string name) && name.Length > 0) yield return (e.index, name);
            }
        }

        /// <summary>The map's number in the list, or -1 when the game does not know the map.</summary>
        public int IndexOf(string map) { return Find(map, out var e) ? e.index : -1; }

        /// <summary>How many maps the game reads from the list.</summary>
        public int Count { get { return Entries().Count; } }

        /// <summary>The music file without its ending; empty for none.</summary>
        public string Of(string map)
        {
            if (!Find(map, out var e)) return "";
            int at = Last(e.first, e.end, "music");
            return at >= 0 && Setting(lines[at], "music", out string music) ? music : "";
        }

        /// <summary>Sets the music of a map in the list; empty takes it away.</summary>
        public bool Set(string map, string music)
        {
            if (!Find(map, out var e)) return false;
            int at = Last(e.first, e.end, "music");
            if (music.Length == 0)
            {
                for (; at >= 0; at = Last(e.first, --e.end, "music")) lines.RemoveAt(at);
                return true;
            }
            if (at < 0) { lines.Insert(Last(e.first, e.end, "map_name") + 1, "music=" + music); return true; }
            int comment = lines[at].IndexOf(';');
            lines[at] = "music=" + music + (comment >= 0 ? "  " + lines[at].Substring(comment) : "");
            return true;
        }

        /// <summary>Puts a new map at the end of the list. Returns its number.</summary>
        public int Add(string map)
        {
            var entries = Entries();
            int n = entries.Count, at = entries.Count == 0 ? lines.Count : entries[n - 1].end;
            string name = NameOnly(map).ToLowerInvariant();
            while (at > 0 && lines[at - 1].Trim().Length == 0) at--;
            lines.InsertRange(at, new[] { "", "[Map " + n.ToString("000") + "]", "lookup_name=" + name, "map_name=" + name, "saved=Yes", "dead_bodies_age=Yes", "can_rest_here=Yes,Yes,Yes", "" });
            return n;
        }

        /// <summary>Every music name the list uses.</summary>
        public IEnumerable<string> Used()
        {
            foreach (var e in Entries())
            {
                int at = Last(e.first, e.end, "music");
                if (at >= 0 && Setting(lines[at], "music", out string music) && music.Length > 0) yield return music.ToLowerInvariant();
            }
        }

        /// <summary>The folders the game looks in for music; not all of them need to exist.</summary>
        public static List<string> Folders(string gameFolder)
        {
            var folders = new List<string>();
            string cfg = Path.Combine(gameFolder, "fallout2.cfg");
            if (File.Exists(cfg))
                foreach (string line in File.ReadAllLines(cfg))
                    if (Setting(line, "music_path1", out string path) || Setting(line, "music_path2", out path)) folders.Add(path);
            folders.Add("data\\sound\\music");
            folders.Add("sound\\music");
            var full = new List<string>();
            foreach (string folder in folders)
                try { full.Add(Path.Combine(gameFolder, folder.Trim().TrimEnd('\\', '/'))); } catch (ArgumentException ex) { Debug.LogWarning(ex.Message); }
            return full;
        }

        /// <summary>The music files (.acm) in the two folders the game looks in, without their ending.</summary>
        public static HashSet<string> Files(string gameFolder) { return Files(Folders(gameFolder)); }

        public static HashSet<string> Files(IEnumerable<string> folders)
        {
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string full in folders)
            {
                if (!Directory.Exists(full)) continue;
                foreach (string file in Directory.GetFiles(full, "*.acm")) found.Add(Path.GetFileNameWithoutExtension(file).ToLowerInvariant());
            }
            return found;
        }
    }
}
