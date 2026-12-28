using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Putting a dialogue in the game: the one-time set up of a new script, and the export after each change.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        // The script list, read once: it is asked for at every redraw.
        private string[] scriptLines;
        private GameFileSystem scriptLinesFor;

        private string[] ScriptLines()
        {
            if (gameFs == null) return new string[0];
            if (scriptLines == null || scriptLinesFor != gameFs)
            {
                scriptLinesFor = gameFs;
                try { scriptLines = DialogueSetup.Lines(gameFs); } catch (Exception) { scriptLines = new string[0]; }
            }
            return scriptLines;
        }

        private MapObject PickedCritter() { return map != null && selectedObject != null && selectedObject.ObjectType == ObjectType.Critter ? selectedObject : null; }

        /// <summary>Tells whether the game knows this script, and what is left to do.</summary>
        private void DrawInGame()
        {
            GUILayout.Space(8);
            GUILayout.BeginVertical(boxStyle);
            if (!Section("dlg.ingame", "In the game")) { GUILayout.EndVertical(); return; }
            string[] lines = ScriptLines();
            string name = graph.ScriptName.Trim().ToUpperInvariant();
            MapObject npc = PickedCritter();
            if (lines.Length == 0) Mini("Load the game folder to put this dialogue in the game.");
            else if (DialogueSetup.IsLineOf(lines, graph.ScriptIndex, name))
            {
                Mini("The game knows " + name + " (line " + graph.ScriptIndex + " of its script list). After a change, just click Export to game.");
                if (npc != null && npc.ScriptIndex != graph.ScriptIndex && GUILayout.Button(Tip("Give it to " + ObjectName(npc), "Give it to"))) AskGiveScript(npc);
                else if (npc != null && npc.ScriptIndex == graph.ScriptIndex) Mini(ObjectName(npc) + ", selected on the map, has this script.");
                else if (npc == null) Mini("To give it to an NPC, select the NPC on the map and come back here.");
            }
            else
            {
                if (graph.ScriptIndex >= 0) Mini("Line " + graph.ScriptIndex + (graph.ScriptIndex < lines.Length ? " belongs to another script, " + DialogueImport.NameOf(lines[graph.ScriptIndex]) + "." : " is past the end of the game's list."));
                int taken = DialogueSetup.LineOf(lines, name);
                if (taken >= 0)
                {
                    Mini("The game already has a script named " + name + ". If it is yours, use its line. For a new NPC choose another script name: this one would change every NPC that has it.");
                    if (GUILayout.Button(Tip("Use line " + taken, "Use line"))) { graph.ScriptIndex = taken; graphDirty = true; GUIUtility.ExitGUI(); }
                }
                else
                {
                    Mini("New script: the game does not know " + name + " yet. Add it once. After that, Export to game is all you need, however often you change it.");
                    if (GUILayout.Button(Tip("Add to the game..."), accentStyleButton)) ExportGraph(true);
                    Mini(npc != null ? ObjectName(npc) + ", selected on the map, gets this script." : "Select an NPC on the map first to give it this script in the same click.");
                }
            }
            DrawPatch();
            int line = IntField("scripts.lst line", graph.ScriptIndex);
            if (line != graph.ScriptIndex) { graph.ScriptIndex = line; graphDirty = true; }
            GUILayout.EndVertical();
        }

        /// <summary>Checks, says what will change and asks when it is more than the dialogue's own files, then exports.</summary>
        private string[] ScriptLinesNow() { scriptLines = null; return ScriptLines(); }

        /// <summary>True, with a message, when a new dialogue cannot be added to the game.</summary>
        private bool StopsExport(string[] lines)
        {
            string name = graph.ScriptName.Trim().ToUpperInvariant();
            if (graph.IsFromGame && patchNodes || DialogueSetup.IsLineOf(lines, graph.ScriptIndex, name)) return false;
            int taken = DialogueSetup.LineOf(lines, name);
            if (taken >= 0) { ShowMessage("This name is taken", "The game already has a script named " + name + " (line " + taken + ").\n\nIf it is yours, click empty space in the graph and then Use line. For a new NPC, choose another script name."); return true; }
            if (string.IsNullOrEmpty(compilerPath) || !File.Exists(compilerPath)) { ShowMessage("The script compiler is missing", "The game can only run a compiled script. Click empty space in the graph, then Find sslc.exe..., and pick sfall's script compiler. You need to do this once."); return true; }
            return false;
        }

        private void ExportGraph(bool give, string alsoDone = null)
        {
            var issues = graph.Validate();
            if (string.IsNullOrEmpty(gameFolder) || gameFs == null) { ShowMessage("Export to game", "Load the game folder first."); return; }
            if (issues.Count > 0) { ShowMessage("Fix these first", string.Join("\n", issues)); return; }
            string[] lines = ScriptLinesNow();
            if (graph.IsFromGame && patchNodes) { ExportPatch(lines); return; }
            string name = graph.ScriptName.Trim().ToUpperInvariant();
            bool known = DialogueSetup.IsLineOf(lines, graph.ScriptIndex, name);
            var ask = new List<string>();
            if (!known)
            {
                int taken = DialogueSetup.LineOf(lines, name);
                if (taken >= 0) { ShowMessage("This name is taken", "The game already has a script named " + name + " (line " + taken + ").\n\nIf it is yours, click empty space in the graph and then Use line. For a new NPC, choose another script name."); return; }
                if (string.IsNullOrEmpty(compilerPath) || !File.Exists(compilerPath)) { ShowMessage("The script compiler is missing", "The game can only run a compiled script. Click empty space in the graph, then Find sslc.exe..., and pick sfall's script compiler. You need to do this once."); return; }
                ask.Add("New script: " + name + " gets a line at the end of the game's script list (scripts.lst). This is needed only once for each new script.");
            }
            else if (DialogueSetup.LocalsOf(lines[graph.ScriptIndex]) < graph.LocalVarCount())
                ask.Add("The NPC now remembers more, so its line in scripts.lst gets local_vars=" + graph.LocalVarCount() + ".");
            if (ask.Count > 0) ask.Add("The old list is kept as .bak, .bak.2 and so on (up to 5 copies). From then on the game reads your list, also when a mod brings a newer one.");
            MapObject npc = give ? PickedCritter() : null;
            if (npc != null) ask.Add(GiveText(npc));
            List<string> old = DialogueExport.WouldReplace(graph, gameFolder, compilerPath, gameFs.WriteFolder);
            if (old.Count > 0) ask.Add("These files are already there. Each is kept as .bak, .bak.2 and so on (up to 5 copies); a .bak that is already there stays as it is:\n" + string.Join("\n", old));
            if (known && HidesOriginal(name)) ask.Add(name + " is a script of the game or of a mod. Every NPC that has it gets this dialogue instead. To get the old one back, delete the exported files.");
            if (alsoDone != null && ask.Count > 0) ask.Insert(0, alsoDone);
            if (ask.Count == 0) { WriteExport(null); return; }
            if (!known) ask.Add("Close the game first.");
            ShowConfirm(known ? "Export to game?" : "Add " + name + " to the game?", string.Join("\n\n", ask), () => WriteExport(npc));
        }

        /// <summary>True when the first export of a dialogue made from nothing would hide a script the game brings.</summary>
        private bool HidesOriginal(string name)
        {
            string script = "scripts/" + name.ToLowerInvariant() + ".int";
            return !graph.IsFromGame && !gameFs.InDataFolder(script) && gameFs.ReadUnderData(script) != null;
        }

        private void WriteExport(MapObject npc)
        {
            int before = graph.ScriptIndex;
            try
            {
                bool compiler = !string.IsNullOrEmpty(compilerPath) && File.Exists(compilerPath);
                string report = DialogueSetup.Export(gameFs, graph, gameFolder, compilerPath, out bool compiled);
                bool added = graph.ScriptIndex != before;
                if (compiled && graph.IsFromGame) { DialoguePatch.SetAside(gameFs, graph.ScriptName); hasPatch = false; }
                if (added)
                {
                    graphDirty = true;
                    if (npc != null) { GiveScript(npc); report += "\nGave the script to " + ObjectName(npc) + "."; }
                    report += "\n\nNow: " + (npc != null ? "save the map, so the NPC keeps the script. " : "select an NPC on the map, come back and click Give it to. ") + "Save the dialogue too, to change it later. From now on just use Export to game.";
                }
                if (!compiler || compiled) MarkExported();
                ShowMessage(compiler && !compiled ? "The script did not compile" : added ? "Added to the game" : "Exported", report);
            }
            catch (Exception ex) { ShowMessage("Could not export", ex.Message); }
            finally { ReloadScripts(); }
        }

        private void ReloadScripts()
        {
            ForgetQuestPaths();
            scriptLines = null;
            protoPickKey = null;
            talksFor = -1;
            critterHeadScript = -1;
            if (gameFs != null) dialogueNames = gameFs.ListDialogueNames();
            if (protos != null && gameFs != null) protos.LoadScriptList(gameFs);
        }

        private string GiveText(MapObject npc)
        {
            string has = npc.ScriptIndex >= 0 ? protos?.ScriptName(npc.ScriptIndex) ?? "line " + npc.ScriptIndex : null;
            return ObjectName(npc) + ", selected on the map, gets this script" + (has != null ? " in place of " + has + ". What " + has + " did for this NPC, such as fighting or trading, no longer happens." : ".");
        }

        private void AskGiveScript(MapObject npc)
        {
            if (npc.ScriptIndex < 0) { GiveScript(npc); statusMessage = "Gave the script to " + ObjectName(npc) + ". Save the map to keep it."; }
            else ShowConfirm("Give the script to " + ObjectName(npc) + "?", GiveText(npc), () => { GiveScript(npc); statusMessage = "Gave the script to " + ObjectName(npc) + ". Save the map to keep it."; });
        }

        /// <summary>Takes the old script off first: its record can hold saved values that mean something else in the new one.</summary>
        private void GiveScript(MapObject npc)
        {
            if (npc.Sid != -1) map.DetachObjectScript(npc);
            SetObjectScript(npc, graph.ScriptIndex);
        }
    }
}
