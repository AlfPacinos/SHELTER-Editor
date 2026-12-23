using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Keeps a copy of unsaved work every few minutes, so a crash loses little. The copies stay in Autosave until the next start reads them.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const float AutosaveSeconds = 180f;
        private float autosaveNext;
        private int autosavesDone;

        private static string AutosaveDir { get { return Path.Combine(Application.persistentDataPath, "Autosave"); } }

        private void AutosaveTick()
        {
            if (Time.realtimeSinceStartup < autosaveNext) return;
            autosaveNext = Time.realtimeSinceStartup + AutosaveSeconds;
            if (map == null || mapTabs.Count == 0) return;
            AutosaveNow();
        }

        private void AutosaveNow()
        {
            try
            {
                CommitPendingEdit();
                StoreActiveTab();
                var dirty = mapTabs.Where(t => t.Map != null && (t.Dirty || t.PendingCommit)).ToList();
                if (dirty.Count > 0)
                {
                    if (!MapRecovery.Save(AutosaveDir, dirty[0].Map, dirty[0].Edges, dirty[0].Path, SubtypeResolver, out _)) return;
                    var others = dirty.Skip(1).Select(t => (t.Map, t.Edges, t.Path)).ToList();
                    MapRecovery.SaveExtras(AutosaveDir, others, SubtypeResolver, out _);
                    autosavesDone++;
                }
                KeepText("dialogue.json", graphDirty && graph != null ? graph.ToJson() : null);
                KeepText("character.character", chrDirty && chr != null ? chr.ToJson() : null);
                KeepText("tileset.json", tilesetDirty && tileset != null ? tileset.ToJson() : null);
                KeepText("uses.json", usesDirty && uses != null ? JsonUtility.ToJson(uses) : null);
                KeepText("world_city.txt", worldDirty && worldLocations != null ? worldLocations.Write() : null);
                if (questsDirty && questBook != null)
                {
                    KeepText("quests.txt", questBook.WriteList());
                    questBook.SyncTexts();
                    Directory.CreateDirectory(AutosaveDir);
                    File.WriteAllBytes(Path.Combine(AutosaveDir, "quests.msg"), questBook.QuestTexts.WriteBytes());
                }
                if (fixDirty && fixBook != null)
                {
                    Directory.CreateDirectory(AutosaveDir);
                    File.WriteAllBytes(Path.Combine(AutosaveDir, "fixboy.txt"), fixBook.Write());
                }
            }
            catch (Exception ex) { Debug.LogWarning("S.H.E.L.T.E.R.: autosave stopped: " + ex.Message); }
            autosaveNext = Time.realtimeSinceStartup + AutosaveSeconds;
        }

        private static void KeepText(string name, string text)
        {
            if (text == null) return;
            Directory.CreateDirectory(AutosaveDir);
            SafeFile.WriteText(Path.Combine(AutosaveDir, name), text, false);
        }

        /// <summary>Brings back maps an autosave kept when the editor stopped without closing. Other kept work stays as files for the user.</summary>
        private bool RecoverAutosave(string dir)
        {
            if (!MapRecovery.Exists(dir) || MapRecovery.Exists(RecoveryDir)) return false;
            if (!MapRecovery.TryLoad(dir, SubtypeResolver, out FalloutMap recovered, out List<EdgeBlock> recoveredEdges, out string source, out _)) return false;
            ReleasePristineTab();
            history = new MapHistory();
            ShowMap(recovered, recoveredEdges, source, true, recovered.HasElevation(0) ? 0 : recovered.PresentElevations().FirstOrDefault());
            transferTarget = null;
            history.Reset(map, edges);
            savedMap = null; savedEdges = null;
            canvas.RequestFit();
            if (canvas.Art != null) canvas.Art.Preload(map);
            AddActiveTab();
            var extras = new List<(FalloutMap map, List<EdgeBlock> edges, string path)>();
            if (MapRecovery.TryLoadExtras(dir, SubtypeResolver, extras, out _))
                foreach (var e in extras)
                {
                    ShowMap(e.map, e.edges, e.path, true, e.map.HasElevation(0) ? 0 : e.map.PresentElevations().FirstOrDefault());
                    transferTarget = null;
                    history = new MapHistory(); history.Reset(map, edges);
                    savedMap = null; savedEdges = null;
                    MapEdgeFile.EnsureBlocks(edges, map);
                    AddActiveTab();
                }
            var tables = new List<string>();
            foreach (string name in new[] { "dialogue.json", "character.character", "tileset.json", "uses.json", "world_city.txt", "quests.txt", "quests.msg", "fixboy.txt" })
                if (File.Exists(Path.Combine(dir, name))) tables.Add(name);
            if (mapTabs.Count > 0) LoadTab(0);
            MapRecovery.Clear(dir);
            statusMessage = "Recovered " + mapTabs.Count + " map(s) from the autosave. Save them to keep them.";
            if (tables.Count > 0) ShowMessage("Autosave found", "The editor brought back " + mapTabs.Count + " map(s) from the autosave.\n\nOther unsaved work is kept as files in:\n" + dir + "\n\n" + string.Join("\n", tables.ToArray()));
            return true;
        }

        /// <summary>Removes the autosave copies after a clean close saved everything to the game files or the recovery folder.</summary>
        private void ClearAutosaveIfSaved()
        {
            StoreActiveTab();
            if (mapTabs.Any(t => t.Dirty || t.PendingCommit)) return;
            ClearAutosave();
        }

        private void ClearAutosave()
        {
            try
            {
                if (!Directory.Exists(AutosaveDir)) return;
                foreach (string file in Directory.GetFiles(AutosaveDir)) File.Delete(file);
                MapRecovery.Clear(AutosaveDir);
            }
            catch (Exception) { }
        }
    }
}
