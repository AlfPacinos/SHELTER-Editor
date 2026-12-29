using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Keeps a copy of unsaved work every few minutes, so a crash loses little. A normal close takes the copies away.</summary>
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
            KeepProjectPlace();
        }

        private void AutosaveNow()
        {
            // In a cave module the open map is the module, not the map of the tab.
            if (moduleEdit != null) return;
            try
            {
                CommitPendingEdit();
                StoreActiveTab();
                var dirty = mapTabs.Where(t => t.Map != null && (t.Dirty || t.PendingCommit)).ToList();
                // Copies of maps that are saved by now would come back as old maps after a crash.
                if (dirty.Count == 0) MapRecovery.Clear(AutosaveDir);
                else if (MapRecovery.Save(AutosaveDir, dirty[0].Map, dirty[0].Edges, dirty[0].Path, SubtypeResolver, out string error))
                {
                    MapRecovery.SaveExtras(AutosaveDir, dirty.Skip(1).Select(t => (t.Map, t.Edges, t.Path)).ToList(), SubtypeResolver, out _);
                    autosavesDone++;
                }
                else Debug.LogWarning("S.H.E.L.T.E.R.: autosave could not keep the map: " + error);
                KeepOtherWork();
            }
            catch (Exception ex) { Debug.LogWarning("S.H.E.L.T.E.R.: autosave stopped: " + ex.Message); }
        }

        private static readonly string[] OtherFiles =
            { "dialogue.json", "character.character", "head.talkinghead", "tileset.json", "uses.json", "world_city.txt", "quests.txt", "quests.msg", "quests.stages", "fixboy.txt" };

        /// <summary>Unsaved work of the other screens, as files. What is saved by now goes away.</summary>
        private void KeepOtherWork()
        {
            if (worldPainting != null && !paintStroke && worldPainting.Unkept) KeepPainting();
            KeepText("dialogue.json", graphDirty && graph != null ? graph.ToJson() : null);
            KeepText("character.character", chrDirty && chr != null ? chr.ToJson() : null);
            KeepText("head.talkinghead", thdDirty && thd != null ? thd.ToJson() : null);
            KeepText("tileset.json", tilesetDirty && tileset != null ? tileset.ToJson() : null);
            KeepText("uses.json", usesDirty && uses != null ? JsonUtility.ToJson(uses) : null);
            KeepText("world_city.txt", worldDirty && worldLocations != null ? worldLocations.Write() : null);
            bool quests = questsDirty && questBook != null;
            KeepText("quests.txt", quests ? questBook.WriteList() : null);
            KeepText("quests.stages", quests ? questBook.WriteStages() : null);
            if (quests) questBook.SyncTexts();
            KeepBytes("quests.msg", quests ? questBook.QuestTexts.WriteBytes() : null);
            KeepBytes("fixboy.txt", fixDirty && fixBook != null ? fixBook.Write() : null);
            KeepBytes("perks.ini", perksDirty && perkBook != null ? perkBook.Write() : null);
        }

        private static void KeepText(string name, string text) { KeepBytes(name, text == null ? null : new UTF8Encoding(false).GetBytes(text)); }

        private static void KeepBytes(string name, byte[] data)
        {
            string path = Path.Combine(AutosaveDir, name);
            if (data == null) { if (File.Exists(path)) File.Delete(path); return; }
            Directory.CreateDirectory(AutosaveDir);
            SafeFile.Write(path, data, false);
        }

        /// <summary>Brings back maps an autosave kept when the editor stopped without closing.</summary>
        private bool RecoverAutosave(string dir)
        {
            if (!MapRecovery.Exists(dir)) return false;
            FalloutMap recovered;
            List<EdgeBlock> recoveredEdges;
            string source;
            if (MapRecovery.Exists(RecoveryDir) || !MapRecovery.TryLoad(dir, SubtypeResolver, out recovered, out recoveredEdges, out source, out _))
            {
                // Out of the way, or the next autosave would write over it.
                MapRecovery.SetAside(dir);
                ShowMessage("An autosave could not be opened", "The copy is safe in a folder of its own in:\n" + dir);
                return false;
            }
            ReleasePristineTab();
            int first = mapTabs.Count;
            ShowRecovered(recovered, recoveredEdges, source);
            var extras = new List<(FalloutMap map, List<EdgeBlock> edges, string path)>();
            bool all = MapRecovery.TryLoadExtras(dir, SubtypeResolver, extras, out _);
            foreach (var e in extras) ShowRecovered(e.map, e.edges, e.path);
            LoadTab(first);
            canvas.RequestFit();
            if (all) MapRecovery.Clear(dir); else MapRecovery.SetAside(dir);
            statusMessage = "Brought back " + (mapTabs.Count - first) + " map(s) from the autosave. Save them to keep them.";
            return true;
        }

        private void ShowRecovered(FalloutMap kept, List<EdgeBlock> keptEdges, string path)
        {
            history = new MapHistory();
            ShowMap(kept, keptEdges, path, true, kept.HasElevation(0) ? 0 : kept.PresentElevations().FirstOrDefault());
            transferTarget = null;
            MapEdgeFile.EnsureBlocks(edges, map);
            history.Reset(map, edges);
            savedMap = null; savedEdges = null;
            AddActiveTab();
        }

        /// <summary>Other unsaved work goes into a folder with the date, and the user hears where it is.</summary>
        private void RecoverOtherWork(string dir)
        {
            List<string> files = OtherFiles.Where(name => File.Exists(Path.Combine(dir, name))).ToList();
            if (files.Count == 0) return;
            try
            {
                string to = Path.Combine(dir, "kept " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss"));
                Directory.CreateDirectory(to);
                foreach (string name in files) File.Move(Path.Combine(dir, name), Path.Combine(to, name));
                ShowMessage("Unsaved work was kept", "When the editor closed, this was not saved:\n" + string.Join("\n", files.ToArray()) + "\n\nIt is in:\n" + to
                    + "\n\nA dialogue, a character and a tileset can be loaded again on their own screens.");
            }
            catch (Exception ex) { Debug.LogWarning("S.H.E.L.T.E.R.: could not move the kept work: " + ex.Message); }
        }

        /// <summary>At a normal close the maps are in the recovery folder. Other unsaved work stays for the next start.</summary>
        private void CloseAutosave()
        {
            try
            {
                KeepOtherWork();
                StoreActiveTab();
                if (!mapTabs.Any(t => t.Dirty || t.PendingCommit)) MapRecovery.Clear(AutosaveDir);
            }
            catch (Exception ex) { Debug.LogWarning("S.H.E.L.T.E.R.: could not tidy the autosave: " + ex.Message); }
        }
    }
}
