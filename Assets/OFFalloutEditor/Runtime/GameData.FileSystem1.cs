using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class GameFileSystem : IDisposable
    {
        public string GameRoot { get; private set; }
        public string DataFolder { get { return System.IO.Path.Combine(GameRoot, "data"); } }
        public bool IsFallout1 { get; private set; }
        public readonly List<string> MissingSources = new List<string>();

        // All file sources in engine priority order. Loose folders and DAT archives share one list,
        // so a later mod in mods_order.txt wins even when one mod is a folder and the other a .dat.
        private interface IFileSource { byte[] Read(string relativePath); bool Has(string relativePath); }
        private sealed class LooseSource : IFileSource
        {
            public readonly string Dir;
            public readonly string Filter;
            public LooseSource(string dir, string filter = null) { Dir = dir; Filter = filter; }
            public byte[] Read(string relativePath)
            {
                string candidate = System.IO.Path.Combine(Dir, relativePath.Replace('/', System.IO.Path.DirectorySeparatorChar));
                return File.Exists(candidate) ? File.ReadAllBytes(candidate) : null;
            }
            public bool Has(string relativePath)
            {
                return File.Exists(System.IO.Path.Combine(Dir, relativePath.Replace('/', System.IO.Path.DirectorySeparatorChar)));
            }
        }
        private sealed class ArchiveSource : IFileSource
        {
            public readonly IArchive Archive;
            public readonly string File;
            public readonly string Filter;
            public ArchiveSource(IArchive archive, string file, string filter = null) { Archive = archive; File = file; Filter = filter; }
            public byte[] Read(string relativePath)
            {
                return Archive.Contains(relativePath) ? Archive.Read(relativePath) : null;
            }
            public bool Has(string relativePath) { return Archive.Contains(relativePath); }
        }

        private readonly List<IFileSource> sources = new List<IFileSource>();
        private readonly List<IArchive> archives = new List<IArchive>();
        private readonly List<string> looseDirs = new List<string>();
        private readonly HashSet<string> looseDirKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> baseArchiveNames = new List<string>();
        /// <summary>True when opened from a total-conversion project: its quests and dialogues come only from its own folder.</summary>
        private bool projectMode;
        public readonly List<string> ModNames = new List<string>();
        public string ArchiveSummary { get; private set; }
        public string ModSummary { get { return string.Join(", ", ModNames.ToArray()); } }

        private GameFileSystem() { }

        /// <summary>
        /// The game folder a map file belongs to: the nearest folder above it that holds master.dat, or null.
        /// A map from another install (a mod like FOC) needs that install's prototypes to load.
        /// </summary>
        public static string FindGameRootOf(string mapPath)
        {
            try
            {
                string dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(mapPath));
                for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
                {
                    if (FolderArchive.HasMaster(dir) || ProjectFile.IsProjectFolder(dir)) return dir;
                    dir = System.IO.Path.GetDirectoryName(dir);
                }
            }
            catch (Exception ex) { Debug.LogWarning(ex.Message); }
            return null;
        }

        /// <summary>True when both paths name the same folder.</summary>
        public static bool SameFolder(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            try { return string.Equals(System.IO.Path.GetFullPath(a).TrimEnd('\\', '/'), System.IO.Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; }
        }

        public static GameFileSystem Open(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                throw new DirectoryNotFoundException("The game folder does not exist: " + folder);
            string full = System.IO.Path.GetFullPath(folder).TrimEnd('\\', '/');
            string root = full;
            if (!FolderArchive.HasMaster(root))
            {
                string parent = System.IO.Path.GetDirectoryName(root);
                if (!string.IsNullOrEmpty(parent) && FolderArchive.HasMaster(parent)) root = parent;
            }
            var vfs = new GameFileSystem();
            vfs.GameRoot = root;
            vfs.AddGameInstall(root, true);

            string summary = vfs.baseArchiveNames.Count == 0 ? "no DAT archives" : string.Join(", ", vfs.baseArchiveNames.ToArray());
            if (vfs.ModNames.Count > 0) summary += " + " + vfs.ModNames.Count + " mod(s) from " + ModOrder.FileName(root);
            vfs.ArchiveSummary = summary;
            return vfs;
        }

        private bool ProjectOnly(string relativePath) { return projectMode && IsQuestOrDialogue(relativePath); }

        public static bool IsQuestOrDialogue(string relativePath)
        {
            string rel = (relativePath ?? "").Replace('\\', '/').ToLowerInvariant().TrimStart('/');
            if (rel.StartsWith("text/english/dialog/")) return true;
            if (rel == "data/quests.txt") return true;
            if (rel == "text/english/game/quests.msg") return true;
            if (rel == "data/quests.stages") return true;
            return false;
        }

        /// <summary>True when a loose folder belongs to the project's own folder.</summary>
        private bool IsUnderGameRoot(string dir)
        {
            if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(GameRoot)) return false;
            string d = dir.TrimEnd('\\', '/').ToLowerInvariant();
            string root = GameRoot.TrimEnd('\\', '/').ToLowerInvariant();
            return d == root || d.StartsWith(root + "\\") || d.StartsWith(root + "/");
        }

        private bool IsProjectSource(IFileSource source)
        {
            var loose = source as LooseSource;
            return loose != null && IsUnderGameRoot(loose.Dir);
        }

        public bool HasArchives { get { return archives.Count > 0; } }

        private string FilterFor(IFileSource source)
        {
            var loose = source as LooseSource;
            if (loose != null) return loose.Filter;
            var archive = source as ArchiveSource;
            if (archive != null) return archive.Filter;
            return null;
        }

        private static string CategorizePath(string relativePath)
        {
            string rel = (relativePath ?? "").Replace('\\', '/').ToLowerInvariant().TrimStart('/');
            string ext = System.IO.Path.GetExtension(rel);
            if (rel.StartsWith("maps/") || ext == ".map" || ext == ".sav") return "maps";
            if (rel.StartsWith("art/") || ext == ".frm" || ext == ".png" || ext == ".pal") return "art";
            if (rel.StartsWith("scripts/") || ext == ".ssl" || ext == ".int") return "scripts";
            if (rel.StartsWith("sound/") || ext == ".acm" || ext == ".wav") return "sounds";
            return "other";
        }

        private bool CategoryAllowed(string filter, string relativePath)
        {
            if (string.IsNullOrEmpty(filter)) return true;
            string category = CategorizePath(relativePath);
            foreach (string part in filter.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                if (string.Equals(part.Trim(), category, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private bool SourceAllows(IFileSource source, string relativePath)
        {
            return CategoryAllowed(FilterFor(source), relativePath);
        }

        private bool LooseDirAllowsMaps(string dir)
        {
            foreach (var source in sources)
            {
                var loose = source as LooseSource;
                if (loose != null && string.Equals(loose.Dir, dir, StringComparison.OrdinalIgnoreCase))
                    return CategoryAllowed(loose.Filter, "dummy.map");
            }
            return true;
        }

        private bool ArchiveAllowsMaps(IArchive archive)
        {
            foreach (var source in sources)
            {
                var archived = source as ArchiveSource;
                if (archived != null && ReferenceEquals(archived.Archive, archive))
                    return CategoryAllowed(archived.Filter, "dummy.map");
            }
            return true;
        }

        private string SourceLabel(IFileSource source)
        {
            var loose = source as LooseSource;
            if (loose != null) return loose.Dir;
            var archive = source as ArchiveSource;
            if (archive != null) return archive.File;
            return source.GetType().Name;
        }

        /// <summary>A file of the source folders, past the project's own copy of it.</summary>
        public byte[] ReadFromSources(string relativePath)
        {
            string rel = (relativePath ?? "").Replace('\\', '/').TrimStart('/');
            if (rel.Length == 0) return null;
            foreach (var source in sources)
            {
                if (!IsProjectSource(source) && source.Has(rel))
                {
                    byte[] data = source.Read(rel);
                    if (data != null) return data;
                }
            }
            return null;
        }

        public List<string> GetSourcesForFile(string relativePath)
        {
            string rel = (relativePath ?? "").Replace('\\', '/').TrimStart('/');
            var result = new List<string>();
            if (rel.Length == 0) return result;
            foreach (var source in sources)
            {
                if (ProjectOnly(rel) && !IsProjectSource(source)) continue;
                if (!SourceAllows(source, rel)) continue;
                if (source.Has(rel)) result.Add(SourceLabel(source));
            }
            return result;
        }

        public string GetSourceConflictReport()
        {
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var source in sources)
            {
                IEnumerable<string> keys = null;
                var loose = source as LooseSource;
                if (loose != null && Directory.Exists(loose.Dir))
                {
                    var list = new List<string>();
                    foreach (string file in Directory.GetFiles(loose.Dir, "*", SearchOption.AllDirectories))
                        list.Add(file.Substring(loose.Dir.Length).TrimStart('\\', '/').Replace('\\', '/'));
                    keys = list;
                }
                var archive = source as ArchiveSource;
                if (archive != null) keys = archive.Archive.Keys;
                if (keys == null) continue;
                foreach (string key in keys)
                {
                    string rel = (key ?? "").Replace('\\', '/').TrimStart('/');
                    if (rel.Length == 0) continue;
                    if (ProjectOnly(rel) && !IsProjectSource(source)) continue;
                    if (!SourceAllows(source, rel)) continue;
                    int current;
                    counts.TryGetValue(rel, out current);
                    counts[rel] = current + 1;
                }
            }
            var conflicts = new List<string>();
            foreach (var pair in counts)
                if (pair.Value > 1) conflicts.Add(pair.Key);
            conflicts.Sort(StringComparer.OrdinalIgnoreCase);
            if (conflicts.Count == 0) return "No files are provided by more than one source.";
            var lines = new List<string>();
            lines.Add(conflicts.Count + " file(s) are provided by more than one source. The first source wins.");
            foreach (string conflict in conflicts.Take(50))
                lines.Add(conflict + "  <-  " + string.Join(", ", GetSourcesForFile(conflict).ToArray()));
            if (conflicts.Count > 50) lines.Add("... and " + (conflicts.Count - 50) + " more.");
            return string.Join("\n", lines.ToArray());
        }

        /// <summary>True when any source has the file. Does not read or unpack it.</summary>
        public bool FileExists(string relativePath)
        {
            string rel = (relativePath ?? "").Replace('\\', '/').TrimStart('/');
            if (rel.Length == 0) return false;
            foreach (var source in sources)
            {
                if (ProjectOnly(rel) && !IsProjectSource(source)) continue;
                if (!SourceAllows(source, rel)) continue;
                if (source.Has(rel)) return true;
            }
            return false;
        }

        public byte[] ReadFile(string relativePath)
        {
            string rel = (relativePath ?? "").Replace('\\', '/').TrimStart('/');
            if (rel.Length == 0) return null;
            foreach (var source in sources)
            {
                if (ProjectOnly(rel) && !IsProjectSource(source)) continue;
                if (!SourceAllows(source, rel)) continue;
                byte[] data = source.Read(rel);
                if (data != null) return data;
            }
            return null;
        }

        /// <summary>Base map names (with extension) found in loose folders and archives.</summary>
        public List<string> ListMapNames()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string dir in looseDirs)
            {
                if (!LooseDirAllowsMaps(dir)) continue;
                string mapsDir = System.IO.Path.Combine(dir, "maps");
                if (!Directory.Exists(mapsDir)) continue;
                foreach (string file in Directory.GetFiles(mapsDir))
                {
                    string ext = System.IO.Path.GetExtension(file).ToUpperInvariant();
                    if (ext == ".MAP" || ext == ".SAV") set.Add(System.IO.Path.GetFileNameWithoutExtension(file).ToUpperInvariant() + ".MAP");
                }
            }
            foreach (var archive in archives)
            {
                if (!ArchiveAllowsMaps(archive)) continue;
                foreach (string key in archive.Keys)
                {
                    if (!key.StartsWith("maps/")) continue;
                    string rest = key.Substring(5);
                    if (rest.Contains('/')) continue;
                    if (rest.EndsWith(".map")) set.Add(System.IO.Path.GetFileNameWithoutExtension(rest).ToUpperInvariant() + ".MAP");
                }
            }
            return set.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        }

    }
}
