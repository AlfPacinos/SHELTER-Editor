using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>"Use an item on it...": opening, undo, the bar, and putting the script in the game.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool usesOpen, usesDirty;
        private SceneryScript uses;
        private MapObject usesOn;
        private int selUse;
        private readonly SnapshotUndo<string> usesUndo = new SnapshotUndo<string>(s => s);
        private string usesState;
        private Vector2 usesListScroll, usesEditScroll;
        private GameFileSystem usesFlagFor;
        private int usesFlagPid = -1;
        private bool usesByHand;
        /// <summary>The script the object had that was not made here, or empty.</summary>
        private string usesHad = "";

        private SceneryRule Use { get { return uses != null && selUse >= 0 && selUse < uses.Rules.Count ? uses.Rules[selUse] : null; } }

        /// <summary>The button in the Objects tab, for scenery.</summary>
        private void DrawUsesButton(MapObject o)
        {
            if (o.ObjectType != ObjectType.Scenery || gameFs == null || gameFs.IsFallout1 || protos == null) return;
            if (GUILayout.Button(Tip("Use an item on it..."))) { OpenUses(o); GUIUtility.ExitGUI(); }
        }

        private void OpenUses(MapObject o)
        {
            if (usesDirty && usesOn == o && uses != null) { usesOpen = true; return; }
            ConfirmLose(usesDirty, "script for " + uses?.Title + " has", () => LoadUses(o));
        }

        private void LoadUses(MapObject o)
        {
            try
            {
                string name = o.ScriptIndex >= 0 ? protos.ScriptName(o.ScriptIndex) : null;
                SceneryScript made = string.IsNullOrEmpty(name) ? null : SceneryScript.Load(gameFs, Path.GetFileNameWithoutExtension(name));
                if (made != null) made.ScriptIndex = o.ScriptIndex;
                if (o.ObjectType == ObjectType.Critter) made = DayOf(o, Path.GetFileNameWithoutExtension(name ?? ""), made);
                uses = made ?? SceneryScript.Create(ObjectName(o), SceneryScript.FreeName(ObjectName(o), DialogueSetup.Lines(gameFs)));
                usesHad = made != null ? made.BaseName : Path.GetFileNameWithoutExtension(name ?? "");
                if (made == null) uses.BaseName = usesHad;
                usesOn = o;
                usesUndo.Clear();
                usesState = JsonUtility.ToJson(uses);
                usesDirty = false;
                selUse = 0;
                usesOpen = true;
                dayOpen = false;
                usesFlagPid = -1;
                EnsureRuleData();
            }
            catch (Exception ex) { ShowMessage("Could not open the script", ex.Message); }
        }

        /// <summary>Names of variables and quests, for the conditions and results.</summary>
        private void EnsureRuleData()
        {
            if (gameNames == null) gameNames = GameNames.Load(gameFs);
            if (questBook == null) questBook = QuestBook.Load(gameFs);
        }

        /// <summary>A change is one step to undo once the mouse and the keyboard are done with it.</summary>
        private void TrackUses(bool force)
        {
            if (!force && (Event.current.type != EventType.Repaint || GUIUtility.keyboardControl != 0)) return;
            string now = JsonUtility.ToJson(uses);
            if (now == usesState) return;
            usesUndo.Push(usesState);
            usesState = now;
            usesDirty = true;
        }

        private void UndoUses(bool redo)
        {
            TrackUses(true);
            string back = redo ? usesUndo.Redo(usesState) : usesUndo.Undo(usesState);
            if (back == null) return;
            usesState = back;
            int line = uses.ScriptIndex;
            uses = JsonUtility.FromJson<SceneryScript>(back);
            uses.ScriptIndex = line;
            usesState = JsonUtility.ToJson(uses);
            usesDirty = true;
            selUse = Mathf.Clamp(selUse, 0, Mathf.Max(0, uses.Rules.Count - 1));
            GUIUtility.keyboardControl = 0;
        }

        private void DrawUses()
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown && (e.control || e.command) && GUIUtility.keyboardControl == 0)
            {
                if (e.keyCode == KeyCode.Z) { UndoUses(e.shift); e.Use(); }
                else if (e.keyCode == KeyCode.Y) { UndoUses(true); e.Use(); }
            }
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { TrackUses(true); usesOpen = false; GUIUtility.ExitGUI(); }
            Divider();
            if (GUILayout.Button(Tip("Add a use"))) { uses.AddRule(); selUse = uses.Rules.Count - 1; GUIUtility.ExitGUI(); }
            GUI.enabled = Use != null;
            if (GUILayout.Button(Tip("Delete use"))) { uses.Remove(Use); selUse = Mathf.Max(0, selUse - 1); GUIUtility.ExitGUI(); }
            GUI.enabled = usesUndo.CanUndo;
            if (GUILayout.Button(Tip("Undo"))) { UndoUses(false); GUIUtility.ExitGUI(); }
            GUI.enabled = usesUndo.CanRedo;
            if (GUILayout.Button(Tip("Redo"))) { UndoUses(true); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            Divider();
            if (GUILayout.Button(Tip("Put it in the game", "Put use in the game"), accentStyleButton)) { TrackUses(true); AskExportUses(); }
            GUILayout.FlexibleSpace();
            OneLine(uses.Title + (usesDirty ? ", unsaved" : ""), accentStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f, listW = Mathf.Clamp(UiWidth * 0.34f, 280f, 460f), editW = UiWidth - listW - 4f;
            // The rows for conditions and results are those of the dialogue designer, which mark the dialogue as changed.
            bool dialogue = graphDirty;
            askKinds = SceneryScript.Asks;
            doKinds = SceneryScript.Does;
            try
            {
                GUILayout.BeginArea(new Rect(0, top, listW, UiHeight - top));
                DrawUseList();
                KeepTip(); GUILayout.EndArea();
                GUILayout.BeginArea(new Rect(listW + 4f, top, editW, UiHeight - top));
                usesEditScroll = GUILayout.BeginScrollView(usesEditScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
                GUILayout.BeginVertical(GUILayout.Width(Mathf.Min(editW - 34f, 760f)));
                if (Use != null) DrawUse(Use);
                GUILayout.EndVertical();
                GUILayout.EndScrollView();
                KeepTip(); GUILayout.EndArea();
            }
            finally
            {
                graphDirty = dialogue;
                askKinds = DialogueKinds.CondOrder;
                doKinds = DialogueKinds.ActionOrder;
            }
            TrackUses(false);
        }

        /// <summary>Says what will change, and asks, before anything is written.</summary>
        private void AskExportUses()
        {
            List<string> issues = uses.Problems();
            if (usesOn == null || map == null || !map.AllTopLevelObjects().Contains(usesOn)) issues.Insert(0, "The object is not on the map any more. Go back and select it again.");
            if (issues.Count > 0) { ShowMessage("Fix these first", string.Join("\n", issues.Take(20))); return; }
            if (string.IsNullOrEmpty(compilerPath) || !File.Exists(compilerPath)) { ShowMessage("The script compiler is missing", "The game can only run a compiled script. Click Find sslc.exe... on the left and choose sfall's script compiler. You do this once."); return; }
            string name = uses.Name.ToUpperInvariant();
            string[] lines;
            try { lines = DialogueSetup.Lines(gameFs); } catch (Exception ex) { ShowMessage("Could not read the script list", ex.Message); return; }
            bool known = DialogueSetup.IsLineOf(lines, uses.ScriptIndex, name);
            if (!known && DialogueSetup.LineOf(lines, name) >= 0) { ShowMessage("This name is taken", "The game already has a script named " + name + ". Choose another name."); return; }
            var ask = new List<string>();
            if (!known) ask.Add(name + " gets a line at the end of the game's script list (scripts.lst). The old list is kept as .bak, .bak.2 and so on (up to 5 copies).\n\nClose the game first.");
            if (usesOn.ScriptIndex >= 0 && usesOn.ScriptIndex != uses.ScriptIndex)
            {
                string has = protos.ScriptName(usesOn.ScriptIndex);
                ask.Add(ObjectName(usesOn) + " has the script " + has + " now. It gets " + (uses.BaseName.Length > 0 ? "a copy of it with " + (uses.Day.On ? "its day" : "your uses") + " in front, so it goes on doing what it did." : "the new one in its place, so what " + has + " did for this object no longer happens."));
            }
            if (ask.Count == 0) { ExportUses(); return; }
            ShowConfirm("Put it in the game?", string.Join("\n\n", ask), ExportUses);
        }

        private void ExportUses()
        {
            try
            {
                string report = uses.Export(gameFs, compilerPath, out bool compiled);
                if (!compiled) { ShowMessage("The script did not compile", report); return; }
                if (usesOn.ScriptIndex != uses.ScriptIndex)
                {
                    if (usesOn.Sid != -1) map.DetachObjectScript(usesOn);
                    SetObjectScript(usesOn, uses.ScriptIndex);
                    scriptIndexInput = uses.ScriptIndex.ToString();
                    report += "\nGave the script to " + ObjectName(usesOn) + ".";
                }
                usesDirty = false;
                usesState = JsonUtility.ToJson(uses);
                ShowMessage("It is in the game", report + "\n\nNow save the map, so the object keeps the script. A map the player has already visited in a saved game keeps its old objects.");
            }
            catch (Exception ex) { ShowMessage("Could not put it in the game", ex.Message); }
            finally { ReloadScripts(); }
        }
    }
}
