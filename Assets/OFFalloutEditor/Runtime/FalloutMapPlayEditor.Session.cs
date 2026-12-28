using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Keeps and restores the whole map tab session: saved tabs, their view and the active tab. Also lists recent files.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private List<string> recentMaps = new List<string>();
        private Vector2 introScroll;

        private void SaveSession()
        {
            try
            {
                if (map == null || mapTabs.Count == 0) return;
                KeepProjectPlace();
                SessionStore.Data data = SessionNow();
                if (data.Tabs.Count == 0) { SessionStore.Clear(RecoveryDir); return; }
                SessionStore.Save(RecoveryDir, data, out _);
            }
            catch (Exception ex) { Debug.LogWarning("S.H.E.L.T.E.R.: could not keep the session: " + ex.Message); }
        }

        /// <summary>The saved maps that are open now, with their view.</summary>
        private SessionStore.Data SessionNow()
        {
            CommitPendingEdit();
            StoreActiveTab();
            var data = new SessionStore.Data();
            List<string> inGame = gameFs == null ? new List<string>() : gameFs.ListMapNames().ToList();
            for (int i = 0; i < mapTabs.Count; i++)
            {
                MapTab t = mapTabs[i];
                if (t.Map == null || t.IsPristine() || t.Dirty || t.PendingCommit) continue;
                var e = new SessionStore.Entry { Zoom = t.Zoom, PanX = t.Pan.x, PanY = t.Pan.y, Elevation = t.Elevation };
                if (!string.IsNullOrEmpty(t.Path) && File.Exists(t.Path)) { e.Kind = "file"; e.Path = t.Path; }
                else if (string.IsNullOrEmpty(t.Path) && inGame.Contains(t.Name, StringComparer.OrdinalIgnoreCase)) { e.Kind = "game"; e.MapName = t.Name; }
                else continue;
                // Tabs that are not kept do not count.
                if (i == activeTab) data.Active = data.Tabs.Count;
                data.Tabs.Add(e);
            }
            return data;
        }

        /// <summary>Opens the saved tabs of the last run again, in their order and with their view, and switches to the tab that was open.</summary>
        private void RestoreSession()
        {
            SessionStore.Data data = SessionStore.Load(RecoveryDir);
            if (data == null) return;
            SessionStore.Clear(RecoveryDir);
            int opened = OpenSession(data, false);
            if (opened == 0) return;
            string count = opened + (opened == 1 ? " map" : " maps") + " from the last session.";
            statusMessage = (mapTabs.Any(t => t.Dirty) ? "Brought back your unsaved work, and opened " : "Opened ") + count;
        }

        /// <summary>Opens the maps of a session that are not open yet and says how many. With ahead, they come before unsaved maps.</summary>
        private int OpenSession(SessionStore.Data data, bool ahead)
        {
            // Unsaved maps that were just brought back stay in front, and are not opened a second time.
            MapTab front = !ahead && mapTabs.Any(t => t.Dirty) && activeTab >= 0 ? mapTabs[activeTab] : null;
            var views = new List<(MapTab tab, SessionStore.Entry entry)>();
            for (int i = 0; i < data.Tabs.Count; i++)
            {
                SessionStore.Entry e = data.Tabs[i];
                bool file = e.Kind == "file";
                if (file ? !File.Exists(e.Path) || TabOfFile(e.Path) >= 0 : gameFs == null || mapTabs.Any(t => t.Path == null && t.Name == e.MapName)) continue;
                FalloutMap before = map;
                if (file) TryLoadMapFile(e.Path); else OpenFromGame(e.MapName);
                if (ReferenceEquals(map, before)) continue;
                views.Add((mapTabs[activeTab], e));
                if (front == null && i == data.Active) front = mapTabs[activeTab];
            }
            if (views.Count == 0) return 0;
            StoreActiveTab();
            // Set at the end: opening the next map stores the view of the one before.
            foreach (var (tab, e) in views)
            {
                tab.Zoom = e.Zoom > 0.01f ? e.Zoom : 1f;
                tab.Pan = new Vector2(e.PanX, e.PanY);
                if (tab.Map.HasElevation(e.Elevation)) tab.Elevation = e.Elevation;
            }
            LoadTab(mapTabs.IndexOf(front ?? views[0].tab));
            canvas.KeepView();
            RememberFrontMap();
            return views.Count;
        }

        /// <summary>The tab that shows this file, or -1.</summary>
        private int TabOfFile(string path)
        {
            return mapTabs.FindIndex(t => !string.IsNullOrEmpty(t.Path) && string.Equals(Path.GetFullPath(t.Path), Path.GetFullPath(path),
                StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>For the start screen: a file that is open already comes to the front.</summary>
        private void OpenOrShow(string path)
        {
            int at = TabOfFile(path);
            if (at < 0) TryLoadMapFile(path); else SwitchToTab(at);
        }

        private void LoadRecentMaps()
        {
            recentMaps = SessionStore.Recent().Where(File.Exists).ToList();
        }
    }
}
