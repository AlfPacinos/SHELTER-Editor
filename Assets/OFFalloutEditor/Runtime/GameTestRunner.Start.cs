using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The start map in the settings file of newer Fallout 2 CE versions. They copy StartingMap from ddraw.ini into this file on
    /// their first start, and only read this file from then on.
    /// </summary>
    public static partial class GameTestRunner
    {
        public static string EngineConfigPath(string gameFolder) { return Path.Combine(gameFolder, "data", "config", "game#patch.cfg"); }

        /// <summary>Sets [start] map. Without the file there is nothing to do: the engine makes it from ddraw.ini.</summary>
        private static void ApplyEngineStart(string gameFolder, string mapFileName)
        {
            string file = EngineConfigPath(gameFolder), backup = file + BackupSuffix;
            if (!File.Exists(file)) return;
            if (!File.Exists(backup)) File.Copy(file, backup);
            List<string> lines = ReadIniLines(file, out string newline);
            int index = FindEngineStart(lines, out int section);
            string value = "map=" + mapFileName;
            if (index >= 0) lines[index] = value;
            else if (section >= 0) lines.Insert(section + 1, value);
            else
            {
                while (lines.Count > 0 && lines[lines.Count - 1].Trim().Length == 0) lines.RemoveAt(lines.Count - 1);
                lines.AddRange(new[] { "", "[start]", value, "" });
            }
            File.WriteAllBytes(file, IniEncoding.GetBytes(string.Join(newline, lines)));
        }

        /// <summary>Puts the start map back; other changes made since the test stay. False when no test changed it.</summary>
        private static bool RestoreEngineStart(string gameFolder)
        {
            string file = EngineConfigPath(gameFolder), backup = file + BackupSuffix;
            if (!File.Exists(backup)) return false;
            if (!File.Exists(file)) File.Copy(backup, file);
            else
            {
                List<string> original = ReadIniLines(backup, out _), current = ReadIniLines(file, out string newline);
                int was = FindEngineStart(original, out int hadSection), now = FindEngineStart(current, out int section);
                if (now >= 0)
                {
                    if (was >= 0) current[now] = original[was];
                    else
                    {
                        current.RemoveAt(now);
                        // The section the test added goes too, when nothing else is in it.
                        bool alone = current.Skip(section + 1).TakeWhile(l => !l.Trim().StartsWith("[", StringComparison.Ordinal)).All(l => l.Trim().Length == 0);
                        if (hadSection < 0 && alone) current.RemoveAt(section);
                    }
                    File.WriteAllBytes(file, IniEncoding.GetBytes(string.Join(newline, current)));
                }
            }
            File.Delete(backup);
            return true;
        }

        private static int FindEngineStart(List<string> lines, out int section)
        {
            section = -1;
            bool inside = false;
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i].Trim();
                if (line.StartsWith("[", StringComparison.Ordinal))
                {
                    inside = line.Equals("[start]", StringComparison.OrdinalIgnoreCase);
                    if (inside && section < 0) section = i;
                }
                else if (inside && line.Split('=')[0].Trim().Equals("map", StringComparison.OrdinalIgnoreCase) && line.Contains("=")) return i;
            }
            return -1;
        }
    }
}
