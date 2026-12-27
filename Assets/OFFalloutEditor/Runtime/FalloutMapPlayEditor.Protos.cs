using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Items and scenery screen: every value of a prototype, and copies under a new name. This part keeps the list, the bar and undo.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] ProtoKindNames = { "Items", "Scenery" };
        private static readonly string[] ItemKindNames = { "All kinds", "Armor", "Container", "Drug", "Weapon", "Ammo", "Misc item", "Key" };
        private static readonly string[] SceneryKindNames = { "All kinds", "Door", "Stairs", "Elevator", "Ladder up", "Ladder down", "Other scenery" };
        private const float ProtoRowH = 44f;

        private bool protoEditorOpen;
        private ProtoInfo protoInfo;
        /// <summary>The prototype as it is being edited, and as the game has it.</summary>
        private ProtoRecord protoDraft, protoSaved;
        private ProtoRecord protoState;
        private bool protoTouched;
        private int protoKeyboard;
        private SnapshotUndo<ProtoRecord> protoUndo = new SnapshotUndo<ProtoRecord>(r => r.Clone());
        private ProtoNames protoNames;
        private int protoListType, protoListKind;
        private string protoListSearch = "", protoListKey;
        private List<ProtoRow> protoRows = new List<ProtoRow>();
        private Vector2 protoListScroll, protoFieldScroll, protoSideScroll;

        private sealed class ProtoRow { public ProtoInfo Info; public string Line; }

        private bool ProtoDirty { get { return protoDraft != null && !protoDraft.Same(protoSaved); } }
        private ProtoNames ProtoWords { get { return protoNames ?? (protoNames = new ProtoNames(gameFs, protos)); } }

        /// <summary>Opens the screen on a prototype, or on the one that was open last.</summary>
        private void OpenProtoEditor(ProtoInfo p, bool copy = false)
        {
            if (gameFs == null || protos == null || canvas.Art == null) { ShowMessage("Load the game folder first", "Items and scenery belong to the game. Choose your Fallout folder in Options... > Game folder"); return; }
            if (p == null) p = protoInfo != null && protos.TryGet(protoInfo.Pid, out ProtoInfo last) ? last : protos.Catalog.FirstOrDefault(c => ProtoWriter.CanEdit(c.Pid) && c.Subtype == 3);
            // Another game folder was loaded: what was open belongs to the old one.
            if (protoInfo != null && !protos.Catalog.Contains(protoInfo)) CloseProto();
            protoEditorOpen = true;
            if (p == null) return;
            if (protoInfo != p || protoDraft == null)
            {
                EditProto(p);
                protoListType = PidUtil.TypeOf(p.Pid) == (int)ObjectType.Item ? 0 : 1;
                protoListKind = 0;
                protoListSearch = "";
                ShowProtoRow();
            }
            else RefreshProtoFacts();
            if (copy) StartProtoCopy();
        }

        private void EditProto(ProtoInfo p)
        {
            protoInfo = p;
            protoSaved = ProtoWriter.Load(gameFs, p);
            protoDraft = protoSaved?.Clone();
            protoState = protoSaved?.Clone();
            protoUndo.Clear();
            protoTouched = false;
            protoCopy = null;
            protoPicking = null;
            protoTypingKey = null;
            openChoiceKey = null;
            protoFieldScroll = protoSideScroll = Vector2.zero;
            GUIUtility.keyboardControl = 0;
            RefreshProtoFacts();
        }

        private void CloseProto()
        {
            protoInfo = null;
            protoDraft = protoSaved = protoState = protoCopy = null;
            protoPickKey = null;
            protoNames = null;
            protoListKey = null;
            protoBefore.Clear();
        }

        /// <summary>Call after any change to the draft. A typed number or word becomes one undo step.</summary>
        private void TouchProto() { protoTouched = true; }

        private void CommitProtoStep()
        {
            if (!protoTouched || protoDraft == null) return;
            protoTouched = false;
            if (protoDraft.Same(protoState)) return;
            protoUndo.Push(protoState);
            protoState = protoDraft.Clone();
        }

        private void UndoProto(bool redo)
        {
            CommitProtoStep();
            ProtoRecord back = redo ? protoUndo.Redo(protoState) : protoUndo.Undo(protoState);
            if (back == null) return;
            protoState = back.Clone();
            protoDraft = back.Clone();
            protoTypingKey = null;
            GUIUtility.keyboardControl = 0;
        }

        /// <summary>Puts other values into the draft as one undo step: the saved ones, or the original ones.</summary>
        private void ReplaceProtoDraft(ProtoRecord with)
        {
            CommitProtoStep();
            protoDraft = with.Clone();
            protoTypingKey = null;
            GUIUtility.keyboardControl = 0;
            TouchProto();
            CommitProtoStep();
        }

        private void DrawProtoEditor()
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown && (e.control || e.command) && GUIUtility.keyboardControl == 0 && protoDraft != null && protoCopy == null)
            {
                if (e.keyCode == KeyCode.Z) { UndoProto(e.shift); e.Use(); }
                else if (e.keyCode == KeyCode.Y) { UndoProto(true); e.Use(); }
            }
            // Leaving a box ends its undo step.
            if (e.type == EventType.Repaint && GUIUtility.hotControl == 0 && (GUIUtility.keyboardControl == 0 || GUIUtility.keyboardControl != protoKeyboard)) { CommitProtoStep(); protoKeyboard = GUIUtility.keyboardControl; }
            DrawProtoBar();
            float top = TopBarHeight - 24f, listW = 262f, sideW = Mathf.Clamp(UiWidth * 0.28f, 290f, 400f), h = UiHeight - top;
            GUILayout.BeginArea(new Rect(0, top, listW, h), panelStyle);
            DrawProtoList();
            KeepTip(); GUILayout.EndArea();
            GUILayout.BeginArea(new Rect(listW + 6f, top, UiWidth - listW - sideW - 12f, h), panelStyle);
            protoFieldScroll = GUILayout.BeginScrollView(protoFieldScroll);
            if (protoInfo == null) Wrap("Click an item or a piece of scenery in the list.");
            else if (protoDraft == null) Wrap("The file of this one has an unusual length, so its values cannot be shown: " + ProtoWriter.FileOf(protoInfo));
            else if (protoCopy != null) DrawProtoCopy();
            else DrawProtoFields();
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
            GUILayout.BeginArea(new Rect(UiWidth - sideW, top, sideW, h), panelStyle);
            if (protoPicking != null && protoDraft != null) DrawProtoPicker(sideW - 24f);
            else if (protoDraft != null) DrawProtoSide(sideW - 24f);
            KeepTip(); GUILayout.EndArea();
        }

        private void DrawProtoBar()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { ConfirmLose(ProtoDirty, protoInfo?.Name + " has", LeaveProtoEditor); GUIUtility.ExitGUI(); }
            Divider();
            bool can = protoDraft != null && protoCopy == null && !gameFs.IsFallout1;
            GUI.enabled = can && ProtoDirty;
            if (GUILayout.Button(Tip("Save to game...", "Save prototype"))) { AskSaveProto(); GUIUtility.ExitGUI(); }
            GUI.enabled = can;
            if (GUILayout.Button(Tip("Duplicate...", "Duplicate prototype"), accentStyleButton)) { StartProtoCopy(); GUIUtility.ExitGUI(); }
            Divider();
            GUI.enabled = can && (protoUndo.CanUndo || protoTouched);
            if (GUILayout.Button(Tip("Undo", "Undo prototype"))) { UndoProto(false); GUIUtility.ExitGUI(); }
            GUI.enabled = can && protoUndo.CanRedo;
            if (GUILayout.Button(Tip("Redo", "Redo prototype"))) { UndoProto(true); GUIUtility.ExitGUI(); }
            Divider();
            GUI.enabled = can && ProtoDirty;
            if (GUILayout.Button(Tip("Back to saved"))) { ReplaceProtoDraft(protoSaved); GUIUtility.ExitGUI(); }
            GUI.enabled = can && protoOriginal != null && !protoDraft.Same(protoOriginal);
            if (GUILayout.Button(Tip("Restore the original"))) { ReplaceProtoDraft(protoOriginal); statusMessage = "The original values are back. Save to write them."; GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            if (protoDraft != null) OneLine(gameFs.IsFallout1 ? "Fallout 1: look only" : ProtoDirty ? "unsaved" : "saved", ProtoDirty ? accentStyle : miniStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
        }

        private void LeaveProtoEditor()
        {
            protoEditorOpen = false;
            if (protoSaved != null && ProtoDirty) EditProto(protoInfo);
            protoCopy = null;
        }

        private List<ProtoRow> ProtoRows()
        {
            string search = protoListSearch.Trim().ToLowerInvariant(), key = protoListType + "/" + protoListKind + "/" + search;
            if (key == protoListKey) return protoRows;
            protoListKey = key;
            int type = protoListType == 0 ? (int)ObjectType.Item : (int)ObjectType.Scenery;
            var firstOfFile = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var mine = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string folder = GameList.PathOf(gameFs, "proto/" + (type == 0 ? "items" : "scenery"));
            if (System.IO.Directory.Exists(folder)) foreach (string f in System.IO.Directory.GetFiles(folder, "*.pro")) mine.Add(System.IO.Path.GetFileName(f));
            protoRows = new List<ProtoRow>();
            foreach (ProtoInfo p in protos.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == type))
            {
                int no = PidUtil.Low24(p.Pid);
                string same = firstOfFile.TryGetValue(p.FileName, out int first) ? ", same as no. " + first : "";
                if (same.Length == 0) firstOfFile[p.FileName] = no;
                if (protoListKind > 0 && p.Subtype != protoListKind - 1) continue;
                if (search.Length > 0 && !(p.Name + " " + p.SubtypeName + " " + p.FileName + " " + ((uint)p.Pid).ToString("X8")).ToLowerInvariant().Contains(search) && no.ToString() != search) continue;
                protoRows.Add(new ProtoRow { Info = p, Line = p.SubtypeName + ", no. " + no + same + (mine.Contains(p.FileName) ? ", changed" : "") });
            }
            return protoRows;
        }

        /// <summary>Scrolls the list to the open prototype.</summary>
        private void ShowProtoRow()
        {
            int at = ProtoRows().FindIndex(r => r.Info == protoInfo);
            protoListScroll = new Vector2(0f, Mathf.Max(0f, (at - 4) * ProtoRowH));
        }

        private void DrawProtoList()
        {
            int type = GUILayout.SelectionGrid(protoListType, UiTips.Tips(ProtoKindNames, "Prototypes:"), 2);
            if (type != protoListType) { protoListType = type; protoListKind = 0; protoListScroll = Vector2.zero; openChoiceKey = null; GUIUtility.ExitGUI(); }
            string typed = GUILayout.TextField(protoListSearch);
            if (typed != protoListSearch) { protoListSearch = typed; protoListScroll = Vector2.zero; }
            string[] kinds = protoListType == 0 ? ItemKindNames : SceneryKindNames;
            if (GUILayout.Button(Tip(kinds[protoListKind], "Kind of prototype"))) { openChoiceKey = openChoiceKey == "protokind" ? null : "protokind"; GUIUtility.ExitGUI(); }
            if (openChoiceKey == "protokind")
                for (int i = 0; i < kinds.Length; i++)
                    if (GUILayout.Button((i == protoListKind ? "> " : "   ") + kinds[i])) { protoListKind = i; protoListScroll = Vector2.zero; openChoiceKey = null; GUIUtility.ExitGUI(); }
            List<ProtoRow> rows = ProtoRows();
            Mini(rows.Count + " found. Search by name or number.");
            protoListScroll = GUILayout.BeginScrollView(protoListScroll);
            Rect all = GUILayoutUtility.GetRect(200f, rows.Count * ProtoRowH, GUILayout.ExpandWidth(true));
            // Only the rows in sight: there are thousands.
            int from = Mathf.Max(0, (int)(protoListScroll.y / ProtoRowH) - 1), to = Mathf.Min(rows.Count, from + (int)(UiHeight / ProtoRowH) + 3);
            for (int i = from; i < to; i++)
            {
                var r = new Rect(all.x, all.y + i * ProtoRowH, all.width, ProtoRowH - 3f);
                ProtoRow row = rows[i];
                if (Event.current.type == EventType.Repaint)
                {
                    DrawRect(r, row.Info == protoInfo ? new Color(0.87f, 0.62f, 0.2f, 0.4f) : new Color(1f, 1f, 1f, 0.05f));
                    DrawSprite(new Rect(r.x + 2f, r.y + 2f, 46f, r.height - 4f), thumbs.ForObject(canvas.Art, row.Info.Fid, 0));
                    GUI.Label(new Rect(r.x + 52f, r.y + 2f, r.width - 54f, 20f), row.Info.Name, overlayStyle);
                    GUI.Label(new Rect(r.x + 52f, r.y + 20f, r.width - 54f, 18f), row.Line, overlaySmallStyle);
                }
                if (Event.current.type != EventType.MouseDown || Event.current.button != 0 || !r.Contains(Event.current.mousePosition)) continue;
                Event.current.Use();
                if (row.Info != protoInfo) ConfirmLose(ProtoDirty, protoInfo?.Name + " has", () => EditProto(row.Info));
                GUIUtility.ExitGUI();
            }
            GUILayout.EndScrollView(); MarkLast(GuideTarget.List, 0);
        }
    }
}
