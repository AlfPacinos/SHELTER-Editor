using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Remembers the open map tabs and recent files across starts.</summary>
    public static class SessionStore
    {
        [Serializable]
        public sealed class Entry
        {
            public string Kind = "";
            public string Path = "";
            public string MapName = "";
            public int Elevation;
            public float Zoom, PanX, PanY;
        }

        [Serializable]
        public sealed class Data
        {
            public int Active;
            /// <summary>Only for a project: the screen that was open, and its dialogue as a file or as a script of the game.</summary>
            public string Screen = "", Dialogue = "";
            public int GameDialogue = -1;
            public List<Entry> Tabs = new List<Entry>();
        }

        private const string FileName = "session.json";
        private const string PrefRecent = "OFFalloutEditor.Play.RecentMaps";
        private const string PrefRecentProjects = "OFFalloutEditor.Play.RecentProjects";
        private const int RecentMost = 6;

        public static string SessionPath(string dir) { return Path.Combine(dir, FileName); }

        public static bool Save(string dir, Data data, out string error)
        {
            error = null;
            try
            {
                Directory.CreateDirectory(dir);
                string path = SessionPath(dir), temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(data, true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        public static Data Load(string dir)
        {
            string path = SessionPath(dir);
            if (!File.Exists(path)) return null;
            try
            {
                Data d = JsonUtility.FromJson<Data>(File.ReadAllText(path));
                return d != null && d.Tabs != null && (d.Tabs.Count > 0 || !string.IsNullOrEmpty(d.Screen)) ? d : null;
            }
            catch (Exception) { return null; }
        }

        public static void Clear(string dir)
        {
            try { string path = SessionPath(dir); if (File.Exists(path)) File.Delete(path); }
            catch (Exception ex) { Debug.LogWarning(ex.Message); }
        }

        /// <summary>Keeps the file at the front of the recent list, without duplicates.</summary>
        public static void RememberRecent(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            List<string> list = Recent();
            list.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            list.Insert(0, path);
            if (list.Count > RecentMost) list.RemoveRange(RecentMost, list.Count - RecentMost);
            PlayerPrefs.SetString(PrefRecent, string.Join("\n", list.ToArray()));
            PlayerPrefs.Save();
        }

        public static List<string> Recent()
        {
            string raw = PlayerPrefs.GetString(PrefRecent, "");
            return raw.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries).ToList();
        }

        /// <summary>Keeps the project folder at the front of the recent project list.</summary>
        public static void RememberRecentProject(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            List<string> list = RecentProjects();
            list.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            list.Insert(0, path);
            if (list.Count > RecentMost) list.RemoveRange(RecentMost, list.Count - RecentMost);
            PlayerPrefs.SetString(PrefRecentProjects, string.Join("\n", list.ToArray()));
            PlayerPrefs.Save();
        }

        public static List<string> RecentProjects()
        {
            string raw = PlayerPrefs.GetString(PrefRecentProjects, "");
            return raw.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries).ToList();
        }
    }
}
