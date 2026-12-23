using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Keeps the unsaved work of every open map tab when the editor closes, and brings it back next time.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void KeepUnsavedMap(string dir)
        {
            if (moduleEdit != null)
            {
                if (dirty || pendingCommit) SaveModule(true);
                EndModuleEdit();
            }
            if (map == null) return;
            CommitPendingEdit();
            StoreActiveTab();
            // Every tab with unsaved work is kept. The open map comes first; when it is saved, the first unsaved one takes its place.
            var unsaved = new List<MapTab>();
            if (activeTab >= 0 && activeTab < mapTabs.Count) unsaved.Add(mapTabs[activeTab]);
            else unsaved.Add(new MapTab { Map = map, Edges = edges, Path = currentPath, Dirty = dirty, History = history });
            unsaved.AddRange(mapTabs.Where(t => t != unsaved[0]));
            unsaved = unsaved.Where(t => t.Map != null && (t.Dirty || t.PendingCommit)).ToList();
            if (unsaved.Count == 0) return;
            if (recoveryFailed) { MapRecovery.SetAside(dir); recoveryFailed = false; }
            MapTab first = unsaved[0];
            string error;
            if (!MapRecovery.Save(dir, first.Map, first.Edges, first.Path, SubtypeResolver, out error))
            {
                Debug.LogWarning("S.H.E.L.T.E.R.: could not keep a copy of the unsaved map: " + error);
                return;
            }
            first.Dirty = first.PendingCommit = false;
            // Written also without other tabs, because it takes away the files of an older copy.
            var others = unsaved.Skip(1).Select(t => (t.Map, t.Edges, t.Path)).ToList();
            if (MapRecovery.SaveExtras(dir, others, SubtypeResolver, out error)) foreach (MapTab t in unsaved) t.Dirty = t.PendingCommit = false;
            else Debug.LogWarning("S.H.E.L.T.E.R.: could not keep the other unsaved maps: " + error);
            // The last undo steps of every kept tab come back with it, so Undo works after a new start. After SaveExtras, which removes old ones.
            // Tab number 0 is the first map (the one MapRecovery.Save keeps); the extras follow in their order (tab_0, tab_1 ...).
            for (int i = 0; i < unsaved.Count; i++)
            {
                var steps = unsaved[i].History.Snapshots();
                int from = System.Math.Max(0, steps.Count - MapRecovery.MostUndo);
                if (steps.Count > from) MapRecovery.SaveUndo(dir, i, steps.GetRange(from, steps.Count - from), SubtypeResolver, out _);
            }
            if (activeTab < 0 || !mapTabs[activeTab].Dirty) dirty = false;
        }

        /// <summary>Brings back the other unsaved maps that were kept, each in a tab of its own.</summary>
        private bool RecoverExtraTabs(string dir)
        {
            int own = activeTab;
            var extras = new List<(FalloutMap map, List<EdgeBlock> edges, string path)>();
            if (!MapRecovery.TryLoadExtras(dir, SubtypeResolver, extras, out string problem))
            {
                ShowMessage("Another unsaved map could not be opened", problem + "\n\nThe copies are safe in:\n" + dir);
                if (extras.Count == 0) return false;
            }
            for (int i = 0; i < extras.Count; i++)
            {
                var e = extras[i];
                ShowMap(e.map, e.edges, e.path, true, e.map.HasElevation(0) ? 0 : e.map.PresentElevations().FirstOrDefault());
                transferTarget = null;
                history = new MapHistory(); history.Reset(map, edges);
                var keptUndo = new List<(FalloutMap Map, List<EdgeBlock> Edges)>();
                if (MapRecovery.TryLoadUndo(dir, i + 1, map.Name, SubtypeResolver, keptUndo, out _) && keptUndo.Count > 0) history.RestoreUndo(map, edges, keptUndo);
                savedMap = null; savedEdges = null;
                MapEdgeFile.EnsureBlocks(edges, map);
                if (canvas.Art != null) canvas.Art.Preload(map);
                AddActiveTab();
            }
            if (extras.Count == 0) return true;
            LoadTab(own);
            statusMessage = "Recovered " + (extras.Count + 1) + " unsaved maps. Save them to keep them.";
            canvas.RequestFit();
            return problem == null;
        }
    }
}
