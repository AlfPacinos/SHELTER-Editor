using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>One change on every map of the game folder: the list, the question, and the open maps that are read again after it.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool batchFixOpen;
        private MapFix batchFix;

        /// <summary>True when the open tab shows the game's copy of a map, not a file of another folder.</summary>
        private bool IsGameCopy(MapTab t)
        {
            return t.Map != null && (string.IsNullOrEmpty(t.Path) || GameFileSystem.SameFolder(t.Path, MapBatch.PathOf(gameFs, t.Name)));
        }

        /// <summary>Maps with unsaved changes are left out: saving them later would take the change away again.</summary>
        private HashSet<string> UnsavedGameMaps()
        {
            CommitPendingEdit();
            StoreActiveTab();
            return new HashSet<string>(mapTabs.Where(t => (t.Dirty || t.PendingCommit) && IsGameCopy(t)).Select(t => t.Name), StringComparer.OrdinalIgnoreCase);
        }

        private bool BatchReady()
        {
            if (gameFs == null || protos == null) { ShowMessage("No game folder", "Choose the game folder first in Options..."); return false; }
            if (moduleEdit != null) { ShowMessage("Go back to the map first", "A cave module is open. Click < Back at the top first."); return false; }
            return true;
        }

        private static string BatchList(MapBatch.Result r)
        {
            return string.Join("\n", r.Changed.Select(c => c.Map + ": " + c.Count)) + (r.Failed.Count == 0 ? "" : "\n\nNot done:\n" + string.Join("\n", r.Failed));
        }

        private void PreviewBatch(string title, Func<bool, ICollection<string>, MapBatch.Result> run)
        {
            if (!BatchReady()) return;
            MapBatch.Result found = run(false, null);
            ShowMessage(title, found.Changed.Count == 0 ? "No map needs it.\n\n" + BatchList(found) : found.Total + " in " + found.Changed.Count + " map(s):\n\n" + BatchList(found));
        }

        private void AskBatch(string title, Func<bool, ICollection<string>, MapBatch.Result> run, Action done)
        {
            if (!BatchReady()) return;
            HashSet<string> unsaved = UnsavedGameMaps();
            MapBatch.Result found = run(false, unsaved);
            string left = unsaved.Count == 0 ? "" : "\n\nLeft out, because they are open with unsaved changes: " + string.Join(", ", unsaved) + ". Save them first to include them.";
            if (found.Changed.Count == 0) { ShowMessage(title, "No map needs it." + left); return; }
            ShowConfirm(title + "?", found.Total + " in " + found.Changed.Count + " map(s). Close the game first.\n\nWritten in " + Path.Combine(gameFs.WriteFolder, "maps")
                + ". Undo does not take this back: old files are kept as .bak." + left + "\n\n" + BatchList(found), () =>
            {
                MapBatch.Result r = run(true, unsaved);
                RereadOpenMaps(r.Changed.Select(c => c.Map));
                done();
                ShowMessage(title, "Changed " + r.Total + " in " + r.Changed.Count + " map(s)." + (r.Failed.Count == 0 ? "" : "\n\n" + BatchList(r)));
            });
        }

        /// <summary>Open maps without unsaved changes show what was written, and start with new undo steps.</summary>
        private void RereadOpenMaps(IEnumerable<string> names)
        {
            var written = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
            StoreActiveTab();
            foreach (MapTab t in mapTabs.Where(t => !t.Dirty && !t.PendingCommit && IsGameCopy(t) && written.Contains(t.Name)).ToList())
            {
                FalloutMap fresh = FalloutMapIO.ReadBytes(gameFs.ReadMapForEdit(t.Name), SubtypeResolver);
                string edg = MapEdgeFile.GetEdgePath(MapBatch.PathOf(gameFs, t.Name));
                byte[] own = File.Exists(edg) ? File.ReadAllBytes(edg) : MapEdgeFile.OfGame(gameFs, t.Name);
                List<EdgeBlock> blocks = own != null ? MapEdgeFile.Read(own) : MapEdgeFile.CreateDefault(fresh);
                MapEdgeFile.EnsureBlocks(blocks, fresh);
                t.Map = fresh; t.Edges = blocks; t.Selected = null;
                t.SavedMap = fresh.Clone(); t.SavedEdges = MapHistory.CloneEdges(blocks);
                t.History = new MapHistory();
                t.History.Reset(fresh, blocks);
                if (!fresh.HasElevation(t.Elevation)) t.Elevation = fresh.PresentElevations().FirstOrDefault();
            }
            if (activeTab >= 0 && activeTab < mapTabs.Count) LoadTab(activeTab);
        }

        /// <summary>In the Check tab: the same safe fix for every map of the game folder.</summary>
        private void DrawBatchFixes()
        {
            Section("All maps of the game");
            if (GUILayout.Button(Tip("Fix exit grids in all maps..."))) { OpenBatchFix(MapFix.ExitGrid); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Fix critter HP in all maps..."))) { OpenBatchFix(MapFix.CritterHp); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Fix edges in all maps..."))) { OpenBatchFix(MapFix.Edges); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Fix start direction in all maps..."))) { OpenBatchFix(MapFix.StartTurn); GUIUtility.ExitGUI(); }
            if (!batchFixOpen) return;
            MapFix fix = batchFix;
            string title = "Fix " + MapFixBatch.NameOf(fix) + " in all maps";
            GUILayout.Label(title + ":", wrapStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Preview all maps"))) { PreviewBatch(title, (write, not) => MapFixBatch.Run(gameFs, protos, fix, write, not)); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Fix all maps"))) { AskBatch(title, (write, not) => MapFixBatch.Run(gameFs, protos, fix, write, not),
                () => batchFixOpen = false); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            if (GUILayout.Button(Tip("Cancel"))) { batchFixOpen = false; GUIUtility.ExitGUI(); }
        }

        private void OpenBatchFix(MapFix fix) { batchFixOpen = true; batchFix = fix; }
    }
}
