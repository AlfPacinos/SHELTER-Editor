using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Items and scenery screen: saving, copying, and using the result on the open map.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        /// <summary>The copy being named, or null.</summary>
        private ProtoRecord protoCopy;
        private ProtoRecord protoOriginal;
        /// <summary>Earlier versions saved over in this session: objects on the map can still have their values.</summary>
        private readonly Dictionary<int, List<ProtoRecord>> protoBefore = new Dictionary<int, List<ProtoRecord>>();
        private List<string> protoNotes = new List<string>();
        private string protoNotesFor;
        private int protoOnMap, protoOutdated, protoPutCount = 1;

        /// <summary>The slow facts of the right side. Called when another prototype opens, after a save and after a map change.</summary>
        private void RefreshProtoFacts()
        {
            protoNotesFor = null;
            protoOriginal = null;
            protoOnMap = protoOutdated = 0;
            if (protoInfo == null || protoSaved == null) return;
            protoOriginal = ProtoWriter.Original(gameFs, protoInfo);
            if (protoOriginal != null && protoOriginal.Subtype != protoSaved.Subtype) protoOriginal = null;
            if (map == null) return;
            protoOnMap = ProtoMapUpdate.Of(map, protoInfo.Pid).Count();
            protoOutdated = protoOnMap == 0 ? 0 : ProtoMapUpdate.Run(map, protoInfo.Pid, ProtoVersions(), protoSaved, false);
        }

        /// <summary>Every version of the open prototype we know of: the original, the kept .bak, and those of this session.</summary>
        private List<ProtoRecord> ProtoVersions()
        {
            var all = protoBefore.TryGetValue(protoInfo.Pid, out List<ProtoRecord> mine) ? mine.ToList() : new List<ProtoRecord>();
            if (protoOriginal != null) all.Add(protoOriginal);
            string bak = GameList.PathOf(gameFs, ProtoWriter.FileOf(protoInfo)) + ".bak";
            ProtoRecord old = System.IO.File.Exists(bak) ? ProtoRecord.Read(protoSaved.Type, System.IO.File.ReadAllBytes(bak), false) : null;
            if (old != null) all.Add(old);
            return all;
        }

        private const string ProtoShareNote = "The game reads the data folder first. If a mod later brings a newer copy of these files, the game still uses yours.";
        private string ProtoItemNote { get { return PidUtil.TypeOf(protoInfo.Pid) == (int)ObjectType.Item ? "\n\nItem files are read-only on purpose: the game deletes the others when it starts. That mark gets lost when files are sent, so give them to others inside a .dat in the mods folder." : ""; } }

        private void AskSaveProto()
        {
            CommitProtoStep();
            List<string> wrong = ProtoCheck.Problems(gameFs, protos, canvas.Art, protoInfo, protoDraft, protoSaved);
            if (wrong.Count > 0) { ShowMessage("Not ready yet", string.Join("\n", wrong)); return; }
            ShowConfirm("Save " + protoDraft.Name + " to the game?", "Close the game first.\n\nWritten in " + gameFs.WriteFolder + ":\n" + string.Join("\n", ProtoWriter.Files(gameFs, protos, protoInfo, protoDraft, protoSaved)) + "\nOld copies are kept as .bak, .bak.2 and so on (up to 5 copies).\n\n"
                + string.Concat(ProtoCheck.Notes(protos, protoInfo, protoDraft, protoSaved, false).Select(n => n + "\n\n")) + ProtoShareNote + ProtoItemNote, () => SaveProto());
        }

        private bool SaveProto()
        {
            ProtoRecord old = protoSaved.Clone();
            List<string> files;
            try { files = ProtoWriter.Save(gameFs, protos, canvas.Art, protoInfo, protoDraft, protoSaved); }
            catch (Exception ex) { ShowMessage("Could not save " + protoDraft.Name, ex.Message); return false; }
            if (!protoBefore.TryGetValue(protoInfo.Pid, out List<ProtoRecord> before)) protoBefore[protoInfo.Pid] = before = new List<ProtoRecord>();
            before.Add(old);
            Vector2 at = protoFieldScroll;
            ReloadAfterProto(protoInfo.Pid);
            protoFieldScroll = at;
            statusMessage = protoInfo.Name + " saved (" + files.Count + " file(s)).";
            if (protoOutdated > 0) ShowMessage(protoInfo.Name + " saved", protoOutdated + " of the " + protoOnMap + " on this map still have the old picture, light or flags. \"Update the objects on this map\" on the right changes them.");
            return true;
        }

        /// <summary>
        /// Reads the prototypes again and forgets what was made from them. The rest of the game data, and the styles learned from
        /// its maps, did not change and stay.
        /// </summary>
        private void ReloadAfterProto(int open)
        {
            int picked = selectedProto != null ? selectedProto.Pid : -1;
            protos = ProtoDatabase.Load(gameFs);
            selectedProto = picked >= 0 && protos.TryGet(picked, out ProtoInfo s) ? s : null;
            stripCacheKey = null;
            blockerProtoSearched = false;
            artNames = null;
            spriteLists.Clear();
            storageProtoIndex = -1;
            protoNames = null;
            protoListKey = null;
            protoPickKey = null;
            canvasDirty = true;
            if (protos.TryGet(open, out ProtoInfo p)) EditProto(p);
        }

        private void StartProtoCopy()
        {
            if (protoDraft == null) return;
            CommitProtoStep();
            protoPicking = null;
            protoCopy = protoDraft.Clone();
            protoFieldScroll = Vector2.zero;
        }

        private void DrawProtoCopy()
        {
            Section("Duplicate " + protoSaved.Name);
            Wrap("The copy is a new " + protoInfo.SubtypeName.ToLowerInvariant() + " with a number of its own. It starts with the same values, and you can change them all afterwards. The old one stays as it is.");
            GUILayout.Space(6);
            DrawProtoTexts(protoCopy);
            foreach (string note in ProtoCheck.Notes(protos, protoInfo, protoCopy, protoSaved, true)) Box(note);
            if (ProtoDirty) Box("The changes you have not saved go into the copy, not into " + protoSaved.Name + ".");
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUI.enabled = !gameFs.IsFallout1;
            if (GUILayout.Button(Tip("Make the copy..."), accentStyleButton, GUILayout.Width(150f))) { AskDuplicateProto(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            if (GUILayout.Button(Tip("Cancel", "Cancel the copy"), GUILayout.Width(80f))) { protoCopy = null; GUIUtility.ExitGUI(); }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            if (gameFs.IsFallout1) Box("Fallout 1: you can only look here. Saving was only checked for Fallout 2.");
        }

        private void AskDuplicateProto()
        {
            List<string> wrong = ProtoCheck.Problems(gameFs, protos, canvas.Art, null, protoCopy, protoSaved);
            if (protoCopy.SameText(protoSaved)) wrong.Add("Give the copy a name or a description of its own, or you cannot tell them apart.");
            if (wrong.Count > 0) { ShowMessage("Not ready yet", string.Join("\n", wrong)); return; }
            ShowConfirm("Add " + protoCopy.Name + " to the game?", "Close the game first.\n\nWritten in " + gameFs.WriteFolder + ": a new file in proto/" + ProtoWriter.FolderOf(protoInfo.Pid) + ", its texts in " + ProtoWriter.TextsOf(protoInfo.Pid)
                + ", and a new line at the end of " + ProtoWriter.ListOf(protoInfo.Pid) + ". No old number moves, so your maps stay right. Old copies of each list are kept as .bak, .bak.2 and so on (up to 5 copies).\n\nThis cannot be undone here. A map that uses it needs all three files.\n\n" + ProtoShareNote + ProtoItemNote, () => DuplicateProto());
        }

        private bool DuplicateProto()
        {
            int pid;
            var files = new List<string>();
            try { pid = ProtoWriter.Duplicate(gameFs, protos, canvas.Art, protoInfo, protoCopy, protoSaved, files); }
            catch (Exception ex) { ShowMessage("The copy was not made", ex.Message); return false; }
            protoListSearch = "";
            protoListKind = 0;
            ReloadAfterProto(pid);
            ShowProtoRow();
            ShowMessage(protoInfo.Name + " is in the game", "Its number is " + PidUtil.Low24(pid) + ". It is open now: change what you like and save, or put it on the map.\n\nA map that uses it needs these files:\n" + string.Join("\n", files));
            return true;
        }

        private void PlaceProto()
        {
            selectedProto = protoInfo;
            tool = ToolMode.Object;
            protoEditorOpen = false;
            pendingTab = SideTab.Objects;
            hasPendingTab = true;
            statusMessage = "Click the map to place " + protoInfo.Name + ".";
        }

        /// <summary>The selected container or critter, when the open prototype can go into it.</summary>
        private MapObject ProtoHolder { get { return map != null && selectedObject != null && protoInfo != null && PidUtil.TypeOf(protoInfo.Pid) == (int)ObjectType.Item && InventorySorter.CanHold(selectedObject, protos) ? selectedObject : null; } }

        private void PutProtoInHolder()
        {
            StartMapStep();
            MapObjectFactory.AddInventoryItem(map, ProtoHolder, protoInfo, protoPutCount);
            EndMapStep();
            statusMessage = "Put " + protoPutCount + " x " + protoInfo.Name + " into " + ObjectName(ProtoHolder) + ".";
            RefreshProtoFacts();
        }

        private void UpdateProtoOnMap()
        {
            StartMapStep();
            var had = new List<(MapObject o, List<int> hexes, List<MapObject> blockers)>();
            if (autoWallBlockers) foreach (MapObject o in map.AllTopLevelObjects().Where(o => o.Pid == protoInfo.Pid).ToList()) had.Add((o, SceneryBlockers.Hexes(o, protos, canvas.Art, out _), SceneryBlockers.Of(map, o, protos, canvas.Art, out _)));
            int n = ProtoMapUpdate.Run(map, protoInfo.Pid, ProtoVersions(), protoSaved, true);
            // Another picture or flag can need other blockers.
            foreach (var h in had)
            {
                if (new HashSet<int>(h.hexes).SetEquals(SceneryBlockers.Hexes(h.o, protos, canvas.Art, out _))) continue;
                foreach (MapObject b in h.blockers) map.RemoveObject(b);
                SceneryBlockers.PutAgain(map, h.o, protos, canvas.Art, h.blockers);
            }
            EndMapStep();
            statusMessage = n + " object(s) on this map updated. Undo on the map takes it back.";
            RefreshProtoFacts();
        }

        /// <summary>What is done between these two is one step of the map's own undo.</summary>
        private void StartMapStep() { CommitPendingEdit(); history.BreakGroup(); }
        private void EndMapStep() { MarkDirty(); CommitPendingEdit(); history.BreakGroup(); }
    }
}
