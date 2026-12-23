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
                CommitPendingEdit();
                StoreActiveTab();
                var data = new SessionStore.Data { Active = activeTab };
                foreach (MapTab t in mapTabs)
                {
                    if (t.Map == null || t.IsPristine() || t.Dirty || t.PendingCommit) continue;
                    var e = new SessionStore.Entry { Zoom = t.Zoom, PanX = t.Pan.x, PanY = t.Pan.y, Elevation = t.Elevation };
                    if (!string.IsNullOrEmpty(t.Path) && File.Exists(t.Path)) { e.Kind = "file"; e.Path = t.Path; }
                    else if (gameFs != null && !string.IsNullOrEmpty(t.Name) && gameFs.ListMapNames().Contains(t.Name, StringComparer.OrdinalIgnoreCase)) { e.Kind = "game"; e.MapName = t.Name; }
                    else continue;
                    data.Tabs.Add(e);
                }
                if (data.Tabs.Count == 0) { SessionStore.Clear(RecoveryDir); return; }
                data.Active = Mathf.Clamp(data.Active, 0, data.Tabs.Count - 1);
                SessionStore.Save(RecoveryDir, data, out _);
            }
            catch (Exception ex) { Debug.LogWarning("S.H.E.L.T.E.R.: could not keep the session: " + ex.Message); }
        }

        /// <summary>Opens the saved tabs of the last run again, in their order and with their view, and switches to the tab that was open.</summary>
        private void RestoreSession()
        {
            SessionStore.Data data = SessionStore.Load(RecoveryDir);
            if (data == null) return;
            int opened = 0;
            var loaded = new List<int>();
            foreach (SessionStore.Entry e in data.Tabs)
            {
                try
                {
                    int before = mapTabs.Count;
                    if (e.Kind == "file" && !string.IsNullOrEmpty(e.Path) && File.Exists(e.Path)) TryLoadMapFile(e.Path);
                    else if (e.Kind == "game" && gameFs != null && !string.IsNullOrEmpty(e.MapName)) OpenFromGame(e.MapName);
                    if (mapTabs.Count <= before) continue;
                    int at = mapTabs.Count - 1;
                    MapTab t = mapTabs[at];
                    t.Zoom = e.Zoom > 0.01f ? e.Zoom : 1f;
                    t.Pan = new Vector2(e.PanX, e.PanY);
                    t.Elevation = e.Elevation;
                    loaded.Add(at);
                    opened++;
                }
                catch (Exception ex) { Debug.LogWarning("S.H.E.L.T.E.R.: could not reopen a tab of the last session: " + ex.Message); }
            }
            SessionStore.Clear(RecoveryDir);
            if (opened == 0) return;
            int want = data.Active >= 0 && data.Active < loaded.Count ? loaded[data.Active] : loaded[0];
            SwitchToTab(want);
            statusMessage = "Opened " + opened + (opened == 1 ? " map tab" : " map tabs") + " from the last session.";
        }

        private void LoadRecentMaps()
        {
            recentMaps = SessionStore.Recent().Where(File.Exists).ToList();
        }

        private void RememberRecent(string path)
        {
            SessionStore.RememberRecent(path);
            LoadRecentMaps();
        }
    }
}
