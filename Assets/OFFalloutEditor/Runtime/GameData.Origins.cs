using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Which game or mod brought each picture and prototype.</summary>
    public sealed class AssetOrigins
    {
        /// <summary>The name of each place that is read, the strongest first. Several archives of one game share a name.</summary>
        internal readonly List<string> Places = new List<string>();
        /// <summary>The names, the game itself first and the strongest mod last.</summary>
        public List<string> Names { get { return Enumerable.Reverse(Places).Distinct().ToList(); } }
        /// <summary>The name of the game itself, at the very bottom.</summary>
        public string Base { get { return Places.Count == 0 ? "" : Places[Places.Count - 1]; } }
        internal readonly Dictionary<string, (int first, int last)> Files = new Dictionary<string, (int, int)>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Who added it: the lowest place that has the file, so a picture of the game stays one of the game when a mod changes it.
        /// A thing needs its prototype and its picture: when they come from two places, the one that was added later counts.
        /// </summary>
        public string AddedBy(params string[] files) { int n = Lowest(files); return n < 0 ? "" : Places[n]; }

        private int Lowest(string[] files)
        {
            int found = -1;
            foreach (string f in files)
                if (f != null && Files.TryGetValue(f, out var at)) found = found < 0 ? at.last : Math.Min(found, at.last);
            return found;
        }

        /// <summary>The mod whose changed copy is used instead of the one of who added it; empty when it is unchanged.</summary>
        public string ChangedBy(string file)
        {
            return file != null && Files.TryGetValue(file, out var at) && Places[at.first] != Places[at.last] ? Places[at.first] : "";
        }
    }

    public sealed partial class GameFileSystem
    {
        private AssetOrigins origins;

        /// <summary>Read once for an open game: all files below art and proto.</summary>
        public AssetOrigins Origins()
        {
            if (origins != null) return origins;
            var all = new AssetOrigins();
            foreach (IFileSource source in sources)
            {
                List<string> files = AssetsOf(source).Where(f => Allows(source, f)).ToList();
                if (files.Count == 0) continue;
                int at = all.Places.Count;
                all.Places.Add(OriginName(source));
                foreach (string f in files) all.Files[f] = all.Files.TryGetValue(f, out var old) ? (old.first, at) : (at, at);
            }
            return origins = all;
        }

        private static IEnumerable<string> AssetsOf(IFileSource source)
        {
            if (source is ArchiveSource archive)
                return archive.Archive.Keys.Select(k => k.Replace('\\', '/').ToLowerInvariant()).Where(k => k.StartsWith("art/") || k.StartsWith("proto/"));
            string dir = ((LooseSource)source).Dir;
            var found = new List<string>();
            foreach (string part in new[] { "art", "proto" })
            {
                string full = Path.Combine(dir, part);
                if (!Directory.Exists(full)) continue;
                found.AddRange(Directory.GetFiles(full, "*", SearchOption.AllDirectories)
                    .Select(f => f.Substring(dir.Length).Replace('\\', '/').TrimStart('/').ToLowerInvariant()));
            }
            return found;
        }

        /// <summary>The archives of a game go under the name of its folder, a mod under its own.</summary>
        private string OriginName(IFileSource source)
        {
            string path = source is ArchiveSource a ? a.File : ((LooseSource)source).Dir;
            string name = Path.GetFileName(path), folder = Path.GetDirectoryName(path) ?? "";
            bool mod = Path.GetFileName(folder).Equals("mods", StringComparison.OrdinalIgnoreCase);
            if (source is ArchiveSource) return !mod && GameArchive.IsMatch(name) ? Path.GetFileName(folder) : Path.GetFileNameWithoutExtension(name);
            if (!name.Equals("data", StringComparison.OrdinalIgnoreCase)) return name;
            bool several = GameUnder != null || projectMode;
            return several ? "data of " + Path.GetFileName(folder) : "data folder";
        }
    }
}
