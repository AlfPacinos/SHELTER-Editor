using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>On the start screen: copies of unsaved maps that could not be opened when the editor started.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool recoveryOpen;
        private float keptLookNext;
        private List<string> keptCopies = new List<string>();

        private void DrawKeptWork()
        {
            // The disk is not asked on every frame, and the list only changes before a new layout.
            if (Event.current.type == EventType.Layout && Time.realtimeSinceStartup >= keptLookNext)
            {
                keptLookNext = Time.realtimeSinceStartup + 2f;
                keptCopies = new[] { AutosaveDir, RecoveryDir }.SelectMany(root => MapRecovery.ListSnapshots(root).Select(n => Path.Combine(root, n))).ToList();
            }
            if (keptCopies.Count == 0) return;
            if (IntroButton("Recover unsaved work (" + keptCopies.Count + ")", "Recover unsaved work", false)) recoveryOpen = !recoveryOpen;
            if (!recoveryOpen) return;
            foreach (string dir in keptCopies)
            {
                string from = MapRecovery.ReadSourcePath(dir);
                GUILayout.Label(Path.GetFileName(dir).Replace("not opened ", "") + (from != null ? "  -  " + Path.GetFileName(from) : ""), miniWrap);
                DrawMapPreview("recovery:" + dir, () => File.ReadAllBytes(Path.Combine(dir, "recovery.map")), 120f, 75f);
                if (GUILayout.Button(Tip("Open this snapshot"))) { OpenKeptCopy(dir); GUIUtility.ExitGUI(); }
            }
        }

        /// <summary>Opens the kept maps in tabs of their own. The maps that are open now stay open, and the copy stays on the disk.</summary>
        private void OpenKeptCopy(string dir)
        {
            if (moduleEdit != null) { ShowMessage("Go back to the map first", "A cave module is open. Click < Back at the top first."); return; }
            if (!MapRecovery.TryLoad(dir, SubtypeResolver, out FalloutMap kept, out List<EdgeBlock> keptEdges, out string source, out string error))
            {
                ShowMessage("Could not open the copy", error + "\n\nIt may need the game folder it was made with. Choose it in Options... and try again.");
                return;
            }
            CommitPendingEdit();
            ReleasePristineTab();
            StoreActiveTab();
            int first = mapTabs.Count;
            ShowRecovered(kept, keptEdges, source);
            var extras = new List<(FalloutMap map, List<EdgeBlock> edges, string path)>();
            MapRecovery.TryLoadExtras(dir, SubtypeResolver, extras, out _);
            foreach (var e in extras) ShowRecovered(e.map, e.edges, e.path);
            LoadTab(first);
            canvas.RequestFit();
            recoveryOpen = introOpen = false;
            statusMessage = "Opened " + (mapTabs.Count - first) + " kept map(s). Save them to keep them.";
        }
    }
}
