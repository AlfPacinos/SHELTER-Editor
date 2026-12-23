using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Remembers the last error messages of the editor, so the user can save a small report for a bug.</summary>
    public static class ErrorLog
    {
        private const int Most = 40;
        private static readonly List<string> entries = new List<string>();
        private static bool installed;

        public static void Install()
        {
            if (installed) return;
            installed = true;
            Application.logMessageReceived += (condition, trace, type) =>
            {
                if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
                string line = "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + type + ": " + condition;
                if (!string.IsNullOrEmpty(trace)) line += "\n" + Shorten(trace, 1200);
                entries.Add(line);
                if (entries.Count > Most) entries.RemoveAt(0);
            };
        }

        private static string Shorten(string s, int max) { return s.Length <= max ? s : s.Substring(0, max) + "..."; }

        public static string Build(string version, string gameFolder, bool isFallout1, IList<string> mods, IList<string> tabs, string screen, string status)
        {
            var sb = new StringBuilder();
            sb.AppendLine("S.H.E.L.T.E.R. report");
            sb.AppendLine("Version: " + version);
            sb.AppendLine("Date: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("Game: " + (string.IsNullOrEmpty(gameFolder) ? "none" : Path.GetFileName(gameFolder.TrimEnd('\\', '/')) + (isFallout1 ? " (Fallout 1)" : " (Fallout 2)")));
            sb.AppendLine("Mods: " + (mods == null || mods.Count == 0 ? "none" : string.Join(", ", mods.ToArray())));
            sb.AppendLine("Open maps: " + (tabs == null || tabs.Count == 0 ? "none" : string.Join(", ", tabs.ToArray())));
            sb.AppendLine("Screen: " + (screen ?? ""));
            sb.AppendLine("Last message: " + (status ?? ""));
            sb.AppendLine();
            sb.AppendLine("Errors (" + entries.Count + "):");
            if (entries.Count == 0) sb.AppendLine("None recorded.");
            foreach (string e in entries) { sb.AppendLine(e); sb.AppendLine(); }
            return HidePaths(sb.ToString());
        }

        /// <summary>Leaves only the file name of every path: folders often hold the name of the user.</summary>
        public static string HidePaths(string text)
        {
            return Regex.Replace(text ?? "", @"(?:(?<![A-Za-z])[A-Za-z]:[\\/]|\\\\)[^\r\n:""<>|*?]*[\\/]", "...\\");
        }
    }
}
