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

        /// <summary>True while the active tab can be closed by the user: everything but a cave module.</summary>
        private bool TabsUsable { get { return moduleEdit == null && mapTabs.Count > 0; } }

        private string TabTitle(int i)
        {
            bool on = i == activeTab;
            MapTab t = mapTabs[i];
            bool changed = on ? dirty || pendingCommit : t.Dirty || t.PendingCommit;
            return (on ? map.Name : t.Name) + (changed ? " *" : "");
        }

        /// <summary>The tab bar: one tab per open map. Click a tab to switch. Middle click or x closes it, after a warning.</summary>
        private void DrawMapTabBar()
        {
            if (mapTabs.Count == 0) return;
            StoreActiveTab();
            GUILayout.BeginHorizontal(GUILayout.Height(24));
            GUILayout.Label("Maps:", miniStyle, GUILayout.Width(40));
            Event e = Event.current;
            int closeAt = -1, switchTo = -1;
            for (int i = 0; i < mapTabs.Count; i++)
            {
                GUI.enabled = TabsUsable;
                bool on = i == activeTab;
                if (GUILayout.Button(Tip(TabTitle(i), "Map tab"), on ? accentStyleButton : GUI.skin.button, GUILayout.ExpandWidth(false), GUILayout.Height(22))) switchTo = i;
                Rect r = GUILayoutUtility.GetLastRect();
                if (e.type == EventType.MouseDown && e.button == 2 && r.Contains(e.mousePosition)) { e.Use(); closeAt = i; }
                if (GUILayout.Button(Tip("×", "Map tab close"), GUI.skin.button, GUILayout.Width(22), GUILayout.Height(22))) closeAt = i;
                GUI.enabled = true;
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            if (switchTo >= 0) { SwitchToTab(switchTo); GUIUtility.ExitGUI(); }
            if (closeAt >= 0) { RequestCloseTab(closeAt); GUIUtility.ExitGUI(); }
        }
    }
}
