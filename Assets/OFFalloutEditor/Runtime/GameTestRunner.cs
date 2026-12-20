using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Writes a map into the Fallout folder and starts the game on that map with sfall StartingMap.</summary>
    public static class GameTestRunner
    {
        private static readonly string[] EngineNames = { "fallout2.exe", "fallout2-ce.exe", "fallout2HR.exe", "falloutw.exe", "fallout.exe" };
        public const string BackupSuffix = ".ofeditor.bak";

        public static string FindEngine(string gameFolder)
        {
            if (string.IsNullOrEmpty(gameFolder) || !Directory.Exists(gameFolder)) return null;
            foreach (string name in EngineNames)
            {
                if (File.Exists(Path.Combine(gameFolder, name))) return name;
            }
            return null;
        }

        public static bool IsFallout2Engine(string engineName)
        {
            return engineName != null && engineName.StartsWith("fallout2", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Lists the map files a test wrote: "path|1" when the editor made a backup of an existing file, "path|0" when the file was new.</summary>
        public static string ManifestPath(string gameFolder) { return Path.Combine(gameFolder, "ofeditor_test_files.txt"); }

        /// <summary>
        /// Writes the map (and edges when given) to data/maps and returns the map path.
        /// A map or .edg file that is already there is kept as a backup the first time, so
        /// Restore can put the game back as it was.
        /// </summary>
        public static string WriteTestMap(string gameFolder, FalloutMap map, byte[] mapBytes, byte[] edgeBytes)
        {
            string mapsDir = Path.Combine(gameFolder, "data", "maps");
            Directory.CreateDirectory(mapsDir);
            string path = Path.Combine(mapsDir, MapNaming.Normalize(map.Name));
            string edgPath = MapEdgeFile.GetEdgePath(path);
            KeepOriginal(gameFolder, path);
            File.WriteAllBytes(path, mapBytes);
            KeepOriginal(gameFolder, edgPath);
            if (edgeBytes != null) File.WriteAllBytes(edgPath, edgeBytes);
            else if (File.Exists(edgPath)) File.Delete(edgPath); // no stale edges from an older test
            return path;
        }

        private static void KeepOriginal(string gameFolder, string path)
        {
            var entries = ReadManifest(gameFolder);
            if (entries.ContainsKey(path)) return;
            bool existed = File.Exists(path);
            if (existed) File.Copy(path, path + BackupSuffix, true);
            entries[path] = existed;
            WriteManifest(gameFolder, entries);
        }

        private static Dictionary<string, bool> ReadManifest(string gameFolder)
        {
            var result = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            string manifest = ManifestPath(gameFolder);
            if (!File.Exists(manifest)) return result;
            foreach (string line in File.ReadAllLines(manifest))
            {
                int bar = line.LastIndexOf('|');
                if (bar > 0) result[line.Substring(0, bar)] = line.Substring(bar + 1) == "1";
            }
            return result;
        }

        private static void WriteManifest(string gameFolder, Dictionary<string, bool> entries)
        {
            string manifest = ManifestPath(gameFolder);
            if (entries.Count == 0) { if (File.Exists(manifest)) File.Delete(manifest); return; }
            File.WriteAllLines(manifest, entries.Select(kv => kv.Key + "|" + (kv.Value ? "1" : "0")).ToArray());
        }

        /// <summary>Puts back the map files that tests replaced and deletes the ones tests added.</summary>
        public static int RestoreTestMaps(string gameFolder)
        {
            var entries = ReadManifest(gameFolder);
            int count = 0;
            foreach (var kv in entries)
            {
                string backup = kv.Key + BackupSuffix;
                if (kv.Value && File.Exists(backup))
                {
                    File.Copy(backup, kv.Key, true);
                    File.Delete(backup);
                    count++;
                }
                else if (!kv.Value && File.Exists(kv.Key))
                {
                    File.Delete(kv.Key);
                    count++;
                }
            }
            WriteManifest(gameFolder, new Dictionary<string, bool>());
            return count;
        }

        public static string ConfigPath(string gameFolder) { return Path.Combine(gameFolder, "ddraw.ini"); }
        public static string BackupPath(string gameFolder) { return ConfigPath(gameFolder) + BackupSuffix; }

        /// <summary>True when a test changed the game folder and Restore has something to undo.</summary>
        public static bool HasSavedConfig(string gameFolder)
        {
            return !string.IsNullOrEmpty(gameFolder) && (File.Exists(BackupPath(gameFolder)) || File.Exists(ManifestPath(gameFolder)));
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
            return true;
        }

        /// <summary>
        /// Undoes a test: puts the original StartingMap line back (other ddraw.ini changes made
        /// since the test stay), restores replaced maps and deletes added test maps.
        /// </summary>
        public static bool RestoreConfig(string gameFolder, out string message)
        {
            string backup = BackupPath(gameFolder);
            int maps = RestoreTestMaps(gameFolder);
            string mapNote = maps > 0 ? " Restored " + maps + " map file(s) in data\\maps." : "";
            if (!File.Exists(backup))
            {
                message = maps > 0 ? mapNote.Trim() : "No saved ddraw.ini backup was found.";
                return maps > 0;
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
