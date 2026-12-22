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
        /// <summary>Dialogue .MSG names found in the loose text folder and in the archives.</summary>
        public List<string> ListDialogueNames()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string dir in looseDirs)
            {
                string dialogDir = System.IO.Path.Combine(dir, "text", "english", "dialog");
                if (!Directory.Exists(dialogDir)) continue;
                foreach (string file in Directory.GetFiles(dialogDir, "*.msg")) set.Add(System.IO.Path.GetFileName(file).ToUpperInvariant());
            }
            foreach (var archive in archives)
            {
                foreach (string key in archive.Keys)
                {
                    if (!key.StartsWith("text/english/dialog/")) continue;
                    string rest = key.Substring("text/english/dialog/".Length);
                    if (rest.Contains('/')) continue;
                    if (rest.EndsWith(".msg")) set.Add(System.IO.Path.GetFileName(rest).ToUpperInvariant());
                }
            }
            return set.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static bool IsGzip(byte[] data)
        {
            return data != null && data.Length >= 2 && data[0] == 0x1F && data[1] == 0x8B;
        }

        public static byte[] DecompressGzip(byte[] packed)
        {
            using (var input = new MemoryStream(packed, false))
            using (var gzip = new GZipStream(input, CompressionMode.Decompress))
            using (var output = new MemoryStream())
            {
                gzip.CopyTo(output);
                return output.ToArray();
            }
        }

        public byte[] ReadMapForEdit(string mapName)
        {
            string normalized = MapNaming.Normalize(mapName);
            string stem = MapNaming.BaseName(normalized).ToLowerInvariant();
            // First clean .MAP file in engine priority order. A loose map in data\maps wins over
            // archive maps (for example a map written by Test in Game), but a higher-priority mod
            // still wins over a lower-priority loose map.
            foreach (var source in sources)
            {
                var loose = source as LooseSource;
                if (loose != null)
                {
                    string candidate = System.IO.Path.Combine(loose.Dir, "maps", stem + ".map");
                    if (File.Exists(candidate)) return File.ReadAllBytes(candidate);
                    continue;
                }
                byte[] data = ((ArchiveSource)source).Archive.Read("maps/" + stem + ".map");
                if (data != null) return data;
            }
            // Loose .SAV working copies are gzip-compressed saved maps. They come after every clean .MAP.
            foreach (string dir in looseDirs)
            {
                string candidate = System.IO.Path.Combine(dir, "maps", stem + ".sav");
                if (!File.Exists(candidate)) continue;
                byte[] data = File.ReadAllBytes(candidate);
                if (IsGzip(data)) data = DecompressGzip(data);
                return data;
            }
            return null;
        }

        internal static string CleanListLine(string raw)
        {
            string line = (raw ?? "").Trim().Trim('"');
            if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) return "";
            int comment = line.IndexOf(';');
            if (comment >= 0) line = line.Substring(0, comment).Trim();
            return line;
        }

        private static bool IsDigits(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            foreach (char c in value)
            {
                if (c < '0' || c > '9') return false;
            }
            return true;
        }

        private string ResolvePath(string baseDir, string relative)
        {
            if (string.IsNullOrEmpty(relative)) return baseDir;
            string cleaned = relative.Replace('\\', '/').TrimStart('/');
            return System.IO.Path.GetFullPath(System.IO.Path.Combine(baseDir, cleaned.Replace('/', System.IO.Path.DirectorySeparatorChar)));
        }

        private void AddLooseDir(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            string fullDir = System.IO.Path.GetFullPath(dir).TrimEnd('\\', '/');
            if (!looseDirKeys.Add(fullDir)) return;
            looseDirs.Add(fullDir);
            sources.Add(new LooseSource(fullDir));
        }

        private void AddArchive(string path, string label)
        {
            if (string.IsNullOrEmpty(path) || !FolderArchive.IsArchive(path)) return;
            try
            {
                IArchive archive = Directory.Exists(path) ? new FolderArchive(path) : Dat1Archive.HasDat1Header(path) ? (IArchive)new Dat1Archive(path) : new DatArchive(path);
                archives.Add(archive);
                sources.Add(new ArchiveSource(archive, path));
                if (label != null) ModNames.Add(label);
                else baseArchiveNames.Add(System.IO.Path.GetFileName(path));
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("S.H.E.L.T.E.R.: could not open " + path + ": " + ex.Message);
            }
        }

        /// <summary>False for the folder of an add-on that was not installed into its game.</summary>
        public bool HasMaster { get; private set; }

        /// <summary>False when the archive with the pictures of people is missing.</summary>
        public bool HasCritters { get; private set; }

        /// <summary>A main archive under the name the game's settings give it, else under its usual name.</summary>
        private void AddBase(string root, Dictionary<string, string> cfg, string key, string usual)
        {
            string path = ResolvePath(root, CfgValue(cfg, key, usual));
            if (!FolderArchive.IsArchive(path)) path = System.IO.Path.Combine(root, usual);
            if (key == "master_dat") HasMaster = FolderArchive.IsArchive(path);
            else if (key == "critter_dat") HasCritters = FolderArchive.IsArchive(path);
            AddArchive(path, null);
        }

        private void AddModEntry(string root, string entry, bool fromModsFolder, string label)
        {
            string[] bases = fromModsFolder
                ? new[] { System.IO.Path.Combine(root, "mods"), root }
                : new[] { root, System.IO.Path.Combine(root, "mods") };
            foreach (string baseDir in bases)
            {
                string path = ResolvePath(baseDir, entry);
                if (Directory.Exists(path))
                {
                    AddLooseDir(path);
                    if (label != null) ModNames.Add(label + "/");
                    return;
                }
                if (!File.Exists(path)) continue;
                if (!System.IO.Path.GetExtension(path).Equals(".dat", StringComparison.OrdinalIgnoreCase)) continue;
                AddArchive(path, label);
                return;
            }
        }

        private static Dictionary<string, string> IniValues(string path, string section)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(path)) return values;
            bool inside = false;
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) continue;
                if (line.StartsWith("[", StringComparison.Ordinal))
                {
                    int end = line.IndexOf(']');
                    inside = end > 1 && line.Substring(1, end - 1).Trim().Equals(section, StringComparison.OrdinalIgnoreCase);
                    continue;
                }
                if (!inside) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
            return values;
        }

        /// <summary>fallout.cfg for Fallout 1 (DAT1 master.dat), fallout2.cfg for Fallout 2; the other one if it is missing.</summary>
        private static string GameConfigPath(string root)
        {
            bool fallout1 = Dat1Archive.HasDat1Header(System.IO.Path.Combine(root, "master.dat"));
            // sfall can give the game another settings file: ddraw.ini, [Misc], ConfigFile (Fallout Nevada and Sonora do this).
            string own = CleanListLine(CfgValue(IniValues(System.IO.Path.Combine(root, "ddraw.ini"), "Misc"), "ConfigFile", ""));
            if (own.Length > 0 && File.Exists(System.IO.Path.Combine(root, own))) return System.IO.Path.Combine(root, own);
            string first = System.IO.Path.Combine(root, fallout1 ? "fallout.cfg" : "fallout2.cfg");
            string second = System.IO.Path.Combine(root, fallout1 ? "fallout2.cfg" : "fallout.cfg");
            return File.Exists(first) || !File.Exists(second) ? first : second;
        }

        private static string CfgValue(Dictionary<string, string> cfg, string key, string fallback)
        {
            string value;
            return cfg.TryGetValue(key, out value) && !string.IsNullOrEmpty(value) ? value : fallback;
        }

        public void Dispose()
        {
            foreach (var archive in archives) archive.Dispose();
            archives.Clear();
        }
    }
}
