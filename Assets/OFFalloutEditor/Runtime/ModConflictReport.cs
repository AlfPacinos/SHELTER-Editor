using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Finds files that more than one mod folder contains.</summary>
    public static class ModConflictReport
    {
        /// <summary>Each entry: the relative path and the mod folders that contain it.</summary>
        public static List<string> Conflicts(IEnumerable<string> modFolders)
        {
            var byPath = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (string folder in modFolders ?? new string[0])
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) continue;
                string root = Path.GetFullPath(folder).TrimEnd('\\', '/');
                string[] files;
                try { files = Directory.GetFiles(root, "*", SearchOption.AllDirectories); }
                catch (Exception) { continue; }
                foreach (string file in files)
                {
                    string rel = file.Substring(root.Length + 1).Replace('\\', '/').ToLowerInvariant();
                    if (ModFile.Never(rel)) continue;
                    if (!byPath.TryGetValue(rel, out List<string> mods)) { mods = new List<string>(); byPath[rel] = mods; }
                    mods.Add(Path.GetFileName(folder));
                }
            }
            var lines = new List<string>();
            foreach (var pair in byPath.Where(p => p.Value.Count > 1).OrderBy(p => p.Key, StringComparer.Ordinal))
                lines.Add(pair.Key + "  (in " + string.Join(", ", pair.Value) + ")");
            return lines;
        }
    }
}
