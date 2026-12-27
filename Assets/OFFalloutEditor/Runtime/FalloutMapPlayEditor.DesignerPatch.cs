using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Changing single nodes of a game dialogue: what was changed, exporting it, and taking it out again.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string PrefPatchNodes = "OFFalloutEditor.Play.PatchNodes";
        private bool patchNodes = true, hasPatch;
        /// <summary>The dialogue on screen as the game or the mod has it, for finding the changes.</summary>
        private DialogueGraph patchGame, patchFor;
        private string patchSeen;
        private List<string> patchChanges = new List<string>();

        /// <summary>Opens a dialogue of the game. Changes the user exported before come along, also when the script is a newer one now.</summary>
        private DialogueGraph OpenWithPatch(int index, string line, out DialogueImport import, out string note)
        {
            DialoguePatch.Base b = DialoguePatch.Find(gameFs, DialogueImport.NameOf(line));
            DialogueGraph g = DialoguePatch.Open(b, index, line, out import);
            patchGame = DialogueGraph.FromJson(g.ToJson());
            hasPatch = b.Patch != null;
            note = null;
            if (b.Patch != null)
            {
                var notes = new List<string>();
                byte[] script = Convert.FromBase64String(b.Patch.OldScript), words = Convert.FromBase64String(b.Patch.OldWords);
                DialogueGraph was = b.Newer ? DialogueImport.Open(script, words, index, line, out _) : g;
                DialogueGraph merged = DialogueRebase.Apply(b.Patch.Graph, was, g, notes);
                if (b.Newer) note = "The script of this NPC is a newer one than the one you changed. Your changes are put into it here; look them over and click Export to game to use them.\n\n" + (notes.Count == 0 ? "Nothing got in the way." : string.Join("\n", notes));
                g = merged;
            }
            patchFor = g;
            patchSeen = null;
            patchNodes = PlayerPrefs.GetInt(PrefPatchNodes, 1) == 1;
            return g;
        }

        private void FindPatchChanges()
        {
            // The undo history already knows when something changed.
            if (Event.current.type != EventType.Layout || graphUndoState == patchSeen) return;
            patchSeen = graphUndoState;
            try { patchChanges = DialoguePatch.Changes(graph, patchGame); } catch (Exception) { patchChanges = new List<string>(); }
        }

        /// <summary>True for a dialogue opened from the game in this session, so that its changes are known.</summary>
        private bool KnowsGame { get { return graph.IsFromGame && patchGame != null && patchGame.ScriptName == graph.ScriptName && patchGame.Rest == graph.Rest; } }

        private void DrawPatch()
        {
            if (!graph.IsFromGame) return;
            bool only = GUILayout.Toggle(patchNodes, Tip("Change only the nodes I edited"));
            if (only != patchNodes) { patchNodes = only; PlayerPrefs.SetInt(PrefPatchNodes, only ? 1 : 0); }
            if (!patchNodes) { Mini("The whole script is written again from this dialogue."); return; }
            if (KnowsGame)
            {
                FindPatchChanges();
                Mini(patchChanges.Count == 0 ? "You changed nothing yet. Edit a node, or add one: only that goes into the script." : "You changed: " + string.Join(", ", patchChanges) + ". The rest of the script stays as it is.");
            }
            else Mini("Only the nodes that differ from the game's go into the script. The rest stays as it is.");
            if (hasPatch && patchFor == graph || hasPatch && KnowsGame)
                if (GUILayout.Button(Tip("Take my changes out..."))) AskTakeOut();
        }

        private void AskTakeOut()
        {
            string name = graph.ScriptName;
            int index = graph.ScriptIndex;
            ShowConfirm("Take your changes out?", "The game gets the dialogue of " + name + " back as it was before you changed it. Close the game first.\n\nYour changes are kept in a file:\n" + DialoguePatch.PathOf(gameFs, name) + ".old", () =>
            {
                try { DialoguePatch.TakeOut(gameFs, name); }
                catch (Exception ex) { ShowMessage("Could not take them out", ex.Message); return; }
                ReloadScripts();
                LoadGameDialogue(index);
            });
        }

        private void ExportPatch(string[] lines)
        {
            string name = graph.ScriptName;
            if (!DialogueSetup.IsLineOf(lines, graph.ScriptIndex, name)) { ShowMessage("Export to game", "Line " + graph.ScriptIndex + " of the game's script list does not belong to " + name + ". Open the dialogue again with From game..."); return; }
            if (string.IsNullOrEmpty(compilerPath) || !File.Exists(compilerPath)) { ShowMessage("The script compiler is missing", "Click empty space in the graph, then Find sslc.exe..., and choose sfall's script compiler."); return; }
            string line = lines[graph.ScriptIndex];
            void Write()
            {
                try
                {
                    string report = DialoguePatch.Export(gameFs, graph, line, compilerPath);
                    hasPatch = true;
                    MarkExported();
                    ShowMessage("Exported", report);
                }
                catch (Exception ex) { ShowMessage("Not exported", ex.Message); }
                finally { ReloadScripts(); }
            }
            try
            {
                List<string> old = DialoguePatch.WouldReplace(gameFs, name);
                if (old.Count == 0) Write();
                else ShowConfirm("Export to game?", "These files are already there. Your changes go into them, and each is kept as .bak, .bak.2 and so on (up to 5 copies):\n" + string.Join("\n", old) + "\n\nClose the game first.", Write);
            }
            catch (Exception ex) { ShowMessage("Not exported", ex.Message); }
        }
    }
}
