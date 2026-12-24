using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Items and scenery screen: the right side with the pictures and what can be done, and the buttons that open the screen.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool replaceProtoOpen;
        private int replaceProtoFromPid;
        private string replaceProtoTarget = "";
        private bool batchReplaceOpen;
        private int batchReplaceFromPid;
        private string batchReplaceTarget = "";

        private void DrawProtoSide(float width)
        {
            protoSideScroll = GUILayout.BeginScrollView(protoSideScroll);
            Section(protoDraft.Name.Length > 0 ? protoDraft.Name : "(no name)");
            bool item = protoDraft.Type == (int)ObjectType.Item;
            Rect r = GUILayoutUtility.GetRect(width - 20f, 150f, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                DrawRect(r, new Color(0f, 0f, 0f, 0.35f));
                float half = item ? r.width * 0.45f : r.width;
                DrawSprite(new Rect(r.x + 4f, r.y + 4f, half - 8f, r.height - 8f), ProtoPicture(protoDraft.Get("Picture")));
                if (item) DrawSprite(new Rect(r.x + half + 4f, r.y + 4f, r.width - half - 8f, r.height - 8f), ProtoPicture(protoDraft.Get("Inventory picture")));
            }
            // Always the same number of lines: a value can change between Layout and the click that changed it.
            Wrap(protoDraft.Description.Length > 0 ? protoDraft.Description : "(no description)");
            DrawProtoMapUse();
            Section("Good to know");
            foreach (string note in ProtoNotesNow()) Wrap(note);
            Wrap("The kind cannot change. To get " + (item ? "a drug, duplicate a drug." : "a door, duplicate a door."));
            Wrap("People and walls are not on this screen.");
            GUILayout.Space(6);
            Mini("Number 0x" + ((uint)protoInfo.Pid).ToString("X8") + ", texts " + protoInfo.MessageId);
            Mini(ProtoWriter.FileOf(protoInfo));
            Mini(protoOriginal == null ? "Made here: there is no original of it." : gameFs.InDataFolder(ProtoWriter.FileOf(protoInfo)) ? "Your copy is used." : "From the game or a mod.");
            GUILayout.EndScrollView();
        }

        /// <summary>The notes go over all prototypes, so they are made again only when the name changes.</summary>
        private List<string> ProtoNotesNow()
        {
            if (protoNotesFor == protoDraft.Name) return protoNotes;
            // Not between Layout and Repaint: the number of lines must stay the same.
            if (Event.current.type != EventType.Layout) return protoNotes;
            protoNotesFor = protoDraft.Name;
            protoNotes = ProtoCheck.Notes(protos, protoInfo, protoDraft, protoSaved, false);
            if (ProtoCheck.TravelsWithSaves(gameFs, protoInfo.Pid)) protoNotes.Insert(0, "Saved games keep their own copy of this one, because it travels with the player. It cannot be changed, only duplicated.");
            return protoNotes;
        }

        private void DrawProtoMapUse()
        {
            Section("On this map");
            if (map == null) return;
            Mini(protoOnMap == 0 ? "None on this map." : protoOnMap + " on this map, those carried included.");
            Mini(ProtoDirty ? "Save first: maps use what is in the game." : "Maps use what is saved in the game.");
            GUI.enabled = !ProtoDirty;
            if (GUILayout.Button(Tip("Place on map"))) { PlaceProto(); GUIUtility.ExitGUI(); }
            if (protoDraft.Type == (int)ObjectType.Item)
            {
                MapObject holder = ProtoHolder;
                GUILayout.BeginHorizontal();
                GUI.enabled = !ProtoDirty && holder != null;
                if (GUILayout.Button(Tip("Put in the selected container"))) { PutProtoInHolder(); GUIUtility.ExitGUI(); }
                GUILayout.Label("x", GUILayout.Width(12f));
                protoPutCount = Mathf.Clamp(IntBox(protoPutCount), 1, 99999);
                GUILayout.EndHorizontal();
                Mini(holder == null ? "Select a container or a critter on the map first." : "Goes into " + ObjectName(holder) + ".");
            }
            GUI.enabled = !ProtoDirty && protoOutdated > 0;
            if (GUILayout.Button(Tip("Update the objects on this map (" + protoOutdated + ")", "Update the objects on this map"))) { UpdateProtoOnMap(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
        }

        /// <summary>The buttons of the Objects tab. Without a prototype it opens the screen on its list.</summary>
        private void DrawProtoButtons(ProtoInfo p)
        {
            if (p == null) { if (GUILayout.Button(Tip("Items and scenery..."))) { OpenProtoEditor(null); GUIUtility.ExitGUI(); } DrawFixboyButton(); return; }
            if (!ProtoWriter.CanEdit(p.Pid)) return;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Edit...", "Edit prototype"))) { AskOpenProto(p, false); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Duplicate...", "Duplicate prototype"))) { AskOpenProto(p, true); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
        }

        private void AskOpenProto(ProtoInfo p, bool copy) { ConfirmLose(ProtoDirty && protoInfo != p, protoInfo?.Name + " has", () => OpenProtoEditor(p, copy)); }

        /// <summary>In the object inspector: from an object on the map to the prototype behind it.</summary>
        private void DrawProtoOfObject(MapObject o)
        {
            if (protos == null || !protos.TryGet(o.Pid, out ProtoInfo p)) return;
            if (ProtoWriter.CanEdit(o.Pid))
                if (GUILayout.Button(Tip("Edit its prototype..."))) { AskOpenProto(p, false); GUIUtility.ExitGUI(); }
            GUILayout.Space(4);
            if (GUILayout.Button(Tip("Replace this prototype in all maps...")))
            {
                batchReplaceOpen = true;
                batchReplaceFromPid = o.Pid;
                batchReplaceTarget = "";
                GUIUtility.ExitGUI();
            }
            if (batchReplaceOpen && batchReplaceFromPid == o.Pid)
            {
                GUILayout.Label("Replace with (PID or name)");
                batchReplaceTarget = GUILayout.TextField(batchReplaceTarget ?? "", GUILayout.ExpandWidth(true));
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip("Preview all maps")))
                {
                    int targetPid = ResolveProtoPid(batchReplaceTarget);
                    if (targetPid == 0 || targetPid == batchReplaceFromPid)
                    {
                        ShowMessage("Replace prototype", "Type the number or name of the prototype to use instead.");
                    }
                    else
                    {
                        var counts = ProtoReplace.BatchCounts(gameFs, protos, batchReplaceFromPid, targetPid);
                        if (counts.Count == 0) ShowMessage("Replace prototype", "No map in the game folder uses that prototype, or the types do not match.");
                        else
                        {
                            int total = counts.Sum(c => c.Item2);
                            string list = string.Join("\n", counts.Select(c => c.Item1 + ": " + c.Item2));
                            ShowMessage("Replace in all maps", counts.Count + " map(s), " + total + " object(s):\n\n" + list);
                        }
                    }
                    GUIUtility.ExitGUI();
                }
                if (GUILayout.Button(Tip("Replace all maps")))
                {
                    int targetPid = ResolveProtoPid(batchReplaceTarget);
                    if (targetPid == 0 || targetPid == batchReplaceFromPid)
                    {
                        ShowMessage("Replace prototype", "Type the number or name of the prototype to use instead.");
                    }
                    else
                    {
                        var counts = ProtoReplace.BatchCounts(gameFs, protos, batchReplaceFromPid, targetPid);
                        if (counts.Count == 0) ShowMessage("Replace prototype", "No map in the game folder uses that prototype, or the types do not match.");
                        else
                        {
                            int total = counts.Sum(c => c.Item2);
                            var affected = new HashSet<string>(counts.Select(c => c.Item1), StringComparer.OrdinalIgnoreCase);
                            var openAffected = mapTabs
                                .Where(t => affected.Contains(t.Name) || (t.Path != null && affected.Contains(Path.GetFileNameWithoutExtension(t.Path))))
                                .Select(t => t.Name).Distinct().ToList();
                            string text = "Replace " + total + " object(s) in " + counts.Count + " map(s) from " + ProtoDisplayName(batchReplaceFromPid) + " to " + ProtoDisplayName(targetPid) + ".\n\nWrites to the game folder. Old files are kept as .bak, .bak.2 and so on (up to 5 copies). Close the game first.";
                            if (openAffected.Count > 0) text += "\n\nOpen maps that use these files: "
                                + string.Join(", ", openAffected)
                                + ". They are not updated in memory; reopen them to see the changes.";
                            ShowConfirm("Replace in all maps?", text, () =>
                            {
                                int maps, objects;
                                maps = ProtoReplace.BatchApply(gameFs, protos, batchReplaceFromPid, targetPid, out objects);
                                TryRefreshOpenMaps(affected);
                                ShowMessage("Replace in all maps", "Replaced " + objects + " object(s) in " + maps + " map(s). Use backups to undo.");
                                batchReplaceOpen = false;
                            });
                        }
                    }
                    GUIUtility.ExitGUI();
                }
                if (GUILayout.Button(Tip("Cancel"))) { batchReplaceOpen = false; GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
            }
            if (GUILayout.Button(Tip("Replace this prototype in this map...")))
            {
                replaceProtoOpen = true;
                replaceProtoFromPid = o.Pid;
                replaceProtoTarget = "";
                GUIUtility.ExitGUI();
            }
            if (replaceProtoOpen && replaceProtoFromPid == o.Pid)
            {
                GUILayout.Label("Replace with (PID or name)");
                replaceProtoTarget = GUILayout.TextField(replaceProtoTarget ?? "", GUILayout.ExpandWidth(true));
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip("Replace now")))
                {
                    int targetPid = ResolveProtoPid(replaceProtoTarget);
                    if (targetPid == 0 || targetPid == replaceProtoFromPid)
                    {
                        ShowMessage("Replace prototype", "Type the number or name of the prototype to use instead.");
                    }
                    else
                    {
                        int n = ProtoReplace.CountInMap(map, replaceProtoFromPid, targetPid, protos);
                        if (n == 0) ShowMessage("Replace prototype", "No object on this map uses that prototype, or the types do not match.");
                        else
                        {
                            string fromName = ProtoDisplayName(replaceProtoFromPid);
                            string toName = ProtoDisplayName(targetPid);
                            string text = "Replace " + n + " object(s) on this map from " + fromName + " to " + toName + ".\n\nThis changes the map in memory. It can be undone.";
                            ShowConfirm("Replace prototype?", text, () =>
                            {
                                int done = ProtoReplace.ReplaceInMap(map, replaceProtoFromPid, targetPid, protos);
                                MarkDirtyAs("Replace prototype");
                                CommitPendingEdit();
                                history.Commit(map, edges, "Replace prototype");
                                ShowMessage("Replace prototype", "Replaced " + done + " object(s). Use Undo to take it back.");
                                replaceProtoOpen = false;
                            });
                        }
                    }
                    GUIUtility.ExitGUI();
                }
                if (GUILayout.Button(Tip("Cancel"))) { replaceProtoOpen = false; GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
            }
        }

        /// <summary>Finds a prototype pid from a number or a (part of a) name.</summary>
        private string ProtoDisplayName(int pid)
        {
            if (protos != null && protos.TryGet(pid, out ProtoInfo p) && !string.IsNullOrEmpty(p.Name)) return p.Name;
            return "PID 0x" + ((uint)pid).ToString("X8");
        }

        private int ResolveProtoPid(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return 0;
            if (ProtoUsage.TryParsePid(text, out int pid))
            {
                if (protos.TryGet(pid, out ProtoInfo p)) return pid;
            }
            if (protos.Catalog == null) return 0;
            var matches = protos.Catalog.Where(p => !string.IsNullOrEmpty(p.Name) && p.Name.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            return matches.Count == 1 ? matches[0].Pid : 0;
        }
    }
}
