using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Several maps open at once: the tab bar under the Hide row, switching, and closing with a warning.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private readonly List<MapTab> mapTabs = new List<MapTab>();
        private int activeTab = -1;
        private int tabSwitches;
        // Where the tabs were drawn last. The mouse is read before the buttons are drawn, because a button takes the press for itself.
        private Rect[] tabRects = new Rect[0];
        private int tabDragFrom = -1;
        private float tabDragStartX;
        private bool tabDragMoved;
        // The first tab on screen: the bar holds a few tabs and scrolls with < and >.
        private int tabFirst;
        private const int TabBarMost = 8;
        // The last closed tabs, so a wrong close can be taken back (Ctrl+Shift+T).
        private readonly List<(MapTab tab, int at)> closedTabs = new List<(MapTab, int)>();
        private const int ClosedMost = 10;
        private bool tabListOpen;

        /// <summary>Copies what the editor holds for the open map into its tab.</summary>
        private void StoreActiveTab()
        {
            if (map == null || activeTab < 0 || activeTab >= mapTabs.Count) return;
            MapTab t = mapTabs[activeTab];
            t.Map = map; t.Path = currentPath; t.Dirty = dirty; t.PendingCommit = pendingCommit;
            t.Edges = edges; t.History = history; t.Elevation = activeElevation; t.Selected = selectedObject;
            t.Zoom = canvas.Zoom; t.Pan = canvas.Pan;
            t.SavedMap = savedMap; t.SavedEdges = savedEdges;
        }

        /// <summary>Makes the map that is open now a tab of its own. Called after a map is loaded or made.</summary>
        private void AddActiveTab()
        {
            mapTabs.Add(new MapTab());
            activeTab = mapTabs.Count - 1;
            StoreActiveTab();
        }

        /// <summary>The empty map the editor starts with goes away when another map comes in its place.</summary>
        private void ReleasePristineTab()
        {
            if (activeTab < 0) return;
            StoreActiveTab();
            if (activeTab < mapTabs.Count && mapTabs[activeTab].IsPristine())
            {
                mapTabs.RemoveAt(activeTab);
                activeTab = -1;
            }
        }

        /// <summary>Puts a tab into the editor. The map it showed before must be stored first.</summary>
        private void LoadTab(int i)
        {
            MapTab t = mapTabs[i];
            activeTab = i;
            // Swap the undo history in first, so ShowMap never touches the steps of the map that comes back.
            history = t.History ?? new MapHistory();
            t.History = history;
            ShowMap(t.Map, t.Edges, t.Path, t.Dirty, t.Elevation);
            selectedObject = t.Selected;
            savedMap = t.SavedMap; savedEdges = t.SavedEdges;
            canvas.Zoom = t.Zoom > 0.01f ? t.Zoom : 1f;
            canvas.Pan = t.Pan;
            group = null; groupMap = null;
            pasting = null;
            dayOpen = dayPicking = usesOpen = false;
            if (canvas.Art != null) canvas.Art.Preload(map);
            RefreshValidation();
        }

        private void SwitchToTab(int i)
        {
            if (i == activeTab || i < 0 || i >= mapTabs.Count) return;
            if (moduleEdit != null) { ShowMessage("Go back to the map first", "A cave module is open. Click < Back at the top, then switch the map."); return; }
            CommitPendingEdit();
            StoreActiveTab();
            LoadTab(i);
            tabSwitches++;
            statusMessage = "Switched to " + map.Name + ".";
        }

        /// <summary>Closing always asks first, also when the map is saved.</summary>
        private void RequestCloseTab(int i)
        {
            if (i < 0 || i >= mapTabs.Count) return;
            if (moduleEdit != null) { ShowMessage("Go back to the map first", "A cave module is open. Click < Back at the top, then close the map."); return; }
            CommitPendingEdit();
            StoreActiveTab();
            MapTab t = mapTabs[i];
            string name = t.Name;
            string text = t.Dirty || t.PendingCommit ? name + " has unsaved changes. If you close it, they are lost."
                : mapTabs.Count == 1 ? name + " is the only map open. Closing it starts a new empty map."
                : name + " has no unsaved changes. Close it?";
            ShowConfirm("Close " + name + "?", text, () => CloseTab(i));
        }

        private void CloseTab(int i)
        {
            if (i < 0 || i >= mapTabs.Count) return;
            StoreActiveTab();
            bool wasActive = i == activeTab;
            MapTab closed = mapTabs[i];
            closedTabs.Add((closed, i));
            if (closedTabs.Count > ClosedMost) closedTabs.RemoveAt(0);
            mapTabs.RemoveAt(i);
            if (wasActive)
            {
                activeTab = -1;
                if (mapTabs.Count == 0) { CreateMap(newMapGame); statusMessage = "Closed the map. A new empty map is open."; return; }
                LoadTab(Mathf.Min(i, mapTabs.Count - 1));
                statusMessage = "Closed the map. Now open: " + map.Name + ".";
            }
            else
            {
                if (i < activeTab) activeTab--;
                statusMessage = "Closed the map.";
            }
        }

        /// <summary>Icons of a closed tab, back in the tab bar at the place it had, with its undo steps.</summary>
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
            ShowConfirm("Save " + changed.Count + (changed.Count == 1 ? " map?" : " maps?"), "Writes:\n" + string.Join("\n", lines.ToArray()), () => SaveAllTabs(changed, was));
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
            CreateMap(newMapGame);
            statusMessage = "Closed all maps. A new empty map is open.";
        }

        /// <summary>True while the active tab can be closed by the user: everything but a cave module.</summary>
        private bool TabsUsable { get { return moduleEdit == null && mapTabs.Count > 0; } }

        private string TabTitle(int i)
        {
            bool on = i == activeTab;
            MapTab t = mapTabs[i];
            bool changed = on ? dirty || pendingCommit : t.Dirty || t.PendingCommit;
            return (on ? map.Name : t.Name) + (changed ? " *" : "");
        }

        /// <summary>The tab bar: one tab per open map. Click a tab to switch. Drag it left or right to move it. Middle click or x closes it, after a warning.</summary>
        private void DrawMapTabBar()
        {
            if (mapTabs.Count == 0) return;
            StoreActiveTab();
            GUILayout.BeginHorizontal(GUILayout.Height(24));
            GUILayout.Label("Maps:", miniStyle, GUILayout.Width(40));
            Event e = Event.current;
            int switchTo = -1, closeAt = TabMouse(e, e.type);
            if (tabRects.Length != mapTabs.Count) tabRects = new Rect[mapTabs.Count];
            int shown = Mathf.Min(mapTabs.Count, TabBarMost);
            // The open tab is always on screen.
            if (activeTab >= 0)
            {
                if (activeTab < tabFirst) tabFirst = activeTab;
                else if (activeTab >= tabFirst + shown) tabFirst = activeTab - shown + 1;
            }
            tabFirst = Mathf.Clamp(tabFirst, 0, Mathf.Max(0, mapTabs.Count - 1));
            int last = Mathf.Min(mapTabs.Count, tabFirst + shown);
            for (int i = 0; i < tabRects.Length; i++) if (i < tabFirst || i >= last) tabRects[i] = new Rect(0, 0, 0, 0);
            GUI.enabled = TabsUsable && tabFirst > 0;
            if (GUILayout.Button(Tip("<", "Map tab left"), GUI.skin.button, GUILayout.Width(20), GUILayout.Height(22))) { tabFirst = Mathf.Max(0, tabFirst - 1); tabRects = new Rect[mapTabs.Count]; }
            GUI.enabled = true;
            for (int i = tabFirst; i < last; i++)
            {
                GUI.enabled = TabsUsable;
                bool on = i == activeTab;
                if (GUILayout.Button(Tip(TabTitle(i), "Map tab"), on ? accentStyleButton : GUI.skin.button, GUILayout.ExpandWidth(false), GUILayout.Height(22))) switchTo = i;
                if (e.type == EventType.Repaint) tabRects[i] = GUILayoutUtility.GetLastRect();
                if (GUILayout.Button(Tip("×", "Map tab close"), GUI.skin.button, GUILayout.Width(22), GUILayout.Height(22))) closeAt = i;
                GUI.enabled = true;
            }
            GUI.enabled = TabsUsable && last < mapTabs.Count;
            if (GUILayout.Button(Tip(">", "Map tab right"), GUI.skin.button, GUILayout.Width(20), GUILayout.Height(22))) { tabFirst = Mathf.Min(mapTabs.Count - 1, tabFirst + 1); tabRects = new Rect[mapTabs.Count]; }
            GUI.enabled = TabsUsable;
            if (GUILayout.Button(Tip("All", "Map tab list"), tabListOpen ? accentStyleButton : GUI.skin.button, GUILayout.Width(32), GUILayout.Height(22))) tabListOpen = !tabListOpen;
            if (e.type == EventType.Repaint && tabDragMoved && tabDragFrom >= tabFirst && tabDragFrom < last)
            {
                Rect drag = tabRects[tabDragFrom];
                // A small mark where the tab will stand when the mouse is let go.
                float x = e.mousePosition.x >= drag.center.x ? drag.xMax : drag.x;
                DrawRect(new Rect(x - 1f, drag.y, 2f, drag.height), ThemeAccent);
            }
            GUILayout.FlexibleSpace();
            GUI.enabled = TabsUsable && closedTabs.Count > 0;
            if (GUILayout.Button(Tip("Reopen", "Map tab reopen"), GUI.skin.button, GUILayout.Height(22))) { ReopenClosedTab(); GUIUtility.ExitGUI(); }
            GUI.enabled = mapTabs.Any(t => t.Dirty || t.PendingCommit) && moduleEdit == null;
            if (GUILayout.Button(Tip("Save all", "Map tabs save all"), GUI.skin.button, GUILayout.Height(22))) { RequestSaveAll(); GUIUtility.ExitGUI(); }
            GUI.enabled = TabsUsable;
            if (GUILayout.Button(Tip("Close all", "Map tabs close all"), GUI.skin.button, GUILayout.Height(22))) { RequestCloseAll(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            if (tabListOpen)
            {
                // Every open tab, also the ones the bar does not show now.
                GUILayout.BeginArea(new Rect(46f, 24f, 360f, Mathf.Min(46f + mapTabs.Count * 24f, 440f)), panelStyle);
                GUILayout.BeginHorizontal();
                GUILayout.Label("Open maps", accentStyle);
                GUILayout.FlexibleSpace();
                Mini("Click a map, or All again to close.");
                GUILayout.EndHorizontal();
                for (int i = 0; i < mapTabs.Count; i++)
                {
                    if (!GUILayout.Button(Tip(TabTitle(i), "Map tab"), i == activeTab ? accentStyleButton : GUI.skin.button, GUILayout.Height(22))) continue;
                    switchTo = i;
                    tabListOpen = false;
                }
                GUILayout.EndArea();
                if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { tabListOpen = false; e.Use(); }
            }
            if (switchTo >= 0) { SwitchToTab(switchTo); GUIUtility.ExitGUI(); }
            if (closeAt >= 0) { RequestCloseTab(closeAt); GUIUtility.ExitGUI(); }
        }

        /// <summary>
        /// Reads the mouse for the tab bar. Drag a tab left or right: it changes places with the neighbour whose middle the mouse passed.
        /// A click without a drag is left to the button. Returns the tab that a middle click wants to close, or -1.
        /// </summary>
        private int TabMouse(Event e, EventType type)
        {
            if (!TabsUsable || tabRects.Length != mapTabs.Count) { tabDragFrom = -1; return -1; }
            if (type == EventType.MouseDown)
            {
                int hit = System.Array.FindIndex(tabRects, r => r.Contains(e.mousePosition));
                tabDragFrom = -1;
                tabDragMoved = false;
                if (hit >= 0 && e.button == 2) { e.Use(); return hit; }
                if (hit >= 0 && e.button == 0) { tabDragFrom = hit; tabDragStartX = e.mousePosition.x; }
                return -1;
            }
            if (tabDragFrom < 0) return -1;
            if (type == EventType.MouseDrag && e.button == 0)
            {
                if (!tabDragMoved && Mathf.Abs(e.mousePosition.x - tabDragStartX) < 8f) return -1;
                tabDragMoved = true;
                int from = tabDragFrom, to = from;
                if (from + 1 < tabRects.Length && e.mousePosition.x > tabRects[from + 1].center.x) to++;
                else if (from > 0 && e.mousePosition.x < tabRects[from - 1].center.x) to--;
                if (to != from)
                {
                    MoveTab(from, to);
                    tabDragFrom = to;
                    // The new places are known after the next drawing; until then no other move.
                    tabRects = new Rect[0];
                }
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp)
            {
                // A drag does not also switch to the tab under the mouse.
                if (tabDragMoved) { GUIUtility.hotControl = 0; if (type == EventType.MouseUp) e.Use(); }
                tabDragFrom = -1;
                tabDragMoved = false;
            }
            return -1;
        }

        /// <summary>Moves a tab to another place in the bar. The open map stays the open map.</summary>
        private bool MoveTab(int from, int to)
        {
            if (from == to || from < 0 || to < 0 || from >= mapTabs.Count || to >= mapTabs.Count) return false;
            StoreActiveTab();
            MapTab moved = mapTabs[from];
            mapTabs.RemoveAt(from);
            mapTabs.Insert(to, moved);
            if (activeTab == from) activeTab = to;
            else if (from < activeTab && to >= activeTab) activeTab--;
            else if (from > activeTab && to <= activeTab) activeTab++;
            statusMessage = "Moved the tab " + moved.Name + ".";
            return true;
        }
    }
}
