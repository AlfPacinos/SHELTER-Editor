using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Many map tabs: which ones the bar shows, the list of all, and Reopen, Save all and Close all.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const int TabListId = 73014;
        private Vector2 tabListScroll;
        private int tabReopens;
        // The first tab on screen: the bar holds a few tabs and scrolls with < and >.
        private int tabFirst;
        private int tabLast = 1;
        // The open tab and the number of tabs when the bar was last moved to show the open one.
        private (int open, int count) tabSeen = (-1, 0);
        private Rect tabBarRect;
        // The last closed tabs, so a wrong close can be taken back (Ctrl+Shift+T).
        private readonly List<(MapTab tab, int at)> closedTabs = new List<(MapTab, int)>();
        private const int ClosedMost = 10;
        private bool tabListOpen;

        private float[] TabWidths()
        {
            return mapTabs.Select((t, i) => (i == activeTab ? accentStyleButton : GUI.skin.button).CalcSize(new GUIContent(TabTitle(i))).x + 32f).ToArray();
        }

        /// <summary>The width that is left for tabs beside the other buttons of the bar.</summary>
        private float TabRoom()
        {
            return lastCanvasRect.width - 105f - new[] { "Reopen", "Save all", "Close all" }.Sum(b => GUI.skin.button.CalcSize(new GUIContent(b)).x + 6f);
        }

        private static int TabsUpTo(float[] widths, int first, float room)
        {
            int i = first;
            for (float used = 0f; i < widths.Length && (i == first || used + widths[i] <= room); i++) used += widths[i];
            return i;
        }

        /// <summary>Chooses the tabs on screen. The open one comes into view when it changes; after that &lt; and &gt; may move away from it.</summary>
        private void PlaceTabs(float[] widths, float room)
        {
            tabFirst = Mathf.Clamp(tabFirst, 0, Mathf.Max(0, widths.Length - 1));
            if (tabSeen != (activeTab, widths.Length) && activeTab >= 0 && activeTab < widths.Length)
            {
                if (activeTab < tabFirst) tabFirst = activeTab;
                while (TabsUpTo(widths, tabFirst, room) <= activeTab) tabFirst++;
            }
            tabSeen = (activeTab, widths.Length);
            // No empty place at the right while tabs are hidden at the left.
            while (tabFirst > 0 && TabsUpTo(widths, tabFirst - 1, room) == widths.Length) tabFirst--;
            tabLast = TabsUpTo(widths, tabFirst, room);
        }

        /// <summary>The list of every open map, over the map. A window gets the mouse before the map under it.</summary>
        private void DrawTabList(Rect area)
        {
            if (!tabListOpen) return;
            if (!TabsUsable) { tabListOpen = false; return; }
            Event e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { tabListOpen = false; e.Use(); return; }
            var at = new Rect(area.x + 46f, area.y + tabBarRect.yMax + 2f, 360f, Mathf.Min(44f + mapTabs.Count * 26f, area.height - tabBarRect.yMax - 20f));
            GUI.Window(TabListId, at, DrawTabListWindow, GUIContent.none, GUIStyle.none);
        }

        private void DrawTabListWindow(int id)
        {
            float high = Mathf.Min(44f + mapTabs.Count * 26f, lastCanvasRect.height);
            DrawRect(new Rect(0, 0, 360f, high), ThemeAccent);
            DrawRect(new Rect(1, 1, 358f, high - 2f), ThemePanel);
            GUILayout.BeginArea(new Rect(8f, 6f, 344f, high - 12f));
            GUILayout.Label("Open maps", accentStyle);
            tabListScroll = GUILayout.BeginScrollView(tabListScroll);
            int pick = -1;
            for (int i = 0; i < mapTabs.Count; i++)
                if (GUILayout.Button(Tip(TabTitle(i), "Map tab"), i == activeTab ? accentStyleButton : GUI.skin.button, GUILayout.Height(22))) pick = i;
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
            if (pick >= 0) { tabListOpen = false; SwitchToTab(pick); GUIUtility.ExitGUI(); }
            if (Event.current.type == EventType.ScrollWheel) Event.current.Use();
        }

        /// <summary>The last closed tab, back in the tab bar at the place it had, with its undo steps.</summary>
        private void ReopenClosedTab()
        {
            if (closedTabs.Count == 0) { statusMessage = "No closed tab to reopen."; return; }
            if (moduleEdit != null) { ShowMessage("Go back to the map first", "A cave module is open. Click < Back at the top, then reopen the map."); return; }
            CommitPendingEdit();
            StoreActiveTab();
            (MapTab tab, int at) = closedTabs[closedTabs.Count - 1];
            closedTabs.RemoveAt(closedTabs.Count - 1);
            at = Mathf.Clamp(at, 0, mapTabs.Count);
            mapTabs.Insert(at, tab);
            activeTab = -1;
            LoadTab(at);
            tabReopens++;
            statusMessage = "Reopened " + map.Name + ".";
        }

        /// <summary>Asks once, then writes every map tab that has unsaved changes and a file.</summary>
        private void RequestSaveAll()
        {
            if (mapTabs.Count == 0) return;
            if (moduleEdit != null) { SaveModule(false); return; }
            CommitPendingEdit();
            StoreActiveTab();
            var changed = new List<int>();
            for (int i = 0; i < mapTabs.Count; i++) if (mapTabs[i].Dirty || mapTabs[i].PendingCommit) changed.Add(i);
            if (changed.Count == 0) { statusMessage = "Nothing to save: every open map is saved."; return; }
            // A new map has no file yet: save it first with Save As.
            if (mapTabs.Any(t => (t.Dirty || t.PendingCommit) && string.IsNullOrEmpty(t.Path)))
            {
                int at = changed.First(i => string.IsNullOrEmpty(mapTabs[i].Path));
                SwitchToTab(at);
                SaveAs();
                return;
            }
            int was = activeTab;
            try
            {
                // Every map is checked first; errors stop the whole save and show that map.
                foreach (int i in changed)
                {
                    LoadTab(i);
                    RefreshValidation();
                    var errors = lastIssues.Where(x => x.Severity == IssueSeverity.Error).ToList();
                    if (errors.Count == 0) continue;
                    LoadTab(was);
                    ShowMessage("Map has errors", mapTabs[i].Name + " was not saved because it has " + errors.Count + " error(s).\n\n" + string.Join("\n", errors.Take(8).Select(x => "- " + x.Message).ToArray()));
                    return;
                }
                LoadTab(was);
            }
            catch (Exception ex) { LoadTab(was); ShowMessage("Could not save all maps", ex.Message); return; }
            var lines = new List<string>();
            foreach (int i in changed) lines.Add("- " + mapTabs[i].Name + "  " + mapTabs[i].Path);
            string list = "Unsaved changes in " + changed.Count + (changed.Count == 1 ? " map" : " maps") + ". Save and write:\n" + string.Join("\n", lines.ToArray());
            ShowConfirm("Save " + changed.Count + (changed.Count == 1 ? " map?" : " maps?"), list, () => SaveAllTabs(changed, was));
        }

        private void SaveAllTabs(List<int> changed, int was)
        {
            int done = 0;
            try
            {
                foreach (int i in changed)
                {
                    if (i < 0 || i >= mapTabs.Count || !(mapTabs[i].Dirty || mapTabs[i].PendingCommit)) continue;
                    LoadTab(i);
                    if (!WriteCurrent(currentPath, map.Name)) { LoadTab(was); return; }
                    done++;
                }
            }
            catch (Exception ex) { LoadTab(was); ShowMessage("Could not save all maps", ex.Message); return; }
            LoadTab(Mathf.Clamp(was, 0, mapTabs.Count - 1));
            statusMessage = "Saved " + done + (done == 1 ? " map." : " maps.");
        }

        /// <summary>Asks once, then closes every map tab and starts a new empty map.</summary>
        private void RequestCloseAll()
        {
            if (mapTabs.Count == 0) return;
            if (moduleEdit != null) { ShowMessage("Go back to the map first", "A cave module is open. Click < Back at the top, then close the maps."); return; }
            CommitPendingEdit();
            StoreActiveTab();
            List<string> lost = mapTabs.Where(t => t.Dirty || t.PendingCommit).Select(t => t.Name).ToList();
            string text = lost.Count > 0 ? "Unsaved changes are lost: " + string.Join(", ", lost.ToArray()) + "." : "Every map is saved.";
            text += "\n\nClose " + (mapTabs.Count == 1 ? "the map" : "all " + mapTabs.Count + " maps") + "? A new empty map starts.";
            ShowConfirm("Close all maps?", text, CloseAllTabs);
        }

        private void CloseAllTabs()
        {
            StoreActiveTab();
            mapTabs.Clear();
            closedTabs.Clear();
            activeTab = -1;
            tabFirst = 0;
            tabRects = new Rect[0];
            tabListOpen = false;
            historyOpen = false;
            CreateMap(newMapGame);
            statusMessage = "Closed all maps. A new empty map is open.";
        }

    }
}
