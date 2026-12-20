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

        /// <summary>Writes the map (and edges when given) to data/maps and returns the map path.</summary>
        public static string WriteTestMap(string gameFolder, FalloutMap map, byte[] mapBytes, byte[] edgeBytes)
        {
            string mapsDir = Path.Combine(gameFolder, "data", "maps");
            Directory.CreateDirectory(mapsDir);
            string path = Path.Combine(mapsDir, MapNaming.Normalize(map.Name));
            File.WriteAllBytes(path, mapBytes);
            if (edgeBytes != null) File.WriteAllBytes(MapEdgeFile.GetEdgePath(path), edgeBytes);
            return path;
        }

        public static string ConfigPath(string gameFolder) { return Path.Combine(gameFolder, "ddraw.ini"); }
        public static string BackupPath(string gameFolder) { return ConfigPath(gameFolder) + BackupSuffix; }
        public static bool HasSavedConfig(string gameFolder) { return !string.IsNullOrEmpty(gameFolder) && File.Exists(BackupPath(gameFolder)); }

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

            string text = File.ReadAllText(ini);
            string newline = text.Contains("\r\n") ? "\r\n" : "\n";
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            bool inMisc = false, replaced = false;
            int miscStart = -1;
            for (int i = 0; i < lines.Length; i++)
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
                if (key.StartsWith("StartingMap=", StringComparison.OrdinalIgnoreCase))
                {
                    lines[i] = "StartingMap=" + mapFileName;
                    replaced = true;
                    break;
                }
            }
            if (!replaced)
            {
                var list = lines.ToList();
                if (miscStart >= 0) list.Insert(miscStart + 1, "StartingMap=" + mapFileName);
                else { list.Add("[Misc]"); list.Add("StartingMap=" + mapFileName); }
                lines = list.ToArray();
            }
            File.WriteAllText(ini, string.Join(newline, lines), new UTF8Encoding(false));
            return true;
        }

        public static bool RestoreConfig(string gameFolder, out string message)
        {
            string backup = BackupPath(gameFolder);
            if (!File.Exists(backup))
            {
                message = "No saved ddraw.ini backup was found.";
                return false;
            }
            File.Copy(backup, ConfigPath(gameFolder), true);
            File.Delete(backup);
            message = "Restored the original ddraw.ini.";
            return true;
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
