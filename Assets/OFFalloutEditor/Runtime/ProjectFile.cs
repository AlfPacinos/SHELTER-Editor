using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>A total-conversion project: its own folder plus a list of source game folders.</summary>
    public static class ProjectFile
    {
        public const string FileName = "project.sources";
        public static readonly string[] Categories = { "maps", "art", "scripts", "sounds", "other" };
        /// <summary>The filter of a source that gives nothing. An empty filter means that it gives everything.</summary>
        public const string Nothing = "none";

        public static HashSet<string> Allowed(string filter)
        {
            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(filter)) allowed.UnionWith(Categories);
            else foreach (string part in filter.Split(',')) if (Categories.Contains(part.Trim(), StringComparer.OrdinalIgnoreCase)) allowed.Add(part.Trim());
            return allowed;
        }

        public static string FilterText(HashSet<string> allowed)
        {
            string[] on = Categories.Where(allowed.Contains).ToArray();
            return on.Length == Categories.Length ? "" : on.Length == 0 ? Nothing : string.Join(",", on);
        }

        public static bool IsProjectFolder(string folder)
        {
            return !string.IsNullOrEmpty(folder) && Directory.Exists(folder) && File.Exists(Path.Combine(folder, FileName));
        }

        public static string ReadName(string folder)
        {
            string path = Path.Combine(folder, FileName);
            if (!File.Exists(path)) return Path.GetFileName(folder);
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.StartsWith("name=", StringComparison.OrdinalIgnoreCase)) return line.Substring(5).Trim();
            }
            return Path.GetFileName(folder);
        }

        /// <summary>Enabled source folders, in priority order.</summary>
        public static List<string> ReadSources(string folder)
        {
            var enabled = new List<string>();
            foreach (var entry in ReadEntries(folder))
                if (entry.Enabled) enabled.Add(entry.Path);
            return enabled;
        }

        /// <summary>Disabled source folders, kept in the file but not loaded.</summary>
        public static List<string> ReadDisabledSources(string folder)
        {
            var disabled = new List<string>();
            foreach (var entry in ReadEntries(folder))
                if (!entry.Enabled) disabled.Add(entry.Path);
            return disabled;
        }

        public static Dictionary<string, string> ReadFilters(string folder)
        {
            var filters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string path = Path.Combine(folder, FileName);
            if (!File.Exists(path)) return filters;
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (!line.StartsWith("filter=", StringComparison.OrdinalIgnoreCase)) continue;
                string value = line.Substring(7).Trim();
                int split = value.IndexOf('|');
                if (split < 0) continue;
                string source = value.Substring(0, split).Trim();
                string filter = value.Substring(split + 1).Trim();
                if (!string.IsNullOrEmpty(source)) filters[source] = filter;
            }
            return filters;
        }

        public sealed class SourceEntry
        {
            public string Path;
            public bool Enabled;
        }

        public static List<SourceEntry> ReadEntries(string folder)
        {
            var entries = new List<SourceEntry>();
            string path = Path.Combine(folder, FileName);
            if (!File.Exists(path)) return entries;
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                if (line.StartsWith("source=", StringComparison.OrdinalIgnoreCase))
                    entries.Add(new SourceEntry { Path = line.Substring(7).Trim(), Enabled = true });
                else if (line.StartsWith("disabled=", StringComparison.OrdinalIgnoreCase))
                    entries.Add(new SourceEntry { Path = line.Substring(9).Trim(), Enabled = false });
                else if (line.StartsWith("name=", StringComparison.OrdinalIgnoreCase))
                    continue;
                else if (line.StartsWith("filter=", StringComparison.OrdinalIgnoreCase))
                    continue;
            }
            return entries;
        }

        /// <summary>A source that is also in the disabled list is written as disabled, in its own place: the order says which one wins.</summary>
        public static void Write(string folder, string name, IEnumerable<string> sources, IEnumerable<string> disabledSources = null, IDictionary<string, string> filters = null)
        {
            Directory.CreateDirectory(folder);
            var lines = new List<string>();
            lines.Add("name=" + (name ?? ""));
            var all = (sources ?? Enumerable.Empty<string>()).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).ToList();
            var off = new HashSet<string>((disabledSources ?? Enumerable.Empty<string>()).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()),
                StringComparer.OrdinalIgnoreCase);
            foreach (string source in all) lines.Add((off.Contains(source) ? "disabled=" : "source=") + source);
            foreach (string source in off.Where(s => !all.Contains(s, StringComparer.OrdinalIgnoreCase))) lines.Add("disabled=" + source);
            if (filters != null)
                foreach (var pair in filters)
                    if (!string.IsNullOrWhiteSpace(pair.Key)) lines.Add("filter=" + pair.Key.Trim() + "|" + (pair.Value ?? ""));
            string path = Path.Combine(folder, FileName);
            string temp = path + ".tmp";
            File.WriteAllLines(temp, lines.ToArray());
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }
    }
}