using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    public sealed partial class GameFileSystem : IDisposable
    {
        public string GameRoot { get; private set; }
        public string DataFolder { get { return System.IO.Path.Combine(GameRoot, "data"); } }
        public bool IsFallout1 { get; private set; }

        // All file sources in engine priority order. Loose folders and DAT archives share one list,
        // so a later mod in mods_order.txt wins even when one mod is a folder and the other a .dat.
        private interface IFileSource { byte[] Read(string relativePath); bool Has(string relativePath); }
        private sealed class LooseSource : IFileSource
        {
            public readonly string Dir;
            public LooseSource(string dir) { Dir = dir; }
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
            public ArchiveSource(IArchive archive, string file) { Archive = archive; File = file; }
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
                    if (File.Exists(System.IO.Path.Combine(dir, "master.dat"))) return dir;
                    dir = System.IO.Path.GetDirectoryName(dir);
                }
            }
            catch (Exception) { }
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
            if (!File.Exists(System.IO.Path.Combine(root, "master.dat")))
            {
                string parent = System.IO.Path.GetDirectoryName(root);
                if (!string.IsNullOrEmpty(parent) && File.Exists(System.IO.Path.Combine(parent, "master.dat"))) root = parent;
            }
            var vfs = new GameFileSystem();
            vfs.GameRoot = root;

            // Engine order from ddraw.ini: master_patches > critter_patches > mods_order.txt > PatchFileXX > patchXXX.dat > sfall.dat > critter.dat > f2_res_patches > f2_res_dat > master.dat
            Dictionary<string, string> cfg = IniValues(GameConfigPath(root), "system");
            vfs.AddLooseDir(vfs.ResolvePath(root, CfgValue(cfg, "master_patches", "data")));
            vfs.AddLooseDir(vfs.ResolvePath(root, CfgValue(cfg, "critter_patches", "data")));
            vfs.AddLooseDir(vfs.DataFolder);

            // sfall mods: mods/mods_order.txt is loaded top to bottom, so later lines override earlier lines.
            var modEntries = new List<string>();
            string modOrderPath = System.IO.Path.Combine(root, "mods", "mods_order.txt");
            if (File.Exists(modOrderPath))
            {
                foreach (string raw in File.ReadAllLines(modOrderPath))
                {
                    string line = CleanListLine(raw);
                    if (line.Length > 0) modEntries.Add(line);
                }
            }
            for (int i = modEntries.Count - 1; i >= 0; i--) vfs.AddModEntry(root, modEntries[i], true, modEntries[i]);
            vfs.ModNames.Reverse();

            // ddraw.ini [ExtraPatches] PatchFileXX: larger numbers take precedence over smaller numbers.
            Dictionary<string, string> extra = IniValues(System.IO.Path.Combine(root, "ddraw.ini"), "ExtraPatches");
            var patchFiles = new List<KeyValuePair<int, string>>();
            foreach (var pair in extra)
            {
                int index;
                if (!pair.Key.StartsWith("PatchFile", StringComparison.OrdinalIgnoreCase)) continue;
                if (!int.TryParse(pair.Key.Substring(9), out index)) continue;
                string value = CleanListLine(pair.Value);
                if (value.Length > 0) patchFiles.Add(new KeyValuePair<int, string>(index, value));
            }
            patchFiles.Sort((a, b) => b.Key.CompareTo(a.Key));
            foreach (var pair in patchFiles) vfs.AddModEntry(root, pair.Value, false, null);

            // patchXXX.dat files: larger numbers take precedence over smaller numbers.
            var patchDats = new List<string>();
            foreach (string path in Directory.GetFiles(root, "patch*.dat"))
            {
                string name = System.IO.Path.GetFileName(path);
                if (name.Length == 12 && name.StartsWith("patch", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".dat", StringComparison.OrdinalIgnoreCase) && IsDigits(name.Substring(5, 3)))
                    patchDats.Add(name);
            }
            patchDats.Sort((a, b) => b.CompareTo(a));
            foreach (string name in patchDats) vfs.AddArchive(System.IO.Path.Combine(root, name), null);

            // Base archives in engine priority order: sfall.dat > critter.dat > f2_res_patches > f2_res_dat > master.dat.
            vfs.AddArchive(System.IO.Path.Combine(root, "sfall.dat"), null);
            vfs.AddArchive(System.IO.Path.Combine(root, "critter.dat"), null);
            string f2ResPatches = CfgValue(IniValues(System.IO.Path.Combine(root, "f2_res.ini"), "MAIN"), "f2_res_patches", "");
            if (f2ResPatches.Length > 0) vfs.AddModEntry(root, f2ResPatches, false, null);
            string f2ResDat = CfgValue(cfg, "f2_res_dat", "");
            if (f2ResDat.Length > 0) vfs.AddModEntry(root, f2ResDat, false, null);
            vfs.AddArchive(System.IO.Path.Combine(root, "master.dat"), null);
            vfs.IsFallout1 = vfs.archives.Any(a => a is Dat1Archive);

            // Loose files in the game root stay available (old behavior), below every archive.
            vfs.AddLooseDir(root);

            string summary = vfs.baseArchiveNames.Count == 0 ? "no DAT archives" : string.Join(", ", vfs.baseArchiveNames.ToArray());
            if (vfs.ModNames.Count > 0) summary += " + " + vfs.ModNames.Count + " mod(s) from mods_order.txt";
            vfs.ArchiveSummary = summary;
            return vfs;
        }

        public bool HasArchives { get { return archives.Count > 0; } }

        /// <summary>True when any source has the file. Does not read or unpack it.</summary>
        public bool FileExists(string relativePath)
        {
            string rel = (relativePath ?? "").Replace('\\', '/').TrimStart('/');
            if (rel.Length == 0) return false;
            foreach (var source in sources)
            {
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
