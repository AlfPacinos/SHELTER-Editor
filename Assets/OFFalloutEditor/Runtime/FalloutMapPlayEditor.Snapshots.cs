using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The Snapshots side of the history window: keep the map under a name, and open that copy again.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool snapshotsShown;
        private int snapshotsSaved;
        private string snapshotName = "";
        // Read once, not at every draw.
        private List<MapSnapshots.Info> snapshots;

        private void DrawSnapshots()
        {
            if (snapshots == null) snapshots = MapSnapshots.List(MapSnapshots.Dir);
            GUILayout.BeginHorizontal();
            GUILayout.Label(Tip("Name", "Snapshot name"), GUILayout.Width(44f));
            snapshotName = GUILayout.TextField(snapshotName, 60);
            GUILayout.EndHorizontal();
            if (GUILayout.Button(Tip("Save snapshot"), accentStyleButton)) { SaveSnapshot(); GUIUtility.ExitGUI(); }
            if (snapshots.Count == 0) Mini("No snapshots yet. Save one before a big change.");
            foreach (MapSnapshots.Info info in snapshots)
            {
                GUILayout.Label(info.Name, wrapStyle);
                GUILayout.BeginHorizontal();
                OneLine(info.MapName + ", " + info.Created.ToString("d MMM HH:mm", CultureInfo.InvariantCulture), miniStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(Tip("Open", "Open snapshot"), GUILayout.Width(50f))) { OpenSnapshot(info.Name); GUIUtility.ExitGUI(); }
                if (GUILayout.Button(Tip("Delete", "Delete snapshot"), GUILayout.Width(58f))) { AskDeleteSnapshot(info.Name); GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
            }
        }

        private void SaveSnapshot()
        {
            CommitPendingEdit();
            string name = MapSnapshots.Save(MapSnapshots.Dir, snapshotName, map, edges, currentPath, SubtypeResolver, out string error);
            snapshots = null;
            if (name == null) { ShowMessage("Could not save the snapshot", error); return; }
            snapshotName = "";
            snapshotsSaved++;
            GUIUtility.keyboardControl = 0;
            statusMessage = "Saved the snapshot " + name + ". Your map file did not change.";
        }

        /// <summary>In a tab of its own, so the map as it is now stays open too.</summary>
        private void OpenSnapshot(string name)
        {
            string folder = System.IO.Path.Combine(MapSnapshots.Dir, name);
            if (!MapRecovery.TryLoad(folder, SubtypeResolver, out FalloutMap kept, out List<EdgeBlock> keptEdges, out string path, out string error))
            {
                ShowMessage("Could not open the snapshot", error);
                return;
            }
            historyOpen = false;
            CommitPendingEdit();
            ReleasePristineTab();
            ShowRecovered(kept, keptEdges, path);
            canvas.RequestFit();
            if (canvas.Art != null) canvas.Art.Preload(map);
            statusMessage = "Opened the snapshot " + name + " in a new tab. Save puts it in place of " + map.Name + ".";
        }

        private void AskDeleteSnapshot(string name)
        {
            ShowConfirm("Delete this snapshot?", "Delete " + name + "? The map itself does not change.", () =>
            {
                try { MapSnapshots.Delete(MapSnapshots.Dir, name); }
                catch (Exception ex) { ShowMessage("Could not delete the snapshot", ex.Message); }
                snapshots = null;
            });
        }
    }
}
