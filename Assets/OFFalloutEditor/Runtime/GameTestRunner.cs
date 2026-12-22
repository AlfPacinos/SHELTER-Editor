using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Writes a map into the Fallout folder and starts the game on that map with sfall StartingMap.</summary>
    public static partial class GameTestRunner
    {
        public const string BackupSuffix = ".ofeditor.bak";

        /// <summary>
        /// Lists the map files a test wrote: "path|1|hash" when the editor made a backup of an existing file,
        /// "path|0|hash" when the file was new. The hash is the SHA1 of what the test wrote ("-" = the test removed it).
        /// Older lines have no hash.
        /// </summary>
        public static string ManifestPath(string gameFolder) { return Path.Combine(gameFolder, "ofeditor_test_files.txt"); }

        private sealed class TestFile
        {
            public bool Existed;
            public string Hash;
        }

        private const string RemovedHash = "-";

        /// <summary>
        /// Writes the map (and edges when given) to data/maps, or to maps in the folder given as data, and returns the map path.
        /// A map or .edg file that is already there is kept as a backup the first time, so
        /// Restore can put the game back as it was.
        /// </summary>
        public static string WriteTestMap(string gameFolder, FalloutMap map, byte[] mapBytes, byte[] edgeBytes, string data = null)
        {
            string mapsDir = Path.Combine(data ?? Path.Combine(gameFolder, "data"), "maps");
            Directory.CreateDirectory(mapsDir);
            string path = Path.Combine(mapsDir, MapNaming.Normalize(map.Name));
            string edgPath = MapEdgeFile.GetEdgePath(path);
            KeepOriginal(gameFolder, path);
            File.WriteAllBytes(path, mapBytes);
            KeepOriginal(gameFolder, edgPath);
            if (edgeBytes != null) File.WriteAllBytes(edgPath, edgeBytes);
            else if (File.Exists(edgPath)) File.Delete(edgPath); // no stale edges from an older test
            var entries = ReadManifest(gameFolder);
            entries[path].Hash = HashOf(mapBytes);
            entries[edgPath].Hash = edgeBytes != null ? HashOf(edgeBytes) : RemovedHash;
            WriteManifest(gameFolder, entries);
            return path;
        }

        /// <summary>Writes, or with null takes away, another file that only the test needs. Restore undoes it.</summary>
        public static void WriteTestFile(string gameFolder, string path, byte[] data)
        {
            if (data == null && !File.Exists(path)) return;
            KeepOriginal(gameFolder, path);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (data != null) File.WriteAllBytes(path, data); else File.Delete(path);
            var entries = ReadManifest(gameFolder);
            entries[path].Hash = data != null ? HashOf(data) : RemovedHash;
            WriteManifest(gameFolder, entries);
        }

        private static void KeepOriginal(string gameFolder, string path)
        {
            var entries = ReadManifest(gameFolder);
            if (entries.ContainsKey(path)) return;
            bool existed = File.Exists(path);
            if (existed) File.Copy(path, path + BackupSuffix, true);
            entries[path] = new TestFile { Existed = existed };
            WriteManifest(gameFolder, entries);
        }

        /// <summary>Takes a file off the list: the user saved it, so Restore leaves it alone.</summary>
        public static void Forget(string gameFolder, string path)
        {
            if (string.IsNullOrEmpty(gameFolder) || !File.Exists(ManifestPath(gameFolder))) return;
            var entries = ReadManifest(gameFolder);
            string full = Path.GetFullPath(path);
            foreach (string key in entries.Keys.Where(k => string.Equals(Path.GetFullPath(k), full, StringComparison.OrdinalIgnoreCase)).ToList()) entries.Remove(key);
            WriteManifest(gameFolder, entries);
        }

        private static Dictionary<string, TestFile> ReadManifest(string gameFolder)
        {
            var result = new Dictionary<string, TestFile>(StringComparer.OrdinalIgnoreCase);
            string manifest = ManifestPath(gameFolder);
            if (!File.Exists(manifest)) return result;
            foreach (string line in File.ReadAllLines(manifest))
            {
                string[] parts = line.Split('|'); // Windows paths cannot contain '|'
                if (parts.Length < 2 || parts[0].Length == 0) continue;
                result[parts[0]] = new TestFile { Existed = parts[1] == "1", Hash = parts.Length > 2 ? parts[2] : null };
            }
            return result;
        }

        private static void WriteManifest(string gameFolder, Dictionary<string, TestFile> entries)
        {
            string manifest = ManifestPath(gameFolder);
            if (entries.Count == 0) { if (File.Exists(manifest)) File.Delete(manifest); return; }
            File.WriteAllLines(manifest, entries.Select(kv => kv.Key + "|" + (kv.Value.Existed ? "1" : "0")
                + (kv.Value.Hash != null ? "|" + kv.Value.Hash : "")).ToArray());
        }

        private static string HashOf(byte[] data)
        {
            using (var sha = SHA1.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "");
        }

        /// <summary>True when the file is still as the test left it (always true for old manifest lines without a hash).</summary>
        private static bool StillAsTestLeft(string path, string hash)
        {
            if (hash == null) return true;
            if (!File.Exists(path)) return hash == RemovedHash;
            return hash != RemovedHash && HashOf(File.ReadAllBytes(path)) == hash;
        }

        /// <summary>Puts back the map files that tests replaced and deletes the ones tests added.</summary>
        public static int RestoreTestMaps(string gameFolder)
        {
            List<string> changed;
            return RestoreTestMaps(gameFolder, out changed);
        }

        /// <summary>
        /// Same, but a file changed after the test is left alone (with its backup); changed lists those files.
        /// They stay in the list, so a later restore can still undo them.
        /// </summary>
        public static int RestoreTestMaps(string gameFolder, out List<string> changed)
        {
            var entries = ReadManifest(gameFolder);
            var keep = new Dictionary<string, TestFile>(StringComparer.OrdinalIgnoreCase);
            changed = new List<string>();
            int count = 0;
            foreach (var kv in entries)
            {
                if (!StillAsTestLeft(kv.Key, kv.Value.Hash))
                {
                    changed.Add(kv.Key);
                    keep[kv.Key] = kv.Value;
                    continue;
                }
                string backup = kv.Key + BackupSuffix;
                if (kv.Value.Existed && File.Exists(backup))
                {
                    File.Copy(backup, kv.Key, true);
                    File.Delete(backup);
                    count++;
                }
                else if (!kv.Value.Existed && File.Exists(kv.Key))
                {
                    File.Delete(kv.Key);
                    count++;
                }
            }
            WriteManifest(gameFolder, keep);
            return count;
        }

        public static string ConfigPath(string gameFolder) { return Path.Combine(gameFolder, "ddraw.ini"); }
        public static string BackupPath(string gameFolder) { return ConfigPath(gameFolder) + BackupSuffix; }

        /// <summary>True when a test changed the game folder and Restore has something to undo.</summary>
        public static bool HasSavedConfig(string gameFolder)
        {
            return !string.IsNullOrEmpty(gameFolder) && (File.Exists(BackupPath(gameFolder)) || File.Exists(EngineConfigPath(gameFolder) + BackupSuffix) || File.Exists(ManifestPath(gameFolder)));
        }

        // ddraw.ini is read and written as Latin-1 so every byte (also translated comments) stays as it is.
        private static readonly Encoding IniEncoding = Encoding.GetEncoding(28591);

        /// <summary>Sets [Misc] StartingMap in ddraw.ini. The first change keeps a backup copy of the file.</summary>
        public static bool ApplyStartingMap(string gameFolder, string mapFileName, out string error)
        {
            error = null;
            string ini = ConfigPath(gameFolder);
            if (!File.Exists(ini))
            {
                error = "ddraw.ini was not found in " + gameFolder + ". sfall is needed to start the game on a test map.";
                return false;
            }
            string backup = BackupPath(gameFolder);
            if (!File.Exists(backup)) File.Copy(ini, backup);

            string newline;
            List<string> lines = ReadIniLines(ini, out newline);
            int miscStart;
            int index = FindStartingMapLine(lines, out miscStart);
            string value = "StartingMap=" + mapFileName;
            if (index >= 0) lines[index] = value;
            else if (miscStart >= 0) lines.Insert(miscStart + 1, value);
            else { lines.Add("[Misc]"); lines.Add(value); }
            File.WriteAllBytes(ini, IniEncoding.GetBytes(string.Join(newline, lines.ToArray())));
            ApplyEngineStart(gameFolder, mapFileName);
            return true;
        }

        /// <summary>
        /// Undoes a test: puts the original StartingMap line back (other ddraw.ini changes made
        /// since the test stay), restores replaced maps and deletes added test maps.
        /// </summary>
        public static bool RestoreConfig(string gameFolder, out string message)
        {
            string backup = BackupPath(gameFolder);
            List<string> changed;
            int maps = RestoreTestMaps(gameFolder, out changed);
            bool start = RestoreEngineStart(gameFolder);
            string mapNote = (start ? " Restored the start map in data\\config\\game#patch.cfg." : "") + (maps > 0 ? " Restored " + maps + " map test file(s)." : "");
            if (changed.Count > 0)
                mapNote += " Left " + changed.Count + " file(s) alone because they changed after the test: "
                    + string.Join(", ", changed.Select(Path.GetFileName).ToArray()) + ". Any saved original is still there as a " + BackupSuffix + " file.";
            if (!File.Exists(backup))
            {
                bool any = start || maps > 0 || changed.Count > 0;
                message = any ? mapNote.Trim() : "No saved ddraw.ini backup was found.";
                return any;
            }
            string ini = ConfigPath(gameFolder);
            if (!File.Exists(ini))
            {
                File.Copy(backup, ini);
            }
            else
            {
                string newline, unusedNewline;
                List<string> original = ReadIniLines(backup, out unusedNewline);
                List<string> current = ReadIniLines(ini, out newline);
                int unused;
                int originalIndex = FindStartingMapLine(original, out unused);
                int currentIndex = FindStartingMapLine(current, out unused);
                if (currentIndex >= 0)
                {
                    if (originalIndex >= 0) current[currentIndex] = original[originalIndex];
                    else current.RemoveAt(currentIndex);
                }
                File.WriteAllBytes(ini, IniEncoding.GetBytes(string.Join(newline, current.ToArray())));
            }
            File.Delete(backup);
            message = "Restored the original StartingMap in ddraw.ini." + mapNote;
            return true;
        }

        private static List<string> ReadIniLines(string path, out string newline)
        {
            string text = IniEncoding.GetString(File.ReadAllBytes(path));
            newline = text.Contains("\r\n") ? "\r\n" : "\n";
            return text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').ToList();
        }

        /// <summary>Index of the StartingMap line in [Misc] (also a commented one), or -1.</summary>
        private static int FindStartingMapLine(List<string> lines, out int miscStart)
        {
            miscStart = -1;
            bool inMisc = false;
            for (int i = 0; i < lines.Count; i++)
            {
                string trimmed = lines[i].Trim();
                if (trimmed.StartsWith("[", StringComparison.Ordinal) && trimmed.EndsWith("]", StringComparison.Ordinal))
                {
                    inMisc = trimmed.Equals("[Misc]", StringComparison.OrdinalIgnoreCase);
                    if (inMisc && miscStart < 0) miscStart = i;
                    continue;
                }
                if (!inMisc) continue;
                string key = trimmed.TrimStart(';').TrimStart();
                if (key.StartsWith("StartingMap=", StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        public static void StartEngine(string gameFolder, string engineName)
        {
            var info = new ProcessStartInfo
            {
                FileName = Path.Combine(gameFolder, engineName),
                WorkingDirectory = gameFolder,
                UseShellExecute = true
            };
            Process.Start(info);
        }
    }
}
